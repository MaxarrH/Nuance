# Nuance : fichier d'echange de Windows (memoire virtuelle), SEULEMENT a la demande du joueur, apres son accord.
# Nuance le lance avec les droits d'administrateur (Windows demande la permission). Il ne touche a rien d'autre.
#
#  -Action regler   : garde d'abord les reglages actuels (-Sauvegarde, une seule fois : la premiere copie reste),
#                     puis met le fichier d'echange " gere par le systeme " (le reglage d'origine de Windows, qui
#                     grandit tout seul quand il faut).
#  -Action remettre : remet les reglages gardes dans -Sauvegarde, puis renomme la copie (.remise).
#  -Essai           : montre ce qui serait fait (-WhatIf), sans droits d'administrateur et sans rien changer.
# Le changement s'applique au prochain redemarrage du PC. Resultat (ok / message d'erreur) dans -Resultat.
param(
    [Parameter(Mandatory = $true)][ValidateSet('regler', 'remettre')][string]$Action,
    [Parameter(Mandatory = $true)][string]$Sauvegarde,
    [Parameter(Mandatory = $true)][string]$Resultat,
    [switch]$Essai
)
$ErrorActionPreference = 'Stop'
$journal = New-Object System.Collections.Generic.List[string]
function Note([string]$s) { $journal.Add($s) }
try {
    $cs = Get-CimInstance Win32_ComputerSystem
    $actuels = @(Get-CimInstance Win32_PageFileSetting -ErrorAction SilentlyContinue | ForEach-Object { [ordered]@{ nom = [string]$_.Name; initial = [int]$_.InitialSize; maximum = [int]$_.MaximumSize } })
    if ($Action -eq 'regler') {
        if (-not (Test-Path -LiteralPath $Sauvegarde)) {
            $copie = [ordered]@{ date = (Get-Date).ToString('yyyy-MM-dd HH:mm'); gereParWindows = [bool]$cs.AutomaticManagedPagefile; fichiers = $actuels }
            if ($Essai) { Note "copie (essai, non ecrite) : $($copie | ConvertTo-Json -Compress -Depth 4)" }
            else { $copie | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $Sauvegarde -Encoding UTF8; Note "copie gardee : $Sauvegarde" }
        } else { Note "copie deja gardee : $Sauvegarde (la premiere reste)" }
        if ($cs.AutomaticManagedPagefile) { Note 'deja gere par le systeme : rien a changer' }
        else {
            Set-CimInstance -InputObject $cs -Property @{ AutomaticManagedPagefile = $true } -WhatIf:$Essai
            Note 'fichier d''echange mis 'gere par le systeme''
        }
    } else {
        if (-not (Test-Path -LiteralPath $Sauvegarde)) { throw "aucune copie gardee ($Sauvegarde)" }
        $copie = Get-Content -LiteralPath $Sauvegarde -Raw -Encoding UTF8 | ConvertFrom-Json
        $auto = [bool]$copie.gereParWindows
        if ($auto) {
            if (-not $cs.AutomaticManagedPagefile) { Set-CimInstance -InputObject $cs -Property @{ AutomaticManagedPagefile = $true } -WhatIf:$Essai }
            Note 'remis : gere par le systeme'
        } else {
            if ($cs.AutomaticManagedPagefile) { Set-CimInstance -InputObject $cs -Property @{ AutomaticManagedPagefile = $false } -WhatIf:$Essai }
            $voulus = @($copie.fichiers)
            # les fichiers d'echange qui n'etaient pas dans la copie sont retires de la liste de Windows
            foreach ($s in @(Get-CimInstance Win32_PageFileSetting -ErrorAction SilentlyContinue)) {
                if (-not ($voulus | Where-Object { $_.nom -eq $s.Name })) { Remove-CimInstance -InputObject $s -WhatIf:$Essai; Note "retire : $($s.Name)" }
            }
            foreach ($v in $voulus) {
                $s = Get-CimInstance Win32_PageFileSetting -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq $v.nom } | Select-Object -First 1
                if (-not $s) {
                    if ($Essai) { Note "cree (essai) : $($v.nom)"; continue }
                    $s = New-CimInstance -ClassName Win32_PageFileSetting -Property @{ Name = [string]$v.nom }
                }
                Set-CimInstance -InputObject $s -Property @{ InitialSize = [uint32]$v.initial; MaximumSize = [uint32]$v.maximum } -WhatIf:$Essai
                Note "remis : $($v.nom) $($v.initial)-$($v.maximum) Mo"
            }
        }
        if (-not $Essai) { Move-Item -LiteralPath $Sauvegarde ($Sauvegarde + '.remise') -Force }
    }
    (@('ok') + $journal) | Set-Content -LiteralPath $Resultat -Encoding UTF8
} catch {
    (@('erreur : ' + $_.Exception.Message) + $journal) | Set-Content -LiteralPath $Resultat -Encoding UTF8
    exit 1
}
