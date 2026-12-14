[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Source,

    [Parameter(Mandatory)]
    [string]$OutputDirectory,

    [string]$PortalDirectory = ''
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Drawing.Common -ErrorAction SilentlyContinue

if (-not (Test-Path -LiteralPath $Source -PathType Leaf)) {
    throw "Logo source not found: $Source"
}

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
if (-not [string]::IsNullOrWhiteSpace($PortalDirectory)) {
    New-Item -ItemType Directory -Path $PortalDirectory -Force | Out-Null
}

$sourceImage = [System.Drawing.Image]::FromFile((Resolve-Path -LiteralPath $Source).Path)
$sourceBitmap = New-Object System.Drawing.Bitmap $sourceImage
$minX = $sourceBitmap.Width
$minY = $sourceBitmap.Height
$maxX = -1
$maxY = -1
for ($y = 0; $y -lt $sourceBitmap.Height; $y++) {
    for ($x = 0; $x -lt $sourceBitmap.Width; $x++) {
        if ($sourceBitmap.GetPixel($x, $y).A -gt 8) {
            $minX = [Math]::Min($minX, $x)
            $minY = [Math]::Min($minY, $y)
            $maxX = [Math]::Max($maxX, $x)
            $maxY = [Math]::Max($maxY, $y)
        }
    }
}
if ($maxX -lt $minX -or $maxY -lt $minY) {
    throw 'The supplied brand artwork contains no visible pixels.'
}
$sourceBounds = [System.Drawing.Rectangle]::FromLTRB($minX, $minY, $maxX + 1, $maxY + 1)

function New-Canvas {
    param(
        [int]$Width,
        [int]$Height,
        [System.Drawing.Color]$Background,
        [switch]$Transparent,
        [double]$MaxWidthRatio = 0.94,
        [double]$MaxHeightRatio = 0.94
    )

    $bitmap = New-Object System.Drawing.Bitmap($Width, $Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
    $graphics.Clear($(if ($Transparent) { [System.Drawing.Color]::Transparent } else { $Background }))
    $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceOver
    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

    $scale = [Math]::Min(($Width * $MaxWidthRatio) / $sourceBounds.Width, ($Height * $MaxHeightRatio) / $sourceBounds.Height)
    $drawWidth = [int][Math]::Round($sourceBounds.Width * $scale)
    $drawHeight = [int][Math]::Round($sourceBounds.Height * $scale)
    $x = [int][Math]::Round(($Width - $drawWidth) / 2)
    $y = [int][Math]::Round(($Height - $drawHeight) / 2)
    $graphics.DrawImage(
        $sourceImage,
        [System.Drawing.Rectangle]::new($x, $y, $drawWidth, $drawHeight),
        $sourceBounds,
        [System.Drawing.GraphicsUnit]::Pixel)
    $graphics.Dispose()
    return $bitmap
}

function Save-Png {
    param([System.Drawing.Bitmap]$Bitmap, [string]$Path)
    $Bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    $Bitmap.Dispose()
}

function New-MonochromeWhite {
    param([System.Drawing.Bitmap]$Bitmap, [string]$Path)
    for ($x = 0; $x -lt $Bitmap.Width; $x++) {
        for ($y = 0; $y -lt $Bitmap.Height; $y++) {
            $pixel = $Bitmap.GetPixel($x, $y)
            if ($pixel.A -gt 0) {
                $Bitmap.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($pixel.A, 255, 255, 255))
            }
        }
    }
    Save-Png -Bitmap $Bitmap -Path $Path
}

function New-Wordmark {
    param([System.Drawing.Color]$Background, [System.Drawing.Color]$TextColor, [string]$Path)
    $width = 2048
    $height = 768
    $bitmap = New-Object System.Drawing.Bitmap($width, $height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceCopy
    $graphics.Clear($Background)
    $graphics.CompositingMode = [System.Drawing.Drawing2D.CompositingMode]::SourceOver
    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality

    $iconScale = [Math]::Min(570 / $sourceBounds.Width, 570 / $sourceBounds.Height)
    $iconWidth = [int][Math]::Round($sourceBounds.Width * $iconScale)
    $iconHeight = [int][Math]::Round($sourceBounds.Height * $iconScale)
    $iconX = 105
    $iconY = [int][Math]::Round(($height - $iconHeight) / 2)
    $graphics.DrawImage(
        $sourceImage,
        [System.Drawing.Rectangle]::new($iconX, $iconY, $iconWidth, $iconHeight),
        $sourceBounds,
        [System.Drawing.GraphicsUnit]::Pixel)

    $font = New-Object System.Drawing.Font('Segoe UI Semibold', 116, [System.Drawing.FontStyle]::Regular, [System.Drawing.GraphicsUnit]::Pixel)
    $brush = New-Object System.Drawing.SolidBrush($TextColor)
    $textX = 680
    $textY = [int][Math]::Round(($height - $font.Height) / 2) - 12
    $graphics.DrawString('iWebClassroom', $font, $brush, $textX, $textY)
    $brush.Dispose()
    $font.Dispose()
    $graphics.Dispose()
    Save-Png -Bitmap $bitmap -Path $Path
}

$transparentMark = New-Canvas -Width 1024 -Height 1024 -Transparent -MaxWidthRatio 0.94 -MaxHeightRatio 0.94
Save-Png -Bitmap $transparentMark -Path (Join-Path $OutputDirectory 'iWebClassroom-mark-1024.png')

$whiteMark = New-Canvas -Width 1024 -Height 1024 -Transparent -MaxWidthRatio 0.94 -MaxHeightRatio 0.94
New-MonochromeWhite -Bitmap $whiteMark -Path (Join-Path $OutputDirectory 'iWebClassroom-mark-white-1024.png')

New-Wordmark -Background ([System.Drawing.Color]::White) -TextColor ([System.Drawing.Color]::FromArgb(7, 27, 56)) -Path (Join-Path $OutputDirectory 'iWebClassroom-logo-light.png')
New-Wordmark -Background ([System.Drawing.Color]::FromArgb(7, 27, 56)) -TextColor ([System.Drawing.Color]::White) -Path (Join-Path $OutputDirectory 'iWebClassroom-logo-dark.png')

$sourceBytes = [System.IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $Source).Path)
$base64 = [Convert]::ToBase64String($sourceBytes)
$svg = @"
<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1302 1208" role="img" aria-labelledby="title desc">
  <title id="title">iWebClassroom</title>
  <desc id="desc">Nuvem verde com capelo académico branco</desc>
  <image href="data:image/png;base64,$base64" width="1302" height="1208" preserveAspectRatio="xMidYMid meet"/>
</svg>
"@
[System.IO.File]::WriteAllText((Join-Path $OutputDirectory 'iWebClassroom-mark.svg'), $svg, [System.Text.UTF8Encoding]::new($false))

$masterDestination = Join-Path $OutputDirectory 'iWebClassroom-mark-master.png'
if ((Resolve-Path -LiteralPath $Source).Path -ne [System.IO.Path]::GetFullPath($masterDestination)) {
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $Source).Path -Destination $masterDestination -Force
}

$readme = @'
# iWebClassroom commercial logo assets

- `iWebClassroom-mark-master.png`: original supplied artwork, unchanged.
- `iWebClassroom-mark-1024.png`: transparent square icon for apps and favicons.
- `iWebClassroom-mark-white-1024.png`: monochrome white icon for dark backgrounds.
- `iWebClassroom-logo-light.png`: horizontal lock-up on white.
- `iWebClassroom-logo-dark.png`: horizontal lock-up on iWebClassroom navy.
- `iWebClassroom-mark.svg`: SVG container preserving the original transparent artwork.

The SVG keeps the supplied raster artwork intact; a true vector trace should be commissioned separately if production print or unrestricted scaling is required.
'@
[System.IO.File]::WriteAllText((Join-Path $OutputDirectory 'README.md'), $readme, [System.Text.UTF8Encoding]::new($false))

if (-not [string]::IsNullOrWhiteSpace($PortalDirectory)) {
    Get-ChildItem -LiteralPath $OutputDirectory -File | Copy-Item -Destination $PortalDirectory -Force
}

$sourceImage.Dispose()
$sourceBitmap.Dispose()
Write-Host "Brand assets created in $OutputDirectory"
