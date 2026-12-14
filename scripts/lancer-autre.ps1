# Nuance : lance un autre larp, ou VODKA, quand il n'a pas de bin\launch.ps1. Lance SEULEMENT le programme du jeu
# (larp.exe ou vodka.exe, ligne de commande de larp), jamais vodka-launcher.exe (sa page "PC Setup" modifie Windows).
# Ses donnees (sauvegardes, settings.ini) et son cache restent les siens. Journal : <Journaux>\play.log.
#
# VODKA : son lanceur pose des reglages LARP_* au demarrage (generation d'images DLSS sur RTX 20/30 par MFG-Unlocker
# ou le paquet INT8, modele DLSS, console, contenus achetes...). On les refait ici a l'identique a partir de son
# launcher-config.json (-VodkaConfig), d'apres son code (launcher/src-tauri/src/process.rs, v0.7.0), sans lancer son lanceur.
# VODKA regle par Nuance (-Gere) : ce que VODKA lit au lancement et pas dans settings.ini vient de Nuance et passe avant
# son launcher-config.json : resolution de sortie (LARP_RESOLUTION), modele DLSS (LARP_DLSS_PRESET, aucun hors RTX) et
# console (--console). MFG-Unlocker : seulement sur RTX 20/30 (comme avant) ; jamais sur RTX 40/50 (generation d'images
# DLSS native) ni hors NVIDIA.
param(
    [Parameter(Mandatory = $true)][string]$Exe,
    [Parameter(Mandatory = $true)][string]$Donnees,
    [Parameter(Mandatory = $true)][string]$Cache,
    [Parameter(Mandatory = $true)][string]$Jeu,
    [Parameter(Mandatory = $true)][string]$Journaux,
    # vide : la console choisie dans VODKA (ou Series X) ; sinon celle de Nuance (larp regle par Nuance)
    [ValidateSet('', 'series-x', 'series-s')][string]$Console = '',
    [string]$VodkaConfig = '',
    # VODKA regle par Nuance : -Gere -Resolution <LxH> [-DlssPreset <lettre>] -Famille <rtx50|rtx40|rtx30|rtx20|amd|...>
    [switch]$Gere,
    [string]$Resolution = '',
    [string]$DlssPreset = '',
    [string]$Famille = '',
    # -StreamBudget <Mo> (VODKA regle par Nuance, carte sans Resizable BAR) : budget de streaming un cran plus bas ;
    # un budget choisi dans le launcher-config.json de VODKA passe avant
    [int]$StreamBudget = 0,
    # Essai : affiche les reglages et la ligne de commande, ne lance rien
    [switch]$Montrer
)
$ErrorActionPreference = 'Stop'
$script:extra = @()
if ((Split-Path -Leaf $Exe) -notmatch '^(larp|vodka)\.exe$') { throw "programme refuse : $Exe (seulement larp.exe ou vodka.exe)" }
$title = Join-Path $Jeu 'game_scarlett_master.exe'
if (-not (Test-Path -LiteralPath $title)) { throw "jeu introuvable : $title" }
$dir = Split-Path -Parent $Exe
$vodka = (Split-Path -Leaf $Exe) -eq 'vodka.exe'

# Aucun reglage LARP_* herite : seulement ceux-ci (comme les lanceurs de larp et de VODKA)
Get-ChildItem env:LARP_* | ForEach-Object { Remove-Item "env:$($_.Name)" }
$env:LARP_DATA_DIR = $Donnees
$env:LARP_CACHE_DIR = $Cache
$env:LARP_GAME_DIR = $Jeu
function Find-Runtime([string]$sub, [string]$marker) {
    foreach ($d in (Join-Path $dir $sub), (Join-Path $dir "bin\$sub"), (Join-Path $Jeu "bin\$sub")) { if (Test-Path -LiteralPath (Join-Path $d $marker)) { return $d } }
    return $null
}
$dl = Find-Runtime 'dlss' 'nvngx_dlss.dll'; if ($dl) { $env:LARP_DLSS_PATH = $dl }
# FSR d'AMD : dossier fsr (LarpCity, VODKA) ou fidelityfx (certains builds AMD). Sans lui, un larp regle sur FSR
# n'a plus d'upscaler PC et le monde reste noir (vu le 12/12 sur RX 7900 XTX : "FSR not there: LARP_FSR_PATH unset").
$fs = Find-Runtime 'fsr' 'amd_fidelityfx_loader_dx12.dll'; if (-not $fs) { $fs = Find-Runtime 'fidelityfx' 'amd_fidelityfx_loader_dx12.dll' }; if ($fs) { $env:LARP_FSR_PATH = $fs }
$sl = Find-Runtime 'streamline' 'sl.interposer.dll'; if ($sl) { $env:LARP_STREAMLINE_DIR = $sl }

