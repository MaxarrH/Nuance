# Installation en une fois de Nuance (lancee par Nuance.exe au premier lancement). Ne touche ni a Windows, ni au BIOS, ni aux pilotes.
#  1. demande le dossier du jeu (game-dir.txt)
#  2. reprend, si on le veut, les sauvegardes d'un ancien dossier larp (copie, l'ancien n'est pas modifie)
#  3. regle le tas de shaders NVIDIA a 2048 Mo (correctif officiel larp contre les crashs 0x887A0005 ; demande l'admin)
#  4. verifie la carte, le pilote, la VRAM et le Resizable BAR, et ecrit tout dans INSTALLATION.txt
param([switch]$FromLauncher)
$ErrorActionPreference = 'Stop'
$bin = $PSScriptRoot
$here = Split-Path -Parent $bin
$larp = Join-Path $bin 'larp.exe'
$report = New-Object System.Collections.Generic.List[string]
function Say([string]$s, [string]$color = 'Gray') { Write-Host $s -ForegroundColor $color; $report.Add($s) }
# Lit le reglage actuel (sans admin). Les messages de larp.exe sur stderr ne doivent pas arreter le script (PowerShell 5.1).
function Get-ShaderHeap { $old = $ErrorActionPreference; $ErrorActionPreference = 'Continue'; try { (& $larp nv-profile 2>&1 | ForEach-Object { "$_" } | Out-String).Trim() } finally { $ErrorActionPreference = $old } }

Say "=== Installation Nuance ($(Get-Date -Format 'yyyy-MM-dd HH:mm')) ===" 'Cyan'
if (Get-Process larp -ErrorAction SilentlyContinue) { throw 'Le jeu (larp.exe) tourne : ferme-le puis relance Nuance.exe.' }

# 1. Dossier du jeu
$gameFile = Join-Path $here 'game-dir.txt'
$ok = $false
if (Test-Path $gameFile) {
    $g = (Get-Content $gameFile -TotalCount 1).Trim()
    if (Test-Path (Join-Path $g 'game_scarlett_master.exe')) { Say "1/4 Dossier du jeu deja regle : $g" 'Green'; $ok = $true }
}
while (-not $ok) {
    $g = (Read-Host '1/4 Colle le chemin du dossier du jeu (celui qui contient game_scarlett_master.exe)').Trim().Trim('"')
    if ($g -and (Test-Path (Join-Path $g 'game_scarlett_master.exe'))) {
        & (Join-Path $bin 'configure.ps1') -GameDir $g 6>$null | Out-Null
        Say "1/4 Dossier du jeu : $((Get-Content $gameFile -TotalCount 1).Trim())" 'Green'; $ok = $true
    } else { Write-Host "   Pas de game_scarlett_master.exe dans '$g'. Reessaie." -ForegroundColor Yellow }
}

# 2. Sauvegardes d'un ancien dossier larp (facultatif)
$saves = Join-Path $here 'data\7952987A\saves'
if (Test-Path $saves) {
    Say '2/4 Sauvegardes deja presentes : rien a reprendre.' 'Green'
} else {
    $old = (Read-Host "2/4 Ancien dossier larp dont reprendre les sauvegardes (celui avec series-x.cmd ou Nuance.exe), ou Entree pour passer").Trim().Trim('"')
    if ($old) {
        $src = Join-Path $old 'data\7952987A'
        if (-not (Test-Path (Join-Path $src 'saves'))) { $src = Join-Path $env:LOCALAPPDATA 'larp\data\7952987A' }
        if (Test-Path (Join-Path $src 'saves')) {
            foreach ($d in 'saves', 'storage') {
                if (Test-Path (Join-Path $src $d)) {
                    robocopy (Join-Path $src $d) (Join-Path $here "data\7952987A\$d") /E /NFL /NDL /NJH /NJS /NP | Out-Null
                    if ($LASTEXITCODE -ge 8) { throw "Copie de $d echouee (robocopy $LASTEXITCODE)." }
                }
            }
            Say "2/4 Sauvegardes copiees depuis $src (l'ancien dossier n'est pas modifie ; ses reglages ne sont PAS repris)." 'Green'
        } else { Say "2/4 Aucune sauvegarde trouvee dans '$old' : partie neuve." 'Yellow' }
    } else { Say '2/4 Pas de reprise de sauvegardes.' }
}

