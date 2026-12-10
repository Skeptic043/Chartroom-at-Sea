# Draw the package icon: a parchment chart with a grid, an island and a location pin.
# Writes icon.png (256x256) in the repository root.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$root = Split-Path $PSScriptRoot -Parent
function Color($hex) { [Drawing.ColorTranslator]::FromHtml($hex) }
$navy = Color '#1C3441'; $paper = Color '#E8D8B4'; $grid = Color '#B09870'; $ink = Color '#3A2A1A'; $land = Color '#968058'; $red = Color '#9E3422'

$large = [Drawing.Bitmap]::new(1024, 1024)
$g = [Drawing.Graphics]::FromImage($large)
$g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.Clear($navy)
try {
    $sheet = [Drawing.RectangleF]::new(150, 210, 724, 604)
    $g.FillRectangle([Drawing.SolidBrush]::new($paper), $sheet)
    $gridPen = [Drawing.Pen]::new($grid, 10)
    foreach ($x in 300, 450, 600, 750) { $g.DrawLine($gridPen, $x, 230, $x, 794) }
    foreach ($y in 360, 510, 660) { $g.DrawLine($gridPen, 170, $y, 854, $y) }
    $island = [Drawing.PointF[]]@(
        [Drawing.PointF]::new(330, 560), [Drawing.PointF]::new(400, 470), [Drawing.PointF]::new(500, 450),
        [Drawing.PointF]::new(570, 500), [Drawing.PointF]::new(560, 590), [Drawing.PointF]::new(470, 640),
        [Drawing.PointF]::new(380, 630))
    $g.FillPolygon([Drawing.SolidBrush]::new($land), $island)
    $pin = [Drawing.PointF[]]@(
        [Drawing.PointF]::new(680, 330), [Drawing.PointF]::new(730, 380),
        [Drawing.PointF]::new(680, 430), [Drawing.PointF]::new(630, 380))
    $g.FillPolygon([Drawing.SolidBrush]::new($red), $pin)
    $g.DrawRectangle([Drawing.Pen]::new($ink, 14), 150, 210, 724, 604)

    $small = [Drawing.Bitmap]::new(256, 256)
    $s = [Drawing.Graphics]::FromImage($small)
    $s.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $s.DrawImage($large, 0, 0, 256, 256)
    $s.Dispose()
    $small.Save((Join-Path $root 'icon.png'), [Drawing.Imaging.ImageFormat]::Png)
    $small.Dispose()
}
finally { $g.Dispose(); $large.Dispose() }
Write-Host "Wrote $(Join-Path $root 'icon.png')"
