using System;
using System.Collections.Generic;
using System.Windows;

partial class Bar {
 int iconPixels;
 internal int CurrentIconPixels {get{return iconPixels;}}
 Rect startButton=Rect.Empty;

 internal static int IconPixels(int native,int total){
  // The extension is decorative. Reserve the native indicator lane and gutters.
  // Keep the original centers. Use only one third of the extra height
  // so a 44 px button still has at least 12 px between adjacent glyphs.
  return total<=native?0:Math.Min(native/2+(total-native+1)/3,native*2/3);
 }
 internal void AdaptIcons(int pixels){
  if(iconPixels==pixels)return;
  iconPixels=pixels;revision++;next=DateTime.MinValue;
 }

 // Moving frames arrive ahead of UI Automation. Locate the visible glyphs
 // by their column runs rather than magnifying stale button rectangles.
 static List<Rect> MovingCells(byte[] p,int w,int h,Rect area,List<Rect> slots){
  var cells=new List<Rect>();
  bool horizontal=w>h;
  int depth=Math.Min(w,h),length=Math.Max(w,h),step=horizontal?1:w,cross=horizontal?w:1;
  int lo=Math.Max(0,(int)(horizontal?area.Left:area.Top)),hi=Math.Min(length,(int)(horizontal?area.Right:area.Bottom));
  int first=-1,last=0;
  for(int x=lo;x<=hi;x++){
   bool ink=false;
   if(x<hi)for(int y=depth/4;y<depth*3/4;y++){
    if(p[(x*step+y*cross)*4+3]>80){ink=true;break;}
   }
   if(ink){if(first<0)first=x;last=x;}
   if(first<0||x<hi&&x-last<=depth/9)continue;
   int width=last-first+1;
   if(width>=depth/5&&width<=depth*.72){
    double center=(first+last+1)*.5;
    foreach(var s in slots){
     double prior=horizontal?s.Left+s.Width/2:s.Top+s.Height/2;
     if(Math.Abs(prior-center)<=2){center=prior;break;}
    }
    int half=(int)(depth*.45);
    cells.Add(horizontal?new Rect(center-half,0,half*2,h):new Rect(0,center-half,w,half*2));
   }
   first=-1;
  }
  return cells;
 }

 // Slightly favor the closest sample to keep small glyph strokes crisp.
 static int Weight(double fraction){
  return (int)Math.Round(128*fraction*(.45+.55*fraction*(3-2*fraction)));
 }
 // Operate on the separated glyphs before they enter the normal drag cache.
 // Interpolate premultiplied samples to avoid dark fringes on bright themes.
 internal static void Enlarge(byte[] pixels,int w,int h,List<Rect> cells,int requested){
  bool horizontal=w>h;
  int depth=Math.Min(w,h),step=horizontal?1:w,cross=horizontal?w:1;
  int source=depth/2,top=(depth-source)/2;
  if(requested<=source||source<8)return;
  var tile=new byte[source*source*4];
  foreach(var cell in cells){
   int span=(int)Math.Round(horizontal?cell.Width:cell.Height);
   if(span>depth*1.4||span<source+4)continue;
   int size=Math.Min(Math.Min(requested,span-Math.Max(4,span/4)),depth*3/4);
   if(size<=source)continue;
   int center=(int)Math.Round(horizontal?cell.Left+cell.Width/2:cell.Top+cell.Height/2);
   int begin=center-size/2;
   if(begin<0||begin+size>Math.Max(w,h))continue;
   int offset=(depth-size)/2;
   int start=(center-source/2)*step+top*cross;
   for(int y=0;y<source;y++)for(int x=0;x<source;x++){
    int i=(start+y*cross+x*step)*4,j=(y*source+x)*4;
    for(int c=0;c<4;c++)tile[j+c]=pixels[i+c];
   }
   for(int y=0;y<size;y++){
    double v=Math.Max(0,(y+.5)*source/size-.5);
    int y0=(int)v,y1=Math.Min(source-1,y0+1);
    int fy=Weight(v-y0);
    for(int x=0;x<size;x++){
     double u=Math.Max(0,(x+.5)*source/size-.5);
     int x0=(int)u,x1=Math.Min(source-1,x0+1),fx=Weight(u-x0);
     int a=(y0*source+x0)*4,b=(y0*source+x1)*4,c=(y1*source+x0)*4,d=(y1*source+x1)*4;
     int wa=(128-fx)*(128-fy)*tile[a+3],wb=fx*(128-fy)*tile[b+3];
     int wc=(128-fx)*fy*tile[c+3],wd=fx*fy*tile[d+3];
     int alpha=wa+wb+wc+wd;
     int output=((x+begin)*step+(y+offset)*cross)*4;
     pixels[output+3]=(byte)((alpha+8192)>>14);
     if(alpha==0)continue;
     for(int k=0;k<3;k++)pixels[output+k]=(byte)((wa*tile[a+k]+wb*tile[b+k]+wc*tile[c+k]+wd*tile[d+k]+alpha/2)/alpha);
    }
   }
  }
 }
}
