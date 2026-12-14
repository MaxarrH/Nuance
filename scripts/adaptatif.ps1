# LarpMH adaptatif (2026-12-13) : lance le jeu avec des reglages adaptes a CE PC, puis les ajuste partie apres partie.
#
#  1. Detection (a chaque lancement, lecture seule) : carte graphique, memoire de la carte, processeur, RAM, ecran.
#  2. Niveau de depart prudent, d'apres une estimation de la puissance de la carte (table plus bas).
#  3. Apres chaque partie (au lancement suivant) : lecture de logs\play.log. Si 30 images/s ne tiennent pas et que
#     la carte est au bout -> un cran plus bas. Si tout tient avec de la marge, deux parties de suite -> un cran
#     plus haut. Un cran qui a echoue n'est plus retente (plafond). Une partie trop courte ne change rien.
#  4. Un reglage change par le joueur dans le menu du jeu (F10) n'est plus jamais touche ensuite.
#
# Ne touche jamais a Windows, aux pilotes ni au BIOS (le fichier d'echange : echange.ps1, a la demande du joueur). Ecrit seulement dans ce dossier :
#   data\7952987A\settings.ini (copie d'origine : settings.ini.avant-adaptatif), adaptatif\etat.json, BILAN.txt.
# REVENIR-AU-DEBUT.cmd remet tout comme avant le premier lancement adaptatif.
param(
    [switch]$Intro,
    [switch]$Reinitialiser,
    # Essais sans jeu : tout est calcule et affiche, rien n'est lance.
    [switch]$SansJeu,
    [string]$Journal,
    [double]$MinutesMin = 3,
    # Pour le lanceur Nuance : -Infos ecrit tout ce qu'il faut afficher (JSON) et ne change rien ;
    # -Choisir recommande|0..7 enregistre le choix du joueur ; -MonterToutSeul oui|non aussi.
    [switch]$Infos,
    [string]$Choisir,
    [string]$MonterToutSeul,
    # -DistanceAuto oui|non : Nuance peut reduire un peu la distance d'affichage quand le processeur limite (oui par defaut)
    [string]$DistanceAuto,
    # -Mfg <chemin de MFGUnlocker.dll>|non : generation d'images DLSS sur RTX 20/30 par MFG-Unlocker (deja sur le PC, jamais fourni)
    [string]$Mfg,
    # -AnalyseSeule -Journal <play.log> : lit une partie (par exemple d'un autre larp) et donne le verdict, sans rien changer.
    [switch]$AnalyseSeule,
    # Un AUTRE larp (ou VODKA) que le joueur laisse regler par Nuance : -Externe -DossierDonnees <son data> -EtatFichier <suivi
    # garde dans Nuance> -Partie <son logs\play.log>. Seulement ses lignes de settings.ini (resolution, mode DLSS/FSR, textures,
    # ombres) ; copie d'origine : settings.ini.avant-nuance. La console (Series S/X) est passee a son lanceur par Nuance.
    [switch]$Externe,
    # -Vodka (avec -Externe) : cet autre larp est VODKA. Il n'a pas de cle resolution dans settings.ini (Nuance lui donne
    # LARP_RESOLUTION au lancement) ; son upscaler et sa limite d'images sont poses seulement s'ils ne sont pas choisis.
    [switch]$Vodka,
    [string]$DossierDonnees,
    [string]$EtatFichier,
    [string]$Partie,
    # -Langue en : bilan (BILAN.txt) en anglais ; francais par defaut. L'etat (etat.json) reste toujours en francais.
    [string]$Langue = 'fr',
    [string]$Carte, [int]$VramMo, [int]$Coeurs, [int]$Fils, [int]$RamGo, [string]$Ecran, [string]$Processeur, [int]$Hz,
    # Limite de la memoire virtuelle de Windows (RAM + fichier d'echange), en Go ; lue par Nuance
    [int]$CommitGo,
    # Essais : -Rebar oui|non impose l'etat du Resizable BAR ; -CacheGo impose la taille du cache de shaders du pilote ecrit pendant la partie
    [string]$Rebar,
    # Essais : -EchangeAuto oui|non impose « fichier d'echange gere par Windows »
    [string]$EchangeAuto,
    [double]$CacheGo = -1
)
$ErrorActionPreference = 'Stop'
$bin = $PSScriptRoot
$here = Split-Path -Parent $bin
$stateDir = Join-Path $here 'adaptatif'
$statePath = Join-Path $stateDir 'etat.json'
$userIni = Join-Path $here 'adaptatif.ini'
$settingsDir = Join-Path $here 'data\7952987A'
$backupName = 'settings.ini.avant-adaptatif'
if ($Externe) {
    if (-not ($DossierDonnees -and $EtatFichier)) { throw '-Externe demande -DossierDonnees et -EtatFichier' }
    if (-not ($SansJeu -or $Infos -or $Choisir -or $MonterToutSeul -or $DistanceAuto -or $Mfg -or $Reinitialiser)) { throw '-Externe : Nuance ne lance pas un autre larp par ce script' }
    $statePath = $EtatFichier; $stateDir = Split-Path -Parent $EtatFichier
    $userIni = [IO.Path]::ChangeExtension($EtatFichier, '.ini')
    $settingsDir = Join-Path $DossierDonnees '7952987A'
    $backupName = 'settings.ini.avant-nuance'
}
$settingsPath = Join-Path $settingsDir 'settings.ini'
$logs = Join-Path $here 'logs'
$logPath = Join-Path $logs 'play.log'
if ($Partie) { $logPath = $Partie }
if ($Journal) { $logPath = $Journal }
$report = New-Object System.Collections.Generic.List[string]
function Say([string]$s, [string]$c = 'Gray') { Write-Host $s -ForegroundColor $c; $report.Add($s) }
$inv = [System.Globalization.CultureInfo]::InvariantCulture
# Texte du bilan dans la langue de Nuance (-Langue en : anglais)
function T([string]$fr, [string]$en) { if ($Langue -eq 'en') { $en } else { $fr } }
# Budget de streaming en Series X pour les cartes de 12 Go et moins (rien au-dessus : celui du jeu, ~6236 Mo).
# Le jeu veut ~6236 Mo en Series X. Un budget trop petit = des millions de chargements refuses (objets moins detailles ou absents).
# Valeurs tirees de la place libre mesuree le 13/12 (memoire hors streaming + 8 % de marge).
# Sans Resizable BAR, la carte compte un cran plus bas : 16 Go comme 12, 12 comme 10, 10 comme 8 (repere de Kelvaroq, 14/12).
function Budget-Streaming {
    $v = [int]$hw.vramMo
    if ($v -le 0) { return $null }
    if ($hw.rebar -eq $false) { $v = $(if ($v -ge 15000) { 12000 } elseif ($v -ge 11000) { 10000 } elseif ($v -ge 9500) { 8000 } else { 6000 }) }
    if ($v -gt 12500) { return $null }
    return $(if ($v -ge 11000) { 4700 } elseif ($v -ge 9500) { 4600 } elseif ($v -ge 7500) { 3300 } else { 2500 })
}
# Cache de shaders du pilote NVIDIA (%LOCALAPPDATA%\NVIDIA\DXCache), lecture seule : les fichiers ecrits pendant la derniere
# partie sont ceux du jeu. Le pilote les ouvre en entier a chaque demarrage ; au-dela de 8 Go (16 Go de RAM ou moins),
# 16 Go (jusqu'a 32 Go) ou 32 Go, Nuance propose de les mettre de cote (repere de Kelvaroq, 14/12). Rien n'est touche ici.
function Lire-CachePilote {
    if ($hw.vendeur -ne 'nvidia') { return $null }
    $seuil = $(if ($hw.ramGo -le 16) { 8 } elseif ($hw.ramGo -le 32) { 16 } else { 32 })
    $dossier = Join-Path $env:LOCALAPPDATA 'NVIDIA\DXCache'
    $r = [ordered]@{ go = 0.0; seuil = $seuil; totalGo = 0.0; fichiers = @() }
    try {
        $tous = @(Get-ChildItem -LiteralPath $dossier -File -Filter '*.nvph' -ErrorAction Stop)
        $r.totalGo = [math]::Round((($tous | Measure-Object Length -Sum).Sum) / 1GB, 1)
        if ($CacheGo -ge 0) { $r.go = $CacheGo; if ($CacheGo -gt $seuil) { $r.fichiers = @('essai') }; return $r }
        if (-not (Test-Path -LiteralPath $logPath)) { return $r }
        $j = Get-Item -LiteralPath $logPath
        # Debut de la partie : la premiere heure du journal (UTC) ; play.log est reecrit a chaque partie, sa date de creation reste l'ancienne
        $t0 = $null
        foreach ($l in (Get-Content -LiteralPath $logPath -TotalCount 400 -ErrorAction Stop)) { if ($l -match '(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)(\.\d+)?Z') { $t0 = [datetime]::SpecifyKind([datetime]::ParseExact($Matches[1], 'yyyy-MM-ddTHH:mm:ss', $inv), 'Utc').ToLocalTime(); break } }
        if (-not $t0) { return $r }
        $debut = $t0.AddMinutes(-2); $fin = $j.LastWriteTime.AddMinutes(2)
        $partie = @($tous | Where-Object { $_.LastWriteTime -ge $debut -and $_.LastWriteTime -le $fin })
        $r.go = [math]::Round((($partie | Measure-Object Length -Sum).Sum) / 1GB, 1)
        if ($r.go -gt $seuil) { $r.fichiers = @($partie | ForEach-Object { $_.FullName }) }
    } catch { }
    return $r
}
# Les decisions sont gardees en francais dans l'etat (Nuance les relit) : en anglais, seul le bilan affiche est traduit.
$decisionsEn = @(
    @("PLANTAGE de la carte pendant la partie (", "Graphics card CRASH during the session ("),
    @(") : un cran plus bas, et ce cran n'est plus retente.", "): one step lower, and that step is not tried again."),
    @("premiere partie avec ce build : les shaders se preparent encore pendant le jeu, elle ne compte pas.", "first session with this build: the shaders are still being prepared while playing, it doesn't count."),
    @("partie trop courte dans le monde (", "session too short in the world ("),
    @(" min, il en faut ", " min, it needs "),
    @(") : rien ne change.", "): nothing changes."),
    @("memoire de la carte pleine (", "card memory full ("),
    @(" %) : un cran plus bas.", " %): one step lower."),
    @("30 images/s pas tenues et carte au bout : un cran plus bas.", "30 fps not held and card maxed out: one step lower."),
    @("30 images/s pas tenues, mais la carte n'est pas au bout : c'est le processeur (ou des chargements) qui limite ; baisser l'image n'aiderait pas.", "30 fps not held, but the card is not maxed out: the processor (or loading) is the limit; lowering the picture wouldn't help."),
    @("tout tient avec de la marge. (Montee automatique coupee : valeur sure.)", "everything holds with headroom. (Automatic raise off: safe value.)"),
    @("deux parties de suite avec de la marge : un cran plus haut (plus belle image).", "two sessions in a row with headroom: one step higher (prettier picture)."),
    @("tout tient avec de la marge ; deja au plus haut permis pour cette carte.", "everything holds with headroom; already at the highest allowed for this card."),
    @("tout tient avec de la marge (1 partie sur 2 avant de monter d'un cran).", "everything holds with headroom (1 session of 2 before going one step up)."),
    @("tout tient, sans assez de marge pour monter : on garde ce cran.", "everything holds, without enough headroom to go up: keeping this step."),
    @(" Generation d'images DLSS (MFG-Unlocker) en echec pendant la partie : Nuance revient a la generation FSR (recochable dans Nuance).", " DLSS frame generation (MFG-Unlocker) failed during the session: Nuance goes back to FSR frame generation (can be ticked again in Nuance)."),
    @(" Objets sautes faute de pipeline pret ", " Objects skipped for lack of a ready pipeline "),
    @(" % du temps, avec de la marge : attente des pipelines ", " % of the time, with headroom: pipeline wait "),
    @(" Attente des pipelines remise a 3 ms (30 images/s pas tenues).", " Pipeline wait put back to 3 ms (30 fps not held)."),
    @(" Distance d'affichage reduite : ", " View distance lowered: "),
    @(" (moins d'objets detailles au loin, moins de travail pour le processeur).", " (fewer detailed objects far away, less work for the processor)."),
    @(" Distance d'affichage deja au plus bas permis (0,5).", " View distance already at the lowest allowed (0.5)."),
    @(" Tout est fluide : distance d'affichage remontee ", " Everything is smooth: view distance raised "),
    @(" min dans le monde, 30 images/s tenues ", " min in the world, 30 fps held "),
    @(" % du temps, p10 ", " % of the time, p10 "),
    @(" images/s, carte occupee p90 ", " fps, card busy p90 "),
    @(" %, preparation ", " %, preparing "),
    @(" ms, memoire de la carte ", " ms, card memory "),
    @("aucune partie a lire", "no session to read"),
    @("auto = non dans adaptatif.ini : le cran ne bouge plus (", "auto = non in adaptatif.ini: the step no longer moves ("),
    @("niveau impose dans adaptatif.ini : ", "level forced in adaptatif.ini: "),
    @("PLANTAGE par manque de memoire du PC (RAM et fichier d'echange) : baisser l'image n'aiderait pas, le cran ne change pas. Ferme les programmes lourds (navigateur...) et laisse Windows gerer le fichier d'echange.", "CRASH from lack of PC memory (RAM and page file): lowering the picture would not help, the step stays. Close heavy programs (browser...) and let Windows manage the page file."),
    @("le jeu s'est arrete avant d'arriver dans le monde (code ", "the game stopped before reaching the world (code "),
    @("). Deux fois de suite : la prochaine partie demarre en mode sur (cran le plus fluide, sans generation d'images).", "). Twice in a row: the next session starts in safe mode (smoothest step, no frame generation)."),
    @(") : rien ne change pour l'instant.", "): nothing changes for now."),
    @(" Un fichier du jeu ou de larp manque (code 0xC0000135) : relance l'installation de Nuance.", " A game or larp file is missing (code 0xC0000135): run Nuance's install again."),
    @("partie normale apres le mode sur : reglages normaux remis.", "normal session after safe mode: normal settings restored."),
    @("le jeu a manque de place pour charger les decors (budget de streaming plein) alors que la carte a encore de la memoire : budget de streaming agrandi de ", "the game ran out of room to load the scenery (streaming budget full) while the card still has memory: streaming budget raised by "),
    @(" %, sans changer de cran.", " %, without changing the step."),
    @("p90 inconnue", "p90 unknown"),
    @("30 images/s pas tenues (charge de la carte inconnue avec VODKA) : un cran plus bas pour essayer.", "30 fps not held (card load unknown with VODKA): one step down to try.")
)
function Decision-En([string]$d) {
    if ($Langue -ne 'en') { return $d }
    $d = $d -replace '^(\d{4}-\d\d-\d\d \d\d:\d\d) cran (\d+) -> (\d+) : ', '$1 step $2 -> $3: '   # ligne de l'historique
    foreach ($p in $decisionsEn) { $d = $d.Replace($p[0], $p[1]) }
    return $d
}

