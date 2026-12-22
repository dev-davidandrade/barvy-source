using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using System.Runtime.InteropServices;
using System.Text;

sealed class IconStyle {
 public int Shape=2,Ink=1,AlertInk=0,HoverInk=0;
 public double Light=.6,Size=3;
 public Color Custom=Colors.Cyan,Alert=Colors.Orange;
 public IconStyle Copy(){return (IconStyle)MemberwiseClone();}
 public XElement Save(){
  return new XElement("icons",new XAttribute("shape",Shape),new XAttribute("ink",Ink),
   new XAttribute("alertInk",AlertInk),new XAttribute("hoverInk",HoverInk),
   new XAttribute("light",Light),new XAttribute("size",Size),new XAttribute("custom",Custom),new XAttribute("alert",Alert));
 }
 public static IconStyle Load(XElement x){
  var s=new IconStyle();if(x==null)return s;
  try{
   s.Shape=(int)x.Attribute("shape");s.Ink=(int)x.Attribute("ink");s.AlertInk=(int)x.Attribute("alertInk");s.HoverInk=(int)x.Attribute("hoverInk");
   s.Light=(double)x.Attribute("light");s.Size=(double)x.Attribute("size");
   s.Custom=(Color)ColorConverter.ConvertFromString((string)x.Attribute("custom"));
   s.Alert=(Color)ColorConverter.ConvertFromString((string)x.Attribute("alert"));
   if(s.Shape>=0&&s.Shape<=4&&s.Ink>=0&&s.Ink<=2&&s.AlertInk>=0&&s.AlertInk<=2&&s.HoverInk>=0&&s.HoverInk<=2&&s.Light>=0&&s.Light<=1&&s.Size>=1&&s.Size<=6)return s;
  }catch(Exception){}
  return new IconStyle();
 }
 // Prefer a recurring saturated hue over broad areas of paper or dark sky.
 public static Color Accent(BitmapSource src){
  var map=Art.Draw(192,16,g=>g.DrawImage(src,new Rect(0,0,192,16)));
  var p=new byte[192*16*4];map.CopyPixels(p,768,0);
  var score=new double[24];var swatches=new Color[24];var peak=new int[24];int best=0;
  for(int i=0;i<p.Length;i+=4){
   if(p[i+3]<90)continue;
   int r=p[i+2],g=p[i+1],b=p[i],low=Math.Min(r,Math.Min(g,b)),high=Math.Max(r,Math.Max(g,b)),range=high-low;
   if(range<16)continue;
   int bin=(int)((System.Drawing.Color.FromArgb(r,g,b).GetHue()+7.5)/15)%24;
   score[bin]+=range*range;
   if(range>peak[bin]){
    peak[bin]=range;
    swatches[bin]=Color.FromRgb((byte)(38+(r-low)*217/range),(byte)(38+(g-low)*217/range),(byte)(38+(b-low)*217/range));
   }
   if(score[bin]>score[best])best=bin;
  }
  return score[best]>0?swatches[best]:Color.FromRgb(114,224,255);
 }
 static double Channel(byte c){double v=c/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}
 static double L(Color c){return .2126*Channel(c.R)+.7152*Channel(c.G)+.0722*Channel(c.B);}
 public static double Contrast(Color a,Color b){double x=L(a)+.05,y=L(b)+.05;return Math.Max(x,y)/Math.Min(x,y);}
 public static Color Resolve(int mode,Color accent,Color custom,Color bg){
  if(mode==2)return custom;
  if(mode==0||Contrast(accent,bg)>=3.5)return accent;
  int end=L(bg)>.18?0:255;
  for(int k=1;k<=20;k++){
   var c=Color.FromRgb((byte)(accent.R+(end-accent.R)*k/20),(byte)(accent.G+(end-accent.G)*k/20),(byte)(accent.B+(end-accent.B)*k/20));
   if(Contrast(c,bg)>=3.5)return c;
  }
  return end==0?Colors.Black:Colors.White;
 }
}

