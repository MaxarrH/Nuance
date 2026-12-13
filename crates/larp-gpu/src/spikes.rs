//! Local: why a frame took long (`LARP_SPIKE_WHY=1`; nothing otherwise).
//!
//! Two things are kept while it is on:
//! - per frame (present to present), the time the title's threads spent in
//!   the layer's calls, by kind ([`Cat`]): submissions, the present, waits
//!   for fences and frame events, the title's own `Sleep`, and the making
//!   of resources, views and pipelines ([`timed`], [`add`]);
//! - a thread of ours that reads every thread's processor time every
//!   [`SAMPLE_MS`] ms into a short ring ([`sampler`]), so that a long frame
//!   can say which threads worked during it, without any cost on the
//!   title's threads.
//!
//! At a present that ends a frame of [`SPIKE_US`] or more ([`frame`]) one
//! line says both: where the layer's time went, and the busiest threads
//! (their name, else where they started) with their processor time in the
//! frame. What a thread did is its own: a title thread busy with no layer
//! call is the title's own work.

use std::collections::{HashMap, VecDeque};
use std::sync::atomic::{AtomicU64, Ordering::Relaxed};
use std::sync::{Mutex, OnceLock};
use std::time::{Duration, Instant};

/// A frame this long or longer is explained by default; `LARP_SPIKE_WHY=<ms>`
/// (20 or more) sets another threshold.
const SPIKE_US: u32 = 80_000;

/// The threshold in microseconds, from `LARP_SPIKE_WHY`.
fn spike_us() -> u32 {
    static US: OnceLock<u32> = OnceLock::new();
    *US.get_or_init(|| parse_threshold(std::env::var("LARP_SPIKE_WHY").ok().as_deref()))
}

fn parse_threshold(raw: Option<&str>) -> u32 {
    match raw.map(str::trim).and_then(|v| v.parse::<u32>().ok()) {
        Some(ms) if ms >= 20 => ms * 1000,
        _ => SPIKE_US,
    }
}
/// How often the sampler reads the threads' processor times.
const SAMPLE_MS: u64 = 20;
/// Samples kept: 3 seconds.
const KEPT: usize = 150;
/// Spikes explained at most (then every power of two).
const SAID_MAX: u64 = 300;

/// Whether `LARP_SPIKE_WHY=1`.
pub(crate) fn on() -> bool {
    static ON: OnceLock<bool> = OnceLock::new();
    *ON.get_or_init(|| {
        let on = std::env::var("LARP_SPIKE_WHY").is_ok_and(|v| !matches!(v.trim(), "" | "0"));
        if on {
            tracing::info!(
                spike_ms = spike_us() / 1000,
                "spikes: frames this long or longer are explained (LARP_SPIKE_WHY=1)"
            );
        }
        on
    })
}

/// What the title's threads spend time in, in the layer.
#[derive(Clone, Copy)]
#[repr(usize)]
pub(crate) enum Cat {
    /// `ExecuteCommandLists`.
    Execute,
    /// The present.
    Present,
    /// A queue's `Wait` for a fence.
    FenceWait,
    /// Waits and polls of frame events.
    EventWait,
    /// A queue's `Signal`.
    Signal,
    /// The title's own `Sleep`.
    TitleSleep,
    /// Making resources and heaps.
    Resource,
    /// Making views (shader, unordered, constant, target, depth).
    View,
    /// Making pipelines.
    Pipeline,
    /// Waits at the guards' or the write-watch journal's lock.
    WaitLock,
    /// Waits while title memory's mapping changes (reads in place).
    WaitMapping,
    /// Our handler of writes to guarded blocks.
    GuardFault,
    /// Waits for the card (a fence) in the layer.
    WaitCard,
    /// Waits for the line of submissions sent ahead.
    WaitLine,
    /// Waits for the other threads' refresh jobs.
    WaitRefresh,
    /// Waits for, or making of, a pipeline a draw needs.
    WaitPipeline,
}

