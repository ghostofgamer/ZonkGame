param([string]$In, [string]$Out, [string]$MaskOut, [double]$K = 1.2, [float]$Thr = 70, [string]$CutOut)
# Фон остаётся исходным; стакан с костями (группа) и верхняя кость вырезаются по контуру и увеличиваются.
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class Enlarge8 {
  public static float[,] ReadRGB(Bitmap b, out float[,] G, out float[,] B) {
    int W=b.Width,H=b.Height; var d=b.LockBits(new Rectangle(0,0,W,H),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
    byte[] px=new byte[d.Stride*H]; Marshal.Copy(d.Scan0,px,0,px.Length); b.UnlockBits(d);
    var R=new float[W,H]; G=new float[W,H]; B=new float[W,H];
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){int i=y*d.Stride+x*4; B[x,y]=px[i]; G[x,y]=px[i+1]; R[x,y]=px[i+2];}
    return R;
  }
  public static float[,] Mask(int W,int H,PointF[] poly,float grow,float feather){
    var m=new Bitmap(W,H); using(var g=Graphics.FromImage(m)){ g.Clear(Color.Black); g.SmoothingMode=SmoothingMode.AntiAlias;
      g.FillPolygon(Brushes.White,poly); if(grow>0) using(var p=new Pen(Color.White,grow*2){LineJoin=LineJoin.Round}) g.DrawPolygon(p,poly); }
    var a=new float[W,H]; for(int y=0;y<H;y++)for(int x=0;x<W;x++) a[x,y]=m.GetPixel(x,y).R/255f; m.Dispose();
    int r=(int)feather; if(r<1) return a;
    var t=new float[W,H];
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){float s=0;int n=0;for(int k=-r;k<=r;k++){int xx=x+k;if(xx<0||xx>=W)continue;s+=a[xx,y];n++;} t[x,y]=s/n;}
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){float s=0;int n=0;for(int k=-r;k<=r;k++){int yy=y+k;if(yy<0||yy>=H)continue;s+=t[x,yy];n++;} a[x,y]=s/n;}
    return a;
  }
  static float Sample(float[,] a,double x,double y){ int W=a.GetLength(0),H=a.GetLength(1);
    if(x<0||y<0||x>W-1.001||y>H-1.001) return 0; int x0=(int)x,y0=(int)y; double fx=x-x0,fy=y-y0;
    return (float)((a[x0,y0]*(1-fx)+a[x0+1,y0]*fx)*(1-fy)+(a[x0,y0+1]*(1-fx)+a[x0+1,y0+1]*fx)*fy); }
  // Layer: output pixel p takes source c + (p - c2)/k
  public static void Layer(float[,] R,float[,] G,float[,] B,float[,] M,float[,] oR,float[,] oG,float[,] oB,float[,] cover,double cx,double cy,double c2x,double c2y,double k){
    int W=R.GetLength(0),H=R.GetLength(1);
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){ double sx=cx+(x-c2x)/k, sy=cy+(y-c2y)/k; float a=Sample(M,sx,sy); if(a<=0) continue;
      oR[x,y]=oR[x,y]*(1-a)+Sample(R,sx,sy)*a; oG[x,y]=oG[x,y]*(1-a)+Sample(G,sx,sy)*a; oB[x,y]=oB[x,y]*(1-a)+Sample(B,sx,sy)*a; cover[x,y]=Math.Max(cover[x,y],a);} }
  public static void Inpaint(float[,] R,float[,] G,float[,] B,bool[,] hole){
    int W=R.GetLength(0),H=R.GetLength(1); int x0=W,y0=H,x1=0,y1=0;
    for(int y=0;y<H;y++)for(int x=0;x<W;x++) if(hole[x,y]){x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}
    if(x1<x0) return; x0=Math.Max(1,x0);y0=Math.Max(1,y0);x1=Math.Min(W-2,x1);y1=Math.Min(H-2,y1);
    for(int it=0;it<2500;it++) for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++) if(hole[x,y]){
      R[x,y]=(R[x+1,y]+R[x-1,y]+R[x,y+1]+R[x,y-1])/4; G[x,y]=(G[x+1,y]+G[x-1,y]+G[x,y+1]+G[x,y-1])/4; B[x,y]=(B[x+1,y]+B[x-1,y]+B[x,y+1]+B[x,y-1])/4; } }
  // Точная вырезка: внутри грубого контура заливка от края по всему, что светлее порога; что не залилось — предмет (контур и внутренность)
  static bool[,] Grow(bool[,] m,int n,bool val){ int W=m.GetLength(0),H=m.GetLength(1); for(int it=0;it<n;it++){ var m2=(bool[,])m.Clone();
      for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++) if(m[x,y]!=val && (m[x+1,y]==val||m[x-1,y]==val||m[x,y+1]==val||m[x,y-1]==val)) m2[x,y]=val; m=m2; } return m; }
  // Точная вырезка: тёмный контур внутри грубой области, щели закрываются расширением, внешний фон — заливкой от края области,
  // всё остальное (контур и то, что внутри) — предмет; затем обратное сужение и отбрасывание мелких пятен
  public static float[,] Refine(float[,] R,float[,] G,float[,] B,float[,] rough,float thr,int close,int feather){
    int W=R.GetLength(0),H=R.GetLength(1); var inside=new bool[W,H]; var line=new bool[W,H];
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){ inside[x,y]=rough[x,y]>0.5f; line[x,y]=inside[x,y] && (0.3f*R[x,y]+0.59f*G[x,y]+0.11f*B[x,y])<=thr; }
    line=Grow(line,close,true);
    var bg=new bool[W,H]; var q=new System.Collections.Generic.Queue<int>();
    for(int y=0;y<H;y++)for(int x=0;x<W;x++) if(!inside[x,y]){bg[x,y]=true;}
    for(int y=1;y<H-1;y++)for(int x=1;x<W-1;x++) if(inside[x,y]&&!line[x,y]&&(bg[x+1,y]||bg[x-1,y]||bg[x,y+1]||bg[x,y-1])){bg[x,y]=true;q.Enqueue(y*W+x);}
    while(q.Count>0){int p=q.Dequeue();int x=p%W,y=p/W; int[] nx={x+1,x-1,x,x}; int[] ny={y,y,y+1,y-1};
      for(int k=0;k<4;k++){int a=nx[k],b=ny[k]; if(a<0||b<0||a>=W||b>=H||bg[a,b]||line[a,b]) continue; bg[a,b]=true; q.Enqueue(b*W+a);} }
    var obj=new bool[W,H]; for(int y=0;y<H;y++)for(int x=0;x<W;x++) obj[x,y]=!bg[x,y];
    obj=Grow(obj,close,false);
    // заполнить дыры: фон — то, что достижимо от края картинки
    { var out2=new bool[W,H]; for(int y=0;y<H;y++)for(int x=0;x<W;x++) if((x==0||y==0||x==W-1||y==H-1)&&!obj[x,y]){out2[x,y]=true;q.Enqueue(y*W+x);}
      while(q.Count>0){int p=q.Dequeue();int x=p%W,y=p/W; int[] nx={x+1,x-1,x,x}; int[] ny={y,y,y+1,y-1};
        for(int k=0;k<4;k++){int a=nx[k],b=ny[k]; if(a<0||b<0||a>=W||b>=H||out2[a,b]||obj[a,b]) continue; out2[a,b]=true; q.Enqueue(b*W+a);} }
      for(int y=0;y<H;y++)for(int x=0;x<W;x++) obj[x,y]=!out2[x,y]; }    // оставить только крупные куски
    var lab=new int[W,H]; int id=0; var sizes=new System.Collections.Generic.List<int>(); sizes.Add(0);
    for(int y=0;y<H;y++)for(int x=0;x<W;x++) if(obj[x,y]&&lab[x,y]==0){ id++; int n=0; q.Enqueue(y*W+x); lab[x,y]=id;
      while(q.Count>0){int p=q.Dequeue();int cx=p%W,cy=p/W; n++; int[] nx={cx+1,cx-1,cx,cx}; int[] ny={cy,cy,cy+1,cy-1};
        for(int k=0;k<4;k++){int a=nx[k],b=ny[k]; if(a<0||b<0||a>=W||b>=H||!obj[a,b]||lab[a,b]!=0) continue; lab[a,b]=id; q.Enqueue(b*W+a);} } sizes.Add(n); }
    var m=new float[W,H]; for(int y=0;y<H;y++)for(int x=0;x<W;x++) if(obj[x,y]&&sizes[lab[x,y]]>3000) m[x,y]=1f;
    if(feather<1) return m; var t=new float[W,H]; int r=feather;
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){float s=0;int n=0;for(int k=-r;k<=r;k++){int xx=x+k;if(xx<0||xx>=W)continue;s+=m[xx,y];n++;} t[x,y]=s/n;}
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){float s=0;int n=0;for(int k=-r;k<=r;k++){int yy=y+k;if(yy<0||yy>=H)continue;s+=t[x,yy];n++;} m[x,y]=s/n;}
    return m; }  public static float[,] UnionShrunk(float[,] m, float[,] poly, int shrink){ int W=m.GetLength(0),H=m.GetLength(1); var b=new bool[W,H];
    for(int y=0;y<H;y++)for(int x=0;x<W;x++) b[x,y]=poly[x,y]>0.5f; b=Grow(b,shrink,false); var r=(float[,])m.Clone();
    for(int y=0;y<H;y++)for(int x=0;x<W;x++) if(b[x,y] && x>=540 && y<=480) r[x,y]=1f; return r; }
  public static Bitmap ToBitmap(float[,] R,float[,] G,float[,] B){ int W=R.GetLength(0),H=R.GetLength(1); var b=new Bitmap(W,H,PixelFormat.Format32bppArgb);
    var d=b.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,PixelFormat.Format32bppArgb); byte[] px=new byte[d.Stride*H];
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){int i=y*d.Stride+x*4; px[i]=(byte)Math.Max(0,Math.Min(255,B[x,y])); px[i+1]=(byte)Math.Max(0,Math.Min(255,G[x,y])); px[i+2]=(byte)Math.Max(0,Math.Min(255,R[x,y])); px[i+3]=255;}
    Marshal.Copy(px,0,d.Scan0,px.Length); b.UnlockBits(d); return b; }
}
"@
function P($x,$y){ [System.Drawing.PointF]::new($x,$y) }
$src = New-Object System.Drawing.Bitmap $In
$W = $src.Width; $H = $src.Height
$G=$null; $B=$null; $R = [Enlarge8]::ReadRGB($src, [ref]$G, [ref]$B); $src.Dispose()