# ---------------------------------------------------------------- remise a zero
if ($Reinitialiser) {
    $backup = Join-Path $settingsDir $backupName
    if (Test-Path -LiteralPath $backup) { Copy-Item -LiteralPath $backup $settingsPath -Force; Write-Host 'Reglages du jeu remis comme avant le premier lancement adaptatif.' -ForegroundColor Green }
    if (Test-Path -LiteralPath $statePath) {
        $old = Join-Path $stateDir ('etat-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.json')
        Move-Item -LiteralPath $statePath $old
        Write-Host "Etat adaptatif mis de cote ($old) : le prochain lancement repart du reglage recommande." -ForegroundColor Green
    }
    return
}
if (-not $SansJeu -and -not $Infos -and -not $Choisir -and -not $MonterToutSeul -and -not $DistanceAuto -and -not $Mfg -and -not $AnalyseSeule -and (Get-Process larp -ErrorAction SilentlyContinue)) { throw 'Le jeu (larp.exe) tourne deja : ferme-le puis relance Nuance.exe.' }

# ---------------------------------------------------------------- 1. detection
function Get-Hardware {
    $hw = [ordered]@{ carte = ''; vendeur = 'autre'; vramMo = 0; pilote = ''; cpu = ''; coeurs = 0; fils = 0; ramGo = 0; ecranL = 1920; ecranH = 1080; hz = 0; disque = '' }
    $smi = Join-Path $env:SystemRoot 'System32\nvidia-smi.exe'
    if (-not (Test-Path $smi)) { $c = Get-Command nvidia-smi -ErrorAction SilentlyContinue; if ($c) { $smi = $c.Source } else { $smi = $null } }
    if ($smi) {
        try {
            $q = & $smi --query-gpu=name,driver_version,memory.total --format=csv,noheader,nounits 2>$null | Select-Object -First 1
            if ($q) { $p = $q -split ','; $hw.carte = $p[0].Trim(); $hw.pilote = $p[1].Trim(); $hw.vramMo = [int]$p[2].Trim(); $hw.vendeur = 'nvidia' }
        } catch { }
        # Resizable BAR (lecture seule) : sans lui, la fenetre BAR1 du processeur sur la carte fait 256 Mo ; avec, toute la memoire de la carte
        try {
            $m = (& $smi -q -d MEMORY 2>$null) -join "`n"
            if ($m -match '(?s)BAR1 Memory Usage\s*\n\s*Total\s*:\s*(\d+)\s*MiB') { $hw.bar1Mo = [int]$Matches[1] }
        } catch { }
    }
    $vcs = @(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | Where-Object { $_.Name -and $_.Name -notmatch 'Basic|Remote|Virtual|Parsec|Meta' })
    # Une carte NVIDIA est la : detection d'origine, inchangee (Nuance 1.0.0)
    $nvidiaVue = @($vcs | Where-Object { $_.Name -match 'NVIDIA|GeForce|RTX' }).Count -gt 0
    if (-not $hw.carte -and $nvidiaVue) {
        $best = $vcs | Sort-Object { if ($_.Name -match 'NVIDIA|GeForce|RTX') { 3 } elseif ($_.Name -match 'Radeon|AMD') { 2 } elseif ($_.Name -match 'Arc') { 1 } else { 0 } } -Descending | Select-Object -First 1
        if ($best) {
            $hw.carte = $best.Name.Trim()
            if ($hw.carte -match 'NVIDIA|GeForce') { $hw.vendeur = 'nvidia' } elseif ($hw.carte -match 'Radeon|AMD') { $hw.vendeur = 'amd' } elseif ($hw.carte -match 'Intel') { $hw.vendeur = 'intel' }
            # AdapterRAM plafonne a 4 Go : la vraie taille est dans la cle du pilote (qwMemorySize)
            $cls = 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}'
            Get-ChildItem $cls -ErrorAction SilentlyContinue | ForEach-Object {
                $k = Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue
                if ($k -and $k.DriverDesc -eq $best.Name -and $k.'HardwareInformation.qwMemorySize') { $hw.vramMo = [int]([uint64]$k.'HardwareInformation.qwMemorySize' / 1MB) }
            }
            if (-not $hw.vramMo -and $best.AdapterRAM) { $hw.vramMo = [int]($best.AdapterRAM / 1MB) }
        }
    }
    if (-not $hw.carte) {
        # Pas de carte NVIDIA : choix de la vraie carte (AMD, Intel), jamais la carte integree si une autre existe
        # Cle du pilote de chaque carte : vraie memoire (qwMemorySize ; AdapterRAM plafonne a 4 Go) et version Adrenalin (AMD)
        $reg = @{}
        $cls = 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}'
        Get-ChildItem $cls -ErrorAction SilentlyContinue | ForEach-Object {
            $k = Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue
            if ($k -and $k.DriverDesc -and -not $reg.ContainsKey([string]$k.DriverDesc)) { $reg[[string]$k.DriverDesc] = $k }
        }
        # Une carte integree au processeur (Ryzen ou Intel) n'est jamais choisie a cote d'une vraie carte :
        # avant, deux Radeon (RX 7900 XTX + Radeon Graphics du Ryzen) etaient a egalite et la premiere de Windows gagnait.
        $cands = @(foreach ($v in $vcs) {
            $k = $reg[[string]$v.Name]; $mo = 0
            if ($k -and $k.'HardwareInformation.qwMemorySize') { $mo = [int]([uint64]$k.'HardwareInformation.qwMemorySize' / 1MB) }
            if (-not $mo -and $v.AdapterRAM) { $mo = [int]($v.AdapterRAM / 1MB) }
            $integree = ($v.Name -match 'Radeon' -and $v.Name -notmatch '\bRX\b|\bPro\b|\bW\d{4}|Radeon VII') -or ($v.Name -match 'Intel' -and $v.Name -match 'UHD|Iris|HD Graphics|^Intel\(R\) Arc\(TM\) Graphics$')
            $prio = 0
            if ($v.Name -match 'NVIDIA|GeForce|RTX') { $prio = 3 } elseif ($v.Name -match 'Radeon|AMD') { $prio = 2 } elseif ($v.Name -match 'Arc') { $prio = 1 }
            if ($integree) { $prio = -1 }
            [pscustomobject]@{ v = $v; mo = $mo; prio = $prio; integree = [bool]$integree; k = $k }
        })
        $best = $cands | Sort-Object @{ Expression = 'prio'; Descending = $true }, @{ Expression = 'mo'; Descending = $true } | Select-Object -First 1
        if ($best) {
            $hw.carte = $best.v.Name.Trim()
            if ($hw.carte -match 'NVIDIA|GeForce') { $hw.vendeur = 'nvidia' } elseif ($hw.carte -match 'Radeon|AMD') { $hw.vendeur = 'amd' } elseif ($hw.carte -match 'Intel') { $hw.vendeur = 'intel' }
            $hw.vramMo = $best.mo
            $hw['integree'] = $best.integree
            $hw.pilote = [string]$best.v.DriverVersion
            if ($best.k -and $best.k.RadeonSoftwareVersion) { $hw.pilote = 'Adrenalin ' + [string]$best.k.RadeonSoftwareVersion + ' (' + $hw.pilote + ')' }
        }
    }
    $scr = $vcs | Where-Object { $_.CurrentHorizontalResolution } | Sort-Object { [int]$_.CurrentHorizontalResolution * [int]$_.CurrentVerticalResolution } -Descending | Select-Object -First 1
    if ($scr) { $hw.ecranL = [int]$scr.CurrentHorizontalResolution; $hw.ecranH = [int]$scr.CurrentVerticalResolution }
    # Processeur : Nuance.exe le donne deja (lu directement dans Windows, instantane) ; sinon WMI (~1 s)
    if (-not ($Processeur -and $Coeurs -and $Fils)) {
        $cpu = Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($cpu) { $hw.cpu = $cpu.Name.Trim(); $hw.coeurs = [int]$cpu.NumberOfCores; $hw.fils = [int]$cpu.NumberOfLogicalProcessors }
    }
    if ($scr -and $scr.CurrentRefreshRate) { $hw.hz = [int]$scr.CurrentRefreshRate }
    # Ecran principal tel que Windows l'affiche vraiment (taille et frequence), plus juste que WMI.
    # Nuance.exe le donne deja (-Ecran, -Hz) : rien a compiler ici.
    if (-not $Ecran) { try {
        if (-not ('NuanceEcran' -as [type])) {
            Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class NuanceEcran {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  public struct DEVMODE {
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
    public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields;
    public int dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
    public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
    public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
  }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
  public static int[] Principal() { var d = new DEVMODE(); d.dmSize = (short)Marshal.SizeOf(d); if (!EnumDisplaySettings(null, -1, ref d)) return null; return new[] { d.dmPelsWidth, d.dmPelsHeight, d.dmDisplayFrequency }; }
}
'@
        }
        $e = [NuanceEcran]::Principal()
        if ($e -and $e[0] -gt 0) { $hw.ecranL = $e[0]; $hw.ecranH = $e[1]; $hw.hz = $e[2] }
    } catch { } }
    $cs = Get-CimInstance Win32_ComputerSystem -ErrorAction SilentlyContinue
    if ($cs) { $hw.ramGo = [int][math]::Round($cs.TotalPhysicalMemory / 1GB) }
    return $hw
}
$hw = Get-Hardware
# Cache des shaders : celui de ce dossier, ou celui d'un ancien larp partage (cache-partage.txt, ecrit par Nuance a
# l'installation quand il n'y avait pas la place de le copier). larp n'efface jamais rien dans un cache.
$cacheDir = Join-Path $here 'cache'; $cachePartage = $false
$cpf = Join-Path $here 'cache-partage.txt'
if (Test-Path -LiteralPath $cpf) { $c0 = (Get-Content -LiteralPath $cpf -TotalCount 1).Trim(); if ($c0 -and (Test-Path -LiteralPath $c0)) { $cacheDir = $c0; $cachePartage = $true } }
# Disque du jeu : SSD ou disque dur (un disque dur fait des chargements lents et des accrocs).
# Lu une fois (~0,6 s) puis garde dans adaptatif\disque.txt (lettre=type) : le type d'un disque ne change pas.
try {
    $gf = Join-Path $here 'game-dir.txt'
    if (Test-Path $gf) {
        $drive = ((Get-Content $gf -TotalCount 1).Trim()).Substring(0, 1).ToUpperInvariant()
        $dk = Join-Path $here 'adaptatif\disque.txt'
        $known = if (Test-Path -LiteralPath $dk) { (Get-Content -LiteralPath $dk -TotalCount 1).Trim() } else { '' }
        if ($known -match "^$drive=(.+)$") { $hw.disque = $Matches[1] }
        else {
            $part = Get-Partition -DriveLetter $drive -ErrorAction Stop
            $pd = Get-PhysicalDisk -ErrorAction Stop | Where-Object { $_.DeviceId -eq [string]$part.DiskNumber } | Select-Object -First 1
            if ($pd) {
                $hw.disque = [string]$pd.MediaType; if ($pd.BusType -eq 'NVMe') { $hw.disque = 'SSD NVMe' }
                New-Item -ItemType Directory -Force (Join-Path $here 'adaptatif') | Out-Null
                "$drive=$($hw.disque)" | Set-Content -LiteralPath $dk -Encoding ascii
            }
        }
    }
} catch { }
# Valeurs imposees pour les essais (simuler un autre PC)
$vendeurReel = $hw.vendeur
if ($Carte) { $hw.carte = $Carte; if ($Carte -match 'NVIDIA|GeForce|RTX|GTX') { $hw.vendeur = 'nvidia' } elseif ($Carte -match 'Radeon|AMD') { $hw.vendeur = 'amd' } elseif ($Carte -match 'Intel|Arc') { $hw.vendeur = 'intel' } else { $hw.vendeur = 'autre' } }
if ($VramMo) { $hw.vramMo = $VramMo }
if ($Coeurs) { $hw.coeurs = $Coeurs }
if ($Fils) { $hw.fils = $Fils }
if ($RamGo) { $hw.ramGo = $RamGo }
# Resizable BAR : connu seulement sur NVIDIA (nvidia-smi) ; inconnu ailleurs, rien n'est change
$hw.rebar = $(if ($Rebar -eq 'oui') { $true } elseif ($Rebar -eq 'non') { $false } elseif ($hw.vendeur -eq 'nvidia' -and $hw.Contains('bar1Mo') -and [int]$hw.bar1Mo -gt 0) { [int]$hw.bar1Mo -ge 2048 } else { $null })
# Memoire virtuelle (commit limit = RAM + fichier d'echange) : lue seulement, Nuance ne touche jamais au fichier d'echange
$hw.commitGo = $(if ($CommitGo) { $CommitGo } else { try { [int]((Get-CimInstance Win32_OperatingSystem -Property TotalVirtualMemorySize).TotalVirtualMemorySize / 1MB) } catch { 0 } })
if ($Processeur) { $hw.cpu = $Processeur }
if ($Ecran -match '^(\d+)x(\d+)$') { $hw.ecranL = [int]$Matches[1]; $hw.ecranH = [int]$Matches[2] }
if ($Hz) { $hw.hz = $Hz }