$args_ = @('run', "`"$title`"", '--execute')
$cons = $Console
$intro = $false
if ($vodka) {
    $env:LARP_LOG = 'info'; $env:NO_COLOR = '1'
    $xe = Find-Runtime 'xess' 'libxess.dll'; if (-not $xe) { $xe = Find-Runtime 'xess' 'libxess_fg.dll' }; if ($xe) { $env:LARP_XESS_PATH = $xe }
    $cfg = $null; $L = $null; $P = $null
    if ($VodkaConfig -and (Test-Path -LiteralPath $VodkaConfig)) {
        $raw = [IO.File]::ReadAllText($VodkaConfig).TrimStart([char]0xFEFF)
        $cfg = $raw | ConvertFrom-Json
        $L = $cfg.launch; $P = $cfg.paths
    }
    # valeur d'une option du lanceur, ou sa valeur par defaut (celles de VODKA v0.7.0)
    function Opt([string]$k, $def) { if ($L -and $null -ne $L.PSObject.Properties[$k] -and $null -ne $L.$k) { return $L.$k } else { return $def } }
    $sr = if ($P -and $P.shaderReplace) { [string]$P.shaderReplace } else { Join-Path $dir 'shader-replace' }
    if (Test-Path -LiteralPath $sr) { $env:LARP_SHADER_REPLACE = $sr }
    # touches clavier/souris : celles du lanceur, sinon bindings.ini du jeu ou des donnees (sans rien creer)
    foreach ($b in @($(if ($P) { [string]$P.bindings } else { '' }), (Join-Path $Jeu 'bindings.ini'), (Join-Path $Donnees 'bindings.ini'))) { if ($b -and (Test-Path -LiteralPath $b)) { $env:LARP_MNK_BINDINGS = $b; break } }
    # Generation d'images : XeSS si le jeu la demande, sinon MFG-Unlocker (RTX 20/30/40 : DLSS frame generation)
    $set = @{}
    $si = Join-Path $Donnees '7952987A\settings.ini'
    if (Test-Path -LiteralPath $si) { foreach ($ligne in Get-Content -LiteralPath $si -Encoding UTF8) { if ($ligne -match '^\s*([a-z_]+)\s*=\s*([^;#]*)') { $set[$Matches[1]] = $Matches[2].Trim() } } }
    $xmult = $null
    if ($set['frame_generator'] -eq 'xess') { switch ($set['frame_generation']) { '2x' { $xmult = '2' } '3x' { $xmult = '3' } '4x' { $xmult = '4' } } }
    if ($xmult) { $env:LARP_XESS_FG = $xmult }
    # Regle par Nuance : MFG-Unlocker seulement sur RTX 20/30 (regle d'avant : option de VODKA et fichier deja sur le PC) ;
    # jamais sur RTX 40/50 (generation d'images DLSS native) ni sur une carte non NVIDIA
    elseif ((Opt 'useMfgUnlocker' $true) -and $sl -and -not ($Gere -and $Famille -notin 'rtx20', 'rtx30')) {
        $m = [string](Opt 'mfgUnlocker' '')
        if (-not $m) { foreach ($c in (Join-Path $dir 'mfg\MFGUnlocker.dll'), (Join-Path $Jeu 'bin\mfg\MFGUnlocker.dll')) { if (Test-Path -LiteralPath $c) { $m = $c; break } } }
        if ($m -and (Test-Path -LiteralPath $m)) { $env:LARP_MFG_UNLOCKER = $m }
    }
    if ($Gere) {
        # valeurs de Nuance (sa sortie et son modele DLSS : L sur RTX 40/50, K sur RTX 20/30, aucun ailleurs)
        if ($Resolution -match '^\d{3,5}x\d{3,5}$') { $env:LARP_RESOLUTION = $Resolution }
        if ($DlssPreset -match '^[A-Za-z]$') { $env:LARP_DLSS_PRESET = $DlssPreset.ToUpperInvariant() }
    } else {
        $res = [string](Opt 'resolution' 'default'); if ($res -and $res -ne 'default') { $env:LARP_RESOLUTION = $res }
        $pre = [string](Opt 'dlssPreset' 'default'); if ($pre -and $pre -ne 'default') { $env:LARP_DLSS_PRESET = $pre }
    }
    $i8 = [string](Opt 'dlssInt8' 'off')
    if ($i8 -and $i8 -ne 'off') { $env:LARP_DLSS_INT8 = $i8; $d8 = Find-Runtime 'dlss-int8' 'dlssg_sm86.dll'; $env:LARP_DLSS_INT8_DIR = $(if ($d8) { $d8 } else { Join-Path $dir 'dlss-int8' }) }
    $owned = @(); if (Opt 'ultimateEdition' $false) { $owned += '9PN4LLBR8RCH' }; if (Opt 'viceCityPack' $false) { $owned += '9PLVSSH8849X' }
    if ($owned.Count) { $env:LARP_OWNED = $owned -join ',' }
    $env:LARP_RT = 'hardware'
    $env:LARP_SUBRENDER_WORKERS = [string](Opt 'subrenderWorkers' 8)
    $env:LARP_LAZY_PIPELINES = $(if (Opt 'lazyPipelines' $false) { '1' } else { '0' })
    $env:LARP_PERF_OVERLAY = $(if (Opt 'perfOverlay' $false) { '1' } else { '0' })
    $env:LARP_ULTRAWIDE = $(if (Opt 'ultrawide' $false) { '1' } else { '0' })
    if (Opt 'disableNativeMods' $false) { $env:LARP_NO_MODS = '1' } elseif ($P -and $P.modsDir -and (Test-Path -LiteralPath ([string]$P.modsDir))) { $env:LARP_MODS_DIR = [string]$P.modsDir }
    if (Opt 'hidePipelineBanner' $false) { $env:LARP_HIDE_PIPELINE_BANNER = '1' }
    $lang = [string](Opt 'gameLanguage' 'auto'); if ($lang -and $lang -ne 'auto') { $env:LARP_GAME_LANGUAGE = $lang }
    if (-not (Opt 'allowTearing' $true)) { $env:LARP_NO_TEARING = '1' }
    if (Opt 'vsync' $false) { $env:LARP_VSYNC = '1' }
    if (-not (Opt 'asyncCompute' $true)) { $env:LARP_ASYNC_COMPUTE = '0' }
    if (Opt 'weatherFix' $false) { $env:LARP_WEATHER_FIX = '1' }
    if (Opt 'gpuCrashDiagnostics' $false) { $env:LARP_D3D12_DRED = '1' }
    if (-not (Opt 'dsTriggers' $true)) { $env:LARP_DS_TRIGGERS = '0' }
    if (-not (Opt 'dsHaptics' $true)) { $env:LARP_DS_HAPTICS = '0' }
    $dts = [string](Opt 'dsTriggerStrength' 'strong'); if ($dts -in 'strong', 'medium', 'weak', 'off') { $env:LARP_DS_TRIGGER_STRENGTH = $dts }
    $dlb = [string](Opt 'dsLightbar' 'dynamic'); if ($dlb -and $dlb -ne 'dynamic') { $env:LARP_DS_LIGHTBAR = $dlb }
    $mb = Opt 'mipBias' $null; if ($null -ne $mb) { $env:LARP_MIP_BIAS = [string]$mb }
    $km = Opt 'keptMipsMb' $null; if ($null -ne $km) { $env:LARP_KEPT_MIPS_MB = [string]$km }
    $dc = Opt 'dstorageCacheGb' $null; if ($null -ne $dc) { $env:LARP_DSTORAGE_CACHE_GB = [string]$dc }
    if (-not $cons) { $cons = [string](Opt 'console' 'series-s') }
    foreach ($kv in @(@('streamBudget', '--stream-budget'), @('cardBudget', '--card-budget'))) { $v = Opt $kv[0] $null; if ($null -ne $v) { $script:extra += @($kv[1], [string]$v) } }
    if ($Gere -and $StreamBudget -gt 0 -and $null -eq (Opt 'streamBudget' $null)) { $script:extra += @('--stream-budget', [string]$StreamBudget) }
    $intro = -not (Opt 'skipIntro' $true)
} else {
    if (-not $cons) { $cons = 'series-x' }
}
if ($cons -notin 'series-x', 'series-s') { $cons = 'series-x' }
$args_ += @('--console', $cons)
if ($script:extra) { $args_ += $script:extra }
$args_ += '--'
if (-not $intro) { $args_ += '-skipToIIS' }

if ($Montrer) {
    "programme : $Exe"
    "regle par Nuance : $(if ($Gere) { 'oui' } else { 'non' })$(if ($vodka -and $VodkaConfig) { " ; launcher-config.json : $VodkaConfig" })"
    "arguments : $($args_ -join ' ')"
    Get-ChildItem env:LARP_* | Sort-Object Name | ForEach-Object { "$($_.Name)=$($_.Value)" }
    return
}
New-Item -ItemType Directory -Force $Donnees, $Cache, $Journaux | Out-Null
$log = Join-Path $Journaux 'play.log'
if (Test-Path -LiteralPath $log) { $arch = Join-Path $Journaux 'archive'; New-Item -ItemType Directory -Force $arch | Out-Null; Copy-Item -LiteralPath $log (Join-Path $arch ('play-' + (Get-Item -LiteralPath $log).LastWriteTime.ToString('yyyyMMdd-HHmmss') + '.log')) -Force }
Set-Location $dir
$p = Start-Process -FilePath $Exe -ArgumentList $args_ -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
$null = $p.Handle
$p.WaitForExit()
Get-Content "$log.err" | Add-Content $log
Remove-Item -LiteralPath "$log.err"
exit $p.ExitCode
