param(
    [string]$Source = (Join-Path $PSScriptRoot "..\src\Translato\Assets\AppIcon.source.png"),
    [string]$OutDir = (Join-Path $PSScriptRoot "..\src\Translato\Assets")
)

Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = "Stop"
$src = [System.Drawing.Image]::FromFile((Resolve-Path $Source))

function Resize([System.Drawing.Image]$img, [int]$size) {
    $cur = $img
    while ($cur.Width / 2 -ge $size) {
        $half = New-Object System.Drawing.Bitmap ([int]($cur.Width / 2)), ([int]($cur.Height / 2)), ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g = [System.Drawing.Graphics]::FromImage($half)
        $g.InterpolationMode = "HighQualityBicubic"; $g.PixelOffsetMode = "HighQuality"; $g.CompositingQuality = "HighQuality"
        $g.DrawImage($cur, 0, 0, $half.Width, $half.Height); $g.Dispose()
        if (-not [object]::ReferenceEquals($cur, $img)) { $cur.Dispose() }
        $cur = $half
    }
    $out = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($out)
    $g.InterpolationMode = "HighQualityBicubic"; $g.PixelOffsetMode = "HighQuality"; $g.CompositingQuality = "HighQuality"
    $g.DrawImage($cur, 0, 0, $size, $size); $g.Dispose()
    if (-not [object]::ReferenceEquals($cur, $img)) { $cur.Dispose() }
    return $out
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
$pngs = @()
foreach ($s in $sizes) {
    $bmp = Resize $src $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += , $ms.ToArray()
    if ($s -eq 256) { $bmp.Save((Join-Path $OutDir "AppIcon.png"), [System.Drawing.Imaging.ImageFormat]::Png) }
    $bmp.Dispose()
}
$src.Dispose()

$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]
    $dim = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$pngs[$i].Length); $w.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $OutDir "AppIcon.ico"), $out.ToArray())
Write-Host "Icon saved to $OutDir"
