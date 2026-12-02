[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\src\iWebClassroom.Apple\Resources\Assets.xcassets\AppIcon.appiconset')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.Drawing

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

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
    $scale = $size / 64.0
    $bitmap = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $background = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(7, 22, 45))
    $mint = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(86, 227, 192))
    $check = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(86, 227, 192)), ([Math]::Max(1.0, 4.0 * $scale))

    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.Clear([System.Drawing.Color]::FromArgb(7, 22, 45))

        $outer = [System.Drawing.PointF[]]@(
            [System.Drawing.PointF]::new(12 * $scale, 18 * $scale),
            [System.Drawing.PointF]::new(32 * $scale, 9 * $scale),
            [System.Drawing.PointF]::new(52 * $scale, 18 * $scale),
            [System.Drawing.PointF]::new(52 * $scale, 46 * $scale),
            [System.Drawing.PointF]::new(32 * $scale, 56 * $scale),
            [System.Drawing.PointF]::new(12 * $scale, 46 * $scale)
        )
        $inner = [System.Drawing.PointF[]]@(
            [System.Drawing.PointF]::new(21 * $scale, 25 * $scale),
            [System.Drawing.PointF]::new(32 * $scale, 20 * $scale),
            [System.Drawing.PointF]::new(43 * $scale, 25 * $scale),
            [System.Drawing.PointF]::new(43 * $scale, 40 * $scale),
            [System.Drawing.PointF]::new(32 * $scale, 45 * $scale),
            [System.Drawing.PointF]::new(21 * $scale, 40 * $scale)
        )

        $graphics.FillPolygon($mint, $outer)
        $graphics.FillPolygon($background, $inner)
        $check.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $check.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $check.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
        $graphics.DrawLines($check, [System.Drawing.PointF[]]@(
            [System.Drawing.PointF]::new(26 * $scale, 32 * $scale),
            [System.Drawing.PointF]::new(30 * $scale, 36 * $scale),
            [System.Drawing.PointF]::new(38 * $scale, 27 * $scale)
        ))

        $path = Join-Path $OutputDirectory $icon.Name
        $bitmap.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $check.Dispose()
        $mint.Dispose()
        $background.Dispose()
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}

Write-Host "Generated $($icons.Count) Apple app icon files in $OutputDirectory."
