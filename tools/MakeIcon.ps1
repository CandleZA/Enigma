Add-Type -AssemblyName System.Drawing
$ico=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\..\assets\Enigma.ico"))
$sizes=16,20,24,32,48,64,256
$ico.Write([uint16]0);$ico.Write([uint16]1);$ico.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$frames=@()
foreach($n in $sizes){
    $b=[Drawing.Bitmap]::new($n,$n)
    $g=[Drawing.Graphics]::FromImage($b)
    $g.SmoothingMode='AntiAlias'
    $g.ScaleTransform($n/16,$n/16)
    $g.PixelOffsetMode='Half'
    $gold=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(255,207,99))
    $ink=[Drawing.SolidBrush]::new([Drawing.Color]::Transparent)
    $g.FillPolygon($gold,[Drawing.Point[]]@('0,10','3,2','6,2','7,10','5,8','2,8'))
    $g.FillPolygon($gold,[Drawing.Point[]]@('9,10','10,2','13,2','16,10','14,8','11,8'))
    $g.FillRectangle($gold,6,5,4,4)
    foreach($a in 0,9){$g.FillEllipse($gold,$a,7,7,7)}
    $g.CompositingMode='SourceCopy'
    foreach($a in 0,9){$g.FillEllipse($ink,($a+1.5),8.5,4,4)}
    $ms=[IO.MemoryStream]::new();$b.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
    $frames+=,($ms.ToArray())
    $ico.Write([byte]($n%256));$ico.Write([byte]($n%256));$ico.Write([uint16]0)
    $ico.Write([uint16]1);$ico.Write([uint16]32);$ico.Write([int]$ms.Length);$ico.Write([int]$offset)
    $offset+=$ms.Length
    $ms.Dispose();$g.Dispose();$gold.Dispose();$ink.Dispose();$b.Dispose()
}
foreach($frame in $frames){$ico.Write([byte[]]$frame)}
$ico.Dispose()

