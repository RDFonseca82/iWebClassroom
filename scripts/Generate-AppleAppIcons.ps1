[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\src\iWebClassroom.Apple\Resources\Assets.xcassets\AppIcon.appiconset')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.Drawing

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$brandPath = Join-Path $PSScriptRoot '..\brand-assets\iwebclassroom\iWebClassroom-mark-1024.png'
$brand = [System.Drawing.Image]::FromFile((Resolve-Path -LiteralPath $brandPath).Path)

$icons = @(
    @{ Name = 'ipad-20.png'; Pixels = 20 },
    @{ Name = 'ipad-20@2x.png'; Pixels = 40 },
    @{ Name = 'ipad-29.png'; Pixels = 29 },
    @{ Name = 'ipad-29@2x.png'; Pixels = 58 },
    @{ Name = 'ipad-40.png'; Pixels = 40 },
    @{ Name = 'ipad-40@2x.png'; Pixels = 80 },
    @{ Name = 'ipad-76.png'; Pixels = 76 },
    @{ Name = 'ipad-76@2x.png'; Pixels = 152 },
    @{ Name = 'ipad-83.5@2x.png'; Pixels = 167 },
    @{ Name = 'ios-marketing-1024.png'; Pixels = 1024 },
    @{ Name = 'mac-16.png'; Pixels = 16 },
    @{ Name = 'mac-16@2x.png'; Pixels = 32 },
    @{ Name = 'mac-32.png'; Pixels = 32 },
    @{ Name = 'mac-32@2x.png'; Pixels = 64 },
    @{ Name = 'mac-128.png'; Pixels = 128 },
    @{ Name = 'mac-128@2x.png'; Pixels = 256 },
    @{ Name = 'mac-256.png'; Pixels = 256 },
    @{ Name = 'mac-256@2x.png'; Pixels = 512 },
    @{ Name = 'mac-512.png'; Pixels = 512 },
    @{ Name = 'mac-512@2x.png'; Pixels = 1024 }
)

foreach ($icon in $icons) {
    $size = [int]$icon.Pixels
    $bitmap = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)

    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.Clear([System.Drawing.Color]::White)
        $graphics.DrawImage($brand, 0, 0, $size, $size)

        $path = Join-Path $OutputDirectory $icon.Name
        $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

$brand.Dispose()
Write-Host "Generated $($icons.Count) Apple app icon files in $OutputDirectory."
