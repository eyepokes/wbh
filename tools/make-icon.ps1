# Generates src\Wbh.App\app.ico from the app mark in the design canvas: a clock in the accent
# colour on a rounded dark tile. Run it again only if the mark changes; the .ico is committed.
#
#   powershell -ExecutionPolicy Bypass -File tools\make-icon.ps1

param([string]$Out = (Join-Path $PSScriptRoot "..\src\Wbh.App\app.ico"))

Add-Type -AssemblyName System.Drawing

$tile = [System.Drawing.ColorTranslator]::FromHtml("#26282C")     # dark surface, one step above the widget background
$accent = [System.Drawing.ColorTranslator]::FromHtml("#60CDFF")   # dark-theme accent from the token sheet
$sizes = 16, 20, 24, 32, 40, 48, 64, 256

function New-IconPng([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)

    # Rounded tile: radius 10 on a 52 px tile in the design.
    $r = [single]($size * 10 / 52)
    $d = 2 * $r
    $s = [single]$size
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0, 0, $d, $d, 180, 90)
    $path.AddArc($s - $d, 0, $d, $d, 270, 90)
    $path.AddArc($s - $d, $s - $d, $d, $d, 0, 90)
    $path.AddArc(0, $s - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $brush = New-Object System.Drawing.SolidBrush $tile
    $g.FillPath($brush, $path)

    # The clock, from the design's 16 x 16 glyph: circle r = 6.25 at (8, 8); hands 8,4.6 -> 8,8 -> 10.3,9.5.
    $box = $size * 0.78                      # the glyph's 16-unit box, as a share of the tile
    $u = [single]($box / 16)                 # one glyph unit in pixels
    $o = [single](($size - $box) / 2)        # offset of the glyph box inside the tile
    $stroke = [single][Math]::Max(1.4, $size * 0.075)
    $pen = New-Object System.Drawing.Pen $accent, $stroke
    $pen.StartCap = 'Round'; $pen.EndCap = 'Round'; $pen.LineJoin = 'Round'
    $g.DrawEllipse($pen, [single]($o + 1.75 * $u), [single]($o + 1.75 * $u), [single](12.5 * $u), [single](12.5 * $u))
    $points = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF ([single]($o + 8 * $u)), ([single]($o + 4.6 * $u))),
        (New-Object System.Drawing.PointF ([single]($o + 8 * $u)), ([single]($o + 8 * $u))),
        (New-Object System.Drawing.PointF ([single]($o + 10.3 * $u)), ([single]($o + 9.5 * $u))))
    $g.DrawLines($pen, $points)

    $g.Dispose()
    $stream = New-Object System.IO.MemoryStream
    $bmp.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $stream.ToArray()
}

# An .ico file is a small directory followed by the images; PNG-encoded entries are valid.
$images = New-Object 'System.Collections.Generic.List[byte[]]'
foreach ($size in $sizes) { $images.Add([byte[]](New-IconPng $size)) }
$file = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $file
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $dim = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }   # 0 means 256
    $w.Write([byte]$dim); $w.Write([byte]$dim); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$images[$i].Length); $w.Write([uint32]$offset)
    $offset += $images[$i].Length
}
foreach ($image in $images) { $w.Write([byte[]]$image) }
$w.Flush()

$full = [System.IO.Path]::GetFullPath($Out)
[System.IO.File]::WriteAllBytes($full, $file.ToArray())
"Wrote $full ($($file.Length) bytes, sizes: $($sizes -join ', '))"