# 3. Tas de shaders NVIDIA (larp.exe nv-profile, outil officiel de larp)
$heapOk = $false
$nvidia = (Test-Path (Join-Path $env:SystemRoot 'System32\nvidia-smi.exe')) -or [bool](Get-Command nvidia-smi -ErrorAction SilentlyContinue)
if (-not $nvidia) { $now = ''; $heapOk = $true; Say '3/4 Carte non NVIDIA : pas de reglage du tas de shaders (correctif propre a NVIDIA).' 'Yellow' }
elseif (($now = Get-ShaderHeap) -match '2048 MiB') {
    $heapOk = $true
    Say "3/4 Tas de shaders NVIDIA deja a 2048 Mo." 'Green'
} else {
    Write-Host '3/4 Reglage du tas de shaders NVIDIA a 2048 Mo : Windows va demander l''autorisation administrateur, clique Oui.' -ForegroundColor Cyan
    try {
        $p = Start-Process -FilePath $larp -ArgumentList 'nv-profile', '--mb', '2048' -Verb RunAs -Wait -PassThru
        $now = Get-ShaderHeap
        if ($now -match '2048 MiB') { $heapOk = $true; Say '3/4 Tas de shaders NVIDIA regle a 2048 Mo.' 'Green' }
        else { Say "3/4 ATTENTION : le reglage n'a pas pris ($now). Sans lui, crash 0x887A0005 apres le chargement." 'Red' }
    } catch { Say "3/4 ATTENTION : autorisation refusee. Relance Nuance.exe et clique Oui (sinon crash 0x887A0005)." 'Red' }
}

# 4. Verification du materiel (lecture seule)
Say '4/4 Verification du materiel :' 'Cyan'
$smi = Join-Path $env:SystemRoot 'System32\nvidia-smi.exe'
if (-not (Test-Path $smi)) { $smi = (Get-Command nvidia-smi -ErrorAction SilentlyContinue).Source }
if ($smi) {
    $q = (& $smi --query-gpu=name,driver_version,memory.total --format=csv,noheader 2>$null | Select-Object -First 1)
    Say "   Carte, pilote, VRAM : $q"
    $drv = [double](($q -split ',')[1].Trim())
    if ($drv -lt 580) { Say "   ATTENTION : pilote NVIDIA $drv ancien. Installe le dernier pilote Game Ready (nvidia.com) avant de jouer." 'Yellow' }
    $bar = (& $smi -q -d MEMORY 2>$null | Out-String)
    if ($bar -match 'BAR1 Memory Usage\s*\r?\n\s*Total\s*:\s*(\d+)\s*MiB') {
        $mb = [int]$Matches[1]
        if ($mb -gt 256) { Say "   Resizable BAR : actif ($mb Mo visibles du CPU)." 'Green' }
        else { Say "   Resizable BAR : INACTIF (256 Mo). Le jeu marche, mais l'activer dans le BIOS (Above 4G Decoding + Re-Size BAR Support) aide le streaming. Il faut parfois mettre a jour le BIOS ; a faire seulement si tu sais le faire." 'Yellow' }
    }
} else { $vc = (Get-CimInstance Win32_VideoController | Select-Object -First 1).Name; Say "   Carte : $vc (pas NVIDIA : ce build est fait pour NVIDIA, des defauts d'image sont possibles)." 'Yellow' }
$os = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$win = if ([int]$os.CurrentBuild -ge 22000) { 'Windows 11' } else { 'Windows 10' }
Say "   Windows : $win $($os.DisplayVersion) (build $($os.CurrentBuild))"
$ram = [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB)
Say "   RAM : $ram Go"
$cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name.Trim()
Say "   Processeur : $cpu"

Say ''
if ($FromLauncher) { Say 'Installation terminee : le jeu demarre.' 'Green' } else { Say 'Termine. Pour jouer : double-clic sur Nuance.exe.' 'Green' }
Say 'Le premier lancement compile les shaders pour ta carte : 10 a 30 minutes, une seule fois. C''est normal, ne ferme pas.' 'Yellow'
# INSTALLATION.txt marque l'installation comme faite : pas ecrit si le reglage NVIDIA manque, pour la refaire au prochain lancement.
if ($heapOk) { $report | Set-Content -Encoding utf8 (Join-Path $here 'INSTALLATION.txt') }
else {
    $report | Set-Content -Encoding utf8 (Join-Path $here 'INSTALLATION-INCOMPLETE.txt')
    Write-Host 'Le reglage NVIDIA manque : l''installation sera reproposee au prochain lancement.' -ForegroundColor Red
}
