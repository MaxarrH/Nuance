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
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace Nuance
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            Launcher.InitLangue(args);
            Launcher l;
            try { l = new Launcher(args); }
            catch (Exception e) { MessageBox.Show(Launcher.L("Nuance n'a pas pu s'ouvrir :\n\n", "Nuance could not open:\n\n") + e.Message, "Nuance", MessageBoxButton.OK, MessageBoxImage.Error); return 1; }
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
        bool CaptureLancer, CaptureMaj, CaptureBascule;
        string TestNvidia, TestImport; // --test-import "source|destination|rapport"
        bool CaptureSaves;
        readonly string Capture, SimCarte, SimVram, SimEcran, TestAncien, TestReprise, CaptureSplash, CaptureChoix;
        static readonly string[] NomsFr = { "Très fluide", "Fluide", "Léger", "Équilibré", "Net", "Beau", "Très beau", "Maximum" };
        static readonly string[] NomsEn = { "Smoothest", "Smooth", "Light", "Balanced", "Sharp", "Pretty", "Very pretty", "Maximum" };
        static string[] Noms { get { return En ? NomsEn : NomsFr; } }
        static readonly Dictionary<string, string> ModesFr = new Dictionary<string, string> {
            { "performance", "Performance" }, { "quality", "Qualité" }, { "ultra performance", "Ultra Performance" },
            { "balanced", "Équilibré" }, { "ultra quality", "Ultra Qualité" }, { "native", "natif (pleine résolution)" } };
        static readonly Dictionary<string, string> ModesEn = new Dictionary<string, string> {
            { "performance", "Performance" }, { "quality", "Quality" }, { "ultra performance", "Ultra Performance" },
            { "balanced", "Balanced" }, { "ultra quality", "Ultra Quality" }, { "native", "native (full resolution)" } };
        static Dictionary<string, string> Modes { get { return En ? ModesEn : ModesFr; } }

        // ------------------------------------------------------------ langue : français ou anglais
        // Par défaut celle de Windows (français si Windows est en français, sinon anglais) ; le choix du joueur (FR | EN en
        // haut de la fenêtre) est gardé dans langue.txt ; --langue en|fr l'impose pour un essai, sans rien écrire.
        internal static bool En;
        static bool LangueForcee;
        internal static string L(string fr, string en) { return En ? en : fr; }
        internal static void InitLangue(string[] args)
        {
            string l = null;
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "--langue" && (args[i + 1] == "fr" || args[i + 1] == "en")) { l = args[i + 1]; LangueForcee = true; }
            if (l == null)
                try
                {
                    string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'), "langue.txt");
                    if (File.Exists(f)) { string x = File.ReadAllText(f).Trim().ToLowerInvariant(); if (x == "fr" || x == "en") l = x; }
                }
                catch { }
            if (l == null) l = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr" ? "fr" : "en";
            En = l == "en";
        }
        // Textes fixes des fenêtres (nuance.xaml, ChoixXaml) : français -> anglais. Le français n'est jamais modifié.
        static readonly Dictionary<string, string> XamlEn = new Dictionary<string, string> {
            { "GTA VI sur PC, réglé pour ton ordinateur", "GTA VI on PC, tuned for your computer" },
            { "Changer de larp", "Change larp" },
            { "LARP UTILISÉ", "LARP IN USE" },
            { "   ·   changer ▾", "   ·   change ▾" },
            { "Nuance (intégré)", "Nuance (built-in)" },
            { "build LarpMH · base v1.3.0", "LarpMH build · base v1.3.0" },
            { "Plus tard", "Later" },
            { "Mettre à jour", "Update" },
            { "TON PC", "YOUR PC" },
            { "Carte graphique", "Graphics card" },
            { "Processeur", "Processor" },
            { "Mémoire vive", "Memory (RAM)" },
            { "Écran", "Screen" },
            { "Disque du jeu", "Game drive" },
            { "QUALITÉ DE L'IMAGE", "PICTURE QUALITY" },
            { "Beau", "Pretty" },
            { "★ Recommandé", "★ Recommended" },
            { "◀ Plus fluide", "◀ Smoother" },
            { "Plus beau ▶", "Prettier ▶" },
            { "★  Réglages recommandés", "★  Recommended settings" },
            { "Laisser Nuance régler ce larp", "Let Nuance tune this larp" },
            { "Monter la qualité tout seul quand mon PC a beaucoup de marge", "Raise the quality by itself when my PC has lots of headroom" },
            { "Si le processeur limite, Nuance dessine un peu moins d'objets détaillés au loin (75 %, puis 50 %) et remet la distance normale dès que tout redevient fluide. Décoche pour garder toujours toute la distance.",
              "If the processor is the limit, Nuance draws a bit fewer detailed objects far away (75 %, then 50 %) and puts the normal distance back as soon as everything is smooth again. Untick to always keep the full distance." },
            { "Réduire un peu la distance d'affichage si le processeur limite", "Lower the view distance a bit if the processor is the limit" },
            { "Sur RTX 20 et 30, la génération d'images DLSS n'existe pas officiellement. MFG-Unlocker (un ajout non officiel, déjà sur ton PC, par exemple dans VODKA) la débloque. larp prévient qu'il peut casser le DLSS sur ces cartes : si ça arrive, Nuance revient tout seul à la génération FSR.",
              "On RTX 20 and 30, DLSS frame generation doesn't officially exist. MFG-Unlocker (an unofficial add-on, already on your PC, for example in VODKA) unlocks it. larp warns it can break DLSS on these cards: if that happens, Nuance goes back to FSR frame generation by itself." },
            { "Génération d'images DLSS (MFG-Unlocker)", "DLSS frame generation (MFG-Unlocker)" },
            { "Si le jeu ralentit, Nuance redescend toujours d'un cran tout seul (en mode recommandé).", "If the game slows down, Nuance always goes one step down by itself (in recommended mode)." },
            { "DERNIÈRE PARTIE", "LAST SESSION" },
            { "COMMENT ÇA MARCHE", "HOW IT WORKS" },
            { "1. Tu appuies sur Jouer.\n2. Tu joues au moins 3 minutes dans le monde.\n3. Nuance regarde si c'était fluide et ajuste pour la prochaine fois.",
              "1. You press Play.\n2. You play at least 3 minutes in the world.\n3. Nuance checks if it was smooth and adjusts for next time." },
            { "changer", "change" },
            { "Choisir le dossier du jeu (celui qui contient game_scarlett_master.exe)", "Choose the game folder (the one with game_scarlett_master.exe)" },
            { "Bilan détaillé", "Full report" },
            { "Tout ce que Nuance a mesuré et décidé", "Everything Nuance measured and decided" },
            { "Importer des sauvegardes…", "Import saves…" },
            { "Copier les sauvegardes d'un autre larp (les tiennes sont d'abord mises de côté)", "Copy the saves of another larp (yours are put aside first)" },
            { "Plus  ▾", "More  ▾" },
            { "Autres actions", "Other actions" },
            { "Raccourci sur le Bureau", "Desktop shortcut" },
            { "Tout remettre à zéro…", "Reset everything…" },
            { "JOUER  ▶", "PLAY  ▶" },
            { "Analyse de ton PC…", "Checking your PC…" },
            { "Carte graphique · processeur · mémoire · écran", "Graphics card · processor · memory · screen" },
            // fenêtre de choix du larp
            { "Reprendre un larp déjà utilisé", "Take over a larp you already used" },
            { "Choisis le dossier dont Nuance reprend les shaders déjà préparés (pas d'attente au premier lancement), les sauvegardes et le dossier du jeu. Ce dossier n'est pas modifié.",
              "Choose the folder Nuance takes the ready-made shaders from (no wait at first launch), the saves and the game folder. That folder is not changed." },
            { "Autre dossier…", "Other folder…" },
            { "Aucun, installation neuve", "None, fresh install" },
            { "Reprendre celui-ci", "Take this one" },
        };
        // Chaque texte fixe trouvé (élément, propriété, texte français), pour passer d'une langue à l'autre sans recharger.
        readonly List<Tuple<DependencyObject, DependencyProperty, string>> Statiques = new List<Tuple<DependencyObject, DependencyProperty, string>>();
        static void NoteTextes(object o, List<Tuple<DependencyObject, DependencyProperty, string>> into, HashSet<object> vus)
        {
            var d = o as DependencyObject;
            if (d == null || !vus.Add(d)) return;
            Action<DependencyProperty> note = p => { var s = d.GetValue(p) as string; if (s != null && XamlEn.ContainsKey(s)) into.Add(Tuple.Create(d, p, s)); };
            if (d is FrameworkElement) note(FrameworkElement.ToolTipProperty);
            if (d is ContentControl) note(ContentControl.ContentProperty);
            if (d is System.Windows.Documents.Run) note(System.Windows.Documents.Run.TextProperty);
            var tb = d as TextBlock;
            if (tb != null)
            {
                if (tb.Inlines.Count == 1 && tb.Inlines.FirstInline is System.Windows.Documents.Run && string.IsNullOrEmpty(((System.Windows.Documents.Run)tb.Inlines.FirstInline).Name)) { note(TextBlock.TextProperty); return; }
                foreach (var inl in tb.Inlines) NoteTextes(inl, into, vus);
                return;
            }
            foreach (var c in LogicalTreeHelper.GetChildren(d)) NoteTextes(c, into, vus);
        }
        static void PoseTextes(List<Tuple<DependencyObject, DependencyProperty, string>> l)
        {
            foreach (var t in l) t.Item1.SetValue(t.Item2, En ? XamlEn[t.Item3] : t.Item3);
        }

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
                if (args[i] == "--capture-bascule") { Capture = args[i + 1]; CaptureBascule = true; LangueForcee = true; }   // change de langue sur place (FR <-> EN) avant la capture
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
            if (!File.Exists(Adapt)) throw new Exception(L("bin\\adaptatif.ps1 introuvable : Nuance.exe doit rester dans son dossier, à côté du dossier bin.", "bin\\adaptatif.ps1 not found: Nuance.exe must stay in its folder, next to the bin folder."));
            var asm = Assembly.GetExecutingAssembly();
            using (var s = asm.GetManifestResourceStream("nuance.xaml")) Win = (Window)XamlReader.Load(s);
            using (var s = asm.GetManifestResourceStream("nuance.ico")) Win.Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var vus = new HashSet<object>();
            NoteTextes(Win, Statiques, vus);
            NoteTextes(E<System.Windows.Controls.Primitives.Popup>("MoreMenu").Child, Statiques, vus);
            if (En) PoseTextes(Statiques);
            PaintLangue();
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
                    if (CaptureMaj) { ShowUpdate(() => L("Nuance 1.0.1 est disponible (tu as la 1.0.0)", "Nuance 1.0.1 is available (you have 1.0.0)"), () => L("Exemple : la génération d'images DLSS de VODKA est reprise quand Nuance le lance.", "Example: VODKA's DLSS frame generation is kept when Nuance launches it."), () => L("Mettre à jour", "Update"), null); Win.UpdateLayout(); }
                    if (CaptureBascule) await ChangeLangue(!En);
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
            if (Capture != null || TestAncien != null || TestReprise != null || CaptureSplash != null || CaptureChoix != null) { Win.WindowStartupLocation = WindowStartupLocation.Manual; Win.Left = -3000; Win.Top = 0; Win.ShowActivated = false; Win.ShowInTaskbar = false; }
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
                if ((from >= 0 || to > 0) && resp.StatusCode != HttpStatusCode.PartialContent) throw new Exception(L("pas de lecture partielle", "no partial read"));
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
            if (total <= 0) throw new Exception(L("taille du kit inconnue", "kit size unknown"));
            long t0 = Math.Max(0, total - 65557), t2;
            byte[] tail = Fetch(url, t0, total - 1, out t2);
            int e = -1;
            for (int i = tail.Length - 22; i >= 0; i--) if (BitConverter.ToUInt32(tail, i) == 0x06054b50) { e = i; break; }
            if (e < 0) throw new Exception(L("fin du zip introuvable", "end of zip not found"));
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
                if (!found.ContainsKey(w)) throw new Exception(L("fichier absent du kit : ", "file missing from the kit: ") + w);
                long[] f = found[w];
                byte[] lh = Fetch(url, f[2], f[2] + 29, out total);
                long data = f[2] + 30 + BitConverter.ToUInt16(lh, 26) + BitConverter.ToUInt16(lh, 28);
                byte[] raw = f[1] > 0 ? Fetch(url, data, data + f[1] - 1, out total) : new byte[0];
                if (f[0] == 0) res[w] = raw;
                else if (f[0] == 8) using (var ds = new DeflateStream(new MemoryStream(raw), CompressionMode.Decompress)) using (var ms = new MemoryStream()) { ds.CopyTo(ms); res[w] = ms.ToArray(); }
                else throw new Exception(L("compression inconnue", "unknown compression"));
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
                    say(L("Fichiers NVIDIA : ", "NVIDIA files: ") + Path.GetFileName(f[0]) + "…");
                    long t; byte[] b = await Task.Run(() => Fetch(DlssBase + f[0], -1, 0, out t));
                    if (Sha256(b) != f[2]) return L("empreinte incorrecte pour ", "wrong fingerprint for ") + f[0];
                    Save(target, b);
                }
                // 2. Streamline (dans le kit officiel)
                var miss = SlFiles.Where(f => !(File.Exists(Path.Combine(NB, f[1])) && Sha256File(Path.Combine(NB, f[1])) == f[2])).ToList();
                if (miss.Count > 0)
                {
                    say(L("Fichiers NVIDIA : Streamline (lecture dans le kit officiel)…", "NVIDIA files: Streamline (reading from the official kit)…"));
                    Dictionary<string, byte[]> got = null;
                    try { got = await Task.Run(() => RemoteZip(SlKit, miss.Select(f => f[0]))); }
                    catch (Exception x) { got = null; say(L("Fichiers NVIDIA : lecture partielle impossible (", "NVIDIA files: partial read not possible (") + x.Message + ")"); }
                    if (got == null)
                    {
                        // repli : le kit entier (276 Mo), une seule fois
                        say(L("Fichiers NVIDIA : téléchargement du kit Streamline complet (276 Mo)…", "NVIDIA files: downloading the full Streamline kit (276 MB)…"));
                        string tmp = Path.Combine(Here, "streamline-kit.zip.part");
                        using (var wc = new WebClient()) { wc.Headers[HttpRequestHeader.UserAgent] = "Nuance-lanceur"; int last = -1; wc.DownloadProgressChanged += (o, e2) => { if (e2.ProgressPercentage != last) { last = e2.ProgressPercentage; say(L("Fichiers NVIDIA : kit Streamline ", "NVIDIA files: Streamline kit ") + last + " %"); } }; await wc.DownloadFileTaskAsync(new Uri(SlKit), tmp); }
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
                        if (!got.ContainsKey(f[0])) return L("fichier absent du kit : ", "file missing from the kit: ") + f[0];
                        if (Sha256(got[f[0]]) != f[2]) return L("empreinte incorrecte pour ", "wrong fingerprint for ") + f[0];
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
                string notesEn = maj.ContainsKey("notesEn") ? S(maj["notesEn"]) : notes;   // notes en anglais, si la mise à jour en donne
                if (paquet > InstalledPackage())
                {
                    string page = maj.ContainsKey("paquetPage") ? S(maj["paquetPage"]) : "";
                    ShowUpdate(() => L("Nouvelle version complète de Nuance (paquet " + paquet + ")", "New full version of Nuance (package " + paquet + ")"),
                        () => L((notes != "" ? notes + " " : "") + "Elle change aussi le jeu lui-même : télécharge le .zip complet sur GitHub.",
                                (notesEn != "" ? notesEn + " " : "") + "It also changes the game itself: download the full .zip on GitHub."),
                        () => L("Ouvrir la page", "Open the page"), () => { if (page.StartsWith("https://github.com/")) Process.Start(page); });
                }
                else if (neu > CurrentVersion() && exeUrl != null && maj.ContainsKey("sha256"))
                {
                    string sha = S(maj["sha256"]).ToLowerInvariant();
                    ShowUpdate(() => L("Nuance " + neu.ToString(3) + " est disponible (tu as la " + CurrentVersion().ToString(3) + ")", "Nuance " + neu.ToString(3) + " is available (you have " + CurrentVersion().ToString(3) + ")"),
                        () => L(notes != "" ? notes : "Améliorations du lanceur.", notesEn != "" ? notesEn : "Launcher improvements."), () => L("Mettre à jour", "Update"), async () => await SelfUpdate(exeUrl, sha, neu));
                }
            }
            catch { }
        }
        Action UpdateTexts;   // réécrit les textes de la barre de mise à jour (changement de langue)
        void ShowUpdate(Func<string> title, Func<string> text, Func<string> button, Action act)
        {
            UpdateTexts = () => { Tb("UpdateTitle").Text = title(); Tb("UpdateText").Text = text(); E<Button>("BtnUpdate").Content = button(); };
            UpdateTexts(); UpdateAction = act;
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
            if (!url.StartsWith("https://github.com/")) { Tell(L("Adresse de mise à jour refusée (pas github.com).", "Update address refused (not github.com)."), MessageBoxImage.Warning); return; }
            if (Game != null) { Tell(L("Ferme d'abord le jeu.", "Close the game first.")); return; }
            string exe = Assembly.GetExecutingAssembly().Location, neuf = Path.Combine(Here, "Nuance.new.exe"), vieux = Path.Combine(Here, "Nuance.old.exe");
            E<Button>("BtnUpdate").IsEnabled = false; Tb("UpdateText").Text = L("Téléchargement…", "Downloading…");
            try
            {
                using (var wc = new WebClient())
                {
                    wc.Headers[HttpRequestHeader.UserAgent] = "Nuance-lanceur";
                    wc.DownloadProgressChanged += (o, e) => Tb("UpdateText").Text = L("Téléchargement… ", "Downloading… ") + e.ProgressPercentage + " %";
                    await wc.DownloadFileTaskAsync(new Uri(url), neuf);
                }
                string got;
                using (var h = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(neuf))
                    got = BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
                if (got != sha)
                {
                    File.Delete(neuf);
                    Tell(L("La mise à jour téléchargée ne correspond pas à son empreinte : elle n'est pas installée (rien n'a changé).", "The downloaded update doesn't match its fingerprint: it is not installed (nothing changed)."), MessageBoxImage.Warning);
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
                Tell(L("La mise à jour n'a pas pu se faire : ", "The update could not be done: ") + x.Message + L("\nNuance continue avec la version actuelle.", "\nNuance keeps going with the current version."), MessageBoxImage.Warning);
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
            if (En) args += " -Langue en";   // textes du bilan en anglais (en français : rien n'est ajouté)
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
        // memes = true (changement de langue) : réaffiche la dernière lecture, sans relancer adaptatif.ps1
        string LastJson, LastExtJson;
        async Task Refresh(bool memes = false)
        {
            Loading = true;
            string args = "-Infos";
            if (SimCarte != null) args += " -Carte " + Quote(SimCarte) + " -VramMo " + (SimVram ?? "0") + (SimEcran != null ? " -Ecran " + SimEcran : "");
            Task<string> extTask = null;
            string extLog = Ext != null ? LogOf(Ext) : null;
            if (memes && LastJson != null) { if (LastExtJson != null) extTask = Task.FromResult(LastExtJson); }
            else
            {
                memes = false; LastExtJson = null;
                if (extLog != null && File.Exists(extLog) && !ExtManaged) extTask = RunAdaptAsync("-AnalyseSeule -Journal " + Quote(extLog));
            }
            string json = memes ? LastJson : await RunAdaptAsync(args);
            LastJson = json;
            int at = json.IndexOf('{');
            if (at < 0) { Tell(L("Nuance n'a pas pu lire ton PC :\n\n", "Nuance could not read your PC:\n\n") + json, MessageBoxImage.Error); Loading = false; return; }
            Inf = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json.Substring(at));
            var p = D(Inf["pc"]);
            string carte = Regex.Replace(Regex.Replace(S(p["carte"]), "NVIDIA GeForce ", ""), "AMD Radeon ", "Radeon ");
            Tb("PcGpu").Text = carte + " · " + Math.Round(I(p["vramMo"]) / 1024.0) + L(" Go", " GB");
            string cpu = Regex.Replace(Regex.Replace(S(p["cpu"]), @"\(R\)|\(TM\)|CPU|Processor|\d+-Core|@.*$", ""), @"\s+", " ").Trim();
            Tb("PcCpu").Text = cpu + " · " + I(p["coeurs"]) + L(" cœurs", " cores");
            Tb("PcRam").Text = I(p["ramGo"]) + L(" Go", " GB");
            Tb("PcScreen").Text = I(p["ecranL"]) + " × " + I(p["ecranH"]) + (I(p["hz"]) > 0 ? " · " + I(p["hz"]) + " Hz" : "");
            string disk = S(p["disque"]);
            Tb("PcDisk").Text = disk.Contains("SSD") ? disk + " ✓" : disk.Contains("HDD") ? L("Disque dur : lent pour ce jeu", "Hard drive: slow for this game") : (S(Inf["dossierJeu"]) != "" ? L("inconnu", "unknown") : L("choisis d'abord le dossier du jeu", "choose the game folder first"));
            string fam = S(Inf["famille"]);
            var badge = E<Border>("PcBadge"); var bt = Tb("PcBadgeText");
            bool rt = !p.ContainsKey("rt") || B(p["rt"]);
            string genAmd = p.ContainsKey("generation") ? S(p["generation"]) : "";
            if (p.ContainsKey("integree") && B(p["integree"])) { badge.Background = Hex("#3A1A1A"); bt.Foreground = Hex("#FF8A8A"); bt.Text = L("⚠ Seule la carte graphique intégrée au processeur a été trouvée : le jeu risque de ne pas tourner.", "⚠ Only the graphics built into the processor were found: the game may not run."); }
            else if (fam == "amd" && !rt) { badge.Background = Hex("#3A1A1A"); bt.Foreground = Hex("#FF8A8A"); bt.Text = L("⚠ Carte AMD sans ray tracing", "⚠ AMD card without ray tracing") + (genAmd != "" ? " (" + genAmd + ")" : "") + L(" : larp ne lance pas le jeu sur cette carte. Il faut une Radeon RX 6000 ou plus récente.", ": larp won't start the game on this card. You need a Radeon RX 6000 or newer."); }
            else if (fam == "amd" && Inf.ContainsKey("buildAmd") && B(Inf["buildAmd"]) && B(Inf["mesuree"])) { badge.Background = Hex("#17321F"); bt.Foreground = Hex("#7EE2A0"); bt.Text = L("✓ Radeon mesurée dans ce jeu (profil Best Balance, RX 7900 XTX) : build AMD de Nuance, réglage recommandé vérifié.", "✓ Radeon measured in this game (Best Balance profile, RX 7900 XTX): Nuance's AMD build, recommended setting checked."); }
            else if (fam == "amd" && Inf.ContainsKey("buildAmd") && B(Inf["buildAmd"])) { badge.Background = Hex("#1E2433"); bt.Foreground = Hex("#A9C7FF"); bt.Text = L("Carte AMD Radeon", "AMD Radeon card") + (genAmd != "" ? " (" + genAmd + ")" : "") + L(" : build AMD de Nuance (larp 4.6 AMD). Réglage estimé pour cette carte (mesuré seulement sur RX 7900 XTX) ; Nuance le corrige après tes parties si besoin.", ": Nuance's AMD build (larp 4.6 AMD). Setting estimated for this card (only measured on RX 7900 XTX); Nuance fixes it after your sessions if needed."); }
            else if (fam == "amd") { badge.Background = Hex("#3A2A12"); bt.Foreground = Hex("#FFC46B"); bt.Text = L("Carte AMD Radeon", "AMD Radeon card") + (genAmd != "" ? " (" + genAmd + ")" : "") + L(" : FSR pour l'image et la génération d'images. Ce build de larp n'a pas encore été vérifié sur Radeon : l'image peut avoir des défauts.", ": FSR for upscaling and frame generation. This larp build hasn't been checked on Radeon yet: the picture may have glitches."); }
            else if (fam == "intel" || fam == "autre") { badge.Background = Hex("#3A2A12"); bt.Foreground = Hex("#FFC46B"); bt.Text = L("⚠ Carte non NVIDIA : ce build est fait pour NVIDIA. Il démarre, mais l'image peut avoir des défauts.", "⚠ Non-NVIDIA card: this build is made for NVIDIA. It starts, but the picture may have glitches."); }
            else if (fam == "gtx") { badge.Background = Hex("#3A1A1A"); bt.Foreground = Hex("#FF8A8A"); bt.Text = L("⚠ Carte sans ray tracing : le jeu risque de ne pas tourner.", "⚠ Card without ray tracing: the game may not run."); }
            else if (B(Inf["mesuree"])) { badge.Background = Hex("#17321F"); bt.Foreground = Hex("#7EE2A0"); bt.Text = L("✓ Carte mesurée dans ce jeu : réglage recommandé vérifié.", "✓ Card measured in this game: recommended setting checked."); }
            else { badge.Background = Hex("#1E2433"); bt.Foreground = Hex("#A9C7FF"); bt.Text = L("Réglage recommandé estimé avec une marge de sécurité. Nuance le corrige après tes parties si besoin.", "Recommended setting estimated with a safety margin. Nuance fixes it after your sessions if needed."); }
            if (disk.Contains("HDD")) bt.Text += L(" Conseil : installe le jeu sur un SSD (moins d'accrocs).", " Tip: install the game on an SSD (fewer stutters).");
            int niv = memes ? Level : I(Inf["niveau"]);   // changement de langue : le cran affiché (peut-être choisi juste avant)
            PaintSegs(niv);
            E<CheckBox>("AutoUp").IsChecked = B(Inf["monter"]);
            // distance d'affichage et attente des pipelines (ajustées partie après partie)
            bool distOn = Inf.ContainsKey("distanceAuto") && B(Inf["distanceAuto"]);
            E<CheckBox>("DistAuto").IsChecked = distOn;
            string lod = Inf.ContainsKey("lod") ? S(Inf["lod"]) : "1";
            var dsr = (System.Windows.Documents.Run)Win.FindName("DistState");
            dsr.Text = !distOn ? L("\ncoupé : distance d'origine du jeu", "\noff: the game's own distance") : lod == "0.5" ? L("\nen ce moment : réduite à 50 %", "\nright now: lowered to 50 %") : lod == "0.75" ? L("\nen ce moment : réduite à 75 %", "\nright now: lowered to 75 %") : L("\nen ce moment : normale", "\nright now: normal");
            PaintMfg();
            int att = Inf.ContainsKey("attente") ? I(Inf["attente"]) : 3;
            string ralentit = L("Si le jeu ralentit, Nuance redescend d'un cran tout seul. Attente des pipelines : ", "If the game slows down, Nuance goes one step down by itself. Pipeline wait: ");
            Tb("AutoNote").Text = ralentit + att + L(" ms (ajustée tout seul, de 2 à 5 ms).", " ms (adjusted by itself, 2 to 5 ms).");
            if (Inf.ContainsKey("attenteFixe") && I(Inf["attenteFixe"]) > 0) Tb("AutoNote").Text = ralentit + I(Inf["attenteFixe"]) + L(" ms (fixée par le profil Best Balance).", " ms (set by the Best Balance profile).");
            if (Ext != null) Tb("AutoNote").Text = ralentit + (IsVodka(Ext) ? L("VODKA prépare ses pipelines à sa façon.", "VODKA prepares its pipelines its own way.") : L("fixée par le lanceur de ce larp.", "set by this larp's launcher."));
            ShowLevel(niv);
            // dernière partie
            var h = Inf["historique"] as object[];
            var big = Tb("LastBig"); var lt = Tb("LastText");
            if (h == null || h.Length == 0) { big.Text = L("Pas encore jouée", "Not played yet"); big.Foreground = Hex("#E8EAF0"); lt.Text = L("Lance une partie : Nuance te dira ici si c'était fluide.", "Start a session: Nuance will tell you here if it was smooth."); }
            else
            {
                string last = S(h[h.Length - 1]);
                var m = Regex.Match(last, @"tenues (\d+) %");
                string pct = m.Success ? m.Groups[1].Value : "?";
                if (last.Contains("PLANTAGE")) { big.Text = L("⚠ La carte a planté", "⚠ The card crashed"); big.Foreground = Hex("#FF8A8A"); lt.Text = L("Nuance est redescendu d'un cran et ne remontera plus à celui-là.", "Nuance went one step down and won't go back up to that one."); }
                else if (last.Contains("trop courte") || last.Contains("premiere partie")) { big.Text = L("Partie non comptée", "Session not counted"); big.Foreground = Hex("#E8EAF0"); lt.Text = last.Contains("premiere") ? L("La première partie sert à préparer les shaders : elle ne compte pas.", "The first session prepares the shaders: it doesn't count.") : L("Moins de 3 minutes dans le monde : rien n'a changé.", "Less than 3 minutes in the world: nothing changed."); }
                else if (last.Contains("plus bas")) { big.Text = L("⚠ Ça a ralenti", "⚠ It slowed down"); big.Foreground = Hex("#FFC46B"); lt.Text = L("Fluide " + pct + " % du temps. Nuance est redescendu d'un cran pour la prochaine partie.", "Smooth " + pct + " % of the time. Nuance went one step down for the next session."); }
                else if (last.Contains("processeur")) { big.Text = L("⚠ Quelques ralentissements", "⚠ Some slowdowns"); big.Foreground = Hex("#FFC46B"); lt.Text = L("Fluide " + pct + " % du temps. C'est le processeur qui limite : baisser l'image n'aiderait pas.", "Smooth " + pct + " % of the time. The processor is the limit: lowering the picture wouldn't help."); }
                else { big.Text = L("✓ Fluide", "✓ Smooth"); big.Foreground = Hex("#7EE2A0"); lt.Text = L("30 images/s tenues " + pct + " % du temps.", "30 fps held " + pct + " % of the time.") + (last.Contains("plus haut") ? L(" Nuance monte d'un cran.", " Nuance goes one step up.") : ""); }
            }
            string dir = S(Inf["dossierJeu"]);
            Tb("GameDir").Text = (dir != "" ? L("Jeu : ", "Game: ") + dir : L("Jeu : pas encore choisi", "Game: not chosen yet"))
                + (B(Inf["cachePartage"]) ? L("   ·   Shaders partagés avec ", "   ·   Shaders shared with ") + S(Inf["cache"]) : "");
            string genTxt = Regex.Replace(Regex.Replace(S(Inf["generation"]), "^dlss", "DLSS"), "^fsr", "FSR");
            if (Ext == null)
            {
                Tb("LarpName").Text = L("Nuance (intégré)", "Nuance (built-in)");
                Tb("Chip").Text = (Inf.ContainsKey("buildAmd") && B(Inf["buildAmd"]) ? L("build AMD · larp 4.6 AMD", "AMD build · larp 4.6 AMD") : L("build LarpMH · base v1.3.0", "LarpMH build · base v1.3.0")) + L(" · génération ", " · frame gen ") + genTxt + L(" · réglages sûrs", " · safe settings");
                SetQualityEnabled(true);
            }
            else
            {
                bool managed = ExtManaged;
                Tb("LarpName").Text = Path.GetFileName(Ext) + (IsVodka(Ext) ? "  (VODKA)" : "");
                string bl = BuildLine(Ext); if (bl.Length > 60) bl = bl.Substring(0, 60) + "…";
                Tb("Chip").Text = (bl != "" ? bl + " · " : "") + (managed ? L("réglé par Nuance", "tuned by Nuance") : L("ses propres réglages", "its own settings"));
                SetQualityEnabled(managed);
                string eg = GameOf(Ext);
                Tb("GameDir").Text = L("Jeu : ", "Game: ") + (eg != "" ? eg : L("pas réglé", "not set")) + L("   ·   sauvegardes et shaders de ", "   ·   saves and shaders from ") + Path.GetFileName(Ext);
                if (managed) Tb("SafeText").Text += L(" Copie de ses réglages d'origine gardée.", " A copy of its original settings is kept.");
            }
            var bm = E<Button>("BtnManage");
            bm.Visibility = Ext != null ? Visibility.Visible : Visibility.Collapsed;
            bm.Content = ExtManaged ? L("Rendre ses réglages", "Give back its settings") : L("Régler avec Nuance", "Tune with Nuance");
            bm.ToolTip = ExtManaged ? L("Arrêter : remettre la copie de ses réglages d'origine", "Stop: put back the copy of its original settings") : L("Laisser Nuance écrire une valeur sûre dans ses réglages (copie gardée)", "Let Nuance write a safe value into its settings (copy kept)");
            E<Button>("BtnReco").Content = Ext != null ? L("★  Recommandé", "★  Recommended") : L("★  Réglages recommandés", "★  Recommended settings");
            E<Button>("BtnDir").IsEnabled = Ext == null;
            if (Ext != null && !ExtManaged)
            {
                // dernière partie de CE larp (lue sans rien changer)
                var big2 = Tb("LastBig"); var lt2 = Tb("LastText");
                Dictionary<string, object> a = null;
                if (extTask != null) { string aj = await extTask; LastExtJson = aj; int k = aj.IndexOf('{'); if (k >= 0) try { a = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(aj.Substring(k)); } catch { } }
                if (a == null || !a.ContainsKey("minutes")) { big2.Text = L("Pas encore jouée", "Not played yet"); big2.Foreground = Hex("#E8EAF0"); lt2.Text = L("Aucune partie de ce larp à lire.", "No session of this larp to read."); }
                else
                {
                    double min = Convert.ToDouble(a["minutes"]); int tenu = I(a["tenu"]); double p10 = Convert.ToDouble(a["p10"]);
                    string quand = S(a["quand"]);
                    if (En) { DateTime dq; if (DateTime.TryParseExact(quand, "dd/MM HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out dq)) quand = dq.ToString("MMM d, HH:mm", System.Globalization.CultureInfo.InvariantCulture); }
                    string when = L("Partie du " + quand + " : ", "Session of " + quand + ": ");
                    if (B(a["crash"])) { big2.Text = L("⚠ La carte a planté", "⚠ The card crashed"); big2.Foreground = Hex("#FF8A8A"); lt2.Text = when + L("plantage de la carte pendant la partie.", "the card crashed during the session."); }
                    else if (min < 1) { big2.Text = L("Pas assez jouée", "Not played enough"); big2.Foreground = Hex("#E8EAF0"); lt2.Text = when + L("moins d'une minute dans le monde.", "less than a minute in the world."); }
                    else if (tenu >= 90 && p10 >= 27.5) { big2.Text = L("✓ Fluide", "✓ Smooth"); big2.Foreground = Hex("#7EE2A0"); lt2.Text = when + L("30 images/s tenues " + tenu + " % du temps.", "30 fps held " + tenu + " % of the time."); }
                    else { big2.Text = L("⚠ Ça a ralenti", "⚠ It slowed down"); big2.Foreground = Hex("#FFC46B"); lt2.Text = when + L("fluide " + tenu + " % du temps. Nuance (intégré) baisserait tout seul : ici, ce sont les réglages de ce larp.", "smooth " + tenu + " % of the time. Nuance (built-in) would lower it by itself: here, it's this larp's own settings."); }
                }
            }
            var play = E<Button>("BtnPlay");
            if (Ext != null) { play.Content = L("JOUER  ▶", "PLAY  ▶"); Tb("PlayNote").Text = L("Lance ", "Launches ") + Path.GetFileName(Ext) + (ExtManaged ? L(", réglé par Nuance.", ", tuned by Nuance.") : L(" tel quel.", " as it is.")); }
            else if (B(Inf["installe"])) { play.Content = L("JOUER  ▶", "PLAY  ▶"); Tb("PlayNote").Text = L("Lance Nuance (intégré). Reviens ici après la partie.", "Launches Nuance (built-in). Come back here after playing."); }
            else { play.Content = L("INSTALLER", "INSTALL"); Tb("PlayNote").Text = L("Une seule fois : 3 petites étapes.", "Only once: 3 small steps."); }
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
            st.Text = echec ? L("\ncoupée après une erreur DLSS : génération FSR (recoche pour réessayer)", "\noff after a DLSS error: FSR frame gen (tick again to retry)")
                : actif ? L("\nactive : DLSS 2x (MFG-Unlocker de ", "\non: DLSS 2x (MFG-Unlocker from ") + owner(chosen) + ")"
                : L("\nnon : génération FSR (MFG-Unlocker trouvé dans ", "\noff: FSR frame gen (MFG-Unlocker found in ") + owner(MfgFound ?? chosen) + ")";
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
                Tb("LvlName").Text = L("Ses propres réglages", "Its own settings");
                Tb("LvlDetail").Text = L("Ce larp est lancé exactement comme il est : Nuance ne touche ni à ses réglages, ni à ses sauvegardes.", "This larp is launched exactly as it is: Nuance touches neither its settings nor its saves.");
                E<Border>("RecoChip").Visibility = Visibility.Collapsed;
                E<Border>("SafeBox").Background = Hex("#1E2433"); Tb("SafeText").Foreground = Hex("#A9C7FF");
                Tb("SafeText").Text = L("Pour une valeur sûre choisie pour ton PC : « Régler avec Nuance » (copie de ses réglages gardée), ou « Nuance (intégré) » en haut à droite.", "For a safe value chosen for your PC: \u201cTune with Nuance\u201d (a copy of its settings is kept), or \u201cNuance (built-in)\u201d at the top right.");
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
            string console = S(c["console"]) == "series-s" ? L("Xbox Series S (version allégée du jeu)", "Xbox Series S (lighter version of the game)") : L("Xbox Series X (version complète)", "Xbox Series X (full version)");
            string gen = Regex.Replace(S(Inf["generation"]), "^(dlss|fsr) ", "");
            string mode; if (!Modes.TryGetValue(S(c["mode"]), out mode)) mode = S(c["mode"]);
            Tb("LvlDetail").Text = console + " · " + up + " " + mode + L(" · génération d'images ", " · frame generation ") + gen + L(" · limite ", " · limit ") + (Inf.ContainsKey("limite") ? I(Inf["limite"]) : 30) + L(" images/s", " fps");
            int reco = I(Inf["recommande"]), plafond = I(Inf["plafond"]);
            bool sous = B(Inf["sousMinimum"]);
            E<Border>("RecoChip").Visibility = i == reco ? Visibility.Visible : Visibility.Collapsed;
            var box = E<Border>("SafeBox"); var t = Tb("SafeText");
            if (i <= reco && !(sous && i == 0))
            {
                box.Background = Hex("#17321F"); t.Foreground = Hex("#7EE2A0");
                t.Text = i == reco ? L("✓ Valeur sûre : reste fluide même dans les endroits les plus chargés du jeu.", "✓ Safe value: stays smooth even in the busiest places of the game.") : L("✓ Valeur sûre, en dessous du recommandé : encore plus fluide, image un peu moins fine.", "✓ Safe value, below recommended: even smoother, picture a bit less sharp.");
            }
            else if (sous && i == 0)
            {
                box.Background = Hex("#3A2A12"); t.Foreground = Hex("#FFC46B");
                t.Text = L("⚠ D'après notre estimation, ton PC est juste pour ce jeu : même au réglage le plus léger, il peut ralentir dans les endroits très chargés. Nuance te le dira après ta première partie.", "⚠ By our estimate, your PC is just enough for this game: even at the lightest setting, it may slow down in very busy places. Nuance will tell you after your first session.");
            }
            else
            {
                box.Background = Hex("#3A2A12"); t.Foreground = Hex("#FFC46B");
                t.Text = L("⚠ Au-dessus du recommandé (" + Noms[reco] + ") : plus beau, mais peut ralentir dans les endroits chargés. Choix à toi.", "⚠ Above recommended (" + Noms[reco] + "): prettier, but may slow down in busy places. Your call.");
            }
            if (i > plafond) t.Text = L("⚠ Ce cran a déjà fait ralentir ou planter ton PC : " + Noms[plafond] + " au maximum est conseillé.", "⚠ This step already made your PC slow down or crash: " + Noms[plafond] + " at most is advised.");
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
                string g = PickFolder(L("Choisis le dossier du jeu : celui qui contient game_scarlett_master.exe", "Choose the game folder: the one that contains game_scarlett_master.exe"));
                if (g == null) return false;
                if (File.Exists(Path.Combine(g, "game_scarlett_master.exe")))
                {
                    RunHidden(Ps, "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(Bin, "configure.ps1") + "\" -GameDir \"" + g + "\"", Here);
                    return true;
                }
                if (!Ask(L("Il n'y a pas de game_scarlett_master.exe dans ce dossier :\n", "There is no game_scarlett_master.exe in this folder:\n") + g + L("\n\nRéessayer ?", "\n\nTry again?"))) return false;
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
        static string Go(long b) { return En ? (b / 1073741824.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " GB" : (b / 1073741824.0).ToString("0.0") + " Go"; }

        async Task TakeOverOld(List<string> report)
        {
            Tb("PlayNote").Text = L("Nuance cherche un larp déjà utilisé…", "Nuance is looking for a larp you already used…");
            var list = await Task.Run(() => FindOldLarps());
            if (list.Count > 0)
            {
                string pick = ChooseOldLarp(list, null);
                if (pick == null || pick == "") { report.Add("Ancien larp : pas repris"); return; }
                await TakeOverFrom(pick, report);
                return;
            }
            // Rien trouvé tout seul : on demande
            if (!Ask(L("As-tu déjà joué avec larp sur ce PC ?\n\nOui = choisis ton ancien dossier : Nuance reprend ses shaders déjà préparés (pas d'attente), tes sauvegardes et ton dossier du jeu.\nNon = installation neuve.", "Have you already played with larp on this PC?\n\nYes = choose your old folder: Nuance takes over its ready-made shaders (no wait), your saves and your game folder.\nNo = fresh install."))) { report.Add("Ancien larp : aucun"); return; }
            string old = PickFolder(L("Choisis ton ancien dossier larp (celui qui contient bin\\larp.exe)", "Choose your old larp folder (the one that contains bin\\larp.exe)"));
            if (old == null || !IsLarpFolder(old)) { if (old != null) Tell(L("Ce n'est pas un dossier larp (pas de bin\\larp.exe).", "This is not a larp folder (no bin\\larp.exe)."), MessageBoxImage.Warning); report.Add("Ancien larp : aucun"); return; }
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
            if (En) { var st = new List<Tuple<DependencyObject, DependencyProperty, string>>(); NoteTextes(dlg, st, new HashSet<object>()); PoseTextes(st); }
            if (savesMode)
            {
                ((TextBlock)dlg.FindName("Title")).Text = L("Importer des sauvegardes", "Import saves");
                ((TextBlock)dlg.FindName("Desc")).Text = L("Choisis d'où viennent les sauvegardes. Elles remplacent celles du larp « " + (Ext == null ? "Nuance (intégré)" : Path.GetFileName(Ext)) + " », mais les tiennes sont d'abord mises de côté (rien n'est effacé). Le dossier d'origine n'est pas modifié.",
                    "Choose where the saves come from. They replace those of the larp \u201c" + (Ext == null ? "Nuance (built-in)" : Path.GetFileName(Ext)) + "\u201d, but yours are put aside first (nothing is deleted). The source folder is not changed.");
                ((Button)dlg.FindName("None")).Content = L("Annuler", "Cancel");
                ((Button)dlg.FindName("Ok")).Content = L("Importer celles-ci", "Import these");
            }
            if (launch)
            {
                ((TextBlock)dlg.FindName("Title")).Text = L("Quel larp lancer ?", "Which larp to launch?");
                ((TextBlock)dlg.FindName("Desc")).Text = L("Nuance (intégré) : réglages sûrs choisis pour ton PC, ajustés après chaque partie. Un autre larp : lancé exactement comme il est, avec ses propres réglages, ses sauvegardes et ses shaders ; Nuance n'y change rien.",
                    "Nuance (built-in): safe settings chosen for your PC, adjusted after each session. Another larp: launched exactly as it is, with its own settings, saves and shaders; Nuance changes nothing in it.");
                ((Button)dlg.FindName("None")).Content = L("Annuler", "Cancel");
                ((Button)dlg.FindName("Ok")).Content = L("Lancer celui-ci", "Launch this one");
                list = new List<string> { Integre }.Concat(list).ToList();
            }
            dlg.Owner = Win.IsVisible ? Win : null;
            if (dlg.Owner == null) dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (captureTo != null) { dlg.WindowStartupLocation = WindowStartupLocation.Manual; dlg.Left = -3000; dlg.Top = 0; dlg.ShowActivated = false; dlg.ShowInTaskbar = false; }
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
                    head.Children.Add(new TextBlock { Text = L("Nuance (intégré)", "Nuance (built-in)"), FontSize = 15, FontWeight = FontWeights.SemiBold });
                    var c0 = new Border { Background = Hex("#2A2350"), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(10, 1, 0, 0) };
                    c0.Child = new TextBlock { Text = L("★ conseillé", "★ advised"), FontSize = 11, Foreground = Hex("#C9BEFF") };
                    head.Children.Add(c0);
                    sp.Children.Add(head);
                    sp.Children.Add(new TextBlock { Text = L("Build LarpMH, base LarpCity v1.3.0, couleurs Nuance", "LarpMH build, LarpCity v1.3.0 base, Nuance colours"), FontSize = 12, Foreground = Hex("#B9C0D4"), Margin = new Thickness(0, 3, 0, 0) });
                    var f0 = new TextBlock { Text = L("réglages sûrs pour ton PC   ·   ajustés après chaque partie", "safe settings for your PC   ·   adjusted after each session"), FontSize = 12, Foreground = Hex("#7EE2A0"), Margin = new Thickness(0, 4, 0, 0) };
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
                    chip.Child = new TextBlock { Text = L("★ conseillé", "★ advised"), FontSize = 11, Foreground = Hex("#C9BEFF") };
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
                string savesOk = L("   ·   sauvegardes ✓", "   ·   saves ✓"), gameOk = L("   ·   jeu ✓", "   ·   game ✓");
                facts.Text = L("shaders : calcul…", "shaders: counting…") + (saves ? savesOk : "") + (game ? gameOk : "");
                facts.Tag = (saves ? savesOk : "") + (game ? gameOk : "");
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
                if (IsVodka(d) && !launch) { tb.Text = L("shaders propres à VODKA (non repris)", "VODKA's own shaders (not taken over)") + (string)tb.Tag; continue; }
                Task.Run(() => DirSize(CacheOf(d))).ContinueWith(t =>
                    tb.Text = (t.Result > 0 ? Go(t.Result) + L(" de shaders prêts", " of shaders ready") : L("pas de shaders", "no shaders")) + (string)tb.Tag,
                    TaskScheduler.FromCurrentSynchronizationContext());
            }
            string result = "";
            ok.Click += (o, e) => { var it = lb.SelectedItem as ListBoxItem; result = it != null ? (string)((StackPanel)it.Content).Tag : ""; dlg.DialogResult = true; };
            lb.MouseDoubleClick += (o, e) => { var it = lb.SelectedItem as ListBoxItem; if (it != null) { result = (string)((StackPanel)it.Content).Tag; dlg.DialogResult = true; } };
            none.Click += (o, e) => { result = launch ? null : ""; dlg.DialogResult = false; };
            other.Click += (o, e) =>
            {
                string f = PickFolder(savesMode ? L("Choisis le dossier qui contient les sauvegardes (un dossier larp, son dossier data, ou un dossier saves)", "Choose the folder with the saves (a larp folder, its data folder, or a saves folder)") : L("Choisis ton ancien dossier larp (celui qui contient bin\\larp.exe)", "Choose your old larp folder (the one that contains bin\\larp.exe)"));
                if (f == null) return;
                if (savesMode)
                {
                    if (SavesRoot(f) == null) { MessageBox.Show(dlg, L("Pas de sauvegarde GTA VI dans ce dossier.\n\nChoisis un dossier larp, son dossier data, ou le dossier saves lui-même.", "No GTA VI save in this folder.\n\nChoose a larp folder, its data folder, or the saves folder itself."), "Nuance", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                    result = f; dlg.DialogResult = true; return;
                }
                if (!IsLarpFolder(f)) { MessageBox.Show(dlg, L("Ce n'est pas un dossier larp (pas de bin\\larp.exe).", "This is not a larp folder (no bin\\larp.exe)."), "Nuance", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                result = f; dlg.DialogResult = true;
            };
            if (captureTo != null)
            {
                dlg.Show();
                var until = DateTime.Now.AddSeconds(8);
                while (DateTime.Now < until && sizes.Any(t => t != null && t.Text.StartsWith(L("shaders : calcul", "shaders: counting"))))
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
            if (root == null) return L("pas de sauvegarde", "no save");
            try
            {
                var fs = new DirectoryInfo(Path.Combine(root, "saves")).GetFiles("*", SearchOption.AllDirectories);
                var last = fs.Max(f => f.LastWriteTime);
                return En ? fs.Length + " save files   ·   last one " + last.ToString("MMM d, yyyy 'at' HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                    : fs.Length + " fichiers de sauvegarde   ·   dernière le " + last.ToString("dd/MM/yyyy à HH:mm");
            }
            catch { return L("sauvegardes ✓", "saves ✓"); }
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
            if (src == null) return L("ERREUR : pas de sauvegarde dans la source.", "ERROR: no save in the source.");
            if (string.Equals(Path.GetFullPath(src).TrimEnd('\\'), Path.GetFullPath(dst).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return L("ERREUR : la source et la destination sont le même dossier.", "ERROR: the source and the destination are the same folder.");
            if (Process.GetProcessesByName("larp").Length > 0 || Process.GetProcessesByName("vodka").Length > 0) return L("ERREUR : le jeu tourne. Ferme-le d'abord.", "ERROR: the game is running. Close it first.");
            var rep = new List<string> { L("Source : ", "Source: ") + src, L("Destination : ", "Destination: ") + dst };
            string keep = null;
            if (CountFiles(Path.Combine(dst, "saves")) + CountFiles(Path.Combine(dst, "storage")) > 0)
            {
                keep = Path.Combine(Here, "sauvegardes-gardees", DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + " " + name);
                foreach (var d in new[] { "saves", "storage" })
                    if (Directory.Exists(Path.Combine(dst, d)))
                    {
                        if (!Robo(Path.Combine(dst, d), Path.Combine(keep, d), false) || CountFiles(Path.Combine(keep, d)) != CountFiles(Path.Combine(dst, d)))
                            return L("ERREUR : la copie de sécurité de tes sauvegardes a échoué (", "ERROR: the safety copy of your saves failed (") + Path.Combine(keep, d) + L("). Rien n'a été importé.", "). Nothing was imported.");
                    }
                rep.Add(L("Copie de sécurité : ", "Safety copy: ") + keep + " (" + CountFiles(keep) + L(" fichiers)", " files)"));
            }
            else rep.Add(L("Pas de sauvegarde avant l'import : pas de copie de sécurité nécessaire.", "No saves before the import: no safety copy needed."));
            foreach (var d in new[] { "saves", "storage" })
            {
                string s = Path.Combine(src, d), t = Path.Combine(dst, d);
                if (!Directory.Exists(s)) continue;
                if (!Robo(s, t, true) || CountFiles(t) != CountFiles(s))
                    return L("ERREUR : la copie de « " + d + " » a échoué.", "ERROR: copying \u201c" + d + "\u201d failed.") + (keep != null ? L(" Tes sauvegardes d'avant sont dans ", " Your previous saves are in ") + keep : "");
                rep.Add(d + L(" : ", ": ") + CountFiles(t) + L(" fichiers importés", " files imported"));
            }
            rep.Insert(0, "OK");
            return string.Join("\n", rep);
        }
        async Task ImportSavesClick()
        {
            if (Game != null || Process.GetProcessesByName("larp").Length > 0 || Process.GetProcessesByName("vodka").Length > 0) { Tell(L("Ferme d'abord le jeu.", "Close the game first.")); return; }
            string dst = Ext == null ? Path.Combine(Here, @"data\7952987A") : Path.Combine(DataOf(Ext), "7952987A");
            string name = Ext == null ? "Nuance" : Path.GetFileName(Ext);
            var l = await Task.Run(() => FindOldLarps());
            l = l.Where(d => { var sr = SavesRoot(d); return sr != null && !string.Equals(Path.GetFullPath(sr).TrimEnd('\\'), Path.GetFullPath(dst).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }).ToList();
            string pick = ChooseOldLarp(l, null, false, null, true);
            if (pick == null) return;
            string src = SavesRoot(pick);
            if (!Ask(L("Importer ces sauvegardes ?\n\nDepuis : " + src + "\n(" + SavesInfo(src) + ")\n\nVers : " + name + "\n\n• Tes sauvegardes actuelles sont d'abord copiées dans le dossier « sauvegardes-gardees » de Nuance : rien n'est effacé.\n• Ensuite, elles sont remplacées par celles-ci.\n• Le dossier d'origine n'est pas modifié.",
                "Import these saves?\n\nFrom: " + src + "\n(" + SavesInfo(src) + ")\n\nTo: " + name + "\n\n• Your current saves are first copied into Nuance's \u201csauvegardes-gardees\u201d folder: nothing is deleted.\n• Then they are replaced by these.\n• The source folder is not changed."))) return;
            ShowSplash(L("Import des sauvegardes…", "Importing saves…"), L("copie de sécurité puis copie", "safety copy, then copy"));
            string r = await Task.Run(() => ImportSaves(src, dst, name));
            HideSplash();
            try { File.AppendAllText(Path.Combine(Here, "INSTALLATION.txt"), "\r\n=== Import de sauvegardes (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + ") ===\r\n" + r.Replace("\n", "\r\n") + "\r\n", new UTF8Encoding(true)); } catch { }
            if (r.StartsWith("OK")) Tell(L("Sauvegardes importées ✓\n\n", "Saves imported ✓\n\n") + r.Substring(3));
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
                Tb("PlayNote").Text = L("Copie de tes sauvegardes…", "Copying your saves…");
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
                    Tb("PlayNote").Text = L("Copie des shaders déjà préparés : ", "Copying ready-made shaders: ") + Go(Math.Max(0, now)) + L(" sur ", " of ") + Go(size) + "…";
                }
                await t;
                string cpf = Path.Combine(Here, "cache-partage.txt"); if (File.Exists(cpf)) File.Delete(cpf);
                report.Add("  shaders copiés : " + Go(size) + " depuis " + oldCache);
            }
            else if (Ask(L("Il n'y a pas assez de place pour copier les shaders (" + Go(size) + " à copier, " + Go(free) + " de libre).\n\nJe partage plutôt ceux de ton ancien larp ? Aucune place en plus, rien n'est effacé ; seule différence : quand tu passes d'un larp à l'autre, la première partie prépare un peu plus de choses.",
                "There isn't enough room to copy the shaders (" + Go(size) + " to copy, " + Go(free) + " free).\n\nShould I share your old larp's shaders instead? No extra room, nothing is deleted; only difference: when you switch from one larp to the other, the first session prepares a bit more.")))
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
                Tell(L("Étape 1 sur 3 : choisis le dossier du jeu.\n\nC'est celui qui contient le fichier game_scarlett_master.exe.", "Step 1 of 3: choose the game folder.\n\nIt's the one that contains the file game_scarlett_master.exe."));
                if (!ChooseGameDir() || !gameOk()) return;
            }
            report.Add("1/3 Dossier du jeu : " + File.ReadAllLines(gf)[0].Trim());
            string saves = Path.Combine(Here, @"data\7952987A\saves");
            if (!Directory.Exists(saves))
            {
                if (Ask(L("Étape 2 sur 3 (facultatif) : tu as déjà joué avec un autre dossier larp ?\n\nOui = je copie tes sauvegardes (l'ancien dossier n'est pas touché).\nNon = nouvelle partie.", "Step 2 of 3 (optional): have you already played with another larp folder?\n\nYes = I copy your saves (the old folder isn't touched).\nNo = new game.")))
                {
                    string old = PickFolder(L("Choisis ton ancien dossier larp (celui avec series-x.cmd)", "Choose your old larp folder (the one with series-x.cmd)"));
                    if (old != null)
                    {
                        string src = Path.Combine(old, @"data\7952987A");
                        if (!Directory.Exists(Path.Combine(src, "saves"))) src = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"larp\data\7952987A");
                        if (Directory.Exists(Path.Combine(src, "saves")))
                        {
                            foreach (var d in new[] { "saves", "storage" })
                                if (Directory.Exists(Path.Combine(src, d)))
                                    RunHidden("robocopy.exe", "\"" + Path.Combine(src, d) + "\" \"" + Path.Combine(Here, @"data\7952987A\" + d) + "\" /E /NFL /NDL /NJH /NJS /NP", Here);
                            report.Add("2/3 Sauvegardes copiées depuis " + src); Tell(L("Sauvegardes copiées ✓", "Saves copied ✓"));
                        }
                        else { Tell(L("Pas de sauvegarde trouvée dans ce dossier : nouvelle partie.", "No save found in this folder: new game."), MessageBoxImage.Warning); report.Add("2/3 Aucune sauvegarde trouvée"); }
                    }
                }
                else report.Add("2/3 Pas de reprise de sauvegardes");
            }
            // Fichiers NVIDIA officiels (DLSS, Streamline), comme VODKA : téléchargés depuis le GitHub de NVIDIA
            if (S(D(Inf["pc"])["vendeur"]) == "nvidia" && !NvidiaFilesOk())
            {
                Tell(L("Étape suivante : Nuance télécharge les fichiers NVIDIA officiels (DLSS et Streamline) depuis le GitHub de NVIDIA, environ 120 Mo, et vérifie chacun.\n\nIls ne sont pas dans le zip : c'est NVIDIA qui les fournit.", "Next step: Nuance downloads the official NVIDIA files (DLSS and Streamline) from NVIDIA's GitHub, about 120 MB, and checks each one.\n\nThey aren't in the zip: NVIDIA provides them."));
                string why = await GetNvidiaFiles(t => Tb("PlayNote").Text = t);
                if (why == null) report.Add("Fichiers NVIDIA officiels téléchargés et vérifiés (DLSS 310.9.16, Streamline 2.14.16)");
                else { report.Add("Fichiers NVIDIA : ECHEC (" + why + ")"); Tell(L("Les fichiers NVIDIA n'ont pas pu être téléchargés (", "The NVIDIA files could not be downloaded (") + why + L(").\n\nVérifie ta connexion puis appuie de nouveau sur INSTALLER.", ").\n\nCheck your connection, then press INSTALL again."), MessageBoxImage.Warning); return; }
            }
            bool heapOk = true;
            string larp = Path.Combine(Bin, "larp.exe");
            if (S(D(Inf["pc"])["vendeur"]) == "nvidia")
            {
                string now = RunHidden(larp, "nv-profile", Bin);
                if (!now.Contains("2048 MiB"))
                {
                    Tell(L("Étape 3 sur 3 : un petit réglage NVIDIA évite un plantage connu du jeu (erreur 0x887A0005).\n\nWindows va te demander l'autorisation : clique Oui.", "Step 3 of 3: a small NVIDIA setting avoids a known game crash (error 0x887A0005).\n\nWindows will ask for permission: click Yes."));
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
                Tell(L("C'est prêt ✓\n\nLa toute première partie prépare les shaders pour ta carte : 10 à 30 minutes au premier lancement, une seule fois. C'est normal, ne ferme pas le jeu.", "All set ✓\n\nThe very first session prepares the shaders for your card: 10 to 30 minutes at first launch, only once. That's normal, don't close the game."));
            }
            else
            {
                File.WriteAllLines(Path.Combine(Here, "INSTALLATION-INCOMPLETE.txt"), report, new UTF8Encoding(true));
                Tell(L("Le réglage NVIDIA n'a pas été fait (autorisation refusée ?). Sans lui, le jeu peut planter.\n\nAppuie de nouveau sur INSTALLER et clique Oui quand Windows demande.", "The NVIDIA setting wasn't done (permission refused?). Without it, the game may crash.\n\nPress INSTALL again and click Yes when Windows asks."), MessageBoxImage.Warning);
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
            E<Button>("BtnFr").Click += async (o, e) => await ChangeLangue(false);
            E<Button>("BtnEn").Click += async (o, e) => await ChangeLangue(true);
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
                ShowSplash(L("Changement de larp…", "Switching larp…"), Ext == null ? L("Nuance (intégré)", "Nuance (built-in)") : Path.GetFileName(Ext));
                await Refresh(); HideSplash();
            };
            E<Button>("BtnManage").Click += async (o, e) =>
            {
                if (Ext == null) return;
                string name = Path.GetFileName(Ext), flag = Path.Combine(ExtDir, ExtId + ".regle");
                if (!ExtManaged)
                {
                    if (!Ask(L("Laisser Nuance régler « " + name + " » ?\n\n• Nuance écrit dans son settings.ini la valeur sûre pour ton PC (résolution, mode DLSS/FSR, textures, ombres), puis l'ajuste après chaque partie.\n• Sa génération d'images, son Reflex et ses autres réglages restent les siens.\n• Une copie de ses réglages d'origine est gardée (settings.ini.avant-nuance) : « Rendre ses réglages d'origine » la remet.\n• Ses sauvegardes et ses shaders ne sont pas touchés.",
                        "Let Nuance tune \u201c" + name + "\u201d?\n\n• Nuance writes the safe value for your PC into its settings.ini (resolution, DLSS/FSR mode, textures, shadows), then adjusts it after each session.\n• Its frame generation, its Reflex and its other settings stay its own.\n• A copy of its original settings is kept (settings.ini.avant-nuance): \u201cGive back its settings\u201d puts it back.\n• Its saves and shaders are not touched."))) return;
                    Directory.CreateDirectory(ExtDir); File.WriteAllText(flag, Ext, new UTF8Encoding(false));
                    ShowSplash(L("Nuance règle " + name + "…", "Nuance is tuning " + name + "…"), L("valeur sûre pour ton PC", "safe value for your PC"));
                    await RunAdaptAsync("-Choisir recommande");
                    await RunAdaptAsync("-SansJeu");
                    await Refresh(); HideSplash();
                }
                else
                {
                    var r = MessageBox.Show(Win, L("Arrêter de régler « " + name + " » ?\n\nOui = lui rendre ses réglages d'origine (la copie gardée).\nNon = arrêter en gardant les réglages actuels.", "Stop tuning \u201c" + name + "\u201d?\n\nYes = give back its original settings (the kept copy).\nNo = stop and keep the current settings."), "Nuance", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                    if (r == MessageBoxResult.Cancel) return;
                    if (r == MessageBoxResult.Yes) await RunAdaptAsync("-Reinitialiser");
                    if (File.Exists(flag)) File.Delete(flag);
                    await Refresh();
                    if (r == MessageBoxResult.Yes) Tell(L("Réglages d'origine de « " + name + " » remis ✓", "Original settings of \u201c" + name + "\u201d put back ✓"));
                }
            };
            E<Button>("BtnReco").Click += async (o, e) => { await RunAdaptAsync("-Choisir recommande"); await Refresh(); };
            E<CheckBox>("MfgBox").Click += async (o, e) =>
            {
                var box = E<CheckBox>("MfgBox");
                if (box.IsChecked == true)
                {
                    string dll = MfgFound ?? (Inf.ContainsKey("mfg") ? S(Inf["mfg"]) : "");
                    if (dll == "" || !File.Exists(dll)) { box.IsChecked = false; Tell(L("MFGUnlocker.dll est introuvable sur ce PC.", "MFGUnlocker.dll can't be found on this PC."), MessageBoxImage.Warning); return; }
                    if (!Ask(L("Activer la génération d'images DLSS avec MFG-Unlocker ?\n\n• Sur RTX 20 et 30, NVIDIA ne la propose pas : MFG-Unlocker est un ajout non officiel, déjà sur ton PC :\n   " + dll + "\n• larp prévient qu'il peut casser le DLSS sur ces cartes. Si une partie a une erreur DLSS ou plante, Nuance revient tout seul à la génération FSR.\n• Nuance ne télécharge rien et ne modifie pas ce fichier.",
                        "Turn on DLSS frame generation with MFG-Unlocker?\n\n• On RTX 20 and 30, NVIDIA doesn't offer it: MFG-Unlocker is an unofficial add-on, already on your PC:\n   " + dll + "\n• larp warns it can break DLSS on these cards. If a session has a DLSS error or crashes, Nuance goes back to FSR frame generation by itself.\n• Nuance downloads nothing and doesn't change this file.")))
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
                if (File.Exists(b)) Process.Start("notepad.exe", "\"" + b + "\""); else Tell(L("Pas encore de bilan : il est écrit au premier lancement du jeu.", "No report yet: it is written at the first game launch."));
            };
            E<Button>("BtnReset").Click += async (o, e) =>
            {
                if (!Ask(L("Tout remettre à zéro ?\n\nLes réglages du jeu redeviennent ceux d'avant Nuance, et Nuance repart du réglage recommandé. Tes sauvegardes ne sont pas touchées.", "Reset everything?\n\nThe game settings go back to how they were before Nuance, and Nuance starts again from the recommended setting. Your saves are not touched."))) return;
                await RunAdaptAsync("-Reinitialiser");
                string ini = Path.Combine(Here, "adaptatif.ini"); if (File.Exists(ini)) File.Delete(ini);
                await Refresh(); Tell(L("Remis à zéro ✓", "Reset done ✓"));
            };
            E<Button>("BtnShortcut").Click += (o, e) =>
            {
                try
                {
                    string exe = Assembly.GetExecutingAssembly().Location;
                    string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Nuance.lnk");
                    dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    dynamic s = sh.CreateShortcut(lnk);
                    s.TargetPath = exe; s.WorkingDirectory = Here; s.IconLocation = exe + ",0"; s.Description = L("Nuance - GTA VI sur PC", "Nuance - GTA VI on PC");
                    s.Save();
                    Tell(L("Raccourci « Nuance » créé sur le Bureau ✓", "\u201cNuance\u201d shortcut created on the Desktop ✓"));
                }
                catch (Exception x) { Tell(L("Le raccourci n'a pas pu être créé : ", "The shortcut could not be created: ") + x.Message, MessageBoxImage.Warning); }
            };
            GameTimer.Interval = TimeSpan.FromSeconds(2);
            GameTimer.Tick += async (o, e) =>
            {
                if (Game == null || !Game.HasExited) return;
                GameTimer.Stop(); Game = null;
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Normal; } catch { }
                Win.WindowState = WindowState.Normal; Win.Activate();
                ShowSplash(L("Nuance regarde ta partie…", "Nuance is checking your session…"), L("Fluidité · carte graphique · mémoire", "Smoothness · graphics card · memory"));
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
                    if (runner == null || (!ownLauncher && game == "")) { Tell(L("Ce larp ne peut pas être lancé : ", "This larp can't be launched: ") + (runner == null ? L("son programme (larp.exe ou vodka.exe) est introuvable.", "its program (larp.exe or vodka.exe) can't be found.") : L("aucun dossier du jeu n'est réglé (ni dans ce larp, ni dans Nuance).", "no game folder is set (neither in this larp nor in Nuance).")) + L("\n\nChoisis « Nuance (intégré) », ou règle d'abord le dossier du jeu.", "\n\nChoose \u201cNuance (built-in)\u201d, or set the game folder first."), MessageBoxImage.Warning); return; }
                    if (Process.GetProcessesByName("larp").Length > 0 || Process.GetProcessesByName("vodka").Length > 0) { Tell(L("Le jeu tourne déjà.", "The game is already running.")); return; }
                    E<Button>("BtnPlay").IsEnabled = false; Tb("PlayNote").Text = L("Partie en cours (", "Playing (") + Path.GetFileName(Ext) + L(")… ferme le jeu pour revenir ici.", ")… close the game to come back here.");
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
                if (Process.GetProcessesByName("larp").Length > 0) { Tell(L("Le jeu tourne déjà.", "The game is already running.")); return; }
                if (S(D(Inf["pc"])["vendeur"]) == "nvidia" && !NvidiaFilesOk())
                {
                    E<Button>("BtnPlay").IsEnabled = false;
                    string why = await GetNvidiaFiles(t => Tb("PlayNote").Text = t);
                    E<Button>("BtnPlay").IsEnabled = true;
                    if (why != null) { Tell(L("Les fichiers NVIDIA manquent et n'ont pas pu être téléchargés (", "The NVIDIA files are missing and could not be downloaded (") + why + ").", MessageBoxImage.Warning); return; }
                }
                E<Button>("BtnPlay").IsEnabled = false; Tb("PlayNote").Text = L("Partie en cours… ferme le jeu pour revenir ici.", "Playing… close the game to come back here.");
                var psi = new ProcessStartInfo(Ps, "-NoProfile -ExecutionPolicy Bypass -Command \"& " + Quote(Adapt).Replace("\"", "\\\"") + HwArgs.Replace("\"", "\\\"") + (En ? " -Langue en" : "") + "\"");
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.WorkingDirectory = Here;
                Game = Process.Start(psi);
                Win.WindowState = WindowState.Minimized;
                // pendant la partie, Nuance ne prend rien au jeu
                try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle; } catch { }
                GameTimer.Start();
            };
        }

        // ------------------------------------------------------------ FR | EN (barre du haut)
        void PaintLangue()
        {
            E<Button>("BtnFr").Foreground = Hex(En ? "#8B93A7" : "#C9BEFF");
            E<Button>("BtnEn").Foreground = Hex(En ? "#C9BEFF" : "#8B93A7");
        }
        // Change la langue sur place : textes fixes, puis la dernière lecture réaffichée (rien n'est relancé ni perdu).
        // Pas pendant une partie, une installation, un chargement ou un téléchargement.
        async Task ChangeLangue(bool en)
        {
            if (en == En || Loading || Game != null || !E<Button>("BtnPlay").IsEnabled || !E<Button>("BtnUpdate").IsEnabled || E<Grid>("Splash").Visibility == Visibility.Visible) return;
            En = en;
            if (!LangueForcee) try { File.WriteAllText(Path.Combine(Here, "langue.txt"), en ? "en" : "fr", new UTF8Encoding(false)); } catch { }
            PoseTextes(Statiques);
            PaintLangue();
            var segs = E<Panel>("Segs");
            for (int k = 0; k < segs.Children.Count; k++) ((Border)segs.Children[k]).ToolTip = Noms[k];
            if (UpdateTexts != null) UpdateTexts();
            if (Inf != null) await Refresh(true);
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
