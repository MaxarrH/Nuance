// Nuance.exe : le lanceur de GTA VI sur PC (build LarpMH). Fenêtre WPF ; la logique (détection, réglage sûr,
// ajustement après chaque partie) reste dans bin\adaptatif.ps1, lancé sans aucune console visible.
// Compilé avec le compilateur C# de .NET Framework 4.8 inclus dans Windows (build.cmd) : rien à installer.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Nuance")]
[assembly: AssemblyDescription("Nuance - GTA VI sur PC, réglé pour ton ordinateur")]
[assembly: AssemblyProduct("Nuance")]
[assembly: AssemblyCompany("LarpMH")]
[assembly: AssemblyCopyright("GPL-3.0-or-later (larp / LarpMH)")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace Nuance
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            Launcher l;
            try { l = new Launcher(args); }
            catch (Exception e) { MessageBox.Show("Nuance n'a pas pu s'ouvrir :\n\n" + e.Message, "Nuance", MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
            return app.Run(l.Win);
        }
    }

    class Launcher
    {
        public Window Win;
        readonly string Here, Bin, Adapt, Ps;
        Dictionary<string, object> Inf;
        string HwArgs = "";
        string MfgFound;   // un MFGUnlocker.dll déjà sur le PC (VODKA...), cherché en arrière-plan sur RTX 20/30
        string Ext;   // autre larp à lancer tel quel (null = Nuance intégré) ; gardé dans larp-choisi.txt
        // Réglé par Nuance (au choix du joueur) : drapeau adaptatif\autres\<id>.regle, suivi <id>.json (dans le dossier de Nuance)
        string ExtDir { get { return Path.Combine(Here, @"adaptatif\autres"); } }
        string ExtId
        {
            get
            {
                using (var md5 = System.Security.Cryptography.MD5.Create())
                    return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(Ext.ToLowerInvariant()))).Replace("-", "").Substring(0, 12).ToLowerInvariant();
            }
        }
        bool ExtManaged { get { return Ext != null && File.Exists(Path.Combine(ExtDir, ExtId + ".regle")); } }
        string ExtArgs { get { return " -Externe -DossierDonnees " + Quote(DataOf(Ext)) + " -EtatFichier " + Quote(Path.Combine(ExtDir, ExtId + ".json")) + " -Partie " + Quote(LogOf(Ext)); } }   // processeur et écran lus directement dans Windows (instantané), donnés au script
        int Level;
        bool Loading;
        Process Game;
        readonly DispatcherTimer SaveTimer = new DispatcherTimer(), GameTimer = new DispatcherTimer();
        bool CaptureLancer, CaptureMaj;
        string TestNvidia, TestImport; // --test-import "source|destination|rapport"
        bool CaptureSaves;
        readonly string Capture, SimCarte, SimVram, SimEcran, TestAncien, TestReprise, CaptureSplash, CaptureChoix;
        static readonly string[] Noms = { "Très fluide", "Fluide", "Léger", "Équilibré", "Net", "Beau", "Très beau", "Maximum" };
        static readonly Dictionary<string, string> Modes = new Dictionary<string, string> {
            { "performance", "Performance" }, { "quality", "Qualité" }, { "ultra performance", "Ultra Performance" },
            { "balanced", "Équilibré" }, { "ultra quality", "Ultra Qualité" }, { "native", "natif (pleine résolution)" } };

        public Launcher(string[] args)
        {
            Here = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            Bin = Path.Combine(Here, "bin");
            Adapt = Path.Combine(Bin, "adaptatif.ps1");
            Ps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"WindowsPowerShell\v1.0\powershell.exe");
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "--capture") Capture = args[i + 1];
                if (args[i] == "--simuler-carte") SimCarte = args[i + 1];
                if (args[i] == "--simuler-vram") SimVram = args[i + 1];
                if (args[i] == "--simuler-ecran") SimEcran = args[i + 1];
                if (args[i] == "--test-ancien") TestAncien = args[i + 1];
                if (args[i] == "--test-reprise") TestReprise = args[i + 1];
                if (args[i] == "--test-nvidia") TestNvidia = args[i + 1];
                if (args[i] == "--test-import") TestImport = args[i + 1];
                if (args[i] == "--capture-sauvegardes") { CaptureChoix = args[i + 1]; CaptureSaves = true; }
                if (args[i] == "--capture-chargement") CaptureSplash = args[i + 1];
                if (args[i] == "--capture-choix") CaptureChoix = args[i + 1];
                if (args[i] == "--capture-maj") { Capture = args[i + 1]; CaptureMaj = true; }
                if (args[i] == "--capture-choix-lancer") { CaptureChoix = args[i + 1]; CaptureLancer = true; }
                if (args[i] == "--simuler-autre-larp") Ext = args[i + 1];
            }
            HwArgs = ReadHwArgs();
            try
            {
                string lc = Path.Combine(Here, "larp-choisi.txt");
                if (File.Exists(lc)) { string x = File.ReadAllText(lc).Trim(); if (x != "" && IsLarpFolder(x)) Ext = x; }
            }
            catch { }
            try { ExtractScripts(); } catch { }
            if (!File.Exists(Adapt)) throw new Exception("bin\\adaptatif.ps1 introuvable : Nuance.exe doit rester dans son dossier, à côté du dossier bin.");
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream("nuance.xaml")) Win = (Window)XamlReader.Load(s);
            using (var s = asm.GetManifestResourceStream("nuance.ico")) Win.Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            Wire();
            Win.Loaded += async (o, e) =>
            {
                if (TestAncien != null)
                {
                    // Vérification sans clic : ce que Nuance trouverait comme ancien larp, puis quitte.
                    var l = await Task.Run(() => FindOldLarps());
                    var lines = l.Select(d => d + " | " + BuildLine(d) + " | cache " + Go(DirSize(CacheOf(d))) + " (" + CacheOf(d) + ") | sauvegardes " + Directory.Exists(Path.Combine(DataOf(d), @"7952987A\saves")) + " | jeu " + GameOf(d)).ToList();
                    File.WriteAllLines(TestAncien, lines, new UTF8Encoding(true));
                    Win.Close(); return;
                }
                if (TestNvidia != null)
                {
                    // Vérification : télécharge les fichiers NVIDIA dans <dossier>\bin et écrit le résultat, puis quitte.
                    var w = new System.Diagnostics.Stopwatch(); w.Start();
                    NvRoot = Path.Combine(TestNvidia, "bin");
                    var lines = new List<string>();
                    string why = await GetNvidiaFiles(t => lines.Add(w.ElapsedMilliseconds + " ms : " + t));
                    lines.Add("resultat : " + (why ?? "OK") + " en " + w.ElapsedMilliseconds + " ms ; complet : " + NvidiaFilesOk());
                    File.WriteAllLines(Path.Combine(TestNvidia, "test-nvidia.txt"), lines, new UTF8Encoding(true));
                    Win.Close(); return;
                }
                if (TestImport != null)
                {
                    // Vérification sans clic : importe les sauvegardes de <source> vers le larp <destination>, écrit le rapport, puis quitte.
                    var a = TestImport.Split('|');
                    string r = await Task.Run(() => ImportSaves(SavesRoot(a[0]), Path.Combine(DataOf(a[1]), "7952987A"), Path.GetFileName(a[1])));
                    File.WriteAllText(a[2], r, new UTF8Encoding(true));
                    Win.Close(); return;
                }
                if (TestReprise != null)
                {
                    // Vérification sans clic : reprend l'ancien larp donné (copie), écrit le rapport, puis quitte.
                    var rep = new List<string>();
                    await TakeOverFrom(TestReprise, rep);
                    File.WriteAllLines(Path.Combine(Here, "test-reprise.txt"), rep, new UTF8Encoding(true));
                    Win.Close(); return;
                }
                if (CaptureSplash != null)
                {
                    ((TranslateTransform)E<Border>("Bar").RenderTransform).X = 130;
                    DoCapture(CaptureSplash); return;
                }
                if (CaptureChoix != null)
                {
                    var l = await Task.Run(() => FindOldLarps());
                    if (CaptureSaves) l = l.Where(d => SavesRoot(d) != null).ToList();
                    ChooseOldLarp(l, CaptureChoix, CaptureLancer, Ext ?? Integre, CaptureSaves); Win.Close(); return;
                }
                var clock = Stopwatch.StartNew();
                if (Capture == null) StartBar();
                await Refresh();
                if (Capture != null)
                {
                    E<Grid>("Splash").Visibility = Visibility.Collapsed;
                    if (CaptureMaj) { ShowUpdate("Nuance 1.0.1 est disponible (tu as la 1.0.0)", "Exemple : la génération d'images DLSS de VODKA est reprise quand Nuance le lance.", "Mettre à jour", null); Win.UpdateLayout(); }
                    DoCapture(Capture); return;
                }
                // un court minimum pour que l'écran de chargement ne clignote pas
                if (clock.ElapsedMilliseconds < 700) await Task.Delay(700 - (int)clock.ElapsedMilliseconds);
                HideSplash();
                // recherche d'un MFGUnlocker.dll en arrière-plan (seulement utile sur RTX 20/30) : ne retarde pas l'ouverture
                string fam0 = Inf != null ? S(Inf["famille"]) : "";
                await CheckUpdate();   // mise à jour disponible ? (rien n'est installé sans un clic)
                if (fam0 == "rtx30" || fam0 == "rtx20") { MfgFound = await Task.Run(() => FindMfgDll(FindOldLarps())); PaintMfg(); }
            };
            if (Capture != null || TestAncien != null || TestReprise != null || CaptureSplash != null || CaptureChoix != null) { Win.WindowStartupLocation = WindowStartupLocation.Manual; Win.Left = -3000; Win.Top = 0; Win.ShowActivated = false; }
        }

        // ------------------------------------------------------------ matériel lu directement (sans WMI, qui prend ~1 s)
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
            public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [StructLayout(LayoutKind.Sequential)] struct SLPI { public UIntPtr Mask; public int Relationship; public long A; public long B; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformation(IntPtr buffer, ref uint length);
        static int PhysicalCores()
        {
            uint len = 0; GetLogicalProcessorInformation(IntPtr.Zero, ref len);
            if (len == 0) return 0;
            IntPtr buf = Marshal.AllocHGlobal((int)len);
            try
            {
                if (!GetLogicalProcessorInformation(buf, ref len)) return 0;
                int size = Marshal.SizeOf(typeof(SLPI)), n = 0;
                for (int off = 0; off + size <= len; off += size)
                    if (((SLPI)Marshal.PtrToStructure(new IntPtr(buf.ToInt64() + off), typeof(SLPI))).Relationship == 0) n++;
                return n;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        static string ReadHwArgs()
        {
            var a = new StringBuilder();
            try
            {
                using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
                {
                    string name = k == null ? null : k.GetValue("ProcessorNameString") as string;
                    int cores = PhysicalCores(), threads = Environment.ProcessorCount;
                    if (!string.IsNullOrWhiteSpace(name) && cores > 0) a.Append(" -Processeur " + Quote(name.Trim()) + " -Coeurs " + cores + " -Fils " + threads);
                }
            }
            catch { }
            try
            {
                var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(null, -1, ref d) && d.dmPelsWidth > 0) a.Append(" -Ecran " + d.dmPelsWidth + "x" + d.dmPelsHeight + " -Hz " + d.dmDisplayFrequency);
            }
            catch { }
            return a.ToString();
        }

        // ------------------------------------------------------------ scripts de Nuance (dans l'exe)
        // adaptatif.ps1, lancer-autre.ps1 et installer.ps1 voyagent dans Nuance.exe : mettre l'exe à jour met tout Nuance
        // à jour. Au démarrage, ceux de bin\ sont réécrits s'ils manquent ou diffèrent.
        void ExtractScripts()
        {
            var asm = Assembly.GetExecutingAssembly();
            foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith("script.")))
            {
                byte[] want;
                using (var st = asm.GetManifestResourceStream(res)) using (var ms = new MemoryStream()) { st.CopyTo(ms); want = ms.ToArray(); }
                string target = Path.Combine(Bin, res.Substring("script.".Length));
                if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(want)) continue;
                Directory.CreateDirectory(Bin);
                string tmp = target + ".nouveau";
                File.WriteAllBytes(tmp, want);
                if (File.Exists(target)) File.Delete(target);
                File.Move(tmp, target);
            }
        }

        // ------------------------------------------------------------ fichiers NVIDIA officiels (comme VODKA)
        // Nuance ne les fournit pas : il les télécharge depuis le GitHub de NVIDIA et vérifie chaque fichier par son empreinte
        // SHA-256 (les mêmes que celles de VODKA, scripts/get-runtimes.ps1). Streamline : seulement les fichiers utiles,
        // lus directement dans le kit officiel (~10 Mo au lieu de 276 Mo) ; sinon le kit entier.
        const string DlssBase = "https://github.com/NVIDIA/DLSS/raw/9981c6350dc58c0ce21f024fd65e31e851c31689/";
        const string SlKit = "https://github.com/NVIDIA-RTX/Streamline/releases/download/v2.14.16/streamline-sdk-v2.14.16.zip";
        static readonly string[][] DlssFiles = {
            new[] { "lib/Windows_x86_64/rel/nvngx_dlss.dll", @"dlss\nvngx_dlss.dll", "d00b5b0ab29c3ca101b70c3a5ecb3a01b7ef33766a3383a28a18623083e6123e" },
            new[] { "lib/Windows_x86_64/rel/nvngx_dlssd.dll", @"dlss\nvngx_dlssd.dll", "b49435ae346f227feafe7bbe937d88277ea0ee7323975ec06488f377fdb46cee" },
            new[] { "LICENSE.txt", @"dlss\LICENSE-DLSS.txt", "d4216e39ebef5f9b50a6712ebb37beeb5379862a67733a9999c651f21592aaf0" },
        };
        static readonly string[][] SlFiles = {
            new[] { "bin/x64/sl.interposer.dll", @"streamline\sl.interposer.dll", "b1d7395aebd7b9722841d64dcf7433680020b6a8e421f851c16d5ba0c2182edf" },
            new[] { "bin/x64/sl.common.dll", @"streamline\sl.common.dll", "38eea3b4209afc455636ea372b5933d65fcc13becec6c84d101dcfc4d8648f75" },
            new[] { "bin/x64/sl.dlss_g.dll", @"streamline\sl.dlss_g.dll", "3ed9538df724993bea8a050195a6a78b9c8c8a566d5b05ade477aab3c390e90f" },
            new[] { "bin/x64/sl.reflex.dll", @"streamline\sl.reflex.dll", "443577e869352436ff7ec8f4d9c90418d3e95368436ce219261e0f4f07a38122" },
            new[] { "bin/x64/sl.pcl.dll", @"streamline\sl.pcl.dll", "5698c38e722318681f215c9fe68e45b9bedd51378acc699d8eee26e961e57770" },
            new[] { "bin/x64/nvngx_dlssg.dll", @"streamline\nvngx_dlssg.dll", "8d59d49b36410dd6b62fef2503a5871d347415bd85d943fa0848563a95dd50c7" },
            new[] { "license.txt", @"streamline\license.txt", "7b6f23e7d6f3ad6292f9308d2b42cdc3d82ae4e9b2abb55f230279d83bedd43d" },
            new[] { "3rd-party-licenses.md", @"streamline\3rd-party-licenses.md", "cb251639994465f31d2178c16acedf1ff4f9cef1c370a09782ed36d4c86c1dca" },
            new[] { "bin/x64/nvngx_dlss.license.txt", @"streamline\nvngx_dlss.license.txt", "3027f23ca5a46dd9cb8183fbd522983a86f64d7daac5982912bf9f214671f294" },
            new[] { "bin/x64/reflex.license.txt", @"streamline\reflex.license.txt", "ebf83c07fb3b2939908c3795d887afde3161c89a28ba391724efc784ce1bdabe" },
        };
        string NvRoot; // dossier bin visé (test) ; sinon celui de Nuance
        string NB { get { return NvRoot ?? Bin; } }
        static string Sha256(byte[] b) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
        static string Sha256File(string f) { using (var h = System.Security.Cryptography.SHA256.Create()) using (var st = File.OpenRead(f)) return BitConverter.ToString(h.ComputeHash(st)).Replace("-", "").ToLowerInvariant(); }
        bool NvidiaFilesOk()
        {
            return DlssFiles.Concat(SlFiles).All(f => File.Exists(Path.Combine(NB, f[1])))
                && File.Exists(Path.Combine(NB, @"dlss\nvngx_dlssg.dll"));
        }
        static HttpWebRequest Req(string url, long from, long to)
        {
            var r = (HttpWebRequest)WebRequest.Create(url);
            r.UserAgent = "Nuance-lanceur"; r.AllowAutoRedirect = true; r.Timeout = 60000; r.ReadWriteTimeout = 120000;
            if (from >= 0) r.AddRange(from, to); else if (to > 0) r.AddRange(-to);
            return r;
        }
        static byte[] Fetch(string url, long from, long to, out long total)
        {
            using (var resp = (HttpWebResponse)Req(url, from, to).GetResponse())
            using (var st = resp.GetResponseStream()) using (var ms = new MemoryStream())
            {
                total = -1;
                var cr = resp.Headers["Content-Range"];
                if (cr != null && cr.Contains("/")) long.TryParse(cr.Substring(cr.LastIndexOf('/') + 1), out total);
                if ((from >= 0 || to > 0) && resp.StatusCode != HttpStatusCode.PartialContent) throw new Exception("pas de lecture partielle");
                st.CopyTo(ms); return ms.ToArray();
            }
        }
        static void Save(string target, byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            string tmp = target + ".nouveau"; File.WriteAllBytes(tmp, data);
            if (File.Exists(target)) File.Delete(target);
            File.Move(tmp, target);
        }
        // « bin/x64/a.dll » ou « dossier-du-kit/bin/x64/a.dll » (un seul dossier de tête), pas un fichier du même nom ailleurs
        static bool SameEntry(string name, string w)
        {
            name = name.Replace('\\', '/');
            if (name == w) return true;
            int i = name.IndexOf('/');
            return i > 0 && name.Substring(i + 1) == w;
        }
        // Lit seulement les fichiers voulus dans un zip distant (lecture partielle HTTP) : fin du zip, répertoire central, puis chaque fichier.
        static Dictionary<string, byte[]> RemoteZip(string url, IEnumerable<string> wanted)
        {
            long total;
            Fetch(url, 0, 0, out total); // 1 octet : donne la taille totale (Content-Range)
            if (total <= 0) throw new Exception("taille du kit inconnue");
            long t0 = Math.Max(0, total - 65557), t2;
            byte[] tail = Fetch(url, t0, total - 1, out t2);
            int e = -1;
            for (int i = tail.Length - 22; i >= 0; i--) if (BitConverter.ToUInt32(tail, i) == 0x06054b50) { e = i; break; }
            if (e < 0) throw new Exception("fin du zip introuvable");
            long cdSize = BitConverter.ToUInt32(tail, e + 12), cdOff = BitConverter.ToUInt32(tail, e + 16);
            if (cdOff == 0xFFFFFFFF || cdSize == 0xFFFFFFFF) throw new Exception("zip64");
            long tailStart = total - tail.Length;
            byte[] cd = cdOff >= tailStart ? tail.Skip((int)(cdOff - tailStart)).Take((int)cdSize).ToArray() : Fetch(url, cdOff, cdOff + cdSize - 1, out total);
            var want = new HashSet<string>(wanted);
            var found = new Dictionary<string, long[]>();
            for (int p = 0; p + 46 <= cd.Length && BitConverter.ToUInt32(cd, p) == 0x02014b50;)
            {
                int method = BitConverter.ToUInt16(cd, p + 10); long csize = BitConverter.ToUInt32(cd, p + 20);
                int nl = BitConverter.ToUInt16(cd, p + 28), xl = BitConverter.ToUInt16(cd, p + 30), cl = BitConverter.ToUInt16(cd, p + 32);
                long lho = BitConverter.ToUInt32(cd, p + 42);
                string name = Encoding.UTF8.GetString(cd, p + 46, nl).Replace('\\', '/');
                foreach (var w in want) if (SameEntry(name, w)) found[w] = new long[] { method, csize, lho };
                p += 46 + nl + xl + cl;
            }
            var res = new Dictionary<string, byte[]>();
            foreach (var w in want)
            {
                if (!found.ContainsKey(w)) throw new Exception("fichier absent du kit : " + w);
                long[] f = found[w];
                byte[] lh = Fetch(url, f[2], f[2] + 29, out total);
                long data = f[2] + 30 + BitConverter.ToUInt16(lh, 26) + BitConverter.ToUInt16(lh, 28);
                byte[] raw = f[1] > 0 ? Fetch(url, data, data + f[1] - 1, out total) : new byte[0];
                if (f[0] == 0) res[w] = raw;
                else if (f[0] == 8) using (var ds = new DeflateStream(new MemoryStream(raw), CompressionMode.Decompress)) using (var ms = new MemoryStream()) { ds.CopyTo(ms); res[w] = ms.ToArray(); }
                else throw new Exception("compression inconnue");
            }
            return res;
        }
        // Télécharge ce qui manque ; renvoie null si tout va bien, sinon la raison.
        async Task<string> GetNvidiaFiles(Action<string> say)
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                // 1. DLSS (fichiers du dépôt NVIDIA/DLSS)
                foreach (var f in DlssFiles)
                {
                    string target = Path.Combine(NB, f[1]);
                    if (File.Exists(target) && Sha256File(target) == f[2]) continue;
                    say("Fichiers NVIDIA : " + Path.GetFileName(f[0]) + "…");
                    long t; byte[] b = await Task.Run(() => Fetch(DlssBase + f[0], -1, 0, out t));
                    if (Sha256(b) != f[2]) return "empreinte incorrecte pour " + f[0];
                    Save(target, b);
                }
                // 2. Streamline (dans le kit officiel)
                var miss = SlFiles.Where(f => !(File.Exists(Path.Combine(NB, f[1])) && Sha256File(Path.Combine(NB, f[1])) == f[2])).ToList();
                if (miss.Count > 0)
                {
                    say("Fichiers NVIDIA : Streamline (lecture dans le kit officiel)…");
                    Dictionary<string, byte[]> got = null;
                    try { got = await Task.Run(() => RemoteZip(SlKit, miss.Select(f => f[0]))); }
                    catch (Exception x) { got = null; say("Fichiers NVIDIA : lecture partielle impossible (" + x.Message + ")"); }
                    if (got == null)
                    {
                        // repli : le kit entier (276 Mo), une seule fois
                        say("Fichiers NVIDIA : téléchargement du kit Streamline complet (276 Mo)…");
                        string tmp = Path.Combine(Here, "streamline-kit.zip.part");
                        using (var wc = new WebClient()) { wc.Headers[HttpRequestHeader.UserAgent] = "Nuance-lanceur"; int last = -1; wc.DownloadProgressChanged += (o, e2) => { if (e2.ProgressPercentage != last) { last = e2.ProgressPercentage; say("Fichiers NVIDIA : kit Streamline " + last + " %"); } }; await wc.DownloadFileTaskAsync(new Uri(SlKit), tmp); }
                        got = new Dictionary<string, byte[]>();
                        using (var z = ZipFile.OpenRead(tmp))
                            foreach (var f in miss)
                            {
                                var en = z.Entries.FirstOrDefault(x => SameEntry(x.FullName, f[0]));
                                if (en == null) continue;
                                using (var st = en.Open()) using (var ms = new MemoryStream()) { st.CopyTo(ms); got[f[0]] = ms.ToArray(); }
                            }
                        File.Delete(tmp);
                    }
                    foreach (var f in miss)
                    {
                        if (!got.ContainsKey(f[0])) return "fichier absent du kit : " + f[0];
                        if (Sha256(got[f[0]]) != f[2]) return "empreinte incorrecte pour " + f[0];
                        Save(Path.Combine(NB, f[1]), got[f[0]]);
                    }
                }
                // le modèle de génération d'images sert aussi au chemin « ngx » de larp (dossier dlss)
                string g = Path.Combine(NB, @"dlss\nvngx_dlssg.dll"), gs = Path.Combine(NB, @"streamline\nvngx_dlssg.dll");
                if (!File.Exists(g) || Sha256File(g) != SlFiles[5][2]) File.Copy(gs, g, true);
                return null;
            }
            catch (Exception x) { return x.Message; }
        }

        // ------------------------------------------------------------ mises à jour (GitHub, dépôt public MaxarrH/Nuance)
        const string ReleaseApi = "https://api.github.com/repos/MaxarrH/Nuance/releases/latest";
        Action UpdateAction;
        static string WebGet(string url)
        {
            using (var wc = new WebClient())
            {
                wc.Headers[HttpRequestHeader.UserAgent] = "Nuance-lanceur";
                wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                wc.Encoding = Encoding.UTF8;
                return wc.DownloadString(url);
            }
        }
        static Version CurrentVersion() { return Assembly.GetExecutingAssembly().GetName().Version; }
        int InstalledPackage()
        {
            try { var f = Path.Combine(Here, "PAQUET.txt"); int n; if (File.Exists(f) && int.TryParse(File.ReadAllText(f).Trim(), out n)) return n; } catch { }
            return 1;
        }
        // Regarde, sans rien installer, s'il existe une version plus récente ; en cas de souci (pas d'Internet...), ne dit rien.
        async Task CheckUpdate()
        {
            if (File.Exists(Path.Combine(Here, "pas-de-mise-a-jour.txt"))) return;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var rel = await Task.Run(() => (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(WebGet(ReleaseApi)));
                var assets = rel.ContainsKey("assets") ? rel["assets"] as object[] : null;
                if (assets == null) return;
                Func<string, string> urlOf = name => assets.Select(a => a as Dictionary<string, object>).Where(a => a != null && S(a["name"]) == name).Select(a => S(a["browser_download_url"])).FirstOrDefault();
                string majUrl = urlOf("nuance-maj.json"), exeUrl = urlOf("Nuance.exe");
                if (majUrl == null) return;
                var maj = await Task.Run(() => (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(WebGet(majUrl)));
                var neu = new Version(S(maj["version"]));
                int paquet = maj.ContainsKey("paquet") ? I(maj["paquet"]) : 1;
                string notes = maj.ContainsKey("notes") ? S(maj["notes"]) : "";
                if (paquet > InstalledPackage())
                {
                    string page = maj.ContainsKey("paquetPage") ? S(maj["paquetPage"]) : "";
                    ShowUpdate("Nouvelle version complète de Nuance (paquet " + paquet + ")",
                        (notes != "" ? notes + " " : "") + "Elle change aussi le jeu lui-même : télécharge le .zip complet sur GitHub (ton compte doit être invité).",
                        "Ouvrir la page", () => { if (page.StartsWith("https://github.com/")) Process.Start(page); });
                }
                else if (neu > CurrentVersion() && exeUrl != null && maj.ContainsKey("sha256"))
                {
                    string sha = S(maj["sha256"]).ToLowerInvariant();
                    ShowUpdate("Nuance " + neu.ToString(3) + " est disponible (tu as la " + CurrentVersion().ToString(3) + ")",
                        notes != "" ? notes : "Améliorations du lanceur.", "Mettre à jour", async () => await SelfUpdate(exeUrl, sha, neu));
                }
            }
            catch { }
        }
        void ShowUpdate(string title, string text, string button, Action act)
        {
            Tb("UpdateTitle").Text = title; Tb("UpdateText").Text = text;
            E<Button>("BtnUpdate").Content = button; UpdateAction = act;
            var bar = E<Border>("UpdateBar");
            if (bar.Visibility != Visibility.Visible) { bar.Visibility = Visibility.Visible; Win.Height += 74; }
        }
        void HideUpdate()
        {
            var bar = E<Border>("UpdateBar");
            if (bar.Visibility == Visibility.Visible) { bar.Visibility = Visibility.Collapsed; Win.Height -= 74; }
        }
        // Télécharge le nouvel exe depuis github.com, vérifie son empreinte SHA-256, garde l'ancien (Nuance.old.exe) et redémarre.
        async Task SelfUpdate(string url, string sha, Version neu)
        {
            if (!url.StartsWith("https://github.com/")) { Tell("Adresse de mise à jour refusée (pas github.com).", MessageBoxImage.Warning); return; }
            if (Game != null) { Tell("Ferme d'abord le jeu."); return; }
            string exe = Assembly.GetExecutingAssembly().Location, neuf = Path.Combine(Here, "Nuance.new.exe"), vieux = Path.Combine(Here, "Nuance.old.exe");
            E<Button>("BtnUpdate").IsEnabled = false; Tb("UpdateText").Text = "Téléchargement…";
            try
            {
                using (var wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "Nuance-lanceur";
                    wc.DownloadProgressChanged += (o, e) => Tb("UpdateText").Text = "Téléchargement… " + e.ProgressPercentage + " %";
                    await wc.DownloadFileTaskAsync(new Uri(url), neuf);
                }
                string got;
                using (var h = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(neuf))
                    got = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                if (got != sha)
                {
                    File.Delete(neuf);
                    Tell("La mise à jour téléchargée ne correspond pas à son empreinte : elle n'est pas installée (rien n'a changé).", MessageBoxImage.Warning);
                    E<Button>("BtnUpdate").IsEnabled = true; return;
                }
                if (File.Exists(vieux)) File.Delete(vieux);
                File.Move(exe, vieux);
                File.Move(neuf, exe);
                Process.Start(exe);
                Application.Current.Shutdown();
            }
            catch (Exception x)
            {
                try { if (!File.Exists(exe) && File.Exists(vieux)) File.Move(vieux, exe); } catch { }
                Tell("La mise à jour n'a pas pu se faire : " + x.Message + "\nNuance continue avec la version actuelle.", MessageBoxImage.Warning);
                E<Button>("BtnUpdate").IsEnabled = true;
            }
        }

        // ------------------------------------------------------------ accès aux éléments
        T E<T>(string name) where T : class { return Win.FindName(name) as T; }
        TextBlock Tb(string n) { return E<TextBlock>(n); }
        static Brush Hex(string h) { return (Brush)new BrushConverter().ConvertFromString(h); }
        static string S(object o) { return o == null ? "" : Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture); }
        static int I(object o) { return o == null ? 0 : Convert.ToInt32(o); }
        static bool B(object o) { return o != null && Convert.ToBoolean(o); }
        Dictionary<string, object> D(object o) { return o as Dictionary<string, object>; }

        // ------------------------------------------------------------ scripts, sans console
        static string Quote(string s) { return "'" + s.Replace("'", "''") + "'"; }
        string RunAdapt(string args)
        {
            if (ExtManaged && !args.Contains("-AnalyseSeule")) args += ExtArgs;
            if (!args.StartsWith("-Reinitialiser") && (SimCarte == null || !args.Contains("-Ecran"))) args += HwArgs;
            var psi = new ProcessStartInfo(Ps, "-NoProfile -ExecutionPolicy Bypass -Command \"[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; & " + Quote(Adapt).Replace("\"", "\\\"") + " " + args.Replace("\"", "\\\"") + "\"");
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
            psi.StandardOutputEncoding = Encoding.UTF8; psi.WorkingDirectory = Here;
            using (var p = Process.Start(psi))
            {
                var err = p.StandardError.ReadToEndAsync();
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return o;
            }
        }
        Task<string> RunAdaptAsync(string args) { return Task.Run(() => RunAdapt(args)); }
        static string RunHidden(string exe, string args, string dir)
        {
            var psi = new ProcessStartInfo(exe, args);
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true; psi.WorkingDirectory = dir;
            using (var p = Process.Start(psi))
            {
                var err = p.StandardError.ReadToEndAsync();
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return o + err.Result;
            }
        }

        // ------------------------------------------------------------ écran de chargement
        void StartBar()
        {
            var tt = (TranslateTransform)E<Border>("Bar").RenderTransform;
            var a = new DoubleAnimation(-120, 380, TimeSpan.FromMilliseconds(1150));
            a.RepeatBehavior = RepeatBehavior.Forever;
            a.EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut };
            tt.BeginAnimation(TranslateTransform.XProperty, a);
        }
        void ShowSplash(string text, string sub)
        {
            var sp = E<Grid>("Splash");
            Tb("SplashText").Text = text; Tb("SplashSub").Text = sub;
            sp.BeginAnimation(UIElement.OpacityProperty, null);
            sp.Opacity = 1; sp.Visibility = Visibility.Visible;
            StartBar();
        }
        void HideSplash()
        {
            var sp = E<Grid>("Splash");
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(260));
            fade.EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut };
            fade.Completed += (o, e) =>
            {
                sp.Visibility = Visibility.Collapsed;
                ((TranslateTransform)E<Border>("Bar").RenderTransform).BeginAnimation(TranslateTransform.XProperty, null);
            };
            sp.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        // ------------------------------------------------------------ affichage
        async Task Refresh()
        {
            Loading = true;
            string args = "-Infos";
            if (SimCarte != null) args += " -Carte " + Quote(SimCarte) + " -VramMo " + (SimVram ?? "0") + (SimEcran != null ? " -Ecran " + SimEcran : "");
            Task<string> extTask = null;
            string extLog = Ext != null ? LogOf(Ext) : null;
            if (extLog != null && File.Exists(extLog) && !ExtManaged) extTask = RunAdaptAsync("-AnalyseSeule -Journal " + Quote(extLog));
            string json = await RunAdaptAsync(args);
            int at = json.IndexOf('{');
            if (at < 0) { Tell("Nuance n'a pas pu lire ton PC :\n\n" + json, MessageBoxImage.Error); Loading = false; return; }
            Inf = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json.Substring(at));
            var p = D(Inf["pc"]);
            string carte = Regex.Replace(Regex.Replace(S(p["carte"]), "NVIDIA GeForce ", ""), "AMD Radeon ", "Radeon ");
            Tb("PcGpu").Text = carte + " · " + Math.Round(I(p["vramMo"]) / 1024.0) + " Go";
            string cpu = Regex.Replace(Regex.Replace(S(p["cpu"]), @"\(R\)|\(TM\)|CPU|Processor|\d+-Core|@.*$", ""), @"\s+", " ").Trim();
            Tb("PcCpu").Text = cpu + " · " + I(p["coeurs"]) + " cœurs";
            Tb("PcRam").Text = I(p["ramGo"]) + " Go";
            Tb("PcScreen").Text = I(p["ecranL"]) + " × " + I(p["ecranH"]) + (I(p["hz"]) > 0 ? " · " + I(p["hz"]) + " Hz" : "");
            string disk = S(p["disque"]);
            Tb("PcDisk").Text = disk.Contains("SSD") ? disk + " ✓" : disk.Contains("HDD") ? "Disque dur : lent pour ce jeu" : (S(Inf["dossierJeu"]) != "" ? "inconnu" : "choisis d'abord le dossier du jeu");
            string fam = S(Inf["famille"]);
            var badge = E<Border>("PcBadge"); var bt = Tb("PcBadgeText");
            bool rt = !p.ContainsKey("rt") || B(p["rt"]);
            string genAmd = p.ContainsKey("generation") ? S(p["generation"]) : "";
            if (p.ContainsKey("integree") && B(p["integree"])) { badge.Background = Hex("#3A1A1A"); bt.Foreground = Hex("#FF8A8A"); bt.Text = "⚠ Seule la carte graphique intégrée au processeur a été trouvée : le jeu risque de ne pas tourner."; }
            else if (fam == "amd" && !rt) { badge.Background = Hex("#3A1A1A"); bt.Foreground = Hex("#FF8A8A"); bt.Text = "⚠ Carte AMD sans ray tracing" + (genAmd != "" ? " (" + genAmd + ")" : "") + " : larp ne lance pas le jeu sur cette carte. Il faut une Radeon RX 6000 ou plus récente."; }
            else if (fam == "amd" && Inf.ContainsKey("buildAmd") && B(Inf["buildAmd"]) && B(Inf["mesuree"])) { badge.Background = Hex("#17321F"); bt.Foreground = Hex("#7EE2A0"); bt.Text = "✓ Radeon mesurée dans ce jeu (profil Best Balance, RX 7900 XTX) : build AMD de Nuance, réglage recommandé vérifié."; }
            else if (fam == "amd" && Inf.ContainsKey("buildAmd") && B(Inf["buildAmd"])) { badge.Background = Hex("#1E2433"); bt.Foreground = Hex("#A9C7FF"); bt.Text = "Carte AMD Radeon" + (genAmd != "" ? " (" + genAmd + ")" : "") + " : build AMD de Nuance (larp 4.6 AMD). Réglage estimé pour cette carte (mesuré seulement sur RX 7900 XTX) ; Nuance le corrige après tes parties si besoin."; }
            else if (fam == "amd") { badge.Background = Hex("#3A2A12"); bt.Foreground = Hex("#FFC46B"); bt.Text = "Carte AMD Radeon" + (genAmd != "" ? " (" + genAmd + ")" : "") + " : FSR pour l'image et la génération d'images. Ce build de larp n'a pas encore été vérifié sur Radeon : l'image peut avoir des défauts."; }
            else if (fam == "intel" || fam == "autre") { badge.Background = Hex("#3A2A12"); bt.Foreground = Hex("#FFC46B"); bt.Text = "⚠ Carte non NVIDIA : ce build est fait pour NVIDIA. Il démarre, mais l'image peut avoir des défauts."; }
            else if (fam == "gtx") { badge.Background = Hex("#3A1A1A"); bt.Foreground = Hex("#FF8A8A"); bt.Text = "⚠ Carte sans ray tracing : le jeu risque de ne pas tourner."; }
            else if (B(Inf["mesuree"])) { badge.Background = Hex("#17321F"); bt.Foreground = Hex("#7EE2A0"); bt.Text = "✓ Carte mesurée dans ce jeu : réglage recommandé vérifié."; }
            else { badge.Background = Hex("#1E2433"); bt.Foreground = Hex("#A9C7FF"); bt.Text = "Réglage recommandé estimé avec une marge de sécurité. Nuance le corrige après tes parties si besoin."; }
            if (disk.Contains("HDD")) bt.Text += " Conseil : installe le jeu sur un SSD (moins d'accrocs).";
            PaintSegs(I(Inf["niveau"]));
            E<CheckBox>("AutoUp").IsChecked = B(Inf["monter"]);
            // distance d'affichage et attente des pipelines (ajustées partie après partie)
            bool distOn = Inf.ContainsKey("distanceAuto") && B(Inf["distanceAuto"]);
            E<CheckBox>("DistAuto").IsChecked = distOn;
            string lod = Inf.ContainsKey("lod") ? S(Inf["lod"]) : "1";
            var dsr = (System.Windows.Documents.Run)Win.FindName("DistState");
            dsr.Text = !distOn ? "\ncoupé : distance d'origine du jeu" : lod == "0.5" ? "\nen ce moment : réduite à 50 %" : lod == "0.75" ? "\nen ce moment : réduite à 75 %" : "\nen ce moment : normale";
            PaintMfg();
            int att = Inf.ContainsKey("attente") ? I(Inf["attente"]) : 3;
            Tb("AutoNote").Text = "Si le jeu ralentit, Nuance redescend d'un cran tout seul. Attente des pipelines : " + att + " ms (ajustée tout seul, de 2 à 5 ms).";
            if (Inf.ContainsKey("attenteFixe") && I(Inf["attenteFixe"]) > 0) Tb("AutoNote").Text = "Si le jeu ralentit, Nuance redescend d'un cran tout seul. Attente des pipelines : " + I(Inf["attenteFixe"]) + " ms (fixée par le profil Best Balance).";
            if (Ext != null) Tb("AutoNote").Text = "Si le jeu ralentit, Nuance redescend d'un cran tout seul. Attente des pipelines : " + (IsVodka(Ext) ? "VODKA prépare ses pipelines à sa façon." : "fixée par le lanceur de ce larp.");
            ShowLevel(I(Inf["niveau"]));
            // dernière partie
            var h = Inf["historique"] as object[];
            var big = Tb("LastBig"); var lt = Tb("LastText");
            if (h == null || h.Length == 0) { big.Text = "Pas encore jouée"; big.Foreground = Hex("#E8EAF0"); lt.Text = "Lance une partie : Nuance te dira ici si c'était fluide."; }
            else
            {
                string last = S(h[h.Length - 1]);
                var m = Regex.Match(last, @"tenues (\d+) %");
                string pct = m.Success ? m.Groups[1].Value : "?";
                if (last.Contains("PLANTAGE")) { big.Text = "⚠ La carte a planté"; big.Foreground = Hex("#FF8A8A"); lt.Text = "Nuance est redescendu d'un cran et ne remontera plus à celui-là."; }
                else if (last.Contains("trop courte") || last.Contains("premiere partie")) { big.Text = "Partie non comptée"; big.Foreground = Hex("#E8EAF0"); lt.Text = last.Contains("premiere") ? "La première partie sert à préparer les shaders : elle ne compte pas." : "Moins de 3 minutes dans le monde : rien n'a changé."; }
                else if (last.Contains("plus bas")) { big.Text = "⚠ Ça a ralenti"; big.Foreground = Hex("#FFC46B"); lt.Text = "Fluide " + pct + " % du temps. Nuance est redescendu d'un cran pour la prochaine partie."; }
                else if (last.Contains("processeur")) { big.Text = "⚠ Quelques ralentissements"; big.Foreground = Hex("#FFC46B"); lt.Text = "Fluide " + pct + " % du temps. C'est le processeur qui limite : baisser l'image n'aiderait pas."; }
                else { big.Text = "✓ Fluide"; big.Foreground = Hex("#7EE2A0"); lt.Text = "30 images/s tenues " + pct + " % du temps." + (last.Contains("plus haut") ? " Nuance monte d'un cran." : ""); }
            }
            string dir = S(Inf["dossierJeu"]);
            Tb("GameDir").Text = (dir != "" ? "Jeu : " + dir : "Jeu : pas encore choisi")
                + (B(Inf["cachePartage"]) ? "   ·   Shaders partagés avec " + S(Inf["cache"]) : "");
            string genTxt = Regex.Replace(Regex.Replace(S(Inf["generation"]), "^dlss", "DLSS"), "^fsr", "FSR");
            if (Ext == null)
            {
                Tb("LarpName").Text = "Nuance (intégré)";
                Tb("Chip").Text = (Inf.ContainsKey("buildAmd") && B(Inf["buildAmd"]) ? "build AMD · larp 4.6 AMD" : "build LarpMH · base v1.3.0") + " · génération " + genTxt + " · réglages sûrs";
                SetQualityEnabled(true);
            }
            else
            {
                bool managed = ExtManaged;
                Tb("LarpName").Text = Path.GetFileName(Ext) + (IsVodka(Ext) ? "  (VODKA)" : "");
                string bl = BuildLine(Ext); if (bl.Length > 60) bl = bl.Substring(0, 60) + "…";
                Tb("Chip").Text = (bl != "" ? bl + " · " : "") + (managed ? "réglé par Nuance" : "ses propres réglages");
                SetQualityEnabled(managed);
                string eg = GameOf(Ext);
                Tb("GameDir").Text = "Jeu : " + (eg != "" ? eg : "pas réglé") + "   ·   sauvegardes et shaders de " + Path.GetFileName(Ext);
                if (managed) Tb("SafeText").Text += " Copie de ses réglages d'origine gardée.";
            }
            var bm = E<Button>("BtnManage");
            bm.Visibility = Ext != null ? Visibility.Visible : Visibility.Collapsed;
            bm.Content = ExtManaged ? "Rendre ses réglages" : "Régler avec Nuance";
            bm.ToolTip = ExtManaged ? "Arrêter : remettre la copie de ses réglages d'origine" : "Laisser Nuance écrire une valeur sûre dans ses réglages (copie gardée)";
            E<Button>("BtnReco").Content = Ext != null ? "★  Recommandé" : "★  Réglages recommandés";
            E<Button>("BtnDir").IsEnabled = Ext == null;
            if (Ext != null && !ExtManaged)
            {
                // dernière partie de CE larp (lue sans rien changer)
                var big2 = Tb("LastBig"); var lt2 = Tb("LastText");
                Dictionary<string, object> a = null;
                if (extTask != null) { string aj = await extTask; int k = aj.IndexOf('{'); if (k >= 0) try { a = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(aj.Substring(k)); } catch { } }
                if (a == null || !a.ContainsKey("minutes")) { big2.Text = "Pas encore jouée"; big2.Foreground = Hex("#E8EAF0"); lt2.Text = "Aucune partie de ce larp à lire."; }
                else
                {
                    double min = Convert.ToDouble(a["minutes"]); int tenu = I(a["tenu"]); double p10 = Convert.ToDouble(a["p10"]);
                    string when = "Partie du " + S(a["quand"]) + " : ";
                    if (B(a["crash"])) { big2.Text = "⚠ La carte a planté"; big2.Foreground = Hex("#FF8A8A"); lt2.Text = when + "plantage de la carte pendant la partie."; }
                    else if (min < 1) { big2.Text = "Pas assez jouée"; big2.Foreground = Hex("#E8EAF0"); lt2.Text = when + "moins d'une minute dans le monde."; }
                    else if (tenu >= 90 && p10 >= 27.5) { big2.Text = "✓ Fluide"; big2.Foreground = Hex("#7EE2A0"); lt2.Text = when + "30 images/s tenues " + tenu + " % du temps."; }
                    else { big2.Text = "⚠ Ça a ralenti"; big2.Foreground = Hex("#FFC46B"); lt2.Text = when + "fluide " + tenu + " % du temps. Nuance (intégré) baisserait tout seul : ici, ce sont les réglages de ce larp."; }
                }
            }
            var play = E<Button>("BtnPlay");
            if (Ext != null) { play.Content = "JOUER  ▶"; Tb("PlayNote").Text = "Lance " + Path.GetFileName(Ext) + (ExtManaged ? ", réglé par Nuance." : " tel quel."); }
            else if (B(Inf["installe"])) { play.Content = "JOUER  ▶"; Tb("PlayNote").Text = "Lance Nuance (intégré). Reviens ici après la partie."; }
            else { play.Content = "INSTALLER"; Tb("PlayNote").Text = "Une seule fois : 3 petites étapes."; }
            Loading = false;
        }

        // Case MFG-Unlocker : seulement sur RTX 20/30, pour Nuance (intégré), et si un MFGUnlocker.dll est sur le PC (ou déjà choisi)
        void PaintMfg()
        {
            var box = E<CheckBox>("MfgBox"); var st = (System.Windows.Documents.Run)Win.FindName("MfgState");
            if (Inf == null) return;
            string fam = S(Inf["famille"]), chosen = Inf.ContainsKey("mfg") ? S(Inf["mfg"]) : "";
            bool show = (fam == "rtx30" || fam == "rtx20") && Ext == null && (chosen != "" || MfgFound != null);
            box.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (!show) return;
            bool actif = B(Inf["mfgActif"]), echec = B(Inf["mfgEchec"]);
            box.IsChecked = chosen != "" && !echec;
            Func<string, string> owner = f => { try { return Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(f))); } catch { return ""; } };
            st.Text = echec ? "\ncoupée après une erreur DLSS : génération FSR (recoche pour réessayer)"
                : actif ? "\nactive : DLSS 2x (MFG-Unlocker de " + owner(chosen) + ")"
                : "\nnon : génération FSR (MFG-Unlocker trouvé dans " + owner(MfgFound ?? chosen) + ")";
        }

        void SetQualityEnabled(bool on)
        {
            var segs = E<Panel>("Segs"); segs.IsHitTestVisible = on; segs.Opacity = on ? 1 : 0.3;
            E<Panel>("Stars").Opacity = on ? 1 : 0.3;
            E<Button>("BtnReco").IsEnabled = on; E<CheckBox>("AutoUp").IsEnabled = on; E<CheckBox>("DistAuto").IsEnabled = on; E<CheckBox>("MfgBox").IsEnabled = on;
            // ces boutons ne concernent que ce que Nuance règle
            E<Button>("BtnBilan").IsEnabled = on; E<Button>("BtnReset").IsEnabled = on;
            if (!on)
            {
                Tb("LvlName").Text = "Ses propres réglages";
                Tb("LvlDetail").Text = "Ce larp est lancé exactement comme il est : Nuance ne touche ni à ses réglages, ni à ses sauvegardes.";
                E<Border>("RecoChip").Visibility = Visibility.Collapsed;
                E<Border>("SafeBox").Background = Hex("#1E2433"); Tb("SafeText").Foreground = Hex("#A9C7FF");
                Tb("SafeText").Text = "Pour une valeur sûre choisie pour ton PC : « Régler avec Nuance » (copie de ses réglages gardée), ou « Nuance (intégré) » en haut à droite.";
            }
        }

        void PaintSegs(int sel)
        {
            Level = sel;
            var acc = (Brush)Win.FindResource("Accent");
            var segs = E<Panel>("Segs"); var stars = E<Panel>("Stars");
            for (int k = 0; k < 8; k++)
            {
                ((Border)segs.Children[k]).Background = k <= sel ? acc : Hex("#2A3040");
                ((TextBlock)stars.Children[k]).Text = Inf != null && k == I(Inf["recommande"]) ? "★" : "";
            }
        }

        void ShowLevel(int i)
        {
            var c = D(((object[])Inf["crans"])[i]);
            Tb("LvlName").Text = Noms[i];
            string fam = S(Inf["famille"]);
            string up = fam.StartsWith("rtx") ? "DLSS" : "FSR";
            string console = S(c["console"]) == "series-s" ? "Xbox Series S (version allégée du jeu)" : "Xbox Series X (version complète)";
            string gen = Regex.Replace(S(Inf["generation"]), "^(dlss|fsr) ", "");
            string mode; if (!Modes.TryGetValue(S(c["mode"]), out mode)) mode = S(c["mode"]);
            Tb("LvlDetail").Text = console + " · " + up + " " + mode + " · génération d'images " + gen + " · limite " + (Inf.ContainsKey("limite") ? I(Inf["limite"]) : 30) + " images/s";
            int reco = I(Inf["recommande"]), plafond = I(Inf["plafond"]);
            bool sous = B(Inf["sousMinimum"]);
            E<Border>("RecoChip").Visibility = i == reco ? Visibility.Visible : Visibility.Collapsed;
            var box = E<Border>("SafeBox"); var t = Tb("SafeText");
            if (i <= reco && !(sous && i == 0))
            {
                box.Background = Hex("#17321F"); t.Foreground = Hex("#7EE2A0");
                t.Text = i == reco ? "✓ Valeur sûre : reste fluide même dans les endroits les plus chargés du jeu." : "✓ Valeur sûre, en dessous du recommandé : encore plus fluide, image un peu moins fine.";
            }
            else if (sous && i == 0)
            {
                box.Background = Hex("#3A2A12"); t.Foreground = Hex("#FFC46B");
                t.Text = "⚠ D'après notre estimation, ton PC est juste pour ce jeu : même au réglage le plus léger, il peut ralentir dans les endroits très chargés. Nuance te le dira après ta première partie.";
            }
            else
            {
                box.Background = Hex("#3A2A12"); t.Foreground = Hex("#FFC46B");
                t.Text = "⚠ Au-dessus du recommandé (" + Noms[reco] + ") : plus beau, mais peut ralentir dans les endroits chargés. Choix à toi.";
            }
            if (i > plafond) t.Text = "⚠ Ce cran a déjà fait ralentir ou planter ton PC : " + Noms[plafond] + " au maximum est conseillé.";
        }

        // ------------------------------------------------------------ boîtes de dialogue
        bool Ask(string text) { return MessageBox.Show(Win, text, "Nuance", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes; }
        void Tell(string text, MessageBoxImage icon = MessageBoxImage.Information) { MessageBox.Show(Win, text, "Nuance", MessageBoxButton.OK, icon); }
        static string PickFolder(string desc)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog())
            {
                d.Description = desc; d.ShowNewFolderButton = false;
                return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
            }
        }
        bool ChooseGameDir()
        {
            while (true)
            {
                string g = PickFolder("Choisis le dossier du jeu : celui qui contient game_scarlett_master.exe");
                if (g == null) return false;
                if (File.Exists(Path.Combine(g, "game_scarlett_master.exe")))
                {
                    RunHidden(Ps, "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(Bin, "configure.ps1") + "\" -GameDir \"" + g + "\"", Here);
                    return true;
                }
                if (!Ask("Il n'y a pas de game_scarlett_master.exe dans ce dossier :\n" + g + "\n\nRéessayer ?")) return false;
            }
        }

        // ------------------------------------------------------------ ancien larp : shaders, sauvegardes, dossier du jeu
        // Le programme du jeu d'un dossier : larp.exe (LarpCity et nos builds) ou vodka.exe (VODKA). Jamais vodka-launcher.exe.
        static string RunnerOf(string d)
        {
            foreach (var r in new[] { @"bin\larp.exe", "vodka.exe", @"vodka\vodka.exe", @"bin\vodka.exe" })
            { var p = Path.Combine(d, r); if (File.Exists(p)) return p; }
            return null;
        }
        static bool IsVodka(string d) { var r = RunnerOf(d); return r != null && Path.GetFileName(r).Equals("vodka.exe", StringComparison.OrdinalIgnoreCase); }
        static bool IsLarpFolder(string d)
        {
            if (RunnerOf(d) == null) return false;
            if (IsVodka(d)) return true;
            return Directory.Exists(Path.Combine(d, "cache")) || Directory.Exists(Path.Combine(d, "data")) || File.Exists(Path.Combine(d, "game-dir.txt"));
        }
        // Configuration du lanceur VODKA (launcher-config.json) : à côté de VODKA s'il est « portable », sinon dans
        // %APPDATA%\app.skuza.vodka. Ses chemins (jeu, données, cache, vodka.exe) sont lus seulement s'ils existent.
        static string VodkaConfigPath(string d)
        {
            var places = new List<string>();
            var r = d != null ? RunnerOf(d) : null;
            if (r != null) { places.Add(Path.GetDirectoryName(r)); places.Add(d); }
            places.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka"));
            foreach (var pl in places) { var f = Path.Combine(pl, "launcher-config.json"); if (File.Exists(f)) return f; }
            return null;
        }
        static string VodkaPath(string d, string key)
        {
            try
            {
                var f = VodkaConfigPath(d); if (f == null) return null;
                var cfg = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(f, Encoding.UTF8).TrimStart('\uFEFF')) as Dictionary<string, object>;
                var paths = cfg != null && cfg.ContainsKey("paths") ? cfg["paths"] as Dictionary<string, object> : null;
                if (paths == null || !paths.ContainsKey(key)) return null;
                string v = S(paths[key]).Trim();
                if (v == "") return null;
                // le fichier global ne vaut que pour CE VODKA : son vodka.exe doit être celui du dossier
                if (d != null && !f.StartsWith(d, StringComparison.OrdinalIgnoreCase) && paths.ContainsKey("larpExe"))
                {
                    var exe = S(paths["larpExe"]); var r = RunnerOf(d);
                    if (exe != "" && r != null && !Path.GetFullPath(exe).Equals(Path.GetFullPath(r), StringComparison.OrdinalIgnoreCase)) return null;
                }
                return v;
            }
            catch { return null; }
        }
        // Un MFGUnlocker.dll déjà sur le PC : dans les VODKA trouvés (mfg\ ou le chemin de leur lanceur), puis les dossiers
        // où larp le cherche lui-même. Nuance ne le télécharge et ne le fournit jamais.
        string FindMfgDll(List<string> larps)
        {
            var c = new List<string>();
            foreach (var d in larps.Where(IsVodka))
            {
                var r = RunnerOf(d);
                c.Add(Path.Combine(Path.GetDirectoryName(r), @"mfg\MFGUnlocker.dll"));
                c.Add(Path.Combine(d, @"mfg\MFGUnlocker.dll"));
                try
                {
                    var f = VodkaConfigPath(d);
                    if (f != null)
                    {
                        var cfg = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(f, Encoding.UTF8).TrimStart('\uFEFF')) as Dictionary<string, object>;
                        var l = cfg != null && cfg.ContainsKey("launch") ? cfg["launch"] as Dictionary<string, object> : null;
                        if (l != null && l.ContainsKey("mfgUnlocker") && S(l["mfgUnlocker"]) != "") c.Insert(0, S(l["mfgUnlocker"]));
                    }
                }
                catch { }
            }
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            c.Add(Path.Combine(Here, @"mfg\MFGUnlocker.dll")); c.Add(Path.Combine(Bin, @"mfg\MFGUnlocker.dll"));
            c.Add(Path.Combine(la, @"larp\mfg\MFGUnlocker.dll")); c.Add(Path.Combine(la, @"larp\mfg-unlocker\MFGUnlocker.dll"));
            return c.FirstOrDefault(File.Exists);
        }

        // Un VODKA installé ailleurs, d'après son lanceur : le dossier de son vodka.exe
        static string VodkaFromConfig()
        {
            var exe = VodkaPath(null, "larpExe");
            if (exe == null || !File.Exists(exe) || !Path.GetFileName(exe).Equals("vodka.exe", StringComparison.OrdinalIgnoreCase)) return null;
            var dir = Path.GetDirectoryName(exe);
            if (Path.GetFileName(dir).Equals("bin", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(dir).Equals("vodka", StringComparison.OrdinalIgnoreCase)) dir = Path.GetDirectoryName(dir);
            return RunnerOf(dir) != null ? dir : null;
        }

        // Ses données et son cache : ceux de son lanceur (VODKA), sinon à côté du programme (VODKA portable), sinon dans le
        // dossier, sinon (VODKA) %LOCALAPPDATA%\larp
        static string DirOf(string d, string sub)
        {
            if (IsVodka(d)) { var c = VodkaPath(d, sub == "data" ? "dataDir" : "cacheDir"); if (c != null && Directory.Exists(c)) return c; }
            var r = RunnerOf(d);
            if (r != null) { var near = Path.Combine(Path.GetDirectoryName(r), sub); if (IsVodka(d) && Directory.Exists(near)) return near; }
            var inDir = Path.Combine(d, sub);
            if (Directory.Exists(inDir) || !IsVodka(d)) return inDir;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "larp", sub);
        }
        static string DataOf(string d) { return DirOf(d, "data"); }
        static string CacheOf(string d) { return DirOf(d, "cache"); }
        static string LogOf(string d) { return Path.Combine(d, @"logs\play.log"); }
        static string ValidGame(string gameDirTxt)
        {
            try
            {
                if (!File.Exists(gameDirTxt)) return "";
                string g = File.ReadLines(gameDirTxt).First().Trim();
                return File.Exists(Path.Combine(g, "game_scarlett_master.exe")) ? g : "";
            }
            catch { return ""; }
        }
        // Le jeu pour ce dossier : le sien, sinon celui de Nuance (c'est le même jeu)
        string GameOf(string d)
        {
            string g = ValidGame(Path.Combine(d, "game-dir.txt"));
            if (g == "" && IsVodka(d)) { var vg = VodkaPath(d, "gameDir"); if (vg != null && File.Exists(Path.Combine(vg, "game_scarlett_master.exe"))) g = vg; }
            return g != "" ? g : ValidGame(Path.Combine(Here, "game-dir.txt"));
        }
        static string BuildLine(string d)
        {
            if (IsVodka(d))
            {
                // sa version : celle du programme, sinon le premier titre « ## x.y.z » de son CHANGELOG.md
                try
                {
                    var v = FileVersionInfo.GetVersionInfo(RunnerOf(d)); string ver = (v.ProductVersion ?? v.FileVersion ?? "").Trim();
                    if (ver == "" || ver.StartsWith("0.0"))
                    {
                        string cl = Path.Combine(Path.GetDirectoryName(RunnerOf(d)), "CHANGELOG.md");
                        if (File.Exists(cl)) foreach (var l in File.ReadLines(cl).Take(60)) { var m = Regex.Match(l, @"^##\s*v?(\d+\.\d+\.\d+)"); if (m.Success) { ver = m.Groups[1].Value; break; } }
                    }
                    return "VODKA" + (ver != "" ? " v" + ver : "");
                }
                catch { return "VODKA"; }
            }
            string b = Path.Combine(d, "BUILD.txt");
            try { return File.Exists(b) ? File.ReadLines(b).First().Trim() : ""; } catch { return ""; }
        }
        // Comme l'outil officiel update-from-old-folder : à côté de ce dossier, sur le Bureau, dans Documents et Téléchargements (2 niveaux).
        List<string> FindOldLarps()
        {
            var roots = new List<string>();
            var parent = Directory.GetParent(Here); if (parent != null) { roots.Add(parent.FullName); if (parent.Parent != null) roots.Add(parent.Parent.FullName); }
            roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            roots.Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Action<string, int> walk = null;
            walk = (d, depth) =>
            {
                try
                {
                    string full = Path.GetFullPath(d).TrimEnd('\\');
                    bool inside = found.Any(f => full.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase));
                    // Racine d'un disque (« C: ») : jamais un dossier larp. Sinon Path.Combine("C:", @"bin\larp.exe") vise le dossier courant
                    // du disque, « C: » était pris pour un larp et tout le reste du disque (le Bureau compris) était ignoré.
                    bool racine = full.EndsWith(":");
                    if (racine) full += "\\";
                    if (!racine && !inside && !full.Equals(Here, StringComparison.OrdinalIgnoreCase) && IsLarpFolder(full)) found.Add(full);
                    if (depth > 0) foreach (var c in Directory.GetDirectories(full)) walk(c, depth - 1);
                }
                catch { }
            };
            foreach (var r in roots.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase)) walk(r, 2);
            var vc = VodkaFromConfig();
            if (vc != null && !vc.Equals(Here, StringComparison.OrdinalIgnoreCase)) found.Add(Path.GetFullPath(vc).TrimEnd('\\'));
            // D'abord une v1.3.0 (mêmes shaders que Nuance), puis la plus récemment jouée
            // v1.3.0 sans correctif de la v1.3.1 = exactement les mêmes shaders que Nuance ; puis toute v1.3 ; puis le reste
            // Radeon avec le build AMD de Nuance (larp 4.6 AMD) : d'abord un dossier larp-amd 4.6 (FSR dans bin\fidelityfx, comme Best Balance),
            // dont les shaders vont avec ce build. Sinon (NVIDIA) : rien ne change.
            bool amdB = Inf != null && Inf.ContainsKey("buildAmd") && B(Inf["buildAmd"]);
            Func<string, int> fit = d => { if (amdB) return !IsVodka(d) && File.Exists(Path.Combine(d, @"bin\larp.exe")) && File.Exists(Path.Combine(d, @"bin\fidelityfx\amd_fidelityfx_loader_dx12.dll")) ? 3 : 0; string b = BuildLine(d); return b.Contains("v1.3.0") && !b.Contains("v1.3.1") ? 2 : b.Contains("v1.3") ? 1 : 0; };
            Func<string, int> hasShaders = d => { try { var x = Path.Combine(d, @"cache\shaders"); return Directory.Exists(x) && Directory.EnumerateFileSystemEntries(x).Any() ? 1 : 0; } catch { return 0; } };
            return found.Where(d => IsVodka(d) || Directory.Exists(Path.Combine(d, "cache")) || Directory.Exists(Path.Combine(d, @"data\7952987A\saves")))
                .OrderByDescending(fit).ThenByDescending(hasShaders)
                .ThenByDescending(d => { if (amdB) { try { var lg = Path.Combine(d, "logs"); if (Directory.Exists(lg)) { var f = new DirectoryInfo(lg).EnumerateFiles("*.log").OrderByDescending(z => z.LastWriteTime).FirstOrDefault(); if (f != null) return f.LastWriteTime; } } catch { } } var x = Path.Combine(d, "data"); return Directory.Exists(x) ? Directory.GetLastWriteTime(x) : Directory.GetLastWriteTime(d); })
                .ToList();
        }
        static long DirSize(string d)
        {
            if (!Directory.Exists(d)) return 0;
            long n = 0;
            try { foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", SearchOption.AllDirectories)) n += f.Length; } catch { }
            return n;
        }
        static string Go(long b) { return (b / 1073741824.0).ToString("0.0") + " Go"; }

        async Task TakeOverOld(List<string> report)
        {
            Tb("PlayNote").Text = "Nuance cherche un larp déjà utilisé…";
            var list = await Task.Run(() => FindOldLarps());
            if (list.Count > 0)
            {
                string pick = ChooseOldLarp(list, null);
                if (pick == null || pick == "") { report.Add("Ancien larp : pas repris"); return; }
                await TakeOverFrom(pick, report);
                return;
            }
            // Rien trouvé tout seul : on demande
            if (!Ask("As-tu déjà joué avec larp sur ce PC ?\n\nOui = choisis ton ancien dossier : Nuance reprend ses shaders déjà préparés (pas d'attente), tes sauvegardes et ton dossier du jeu.\nNon = installation neuve.")) { report.Add("Ancien larp : aucun"); return; }
            string old = PickFolder("Choisis ton ancien dossier larp (celui qui contient bin\\larp.exe)");
            if (old == null || !IsLarpFolder(old)) { if (old != null) Tell("Ce n'est pas un dossier larp (pas de bin\\larp.exe).", MessageBoxImage.Warning); report.Add("Ancien larp : aucun"); return; }
            await TakeOverFrom(old, report);
        }

        // ------------------------------------------------------------ fenêtre de choix du dossier larp
        const string ChoixXaml = @"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
  Title='Nuance' Width='660' SizeToContent='Height' WindowStyle='None' ResizeMode='NoResize' Background='#0F1115' Foreground='#E8EAF0'
  FontFamily='Segoe UI' WindowStartupLocation='CenterOwner' ShowInTaskbar='False' UseLayoutRounding='True'>
  <Window.Resources>
    <Style TargetType='ListBoxItem'>
      <Setter Property='Cursor' Value='Hand'/><Setter Property='Margin' Value='0,0,6,8'/><Setter Property='Foreground' Value='#E8EAF0'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
        <Border x:Name='b' Background='#171A21' BorderBrush='#262B36' BorderThickness='1.5' CornerRadius='12' Padding='16,12'><ContentPresenter/></Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#1C2029'/></Trigger>
          <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#8B7CF6'/><Setter TargetName='b' Property='Background' Value='#1D1A33'/></Trigger>
        </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
    </Style>
    <Style TargetType='ScrollBar'>
      <Setter Property='Width' Value='8'/><Setter Property='MinWidth' Value='8'/>
      <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
            <Border Background='#323949' CornerRadius='4'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
        </Track></ControlTemplate></Setter.Value></Setter>
    </Style>
  </Window.Resources>
  <Border x:Name='Frame' BorderBrush='#262B36' BorderThickness='1' Padding='28,24' Background='#0F1115'>
    <StackPanel>
      <TextBlock x:Name='Title' Text='Reprendre un larp déjà utilisé' FontSize='22' FontWeight='Bold'/>
      <TextBlock x:Name='Desc' TextWrapping='Wrap' FontSize='13' Foreground='#8B93A7' Margin='0,6,0,18'
        Text=""Choisis le dossier dont Nuance reprend les shaders déjà préparés (pas d'attente au premier lancement), les sauvegardes et le dossier du jeu. Ce dossier n'est pas modifié.""/>
      <ListBox x:Name='List' Background='Transparent' BorderThickness='0' MaxHeight='360' ScrollViewer.HorizontalScrollBarVisibility='Disabled'/>
      <Grid Margin='0,16,0,0'>
        <Button x:Name='Other' Content='Autre dossier…' HorizontalAlignment='Left'/>
        <StackPanel Orientation='Horizontal' HorizontalAlignment='Right'>
          <Button x:Name='None' Content='Aucun, installation neuve' Margin='0,0,10,0'/>
          <Button x:Name='Ok' Content='Reprendre celui-ci'/>
        </StackPanel>
      </Grid>
    </StackPanel>
  </Border>
</Window>";

        // Renvoie le dossier choisi, "" pour « aucun ». captureTo : dessine la fenêtre dans une image puis la ferme (vérification).
        const string Integre = "*nuance*";
        // launch = true : choisir le larp à LANCER (Nuance intégré en premier). Renvoie Integre, un dossier, ou null (annulé).
        string ChooseOldLarp(List<string> list, string captureTo, bool launch = false, string current = null, bool savesMode = false)
        {
            var dlg = (Window)XamlReader.Parse(ChoixXaml);
            if (savesMode)
            {
                ((TextBlock)dlg.FindName("Title")).Text = "Importer des sauvegardes";
                ((TextBlock)dlg.FindName("Desc")).Text = "Choisis d'où viennent les sauvegardes. Elles remplacent celles du larp « " + (Ext == null ? "Nuance (intégré)" : Path.GetFileName(Ext)) + " », mais les tiennes sont d'abord mises de côté (rien n'est effacé). Le dossier d'origine n'est pas modifié.";
                ((Button)dlg.FindName("None")).Content = "Annuler";
                ((Button)dlg.FindName("Ok")).Content = "Importer celles-ci";
            }
            if (launch)
            {
                ((TextBlock)dlg.FindName("Title")).Text = "Quel larp lancer ?";
                ((TextBlock)dlg.FindName("Desc")).Text = "Nuance (intégré) : réglages sûrs choisis pour ton PC, ajustés après chaque partie. Un autre larp : lancé exactement comme il est, avec ses propres réglages, ses sauvegardes et ses shaders ; Nuance n'y change rien.";
                ((Button)dlg.FindName("None")).Content = "Annuler";
                ((Button)dlg.FindName("Ok")).Content = "Lancer celui-ci";
                list = new List<string> { Integre }.Concat(list).ToList();
            }
            dlg.Owner = Win.IsVisible ? Win : null;
            if (dlg.Owner == null) dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (captureTo != null) { dlg.WindowStartupLocation = WindowStartupLocation.Manual; dlg.Left = -3000; dlg.Top = 0; dlg.ShowActivated = false; }
            var lb = (ListBox)dlg.FindName("List");
            var ok = (Button)dlg.FindName("Ok"); var other = (Button)dlg.FindName("Other"); var none = (Button)dlg.FindName("None");
            ok.Style = (Style)Win.FindResource("Play"); ok.FontSize = 14; ok.Padding = new Thickness(22, 10, 22, 10);
            other.Style = (Style)Win.FindResource("Btn"); none.Style = (Style)Win.FindResource("Btn");
            ((Border)dlg.FindName("Frame")).MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) dlg.DragMove(); };
            var sizes = new List<TextBlock>();
            for (int i = 0; i < list.Count; i++)
            {
                string d = list[i];
                var sp = new StackPanel { Tag = d };
                var head = new StackPanel { Orientation = Orientation.Horizontal };
                if (d == Integre)
                {
                    head.Children.Add(new TextBlock { Text = "Nuance (intégré)", FontSize = 15, FontWeight = FontWeights.SemiBold });
                    var c0 = new Border { Background = Hex("#2A2350"), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(10, 1, 0, 0) };
                    c0.Child = new TextBlock { Text = "★ conseillé", FontSize = 11, Foreground = Hex("#C9BEFF") };
                    head.Children.Add(c0);
                    sp.Children.Add(head);
                    sp.Children.Add(new TextBlock { Text = "Build LarpMH, base LarpCity v1.3.0, couleurs Nuance", FontSize = 12, Foreground = Hex("#B9C0D4"), Margin = new Thickness(0, 3, 0, 0) });
                    var f0 = new TextBlock { Text = "réglages sûrs pour ton PC   ·   ajustés après chaque partie", FontSize = 12, Foreground = Hex("#7EE2A0"), Margin = new Thickness(0, 4, 0, 0) };
                    f0.Tag = ""; sp.Children.Add(f0); sizes.Add(null);
                    sp.Children.Add(new TextBlock { Text = Here, FontSize = 11, Foreground = Hex("#5A6275"), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
                    lb.Items.Add(new ListBoxItem { Content = sp });
                    continue;
                }
                head.Children.Add(new TextBlock { Text = Path.GetFileName(d), FontSize = 15, FontWeight = FontWeights.SemiBold });
                if (IsVodka(d))
                {
                    var cv = new Border { Background = Hex("#3A2A12"), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(10, 1, 0, 0) };
                    cv.Child = new TextBlock { Text = "VODKA", FontSize = 11, Foreground = Hex("#FFC46B") };
                    head.Children.Add(cv);
                }
                if (i == 0 && !launch && !savesMode)
                {
                    var chip = new Border { Background = Hex("#2A2350"), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(10, 1, 0, 0) };
                    chip.Child = new TextBlock { Text = "★ conseillé", FontSize = 11, Foreground = Hex("#C9BEFF") };
                    head.Children.Add(chip);
                }
                sp.Children.Add(head);
                string ver = BuildLine(d);
                if (ver.Length > 90) ver = ver.Substring(0, 90) + "…";
                if (ver != "") sp.Children.Add(new TextBlock { Text = ver, FontSize = 12, Foreground = Hex("#B9C0D4"), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
                var facts = new TextBlock { FontSize = 12, Foreground = Hex("#7EE2A0"), Margin = new Thickness(0, 4, 0, 0) };
                bool saves = Directory.Exists(Path.Combine(DataOf(d), @"7952987A\saves"));
                bool game = ValidGame(Path.Combine(d, "game-dir.txt")) != "";
                if (!game && IsVodka(d)) { var vg = VodkaPath(d, "gameDir"); game = vg != null && File.Exists(Path.Combine(vg, "game_scarlett_master.exe")); }
                facts.Text = "shaders : calcul…" + (saves ? "   ·   sauvegardes ✓" : "") + (game ? "   ·   jeu ✓" : "");
                facts.Tag = (saves ? "   ·   sauvegardes ✓" : "") + (game ? "   ·   jeu ✓" : "");
                if (savesMode) { facts.Text = SavesInfo(SavesRoot(d)); facts.Tag = ""; }
                sp.Children.Add(facts); sizes.Add(savesMode ? null : facts);
                sp.Children.Add(new TextBlock { Text = d, FontSize = 11, Foreground = Hex("#5A6275"), Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
                lb.Items.Add(new ListBoxItem { Content = sp });
            }
            lb.SelectedIndex = 0;
            if (current != null) for (int i = 0; i < list.Count; i++) if (string.Equals(list[i], current, StringComparison.OrdinalIgnoreCase)) lb.SelectedIndex = i;
            // tailles des caches calculées sans bloquer la fenêtre
            for (int i = 0; i < list.Count; i++)
            {
                var tb = sizes[i]; string d = list[i];
                if (tb == null) continue;
                if (IsVodka(d) && !launch) { tb.Text = "shaders propres à VODKA (non repris)" + (string)tb.Tag; continue; }
                Task.Run(() => DirSize(CacheOf(d))).ContinueWith(t =>
                    tb.Text = (t.Result > 0 ? Go(t.Result) + " de shaders prêts" : "pas de shaders") + (string)tb.Tag,
                    TaskScheduler.FromCurrentSynchronizationContext());
            }
            string result = "";
            ok.Click += (o, e) => { var it = lb.SelectedItem as ListBoxItem; result = it != null ? (string)((StackPanel)it.Content).Tag : ""; dlg.DialogResult = true; };
            lb.MouseDoubleClick += (o, e) => { var it = lb.SelectedItem as ListBoxItem; if (it != null) { result = (string)((StackPanel)it.Content).Tag; dlg.DialogResult = true; } };
            none.Click += (o, e) => { result = launch ? null : ""; dlg.DialogResult = false; };
            other.Click += (o, e) =>
            {
                string f = PickFolder(savesMode ? "Choisis le dossier qui contient les sauvegardes (un dossier larp, son dossier data, ou un dossier saves)" : "Choisis ton ancien dossier larp (celui qui contient bin\\larp.exe)");
                if (f == null) return;
                if (savesMode)
                {
                    if (SavesRoot(f) == null) { MessageBox.Show(dlg, "Pas de sauvegarde GTA VI dans ce dossier.\n\nChoisis un dossier larp, son dossier data, ou le dossier saves lui-même.", "Nuance", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                    result = f; dlg.DialogResult = true; return;
                }
                if (!IsLarpFolder(f)) { MessageBox.Show(dlg, "Ce n'est pas un dossier larp (pas de bin\\larp.exe).", "Nuance", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                result = f; dlg.DialogResult = true;
            };
            if (captureTo != null)
            {
                dlg.Show();
                var until = DateTime.Now.AddSeconds(8);
                while (DateTime.Now < until && sizes.Any(t => t != null && t.Text.StartsWith("shaders : calcul")))
                    Win.Dispatcher.Invoke(new Action(() => { }), DispatcherPriority.Background);
                dlg.UpdateLayout();
                var rt = new RenderTargetBitmap((int)dlg.ActualWidth, (int)dlg.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                rt.Render((Visual)dlg.Content);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rt));
                using (var f = File.Create(captureTo)) enc.Save(f);
                dlg.Close();
                return null;
            }
            bool okd = dlg.ShowDialog() == true;
            if (launch || savesMode) return okd && result != "" ? result : null;
            return okd ? result : "";
        }

        // ------------------------------------------------------------ importer des sauvegardes
        // Dossier « 7952987A » (celui qui contient saves) à partir d'un dossier larp/VODKA, de son data, du dossier 7952987A ou de saves.
        static string SavesRoot(string d)
        {
            if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) return null;
            var c = new List<string>();
            if (IsLarpFolder(d)) c.Add(Path.Combine(DataOf(d), "7952987A"));
            c.Add(Path.Combine(d, @"data\7952987A")); c.Add(Path.Combine(d, "7952987A")); c.Add(d);
            if (Path.GetFileName(d.TrimEnd('\\')).Equals("saves", StringComparison.OrdinalIgnoreCase)) c.Add(Path.GetDirectoryName(d.TrimEnd('\\')));
            foreach (var x in c)
                if (x != null && Directory.Exists(Path.Combine(x, "saves")) && Directory.EnumerateFiles(Path.Combine(x, "saves"), "*", SearchOption.AllDirectories).Any()) return x;
            return null;
        }
        static string SavesInfo(string root)
        {
            if (root == null) return "pas de sauvegarde";
            try
            {
                var fs = new DirectoryInfo(Path.Combine(root, "saves")).GetFiles("*", SearchOption.AllDirectories);
                var last = fs.Max(f => f.LastWriteTime);
                return fs.Length + " fichiers de sauvegarde   ·   dernière le " + last.ToString("dd/MM/yyyy à HH:mm");
            }
            catch { return "sauvegardes ✓"; }
        }
        static bool Robo(string src, string dst, bool mirror)
        {
            var psi = new ProcessStartInfo("robocopy.exe", "\"" + src + "\" \"" + dst + "\" " + (mirror ? "/MIR" : "/E") + " /R:1 /W:1 /NFL /NDL /NJH /NJS /NP");
            psi.UseShellExecute = false; psi.CreateNoWindow = true;
            using (var p = Process.Start(psi)) { p.WaitForExit(); return p.ExitCode < 8; }
        }
        static int CountFiles(string d) { return Directory.Exists(d) ? Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).Count() : 0; }
        // Copie de sécurité des sauvegardes actuelles dans <Nuance>\sauvegardes-gardees\<date> <larp>, puis copie exacte de la source
        // (saves et storage). Renvoie le rapport ; commence par « ERREUR » si quelque chose a échoué (rien n'est effacé dans ce cas).
        string ImportSaves(string src, string dst, string name)
        {
            if (src == null) return "ERREUR : pas de sauvegarde dans la source.";
            if (string.Equals(Path.GetFullPath(src).TrimEnd('\\'), Path.GetFullPath(dst).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return "ERREUR : la source et la destination sont le même dossier.";
            if (Process.GetProcessesByName("larp").Length > 0 || Process.GetProcessesByName("vodka").Length > 0) return "ERREUR : le jeu tourne. Ferme-le d'abord.";
            var rep = new List<string> { "Source : " + src, "Destination : " + dst };
            string keep = null;
            if (CountFiles(Path.Combine(dst, "saves")) + CountFiles(Path.Combine(dst, "storage")) > 0)
            {
                keep = Path.Combine(Here, "sauvegardes-gardees", DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + " " + name);
                foreach (var d in new[] { "saves", "storage" })
                    if (Directory.Exists(Path.Combine(dst, d)))
                    {
                        if (!Robo(Path.Combine(dst, d), Path.Combine(keep, d), false) || CountFiles(Path.Combine(keep, d)) != CountFiles(Path.Combine(dst, d)))
                            return "ERREUR : la copie de sécurité de tes sauvegardes a échoué (" + Path.Combine(keep, d) + "). Rien n'a été importé.";
                    }
                rep.Add("Copie de sécurité : " + keep + " (" + CountFiles(keep) + " fichiers)");
            }
            else rep.Add("Pas de sauvegarde avant l'import : pas de copie de sécurité nécessaire.");
            foreach (var d in new[] { "saves", "storage" })
            {
                string s = Path.Combine(src, d), t = Path.Combine(dst, d);
                if (!Directory.Exists(s)) continue;
                if (!Robo(s, t, true) || CountFiles(t) != CountFiles(s))
                    return "ERREUR : la copie de « " + d + " » a échoué." + (keep != null ? " Tes sauvegardes d'avant sont dans " + keep : "");
                rep.Add(d + " : " + CountFiles(t) + " fichiers importés");
            }
            rep.Insert(0, "OK");
            return string.Join("\n", rep);
        }
        async Task ImportSavesClick()
        {
            if (Game != null || Process.GetProcessesByName("larp").Length > 0 || Process.GetProcessesByName("vodka").Length > 0) { Tell("Ferme d'abord le jeu."); return; }
            string dst = Ext == null ? Path.Combine(Here, @"data\7952987A") : Path.Combine(DataOf(Ext), "7952987A");
            string name = Ext == null ? "Nuance" : Path.GetFileName(Ext);
            var l = await Task.Run(() => FindOldLarps());
            l = l.Where(d => { var sr = SavesRoot(d); return sr != null && !string.Equals(Path.GetFullPath(sr).TrimEnd('\\'), Path.GetFullPath(dst).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }).ToList();
            string pick = ChooseOldLarp(l, null, false, null, true);
            if (pick == null) return;
            string src = SavesRoot(pick);
            if (!Ask("Importer ces sauvegardes ?\n\nDepuis : " + src + "\n(" + SavesInfo(src) + ")\n\nVers : " + name + "\n\n• Tes sauvegardes actuelles sont d'abord copiées dans le dossier « sauvegardes-gardees » de Nuance : rien n'est effacé.\n• Ensuite, elles sont remplacées par celles-ci.\n• Le dossier d'origine n'est pas modifié.")) return;
            ShowSplash("Import des sauvegardes…", "copie de sécurité puis copie");
            string r = await Task.Run(() => ImportSaves(src, dst, name));
            HideSplash();
            try { File.AppendAllText(Path.Combine(Here, "INSTALLATION.txt"), "\r\n=== Import de sauvegardes (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ") ===\r\n" + r.Replace("\n", "\r\n") + "\r\n", new UTF8Encoding(true)); } catch { }
            if (r.StartsWith("OK")) Tell("Sauvegardes importées ✓\n\n" + r.Substring(3));
            else Tell(r, MessageBoxImage.Warning);
        }

        async Task TakeOverFrom(string old, List<string> report)
        {
            report.Add("Ancien larp repris : " + old + " (" + BuildLine(old) + ")");
            string gdf = Path.Combine(old, "game-dir.txt");
            string g0 = ValidGame(gdf);
            if (g0 == "" && IsVodka(old)) { var vg = VodkaPath(old, "gameDir"); if (vg != null && File.Exists(Path.Combine(vg, "game_scarlett_master.exe"))) g0 = vg; }
            if (g0 != "")
            {
                RunHidden(Ps, "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(Bin, "configure.ps1") + "\" -GameDir \"" + g0 + "\"", Here);
                report.Add("  dossier du jeu repris : " + g0);
            }
            string src = Path.Combine(DataOf(old), "7952987A");
            if (Directory.Exists(Path.Combine(src, "saves")) && !Directory.Exists(Path.Combine(Here, @"data\7952987A\saves")))
            {
                Tb("PlayNote").Text = "Copie de tes sauvegardes…";
                await Task.Run(() =>
                {
                    foreach (var d in new[] { "saves", "storage" })
                        if (Directory.Exists(Path.Combine(src, d)))
                            RunHidden("robocopy.exe", "\"" + Path.Combine(src, d) + "\" \"" + Path.Combine(Here, @"data\7952987A\" + d) + "\" /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP", Here);
                });
                report.Add("  sauvegardes copiées");
            }
            // Les shaders de VODKA ne servent pas à Nuance (traducteur différent) : seulement ses sauvegardes et le jeu
            if (IsVodka(old)) { report.Add("  shaders : non repris (VODKA, traducteur différent)"); return; }
            string oldCache = CacheOf(old), newCache = Path.Combine(Here, "cache");
            long size = await Task.Run(() => DirSize(oldCache));
            if (size <= 0) return;
            long free = 0;
            try { free = new DriveInfo(Path.GetPathRoot(Here)).AvailableFreeSpace; } catch { }
            if (free > size + 5L * 1073741824)
            {
                // Copie : chaque larp garde ensuite son propre cache. Seuls les fichiers manquants sont ajoutés (comme l'outil officiel).
                var t = Task.Run(() => RunHidden("robocopy.exe", "\"" + oldCache + "\" \"" + newCache + "\" /E /XC /XN /XO /R:1 /W:1 /NFL /NDL /NJH /NJS /NP", Here));
                long start = DirSize(newCache);
                while (!t.IsCompleted)
                {
                    await Task.Delay(1500);
                    long now = await Task.Run(() => DirSize(newCache)) - start;
                    Tb("PlayNote").Text = "Copie des shaders déjà préparés : " + Go(Math.Max(0, now)) + " sur " + Go(size) + "…";
                }
                await t;
                string cpf = Path.Combine(Here, "cache-partage.txt"); if (File.Exists(cpf)) File.Delete(cpf);
                report.Add("  shaders copiés : " + Go(size) + " depuis " + oldCache);
            }
            else if (Ask("Il n'y a pas assez de place pour copier les shaders (" + Go(size) + " à copier, " + Go(free) + " de libre).\n\nJe partage plutôt ceux de ton ancien larp ? Aucune place en plus, rien n'est effacé ; seule différence : quand tu passes d'un larp à l'autre, la première partie prépare un peu plus de choses."))
            {
                File.WriteAllText(Path.Combine(Here, "cache-partage.txt"), oldCache, new UTF8Encoding(false));
                report.Add("  shaders partagés avec " + oldCache);
            }
            else report.Add("  shaders : ni copiés ni partagés");
        }

        // ------------------------------------------------------------ installation (une seule fois)
        async Task Install()
        {
            var report = new List<string>();
            report.Add("=== Installation Nuance (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ") ===");
            string gf = Path.Combine(Here, "game-dir.txt");
            if (!File.Exists(Path.Combine(Here, "INSTALLATION.txt"))) await TakeOverOld(report);
            Func<bool> gameOk = () => File.Exists(gf) && File.Exists(Path.Combine(File.ReadAllLines(gf)[0].Trim(), "game_scarlett_master.exe"));
            if (!gameOk())
            {
                Tell("Étape 1 sur 3 : choisis le dossier du jeu.\n\nC'est celui qui contient le fichier game_scarlett_master.exe.");
                if (!ChooseGameDir() || !gameOk()) return;
            }
            report.Add("1/3 Dossier du jeu : " + File.ReadAllLines(gf)[0].Trim());
            string saves = Path.Combine(Here, @"data\7952987A\saves");
            if (!Directory.Exists(saves))
            {
                if (Ask("Étape 2 sur 3 (facultatif) : tu as déjà joué avec un autre dossier larp ?\n\nOui = je copie tes sauvegardes (l'ancien dossier n'est pas touché).\nNon = nouvelle partie."))
                {
                    string old = PickFolder("Choisis ton ancien dossier larp (celui avec series-x.cmd)");
                    if (old != null)
                    {
                        string src = Path.Combine(old, @"data\7952987A");
                        if (!Directory.Exists(Path.Combine(src, "saves"))) src = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"larp\data\7952987A");
                        if (Directory.Exists(Path.Combine(src, "saves")))
                        {
                            foreach (var d in new[] { "saves", "storage" })
                                if (Directory.Exists(Path.Combine(src, d)))
                                    RunHidden("robocopy.exe", "\"" + Path.Combine(src, d) + "\" \"" + Path.Combine(Here, @"data\7952987A\" + d) + "\" /E /NFL /NDL /NJH /NJS /NP", Here);
                            report.Add("2/3 Sauvegardes copiées depuis " + src); Tell("Sauvegardes copiées ✓");
                        }
                        else { Tell("Pas de sauvegarde trouvée dans ce dossier : nouvelle partie.", MessageBoxImage.Warning); report.Add("2/3 Aucune sauvegarde trouvée"); }
                    }
                }
                else report.Add("2/3 Pas de reprise de sauvegardes");
            }
            // Fichiers NVIDIA officiels (DLSS, Streamline), comme VODKA : téléchargés depuis le GitHub de NVIDIA
            if (S(D(Inf["pc"])["vendeur"]) == "nvidia" && !NvidiaFilesOk())
            {
                Tell("Étape suivante : Nuance télécharge les fichiers NVIDIA officiels (DLSS et Streamline) depuis le GitHub de NVIDIA, environ 120 Mo, et vérifie chacun.\n\nIls ne sont pas dans le zip : c'est NVIDIA qui les fournit.");
                string why = await GetNvidiaFiles(t => Tb("PlayNote").Text = t);
                if (why == null) report.Add("Fichiers NVIDIA officiels téléchargés et vérifiés (DLSS 310.9.16, Streamline 2.14.16)");
                else { report.Add("Fichiers NVIDIA : ECHEC (" + why + ")"); Tell("Les fichiers NVIDIA n'ont pas pu être téléchargés (" + why + ").\n\nVérifie ta connexion puis appuie de nouveau sur INSTALLER.", MessageBoxImage.Warning); return; }
            }
            bool heapOk = true;
            string larp = Path.Combine(Bin, "larp.exe");
            if (S(D(Inf["pc"])["vendeur"]) == "nvidia")
            {
                string now = RunHidden(larp, "nv-profile", Bin);
                if (!now.Contains("2048 MiB"))
                {
                    Tell("Étape 3 sur 3 : un petit réglage NVIDIA évite un plantage connu du jeu (erreur 0x887A0005).\n\nWindows va te demander l'autorisation : clique Oui.");
                    try
                    {
                        var psi = new ProcessStartInfo(larp, "nv-profile --mb 2048");
                        psi.UseShellExecute = true; psi.Verb = "runas"; psi.WindowStyle = ProcessWindowStyle.Hidden; psi.WorkingDirectory = Bin;
                        using (var p = Process.Start(psi)) p.WaitForExit();
                    }
                    catch { }
                    now = RunHidden(larp, "nv-profile", Bin);
                    heapOk = now.Contains("2048 MiB");
                }
                report.Add("3/3 Réglage NVIDIA (tas de shaders 2048 Mo) : " + (heapOk ? "fait" : "MANQUANT"));
            }
            else report.Add("3/3 Carte " + (S(D(Inf["pc"])["vendeur"]) == "amd" ? "AMD" : "non NVIDIA") + " : rien à régler à cette étape");
            var pc = D(Inf["pc"]);
            report.Add("PC : " + S(pc["carte"]) + " (" + S(pc["vramMo"]) + " Mo, pilote " + S(pc["pilote"]) + ") ; " + S(pc["cpu"]) + " ; " + S(pc["ramGo"]) + " Go ; écran " + S(pc["ecranL"]) + "x" + S(pc["ecranH"]) + " " + S(pc["hz"]) + " Hz ; disque " + S(pc["disque"]));
            if (heapOk)
            {
                File.WriteAllLines(Path.Combine(Here, "INSTALLATION.txt"), report, new UTF8Encoding(true));
                Tell("C'est prêt ✓\n\nLa toute première partie prépare les shaders pour ta carte : 10 à 30 minutes au premier lancement, une seule fois. C'est normal, ne ferme pas le jeu.");
            }
            else
            {
                File.WriteAllLines(Path.Combine(Here, "INSTALLATION-INCOMPLETE.txt"), report, new UTF8Encoding(true));
                Tell("Le réglage NVIDIA n'a pas été fait (autorisation refusée ?). Sans lui, le jeu peut planter.\n\nAppuie de nouveau sur INSTALLER et clique Oui quand Windows demande.", MessageBoxImage.Warning);
            }
        }

        // ------------------------------------------------------------ actions
        void Wire()
        {
            E<Button>("BtnUpdate").Click += (o, e) => { if (UpdateAction != null) UpdateAction(); };
            E<Button>("BtnLater").Click += (o, e) => HideUpdate();
            E<Grid>("TitleBar").MouseLeftButtonDown += (o, e) => { if (e.ButtonState == MouseButtonState.Pressed) Win.DragMove(); };
            E<Button>("BtnClose").Click += (o, e) => Win.Close();
            E<Button>("BtnMin").Click += (o, e) => Win.WindowState = WindowState.Minimized;
            SaveTimer.Interval = TimeSpan.FromMilliseconds(500);
            SaveTimer.Tick += async (o, e) =>
            {
                SaveTimer.Stop();
                int i = Level;
                await RunAdaptAsync(i == I(Inf["recommande"]) ? "-Choisir recommande" : "-Choisir " + i);
            };
            var segs = E<Panel>("Segs"); var stars = E<Panel>("Stars");
            for (int k = 0; k < 8; k++)
            {
                var seg = new Border { CornerRadius = new CornerRadius(5), Margin = new Thickness(3, 0, 3, 0), Cursor = Cursors.Hand, Tag = k, ToolTip = Noms[k] };
                seg.MouseLeftButtonUp += (o, e) =>
                {
                    if (Inf == null || Loading) return;
                    int i = (int)((Border)o).Tag;
                    PaintSegs(i); ShowLevel(i);
                    SaveTimer.Stop(); SaveTimer.Start();
                };
                segs.Children.Add(seg);
                stars.Children.Add(new TextBlock { HorizontalAlignment = HorizontalAlignment.Center, FontSize = 11, Foreground = Hex("#C9BEFF") });
            }
            E<Button>("BtnSaves").Click += async (o, e) => await ImportSavesClick();
            // menu « Plus » : s'ouvre et se ferme au clic ; chaque action le ferme d'abord
            var more = E<System.Windows.Controls.Primitives.Popup>("MoreMenu"); DateTime moreClosed = DateTime.MinValue;
            more.Closed += (o, e) => moreClosed = DateTime.Now;
            E<Button>("BtnMore").Click += (o, e) => { if ((DateTime.Now - moreClosed).TotalMilliseconds > 250) more.IsOpen = !more.IsOpen; };
            foreach (var n in new[] { "BtnShortcut", "BtnReset" }) E<Button>(n).PreviewMouseLeftButtonUp += (o, e) => more.IsOpen = false;
            E<Button>("BtnLarp").Click += async (o, e) =>
            {
                if (Game != null) return;
                var l = await Task.Run(() => FindOldLarps());
                string pick = ChooseOldLarp(l, null, true, Ext ?? Integre);
                if (pick == null) return;
                string lc = Path.Combine(Here, "larp-choisi.txt");
                if (pick == Integre) { Ext = null; if (File.Exists(lc)) File.Delete(lc); }
                else { Ext = pick; File.WriteAllText(lc, pick, new UTF8Encoding(false)); }
                ShowSplash("Changement de larp…", Ext == null ? "Nuance (intégré)" : Path.GetFileName(Ext));
                await Refresh(); HideSplash();
            };
            E<Button>("BtnManage").Click += async (o, e) =>
            {
                if (Ext == null) return;
                string name = Path.GetFileName(Ext), flag = Path.Combine(ExtDir, ExtId + ".regle");
                if (!ExtManaged)
                {
                    if (!Ask("Laisser Nuance régler « " + name + " » ?\n\n• Nuance écrit dans son settings.ini la valeur sûre pour ton PC (résolution, mode DLSS/FSR, textures, ombres), puis l'ajuste après chaque partie.\n• Sa génération d'images, son Reflex et ses autres réglages restent les siens.\n• Une copie de ses réglages d'origine est gardée (settings.ini.avant-nuance) : « Rendre ses réglages d'origine » la remet.\n• Ses sauvegardes et ses shaders ne sont pas touchés.")) return;
                    Directory.CreateDirectory(ExtDir); File.WriteAllText(flag, Ext, new UTF8Encoding(false));
                    ShowSplash("Nuance règle " + name + "…", "valeur sûre pour ton PC");
                    await RunAdaptAsync("-Choisir recommande");
                    await RunAdaptAsync("-SansJeu");
                    await Refresh(); HideSplash();
                }
                else
                {
                    var r = MessageBox.Show(Win, "Arrêter de régler « " + name + " » ?\n\nOui = lui rendre ses réglages d'origine (la copie gardée).\nNon = arrêter en gardant les réglages actuels.", "Nuance", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                    if (r == MessageBoxResult.Cancel) return;
                    if (r == MessageBoxResult.Yes) await RunAdaptAsync("-Reinitialiser");
                    if (File.Exists(flag)) File.Delete(flag);
                    await Refresh();
                    if (r == MessageBoxResult.Yes) Tell("Réglages d'origine de « " + name + " » remis ✓");
                }
            };
            E<Button>("BtnReco").Click += async (o, e) => { await RunAdaptAsync("-Choisir recommande"); await Refresh(); };
            E<CheckBox>("MfgBox").Click += async (o, e) =>
            {
                var box = E<CheckBox>("MfgBox");
                if (box.IsChecked == true)
                {
                    string dll = MfgFound ?? (Inf.ContainsKey("mfg") ? S(Inf["mfg"]) : "");
                    if (dll == "" || !File.Exists(dll)) { box.IsChecked = false; Tell("MFGUnlocker.dll est introuvable sur ce PC.", MessageBoxImage.Warning); return; }
                    if (!Ask("Activer la génération d'images DLSS avec MFG-Unlocker ?\n\n• Sur RTX 20 et 30, NVIDIA ne la propose pas : MFG-Unlocker est un ajout non officiel, déjà sur ton PC :\n   " + dll + "\n• larp prévient qu'il peut casser le DLSS sur ces cartes. Si une partie a une erreur DLSS ou plante, Nuance revient tout seul à la génération FSR.\n• Nuance ne télécharge rien et ne modifie pas ce fichier."))
                    { box.IsChecked = false; return; }
                    await RunAdaptAsync("-Mfg " + Quote(dll));
                }
                else await RunAdaptAsync("-Mfg non");
                await RunAdaptAsync("-SansJeu");
                await Refresh();
            };
            E<CheckBox>("DistAuto").Click += async (o, e) =>
            {
                bool on = E<CheckBox>("DistAuto").IsChecked == true;
                await RunAdaptAsync("-DistanceAuto " + (on ? "oui" : "non"));
                await RunAdaptAsync("-SansJeu");   // écrit tout de suite la distance dans les réglages du jeu
                await Refresh();
            };
            E<CheckBox>("AutoUp").Click += async (o, e) => { await RunAdaptAsync("-MonterToutSeul " + (E<CheckBox>("AutoUp").IsChecked == true ? "oui" : "non")); };
            E<Button>("BtnDir").Click += async (o, e) => { if (ChooseGameDir()) await Refresh(); };
            E<Button>("BtnBilan").Click += (o, e) =>
            {
                string b = ExtManaged ? Path.Combine(ExtDir, ExtId + ".bilan.txt") : Path.Combine(Here, "BILAN.txt");
                if (File.Exists(b)) Process.Start("notepad.exe", "\"" + b + "\""); else Tell("Pas encore de bilan : il est écrit au premier lancement du jeu.");
            };
            E<Button>("BtnReset").Click += async (o, e) =>
            {
                if (!Ask("Tout remettre à zéro ?\n\nLes réglages du jeu redeviennent ceux d'avant Nuance, et Nuance repart du réglage recommandé. Tes sauvegardes ne sont pas touchées.")) return;
                await RunAdaptAsync("-Reinitialiser");
                string ini = Path.Combine(Here, "adaptatif.ini"); if (File.Exists(ini)) File.Delete(ini);
                await Refresh(); Tell("Remis à zéro ✓");
            };
            E<Button>("BtnShortcut").Click += (o, e) =>
            {
                try
                {
                    string exe = Assembly.GetExecutingAssembly().Location;
                    string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Nuance.lnk");
                    dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    dynamic s = sh.CreateShortcut(lnk);
                    s.TargetPath = exe; s.WorkingDirectory = Here; s.IconLocation = exe + ",0"; s.Description = "Nuance - GTA VI sur PC";
                    s.Save();
                    Tell("Raccourci « Nuance » créé sur le Bureau ✓");
                }
                catch (Exception x) { Tell("Le raccourci n'a pas pu être créé : " + x.Message, MessageBoxImage.Warning); }
            };
            GameTimer.Interval = TimeSpan.FromSeconds(2);
            GameTimer.Tick += async (o, e) =>
            {
                if (Game == null || !Game.HasExited) return;
                GameTimer.Stop(); Game = null;
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal; } catch { }
                Win.WindowState = WindowState.Normal; Win.Activate();
                ShowSplash("Nuance regarde ta partie…", "Fluidité · carte graphique · mémoire");
                if (Ext == null || ExtManaged) await RunAdaptAsync("-SansJeu");   // lit la partie tout de suite et prépare la prochaine
                await Refresh();
                HideSplash();
                E<Button>("BtnPlay").IsEnabled = true;
            };
            E<Button>("BtnPlay").Click += async (o, e) =>
            {
                if (Inf == null) return;
                if (Ext != null)
                {
                    string lp = Path.Combine(Ext, @"bin\launch.ps1"), game = GameOf(Ext), runner = RunnerOf(Ext);
                    bool ownLauncher = !IsVodka(Ext) && File.Exists(lp) && ValidGame(Path.Combine(Ext, "game-dir.txt")) != "";
                    if (runner == null || (!ownLauncher && game == "")) { Tell("Ce larp ne peut pas être lancé : " + (runner == null ? "son programme (larp.exe ou vodka.exe) est introuvable." : "aucun dossier du jeu n'est réglé (ni dans ce larp, ni dans Nuance).") + "\n\nChoisis « Nuance (intégré) », ou règle d'abord le dossier du jeu.", MessageBoxImage.Warning); return; }
                    if (Process.GetProcessesByName("larp").Length > 0 || Process.GetProcessesByName("vodka").Length > 0) { Tell("Le jeu tourne déjà."); return; }
                    E<Button>("BtnPlay").IsEnabled = false; Tb("PlayNote").Text = "Partie en cours (" + Path.GetFileName(Ext) + ")… ferme le jeu pour revenir ici.";
                    string console = "series-x";
                    if (ExtManaged)
                    {
                        await RunAdaptAsync("-SansJeu");   // écrit la valeur sûre dans son settings.ini juste avant de jouer
                        try { console = S(D(((object[])Inf["crans"])[I(Inf["niveau"])])["console"]); } catch { }
                    }
                    string cmd;
                    if (ownLauncher)
                    {
                        bool canS = false; try { canS = File.ReadAllText(lp).Contains("SeriesS"); } catch { }
                        cmd = "-NoProfile -ExecutionPolicy Bypass -File \"" + lp + "\"" + (console == "series-s" && canS ? " -SeriesS" : "");
                    }
                    else
                    {
                        string vc = IsVodka(Ext) ? VodkaConfigPath(Ext) : null;
                        cmd = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(Bin, "lancer-autre.ps1") + "\" -Exe \"" + runner + "\" -Donnees \"" + DataOf(Ext) + "\" -Cache \"" + CacheOf(Ext) + "\" -Jeu \"" + game + "\" -Journaux \"" + Path.Combine(Ext, "logs") + "\""
                            + (ExtManaged || !IsVodka(Ext) ? " -Console " + console : "")   // VODKA non réglé par Nuance : sa propre console
                            + (vc != null ? " -VodkaConfig \"" + vc + "\"" : "");
                    }
                    var pe = new ProcessStartInfo(Ps, cmd);
                    pe.UseShellExecute = false; pe.CreateNoWindow = true; pe.WorkingDirectory = Ext;
                    Game = Process.Start(pe);
                    Win.WindowState = WindowState.Minimized;
                    try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle; } catch { }
                    GameTimer.Start();
                    return;
                }
                if (!B(Inf["installe"])) { E<Button>("BtnPlay").IsEnabled = false; try { await Install(); } finally { E<Button>("BtnPlay").IsEnabled = true; } await Refresh(); return; }
                if (Process.GetProcessesByName("larp").Length > 0) { Tell("Le jeu tourne déjà."); return; }
                if (S(D(Inf["pc"])["vendeur"]) == "nvidia" && !NvidiaFilesOk())
                {
                    E<Button>("BtnPlay").IsEnabled = false;
                    string why = await GetNvidiaFiles(t => Tb("PlayNote").Text = t);
                    E<Button>("BtnPlay").IsEnabled = true;
                    if (why != null) { Tell("Les fichiers NVIDIA manquent et n'ont pas pu être téléchargés (" + why + ").", MessageBoxImage.Warning); return; }
                }
                E<Button>("BtnPlay").IsEnabled = false; Tb("PlayNote").Text = "Partie en cours… ferme le jeu pour revenir ici.";
                var psi = new ProcessStartInfo(Ps, "-NoProfile -ExecutionPolicy Bypass -Command \"& " + Quote(Adapt).Replace("\"", "\\\"") + HwArgs.Replace("\"", "\\\"") + "\"");
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.WorkingDirectory = Here;
                Game = Process.Start(psi);
                Win.WindowState = WindowState.Minimized;
                // pendant la partie, Nuance ne prend rien au jeu
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle; } catch { }
                GameTimer.Start();
            };
        }

        // ------------------------------------------------------------ capture (vérification du rendu)
        void DoCapture(string path)
        {
            Win.UpdateLayout();
            var rt = new RenderTargetBitmap((int)Win.ActualWidth, (int)Win.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            rt.Render((Visual)Win.Content);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rt));
            using (var f = File.Create(path)) enc.Save(f);
            Win.Close();
        }
    }
}