# Famille de la carte : ce qu'elle sait faire (generation d'images DLSS, modele DLSS conseille)
$name = $hw.carte.ToUpperInvariant()
$famille = 'autre'
if ($hw.vendeur -eq 'nvidia') {
    if ($name -match 'RTX\s*50\d\d|RTX\s*PRO') { $famille = 'rtx50' }
    elseif ($name -match 'RTX\s*40\d\d|RTX\s*\d+\s*ADA') { $famille = 'rtx40' }
    elseif ($name -match 'RTX\s*30\d\d|RTX\s*A\d{4}') { $famille = 'rtx30' }
    elseif ($name -match 'RTX\s*20\d\d|TITAN RTX') { $famille = 'rtx20' }
    else { $famille = 'gtx' }
} elseif ($hw.vendeur -eq 'amd') { $famille = 'amd' } elseif ($hw.vendeur -eq 'intel') { $famille = 'intel' }
# Generation AMD et ray tracing materiel (larp s'arrete sans DirectX ray tracing : RX 5000 / RDNA 1, Vega, Polaris)
$integreeSeule = [bool]$hw['integree'] -and -not $Carte; $sansRT = ($famille -eq 'gtx'); $genAmd = ''
if ($famille -eq 'amd') {
    if ($name -match 'RX\s*9\d{3}') { $genAmd = 'RDNA 4' }
    elseif ($name -match 'RX\s*7\d{3}') { $genAmd = 'RDNA 3' }
    elseif ($name -match 'RX\s*6\d{3}') { $genAmd = 'RDNA 2' }
    elseif ($name -match 'RX\s*5\d{3}') { $genAmd = 'RDNA 1'; $sansRT = $true }
    elseif ($name -match 'VEGA|RADEON\s*VII|RX\s*5[0-9]0\b|RX\s*4[0-9]0\b|\bR[579]\s') { $genAmd = 'GCN'; $sansRT = $true }
    elseif ($integreeSeule) { $genAmd = 'integree' }
}
# NVIDIA : rien de plus (sortie identique a Nuance 1.0.0). Autres cartes : trois champs pour le lanceur.
if ($hw.Contains('integree')) { $hw.Remove('integree') }
if ($hw.vendeur -ne 'nvidia') { $hw.integree = $integreeSeule; $hw.generation = $genAmd; $hw.rt = -not $sansRT }
elseif ($vendeurReel -ne 'nvidia') { $hw.pilote = '' }   # essai d'une carte NVIDIA sur un PC qui n'en a pas : pas de pilote, comme avant
# Radeon : le build AMD de Nuance (bin\amd : larp 4.6 AMD et ses correctifs, celui du profil Best Balance) quand il est la.
# NVIDIA, Intel et un autre larp : rien ne change (bin\larp.exe).
$binLarp = $bin; $buildAmd = $false; $mesureeAmd = $false
if ($famille -eq 'amd' -and -not $sansRT -and -not $integreeSeule -and -not $Externe -and (Test-Path (Join-Path $bin 'amd\larp.exe'))) { $binLarp = Join-Path $bin 'amd'; $buildAmd = $true }
# Mesure sur une vraie Radeon : RX 7900 XTX avec le profil Best Balance (12/12/2026, 12 parties, ~3 h : 35 images/s tenues
# 93 a 98 % du temps). Les autres Radeon : estimation avec la marge habituelle.
if ($buildAmd -and $name -match 'RX\s*7900\s*XTX') { $mesureeAmd = $true }

# Puissance estimee, RTX 5080 = 100 (ordre de grandeur en 1440p avec ray tracing ; ESTIMATIONS, pas des mesures).
# Seule la RTX 5080 a ete mesuree dans ce jeu ; le reste se corrige tout seul apres les premieres parties.
$scores = @(
    @('RTX\s*5090', 150), @('RTX\s*4090', 135), @('RTX\s*5080', 100), @('RTX\s*4080', 90), @('RTX\s*5070\s*TI', 86),
    @('RTX\s*4070\s*TI\s*SUPER', 76), @('RTX\s*3090\s*TI', 70), @('RTX\s*4070\s*TI', 70), @('RTX\s*5070', 68),
    @('RTX\s*3090', 64), @('RTX\s*4070\s*SUPER', 64), @('RTX\s*3080\s*TI', 62), @('RTX\s*3080', 57), @('RTX\s*4070', 55),
    @('RTX\s*5060\s*TI', 50), @('RTX\s*3070\s*TI', 47), @('RTX\s*4060\s*TI', 44), @('RTX\s*3070', 44), @('RTX\s*5060', 42),
    @('RTX\s*2080\s*TI', 40), @('RTX\s*3060\s*TI', 38), @('RTX\s*4060', 34), @('RTX\s*2080', 32), @('RTX\s*2070\s*SUPER', 30),
    @('RTX\s*3060', 28), @('RTX\s*2070', 26), @('RTX\s*2060\s*SUPER', 24), @('RTX\s*2060', 20), @('RTX\s*3050', 18),
    @('RX\s*7900\s*XTX', 80), @('RX\s*9070\s*XT', 80), @('RX\s*7900\s*XT', 70), @('RX\s*9070', 70), @('RX\s*7900\s*GRE', 60),
    @('RX\s*7800\s*XT', 54), @('RX\s*6950', 52), @('RX\s*6900', 50), @('RX\s*6800\s*XT', 46), @('RX\s*7700', 44), @('RX\s*6800', 40),
    @('RX\s*9060', 38), @('RX\s*6750', 33), @('RX\s*6700', 31), @('RX\s*7600', 27), @('RX\s*6650', 25), @('RX\s*6600', 22),
    @('ARC\s*B580', 26), @('ARC\s*A770', 24), @('ARC\s*A750', 21)
)
$score = 0; $connue = $false
foreach ($s in $scores) { if ($name -match $s[0]) { $score = $s[1]; $connue = $true; break } }
if (-not $connue) {
    # Carte inconnue : d'apres sa memoire, et prudemment
    if ($hw.vramMo -ge 15000) { $score = 50 } elseif ($hw.vramMo -ge 11000) { $score = 35 } elseif ($hw.vramMo -ge 7500) { $score = 24 } else { $score = 12 }
}
# Processeur Intel a coeurs rapides et lents (12e a 14e generation, Core Ultra) : les coeurs lents n'ont qu'un fil chacun
$hybride = ($hw.cpu -match 'Intel') -and $hw.coeurs -ge 6 -and $hw.fils -lt (2 * $hw.coeurs)