const CATS: usize = 16;
const NAMES: [&str; CATS] = [
    "envoi a la carte (ExecuteCommandLists)",
    "present",
    "attente d'une fence",
    "attente d'evenement d'image",
    "Signal",
    "Sleep du jeu",
    "creation de ressources",
    "creation de vues",
    "creation de pipelines",
    "attente d'un verrou (guards/journal)",
    "attente d'un changement de memoire",
    "protection d'ecriture (fautes gerees)",
    "attente de la carte dans larp",
    "attente de la file d'envoi",
    "attente des copies des autres threads",
    "attente ou fabrication d'un pipeline",
];

/// Per kind since the last present: calls, microseconds, the longest.
static SUMS: [[AtomicU64; 3]; CATS] = [const { [const { AtomicU64::new(0) }; 3] }; CATS];

/// `us` microseconds spent in a call of kind `cat`.
pub(crate) fn add(cat: Cat, us: u64) {
    let sum = &SUMS[cat as usize];
    sum[0].fetch_add(1, Relaxed);
    sum[1].fetch_add(us, Relaxed);
    sum[2].fetch_max(us, Relaxed);
}

/// Local detail by name since the last present: calls, microseconds, the longest.
static DETAIL: Mutex<Vec<(&'static str, [u64; 3])>> = Mutex::new(Vec::new());

/// `us` microseconds spent in `name` (submission stages, card waits by caller).
pub(crate) fn detail(name: &'static str, us: u64) {
    if !on() {
        return;
    }
    let mut d = DETAIL.lock().unwrap_or_else(|e| e.into_inner());
    if let Some((_, v)) = d.iter_mut().find(|(n, _)| std::ptr::eq(*n, name) || *n == name) {
        v[0] += 1;
        v[1] += us;
        v[2] = v[2].max(us);
    } else {
        d.push((name, [1, us, us]));
    }
}

/// A call being timed ([`timed`]).
pub(crate) struct Timed(Option<(Cat, Instant)>);

/// The title made a call of kind `cat` on this thread: timed until what
/// this returns is dropped.
pub(crate) fn timed(cat: Cat) -> Timed {
    if !on() {
        return Timed(None);
    }
    Timed(Some((cat, Instant::now())))
}

impl Drop for Timed {
    fn drop(&mut self) {
        if let Some((cat, since)) = self.0 {
            add(cat, since.elapsed().as_micros() as u64);
        }
    }
}

/// One reading of every thread's processor time (100 ns units).
struct Sample {
    at: Instant,
    threads: HashMap<u32, u64>,
}

static RING: Mutex<VecDeque<Sample>> = Mutex::new(VecDeque::new());
/// Thread names and start addresses, by id, as first read.
static NAMES_OF: Mutex<Option<HashMap<u32, String>>> = Mutex::new(None);

#[link(name = "ntdll")]
unsafe extern "system" {
    fn NtQueryInformationThread(
        thread: windows_sys::Win32::Foundation::HANDLE,
        class: u32,
        info: *mut core::ffi::c_void,
        len: u32,
        returned: *mut u32,
    ) -> i32;
}

/// The thread's name, else where it started.
fn describe(handle: windows_sys::Win32::Foundation::HANDLE) -> String {
    use windows_sys::Win32::System::Threading::GetThreadDescription;
    let mut text: windows_sys::core::PWSTR = std::ptr::null_mut();
    // SAFETY: a thread handle with query rights; the text is freed below.
    let named = unsafe { GetThreadDescription(handle, &mut text) } >= 0 && !text.is_null();
    let mut name = String::new();
    if named {
        // SAFETY: a NUL-terminated wide string the call allocated.
        unsafe {
            let mut n = 0;
            while *text.add(n) != 0 {
                n += 1;
            }
            name = String::from_utf16_lossy(std::slice::from_raw_parts(text, n));
            windows_sys::Win32::Foundation::LocalFree(text.cast());
        }
    }
    if !name.trim().is_empty() {
        return name;
    }
    let mut start: usize = 0;
    // SAFETY: class 9 (the Win32 start address) writes one pointer.
    let ok = unsafe {
        NtQueryInformationThread(handle, 9, (&raw mut start).cast(), size_of::<usize>() as u32, std::ptr::null_mut())
    } >= 0;
    if ok { format!("debut {start:#x}") } else { "?".to_owned() }
}

/// Every thread of the process: id and processor time; names noted.
fn read_threads(handles: &mut HashMap<u32, windows_sys::Win32::Foundation::HANDLE>, refresh: bool) -> HashMap<u32, u64> {
    use windows_sys::Win32::Foundation::{CloseHandle, FILETIME, INVALID_HANDLE_VALUE};
    use windows_sys::Win32::System::Diagnostics::ToolHelp::{
        CreateToolhelp32Snapshot, TH32CS_SNAPTHREAD, THREADENTRY32, Thread32First, Thread32Next,
    };
    use windows_sys::Win32::System::Threading::{
        GetCurrentProcessId, GetThreadTimes, OpenThread, THREAD_GET_CONTEXT, THREAD_QUERY_INFORMATION,
        THREAD_QUERY_LIMITED_INFORMATION, THREAD_SUSPEND_RESUME,
    };
    if refresh {
        // SAFETY: plain calls; the snapshot is closed below.
        unsafe {
            let pid = GetCurrentProcessId();
            let snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
            if snap != INVALID_HANDLE_VALUE {
                let mut seen = Vec::new();
                let mut e: THREADENTRY32 = std::mem::zeroed();
                e.dwSize = size_of::<THREADENTRY32>() as u32;
                let mut more = Thread32First(snap, &mut e) != 0;
                while more {
                    if e.th32OwnerProcessID == pid {
                        let id = e.th32ThreadID;
                        seen.push(id);
                        if !handles.contains_key(&id) {
                            let h = OpenThread(
                                THREAD_QUERY_INFORMATION | THREAD_QUERY_LIMITED_INFORMATION | THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT,
                                0,
                                id,
                            );
                            if !h.is_null() {
                                let name = describe(h);
                                NAMES_OF
                                    .lock()
                                    .unwrap_or_else(|e| e.into_inner())
                                    .get_or_insert_with(HashMap::new)
                                    .insert(id, name);
                                handles.insert(id, h);
                            }
                        }
                    }
                    more = Thread32Next(snap, &mut e) != 0;
                }
                CloseHandle(snap);
                handles.retain(|id, h| {
                    let keep = seen.contains(id);
                    if !keep {
                        CloseHandle(*h);
                    }
                    keep
                });
            }
        }
    }
    let mut out = HashMap::with_capacity(handles.len());
    for (&id, &h) in handles.iter() {
        let zero = FILETIME { dwLowDateTime: 0, dwHighDateTime: 0 };
        let (mut a, mut b, mut k, mut u) = (zero, zero, zero, zero);
        // SAFETY: a thread handle with query rights.
        if unsafe { GetThreadTimes(h, &mut a, &mut b, &mut k, &mut u) } != 0 {
            let t = |f: FILETIME| (u64::from(f.dwHighDateTime) << 32) | u64::from(f.dwLowDateTime);
            out.insert(id, t(k) + t(u));
        }
    }
    out
}

/// How often the running threads' places are sampled.
const IP_MS: u64 = 4;
/// Places kept (a few seconds of them).
const IPS_KEPT: usize = 40_000;
/// Where the running threads were: when, the instruction address.
static IPS: Mutex<VecDeque<(Instant, u64, [u64; CALLERS])>> = Mutex::new(VecDeque::new());
/// Return addresses kept per sample (in larp.exe or the title's image).
const CALLERS: usize = 6;
/// Bytes of a sampled thread's stack copied, from its stack pointer up.
const STACK_COPY: usize = 16 * 1024;
/// The code ranges callers are looked for in: larp.exe, the title's image.
static CODE: Mutex<[(u64, u64); 2]> = Mutex::new([(0, 0); 2]);

fn code_ranges() {
    let mods = modules();
    let mut code = [(0, 0); 2];
    for (start, end, name) in mods {
        let n = name.to_ascii_lowercase();
        if n == "larp.exe" {
            code[0] = (start, end);
        } else if n.starts_with("larp-image") {
            code[1] = (start, end);
        }
    }
    *CODE.lock().unwrap_or_else(|e| e.into_inner()) = code;
}

/// The first return addresses found in a copied stack (words that fall in
/// the code ranges: a scan, so a stale word can show up).
fn callers(stack: &[u8], code: &[(u64, u64); 2]) -> [u64; CALLERS] {
    let mut out = [0u64; CALLERS];
    let mut k = 0;
    for w in stack.chunks_exact(8) {
        let v = u64::from_le_bytes(w.try_into().unwrap_or([0; 8]));
        if code.iter().any(|&(a, b)| v > a && v < b) {
            out[k] = v;
            k += 1;
            if k == CALLERS {
                break;
            }
        }
    }
    out
}

/// One look at where each of `threads` is: suspended, read, let go, with
/// nothing allocated meanwhile (a suspended thread may hold the heap's lock).
fn sample_places(threads: &[windows_sys::Win32::Foundation::HANDLE], stacks: &mut [u8]) {
    use windows_sys::Win32::System::Diagnostics::Debug::{CONTEXT, CONTEXT_CONTROL_AMD64, GetThreadContext, ReadProcessMemory};
    use windows_sys::Win32::System::Threading::{GetCurrentProcess, ResumeThread, SuspendThread};
    let mut got = [0u64; 64];
    let mut lens = [0usize; 64];
    let mut k = 0;
    for &h in threads.iter().take(64) {
        // SAFETY: a thread handle with the rights; the context is ours.
        unsafe {
            if SuspendThread(h) == u32::MAX {
                continue;
            }
            // (The call wants it on 16 bytes; the type does not say so.)
            #[repr(C, align(16))]
            struct Aligned(CONTEXT);
            let mut a: Aligned = std::mem::zeroed();
            let c = &mut a.0;
            c.ContextFlags = CONTEXT_CONTROL_AMD64;
            let ok = GetThreadContext(h, c) != 0;
            // The stack from its pointer up, in pieces until one fails (its
            // top): a system call, nothing allocated.
            let mut len = 0;
            if ok {
                let buf = &mut stacks[k * STACK_COPY..(k + 1) * STACK_COPY];
                while len < STACK_COPY {
                    let mut read = 0usize;
                    let piece = 1024.min(STACK_COPY - len);
                    if ReadProcessMemory(
                        GetCurrentProcess(),
                        (c.Rsp as usize + len) as *const core::ffi::c_void,
                        buf[len..].as_mut_ptr().cast(),
                        piece,
                        &mut read,
                    ) == 0
                        || read == 0
                    {
                        break;
                    }
                    len += read;
                }
            }
            ResumeThread(h);
            if ok && c.Rip != 0 {
                got[k] = c.Rip;
                lens[k] = len;
                k += 1;
            }
        }
    }
    if k == 0 {
        return;
    }
    let now = Instant::now();
    let code = *CODE.lock().unwrap_or_else(|e| e.into_inner());
    let found: Vec<[u64; CALLERS]> =
        (0..k).map(|i| callers(&stacks[i * STACK_COPY..i * STACK_COPY + lens[i]], &code)).collect();
    let mut ips = IPS.lock().unwrap_or_else(|e| e.into_inner());
    for (i, &rip) in got[..k].iter().enumerate() {
        ips.push_back((now, rip, found[i]));
    }
    while ips.len() > IPS_KEPT {
        ips.pop_front();
    }
}

/// The process's modules: start, end, name.
fn modules() -> Vec<(u64, u64, String)> {
    use windows_sys::Win32::System::ProcessStatus::{K32EnumProcessModules, K32GetModuleBaseNameW, K32GetModuleInformation, MODULEINFO};
    use windows_sys::Win32::System::Threading::GetCurrentProcess;
    let mut out = Vec::new();
    // SAFETY: plain queries of our own process.
    unsafe {
        let p = GetCurrentProcess();
        let mut mods = vec![std::ptr::null_mut(); 1024];
        let mut needed = 0u32;
        if K32EnumProcessModules(p, mods.as_mut_ptr(), (mods.len() * size_of::<usize>()) as u32, &mut needed) == 0 {
            return out;
        }
        mods.truncate((needed as usize / size_of::<usize>()).min(1024));
        for m in mods {
            let mut info: MODULEINFO = std::mem::zeroed();
            if K32GetModuleInformation(p, m, &mut info, size_of::<MODULEINFO>() as u32) == 0 {
                continue;
            }
            let mut name = [0u16; 260];
            let n = K32GetModuleBaseNameW(p, m, name.as_mut_ptr(), 260) as usize;
            let start = info.lpBaseOfDll as u64;
            out.push((start, start + u64::from(info.SizeOfImage), String::from_utf16_lossy(&name[..n])));
        }
    }
    out
}

/// The function at `rip`, by the symbols (once loaded), else none.
fn symbol(rip: u64) -> Option<String> {
    use windows_sys::Win32::System::Diagnostics::Debug::{SYMBOL_INFOW, SymFromAddrW, SymInitializeW, SymSetOptions};
    use windows_sys::Win32::System::Threading::GetCurrentProcess;
    static READY: OnceLock<bool> = OnceLock::new();
    // SAFETY: dbghelp on this one thread (the sampler's report).
    unsafe {
        let ready = *READY.get_or_init(|| {
            SymSetOptions(0x2 | 0x4 | 0x200); // undecorated, deferred loads, fail quietly
            SymInitializeW(GetCurrentProcess(), std::ptr::null(), 1) != 0
        });
        if !ready {
            return None;
        }
        #[repr(C, align(8))]
        struct Buf([u8; size_of::<SYMBOL_INFOW>() + 512 * 2]);
        let mut buf = Buf([0; size_of::<SYMBOL_INFOW>() + 512 * 2]);
        let info = buf.0.as_mut_ptr().cast::<SYMBOL_INFOW>();
        (*info).SizeOfStruct = size_of::<SYMBOL_INFOW>() as u32;
        (*info).MaxNameLen = 512;
        let mut off = 0u64;
        if SymFromAddrW(GetCurrentProcess(), rip, &mut off, info) == 0 {
            return None;
        }
        let len = ((*info).NameLen as usize).min(512);
        let name = std::slice::from_raw_parts((&raw const (*info).Name).cast::<u16>(), len);
        Some(String::from_utf16_lossy(name))
    }
}

/// Where the running threads were over the last `span`: by module, and the
/// functions met most (symbols where there are).
fn places(span: Duration) -> String {
    let Some(began) = Instant::now().checked_sub(span) else { return String::new() };
    let taken: Vec<(u64, [u64; CALLERS])> =
        IPS.lock().unwrap_or_else(|e| e.into_inner()).iter().filter(|(at, _, _)| *at >= began).map(|&(_, r, c)| (r, c)).collect();
    let rips: Vec<u64> = taken.iter().map(|&(r, _)| r).collect();
    if rips.is_empty() {
        return "places: aucun echantillon".to_owned();
    }
    static MODS: Mutex<Vec<(u64, u64, String)>> = Mutex::new(Vec::new());
    static NAMES: Mutex<Option<HashMap<u64, String>>> = Mutex::new(None);
    let mut mods = MODS.lock().unwrap_or_else(|e| e.into_inner());
    let find = |mods: &[(u64, u64, String)], r: u64| mods.iter().position(|m| r >= m.0 && r < m.1);
    if rips.iter().any(|&r| find(&mods, r).is_none()) {
        *mods = modules();
    }
    let mut by_mod: HashMap<String, usize> = HashMap::new();
    let mut by_fn: HashMap<String, usize> = HashMap::new();
    let mut names = NAMES.lock().unwrap_or_else(|e| e.into_inner());
    let names = names.get_or_insert_with(HashMap::new);
    for &r in &rips {
        let (m, base) = find(&mods, r).map_or(("?".to_owned(), 0), |i| (mods[i].2.clone(), mods[i].0));
        *by_mod.entry(m.clone()).or_default() += 1;
        let f = if m.starts_with("larp-image") {
            // The title's code: its page.
            format!("{m}+{:#x}", (r - base) & !0xfff)
        } else {
            let name = names.entry(r).or_insert_with(|| symbol(r).unwrap_or_else(|| format!("{:#x}", r - base))).clone();
            format!("{m}!{name}")
        };
        *by_fn.entry(f).or_default() += 1;
    }
    // The waits, by who waits: the first callers that are not the
    // standard library's.
    let mut by_wait: HashMap<String, usize> = HashMap::new();
    let mut waits = 0;
    let image = mods.iter().find(|m| m.2.starts_with("larp-image")).map_or(0, |m| m.0);
    for (r, cs) in &taken {
        let m = find(&mods, *r).map_or("", |i| mods[i].2.as_str());
        if !(m.eq_ignore_ascii_case("ntdll.dll") || m.eq_ignore_ascii_case("win32u.dll") || m.eq_ignore_ascii_case("KERNELBASE.dll")) {
            continue;
        }
        waits += 1;
        let mut chain = Vec::new();
        for &c in cs.iter().filter(|&&c| c != 0) {
            let in_image = find(&mods, c).is_some_and(|i| mods[i].2.starts_with("larp-image"));
            let name = if in_image {
                format!("jeu+{:#x}", (c - image) & !0xfff)
            } else {
                names.entry(c).or_insert_with(|| symbol(c).unwrap_or_else(|| format!("{c:#x}"))).clone()
            };
            let skip = ["std::", "core::", "alloc::", "<std", "<core", "<alloc", "parking_lot", "windows::", "windows_sys", "lock_api", "tracing"];
            if skip.iter().any(|p| name.starts_with(p)) {
                continue;
            }
            chain.push(name);
            if chain.len() == 3 || in_image {
                break;
            }
        }
        let key = if chain.is_empty() { "?".to_owned() } else { chain.join(" < ") };
        *by_wait.entry(key).or_default() += 1;
    }
    let total = rips.len();
    let top = |m: HashMap<String, usize>, n: usize| {
        let mut v: Vec<_> = m.into_iter().collect();
        v.sort_by_key(|(_, c)| std::cmp::Reverse(*c));
        v.into_iter().take(n).map(|(k, c)| format!("{k} {}%", c * 100 / total)).collect::<Vec<_>>().join(", ")
    };
    let waits_line = top(by_wait, 12);
    format!(
        "places ({total} echantillons): modules: {}; fonctions: {}; ATTENTES ({waits} sur {total}) par appelant: {waits_line}",
        top(by_mod, 8),
        top(by_fn, 10)
    )
}

/// Our thread that reads the threads' processor times.
fn sampler() {
    static STARTED: OnceLock<()> = OnceLock::new();
    STARTED.get_or_init(|| {
        let _ = std::thread::Builder::new().name("larp spikes sampler".into()).spawn(|| {
            // The symbols loaded here, once, not at a spike's line.
            let _ = symbol(sampler as usize as u64);
            code_ranges();
            let mut stacks = vec![0u8; 64 * STACK_COPY];
            let mut handles = HashMap::new();
            let mut n: u64 = 0;
            let mut last: HashMap<u32, u64> = HashMap::new();
            // SAFETY: a plain call.
            let me = unsafe { windows_sys::Win32::System::Threading::GetCurrentThreadId() };
            loop {
                let threads = read_threads(&mut handles, n.is_multiple_of(25));
                n += 1;
                // The threads that ran since the last reading: their places
                // are sampled until the next one.
                let hot: Vec<windows_sys::Win32::Foundation::HANDLE> = threads
                    .iter()
                    .filter(|&(id, t)| *id != me && last.get(id).is_some_and(|was| t > was))
                    .filter_map(|(id, _)| handles.get(id).copied())
                    .collect();
                last.clone_from(&threads);
                {
                    let mut ring = RING.lock().unwrap_or_else(|e| e.into_inner());
                    ring.push_back(Sample { at: Instant::now(), threads });
                    while ring.len() > KEPT {
                        ring.pop_front();
                    }
                }
                if n.is_multiple_of(250) {
                    code_ranges();
                }
                for _ in 0..(SAMPLE_MS / IP_MS) {
                    sample_places(&hot, &mut stacks);
                    std::thread::sleep(Duration::from_millis(IP_MS));
                }
            }
        });
    });
}

/// A present ended a frame of `gap_us` microseconds.
pub(crate) fn frame(gap_us: u32) {
    if !on() {
        return;
    }
    sampler();
    let mut sums = [[0u64; 3]; CATS];
    for (c, sum) in SUMS.iter().enumerate() {
        for (i, v) in sum.iter().enumerate() {
            sums[c][i] = v.swap(0, Relaxed);
        }
    }
    let details = std::mem::take(&mut *DETAIL.lock().unwrap_or_else(|e| e.into_inner()));
    if gap_us < spike_us() {
        return;
    }
    static SAID: AtomicU64 = AtomicU64::new(0);
    let nth = SAID.fetch_add(1, Relaxed) + 1;
    if nth > SAID_MAX && !nth.is_power_of_two() {
        return;
    }
    let mut cats: Vec<usize> = (0..CATS).filter(|&c| sums[c][1] > 0).collect();
    cats.sort_by_key(|&c| std::cmp::Reverse(sums[c][1]));
    let layer = cats
        .iter()
        .map(|&c| {
            format!(
                "{} {:.1} ms ({} appels, le plus long {:.1})",
                NAMES[c],
                sums[c][1] as f64 / 1000.0,
                sums[c][0],
                sums[c][2] as f64 / 1000.0
            )
        })
        .collect::<Vec<_>>()
        .join("; ");
    let mut details = details;
    details.retain(|(_, v)| v[1] >= 500);
    details.sort_by_key(|(_, v)| std::cmp::Reverse(v[1]));
    let detail = details
        .iter()
        .take(18)
        .map(|(n, v)| format!("{n} {:.1} ms ({}x, max {:.1})", v[1] as f64 / 1000.0, v[0], v[2] as f64 / 1000.0))
        .collect::<Vec<_>>()
        .join("; ");
    // The threads' processor time over the frame: the newest sample against
    // the last one taken before the frame began.
    let threads = {
        let ring = RING.lock().unwrap_or_else(|e| e.into_inner());
        let began = Instant::now().checked_sub(Duration::from_micros(u64::from(gap_us)));
        match (ring.back(), began) {
            (Some(last), Some(began)) => {
                let first = ring.iter().rev().find(|s| s.at <= began).or(ring.front());
                first.map(|first| {
                    let span_ms = last.at.saturating_duration_since(first.at).as_secs_f64() * 1000.0;
                    let mut d: Vec<(u32, u64)> = last
                        .threads
                        .iter()
                        .map(|(id, &t)| (*id, t.saturating_sub(*first.threads.get(id).unwrap_or(&t))))
                        .filter(|&(_, t)| t > 0)
                        .collect();
                    let total: u64 = d.iter().map(|&(_, t)| t).sum();
                    d.sort_by_key(|&(_, t)| std::cmp::Reverse(t));
                    let names = NAMES_OF.lock().unwrap_or_else(|e| e.into_inner());
                    let top = d
                        .iter()
                        .take(8)
                        .map(|&(id, t)| {
                            let name = names.as_ref().and_then(|n| n.get(&id)).map_or("?", String::as_str);
                            format!("[{id} {name}] {:.0} ms", t as f64 / 10_000.0)
                        })
                        .collect::<Vec<_>>()
                        .join(", ");
                    format!(
                        "processeur sur {span_ms:.0} ms mesurees: {:.0} ms en tout, {} threads actifs; les plus charges: {top}",
                        total as f64 / 10_000.0,
                        d.len()
                    )
                })
            }
            _ => None,
        }
        .unwrap_or_else(|| "processeur: pas encore de mesure".to_owned())
    };
    tracing::info!(
        ms = format_args!("{:.1}", f64::from(gap_us) / 1000.0),
        nth,
        "spike: une image longue; dans larp: {}; detail: {}; {}; {}",
        if layer.is_empty() { "rien".to_owned() } else { layer },
        if detail.is_empty() { "rien".to_owned() } else { detail },
        threads,
        places(Duration::from_micros(u64::from(gap_us)))
    );
}

#[cfg(test)]
mod tests {
    #[test]
    fn threshold_reads_milliseconds_from_20() {
        assert_eq!(super::parse_threshold(Some("1")), 80_000);
        assert_eq!(super::parse_threshold(Some("45")), 45_000);
        assert_eq!(super::parse_threshold(Some("19")), 80_000);
        assert_eq!(super::parse_threshold(None), 80_000);
    }
}
