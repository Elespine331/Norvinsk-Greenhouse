# Optional offline bake. The client only loads the finished PNG.
# Run with PowerShell 7 on Windows. All geometry is in 80-unit UI coordinates.
param([string]$Output=(Join-Path $PSScriptRoot '..\Greenhouse\Foundry\PlantBadge.png'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore
$seedling=@"
M17.05,47 H34.9
C36.28,47 37.02,46.25 37.02,44.94 V42.32
C37.02,40.82 36.35,40.36 34.83,40.21
C25.05,39.33 18.58,33.17 17.02,23.77
C16.67,21.72 17.72,20.66 19.98,20.84
C28.76,21.32 34.47,24.82 38.01,30.72
C38.87,32.08 39.93,32.12 40.43,30.38
C43.28,20.85 50.48,15.12 60.54,14.95
C62.83,14.87 63.67,15.92 63.33,18.14
C61.69,27.93 54.85,34.66 45.27,35.87
C43.6,36.08 42.98,36.72 42.98,38.38 V44.94
C42.98,46.25 43.72,47 45.1,47 H62.95
A3.1,3.1 0 0 1 62.95,53.2 H17.05 A3.1,3.1 0 0 1 17.05,47 Z
M20.96,56.02 H59.04 C60.94,56.02 61.69,57.14 61.06,58.96
L60.13,61.44 C59.32,63.84 57.68,64.96 54.98,64.96
H25.02 C22.32,64.96 20.68,63.84 19.87,61.44
L18.94,58.96 C18.31,57.14 19.06,56.02 20.96,56.02 Z
"@
$n=128
$ss=8
$size=$n*$ss
$geometry=[Windows.Media.Geometry]::Parse("F1 "+$seedling)
$visual=[Windows.Media.DrawingVisual]::new()
$dc=$visual.RenderOpen()
$dc.PushTransform([Windows.Media.ScaleTransform]::new($size/80.0,$size/80.0))
$dc.DrawGeometry([Windows.Media.Brushes]::White,$null,$geometry)
$dc.Pop()
$dc.Close()
$mask=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$mask.Render($visual)
$raw=[byte[]]::new(4*$size*$size)
$mask.CopyPixels($raw,4*$size,0)
# Keep the underlying colour in transparent pixels for clean mip edges.
# As on the facility rail, the upper third is near white and the base is cool grey.
$stops=@(@(0,255,255,255),@(20,254,255,255),@(33,246,255,255),@(40,230,245,245),@(49,210,225,227),@(59,193,203,204),@(65,185,196,197),@(80,185,196,197))
$bgra=[byte[]]::new(4*$n*$n)
$k=0
for($y=0;$y -lt $n;$y++){
    $h=($y+.5)*80/$n
    while($h -gt $stops[$k+1][0]){$k++}
    $a=$stops[$k];$b=$stops[$k+1]
    $t=($h-$a[0])/($b[0]-$a[0])
    $rgb=foreach($ch in 1..3){[byte]($a[$ch]+($b[$ch]-$a[$ch])*$t)}
    for($x=0;$x -lt $n;$x++){
        $sum=0
        for($i=0;$i -lt $ss;$i++){
            $start=4*(($y*$ss+$i)*$size+$x*$ss)+3
            for($j=$start;$j -lt $start+4*$ss;$j+=4){$sum+=$raw[$j]}
        }
        $idx=4*($y*$n+$x)
        $bgra[$idx]=$rgb[2];$bgra[$idx+1]=$rgb[1];$bgra[$idx+2]=$rgb[0]
        $bgra[$idx+3]=[byte]($sum/($ss*$ss))
    }
}
$bitmap=[Windows.Media.Imaging.BitmapSource]::Create($n,$n,96,96,[Windows.Media.PixelFormats]::Bgra32,$null,$bgra,4*$n)
$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
$stream=[IO.File]::Create([IO.Path]::GetFullPath($Output))
try{$encoder.Save($stream)}finally{$stream.Dispose()}
