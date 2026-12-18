param([Parameter(Mandatory = $true)][string]$OutputPath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

# Draw the calendar mark at each shell size. No downloaded icons or external image tools.
$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = foreach ($size in $sizes) {
    $canvas = [System.Drawing.Bitmap]::new($size, $size)
    $g = [System.Drawing.Graphics]::FromImage($canvas)
    $shape = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $ink = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(37, 91, 219))
    $pen = [System.Drawing.Pen]::new([System.Drawing.Color]::White, 3.6)
    $tick = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(191, 224, 255), 4.5)
    $png = [System.IO.MemoryStream]::new()
    try {
        $g.SmoothingMode = 'AntiAlias'
        $g.ScaleTransform($size / 64.0, $size / 64.0)
        $shape.AddArc(0, 0, 26, 26, 180, 90)
        $shape.AddArc(38, 0, 26, 26, 270, 90)
        $shape.AddArc(38, 38, 26, 26, 0, 90)
        $shape.AddArc(0, 38, 26, 26, 90, 90)
        $shape.CloseFigure()
        $g.FillPath($ink, $shape)
        $pen.LineJoin = $tick.LineJoin = 'Round'
        $pen.StartCap = $pen.EndCap = $tick.StartCap = $tick.EndCap = 'Round'
        $g.DrawRectangle($pen, 13, 16, 38, 35)
        $g.DrawLine($pen, 13, 26, 51, 26)
        $g.DrawLine($pen, 23, 11, 23, 20)
        $g.DrawLine($pen, 41, 11, 41, 20)
        $g.DrawLine($tick, 24, 38, 30, 43)
        $g.DrawLine($tick, 30, 43, 40, 33)
        $canvas.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
        [PSCustomObject]@{ Pixels = $size % 256; Bytes = $png.ToArray() }
    } finally {
        foreach ($resource in @($png, $tick, $pen, $ink, $shape, $g, $canvas)) { $resource.Dispose() }
    }
}

$writer = [System.IO.BinaryWriter]::new([System.IO.File]::Create($OutputPath))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$frames.Count)
    $offset = 6 + $frames.Count * 16
    foreach ($frame in $frames) {
        $writer.Write([byte]$frame.Pixels)
        $writer.Write([byte]$frame.Pixels)
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$frame.Bytes.Length)
        $writer.Write([uint32]$offset)
        $offset += $frame.Bytes.Length
    }
    foreach ($frame in $frames) { $writer.Write([byte[]]$frame.Bytes) }
} finally { $writer.Dispose() }
