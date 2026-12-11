# 生成 app.ico：绿色圆角底 + 白色“站起来”的小人，多尺寸打包成单个 ICO。
param(
    [string]$OutPath = (Join-Path $PSScriptRoot '..\src\SitReminder\app.ico')
)

Add-Type -AssemblyName System.Drawing

$sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256

function New-Frame([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::Transparent)

    $inset = [Math]::Max(0.5, $size * 0.015)
    $rect = New-Object System.Drawing.RectangleF($inset, $inset, ($size - 2 * $inset), ($size - 2 * $inset))
    $radius = [float]($size * 0.26)
    $d = $radius * 2

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc(($rect.Right - $d), $rect.Y, $d, $d, 270, 90)
    $path.AddArc(($rect.Right - $d), ($rect.Bottom - $d), $d, $d, 0, 90)
    $path.AddArc($rect.X, ($rect.Bottom - $d), $d, $d, 90, 90)
    $path.CloseFigure()

    $start = [System.Drawing.Color]::FromArgb(255, 52, 211, 153)
    $end = [System.Drawing.Color]::FromArgb(255, 5, 150, 105)
    $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $start, $end, [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal)
    $g.FillPath($brush, $path)

    $penWidth = [float]($size * 0.085)
    if ($penWidth -lt 1.2) { $penWidth = 1.2 }
    $pen = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $penWidth)
    $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round

    $headR = [float]($size * 0.075)
    $headCx = [float]($size * 0.5)
    $headCy = [float]($size * 0.225)
    $white = [System.Drawing.Brushes]::White
    $g.FillEllipse($white, ($headCx - $headR), ($headCy - $headR), ($headR * 2), ($headR * 2))

    $g.DrawLine($pen, [float]($size * 0.5), [float]($size * 0.30), [float]($size * 0.5), [float]($size * 0.65))
    $g.DrawLine($pen, [float]($size * 0.5), [float]($size * 0.37), [float]($size * 0.305), [float]($size * 0.475))
    $g.DrawLine($pen, [float]($size * 0.5), [float]($size * 0.37), [float]($size * 0.695), [float]($size * 0.475))
    $g.DrawLine($pen, [float]($size * 0.5), [float]($size * 0.65), [float]($size * 0.375), [float]($size * 0.825))
    $g.DrawLine($pen, [float]($size * 0.5), [float]($size * 0.65), [float]($size * 0.625), [float]($size * 0.825))

    $pen.Dispose()
    $brush.Dispose()
    $path.Dispose()
    $g.Dispose()
    return $bmp
}

$frames = @()
foreach ($s in $sizes) {
    $bmp = New-Frame $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += [PSCustomObject]@{ Size = $s; Data = $ms.ToArray() }
    $ms.Dispose()
    $bmp.Dispose()
}

$dir = Split-Path -Parent $OutPath
if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Path $dir -Force | Out-Null }

$fs = [System.IO.File]::Create($OutPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$frames.Count)

$offset = 6 + 16 * $frames.Count
foreach ($frame in $frames) {
    $s = $frame.Size
    $dim = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([Byte]$dim)
    $bw.Write([Byte]$dim)
    $bw.Write([Byte]0)
    $bw.Write([Byte]0)
    $bw.Write([UInt16]1)
    $bw.Write([UInt16]32)
    $bw.Write([UInt32]$frame.Data.Length)
    $bw.Write([UInt32]$offset)
    $offset += $frame.Data.Length
}

foreach ($frame in $frames) {
    $bw.Write($frame.Data)
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()

Write-Output ("ICO written: " + (Resolve-Path $OutPath) + " (" + ((Get-Item $OutPath).Length) + " bytes, " + $frames.Count + " sizes)")