# Контур: стакан + маленькая кость в нём + большая кость
$group = [System.Drawing.PointF[]]@((P 265 205),(P 330 185),(P 400 188),(P 470 210),(P 545 250),(P 600 300),(P 640 360),(P 662 420),(P 668 470),
  (P 700 466),(P 800 463),(P 862 478),(P 897 520),(P 912 600),(P 907 700),(P 887 777),(P 842 827),(P 760 852),(P 640 850),(P 568 822),(P 533 772),
  (P 500 727),(P 430 747),(P 350 744),(P 268 717),(P 198 667),(P 157 600),(P 137 520),(P 142 440),(P 167 365),(P 208 290))
# Верхняя правая кость
$die = [System.Drawing.PointF[]]@((P 622 240),(P 655 178),(P 700 157),(P 790 162),(P 828 198),(P 838 250),(P 818 312),(P 782 348),(P 690 353),(P 643 322),(P 622 282))

$rg = [Enlarge8]::Mask($W,$H,$group,16,0); $rd = [Enlarge8]::Mask($W,$H,$die,16,0)
$mg = [Enlarge8]::Refine($R,$G,$B,$rg,$Thr,5,1); $md = [Enlarge8]::Mask($W,$H,$die,1,1); $mg = [Enlarge8]::UnionShrunk($mg, [Enlarge8]::Mask($W,$H,$group,0,0), 4)
$hg = $mg; $hd = $md