# ---------------------------------------------------------------- 2. les crans
# Cran 0-1 : le jeu se croit sur Xbox Series S (charge prevue pour une console ~3x moins puissante).
# Cran 2-7 : Series X, avec une resolution de rendu de plus en plus haute (DLSS ou FSR remontent a l'ecran).
$crans = @(
    @{ console = 'series-s'; mode = 'performance';      part = 0.50 },
    @{ console = 'series-s'; mode = 'quality';          part = 0.667 },
    @{ console = 'series-x'; mode = 'ultra performance'; part = 0.33 },
    @{ console = 'series-x'; mode = 'performance';      part = 0.50 },
    @{ console = 'series-x'; mode = 'balanced';         part = 0.58 },
    @{ console = 'series-x'; mode = 'quality';          part = 0.667 },
    @{ console = 'series-x'; mode = 'ultra quality';    part = 0.77 },
    @{ console = 'series-x'; mode = 'native';           part = 1.0 }
)
$nomsCrans = @('0 Series S rapide', '1 Series S qualite', '2 Series X ultra performance', '3 Series X performance', '4 Series X equilibre', '5 Series X qualite', '6 Series X ultra qualite', '7 Series X natif')
if ($Langue -eq 'en') { $nomsCrans = @('0 Series S fast', '1 Series S quality', '2 Series X ultra performance', '3 Series X performance', '4 Series X balanced', '5 Series X quality', '6 Series X ultra quality', '7 Series X native') }

# Sortie (taille de l'image envoyee a l'ecran) en Series X : l'ecran, sans depasser 1440p (une sortie 4K fait
# travailler la generation d'images en 4K). 1080p si la carte a moins de 10 Go ou est peu puissante.
$sortieL = 2560; $sortieH = 1440
if ($hw.ecranH -lt 1440 -or $hw.vramMo -lt 10000 -or $score -lt 40) { $sortieL = 1920; $sortieH = 1080 }
elseif ($hw.ecranL -ge 3440 -and $hw.ecranH -eq 1440) { $sortieL = 3440 }
if ($hw.ecranH -ge 2160 -and $score -ge 120 -and $hw.vramMo -ge 16000) { $sortieL = 3840; $sortieH = 2160 }

# Generation d'images : DLSS (Streamline) sur RTX 40/50, sinon FSR (marche partout, 2x).
$streamline = Test-Path (Join-Path $bin 'streamline\sl.interposer.dll')
# VODKA (ou un autre larp) regle par Nuance : ses propres fichiers NVIDIA sont a cote de son programme (dossier parent de son data)
if ($Externe -and $DossierDonnees) { $racine = Split-Path -Parent $DossierDonnees; if ($racine -and (Test-Path (Join-Path $racine 'streamline\sl.interposer.dll'))) { $streamline = $true } }
$fgGen = 'fsr'; $fgX = '2x'
if ($famille -eq 'rtx50' -and $streamline) { $fgGen = 'dlss'; $fgX = '3x' }
elseif ($famille -eq 'rtx40' -and $streamline) { $fgGen = 'dlss'; $fgX = '2x' }
$upscaler = 'fsr'
if ($famille -in 'rtx50', 'rtx40', 'rtx30', 'rtx20') { $upscaler = 'dlss' }
# Modele DLSS : L (le plus beau) sur RTX 40/50 ; K sur RTX 20/30, ou les modeles recents coutent beaucoup plus cher.
$preset = ''
if ($famille -in 'rtx50', 'rtx40') { $preset = 'L' } elseif ($famille -in 'rtx30', 'rtx20') { $preset = 'K' }

# Cout estime d'un cran (ms de travail de la carte par image, scene la plus chargee).
# Modele mesure sur RTX 5080 en zone chargee (2026-12-12) : ~7,5 ms fixes + 5,4 ms par million de pixels rendus,
# + ~0,75 ms par million de pixels affiches pour la generation d'images. 30 images/s tiennent sous ~21 ms.
function Cout([int]$i) {
    $c = $crans[$i]
    if ($c.console -eq 'series-s') { $oL = 1920; $oH = 1080 } else { $oL = $sortieL; $oH = $sortieH }
    $out = $oL * $oH / 1e6
    $rendu = $out * $c.part * $c.part
    $ms = (7.5 + 5.4 * $rendu + 0.75 * $out) * 100.0 / [math]::Max($score, 5)
    if ($c.console -eq 'series-s') { $ms = $ms * 0.45 }   # estimation : charge Series S ~ 45 % de la Series X
    return $ms
}
# Reglage recommande = VALEUR SURE. Sur la carte mesuree dans ce jeu (RTX 5080), la limite mesuree (21 ms tient 30
# images/s dans la zone la plus chargee). Sur toute autre carte, l'estimation peut se tromper : marge de ~15 % (18 ms).
$mesuree = $name -match 'RTX\s*5080'
$budget = 18.0; if ($mesuree) { $budget = 21.0 }
$depart = 0
for ($i = 0; $i -lt $crans.Count; $i++) { if ((Cout $i) -le $budget) { $depart = $i } }
# Garde-fous de memoire de la carte
$max = $crans.Count - 1
if ($hw.vramMo -gt 0 -and $hw.vramMo -lt 6000) { $max = 0 } elseif ($hw.vramMo -gt 0 -and $hw.vramMo -lt 7500) { $max = 1 } elseif ($hw.vramMo -gt 0 -and $hw.vramMo -lt 10000) { $max = 4 }
if ($famille -eq 'gtx' -or $sansRT) { $max = [math]::Min($max, 1) }
if (-not $connue -or $famille -in 'amd', 'intel', 'autre') { $depart = $depart - 1 }   # inconnu ou non NVIDIA : un cran plus prudent
$depart = [math]::Max(0, [math]::Min($depart, $max))
if ($mesureeAmd) { $depart = [math]::Min(4, $max); $mesuree = $true }   # Best Balance : Series X equilibre (FSR equilibre), mesure

# Textures : selon la memoire de la carte
$textures = 'full'
if ($hw.vramMo -gt 0 -and $hw.vramMo -lt 7500) { $textures = '2 levels down' } elseif ($hw.vramMo -gt 0 -and $hw.vramMo -lt 11000) { $textures = '1 level down' }

# ---------------------------------------------------------------- etat
New-Item -ItemType Directory -Force $stateDir | Out-Null
$etat = $null
if (Test-Path -LiteralPath $statePath) { try { $etat = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json } catch { $etat = $null } }
if ($etat -and $etat.carte -ne $hw.carte) { Say "Carte changee ($($etat.carte) -> $($hw.carte)) : on repart du niveau de depart." 'Yellow'; $etat = $null }
if (-not $etat) {
    $etat = [pscustomobject]@{ version = 1; carte = $hw.carte; niveau = $depart; plafond = $max; bonnes = 0; parties = 0; dernierJournal = ''; ecrit = [pscustomobject]@{}; manuels = @(); historique = @() }
    if (Test-Path -LiteralPath $logPath) { $etat.dernierJournal = (Get-Item -LiteralPath $logPath).LastWriteTimeUtc.ToString('o') }   # une partie d'avant l'adaptatif n'est pas lue
    $nouveau = $true
} else { $nouveau = $false }
$etat.plafond = [math]::Min([int]$etat.plafond, $max)
# Attente des pipelines (ms) et distance d'affichage (object_detail_distance) ajustees partie apres partie
foreach ($kv in @(@('attente', 3), @('lod', '1'), @('lodBonnes', 0))) { if ($null -eq $etat.PSObject.Properties[$kv[0]]) { $etat | Add-Member -NotePropertyName $kv[0] -NotePropertyValue $kv[1] } }
$lodPas = @('0.5', '0.75', '1')
$etat.niveau = [math]::Max(0, [math]::Min([int]$etat.niveau, [int]$etat.plafond))