partial class Bar {
 IconStyle style=new IconStyle();
 Color accent;
 readonly Canvas lamps=new Canvas{IsHitTestVisible=false,ClipToBounds=true};
 readonly Dictionary<Rect,Grid> lampBySlot=new Dictionary<Rect,Grid>();
 internal int LampCount {get{return lampBySlot.Count;}}
 internal class Mark {public Rect Slot;public bool Wide;public double X,Y;}
 List<Mark> marks=new List<Mark>();
 HashSet<Rect> minimized=new HashSet<Rect>();
 Color Behind(double x,double y){
  var src=art.Source as BitmapSource;var bg=baseColor??Colors.Black;
  if(src==null||src.PixelWidth<10||src.PixelHeight<4)return bg;
  int left=Math.Max(0,Math.Min(src.PixelWidth-10,(int)x-5)),top=Math.Max(0,Math.Min(src.PixelHeight-4,(int)y-2));
  var p=new byte[160];src.CopyPixels(new Int32Rect(left,top,10,4),p,40,0);
  int r=0,g=0,b=0;
  for(int i=0;i<p.Length;i+=4){
   int a=255-p[i+3];r+=p[i+2]+bg.R*a/255;g+=p[i+1]+bg.G*a/255;b+=p[i]+bg.B*a/255;
  }
  return Color.FromRgb((byte)Math.Min(255,r/40),(byte)Math.Min(255,g/40),(byte)Math.Min(255,b/40));
 }
 // Read the center run at the outside edge. Never infer a running app from a pin alone.
 static void ExtractMark(byte[] pixels,int w,int h,Rect slot,List<Mark> list){
  int l=(int)Math.Round(slot.Left),t=(int)Math.Round(slot.Top),sw=(int)Math.Round(slot.Width),sh=(int)Math.Round(slot.Height);
  if(l<0||t<0||l+sw>w||t+sh>h||Math.Min(sw,sh)<18)return;
  bool vertical=h>w;int depth=vertical?sw:sh,span=vertical?sh:sw;
  int step=vertical?w:1,cross=vertical?1:w;
  int mid=span/2,start=t*w+l+mid*step;
  int found=0,first=-1,last=-1,best=0;
  for(int k=(int)Math.Ceiling(.79*depth);k<.94*depth;k++){
   int pos=start+k*cross;
   if(pixels[4*pos+3]<100)continue;
   int len=1;
   for(int dir=-1;dir<=1;dir+=2)
    for(int j=1;j<mid&&pixels[(pos+dir*j*step)*4+3]>=90;j++)len++;
   if(len<Math.Max(2,span*.05)||len>span*.58)continue;
   if(first<0)first=k;last=k;best=Math.Max(best,len);found++;
  }
  if(found==0||last-first>depth*.13)return;
  double center=(first+last+1)*.5;
  list.Add(new Mark{Slot=slot,Wide=best>span*.245,X=l+(vertical?center:mid),Y=t+(vertical?mid:center)});
  int extent=Math.Min(mid-1,(best+1)/2+2);
  for(int k=Math.Max(0,first-1);k<=Math.Min(depth-1,last+1);k++)
   for(int j=-extent;j<=extent;j++)pixels[(start+k*cross+j*step)*4+3]=0;
 }
 // During a layout animation UI Automation still reports the old button centers.
 // Locate the actual strokes in the live bitmap and reuse the normal mark decoder.
 static void MovingMarks(byte[] pixels,int w,int h,Rect area,List<Rect> tasks,List<Mark> list){
  bool vertical=h>w;
  int depth=Math.Min(w,h),span=Math.Max(w,h);
  int lo=Math.Max(0,(int)(vertical?area.Top:area.Left)),hi=Math.Min(span,(int)(vertical?area.Bottom:area.Right));
  int step=vertical?w:1,cross=vertical?1:w;
  foreach(var slot in tasks){
   int size=(int)Math.Round(vertical?slot.Height:slot.Width);
   int thick=(int)Math.Round(vertical?slot.Width:slot.Height);
   int origin=(int)Math.Round(vertical?slot.Left:slot.Top);
   if(size<18||thick<18||origin<0||origin+thick>depth)continue;
   for(int y=origin+(int)(thick*.86);y<origin+thick*.94;y++){
    int x=lo;
    while(x<hi){
     if(pixels[(y*cross+x*step)*4+3]<100){x++;continue;}
     int start=x++;
     while(x<hi&&pixels[(y*cross+x*step)*4+3]>=90)x++;
     if(x-start<2||x-start>size*.58)continue;
     int left=(start+x)/2-size/2;
     var box=vertical?new Rect(origin,left,thick,size):new Rect(left,origin,size,thick);
     int n=list.Count;
     ExtractMark(pixels,w,h,box,list);
     if(n==list.Count)continue;
     var m=list[n];
     foreach(var old in tasks)if(old.Contains(m.X,m.Y)){
      if(!list.Exists(a=>a!=m&&a.Slot==old))m.Slot=old;
      break;
     }
    }
   }
   break;
  }
 }
 void Lamps(List<Mark> current){
  marks=current;
  var keep=new HashSet<Rect>();
  if(!highContrast&&style.Shape!=4&&cutout!=null)foreach(var m in current){
   keep.Add(m.Slot);
   Grid holder;
   if(!lampBySlot.TryGetValue(m.Slot,out holder)){
    holder=new Grid{Width=40,Height=20};
    holder.Children.Add(new Border());holder.Children.Add(new Border());
    lamps.Children.Add(holder);lampBySlot[m.Slot]=holder;
   }
   Canvas.SetLeft(holder,m.X*density-20);Canvas.SetTop(holder,m.Y*density-10);
   bool vertical=last.H>last.W;
   var ink=IconStyle.Resolve(style.Ink,accent,style.Custom,Behind(m.X,m.Y));
   DrawLamp(holder,style,ink,vertical,m.Wide,minimized.Contains(m.Slot),alertSlots.Contains(m.Slot),!Moving);
  }
  foreach(var key in new List<Rect>(lampBySlot.Keys))if(!keep.Contains(key)){lamps.Children.Remove(lampBySlot[key]);lampBySlot.Remove(key);}
 }
 internal static void DrawLamp(Grid holder,IconStyle style,Color ink,bool vertical,bool wide,bool small,bool alarm,bool animate){
   bool dot=style.Shape==0||(!wide&&small);
   double thick=dot?Math.Max(4,style.Size):style.Size;
   double length=dot?thick+(wide?2:0):wide?19:9;
   var glow=(Border)holder.Children[0];var line=(Border)holder.Children[1];
   string key=ink.ToString()+"|"+length+"|"+thick+"|"+style.Shape+"|"+style.Light+vertical+alarm;
   if((string)holder.Tag==key)return;
   holder.Tag=key;
   glow.Width=vertical?16:length+16;glow.Height=vertical?length+16:16;
   glow.Background=new RadialGradientBrush(ink,Color.FromArgb(0,ink.R,ink.G,ink.B));
   double prior=glow.Opacity;
   glow.Opacity=style.Light*(style.Shape==3?1:wide?.78:.52);
   if(animate)glow.BeginAnimation(OpacityProperty,new DoubleAnimation(prior,glow.Opacity,TimeSpan.FromMilliseconds(160)){FillBehavior=FillBehavior.Stop});
   line.CornerRadius=new CornerRadius(style.Shape==1?0:thick/2);
   line.Background=new SolidColorBrush(ink);
   double previous=vertical?line.ActualHeight:line.ActualWidth;
   line.Width=vertical?thick:length;line.Height=vertical?length:thick;
   if(animate&&Math.Abs(previous-length)>.01)
    line.BeginAnimation(vertical?HeightProperty:WidthProperty,new DoubleAnimation(previous,length,TimeSpan.FromMilliseconds(140)){FillBehavior=FillBehavior.Stop});
   line.BeginAnimation(OpacityProperty,null);
   if(alarm&&animate)line.BeginAnimation(OpacityProperty,new DoubleAnimation(.42,1,TimeSpan.FromMilliseconds(680)){AutoReverse=true,RepeatBehavior=new RepeatBehavior(3),FillBehavior=FillBehavior.Stop});
 }
 List<Rect> alertSlots=new List<Rect>();
}