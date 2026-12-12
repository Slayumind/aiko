# Draws the Aiko logo, the ring, into src/Aiko.App/Assets/aiko.ico and mac/Assets/aiko.icns.
#
#   pwsh -NoProfile -File tools/app-icon.ps1
#
# A white arc over 42 % of a quiet track, from the top, clockwise, on a dark plate
# (D-617). The ring has no colour: yellow, orange and red mean a limit. The plate lets one file read on
# a dark and on a light taskbar, and fills the whole icon with no edge, as an edge made it look smaller
# than its neighbours. The taskbar button of a running Aiko draws the same plate (RingIcon.DrawPlate). Every size is drawn on its own grid rather
# than scaled down from 256, so the small ones stay sharp.
#
# On the Mac the plate is 824 of 1024, the grid of Apple, with the corners of the icons there: the Dock
# gives every icon the whole square, and a plate without the empty edge is the largest one in the row.
# The live Dock icon takes the same numbers from RingArt.swift.

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$ink = [System.Drawing.Color]::FromArgb(255, 250, 250, 250)
$track = [System.Drawing.Color]::FromArgb(62, 250, 250, 250)
$ground = [System.Drawing.Color]::FromArgb(255, 10, 10, 10)
$target = Join-Path $PSScriptRoot '..\src\Aiko.App\Assets\aiko.ico'

function Draw-Ring([int] $size, [double] $share = 1, [double] $round = 0.19) {
    $bitmap = [System.Drawing.Bitmap]::new($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = 'AntiAlias'
    $graphics.PixelOffsetMode = 'HighQuality'
    $graphics.Clear([System.Drawing.Color]::Transparent)

    # The plate, from $edge to $edge + $side. Whole pixels, named as such: AddArc has
    # a version for whole numbers and one for fractions, and PowerShell once took both in one plate.
    [int] $edge = [math]::Round($size * (1 - $share) / 2)
    $side = $size - 2 * $edge
    [int] $corner = 2 * $side * $round
    $plate = [System.Drawing.Drawing2D.GraphicsPath]::new()
    [int] $far = $edge + $side - $corner
    $plate.AddArc($edge, $edge, $corner, $corner, 180, 90)
    $plate.AddArc($far, $edge, $corner, $corner, 270, 90)
    $plate.AddArc($far, $far, $corner, $corner, 0, 90)
    $plate.AddArc($edge, $far, $corner, $corner, 90, 90)
    $plate.CloseFigure()
    $graphics.FillPath([System.Drawing.SolidBrush]::new($ground), $plate)

    $radius = $side * 5.5 / 16
    $stroke = $side * 2.4 / 16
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

# An .icns file is the word icns and its length, then for each picture a name of four letters, its
# length and a PNG. Lengths are big-endian and count their own eight bytes. The names say which size
# in points and which scale a picture is for, so 32, 256 and 512 pixels are there twice.
$macTarget = Join-Path $PSScriptRoot '..\mac\Assets\aiko.icns'
$macPictures = @(
    @('icp4', 16), @('ic11', 32), @('icp5', 32), @('ic12', 64), @('ic07', 128),
    @('ic13', 256), @('ic08', 256), @('ic14', 512), @('ic09', 512), @('ic10', 1024)
)

function Get-BigEndian([int] $value) {
    $bytes = [BitConverter]::GetBytes($value)
    [Array]::Reverse($bytes)
    return , $bytes
}

$body = [System.IO.MemoryStream]::new()
foreach ($picture in $macPictures) {
    $image = Draw-Ring $picture[1] (824 / 1024) (185.4 / 824)
    $body.Write([System.Text.Encoding]::ASCII.GetBytes($picture[0]))
    $body.Write((Get-BigEndian ($image.Length + 8)))
    $body.Write($image)
}

$mac = [System.IO.MemoryStream]::new()
$mac.Write([System.Text.Encoding]::ASCII.GetBytes('icns'))
$mac.Write((Get-BigEndian ([int] $body.Length + 8)))
$mac.Write($body.ToArray())

$macTarget = [System.IO.Path]::GetFullPath($macTarget)
[System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($macTarget)) | Out-Null
[System.IO.File]::WriteAllBytes($macTarget, $mac.ToArray())
"aiko.icns: $($macPictures.Count) pictures, $([math]::Round($mac.Length / 1KB, 1)) KB"