# Fichier du joueur (adaptatif.ini, ecrit par le lanceur Nuance) :
#   niveau = recommande (Nuance choisit et baisse d'un cran tout seul si ca rame) ou 0..7 (choix du joueur, impose)
#   monter_tout_seul = non (defaut, valeur sure) ou oui (monte d'un cran apres deux parties avec de la marge)
$auto = $true; $impose = -1; $monter = $false; $distAuto = $true; $mfgDll = ''
if (Test-Path -LiteralPath $userIni) {
    foreach ($l in Get-Content -LiteralPath $userIni) {
        $t = ($l -replace '[;#].*$', '').Trim()
        if ($t -match '^auto\s*=\s*(\S+)') { $auto = $Matches[1] -notmatch '^(non|no|0|off|false)$' }
        if ($t -match '^niveau\s*=\s*([0-7])$') { $impose = [int]$Matches[1] }
        if ($t -match '^monter_tout_seul\s*=\s*(\S+)') { $monter = $Matches[1] -match '^(oui|yes|1|on|true)$' }
        if ($t -match '^distance_auto\s*=\s*(\S+)') { $distAuto = $Matches[1] -notmatch '^(non|no|0|off|false)$' }
        if ($t -match '^mfg_unlocker\s*=\s*(.+)$') { $mfgDll = $Matches[1].Trim(); if ($mfgDll -match '^(non|no|0|off|false)$') { $mfgDll = '' } }
    }
}
# Generation d'images DLSS sur RTX 20/30 par MFG-Unlocker : seulement si le joueur l'a choisie, si le fichier est la,
# si Streamline est la, et si elle n'a pas deja echoue (coupee toute seule apres une erreur DLSS ou un plantage).
$mfgOn = $false
if ($mfgDll -and (Test-Path -LiteralPath $mfgDll) -and $famille -in 'rtx30', 'rtx20' -and $streamline -and -not $Externe -and -not [bool]$etat.mfgEchec) {
    $mfgOn = $true; $fgGen = 'dlss'; $fgX = '2x'
}
function Write-UserIni([string]$niv, [bool]$up, [bool]$dist, [string]$mfg) {
    $txt = @(
        '; Nuance : choix du joueur (ecrit par le lanceur Nuance ; on peut aussi le modifier a la main).',
        '; niveau = recommande : Nuance choisit une valeur sure pour ce PC, et baisse d''un cran tout seul si ca rame.',
        ';          0 a 7       : cran choisi par le joueur (0 le plus fluide, 7 le plus beau), Nuance n''y touche pas.',
        "niveau = $niv",
        '; monter_tout_seul = oui : apres deux parties avec beaucoup de marge, Nuance monte d''un cran (non par defaut).',
        "monter_tout_seul = $(if ($up) { 'oui' } else { 'non' })",
        '; distance_auto = oui : si le processeur limite, Nuance reduit un peu la distance d''affichage (0,75 puis 0,5) et la remet',
        ';                       quand tout redevient fluide. non : distance d''origine du jeu (1), toujours.',
        "distance_auto = $(if ($dist) { 'oui' } else { 'non' })",
        '; mfg_unlocker = <chemin de MFGUnlocker.dll> : generation d''images DLSS sur RTX 20/30 (fichier deja sur le PC,',
        ';                VODKA par exemple ; coupee toute seule si DLSS echoue). non : generation d''images FSR.',
        "mfg_unlocker = $(if ($mfg) { $mfg } else { 'non' })"
    )
    $txt | Set-Content -LiteralPath $userIni -Encoding ascii
}
if ($Choisir -or $MonterToutSeul -or $DistanceAuto -or $Mfg) {
    $niv = if ($impose -ge 0) { [string]$impose } else { 'recommande' }
    if ($Choisir -eq 'recommande') { $niv = 'recommande'; $etat.niveau = [math]::Min($depart, [int]$etat.plafond); $etat.bonnes = 0 }
    elseif ($Choisir -match '^[0-7]$') { $niv = $Choisir }
    if ($MonterToutSeul) { $monter = $MonterToutSeul -match '^(oui|yes|1|on|true)$' }
    if ($DistanceAuto) { $distAuto = $DistanceAuto -match '^(oui|yes|1|on|true)$'; if (-not $distAuto) { $etat.lod = '1'; $etat.lodBonnes = 0 } }
    if ($Mfg) { if ($Mfg -match '^(non|no|0|off|false)$') { $mfgDll = '' } elseif (Test-Path -LiteralPath $Mfg) { $mfgDll = $Mfg; $etat | Add-Member -NotePropertyName mfgEchec -NotePropertyValue $false -Force } }
    Write-UserIni $niv $monter $distAuto $mfgDll
    $etat | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $statePath -Encoding utf8
    return
}
if ($Infos) {
    $niveauAffiche = [int]$(if ($impose -ge 0) { $impose } else { $etat.niveau })
    # Memoire virtuelle conseillee : 26 Go en Series X (18 en Series S), plus la memoire de la carte (16 Go au plus),
    # que le pilote compte aussi (repere de Kelvaroq, 14/12 ; leur plancher RAM + carte + 8 Go n'est pas repris : 47,7 Go
    # suffisent a VODKA sur une RTX 5080 avec 32 Go, partie stable de 22 min le 13/12).
    $memoireConseillee = $(if ($crans[$niveauAffiche].console -eq 'series-x') { 26 } else { 18 }) + [int][math]::Min(16, [math]::Round($hw.vramMo / 1024))
    $cachePilote = Lire-CachePilote
    # Fichier d'echange gere par Windows : il grandit tout seul tant que le disque systeme a de la place ; pas d'alerte alors
    $pfAuto = $null; $libreSysGo = -1
    try { $pfAuto = [bool](Get-CimInstance Win32_ComputerSystem -Property AutomaticManagedPagefile).AutomaticManagedPagefile } catch { }
    try { $libreSysGo = [int]((Get-PSDrive -Name $env:SystemDrive.Substring(0, 1) -ErrorAction Stop).Free / 1GB) } catch { }
    if ($EchangeAuto -eq 'oui') { $pfAuto = $true } elseif ($EchangeAuto -eq 'non') { $pfAuto = $false }
    # Un fichier d'echange regle a la main peut grandir jusqu'a sa taille maximale : la memoire virtuelle possible est
    # RAM + somme des maximums (un maximum de 0 = gere par Windows pour ce fichier)
    $commitPossible = [int]$hw.commitGo
    if (-not $CommitGo -and $pfAuto -eq $false) {
        try {
            $pfs = @(Get-CimInstance Win32_PageFileSetting -ErrorAction Stop)
            if ($pfs.Count -gt 0 -and -not ($pfs | Where-Object { [int]$_.MaximumSize -eq 0 })) { $commitPossible = [math]::Max($commitPossible, [int]$hw.ramGo + [int](($pfs | Measure-Object MaximumSize -Sum).Sum / 1024)) }
        } catch { }
    }
    $manque = [math]::Max(0, $memoireConseillee - $commitPossible)
    $alerteMem = [bool]($hw.commitGo -gt 0 -and $manque -gt 0 -and -not ($pfAuto -and $libreSysGo -ge $manque + 5))
    $info = [ordered]@{
        pc = $hw; famille = $famille; puissance = $score; connue = [bool]$connue; mesuree = [bool]$mesuree; hybride = [bool]$hybride
        sortie = "${sortieL}x${sortieH}"; generation = "$fgGen $fgX"; modele = $preset; textures = $textures
        recommande = $depart; sousMinimum = [bool]((Cout 0) -gt $budget); plafond = [int]$etat.plafond; niveau = [int]$(if ($impose -ge 0) { $impose } else { $etat.niveau }); choixJoueur = ($impose -ge 0); monter = $monter
        mfg = $mfgDll; mfgActif = $mfgOn; mfgEchec = [bool]$etat.mfgEchec
        attente = [int]$etat.attente; lod = [string]$(if ($distAuto) { $etat.lod } else { '1' }); distanceAuto = $distAuto
        crans = @(for ($i = 0; $i -lt $crans.Count; $i++) { [ordered]@{ console = $crans[$i].console; mode = $crans[$i].mode; cout = [math]::Round((Cout $i), 1) } })
        historique = @($etat.historique | Select-Object -Last 5)
        installe = (Test-Path (Join-Path $here 'INSTALLATION.txt')) -and (Test-Path (Join-Path $here 'game-dir.txt'))
        dossierJeu = $(if (Test-Path (Join-Path $here 'game-dir.txt')) { (Get-Content (Join-Path $here 'game-dir.txt') -TotalCount 1).Trim() } else { '' })
        cache = $cacheDir; cachePartage = $cachePartage
        memoireVirtuelle = [int]$hw.commitGo
        memoireConseillee = [int]$memoireConseillee
        alerteMemoire = $alerteMem
        echangeAuto = $pfAuto; disqueSystemeLibreGo = $libreSysGo; memoireVirtuellePossible = $commitPossible
        rebar = $hw.rebar
        budgetStreamVodka = [int]$(if ($Externe -and $Vodka -and $hw.rebar -eq $false -and $crans[$niveauAffiche].console -eq 'series-x') { $bs = Budget-Streaming; if ($bs) { $bs } else { 0 } } else { 0 })
        cachePilote = $cachePilote
        modeSur = [bool]($null -ne $etat.PSObject.Properties['modeSur'] -and $etat.modeSur)
        partieLue = [bool]((Test-Path -LiteralPath $logPath) -and ((Get-Item -LiteralPath $logPath).LastWriteTimeUtc.ToString('o') -ne $etat.dernierJournal))
    }
    # Radeon seulement (sortie NVIDIA inchangee) : build AMD de Nuance et attente fixe de son profil
    if ($famille -eq 'amd') { $info.buildAmd = $buildAmd; $info.attenteFixe = $(if ($buildAmd) { 7 } else { 0 }); $info.limite = $(if ($buildAmd) { 35 } else { 30 }) }
    if (-not (Test-Path -LiteralPath $statePath)) { $etat | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $statePath -Encoding utf8 }
    $info | ConvertTo-Json -Depth 6 -Compress
    return
}

# ---------------------------------------------------------------- 3. lecture de la partie precedente
function Read-Session([string]$path) {
    $esc = [char]27
    $lines = Get-Content -LiteralPath $path | ForEach-Object { $_ -replace "$esc\[[0-9;]*m", '' }
    $w = New-Object System.Collections.Generic.List[object]
    $vramPct = 0; $fin = $false; $crash = $null; $affame = $false; $dlssEchec = $false; $memSys = $null; $refusSec = 0.0; $monde = $false
    foreach ($l in $lines) {
        # VODKA ecrit la meme ligne sans « about N% busy » : la charge de la carte est alors inconnue (-1)
        if ($l -match '([\d.]+) fps, .*?\(([\d.]+) ms preparing.*?(\d+) draws/frame(?:.*?about (\d+)% busy)?') {
            $d = [int]$Matches[3]
            if ($d -ge 1000) {
                $o = [pscustomobject]@{ fps = [double]::Parse($Matches[1], $inv); prep = [double]::Parse($Matches[2], $inv); busy = $(if ($Matches[4]) { [int]$Matches[4] } else { -1 }); saute = 0.0 }
                # objets sautes faute de pipeline pret (la fenetre de saut des pipelines)
                if ($l -match 'dropped per frame: ([\d.]+) without a host pipeline') { $o.saute = [double]::Parse($Matches[1], $inv) }
                $w.Add($o); $monde = $true
            }
        }
        # VODKA : « card memory summary ... card_mb=X budget_mb=Y »
        if ($l -match 'card memory summary .*?card_mb=(\d+) budget_mb=(\d+)') { $p = 100.0 * [int]$Matches[1] / [math]::Max(1, [int]$Matches[2]); if ($p -gt $vramPct) { $vramPct = $p } }
        if ($l -match "the card's own in use (\d+) MB of a budget of (\d+) MB") { $p = 100.0 * [int]$Matches[1] / [math]::Max(1, [int]$Matches[2]); if ($p -gt $vramPct) { $vramPct = $p } }
        if ($l -match 'title: ending') { $fin = $true }
        if (-not $crash -and $l -match '0x887A000[56]|device (removed|lost|hung)|DEVICE_REMOVED|panicked at') { $crash = $l.Trim() }
        if ($l -match 'starves streaming|stream budget .* starve|budget of \d+ MB was asked for at launch, and \d+ streamed loads') { $affame = $true }
        if ($l -match 'streamed memory: (\d+) refusals? of .*in the last (\d+) s') { $rs = [double]$Matches[1] / [math]::Max(1, [int]$Matches[2]); if ($rs -gt $refusSec) { $refusSec = $rs } }
        if (-not $memSys -and $l -match 'os error 1455|memory allocation of \d+ bytes failed|E_OUTOFMEMORY|paging file is too small') { $memSys = $l.Trim() }
        if ($l -match '0xBAD00004|0xBAD00001|DLSS frame generation is off for the rest of the run|DLSS Frame Generation stays off') { $dlssEchec = $true }
    }
    # La premiere minute dans le monde est ignoree (chargement, shaders encore en preparation)
    $jeu = @($w | Select-Object -Skip 12)
    $r = [ordered]@{ minutes = $jeu.Count * 5 / 60.0; tenu = 0.0; p10 = 0.0; carteP90 = 0; prepMed = 0.0; vramPct = $vramPct; fin = $fin; crash = $crash; affame = $affame; sautes = 0.0; dlssEchec = $dlssEchec; memSys = $memSys; refusSec = $refusSec; monde = $monde }
    if ($jeu.Count -gt 0) {
        $f = @($jeu.fps | Sort-Object); $b = @($jeu.busy | Sort-Object); $pr = @($jeu.prep | Sort-Object)
        $r.tenu = @($jeu | Where-Object { $_.fps -ge 29.0 }).Count / [double]$jeu.Count
        $r.p10 = $f[[int][math]::Floor(($f.Count - 1) * 0.10)]
        # Charge de la carte inconnue (VODKA) : -1
        $b = @($b | Where-Object { $_ -ge 0 })
        $r.carteP90 = $(if ($b.Count -gt 0) { $b[[int][math]::Floor(($b.Count - 1) * 0.90)] } else { -1 })
        $r.prepMed = $pr[[int][math]::Floor(($pr.Count - 1) * 0.50)]
        $r.sautes = @($jeu | Where-Object { $_.saute -gt 0 }).Count / [double]$jeu.Count
    }
    return [pscustomobject]$r
}
if ($AnalyseSeule) {
    if (-not (Test-Path -LiteralPath $logPath)) { '{}' ; return }
    $s = Read-Session $logPath
    [ordered]@{ minutes = [math]::Round($s.minutes, 1); tenu = [math]::Round(100 * $s.tenu); p10 = [math]::Round($s.p10, 1); carteP90 = $s.carteP90; crash = [bool]$s.crash
        quand = (Get-Item -LiteralPath $logPath).LastWriteTime.ToString('dd/MM HH:mm') } | ConvertTo-Json -Compress
    return
}

