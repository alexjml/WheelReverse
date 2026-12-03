param(
    [string]$OutputPath = (Join-Path (Split-Path -Parent $PSScriptRoot) "Assets\app.ico"),
    [string]$PreviewDirectory = ""
)

Add-Type -AssemblyName System.Drawing

$sizes = @(16, 20, 24, 32, 40, 48, 64, 128, 256)

function New-RoundedPath {
    param([float]$X, [float]$Y, [float]$Width, [float]$Height, [float]$Radius)
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $diameter = $Radius * 2
    $path.AddArc($X, $Y, $diameter, $diameter, 180, 90)
    $path.AddArc($X + $Width - $diameter, $Y, $diameter, $diameter, 270, 90)
    $path.AddArc($X + $Width - $diameter, $Y + $Height - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($X, $Y + $Height - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-IconBitmap {
    param([int]$Size)

    $bitmap = New-Object System.Drawing.Bitmap $Size, $Size
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $graphics.Clear([System.Drawing.Color]::Transparent)
    $unit = $Size / 256.0

    $margin = 4.0 * $unit
    $tile = New-RoundedPath -X $margin -Y $margin -Width ($Size - 2 * $margin) -Height ($Size - 2 * $margin) -Radius (54.0 * $unit)
    $background = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        (New-Object System.Drawing.PointF -ArgumentList 0, 0),
        (New-Object System.Drawing.PointF -ArgumentList $Size, $Size),
        [System.Drawing.Color]::FromArgb(255, 51, 223, 203),
        [System.Drawing.Color]::FromArgb(255, 13, 145, 132))
    $graphics.FillPath($background, $tile)

    $mouseBody = New-RoundedPath -X (62.0 * $unit) -Y (18.0 * $unit) -Width (132.0 * $unit) -Height (206.0 * $unit) -Radius (60.0 * $unit)
    $whiteBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 248, 250, 252))
    $graphics.FillPath($whiteBrush, $mouseBody)

    $inkBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 7, 42, 37))

    if ($Size -ge 32) {
        # At normal icon sizes, expose the mouse wheel explicitly: a large dark
        # wheel with a white bidirectional arrow.
        $splitPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 7, 42, 37)), (5.0 * $unit)
        $splitPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
        $splitPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
        $graphics.DrawLine($splitPen, 128.0 * $unit, 19.0 * $unit, 128.0 * $unit, 32.0 * $unit)

        $wheel = New-RoundedPath -X (86.0 * $unit) -Y (34.0 * $unit) -Width (84.0 * $unit) -Height (120.0 * $unit) -Radius (42.0 * $unit)
        $wheelBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 9, 22, 31))
        $graphics.FillPath($wheelBrush, $wheel)

        $arrowBrush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 248, 250, 252))
        $shaft = New-RoundedPath -X (116.0 * $unit) -Y (56.0 * $unit) -Width (24.0 * $unit) -Height (78.0 * $unit) -Radius (12.0 * $unit)
        $graphics.FillPath($arrowBrush, $shaft)

        $upArrow = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF -ArgumentList (128.0 * $unit), (42.0 * $unit)),
            (New-Object System.Drawing.PointF -ArgumentList (102.0 * $unit), (78.0 * $unit)),
            (New-Object System.Drawing.PointF -ArgumentList (154.0 * $unit), (78.0 * $unit)))
        $downArrow = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF -ArgumentList (128.0 * $unit), (150.0 * $unit)),
            (New-Object System.Drawing.PointF -ArgumentList (102.0 * $unit), (114.0 * $unit)),
            (New-Object System.Drawing.PointF -ArgumentList (154.0 * $unit), (114.0 * $unit)))
        $graphics.FillPolygon($arrowBrush, $upArrow)
        $graphics.FillPolygon($arrowBrush, $downArrow)
    } else {
        # At 16/20/24 px, a wheel slot becomes a dark blob. Use the oversized
        # bidirectional arrow directly so the icon still reads at tray size.
        $shaft = New-RoundedPath -X (113.0 * $unit) -Y (62.0 * $unit) -Width (30.0 * $unit) -Height (110.0 * $unit) -Radius (15.0 * $unit)
        $graphics.FillPath($inkBrush, $shaft)

        $upArrow = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF -ArgumentList (128.0 * $unit), (39.0 * $unit)),
            (New-Object System.Drawing.PointF -ArgumentList (92.0 * $unit), (88.0 * $unit)),
            (New-Object System.Drawing.PointF -ArgumentList (164.0 * $unit), (88.0 * $unit)))
        $downArrow = [System.Drawing.PointF[]]@(
            (New-Object System.Drawing.PointF -ArgumentList (128.0 * $unit), (209.0 * $unit)),
            (New-Object System.Drawing.PointF -ArgumentList (92.0 * $unit), (160.0 * $unit)),
            (New-Object System.Drawing.PointF -ArgumentList (164.0 * $unit), (160.0 * $unit)))
        $graphics.FillPolygon($inkBrush, $upArrow)
        $graphics.FillPolygon($inkBrush, $downArrow)
    }

    $graphics.Dispose()
    return $bitmap
}

$frames = @()
foreach ($size in $sizes) {
    $bitmap = New-IconBitmap -Size $size
    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += [PSCustomObject]@{
        Size = $size
        Bytes = $stream.ToArray()
    }

    if ($PreviewDirectory) {
        New-Item -ItemType Directory -Force -Path $PreviewDirectory | Out-Null
        $bitmap.Save(
            (Join-Path $PreviewDirectory ("app-{0}.png" -f $size)),
            [System.Drawing.Imaging.ImageFormat]::Png)
    }

    $stream.Dispose()
    $bitmap.Dispose()
}

$stream = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter($stream)

$writer.Write([UInt16]0) # reserved
$writer.Write([UInt16]1) # icon
$writer.Write([UInt16]$frames.Count)

$offset = 6 + 16 * $frames.Count
foreach ($frame in $frames) {
    $dimension = if ($frame.Size -ge 256) { 0 } else { $frame.Size }
    $writer.Write([Byte]$dimension)
    $writer.Write([Byte]$dimension)
    $writer.Write([Byte]0) # color count
    $writer.Write([Byte]0) # reserved
    $writer.Write([UInt16]1) # color planes
    $writer.Write([UInt16]32) # bits per pixel
    $writer.Write([UInt32]$frame.Bytes.Length)
    $writer.Write([UInt32]$offset)
    $offset += $frame.Bytes.Length
}

foreach ($frame in $frames) {
    $writer.Write($frame.Bytes)
}

$writer.Flush()
[System.IO.File]::WriteAllBytes($OutputPath, $stream.ToArray())
$writer.Dispose()
$stream.Dispose()

Write-Host "Wrote $OutputPath"
