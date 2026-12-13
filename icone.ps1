# Dessine l'icone Nuance (carre arrondi en degrade violet -> bleu, "N" blanc) en plusieurs tailles et ecrit nuance.ico + apercu PNG.
param([string]$Out = 'nuance.ico', [string]$Png = 'nuance-256.png')
Add-Type -AssemblyName System.Drawing
function Draw([int]$s) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.TextRenderingHint = 'AntiAliasGridFit'; $g.InterpolationMode = 'HighQualityBicubic'
    $g.Clear([System.Drawing.Color]::Transparent)
    $m = [math]::Max(1, [int]($s * 0.04)); $w = $s - 2 * $m; $r = [int]($s * 0.24)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($m, $m, $r, $r, 180, 90); $path.AddArc($m + $w - $r, $m, $r, $r, 270, 90)
    $path.AddArc($m + $w - $r, $m + $w - $r, $r, $r, 0, 90); $path.AddArc($m, $m + $w - $r, $r, $r, 90, 90); $path.CloseFigure()
    $rect = New-Object System.Drawing.Rectangle $m, $m, $w, $w
    $br = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(255, 0x8B, 0x7C, 0xF6)), ([System.Drawing.Color]::FromArgb(255, 0x5E, 0xC4, 0xFF)), 45.0
    $g.FillPath($br, $path)
    # leger voile sombre en bas pour la profondeur
    $shade = New-Object System.Drawing.Drawing2D.LinearGradientBrush $rect, ([System.Drawing.Color]::FromArgb(0, 0, 0, 0)), ([System.Drawing.Color]::FromArgb(60, 15, 17, 21)), 90.0
    $g.FillPath($shade, $path)
    $fs = [single]($s * 0.62)
    $font = New-Object System.Drawing.Font 'Segoe UI Black', $fs, ([System.Drawing.FontStyle]::Bold), ([System.Drawing.GraphicsUnit]::Pixel)
    $sf = New-Object System.Drawing.StringFormat; $sf.Alignment = 'Center'; $sf.LineAlignment = 'Center'
    $tr = New-Object System.Drawing.RectangleF 0, ([single]($s * 0.02)), $s, $s
    $g.DrawString('N', $font, [System.Drawing.Brushes]::White, $tr, $sf)
    $g.Dispose()
    return $bmp
}
$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) { $b = Draw $s; $ms = New-Object IO.MemoryStream; $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); if ($s -eq 256) { $b.Save((Join-Path (Get-Location) $Png), [System.Drawing.Imaging.ImageFormat]::Png) }; $b.Dispose(); , $ms.ToArray() }
$o = New-Object IO.MemoryStream; $wr = New-Object IO.BinaryWriter $o
$wr.Write([uint16]0); $wr.Write([uint16]1); $wr.Write([uint16]$sizes.Count)
$off = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $d = $pngs[$i]
    $wr.Write([byte]($s % 256)); $wr.Write([byte]($s % 256)); $wr.Write([byte]0); $wr.Write([byte]0)
    $wr.Write([uint16]1); $wr.Write([uint16]32); $wr.Write([uint32]$d.Length); $wr.Write([uint32]$off); $off += $d.Length
}
foreach ($d in $pngs) { $wr.Write($d) }
[IO.File]::WriteAllBytes((Join-Path (Get-Location) $Out), $o.ToArray())
"ok $((Get-Item $Out).Length) octets"