$decision = 'aucune partie a lire'; $limiteCpu = $false
if ((Test-Path -LiteralPath $logPath) -and -not $nouveau) {
    $stamp = (Get-Item -LiteralPath $logPath).LastWriteTimeUtc.ToString('o')
    if ($stamp -ne $etat.dernierJournal -or $Journal) {
        $s = Read-Session $logPath
        $etat.dernierJournal = $stamp
        $avant = [int]$etat.niveau
        $etat | Add-Member -NotePropertyName parties -NotePropertyValue ([int]$etat.parties + 1) -Force
        $txt = '{0:N1} min dans le monde, 30 images/s tenues {1:N0} % du temps, p10 {2:N1} images/s, carte occupee p90 {3}, preparation {4:N1} ms, memoire de la carte {5:N0} %' -f $s.minutes, (100 * $s.tenu), $s.p10, $(if ($s.carteP90 -ge 0) { "$($s.carteP90) %" } else { 'inconnue' }), $s.prepMed, $s.vramPct
        $mfgNote = ''
        if ($mfgOn -and ($s.dlssEchec -or $s.crash)) {
            $etat | Add-Member -NotePropertyName mfgEchec -NotePropertyValue $true -Force
            $mfgOn = $false; $fgGen = 'fsr'; $fgX = '2x'
            $mfgNote = " Generation d'images DLSS (MFG-Unlocker) en echec pendant la partie : Nuance revient a la generation FSR (recochable dans Nuance)."
        }
        $code = [int64]$(if ($null -ne $etat.PSObject.Properties['dernierCode']) { $etat.dernierCode } else { 0 })
        $codeHex = '0x{0:X8}' -f ([int64]$code -band [int64]4294967295)
        foreach ($kv in @(@('avantMonde', 0), @('modeSur', $false), @('streamPlus', 0))) { if ($null -eq $etat.PSObject.Properties[$kv[0]]) { $etat | Add-Member -NotePropertyName $kv[0] -NotePropertyValue $kv[1] } }
        $etaitSur = [bool]$etat.modeSur
        if ($s.monde -and -not $s.crash -and -not $s.memSys) { $etat.avantMonde = 0; $etat.modeSur = $false }
        if ($s.memSys) {
            # Manque de RAM ou de memoire virtuelle : ce n'est pas la carte graphique, baisser l'image n'y change rien
            $etat.bonnes = 0
            $decision = "PLANTAGE par manque de memoire du PC (RAM et fichier d'echange) : baisser l'image n'aiderait pas, le cran ne change pas. Ferme les programmes lourds (navigateur...) et laisse Windows gerer le fichier d'echange."
        } elseif ($s.crash) {
            $etat.niveau = [math]::Max(0, $avant - 1); $etat.plafond = [math]::Min([int]$etat.plafond, $avant - 1); $etat.bonnes = 0
            $decision = "PLANTAGE de la carte pendant la partie ($($s.crash)) : un cran plus bas, et ce cran n'est plus retente."
        } elseif (-not $s.monde -and $code -ne 0) {
            # Arret avant le monde avec un code d'erreur : deux fois de suite -> mode sur au prochain lancement
            $etat.avantMonde = [int]$etat.avantMonde + 1
            if ([int]$etat.avantMonde -ge 2) { $etat.modeSur = $true; $decision = "le jeu s'est arrete avant d'arriver dans le monde (code $codeHex). Deux fois de suite : la prochaine partie demarre en mode sur (cran le plus fluide, sans generation d'images)." }
            else { $decision = "le jeu s'est arrete avant d'arriver dans le monde (code $codeHex) : rien ne change pour l'instant." }
            if (([int64]$code -band [int64]4294967295) -eq [int64]3221225781) { $decision += " Un fichier du jeu ou de larp manque (code 0xC0000135) : relance l'installation de Nuance." }
        } elseif ([int]$etat.parties -le 1 -and -not $Journal) {
            $decision = "premiere partie avec ce build : les shaders se preparent encore pendant le jeu, elle ne compte pas. $txt"
        } elseif ($s.minutes -lt $MinutesMin) {
            $decision = "partie trop courte dans le monde ($('{0:N1}' -f $s.minutes) min, il en faut $MinutesMin) : rien ne change."
        } elseif (($s.affame -or $s.refusSec -ge 10000) -and $s.vramPct -lt 90 -and [int]$etat.streamPlus -lt 2 -and $s.minutes -ge $MinutesMin -and $crans[$avant].console -eq 'series-x' -and $hw.vramMo -gt 0 -and $hw.vramMo -le 12500) {
            # Budget de streaming plein (refus de chargement) alors que la carte a encore de la place : on agrandit le budget avant de baisser le cran
            $etat.streamPlus = [int]$etat.streamPlus + 1; $etat.bonnes = 0
            $decision = "le jeu a manque de place pour charger les decors (budget de streaming plein) alors que la carte a encore de la memoire : budget de streaming agrandi de $(25 * [int]$etat.streamPlus) %, sans changer de cran. $txt"
        } elseif ($s.vramPct -ge 97 -or $s.affame) {
            $etat.niveau = [math]::Max(0, $avant - 1); $etat.plafond = [math]::Min([int]$etat.plafond, $avant - 1); $etat.bonnes = 0
            $decision = "memoire de la carte pleine ($('{0:N0}' -f $s.vramPct) %) : un cran plus bas. $txt"
        } elseif ($s.tenu -lt 0.90 -or $s.p10 -lt 27.5) {
            if ($s.carteP90 -ge 92) {
                $etat.niveau = [math]::Max(0, $avant - 1); $etat.plafond = [math]::Min([int]$etat.plafond, $avant - 1); $etat.bonnes = 0
                $decision = "30 images/s pas tenues et carte au bout : un cran plus bas. $txt"
            } elseif ($s.carteP90 -lt 0 -and -not ($null -ne $etat.PSObject.Properties['baisseAveugle'] -and $etat.baisseAveugle)) {
                # VODKA ne donne pas la charge de la carte : un cran plus bas, une seule fois ; si la partie suivante ne tient
                # toujours pas, c'est le processeur (ou des chargements) qui limite et on ne baisse plus
                $etat.niveau = [math]::Max(0, $avant - 1); $etat.bonnes = 0
                if ($null -eq $etat.PSObject.Properties['baisseAveugle']) { $etat | Add-Member -NotePropertyName baisseAveugle -NotePropertyValue $true } else { $etat.baisseAveugle = $true }
                $decision = "30 images/s pas tenues (charge de la carte inconnue avec VODKA) : un cran plus bas pour essayer. $txt"
            } else {
                $etat.bonnes = 0
                $limiteCpu = $true
                $decision = "30 images/s pas tenues, mais la carte n'est pas au bout : c'est le processeur (ou des chargements) qui limite ; baisser l'image n'aiderait pas. $txt"
            }
        } elseif ($s.tenu -ge 0.98 -and $s.p10 -ge 29.5 -and $s.carteP90 -ge 0 -and $s.carteP90 -le 80) {
            $etat.bonnes = [int]$etat.bonnes + 1
            if (-not $monter) { $decision = "tout tient avec de la marge. (Montee automatique coupee : valeur sure.) $txt" }
            elseif ($etat.bonnes -ge 2 -and $avant -lt [int]$etat.plafond) { $etat.niveau = $avant + 1; $etat.bonnes = 0; $decision = "deux parties de suite avec de la marge : un cran plus haut (plus belle image). $txt" }
            elseif ($avant -ge [int]$etat.plafond) { $decision = "tout tient avec de la marge ; deja au plus haut permis pour cette carte. $txt" }
            else { $decision = "tout tient avec de la marge (1 partie sur 2 avant de monter d'un cran). $txt" }
        } else {
            $etat.bonnes = 0
            $decision = "tout tient, sans assez de marge pour monter : on garde ce cran. $txt"
        }
        # Une partie qui tient 30 images/s remet a zero la baisse « a l'aveugle » (VODKA)
        if ($s.minutes -ge $MinutesMin -and $s.tenu -ge 0.90 -and $s.p10 -ge 27.5 -and $null -ne $etat.PSObject.Properties['baisseAveugle']) { $etat.baisseAveugle = $false }
        if ($etaitSur -and -not $etat.modeSur) { $decision = "partie normale apres le mode sur : reglages normaux remis. " + $decision }
        $decision += $mfgNote
        # Reglages fins, seulement sur une partie qui compte (assez longue, pas la premiere, pas un plantage)
        $compte = -not $s.crash -and $s.minutes -ge $MinutesMin -and -not ([int]$etat.parties -le 1 -and -not $Journal)
        if ($compte -and -not $Externe) {
            $a0 = [int]$etat.attente
            if ($s.tenu -ge 0.95 -and $s.p10 -ge 29 -and $s.sautes -ge 0.10 -and $a0 -lt 5) {
                $etat.attente = $a0 + 1
                $decision += " Objets sautes faute de pipeline pret $('{0:N0}' -f (100 * $s.sautes)) % du temps, avec de la marge : attente des pipelines $a0 -> $($a0 + 1) ms."
            } elseif ($s.tenu -lt 0.90 -and $a0 -gt 3) {
                $etat.attente = 3
                $decision += " Attente des pipelines remise a 3 ms (30 images/s pas tenues)."
            }
        }
        if ($compte -and $distAuto) {
            $li = [array]::IndexOf($lodPas, [string]$etat.lod); if ($li -lt 0) { $li = 2 }
            if ($limiteCpu) {
                $etat.lodBonnes = 0
                if ($li -gt 0) { $etat.lod = $lodPas[$li - 1]; $decision += " Distance d'affichage reduite : $($lodPas[$li]) -> $($lodPas[$li - 1]) (moins d'objets detailles au loin, moins de travail pour le processeur)." }
                else { $decision += " Distance d'affichage deja au plus bas permis (0,5)." }
            } elseif ($li -lt 2 -and $s.tenu -ge 0.98 -and $s.p10 -ge 29.5) {
                $etat.lodBonnes = [int]$etat.lodBonnes + 1
                if ($etat.lodBonnes -ge 2) { $etat.lod = $lodPas[$li + 1]; $etat.lodBonnes = 0; $decision += " Tout est fluide : distance d'affichage remontee $($lodPas[$li]) -> $($lodPas[$li + 1])." }
            } else { $etat.lodBonnes = 0 }
        }
        $etat.historique = @($etat.historique) + @("$(Get-Date -Format 'yyyy-MM-dd HH:mm') cran $avant -> $($etat.niveau) : $decision") | Select-Object -Last 30
    }
}
$niveau = [int]$etat.niveau
$modeSur = [bool]($null -ne $etat.PSObject.Properties['modeSur'] -and $etat.modeSur)
if (-not $auto) { $decision = "auto = non dans adaptatif.ini : le cran ne bouge plus ($decision)" }
if ($impose -ge 0) { $niveau = [math]::Min($impose, $crans.Count - 1); $decision = "niveau impose dans adaptatif.ini : $impose" }
if (-not $auto -and $impose -lt 0) { $niveau = [int]$etat.niveau }
# Mode sur (deux arrets avant le monde) : cran 0 pour cette partie seulement, le cran enregistre ne change pas
if ($modeSur) { $niveau = 0 }

