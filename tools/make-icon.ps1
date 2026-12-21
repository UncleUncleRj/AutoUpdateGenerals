# Draws the app icon (a brass star over a green progress bar on a gunmetal plate) and writes it as an .ico file
# with one image per size. Run it again after changing the drawing; the .ico is checked in.
#
#   tools\make-icon.ps1                         writes AutoUpdateGenerals.App\app.ico
#   tools\make-icon.ps1 -PreviewFolder <dir>    also writes each size as a .png into <dir>
param(
    [string]$Out = (Join-Path $PSScriptRoot '..\AutoUpdateGenerals.App\app.ico'),
    [string]$PreviewFolder
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase

function New-Brush([string]$hex) {
    $brush = [Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($hex))
    $brush.Freeze()
    $brush
}

# Everything is drawn in a 256 x 256 space and scaled to the size asked for. Small sizes leave out the border and
# use a larger star and a thicker bar, so both survive at 16 pixels.
function New-IconImage([int]$size) {
    $small = $size -le 24
    $visual = [Windows.Media.DrawingVisual]::new()
    $dc = $visual.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new($size / 256.0, $size / 256.0))

    $plate = [Windows.Rect]::new(8, 8, 240, 240)
    $dc.DrawRoundedRectangle((New-Brush '#232B33'), $null, $plate, 40, 40)
    if (-not $small) {
        $pen = [Windows.Media.Pen]::new((New-Brush '#4B5967'), 6)
        $dc.DrawRoundedRectangle($null, $pen, [Windows.Rect]::new(11, 11, 234, 234), 37, 37)
    }

    # The star: ten triangles round the centre, alternately light and dark, so each point reads as two facets.
    $cx = 128.0
    $cy = if ($small) { 102.0 } else { 108.0 }
    $outer = if ($small) { 92.0 } else { 80.0 }
    $inner = $outer * 0.42
    $points = for ($i = 0; $i -lt 10; $i++) {
        $radius = if ($i % 2 -eq 0) { $outer } else { $inner }
        $angle = [Math]::PI * ($i * 36 - 90) / 180
        [Windows.Point]::new($cx + $radius * [Math]::Cos($angle), $cy + $radius * [Math]::Sin($angle))
    }
    $light = New-Brush '#EBC069'
    $dark = New-Brush '#B98A30'
    for ($i = 0; $i -lt 10; $i++) {
        $geometry = [Windows.Media.StreamGeometry]::new()
        $g = $geometry.Open()
        $g.BeginFigure([Windows.Point]::new($cx, $cy), $true, $true)
        $g.LineTo($points[$i], $true, $false)
        $g.LineTo($points[($i + 1) % 10], $true, $false)
        $g.Close()
        $geometry.Freeze()
        $brush = if ($i % 2 -eq 0) { $light } else { $dark }
        # A pen of the same colour closes the hairline gaps between neighbouring triangles.
        $dc.DrawGeometry($brush, [Windows.Media.Pen]::new($brush, 1), $geometry)
    }

    # The bar: a dark well, filled green for about two thirds, with a bright leading edge.
    $barTop = if ($small) { 196.0 } else { 204.0 }
    $barHeight = if ($small) { 36.0 } else { 22.0 }
    $barLeft = if ($small) { 32.0 } else { 44.0 }
    $barWidth = 256 - 2 * $barLeft
    $fillWidth = [Math]::Round($barWidth * 0.68)
    $edge = if ($small) { 16.0 } else { 8.0 }
    $dc.DrawRoundedRectangle((New-Brush '#12171C'), $null, [Windows.Rect]::new($barLeft, $barTop, $barWidth, $barHeight), 4, 4)
    $dc.DrawRoundedRectangle((New-Brush '#2F8442'), $null, [Windows.Rect]::new($barLeft, $barTop, $fillWidth, $barHeight), 4, 4)
    $dc.DrawRectangle((New-Brush '#7BD88F'), $null, [Windows.Rect]::new($barLeft + $fillWidth - $edge, $barTop, $edge, $barHeight))

    $dc.Pop()
    $dc.Close()

    $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size, $size, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $bitmap.Freeze()
    $bitmap
}

function Get-PngBytes($bitmap) {
    $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream = [IO.MemoryStream]::new()
    $encoder.Save($stream)
    , $stream.ToArray()
}

# An icon image in the classic form: a 40-byte header, 32-bit pixels from the bottom row up, then an all-zero mask.
function Get-DibBytes($bitmap) {
    $size = $bitmap.PixelWidth
    $straight = [Windows.Media.Imaging.FormatConvertedBitmap]::new($bitmap, [Windows.Media.PixelFormats]::Bgra32, $null, 0)
    $pixels = [byte[]]::new($size * $size * 4)
    $straight.CopyPixels($pixels, $size * 4, 0)

    $stream = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new($stream)
    $writer.Write([int]40); $writer.Write([int]$size); $writer.Write([int]($size * 2))
    $writer.Write([int16]1); $writer.Write([int16]32)
    $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0); $writer.Write([int]0)
    for ($row = $size - 1; $row -ge 0; $row--) {
        $writer.Write($pixels, $row * $size * 4, $size * 4)
    }
    $maskRow = [int]([Math]::Ceiling($size / 32.0) * 4)
    $writer.Write([byte[]]::new($maskRow * $size))
    $writer.Flush()
    , $stream.ToArray()
}

$sizes = 16, 20, 24, 32, 40, 48, 64, 256
$images = foreach ($size in $sizes) {
    $bitmap = New-IconImage $size
    if ($PreviewFolder) {
        [IO.File]::WriteAllBytes((Join-Path $PreviewFolder "icon-$size.png"), (Get-PngBytes $bitmap))
    }
    $bytes = if ($size -eq 256) { Get-PngBytes $bitmap } else { Get-DibBytes $bitmap }
    [pscustomobject]@{ Size = $size; Bytes = $bytes }
}

$file = [IO.MemoryStream]::new()
$w = [IO.BinaryWriter]::new($file)
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($image in $images) {
    $dimension = if ($image.Size -eq 256) { 0 } else { $image.Size }
    $w.Write([byte]$dimension); $w.Write([byte]$dimension); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]$image.Bytes.Length); $w.Write([int]$offset)
    $offset += $image.Bytes.Length
}
foreach ($image in $images) {
    $w.Write($image.Bytes)
}
$w.Flush()

$target = [IO.Path]::GetFullPath($Out)
[IO.File]::WriteAllBytes($target, $file.ToArray())
"Wrote $target ($($file.Length) bytes, sizes: $($sizes -join ', '))"
