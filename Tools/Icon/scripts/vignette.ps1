param([string]$In, [string]$Ref, [string]$Out, [double]$Start = 0.48, [double]$End = 0.74, [double]$Strength = 0.9)
# Затемняет края к цвету тёмных углов исходной картинки (по яркости: тёмное остаётся, светлое тянется к бордовому)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class Vignette {
  public static int[] CornerColor(Bitmap b) {
    long r=0,g=0,bl=0,n=0; int s=60;
    int[,] corners = {{0,0},{b.Width-s,0},{0,b.Height-s},{b.Width-s,b.Height-s}};
    for (int k=0;k<4;k++) for (int y=0;y<s;y++) for (int x=0;x<s;x++) { Color c=b.GetPixel(corners[k,0]+x,corners[k,1]+y); double l=0.3*c.R+0.59*c.G+0.11*c.B; if (l<70){ r+=c.R; g+=c.G; bl+=c.B; n++; } }
    if (n==0) return new int[]{50,6,10};
    return new int[]{(int)(r/n),(int)(g/n),(int)(bl/n)};
  }
  public static void Apply(Bitmap b, int[] dark, double start, double end, double strength) {
    int W=b.Width, H=b.Height; var rect=new Rectangle(0,0,W,H);
    var data=b.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
    byte[] px=new byte[data.Stride*H]; Marshal.Copy(data.Scan0,px,0,px.Length);
    for (int y=0;y<H;y++) for (int x=0;x<W;x++) {
      double dx=(x+0.5)/W-0.5, dy=(y+0.5)/H-0.5; double d=Math.Sqrt(dx*dx+dy*dy);
      double t=(d-start)/(end-start); if (t<=0) continue; if (t>1) t=1; t=t*t*(3-2*t)*strength;
      int i=y*data.Stride+x*4;
      px[i]  =(byte)(px[i]  *(1-t)+dark[2]*t);
      px[i+1]=(byte)(px[i+1]*(1-t)+dark[1]*t);
      px[i+2]=(byte)(px[i+2]*(1-t)+dark[0]*t);
    }
    Marshal.Copy(px,0,data.Scan0,px.Length); b.UnlockBits(data);
  }
}
"@
$refImg = New-Object System.Drawing.Bitmap $Ref
$dark = [Vignette]::CornerColor($refImg); $refImg.Dispose()
"corner color: $($dark -join ',')"
$img = [System.Drawing.Image]::FromFile($In); $bmp = New-Object System.Drawing.Bitmap $img; $img.Dispose()
[Vignette]::Apply($bmp, $dark, $Start, $End, $Strength)
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
