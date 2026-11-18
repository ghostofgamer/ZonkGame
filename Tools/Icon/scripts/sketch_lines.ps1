param([string]$Out)
# Line-art sketch: black lines on white, model colors it itself
Add-Type -AssemblyName System.Drawing
$N = 1024
$bmp = New-Object System.Drawing.Bitmap $N, $N
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.Clear([System.Drawing.Color]::White)
function P([double]$x,[double]$y){ [System.Drawing.PointF]::new([single]$x,[single]$y) }
$black = [System.Drawing.Color]::Black
$ink = New-Object System.Drawing.Pen $black, 9; $ink.LineJoin = 'Round'
$thin = New-Object System.Drawing.Pen $black, 4
$white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
$fill = New-Object System.Drawing.SolidBrush $black

# Rays: thin lines from the center behind the cup
$c = P 540 400
for ($i = 0; $i -lt 22; $i++) {
  $a = 2*[Math]::PI*$i/22 + 0.07
  $g.DrawLine($thin, (P ($c.X+330*[Math]::Cos($a)) ($c.Y+330*[Math]::Sin($a))), (P ($c.X+470*[Math]::Cos($a)) ($c.Y+470*[Math]::Sin($a))))
}
# Burst outline behind the cup mouth
$bp = @(); for ($k=0;$k -lt 24;$k++){ $r = if ($k%2 -eq 0){270}else{170}; $a = $k*[Math]::PI/12; $bp += (P ($c.X+$r*[Math]::Cos($a)) ($c.Y-40+$r*0.8*[Math]::Sin($a))) }
$g.FillPolygon($white, [System.Drawing.PointF[]]$bp); $g.DrawPolygon($thin, [System.Drawing.PointF[]]$bp)

function Star($x,$y,$r){
  $pts = @(); for ($k=0;$k -lt 10;$k++){ $rr = if ($k%2 -eq 0){$r}else{$r*0.42}; $a = -[Math]::PI/2 + $k*[Math]::PI/5; $pts += (P ($x+$rr*[Math]::Cos($a)) ($y+$rr*[Math]::Sin($a))) }
  $g.FillPolygon($white, [System.Drawing.PointF[]]$pts); $g.DrawPolygon($thin, [System.Drawing.PointF[]]$pts)
}
Star 110 470 26; Star 930 470 22; Star 400 90 20; Star 900 900 22; Star 680 110 15

# Cup: upright cylinder, slightly tilted
$st = $g.Save(); $g.TranslateTransform(560, 640); $g.RotateTransform(6)
$top = -240; $bot = 240; $wt = 320; $wb = 280; $eh = 90
$body = New-Object System.Drawing.Drawing2D.GraphicsPath
$body.AddLine([single](-$wt/2), [single]$top, [single](-$wb/2), [single]$bot)
$body.AddArc([single](-$wb/2), [single]($bot-$eh*0.4), [single]$wb, [single]($eh*0.8), 180, -180)
$body.AddLine([single]($wb/2), [single]$bot, [single]($wt/2), [single]$top)
$body.CloseFigure()
$g.FillPath($white, $body); $g.DrawPath($ink, $body)
foreach ($t in 0.1, 0.88) {
  $y = $top + ($bot-$top)*$t; $w = $wt + ($wb-$wt)*$t
  $g.DrawArc($thin, [single](-$w/2), [single]($y-$eh*0.4), [single]$w, [single]($eh*0.8), 0, 180)
}
$g.FillEllipse($white, [single](-$wt/2), [single]($top-$eh/2), [single]$wt, [single]$eh)
$g.DrawEllipse($ink, [single](-$wt/2), [single]($top-$eh/2), [single]$wt, [single]$eh)
$g.DrawEllipse($thin, [single](-$wt/2+20), [single]($top-$eh/2+13), [single]($wt-40), [single]($eh-26))
$g.Restore($st)

$pip = @{
  1 = @(,@(0.5,0.5)); 2 = @(@(0.25,0.25),@(0.75,0.75)); 3 = @(@(0.25,0.25),@(0.5,0.5),@(0.75,0.75))
  4 = @(@(0.25,0.25),@(0.75,0.25),@(0.25,0.75),@(0.75,0.75))
  5 = @(@(0.25,0.25),@(0.75,0.25),@(0.5,0.5),@(0.25,0.75),@(0.75,0.75))
  6 = @(@(0.25,0.22),@(0.75,0.22),@(0.25,0.5),@(0.75,0.5),@(0.25,0.78),@(0.75,0.78))
}
function Face($o,$e1,$e2,[int]$n){
  $pts = [System.Drawing.PointF[]]@($o, (P ($o.X+$e1.X) ($o.Y+$e1.Y)), (P ($o.X+$e1.X+$e2.X) ($o.Y+$e1.Y+$e2.Y)), (P ($o.X+$e2.X) ($o.Y+$e2.Y)))
  $g.FillPolygon($white, $pts)
  $r = if ($n -eq 1) { 0.14 } else { 0.1 }
  foreach ($uv in $pip[$n]) {
    $cp = @()
    for ($k = 0; $k -lt 28; $k++) { $a = 2*[Math]::PI*$k/28; $u = $uv[0] + $r*[Math]::Cos($a); $v = $uv[1] + $r*[Math]::Sin($a)
      $cp += (P ($o.X + $u*$e1.X + $v*$e2.X) ($o.Y + $u*$e1.Y + $v*$e2.Y)) }
    $g.FillPolygon($fill, [System.Drawing.PointF[]]$cp)
  }
  $g.DrawPolygon($ink, $pts)
}
function Die($x,$y,$s,$rot,$top,$left,$right){
  $st = $g.Save(); $g.TranslateTransform([single]$x, [single]$y); $g.RotateTransform([single]$rot)
  $h = 0.866*$s
  $L = P (-$h) (-0.5*$s); $C0 = P 0 0
  Face $L (P $h (-0.5*$s)) (P $h (0.5*$s)) $top
  Face $L (P $h (0.5*$s)) (P 0 $s) $left
  Face $C0 (P $h (-0.5*$s)) (P 0 $s) $right
  $g.Restore($st)
}
# Two dice behind, one big die in front (overlaps the cup base, does not pass through it)
Die 235 235 105 -16 1 5 3
Die 820 300 100 14 5 4 1
Die 330 700 170 -10 5 1 3
# Speed lines behind the big die

$g.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
"saved"
