using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static partial class Art {
 static Brush B(string c){return (Brush)new BrushConverter().ConvertFromString(c);}
 static LinearGradientBrush Grad(string a,string b,double angle){
  return new LinearGradientBrush(((SolidColorBrush)B(a)).Color,((SolidColorBrush)B(b)).Color,angle);
 }
 public static RenderTargetBitmap Draw(int w,int h,Action<DrawingContext> paint){
  var v=new DrawingVisual();
  using(var g=v.RenderOpen())paint(g);
  var map=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
  map.Render(v);map.Freeze();return map;
 }
 public static BitmapSource Waves(){
  return Draw(384,96,g=>{
   g.DrawRectangle(B("#122949"),null,new Rect(0,0,384,96));
   for(int j=0;j<6;j++)for(int i=-1;i<5;i++){
    var p=new Point(i*96+(j%2)*48,j*24);
    var ink=B(j%3==0?"#DCC99A":"#8FD3DD");
    g.DrawEllipse(Grad(j%2==0?"#19577A":"#237593","#0D2146",90),new Pen(ink,2),p,48,48);
    for(int r=7;r<48;r+=7)g.DrawEllipse(null,new Pen(ink,2),p,r,r);
   }
  });
 }
 public static BitmapSource Circuit(){
  return Draw(768,96,g=>{
   g.DrawRectangle(Grad("#11263D","#0B1126",90),null,new Rect(0,0,768,96));
   for(int x=4;x<768;x+=12)for(int y=4;y<96;y+=12)g.DrawEllipse(B("#345074"),null,new Point(x,y),1,1);
   var rng=new Random(31);
   for(int j=0;j<2;j++){
    if(j==1)g.PushTransform(new RotateTransform(180,384,48));
    for(int k=0;k<2;k++)for(int i=0;i<4;i++){
     double x=k*384+6+i*16,y=8+i*10;
     var a=new Point(x,y+22);var b=new Point(x+22,y);
     var c=new Point(x+205+rng.Next(64),y);var d=new Point(c.X+28,y+28);
     var ink=B(i==1?"#53EDFF":i==3?"#AB93FF":"#386099");
     var pen=new Pen(ink,2);
     g.DrawLine(pen,a,b);g.DrawLine(pen,b,c);g.DrawLine(pen,c,d);
     g.DrawEllipse(B("#0E1731"),pen,a,4,4);
     g.DrawEllipse(ink,null,d,3,3);
     g.DrawEllipse(B("#2549CAFF"),null,d,9,9);
    }
    if(j==1)g.Pop();
   }
  });
 }
 // Rasterize the vector scene at Cinema resolution before any fitting or effects.
 static BitmapSource Landscape(int scale,Action<DrawingContext> paint){
  return Draw(2560*scale,48*scale,g=>{
   g.PushTransform(new ScaleTransform(scale,scale));
   paint(g);g.Pop();
  });
 }
 public static BitmapSource Aurora(int scale=2){
  return Landscape(scale,g=>{
   var sky=Grad("#202053","#262050",0);
   sky.GradientStops.Add(new GradientStop(Colors.Teal,.2));
   sky.GradientStops.Add(new GradientStop(Color.FromRgb(65,43,148),.50));
   sky.GradientStops.Add(new GradientStop(Color.FromRgb(158,58,132),.78));
   g.DrawRectangle(sky,null,new Rect(0,0,2560,48));
   for(int j=0;j<24;j++){
    var path=new StreamGeometry();
    using(var p=path.Open()){
     for(int x=0;x<=2560;x+=4){
      double y=24+16*Math.Sin(x*.013+j*.057)+8*Math.Cos(x*.029)+j-12;
      if(x==0)p.BeginFigure(new Point(x,y),false,false);else p.LineTo(new Point(x,y),true,false);
     }
    }
    g.DrawGeometry(null,new Pen(B(j%7==0?"#859FF6FF":"#279FF6FF"),1),path);
   }
   var rand=new Random(12);
   for(int i=0;i<380;i++){double r=rand.NextDouble();g.DrawEllipse(Brushes.White,null,new Point(rand.Next(2560),rand.Next(48)),r,r);}
  });
 }
 public static BitmapSource Mountains(int scale=2){
  return Landscape(scale,g=>{
   g.DrawRectangle(Grad("#A35572","#FFBD83",90),null,new Rect(0,0,2560,48));
   for(int x=120;x<2560;x+=670)g.DrawEllipse(B("#FFE2AA"),null,new Point(x,21),15,15);
   for(int j=0;j<3;j++){
    var path=new StreamGeometry();
    using(var p=path.Open()){
     p.BeginFigure(new Point(0,48),true,true);
     for(int x=0;x<=2560;x+=2){
      double y=17+10*j+9*Math.Sin(x*.024+3*j)+4*Math.Cos(x*.063+j)+1.4*Math.Sin(x*.29);
      p.LineTo(new Point(x,y),true,false);
     }
     p.LineTo(new Point(2560,48),true,false);
    }
    g.DrawGeometry(B(new[]{"#905168","#4E3759","#201D3D"}[j]),null,path);
   }
  });
 }
 public static BitmapSource Load(string file){
  using(var f=File.OpenRead(file)){
   var dec=BitmapDecoder.Create(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
   var frame=dec.Frames[0];
   if(frame.PixelWidth>16384||frame.PixelHeight>16384||(long)frame.PixelWidth*frame.PixelHeight>40000000)
    throw new IOException("Use uma imagem de até 40 megapixels e 16.384 px por lado.");
   var copy=new CachedBitmap(frame,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
   copy.Freeze();return copy;
  }
 }
 static void PanoramaBand(DrawingContext g,BitmapSource src,int w,int h,double tw,double th,double x,double top){
    // Keep both outer edges at the same scale. Blend away the excess in the middle.
    double excess=tw-w;
    double left=Math.Round(excess*Math.Max(0,2*x-1));
    double right=Math.Round(excess*Math.Min(1,2*x));
    g.DrawImage(src,new Rect(-left,top,tw,th));
    if(right>left){
     double half=Math.Min(w*.14,Math.Max(32,h*2));
     var fade=new LinearGradientBrush(Colors.Transparent,Colors.White,new Point(w*.5-half,0),new Point(w*.5+half,0)){MappingMode=BrushMappingMode.Absolute};
     g.PushOpacityMask(fade);
     g.DrawImage(src,new Rect(-right,top,tw,th));
     g.Pop();
    }
 }
 public static BitmapSource Render(BitmapSource src,int w,int h,int mode,double zoom,double x,double y,double alpha){
  return Draw(w,h,g=>{
   g.PushOpacity(alpha);
   double scale=(mode==0||mode==3||mode==4?h/(double)src.PixelHeight:Math.Max(w/(double)src.PixelWidth,h/(double)src.PixelHeight))*zoom;
   double tw=Math.Max(1,Math.Round(src.PixelWidth*scale)),th=Math.Max(1,Math.Round(src.PixelHeight*scale));
   if(mode==5){
    // A tall, narrow taskbar should still show at least half of the panorama at 1x.
    double fit=Math.Min(scale,2d*w/src.PixelWidth*zoom);
    int band=Math.Max(1,(int)Math.Round(src.PixelHeight*fit));
    if(band>=h){
     PanoramaBand(g,src,w,h,tw,th,x,Math.Round((h-th)*y));
    }else{
     int offset=(int)Math.Round((h-band)*y);
     var scene=Draw(w,band,d=>PanoramaBand(d,src,w,band,Math.Round(src.PixelWidth*fit),band,x,0));
     // Extend the quiet edge rows, keeping the subject at its original aspect ratio.
     var soft=Composition.Blur(scene,Math.Min(2.3,(h-band)*.14));
     // Reflect the actual edge into the padding so its colors meet without a seam.
     var fill=new ImageBrush(soft){Stretch=Stretch.Fill,TileMode=TileMode.FlipY,
      ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,offset,w,band)};
     g.DrawRectangle(fill,null,new Rect(0,0,w,h));
     double feather=Math.Min(.14,(h-band)/(double)band);
     var mask=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(0,1)};
     mask.GradientStops.Add(new GradientStop(offset==0?Colors.White:Colors.Transparent,0));
     mask.GradientStops.Add(new GradientStop(Colors.White,feather));
     mask.GradientStops.Add(new GradientStop(Colors.White,1-feather));
     mask.GradientStops.Add(new GradientStop(offset+band==h?Colors.White:Colors.Transparent,1));
     g.PushOpacityMask(mask);
     g.DrawImage(scene,new Rect(0,offset,w,band));g.Pop();
    }
   }else if(mode==4){
    double len=Math.Min(tw,Math.Floor(w*.40));
    if(len>0){
     var end=new Rect(0,Math.Round((h-th)*y),len,th);
     var fade=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(1,0)};
     for(int i=0;i<=16;i++){
      double t=i/16d;
      byte opacity=(byte)Math.Round(255*(1-t*t*(3-2*t)));
      fade.GradientStops.Add(new GradientStop(Color.FromArgb(opacity,255,255,255),.42+.58*t));
     }
     for(int side=0;side<2;side++){
      bool mirror=side==1&&tw<=len;
      if(side==1)g.PushTransform(new ScaleTransform(-1,1,w*.5,0));
      if(len>=4)g.PushOpacityMask(fade);
      if(side==1&&!mirror)g.PushTransform(new ScaleTransform(-1,1,len*.5,0));
      double fraction=len/tw;
      var slice=new ImageBrush(src){Stretch=Stretch.Fill,
       Viewbox=new Rect(side==1?1-fraction:0,0,fraction,1)};
      g.DrawRectangle(slice,null,end);
      if(side==1&&!mirror)g.Pop();
      if(len>=4)g.Pop();
      if(side==1)g.Pop();
     }
    }
   }else if((mode==0||mode==3)&&tw>=w){
    // A single tile covers the strip. Pan only across the surplus.
    g.DrawImage(src,new Rect(Math.Round((w-tw)*x),Math.Round((h-th)*y),tw,th));
   }else if(mode==0||mode==3){
    var pattern=new ImageBrush(src){Stretch=Stretch.Fill,TileMode=mode==3?TileMode.FlipX:TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,
     Viewport=new Rect(-Math.Round(tw*x),Math.Round((h-th)*y),tw,th)};
    g.DrawRectangle(pattern,null,new Rect(0,0,w,h));
   }else g.DrawImage(src,mode==1?new Rect(Math.Round((w-tw)*x),Math.Round((h-th)*y),tw,th):new Rect(0,0,w,h));
   g.Pop();
  });
 }
 public static BitmapSource Orient(BitmapSource src,int edge){
  if(edge<2)return src;
  var rotated=new TransformedBitmap(src,new RotateTransform(edge==2?90:270));
  rotated.Freeze();return rotated;
 }
 public static void Save(BitmapSource src,string path){
  var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(src));
  using(var f=File.Create(path))png.Save(f);
 }
}
