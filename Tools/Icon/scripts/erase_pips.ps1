param([string]$In, [string]$Out)
# Стирает точки на костях: заливка тёмного пятна от центра, расширение, заполнение диффузией от краёв
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Collections.Generic;
public static class PipEraser {
  public static void Erase(Bitmap bmp, int cx, int cy, int lumMax, int grow, int box) {
    int W = bmp.Width, H = bmp.Height;
    int x0 = Math.Max(0, cx-box), y0 = Math.Max(0, cy-box), x1 = Math.Min(W-1, cx+box), y1 = Math.Min(H-1, cy+box);
    int bw = x1-x0+1, bh = y1-y0+1;
    double[,] r = new double[bw,bh], g = new double[bw,bh], b = new double[bw,bh]; bool[,] dark = new bool[bw,bh];
    for (int y=0;y<bh;y++) for (int x=0;x<bw;x++) { Color c = bmp.GetPixel(x0+x,y0+y); r[x,y]=c.R; g[x,y]=c.G; b[x,y]=c.B; dark[x,y] = (0.3*c.R+0.59*c.G+0.11*c.B) < lumMax; }
    // flood fill from the darkest point near the center
    int sx = cx-x0, sy = cy-y0; double best = 1e9;
    for (int dy=-6;dy<=6;dy++) for (int dx=-6;dx<=6;dx++) { int x=cx-x0+dx, y=cy-y0+dy; if (x<0||y<0||x>=bw||y>=bh) continue; double l=0.3*r[x,y]+0.59*g[x,y]+0.11*b[x,y]; if (l<best){best=l;sx=x;sy=y;} }
    bool[,] m = new bool[bw,bh]; var q = new Queue<int>(); q.Enqueue(sy*bw+sx); m[sx,sy]=true; int count=0;
    while (q.Count>0) { int p=q.Dequeue(); int x=p%bw, y=p/bw; count++;
      int[] nx={x+1,x-1,x,x}; int[] ny={y,y,y+1,y-1};
      for (int k=0;k<4;k++){ int a=nx[k], c2=ny[k]; if (a<0||c2<0||a>=bw||c2>=bh||m[a,c2]||!dark[a,c2]) continue; m[a,c2]=true; q.Enqueue(c2*bw+a);} }
    for (int it=0; it<grow; it++) { bool[,] m2=(bool[,])m.Clone();
      for (int y=1;y<bh-1;y++) for (int x=1;x<bw-1;x++) if (!m[x,y] && (m[x+1,y]||m[x-1,y]||m[x,y+1]||m[x,y-1])) m2[x,y]=true; m=m2; }
    // init masked with mean of boundary, then Laplace relaxation
    for (int iter=0; iter<1500; iter++)
      for (int y=1;y<bh-1;y++) for (int x=1;x<bw-1;x++) if (m[x,y]) {
        r[x,y]=(r[x+1,y]+r[x-1,y]+r[x,y+1]+r[x,y-1])/4; g[x,y]=(g[x+1,y]+g[x-1,y]+g[x,y+1]+g[x,y-1])/4; b[x,y]=(b[x+1,y]+b[x-1,y]+b[x,y+1]+b[x,y-1])/4; }
    for (int y=0;y<bh;y++) for (int x=0;x<bw;x++) if (m[x,y]) bmp.SetPixel(x0+x,y0+y,Color.FromArgb((int)r[x,y],(int)g[x,y],(int)b[x,y]));
    Console.WriteLine("pip at "+cx+","+cy+": "+count+" px");
  }
}
"@
$img = [System.Drawing.Image]::FromFile($In)
$bmp = New-Object System.Drawing.Bitmap $img
$img.Dispose()
# x, y, порог яркости, расширение, полуразмер области
$pips = @(
  @(538,635,120,4,45), @(625,708,120,4,45),                                              # большая: бок 5 -> 3
  @(703,798,120,4,45), @(838,815,120,4,45), @(630,850,120,4,45), @(763,868,120,4,45),    # большая: низ 5 -> 1
  @(683,240,120,3,30),                                                                   # верхняя правая: бок 3 -> 2
  @(438,400,120,3,22), @(480,415,120,3,22)                                               # маленькая: бок 4 -> 2
)
foreach ($p in $pips) { [PipEraser]::Erase($bmp, $p[0], $p[1], $p[2], $p[3], $p[4]) }
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()