$oR=$R.Clone(); $oG=$G.Clone(); $oB=$B.Clone(); $cover = New-Object 'float[,]' $W,$H
# кость: центр (730,255) -> (762,228); группа: центр (525,517) -> (512,515)
[Enlarge8]::Layer($R,$G,$B,$mg,$oR,$oG,$oB,$cover,525,517,512,515,$K)
[Enlarge8]::Layer($R,$G,$B,$md,$oR,$oG,$oB,$cover,730,255,730,250,$K)

# Остатки старых предметов, не закрытые новыми, — заполнить фоном и наложить слои заново
$hole = New-Object 'bool[,]' $W,$H; $n=0
for($y=0;$y -lt $H;$y++){ for($x=0;$x -lt $W;$x++){ if(($hg[$x,$y] -gt 0.01 -or $hd[$x,$y] -gt 0.01) -and $cover[$x,$y] -lt 0.98){ $hole[$x,$y]=$true; $n++ } } }
"holes: $n px"
if ($n -gt 0) {
  $bR=$R.Clone(); $bG=$G.Clone(); $bB=$B.Clone()
  [Enlarge8]::Inpaint($bR,$bG,$bB,$hole)
  $oR=$bR.Clone(); $oG=$bG.Clone(); $oB=$bB.Clone(); $cover = New-Object 'float[,]' $W,$H
  [Enlarge8]::Layer($R,$G,$B,$mg,$oR,$oG,$oB,$cover,525,517,512,515,$K)
  [Enlarge8]::Layer($R,$G,$B,$md,$oR,$oG,$oB,$cover,730,255,730,250,$K)
}
$res = [Enlarge8]::ToBitmap($oR,$oG,$oB); $res.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $res.Dispose()
if ($MaskOut) { $hv = New-Object 'float[,]' $W,$H; for($y=0;$y -lt $H;$y++){ for($x=0;$x -lt $W;$x++){ if($hole[$x,$y]){ $hv[$x,$y]=255 } } }; $mb=[Enlarge8]::ToBitmap($hv,$hv,$hv); $mb.Save($MaskOut); $mb.Dispose() }
if ($CutOut) { $cv = New-Object 'float[,]' $W,$H; for($y=0;$y -lt $H;$y++){ for($x=0;$x -lt $W;$x++){ $a1=$mg[$x,$y]; $a2=$md[$x,$y]; if($a2 -gt $a1){$a1=$a2}; $cv[$x,$y]=255*$a1 } }; $cb=[Enlarge8]::ToBitmap($cv,$cv,$cv); $cb.Save($CutOut); $cb.Dispose() }
"done"







