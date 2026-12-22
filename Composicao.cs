using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Composition {
 // Sample once per image. Favor darker background pixels over bright detail.
 public static Color Palette(BitmapSource image){
  var small=Art.Draw(64,16,g=>g.DrawImage(image,new Rect(0,0,64,16)));
  byte[] pixels=new byte[4096];small.CopyPixels(pixels,256,0);
  double red=0,green=0,blue=0,sum=0;
  for(int i=0;i<pixels.Length;i+=4){
   double a=pixels[i+3]/255d;if(a<.2)continue;
   double lum=(.21*pixels[i+2]+.72*pixels[i+1]+.07*pixels[i])/(255*a);
   double weight=Math.Pow(1-Math.Min(lum,1),4)+.01;
   sum+=weight*a;red+=pixels[i+2]*weight;green+=pixels[i+1]*weight;blue+=pixels[i]*weight;
  }
  if(sum==0)return Color.FromRgb(20,25,35);
  double factor=Math.Min(.78/sum,84/Math.Max(1,Math.Max(red,Math.Max(green,blue))));
  return Color.FromRgb((byte)(red*factor),(byte)(green*factor),(byte)(blue*factor));
 }
 // Reserve a centered share of the long axis. A zero width preserves the original frame.
 internal static BitmapSource ReserveCenter(BitmapSource image,double share){
  if(share<=0)return image;
  int w=image.PixelWidth,h=image.PixelHeight;
  return Art.Draw(w,h,g=>{
   if(share>=1)return;
   var mask=new LinearGradientBrush{StartPoint=new Point(),EndPoint=w>=h?new Point(1,0):new Point(0,1)};
   double edge=(1-share)*.5,fade=Math.Min(edge,Math.Min(share*.5,1.6*Math.Min(w,h)/Math.Max(w,h)));
   for(int i=0;i<=16;i++){
    double t=i/16d,x=edge-fade*t;
    var color=Color.FromArgb((byte)Math.Round(255*t*t*(3-2*t)),255,255,255);
    mask.GradientStops.Add(new GradientStop(color,x));mask.GradientStops.Add(new GradientStop(color,1-x));
   }
   g.PushOpacityMask(mask);g.DrawImage(image,new Rect(0,0,w,h));g.Pop();
  });
 }
 public static readonly string[] Names={"Original","Sólido","Desfoque","Acrílico","Vidro","Fosco"};
 public static readonly string[] Details={
  "Usa o fundo escolhido sem efeitos adicionais.",
  "Mistura a cor escolhida com a textura ou com a barra.",
  "Suaviza os detalhes da textura. Ligue a textura para ver o efeito.",
  "Combina textura suavizada, cor e granulação fina.",
  "Combina a cor escolhida com um reflexo suave na borda interna.",
  "Difunde a textura e aplica um banho leve da cor escolhida."
 };
 // Sliding sums keep the cost independent of the chosen radius.
 static void Smooth(byte[] src,byte[] dst,int rows,int columns,int stride,int step,int radius){
  int length=2*radius+1;
  for(int row=0;row<rows;row++)for(int channel=0;channel<4;channel++){
   int start=row*stride+channel,sum=0;
   for(int k=-radius;k<=radius;k++)sum+=src[start+Math.Min(columns-1,Math.Max(k,0))*step];
   for(int j=0;j<columns;j++){
    dst[start+j*step]=(byte)(sum/length);
    sum+=src[start+Math.Min(columns-1,j+radius+1)*step]-src[start+Math.Max(0,j-radius)*step];
   }
  }
 }
 static void Filter(byte[] a,byte[] b,int w,int h,int radius){
  if(radius==0)return;
  for(int pass=0;pass<2;pass++){
   Smooth(a,b,h,w,w*4,4,radius);
   Smooth(b,a,w,h,4,w*4,radius);
  }
 }
 // Interpolate the two filtered frames, including the unchanged radius-zero frame.
 internal static BitmapSource Blur(BitmapSource source,double radius){
  int w=source.PixelWidth,h=source.PixelHeight;
  byte[] a=new byte[w*h*4],b=new byte[a.Length];
  source.CopyPixels(a,w*4,0);
  int lower=(int)Math.Floor(radius);
  int weight=(int)Math.Round(4096*(radius-lower));
  byte[] next=weight==0?null:(byte[])a.Clone();
  Filter(a,b,w,h,lower);
  if(next!=null){
   Filter(next,b,w,h,lower+1);
   for(int i=0;i<a.Length;i++)a[i]=(byte)((a[i]*(4096-weight)+next[i]*weight+2048)>>12);
  }
  return BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,a,w*4);
 }
 static Brush Tint(Color c,double alpha){c.A=(byte)Math.Round(alpha*255);return new SolidColorBrush(c);}
 static readonly BitmapSource noise=Art.Draw(48,48,d=>{
  var rng=new Random(278);
  for(int x=0;x<48;x++)for(int y=0;y<48;y++)
   d.DrawRectangle(rng.Next(2)==0?Brushes.White:Brushes.Black,null,new Rect(x,y,1,1));
 });
 public static BitmapSource Compose(BitmapSource art,int edge,int mode,Color color,double power,bool texture){
  int w=art.PixelWidth,h=art.PixelHeight;
  if(texture&&(mode==0||power==0))return art;
  var box=new Rect(0,0,w,h);
  return Art.Draw(w,h,g=>{
   if(texture){
    double strength=mode==2?10:mode==3?5:mode==5?8:0;
    double radius=strength*power*(.25+.75*power);
    g.DrawImage(radius<=0?art:Blur(art,radius),box);
   }
   if(power<=0)return;
   if(mode==1||mode==3||mode==5)
    g.DrawRectangle(Tint(color,power*(mode==1?1:mode==3?.46:.33)),null,box);
   if(mode==3){
    g.DrawRectangle(new ImageBrush(noise){Opacity=.085*power,TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,48,48)},null,box);
   }
   if(mode==4){
    g.DrawRectangle(Tint(color,power*.22),null,box);
    var gleam=new LinearGradientBrush(Colors.White,Color.FromArgb(0,255,255,255),new[]{90d,270,180,0}[edge]);
    gleam.GradientStops.Add(new GradientStop(Color.FromArgb(60,255,255,255),.35));
    gleam.Opacity=power*.26;
    g.DrawRectangle(gleam,null,box);
   }
  });
 }
}
