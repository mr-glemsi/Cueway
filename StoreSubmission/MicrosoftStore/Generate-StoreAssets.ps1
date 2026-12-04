param()
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = (Resolve-Path (Join-Path $scriptDir "..\..")).Path
$logoPath = Join-Path $repoRoot "Assets\logo.png"
if (-not (Test-Path $logoPath)) {
    throw "Logo not found: $logoPath"
}

$msixAssetsDir = Join-Path $scriptDir "Assets"
$listingAssetsDir = Join-Path $scriptDir "StoreListingAssets"
New-Item -ItemType Directory -Force -Path $msixAssetsDir | Out-Null
New-Item -ItemType Directory -Force -Path $listingAssetsDir | Out-Null

$logo = [System.Drawing.Image]::FromFile($logoPath)

function Save-CenteredPng {
    param(
        [string]$OutPath,
        [int]$Width,
        [int]$Height,
        [float]$PaddingRatio = 0.08,
        [System.Drawing.Color]$BgColor = [System.Drawing.Color]::Transparent,
        [switch]$OpaqueDarkBackdrop
    )

    $bmp = New-Object System.Drawing.Bitmap($Width, $Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

        if ($OpaqueDarkBackdrop) {
            $rect = New-Object System.Drawing.Rectangle(0, 0, $Width, $Height)
            $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
                $rect,
                [System.Drawing.Color]::FromArgb(255, 11, 13, 18),
                [System.Drawing.Color]::FromArgb(255, 22, 26, 38),
                45.0)
            $g.FillRectangle($brush, $rect)
            $brush.Dispose()
        }
        else {
            $g.Clear($BgColor)
        }

        $minDim = [Math]::Min($Width, $Height)
        $iconSize = [int][Math]::Round($minDim * (1.0 - 2.0 * $PaddingRatio))
        $x = [int][Math]::Floor(($Width - $iconSize) / 2.0)
        $y = [int][Math]::Floor(($Height - $iconSize) / 2.0)
        $g.DrawImage($logo, $x, $y, $iconSize, $iconSize)

        $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $g.Dispose()
        $bmp.Dispose()
    }
}

function Save-FramedScreenshot {
    param(
        [string]$SrcPath,
        [string]$OutPath,
        [int]$TargetW = 1920,
        [int]$TargetH = 1080
    )

    if (-not (Test-Path $SrcPath)) {
        Write-Warning "Preview missing: $SrcPath"
        return
    }

    $src = [System.Drawing.Image]::FromFile($SrcPath)
    $bmp = New-Object System.Drawing.Bitmap($TargetW, $TargetH, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    try {
        $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
        $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

        $rect = New-Object System.Drawing.Rectangle(0, 0, $TargetW, $TargetH)
        $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
            $rect,
            [System.Drawing.Color]::FromArgb(255, 10, 12, 16),
            [System.Drawing.Color]::FromArgb(255, 20, 22, 31),
            35.0)
        $g.FillRectangle($bgBrush, $rect)
        $bgBrush.Dispose()

        $marginX = 80.0
        $marginY = 56.0
        $maxW = $TargetW - 2.0 * $marginX
        $maxH = $TargetH - 2.0 * $marginY
        $scale = [Math]::Min($maxW / $src.Width, $maxH / $src.Height)
        $drawW = [int][Math]::Round($src.Width * $scale)
        $drawH = [int][Math]::Round($src.Height * $scale)
        $drawX = [int][Math]::Floor(($TargetW - $drawW) / 2.0)
        $drawY = [int][Math]::Floor(($TargetH - $drawH) / 2.0)

        $g.DrawImage($src, $drawX, $drawY, $drawW, $drawH)
        $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
    }
    finally {
        $g.Dispose()
        $bmp.Dispose()
        $src.Dispose()
    }
}

try {
    # MSIX required package assets
    Save-CenteredPng (Join-Path $msixAssetsDir "StoreLogo.png") 50 50 -PaddingRatio 0.04
    Save-CenteredPng (Join-Path $msixAssetsDir "StoreLogo.scale-200.png") 100 100 -PaddingRatio 0.04

    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.png") 44 44 -PaddingRatio 0.02
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.scale-100.png") 44 44 -PaddingRatio 0.02
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.scale-125.png") 55 55 -PaddingRatio 0.02
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.scale-150.png") 66 66 -PaddingRatio 0.02
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.scale-200.png") 88 88 -PaddingRatio 0.02
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.scale-400.png") 176 176 -PaddingRatio 0.02

    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-16_altform-unplated.png") 16 16 -PaddingRatio 0.0
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-24_altform-unplated.png") 24 24 -PaddingRatio 0.0
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-32_altform-unplated.png") 32 32 -PaddingRatio 0.0
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-48_altform-unplated.png") 48 48 -PaddingRatio 0.0
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-256_altform-unplated.png") 256 256 -PaddingRatio 0.0

    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-16_altform-lightunplated.png") 16 16 -PaddingRatio 0.0
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-24_altform-lightunplated.png") 24 24 -PaddingRatio 0.0
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-32_altform-lightunplated.png") 32 32 -PaddingRatio 0.0
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-48_altform-lightunplated.png") 48 48 -PaddingRatio 0.0
    Save-CenteredPng (Join-Path $msixAssetsDir "Square44x44Logo.targetsize-256_altform-lightunplated.png") 256 256 -PaddingRatio 0.0

    Save-CenteredPng (Join-Path $msixAssetsDir "Square150x150Logo.png") 150 150 -PaddingRatio 0.14
    Save-CenteredPng (Join-Path $msixAssetsDir "Square150x150Logo.scale-200.png") 300 300 -PaddingRatio 0.14

    Save-CenteredPng (Join-Path $msixAssetsDir "SmallTile.png") 71 71 -PaddingRatio 0.14
    Save-CenteredPng (Join-Path $msixAssetsDir "SmallTile.scale-200.png") 142 142 -PaddingRatio 0.14

    Save-CenteredPng (Join-Path $msixAssetsDir "Wide310x150Logo.png") 310 150 -PaddingRatio 0.16
    Save-CenteredPng (Join-Path $msixAssetsDir "Wide310x150Logo.scale-200.png") 620 300 -PaddingRatio 0.16

    Save-CenteredPng (Join-Path $msixAssetsDir "LargeTile.png") 310 310 -PaddingRatio 0.16

    # Partner Center Store Listing assets
    Save-CenteredPng (Join-Path $listingAssetsDir "AppIcon-300x300.png") 300 300 -PaddingRatio 0.06 -OpaqueDarkBackdrop
    Save-CenteredPng (Join-Path $listingAssetsDir "PosterArt-720x1080.png") 720 1080 -PaddingRatio 0.22 -OpaqueDarkBackdrop
    Save-CenteredPng (Join-Path $listingAssetsDir "HeroArt-1920x1080.png") 1920 1080 -PaddingRatio 0.24 -OpaqueDarkBackdrop

    Save-FramedScreenshot (Join-Path $repoRoot "Assets\preview.png") (Join-Path $listingAssetsDir "Screenshot-1-Control-1920x1080.png")
    Save-FramedScreenshot (Join-Path $repoRoot "Assets\preview-apps.png") (Join-Path $listingAssetsDir "Screenshot-2-Apps-1920x1080.png")
    Save-FramedScreenshot (Join-Path $repoRoot "Assets\preview-themes.png") (Join-Path $listingAssetsDir "Screenshot-3-Themes-1920x1080.png")

    Write-Host "Generated MSIX and Microsoft Store listing assets successfully."
}
finally {
    $logo.Dispose()
}