# ---------------------------------------------------------------- 4. reglages du cran
$c = $crans[$niveau]
$want = [ordered]@{}
if (-not $Externe) { $want['picture|upscaler'] = $upscaler }
$want['picture|upscaler_mode'] = $c.mode
$want['picture|texture_detail'] = $textures
# Autre larp : sa generation d'images et son Reflex restent les siens (ses fichiers DLSS/Streamline peuvent differer)
if (-not $Externe) { $want['picture|frame_generator'] = $fgGen; $want['picture|frame_generation'] = $fgX }
if ($modeSur -and -not $Externe) { $want['picture|frame_generation'] = 'off'; Say (T 'Mode sur (deux arrets avant le monde) : cran le plus fluide, sans generation d''images. Une partie normale remet les reglages.' 'Safe mode (two stops before the world): smoothest step, no frame generation. One normal session restores the settings.') 'Yellow' }
if ($hw.vendeur -eq 'nvidia' -and -not $Externe) { $want['picture|reflex'] = 'on' }
$resolutionCran = $(if ($c.console -eq 'series-x') { "${sortieL}x${sortieH}" } else { '1920x1080' })
if (-not ($Externe -and $Vodka)) { $want['picture|resolution'] = $resolutionCran }   # VODKA : LARP_RESOLUTION, donne par Nuance au lancement
$want['untested|directional_shadow_quality'] = 'medium'
$want['untested|local_shadow_quality'] = 'medium'
if ($buildAmd) {
    # Profil Best Balance (settings.ini de la RX 7900 XTX mesuree)
    if ($mesureeAmd) { $want['untested|directional_shadow_quality'] = 'default'; $want['untested|local_shadow_quality'] = 'default' }
    $want['picture|frame_rate'] = '40'; $want['untested|desired_fps'] = '40'; $want['picture|motion_blur'] = 'off'
    $want['untested|volumetrics_quality'] = 'medium'
    $want['untested|ped_max_texture_quality'] = 'medium'
    if ($hw.vramMo -ge 15000) { $want['untested|texture_quality'] = 'high' }
    $want['picture|antilag2'] = 'on'   # AMD Anti-Lag 2 (gere par ce build ; il se coupe tout seul pendant la generation d'images)
}
# Distance d'affichage (object_detail_distance ; VODKA et les larp plus anciens l'appellent encore lod_scale) : 1 = celle du jeu.
# On ecrit le nom que le fichier de CE larp utilise deja.
$cleDistance = 'object_detail_distance'
$sp0 = Join-Path $settingsDir 'settings.ini'
if (Test-Path -LiteralPath $sp0) {
    $txt0 = [IO.File]::ReadAllText($sp0)
    if ($txt0 -match '(?m)^\s*lod_scale\s*=' -and $txt0 -notmatch '(?m)^\s*object_detail_distance\s*=') { $cleDistance = 'lod_scale' }
}
$want["untested|$cleDistance"] = $(if ($distAuto) { [string]$etat.lod } else { '1' })

# settings.ini : on remplace nos lignes, on respecte celles que le joueur a changees depuis (elles deviennent manuelles)
New-Item -ItemType Directory -Force $settingsDir | Out-Null
$backup = Join-Path $settingsDir $backupName
if ((Test-Path -LiteralPath $settingsPath) -and -not (Test-Path -LiteralPath $backup)) { Copy-Item -LiteralPath $settingsPath $backup }
$lines = New-Object System.Collections.Generic.List[string]
if (Test-Path -LiteralPath $settingsPath) { foreach ($l in Get-Content -LiteralPath $settingsPath -Encoding UTF8) { $lines.Add($l) } }
function Find-Key([string]$section, [string]$key) {
    $cur = ''
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $t = $lines[$i].Trim()
        if ($t -match '^\[(.+)\]$') { $cur = $Matches[1].ToLowerInvariant(); continue }
        if ($cur -eq $section -and $t -match '^([A-Za-z0-9_]+)\s*=\s*([^;#]*)') { if ($Matches[1] -eq $key) { return @($i, $Matches[2].Trim()) } }
    }
    return @(-1, $null)
}
function Set-Key([string]$section, [string]$key, [string]$value) {
    $f = Find-Key $section $key
    if ($f[0] -ge 0) { $lines[$f[0]] = "$key = $value"; return }
    $at = -1; $cur = ''
    for ($i = 0; $i -lt $lines.Count; $i++) { $t = $lines[$i].Trim(); if ($t -match '^\[(.+)\]$') { $cur = $Matches[1].ToLowerInvariant(); if ($cur -eq $section) { $at = $i } } }
    if ($at -lt 0) { if ($lines.Count -gt 0 -and $lines[$lines.Count - 1].Trim()) { $lines.Add('') }; $lines.Add("[$section]"); $lines.Add("$key = $value"); return }
    $j = $at + 1
    while ($j -lt $lines.Count -and -not ($lines[$j].Trim() -match '^\[')) { $j++ }
    while ($j -gt $at + 1 -and -not $lines[$j - 1].Trim()) { $j-- }
    $lines.Insert($j, "$key = $value")
}
$ecrit = @{}; if ($etat.ecrit) { $etat.ecrit.PSObject.Properties | ForEach-Object { $ecrit[$_.Name] = [string]$_.Value } }
$manuels = New-Object System.Collections.Generic.List[string]; foreach ($m in @($etat.manuels)) { if ($m) { $manuels.Add([string]$m) } }
if ($Externe -and $Vodka) {
    # VODKA : upscaler (DLSS sur RTX, FSR ailleurs) et limite de 30 images/s seulement s'ils ne sont pas encore choisis
    # (absents ou default) : sans upscaler, le mode DLSS/FSR du cran n'aurait aucun effet. Deja poses par Nuance : suivis
    # comme les autres (un changement fait dans le jeu est garde).
    foreach ($kv in @(@('picture|upscaler', $upscaler), @('picture|frame_rate', '30'))) {
        $sec, $key = $kv[0] -split '\|', 2
        $now = (Find-Key $sec $key)[1]
        if ($ecrit.ContainsKey($kv[0]) -or -not $now -or $now -eq 'default') { $want[$kv[0]] = $kv[1] }
    }
    # Cle resolution ecrite par un Nuance plus ancien : VODKA ne la connait pas ; retiree si personne ne l'a changee depuis
    if ($ecrit.ContainsKey('picture|resolution')) {
        $f = Find-Key 'picture' 'resolution'
        if ($f[0] -ge 0 -and $f[1] -eq $ecrit['picture|resolution']) { $lines.RemoveAt([int]$f[0]) }
        $ecrit.Remove('picture|resolution')
    }
}
foreach ($k in $want.Keys) {
    $section, $key = $k -split '\|', 2
    $now = (Find-Key $section $key)[1]
    if ($ecrit.ContainsKey($k) -and $null -ne $now -and $now -ne $ecrit[$k] -and -not $manuels.Contains($k)) {
        $manuels.Add($k); Say "Reglage change par toi dans le jeu, garde tel quel desormais : $key = $now" 'Yellow'
    }
    if ($manuels.Contains($k)) { continue }
    Set-Key $section $key $want[$k]
    $ecrit[$k] = $want[$k]
}
# UTF-8 sans BOM, comme larp l'ecrit lui-meme (les commentaires accentues d'un autre larp restent intacts)
$nl = "`r`n"; if (Test-Path -LiteralPath $settingsPath) { if (-not ([IO.File]::ReadAllText($settingsPath).Contains("`r`n"))) { $nl = "`n" } }
[IO.File]::WriteAllText($settingsPath, (([string[]]$lines) -join $nl) + $nl, (New-Object System.Text.UTF8Encoding $false))
$etat.ecrit = [pscustomobject]$ecrit
$etat.manuels = @($manuels)
if ($auto -and $impose -lt 0 -and -not $modeSur) { $etat.niveau = $niveau }

# ---------------------------------------------------------------- 5. variables du lancement
$gameFile = Join-Path $here 'game-dir.txt'
Get-ChildItem env:LARP_* | ForEach-Object { Remove-Item "env:$($_.Name)" }
$env:LARP_CACHE_DIR = $cacheDir
$env:LARP_DATA_DIR = Join-Path $here 'data'
$env:LARP_FRAME_RATE = '30'   # la seule limite tenue partout, y compris sur RTX 5080 en zone chargee
$env:LARP_DLSS_PATH = Join-Path $bin 'dlss'
$env:LARP_FSR_PATH = Join-Path $bin 'fsr'
$env:LARP_DS_TRIGGERS = '1'
$env:LARP_PROMPTS = 'auto'
$env:LARP_TRAINER = '1'
$env:LARP_DISPLAY_MODE = 'borderless'
$env:LARP_MOUSE_CAMERA = 'direct'
if ($preset) { $env:LARP_DLSS_PRESET = $preset }
if ($fgGen -eq 'dlss') { $env:LARP_FG_BACKEND = 'streamline' }
if ($mfgOn) { $env:LARP_MFG_UNLOCKER = '1'; $env:LARP_MFG_UNLOCKER_DLL = $mfgDll }
$env:LARP_EVEN_PACING = '0'
$env:LARP_PIPELINE_WAIT_MS = [string][math]::Max(2, [math]::Min(5, [int]$etat.attente))   # 3 par defaut, ajuste de 2 a 5 apres chaque partie
$env:LARP_PIPELINE_SKIP_MS = '3000'
$env:LARP_KEEP_WORLD_LOAD = '1'
$env:LARP_AUDIO_LOCK = '1'
$env:LARP_DESCRIPTOR_STRIPES = '1'
# Processeur : 20 fils de chargement seulement sur les gros processeurs ; coeurs rapides seulement s'il y en a de deux sortes
if ($hw.fils -ge 24) { $env:LARP_DSTORAGE_WORKERS = '20' }
if ($hybride) { $env:LARP_CORES = 'fast'; $env:LARP_STORAGE_CORES = 'other' }
# RAM : reserve de chargement plus petite sous 24 Go
if ($hw.ramGo -ge 24) { $env:LARP_DSTORAGE_STAGING_MB = '128'; $env:LARP_UPLOAD_HEAP_SPARES = '8' } else { $env:LARP_DSTORAGE_STAGING_MB = '64'; $env:LARP_UPLOAD_HEAP_SPARES = '4' }
# Copies dans des tas a zero : +2 Go de memoire de la carte mesures ; seulement a 16 Go et plus
if ($hw.vramMo -ge 15000) { $env:LARP_ZEROED_COPIES = '1' } else { $env:LARP_ZEROED_COPIES = '0' }
$limite = '30'
if ($buildAmd) {
    # Build AMD : EXACTEMENT les variables de larp-amd-46-proxy.cmd (Best Balance, le meilleur build mesure sur Radeon),
    # aucune de celles de Nuance pour le build NVIDIA. Seuls les dossiers de donnees et de cache restent ceux de Nuance.
    Get-ChildItem env:LARP_* | Where-Object { $_.Name -notin 'LARP_DATA_DIR', 'LARP_CACHE_DIR' } | ForEach-Object { Remove-Item "env:$($_.Name)" }
    $env:LARP_FSR_PATH = $(if (Test-Path (Join-Path $binLarp 'fsr\amd_fidelityfx_loader_dx12.dll')) { Join-Path $binLarp 'fsr' } else { Join-Path $bin 'fsr' })
    $env:LARP_SHADER_REPLACE = Join-Path $binLarp 'shader-replace'
    $env:LARP_PROMPTS = 'playstation'
    $env:LARP_DS_TRIGGERS = '0'
    $env:LARP_KEYBOARD_DRIVING = '0'
    $env:LARP_DISPLAY_MODE = 'borderless'
    $env:LARP_PRELOAD_THREADS = 'high'
    $env:LARP_UPLOAD_HEAP_SPARES = '4'
    $env:LARP_PIPELINE_WAIT_MS = '7'      # anti-gel : un objet dont le pipeline n'est pas pret est saute quelques images
    $env:LARP_FPS_CAP = '35'              # le jeu demande 60 meme avec frame_rate 40
    $env:LARP_SKIP_BINK = '1'             # logos et intro sautes
    $env:LARP_FSR_FG_PROXY = '1'          # la chaine d'affichage d'AMD montre et cadence les images generees (FSR 3.1.7)
    $env:LARP_PERF_OVERLAY = 'mini'       # mini compteur (F9 : mini > complet > cache)
    $env:LARP_MNK = '1'                   # clavier/souris, touches de bin\amd\bindings.ini
    $env:LARP_BINDINGS_ONLY = '1'
    $limite = '35'
}
$args_ = @('--console', $c.console)
# Budget de streaming : recommandation larp pour les cartes de 12 Go et moins en Series X
$sb = Budget-Streaming
if ($c.console -eq 'series-x' -and $sb) {
    $sp = $(if ($null -ne $etat.PSObject.Properties['streamPlus']) { [int]$etat.streamPlus } else { 0 })
    $sb = [int][math]::Min(6236, $sb * (1 + 0.25 * $sp))
    $args_ += @('--stream-budget', [string]$sb)
}

