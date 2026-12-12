# Draws the Aiko logo, the ring, into src/Aiko.App/Assets/aiko.ico.
#
#   pwsh -NoProfile -File tools/app-icon.ps1
#
# A white arc over 42 % of a quiet track, from the top, clockwise, on a dark plate
# (D-617). The ring has no colour: yellow, orange and red mean a limit. The plate lets one file read on
# a dark and on a light taskbar, and fills the whole icon with no edge, as an edge made it look smaller
# than its neighbours. The taskbar button of a running Aiko draws the same plate (RingIcon.DrawPlate). Every size is drawn on its own grid rather
# than scaled down from 256, so the small ones stay sharp.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$ink = [System.Drawing.Color]::FromArgb(255, 250, 250, 250)
$track = [System.Drawing.Color]::FromArgb(62, 250, 250, 250)
$ground = [System.Drawing.Color]::FromArgb(255, 10, 10, 10)
$target = Join-Path $PSScriptRoot '..\src\Aiko.App\Assets\aiko.ico'

function Draw-Ring([int] $size) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.PixelOffsetMode = 'HighQuality'
    $graphics.Clear([System.Drawing.Color]::Transparent)

    $corner = 2 * $size * 0.19
    $plate = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $plate.AddArc(0, 0, $corner, $corner, 180, 90)
    $plate.AddArc($size - $corner, 0, $corner, $corner, 270, 90)
    $plate.AddArc($size - $corner, $size - $corner, $corner, $corner, 0, 90)
    $plate.AddArc(0, $size - $corner, $corner, $corner, 90, 90)
    $plate.CloseFigure()
    $graphics.FillPath([System.Drawing.SolidBrush]::new($ground), $plate)

    $radius = $size * 5.5 / 16
    $stroke = $size * 2.4 / 16
    $centre = $size / 2.0
    $box = [System.Drawing.RectangleF]::new($centre - $radius, $centre - $radius, 2 * $radius, 2 * $radius)
    $graphics.DrawEllipse([System.Drawing.Pen]::new($track, $stroke), $box)
    $graphics.DrawArc([System.Drawing.Pen]::new($ink, $stroke), $box, -90, 360 * 0.42)
    $graphics.Dispose()

    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    return , $stream.ToArray()
}

# An .ico file is a small header, one 16-byte entry per size, then the images. Windows 10 and 11 read
# PNG images inside an .ico at every size.
$images = foreach ($size in $sizes) { , (Draw-Ring $size) }
$file = [System.IO.MemoryStream]::new()
$writer = [System.IO.BinaryWriter]::new($file)
$writer.Write([uint16] 0)
$writer.Write([uint16] 1)
$writer.Write([uint16] $sizes.Count)

$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $side = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte] $side)
    $writer.Write([byte] $side)
    $writer.Write([byte] 0)
    $writer.Write([byte] 0)
    $writer.Write([uint16] 1)
    $writer.Write([uint16] 32)
    $writer.Write([uint32] $images[$i].Length)
    $writer.Write([uint32] $offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write($image) }
$writer.Flush()

[System.IO.File]::WriteAllBytes([System.IO.Path]::GetFullPath($target), $file.ToArray())
"aiko.ico: $($sizes.Count) sizes, $([math]::Round($file.Length / 1KB, 1)) KB"
