using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Build-time only. Match the four painted scenes at their quiet ends.
static class Panorama {
 const int W=5120,H=96;
 static void Blend(byte[] output, Bitmap input,int row,int start,int end,int overlap,int left=0,int right=2172){
  int w=(end-start)*2;
  using(var tile=new Bitmap(w,H,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(tile)){
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.PixelOffsetMode=PixelOffsetMode.Half;
    int y=row*181+4;
    g.DrawImage(input,new Rectangle(0,0,w,H),left+2,y,right-left-4,173,GraphicsUnit.Pixel);
   }
   var data=tile.LockBits(new Rectangle(0,0,w,H),ImageLockMode.ReadOnly,tile.PixelFormat);
   var p=new byte[w*H*4];Marshal.Copy(data.Scan0,p,0,p.Length);tile.UnlockBits(data);
   for(int x=0;x<w;x++){
    double t=overlap==0?1:Math.Min(1,x/(overlap*2d));t=t*t*(3-2*t);
    for(int y=0;y<H;y++){
     int i=(y*W+start*2+x)*4,j=(y*w+x)*4;
     for(int k=0;k<3;k++)output[i+k]=(byte)Math.Round(output[i+k]*(1-t)+p[j+k]*t);
     output[i+3]=255;
    }
   }
  }
 }
 static void Main(){
  foreach(string name in new[]{"space","tide","sakura","night","fire","koi","raijin","kyoto","hanabi","abismo","eclipse","nebula","vapor","carbon","obsidiana","ronin","origami"}){
   var pixels=new byte[W*H*4];
   using(var src=new Bitmap("Artes/"+name+".png")){
    if(src.Width!=2172||src.Height!=724)throw new Exception(name);
    if(name=="space"){
     Blend(pixels,src,0,0,640,0);
     Blend(pixels,src,1,524,1350,116);
     Blend(pixels,src,2,1200,2050,150);
     Blend(pixels,src,3,1910,2470,140);
     Blend(pixels,src,0,2390,2560,80,1510,2150);
    }else if(name=="eclipse"){
     Blend(pixels,src,0,0,602,0);
     Blend(pixels,src,1,530,1320,72);
     Blend(pixels,src,2,1210,2000,110);
     Blend(pixels,src,3,1900,2560,100);
    }else{
     Blend(pixels,src,0,0,650,0);
     Blend(pixels,src,1,588,1330,62);
     Blend(pixels,src,2,1260,1980,70);
     Blend(pixels,src,3,1900,2560,80);
    }
   }
   using(var strip=new Bitmap(W,H,PixelFormat.Format32bppArgb)){
    var data=strip.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,strip.PixelFormat);
    Marshal.Copy(pixels,0,data.Scan0,pixels.Length);strip.UnlockBits(data);
    strip.Save("obj/art-"+name+".png",ImageFormat.Png);
   }
  }
 }
}
