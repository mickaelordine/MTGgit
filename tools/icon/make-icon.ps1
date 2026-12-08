<#
.SYNOPSIS
    Draws the MTGgit app icon and writes it as a multi-size .ico (16-256 px, PNG entries).

.DESCRIPTION
    An original design (no Magic symbols or logos): three cards fanned like a hand, the front one carrying a git
    branch, on a dark rounded tile in the base theme colors. Every size is drawn from vectors, not scaled down, so small
    sizes stay crisp; the smallest ones drop the branch details.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File tools/icon/make-icon.ps1
#>
param(
    [string]$OutFile = (Join-Path $PSScriptRoot '..\..\src\CommanderDeckBuilder.UI\Assets\app.ico'),
    [string]$PreviewFile = (Join-Path $PSScriptRoot 'app-256.png')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Get-Color([string]$hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }

# Draws one card of the fan, turned around the bottom center of the tile.
function Draw-Card($g, [float]$s, [float]$angle, [string]$topColor, [string]$bottomColor, $border, [bool]$branch) {
    $state = $g.Save()
    $g.TranslateTransform(128 * $s, 236 * $s)
    $g.RotateTransform($angle)
    $w = 104 * $s; $h = 146 * $s
    $card = New-RoundedRect (-$w / 2) (-$h - 34 * $s) $w $h (12 * $s)
    # The gradient spans the card itself (its own turned coordinates).
    $fill = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, (-$h - 35 * $s))), (New-Object System.Drawing.PointF(0, (-33 * $s))),
        (Get-Color $topColor), (Get-Color $bottomColor))
    $g.FillPath($fill, $card)
    $pen = New-Object System.Drawing.Pen($border, [Math]::Max(1, 4 * $s))
    $g.DrawPath($pen, $card)
    if ($branch) {
        # A git branch: main line with two commits, a branch leaving it and its commit.
        $ink = Get-Color '#202124'
        $line = New-Object System.Drawing.Pen($ink, [Math]::Max(1.5, 9 * $s))
        $line.StartCap = 'Round'; $line.EndCap = 'Round'
        $top = -$h - 34 * $s
        $x0 = -18 * $s
        $g.DrawLine($line, $x0, $top + 30 * $s, $x0, $top + 118 * $s)
        $curve = New-Object System.Drawing.Drawing2D.GraphicsPath
        $curve.AddBezier($x0, $top + 96 * $s, $x0, $top + 70 * $s, 22 * $s, $top + 74 * $s, 22 * $s, $top + 48 * $s)
        $g.DrawPath($line, $curve)
        $dot = New-Object System.Drawing.SolidBrush($ink)
        $r = [Math]::Max(1.5, 11 * $s)
        foreach ($p in @(@($x0, ($top + 30 * $s)), @($x0, ($top + 118 * $s)), @((22 * $s), ($top + 48 * $s)))) {
            $g.FillEllipse($dot, $p[0] - $r, $p[1] - $r, 2 * $r, 2 * $r)
        }
    }
    $g.Restore($state)
}

function New-IconImage([int]$size) {
    $bitmap = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $size / 256.0

    # Tile: the dark base theme, a soft vertical gradient.
    $tile = New-RoundedRect (6 * $s) (6 * $s) (244 * $s) (244 * $s) (52 * $s)
    $gradient = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF(0, 0)), (New-Object System.Drawing.PointF(0, $size)),
        (Get-Color '#3A3B41'), (Get-Color '#18191C'))
    $g.FillPath($gradient, $tile)

    $detailed = $size -ge 32
    Draw-Card $g $s -24 '#66676C' '#4A4B50' (Get-Color '#A6A6A6') $false
    Draw-Card $g $s 24 '#66676C' '#4A4B50' (Get-Color '#A6A6A6') $false
    Draw-Card $g $s 0 '#C2D7FB' '#7FA9F2' (Get-Color '#F1F3F4') $detailed

    $g.Dispose()
    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    if ($size -eq 256 -and $PreviewFile) { $bitmap.Save($PreviewFile, [System.Drawing.Imaging.ImageFormat]::Png) }
    $bitmap.Dispose()
    return , $stream.ToArray()
}

# ICO container: header, one 16-byte entry per image, then the PNG images.
$sizes = 16, 24, 32, 48, 64, 128, 256
$images = foreach ($size in $sizes) { , (New-IconImage $size) }
New-Item -ItemType Directory -Force (Split-Path $OutFile) | Out-Null
$file = [System.IO.File]::Create($OutFile)
$writer = New-Object System.IO.BinaryWriter($file)
$writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dimension = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
    $writer.Write([byte]0); $writer.Write([byte]0)
    $writer.Write([UInt16]1); $writer.Write([UInt16]32)
    $writer.Write([UInt32]$images[$i].Length); $writer.Write([UInt32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $writer.Write($image) }
$writer.Dispose()
Write-Host "Icon written to $OutFile"
