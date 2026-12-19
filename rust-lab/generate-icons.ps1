# Regenerate the embedded Lucide alpha masks with Windows PowerShell -STA.
# Source and license: ../Lucide.xml and ../LICENSE-Lucide.txt.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,WindowsBase
[xml]$xml=Get-Content "$PSScriptRoot/../Lucide.xml" -Raw
$names='activity','folder','sticky-note','timer','bell','sparkles','pin','settings','volume-2','headphones','skip-back','skip-forward','play','pause','music','moon','book-open','check','x','chevron-down','volume-muted'
$pen=[Windows.Media.Pen]::new([Windows.Media.Brushes]::White,2)
$pen.LineJoin='Round'
$pen.StartLineCap=$pen.EndLineCap='Round'
$alpha=[Collections.Generic.List[byte]]::new()
foreach($name in $names){
    $v=[Windows.Media.DrawingVisual]::new()
    $dc=$v.RenderOpen()
    $dc.PushTransform([Windows.Media.ScaleTransform]::new(2,2))
    if($name -eq 'volume-muted'){
        $dc.DrawGeometry($null,$pen,[Windows.Media.Geometry]::Parse('M3,9 L7,9 12,4 12,20 7,15 3,15 Z M16,10 L21,15 M16,15 L21,10'))
    }else{
        $icon=$xml.SelectSingleNode("//icon[@id='$name']")
        if(!$icon){throw $name}
        foreach($n in $icon.ChildNodes){
            $geom=switch($n.LocalName){
                'circle' {[Windows.Media.EllipseGeometry]::new([Windows.Point]::new($n.cx,$n.cy),$n.r,$n.r)}
                'rect' {[Windows.Media.RectangleGeometry]::new([Windows.Rect]::new($n.x,$n.y,$n.width,$n.height),$n.rx,$n.rx)}
                'line' {[Windows.Media.LineGeometry]::new([Windows.Point]::new($n.x1,$n.y1),[Windows.Point]::new($n.x2,$n.y2))}
                'polygon' {[Windows.Media.Geometry]::Parse("M$($n.points) Z")}
                default {[Windows.Media.Geometry]::Parse($n.d)}
            }
            $dc.DrawGeometry($null,$pen,$geom)
        }
    }
    $dc.Pop()
    $dc.Close()
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(48,48,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($v)
    $buf=[byte[]]::new(48*48*4)
    $bitmap.CopyPixels($buf,192,0)
    for($i=3;$i -lt $buf.Length;$i+=4){$alpha.Add($buf[$i])}
}
[IO.File]::WriteAllBytes("$PSScriptRoot/src/lucide.alpha",$alpha.ToArray())