# ---------------------------------------------------------------- 6. bilan
$report.Clear()
if ($Langue -eq 'en') { [System.Threading.Thread]::CurrentThread.CurrentCulture = $inv }   # bilan anglais : 5.3 ms (pas 5,3 ms)
Say "=== LarpMH adaptatif - $(Get-Date -Format 'yyyy-MM-dd HH:mm') ===" 'Cyan'
Say ((T "PC : {0} ({1} Mo, pilote {2}) ; {3} ({4} coeurs, {5} fils{6}) ; {7} Go de RAM ; ecran {8}x{9}" "PC: {0} ({1} MB, driver {2}); {3} ({4} cores, {5} threads{6}); {7} GB of RAM; screen {8}x{9}") -f $hw.carte, $hw.vramMo, $hw.pilote, $hw.cpu, $hw.coeurs, $hw.fils, $(if ($hybride) { T ', coeurs rapides et lents' ', fast and slow cores' } else { '' }), $hw.ramGo, $hw.ecranL, $hw.ecranH)
Say ((T "Puissance estimee : {0} (RTX 5080 = 100){1} ; famille {2}" "Estimated power: {0} (RTX 5080 = 100){1}; family {2}") -f $score, $(if ($connue) { '' } else { T ', carte inconnue de la table : estimation prudente' ', card not in the table: careful estimate' }), $famille)
if ($famille -eq 'amd' -and $sansRT) { Say ((T 'ATTENTION : carte AMD sans ray tracing materiel ({0}) : larp refuse de lancer le jeu sur cette carte (il lui faut une RX 6000 ou plus recente).' 'WARNING: AMD card without hardware ray tracing ({0}): larp refuses to start the game on this card (it needs an RX 6000 or newer).') -f $genAmd) 'Yellow' }
elseif ($buildAmd) { Say ((T 'Carte AMD {0} : build AMD de Nuance (larp 4.6 AMD, profil Best Balance) ; reglage {1}.' 'AMD card {0}: Nuance''s AMD build (larp 4.6 AMD, Best Balance profile); setting {1}.') -f $genAmd, $(if ($mesureeAmd) { T 'mesure sur cette carte' 'measured on this card' } else { T 'estime pour cette carte (mesure seulement sur RX 7900 XTX)' 'estimated for this card (only measured on RX 7900 XTX)' })) 'Green' }
elseif ($famille -eq 'amd') { Say ((T 'Carte AMD {0} : FSR pour l''image et la generation d''images. Ce build de larp n''a pas encore ete verifie sur une vraie Radeon : defauts d''image possibles.' 'AMD card {0}: FSR for upscaling and frame generation. This larp build has not been checked on a real Radeon yet: picture glitches possible.') -f $genAmd) 'Yellow' }
elseif ($famille -in 'intel', 'autre') { Say (T 'ATTENTION : ce build est fait et teste pour NVIDIA. Sur Intel il peut avoir des defauts d''image.' 'WARNING: this build is made and tested for NVIDIA. On Intel it may have picture glitches.') 'Yellow' }
if ($famille -eq 'gtx') { Say (T 'ATTENTION : carte sans ray tracing materiel (GTX ou plus ancienne) : le jeu risque de ne pas tourner.' 'WARNING: card without hardware ray tracing (GTX or older): the game may not run.') 'Yellow' }
if ($integreeSeule) { Say (T 'ATTENTION : seule une carte graphique integree au processeur a ete trouvee : le jeu risque de ne pas tourner.' 'WARNING: only graphics built into the processor were found: the game may not run.') 'Yellow' }
Say ((T "Derniere partie : " "Last session: ") + (Decision-En $decision))
Say ((T "Attente des pipelines : {0} ms ; distance d'affichage : {1}{2}" "Pipeline wait: {0} ms; view distance: {1}{2}") -f $(if ($buildAmd) { 7 } else { $etat.attente }), $want["untested|$cleDistance"], $(if ($distAuto) { T ' (ajustee si le processeur limite)' ' (adjusted if the processor is the limit)' } else { T ' (reglage automatique coupe)' ' (automatic setting off)' }))
Say ((T "Cran {0} sur 7 (depart {1}, plafond {2}) : {3}, image envoyee en {4}, generation d'images {5} {6}, textures {7}, modele DLSS {8}, limite {9} images/s" "Step {0} of 7 (start {1}, ceiling {2}): {3}, picture sent at {4}, frame generation {5} {6}, textures {7}, DLSS model {8}, limit {9} fps") -f $niveau, $depart, $etat.plafond, $nomsCrans[$niveau], $resolutionCran, $fgGen, $fgX, $textures, $(if ($preset) { $preset } else { '-' }), $limite) 'Green'
foreach ($m in $manuels) { Say ((T "  garde tel quel (change par toi) : " "  kept as is (changed by you): ") + $m) }
for ($i = 0; $i -lt $crans.Count; $i++) { Say ((T "  cran {0} : cout estime {1:N1} ms {2}" "  step {0}: estimated cost {1:N1} ms {2}") -f $nomsCrans[$i], (Cout $i), $(if ($i -eq $niveau) { T '<- maintenant' '<- now' } elseif ($i -gt $etat.plafond) { T '(au-dessus du plafond)' '(above the ceiling)' } else { '' })) }
if (@($etat.historique).Count) { Say (T 'Historique :' 'History:'); @($etat.historique) | Select-Object -Last 8 | ForEach-Object { Say ("  " + (Decision-En $_)) } }
$bilan = Join-Path $here 'BILAN.txt'; if ($Externe) { $bilan = [IO.Path]::ChangeExtension($EtatFichier, '.bilan.txt') }
$report | Set-Content -Encoding utf8 $bilan
$etat | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $statePath -Encoding utf8

if ($SansJeu) { Say ("Essai sans jeu : arguments {0} ; variables : {1}" -f ($args_ -join ' '), ((Get-ChildItem env:LARP_* | ForEach-Object { "$($_.Name)=$($_.Value)" }) -join ' ')); return }

# ---------------------------------------------------------------- 7. lancement (comme launch.ps1)
# Premier lancement (ou dossier du jeu introuvable) : installation (dossier du jeu, sauvegardes, correctif NVIDIA)
$needSetup = -not (Test-Path (Join-Path $here 'INSTALLATION.txt')) -or -not (Test-Path $gameFile)
if (-not $needSetup) { $needSetup = -not (Test-Path (Join-Path (Get-Content $gameFile -TotalCount 1).Trim() 'game_scarlett_master.exe')) }
if ($needSetup) { & (Join-Path $bin 'installer.ps1') -FromLauncher }
if (-not (Test-Path $gameFile)) { throw 'no game-dir.txt: run configure.cmd first' }
$gameDir = (Get-Content $gameFile -TotalCount 1).Trim()
$title = Join-Path $gameDir 'game_scarlett_master.exe'
if (-not (Test-Path $title)) { throw "no game at ${title}: run configure.cmd again" }
New-Item -ItemType Directory -Force $env:LARP_CACHE_DIR, $env:LARP_DATA_DIR, $logs | Out-Null
$log = Join-Path $logs 'play.log'
if (Test-Path -LiteralPath $log) { $arch = Join-Path $logs 'archive'; New-Item -ItemType Directory -Force $arch | Out-Null; Copy-Item -LiteralPath $log (Join-Path $arch ('play-' + (Get-Item -LiteralPath $log).LastWriteTime.ToString('yyyyMMdd-HHmmss') + '.log')) -Force }
Set-Location $here
$full = @('run', "`"$title`"", '--execute') + $args_ + @('--')
if (-not $Intro -and -not $buildAmd) { $full += '-skipToIIS' }   # build AMD : comme Best Balance (LARP_SKIP_BINK, pas de -skipToIIS)
if ($buildAmd) { $env:LARP_GAME_DIR = $gameDir }
Write-Host "jeu : $title ; journal : $log"
$p = Start-Process -FilePath (Join-Path $binLarp 'larp.exe') -ArgumentList $full -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
$null = $p.Handle
$p.WaitForExit()
Get-Content "$log.err" | Add-Content $log
Remove-Item -LiteralPath "$log.err"
# Code de sortie du jeu, lu a la prochaine analyse (plantage avant le monde, fichier manquant...)
try { $e2 = Get-Content -LiteralPath $statePath -Raw | ConvertFrom-Json; $e2 | Add-Member -NotePropertyName dernierCode -NotePropertyValue ([int64]$p.ExitCode) -Force; $e2 | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $statePath -Encoding utf8 } catch { }
# L'etat note la partie comme pas encore lue : elle le sera au prochain lancement
Write-Host "Partie terminee (code $($p.ExitCode)). Nuance ajuste les reglages d'apres cette partie ; le bilan detaille est dans BILAN.txt." -ForegroundColor Cyan
exit $p.ExitCode
