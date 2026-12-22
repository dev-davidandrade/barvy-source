using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Runtime.InteropServices;

partial class Bar : Window {
 [StructLayout(LayoutKind.Sequential)] public struct RectPx {
  public int x,y,right,bottom;
  public int W {get{return right-x;}} public int H {get{return bottom-y;}}
  public bool Valid {get{return Math.Max(W,H)<=16384&&Math.Min(W,H)>3&&Math.Min(W,H)<400&&H!=W;}}
  public int Edge(System.Drawing.Rectangle b){
   if(W>H)return Math.Abs(y-b.Top)<Math.Abs(bottom-b.Bottom)?1:0;
   return Math.Abs(x-b.Left)<Math.Abs(right-b.Right)?2:3;
  }
  public int Side {get{return Edge(System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(x+W/2,y+H/2)).Bounds);}}
 }
 [DllImport("user32.dll")] static extern IntPtr FindWindow(string name,string title);
 [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RectPx r);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint direction);
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
 public static void Dpi(){SetThreadDpiAwarenessContext(new IntPtr(-4));}
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,uint msg,IntPtr w,IntPtr l);
 // Explorer can create the secondary tray after the initial display event.
 // Replay the display notification only to a running TranslucentTB worker.
 internal static bool SecondaryTray(IntPtr window){
  if(window==IntPtr.Zero)return false;
  var name=new System.Text.StringBuilder(64);
  GetClassName(window,name,name.Capacity);
  return name.ToString()=="Shell_SecondaryTrayWnd";
 }
 internal static bool HasTransparencyProvider {get{return FindWindow("TTB_WorkerWindow",null)!=IntPtr.Zero;}}
 // Compare a short line of taskbar background, never store or export pixels.
 internal static bool CoveredLine(byte[] expected,byte[] visible){
  int matches=0,detail=0,flat=0;
  for(int i=0;i<visible.Length;i+=4){
   int error=0,variation=0,change=0;
   for(int c=0;c<3;c++){
    error+=Math.Abs(expected[i+c]-visible[i+c]);
    variation+=Math.Abs(expected[i+c]-expected[c]);
    change+=Math.Abs(visible[i+c]-visible[c]);
   }
   if(error<42)matches++;
   if(variation>45)detail++;
   if(change<34)flat++;
  }
  int n=visible.Length/4;
  return matches*4<n&&detail*5>n&&flat*5>=n*4;
 }
 internal bool BackgroundCovered(BitmapSource frame){
  if(!IsVisible||!BehindShell||Opacity<.95||frame==null||!InPlace||!backgroundOnly)return false;
  bool horizontal=last.W>last.H;
  int length=horizontal?last.W:last.H;
  int count=Math.Min(240,length/5);
  if(count<32)return false;
  int x=horizontal?length/12:last.W/2,y=horizontal?last.H/2:length/12;
  int w=horizontal?count:1,h=horizontal?1:count;
  if(GetAncestor(WindowFromPoint(new System.Drawing.Point(last.x+x+w/2,last.y+y+h/2)),2)!=lastShell)return false;
  var expected=new byte[count*4];var actual=new byte[count*4];
  frame.CopyPixels(new Int32Rect(x,y,w,h),expected,w*4,0);
  try{
   var fmt=System.Drawing.Imaging.PixelFormat.Format32bppRgb;
   using(var line=new System.Drawing.Bitmap(w,h,fmt)){
    using(var g=System.Drawing.Graphics.FromImage(line))g.CopyFromScreen(last.x+x,last.y+y,0,0,line.Size);
    var data=line.LockBits(new System.Drawing.Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadOnly,fmt);
    try{Marshal.Copy(data.Scan0,actual,0,actual.Length);}finally{line.UnlockBits(data);}
   }
  }catch(System.ComponentModel.Win32Exception){return false;}
  return CoveredLine(expected,actual);
 }
 internal static void NotifyTransparency(){
  var worker=FindWindow("TTB_WorkerWindow",null);
  if(worker==IntPtr.Zero)return;
  bool ready=false;
  var primary=Shell;
  foreach(var tray in Shells()){
   RectPx bounds;
   if(tray!=primary&&Measure(tray,out bounds)){ready=true;break;}
  }
  if(!ready)return;
  var screen=System.Windows.Forms.Screen.PrimaryScreen;
  if(screen==null)return;
  PostMessage(worker,0x007E,(IntPtr)screen.BitsPerPixel,(IntPtr)(screen.Bounds.Width|(screen.Bounds.Height<<16)));
 }
 public static IntPtr Shell {get{return FindWindow("Shell_TrayWnd",null);}}
 public static bool MeasureBar(out RectPx r){
  var h=Shell;
  return GetWindowRect(h,out r)&&IsWindowVisible(h)&&r.Valid;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr previous,string cls,string caption);
 public static IEnumerable<IntPtr> Shells(){
  var first=Shell;if(first!=IntPtr.Zero)yield return first;
  var h=IntPtr.Zero;
  while((h=FindWindowEx(IntPtr.Zero,h,"Shell_SecondaryTrayWnd",null))!=IntPtr.Zero)yield return h;
 }
 public static bool Measure(IntPtr h,out RectPx r){return GetWindowRect(h,out r)&&IsWindowVisible(h)&&r.Valid;}
 bool highContrast;
 GeometryGroup gaps;
 Color? baseColor;
 readonly Grid layers=new Grid();
 Brush cutout;
 readonly Border fringe=new Border{IsHitTestVisible=false};
 // Estimate coverage only at the outer contour. Interior shadows and dark
 // details stay native. The edge RGB is decontaminated before composition.
 static int Coverage(int channel,int bg){
  if(channel==bg)return 0;
  return channel>bg?(channel-bg)*255/(255-bg):(bg-channel)*255/bg;
 }
 static byte Unmix(int channel,int bg,int alpha){
  return (byte)Math.Max(0,Math.Min(255,bg+(channel-bg)*255/alpha));
 }
 static bool TouchesBase(byte[] source,int i,int w,int b,int g,int r,int distance){
  bool background=false,stronger=false;
  for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){
   int j=i+(dy*w+dx)*4;
   int delta=Math.Max(Math.Abs(source[j]-b),Math.Max(Math.Abs(source[j+1]-g),Math.Abs(source[j+2]-r)));
   if(delta<=12)background=true;
   if(delta>distance+8)stronger=true;
  }
  return background&&stronger;
 }
 // Explorer brightens the button before its position settles. Sample the
 // exposed edge in this frame, independently of the last accessibility bounds.
 static bool EdgeBackground(byte[] src,int i,int w,ref int b,ref int g,ref int r,int distance){
  int best=39,index=-1,peak=0;
  for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
   int j=i+(y*w+x)*4;
   if(j==i)continue;
   int db=src[j]-b,dg=src[j+1]-g,dr=src[j+2]-r;
   int delta=Math.Max(Math.Abs(db),Math.Max(Math.Abs(dg),Math.Abs(dr)));
   peak=Math.Max(peak,delta);
   if(delta>=best)continue;
   if(delta>12&&Math.Max(db,Math.Max(dg,dr))-Math.Min(db,Math.Min(dg,dr))>8)continue;
   best=delta;index=j;
  }
  if(index<0||distance<=best+8||peak<=distance+8)return false;
  b=src[index];g=src[index+1];r=src[index+2];
  return true;
 }
 internal bool HasCutout {get{return layers.OpacityMask!=null;}}
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
 // Sample only the taskbar. Keep the mask and composited button pixels in memory.
 internal static Brush ReadMask(IntPtr shell,RectPx r,bool icons=false,List<Rect> tasks=null,Action<Brush> edges=null,List<Rect> alerts=null,List<Mark> indicators=null,int pixels=0,Rect? startSlot=null,Dictionary<Rect,string> ids=null){
  var format=System.Drawing.Imaging.PixelFormat.Format32bppRgb;
  using(var frame=new System.Drawing.Bitmap(r.W,r.H,format)){
   using(var g=System.Drawing.Graphics.FromImage(frame)){
    var dc=g.GetHdc();
    try{if(!PrintWindow(shell,dc,2))return null;}
    finally{g.ReleaseHdc(dc);}
   }
   var data=frame.LockBits(new System.Drawing.Rectangle(0,0,r.W,r.H),System.Drawing.Imaging.ImageLockMode.ReadOnly,format);
   var bytes=new byte[r.W*r.H*4];
   try{Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}
   finally{frame.UnlockBits(data);}
   return Cutout(bytes,r.W,r.H,icons,tasks,edges,alerts,indicators,pixels,startSlot,ids);
  }
 }
 internal static Brush Cutout(byte[] p,int w,int h,bool icons=false,List<Rect> tasks=null,Action<Brush> edges=null,List<Rect> alerts=null,List<Mark> indicators=null,int pixels=0,Rect? startSlot=null,Dictionary<Rect,string> ids=null){
  var bins=new int[4096];
  int best=0,peak=0;
  for(int i=0;i<p.Length;i+=4){
   int key=(p[i]>>4)|(p[i+1]&240)|((p[i+2]&240)<<4);
   if(++bins[key]>peak){best=i;peak=bins[key];}
  }
  Rect group=Rect.Empty;
  if(tasks!=null)foreach(var task in tasks)group.Union(task);
  var contour=group;
  if(!contour.IsEmpty)contour.Inflate(w>h?h:0,w>h?0:w);
  var taskBounds=group;group=contour;
  int b=p[best],g=p[best+1],r=p[best+2],count=0;
  // A long one-pixel Explorer separator can survive outside the button group.
  // Treat it as background in both the static mask and the animation frame.
  int length=Math.Max(w,h),stride=w>=h?4:w*4;
  if(length>=128)for(int side=0;side<2;side++){
   int start=side*(w>=h?(h-1)*w*4:(w-1)*4),changed=0;
   for(int k=0,j=start;k<length;k++,j+=stride)
    if(Math.Abs(p[j]-b)>20||Math.Abs(p[j+1]-g)>20||Math.Abs(p[j+2]-r)>20)changed++;
   if(changed*2<=length)continue;
   for(int k=0,j=start;k<length;k++,j+=stride){
    p[j]=(byte)b;p[j+1]=(byte)g;p[j+2]=(byte)r;
   }
  }
  var source=!contour.IsEmpty&&(icons||edges!=null)?(byte[])p.Clone():null;
  var edgePixels=source!=null&&!icons?new byte[p.Length]:null;
  for(int i=0;i<p.Length;i+=4){
   int d=Math.Max(Math.Abs(p[i]-b),Math.Max(Math.Abs(p[i+1]-g),Math.Abs(p[i+2]-r)));
   // Explorer draws the button rim as a faint neutral shift in the background.
   if(d>20&&d<=60&&group.Contains(i/4%w,i/4/w)){
    int db=p[i]-b,dg=p[i+1]-g,dr=p[i+2]-r;
    int cross=w>h?i/4/w:i/4%w,span=Math.Min(w,h);
    bool edge=cross<span*.21||cross>=span*.79;
    if(Math.Max(db,Math.Max(dg,dr))-Math.Min(db,Math.Min(dg,dr))<=8&&(edge||d<=38))d=0;
   }
   if(d>=30)count++;
   if(source!=null&&d>20){
    int x=i/4%w,y=i/4/w,cross=w>h?y:x,span=Math.Min(w,h);
    int eb=b,eg=g,er=r;
    if(x>0&&y>0&&x<w-1&&y<h-1&&cross>span*.14&&cross<span*.86&&contour.Contains(x,y)&&EdgeBackground(source,i,w,ref eb,ref eg,ref er,d)){
     int a=Math.Max(Coverage(p[i],eb),Math.Max(Coverage(p[i+1],eg),Coverage(p[i+2],er)));
     if(a<248){
      var dst=icons?p:edgePixels;
      dst[i]=Unmix(p[i],eb,a);dst[i+1]=Unmix(p[i+1],eg,a);dst[i+2]=Unmix(p[i+2],er,a);dst[i+3]=(byte)a;
      if(icons)continue;
      d=0;
     }
    }
   }
   // Start is outside the application slots. Keep its pixels in the same
   // frame as the app icons instead of exposing Explorer through holes.
   if(edgePixels!=null&&d>20&&contour.Contains(i/4%w,i/4/w)&&!taskBounds.Contains(i/4%w,i/4/w)){
    edgePixels[i]=p[i];edgePixels[i+1]=p[i+1];edgePixels[i+2]=p[i+2];edgePixels[i+3]=255;
    d=0;
   }
   if(icons){p[i+3]=(byte)(d>20?255:0);continue;}
   p[i]=p[i+1]=p[i+2]=0;
   p[i+3]=(byte)(d<=20?255:d>=30?0:(30-d)*255/10);
  }
  if(count<32||count>w*h*.8)return null;
  if(source!=null&&alerts!=null)
   foreach(var slot in tasks)CompositeButton(source,p,edgePixels,w,h,slot,b,g,r,alerts);
  if(source!=null)PreserveDarkFill(source,icons?p:edgePixels,w,h,contour);
  if(icons&&indicators!=null&&!contour.IsEmpty)MovingMarks(p,w,h,contour,tasks,indicators);
  if(indicators!=null&&edgePixels!=null)foreach(var slot in tasks)ExtractMark(edgePixels,w,h,slot,indicators);
  if(source!=null&&(pixels>0||ids!=null&&ids.Count>0)){
   var cells=new List<Rect>(tasks);
   if(startSlot.HasValue&&!startSlot.Value.IsEmpty)cells.Add(startSlot.Value);
   if(icons)cells=MovingCells(p,w,h,contour,cells);
   Enlarge(icons?p:edgePixels,w,h,cells,pixels);
   if(ids!=null)AppIcons.Replace(icons?p:edgePixels,w,h,ids,alerts,pixels,icons?cells:null);
  }
  if(edgePixels!=null){
   var overlay=new ImageBrush(BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,edgePixels,w*4));
   overlay.Freeze();edges(overlay);
  }
  var brush=new ImageBrush(BitmapSource.Create(w,h,96,96,icons?PixelFormats.Bgra32:PixelFormats.Pbgra32,null,p,w*4));
  brush.Freeze();return brush;
 }
 // The rim threshold can erase dark gradients enclosed by a bright glyph.
 // Require a boundary in both axes, within one icon, even between UIA updates.
 static void PreserveDarkFill(byte[] src,byte[] dst,int w,int h,Rect area){
  int depth=Math.Min(w,h),max=(int)(depth*.62);
  int l=Math.Max(0,(int)area.Left),t=Math.Max(0,(int)area.Top);
  int right=Math.Min(w,(int)area.Right),bottom=Math.Min(h,(int)area.Bottom);
  if(w>h){t=Math.Max(t,depth/6);bottom=Math.Min(bottom,depth*4/5);}
  else{l=Math.Max(l,depth/6);right=Math.Min(right,depth*4/5);}
  if(l>=right||t>=bottom)return;
  int[] above=new int[right-l],below=new int[right-l];
  for(int x=l;x<right;x++){
   above[x-l]=bottom;below[x-l]=t;
   for(int y=t;y<bottom;y++){
    int i=(y*w+x)*4;
    if(dst[i+3]<110||Math.Max(src[i],Math.Max(src[i+1],src[i+2]))<70)continue;
    above[x-l]=Math.Min(above[x-l],y);below[x-l]=y;
   }
  }
  for(int y=t;y<bottom;y++){
   int start=-1;
   for(int x=l;x<right;x++){
    int i=(y*w+x)*4;
    if(dst[i+3]<110||Math.Max(src[i],Math.Max(src[i+1],src[i+2]))<70)continue;
    if(start>=0&&x-start<=max)for(int k=start+1;k<x;k++){
     if(y<=above[k-l]||y>=below[k-l]||below[k-l]-above[k-l]>max)continue;
     int j=(y*w+k)*4;
     if(dst[j+3]==255)continue;
     int peak=Math.Max(src[j],Math.Max(src[j+1],src[j+2]));
     if(peak>68||k<1||k>=w-1||y<1||y>=h-1)continue;
     // Compare against this button's gutter. Thin line art and empty holes
     // have no surrounding patch of dark ink, even with the hover tint.
     int gutter=(w>h?t*w+k:y*w+l)*4;
     int ink=0;bool centerInk=false;
     for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){
      int z=j+(dy*w+dx)*4;
      if(Math.Max(src[z],Math.Max(src[z+1],src[z+2]))>70)continue;
      int diff=Math.Max(Math.Abs(src[z]-src[gutter]),Math.Max(Math.Abs(src[z+1]-src[gutter+1]),Math.Abs(src[z+2]-src[gutter+2])));
      if(diff>3){ink++;if(z==j)centerInk=true;}
     }
     if(!centerInk||ink<5)continue;
     dst[j]=src[j];dst[j+1]=src[j+1];dst[j+2]=src[j+2];dst[j+3]=255;
    }
    start=x;
   }
  }
 }
 // Estimate the button fill from the two gutters, outside the icon and badge.
 static void CompositeButton(byte[] src,byte[] mask,byte[] overlay,int w,int h,Rect slot,int b,int g,int r,List<Rect> alerts){
  int l=Math.Max(0,(int)Math.Round(slot.Left)),t=Math.Max(0,(int)Math.Round(slot.Top));
  int right=Math.Min(w,(int)Math.Round(slot.Right)),bottom=Math.Min(h,(int)Math.Round(slot.Bottom));
  int width=right-l,height=bottom-t;
  if(width<18||height<18||width>height*1.6||height>width*1.6)return;
  var samples=new byte[18];
  int[] bg=new int[3];
  for(int c=0;c<3;c++){
   for(int k=0;k<18;k++){
    int x=l+(int)(width*(k<9?.13:.87)),y=t+(int)(height*(.28+.055*(k%9)));
    samples[k]=src[(y*w+x)*4+c];
   }
   Array.Sort(samples);bg[c]=samples[8];
  }
  int db=bg[0]-b,dg=bg[1]-g,dr=bg[2]-r;
  int spread=Math.Max(db,Math.Max(dg,dr))-Math.Min(db,Math.Min(dg,dr));
  bool alert=spread>16;
  if(alert)alerts.Add(slot);
  var dst=overlay??mask;
  for(int y=t;y<bottom;y++)for(int x=l;x<right;x++){
   int i=(y*w+x)*4;
   int d=Math.Max(Math.Abs(src[i]-bg[0]),Math.Max(Math.Abs(src[i+1]-bg[1]),Math.Abs(src[i+2]-bg[2])));
   int baseDiff=Math.Max(Math.Abs(src[i]-b),Math.Max(Math.Abs(src[i+1]-g),Math.Abs(src[i+2]-r)));
   double u=(x-l+.5)/width,v=(y-t+.5)/height;
   bool rim=u<.095||u>.905||v<.135||v>.92;
   bool mark=w>h?(v>.79&&u>.22&&u<.78):(u>.79&&v>.22&&v<.78);
   int alpha=255;
   if(d<=12||(baseDiff<=9&&(rim||mark))||(rim&&!mark&&baseDiff<Math.Max(46,Math.Max(db,Math.Max(dg,dr))+25))||
      (baseDiff<=9&&(u<.2||u>.8||v<.2||v>.8)))alpha=0;
   else if(!mark&&x>0&&y>0&&x<w-1&&y<h-1&&TouchesBase(src,i,w,bg[0],bg[1],bg[2],d)){
    alpha=Math.Max(Coverage(src[i],bg[0]),Math.Max(Coverage(src[i+1],bg[1]),Coverage(src[i+2],bg[2])));
   }
   if(alpha==255&&d<=20&&!mark&&x>l&&x+1<right&&y>t&&y+1<bottom){
    // Ignore an isolated speck in an otherwise transparent hole.
    bool isolated=true;
    for(int dy=-1;dy<=1&&isolated;dy++)for(int dx=-1;dx<=1;dx++){
     if(dx==0&&dy==0)continue;
     int j=i+(dy*w+dx)*4;
     if(Math.Max(Math.Abs(src[j]-bg[0]),Math.Max(Math.Abs(src[j+1]-bg[1]),Math.Abs(src[j+2]-bg[2])))>12){isolated=false;break;}
    }
    if(isolated)alpha=0;
   }
   if(overlay!=null)mask[i+3]=255;
   dst[i+3]=(byte)alpha;
   if(alpha!=0)for(int c=0;c<3;c++)dst[i+c]=alpha==255?src[i+c]:Unmix(src[i+c],bg[c],alpha);
  }
 }
 readonly Canvas notifications=new Canvas{IsHitTestVisible=false,ClipToBounds=true};
 string alertKey;
 void ShowAlerts(List<Rect> slots){
  alertSlots=slots;var key=currentHighlight.ToString()+density+"|"+string.Join("|",slots);
  if(key==alertKey)return;
  alertKey=key;notifications.Children.Clear();
  foreach(var slot in slots){
   var c=IconStyle.Resolve(style.AlertInk,accent,style.Alert,Behind(slot.X+slot.Width/2,slot.Y+slot.Height/2));
   var brush=new RadialGradientBrush{RadiusX=.5,RadiusY=.5};
   brush.GradientStops.Add(new GradientStop(Color.FromArgb(115,c.R,c.G,c.B),0));
   brush.GradientStops.Add(new GradientStop(Color.FromArgb(205,c.R,c.G,c.B),.59));
   brush.GradientStops.Add(new GradientStop(Color.FromArgb(0,c.R,c.G,c.B),1));
   var halo=new Border{Background=brush,Opacity=.4+.6*style.Light,Width=slot.Width*density,Height=slot.Height*density};
   Canvas.SetLeft(halo,slot.Left*density);Canvas.SetTop(halo,slot.Top*density);
   notifications.Children.Add(halo);
   halo.BeginAnimation(OpacityProperty,new DoubleAnimation(.65,1,TimeSpan.FromMilliseconds(680)){AutoReverse=true,RepeatBehavior=new RepeatBehavior(3),FillBehavior=FillBehavior.Stop});
  }
 }
 double density;
 readonly Border backing=new Border();
 public void SetStyle(Color? color,double transparency,Color highlight,IconStyle options,Color themeAccent){
  bool switched=(style.Shape==4)!=(options.Shape==4);
  style=options;accent=themeAccent;alertKey=null;
  if(switched){revision++;next=DateTime.MinValue;}
  if(glow.Background==null||highlight!=currentHighlight){
   currentHighlight=highlight;glow.Background=HighlightBrush(highlight);
  }
  baseColor=color;
  Opacity=1-transparency;
  UpdateMask();
 }
 void UpdateMask(){
  if(gaps==null)return;
  highContrast=SystemParameters.HighContrast;
  bool usable=cutout!=null&&!highContrast;
  layers.OpacityMask=usable?cutout:null;
  backing.Clip=usable?null:gaps;
  backing.Background=baseColor.HasValue?new SolidColorBrush(baseColor.Value):null;
  art.Clip=usable?null:gaps;
  art.OpacityMask=usable||gaps.Children.Count==0?null:Transition(gaps,last,density);
 }
 readonly Image art=new Image{Stretch=Stretch.Fill};
 IntPtr handle,lastShell;
 RectPx last;
 DateTime next,expires;
 string geometry;
 bool busy,ready,stopped;
 public string Reason="";
 Dictionary<Rect,string> appIds=new Dictionary<Rect,string>();
 internal readonly Dictionary<string,string> Apps=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 internal void IconsChanged(){revision++;clickUntil=DateTime.MinValue;Rescan();}
 List<Rect> taskSlots=new List<Rect>();
 Color currentHighlight;
 internal static Brush HighlightBrush(Color c){
  var brush=new RadialGradientBrush(Color.FromArgb(218,c.R,c.G,c.B),Color.FromArgb(0,c.R,c.G,c.B)){
   Center=new Point(.5,.61),GradientOrigin=new Point(.5,.72),RadiusX=.56,RadiusY=.74};
  brush.Freeze();return brush;
 }
 readonly Border glow=new Border{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Opacity=0};
 readonly System.Windows.Threading.DispatcherTimer hover=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
 bool pressed;DateTime clickUntil;
 Rect hovered=Rect.Empty;
 Point? pressOrigin;
 bool dragging,restoreDrag;
 DateTime settleDrag;
 internal bool DragActive {get{return dragging;}}
 void Hover(){
  if(clipping)return;
  // The foreground event may arrive just before Explorer changes its order.
  if(systemButtons||menuFocus){
   if(pending!=null&&!stopped&&ready&&IsVisible){
    bool native=MenuActive(GetForegroundWindow())&&NativeAbove(lastShell);
    if(native!=systemButtons)Sync(pending,lastShell);
   }
   if(systemButtons)return;
  }
  var pos=System.Windows.Forms.Cursor.Position;
  Pointer(new Point(pos.X-last.x-shiftX,pos.Y-last.y-shiftY),(System.Windows.Forms.Control.MouseButtons&System.Windows.Forms.MouseButtons.Left)!=0);
 }
 internal void Pointer(Point pos,bool left){
  Rect target=Rect.Empty;
  if(!highContrast){
   if(startButton.Contains(pos))target=startButton;
   else foreach(var slot in taskSlots)if(slot.Contains(pos)){target=slot;break;}
  }
  if(left&&target!=startButton&&!pressOrigin.HasValue&&!target.IsEmpty&&!restoreDrag){pressOrigin=pos;RememberButtons();}
  if(left&&pressOrigin.HasValue){
   Vector delta=pos-pressOrigin.Value;
   if(!dragging&&(Math.Abs(delta.X)>=SystemParameters.MinimumHorizontalDragDistance/density||
                 Math.Abs(delta.Y)>=SystemParameters.MinimumVerticalDragDistance/density))BeginDrag(pos);
  }
  if(!left&&pressOrigin.HasValue){
   if(dragging)SnapDrag();
   pressOrigin=null;pressImage=null;pressSlots=null;
  }
  if(dragging){
   if(left&&pressOrigin.HasValue){settleDrag=DateTime.MaxValue;return;}
   if(settleDrag==DateTime.MaxValue)settleDrag=DateTime.UtcNow.AddMilliseconds(160);
   if(DateTime.UtcNow<settleDrag)return;
   dragging=false;
   Rescan();
   return;
  }
  if(!Moving&&!busy&&DateTime.UtcNow<clickUntil&&pending!=null)Rescan();
  if(Moving||!HasCutout)target=Rect.Empty;
  bool down=!target.IsEmpty&&left;
  if(target==hovered&&down==pressed)return;
  if(!Moving){
   var until=DateTime.UtcNow.AddMilliseconds(down!=pressed?260:135);
   if(until>clickUntil)clickUntil=until;
   next=DateTime.MinValue;
  }
  pressed=down;
  hovered=target;
  if(!target.IsEmpty){
   glow.Margin=new Thickness(target.X*density,target.Y*density,0,0);
   PaintGlow(target);
   glow.Width=target.Width*density;glow.Height=target.Height*density;
  }
  glow.BeginAnimation(OpacityProperty,new DoubleAnimation(target.IsEmpty?0:1,TimeSpan.FromMilliseconds(target.IsEmpty?155:105)));
 }
 void PaintGlow(Rect target){
  var c=IconStyle.Resolve(style.HoverInk,accent,currentHighlight,Behind(target.X+target.Width/2,target.Y+target.Height/2));
  if(extension!=null&&!pressed){
   // Both halves of a tall bar share this brush. Fade out before the lane clips it.
   glow.Background=new RadialGradientBrush(Color.FromArgb(230,c.R,c.G,c.B),Color.FromArgb(0,c.R,c.G,c.B)){
    Center=new Point(.5,.5),GradientOrigin=new Point(.5,.5),RadiusX=.5,RadiusY=.5};
   return;
  }
  glow.Background=pressed?new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B)):HighlightBrush(c);
 }
 public Bar(){
  WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
  Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;
  IsHitTestVisible=false;
  layers.Children.Add(backing);layers.Children.Add(art);
  lane.Children.Add(notifications);lane.Children.Add(glow);lane.Children.Add(fringe);
  lane.Children.Add(lamps);lane.Children.Add(dragCanvas);lane.Children.Add(movingIcons);
  laneHost.Children.Add(lane);
  motion.Children.Add(layers);motion.Children.Add(buttons);motion.Children.Add(laneHost);Content=motion;
  hover.Tick+=delegate{Hover();};
  IsVisibleChanged+=delegate{hover.IsEnabled=IsVisible&&!backgroundOnly;};
  follow.Tick+=delegate{TrackButtons();};Width=Height=1;Left=Top=-30000;
  Closed+=delegate{ClearDrag();stopped=true;hover.Stop();StopTracking();};
  SourceInitialized+=delegate{
   handle=new WindowInteropHelper(this).Handle;
   SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x080000A0);
  };
 }
 public bool InPlace {get{RectPx r;return handle!=IntPtr.Zero&&GetWindowRect(handle,out r)&&r.Equals(last)&&(backgroundOnly||(GetWindowLong(handle,-20)&8)!=0);}}
 public bool TransparentInput {get{return (GetWindowLong(handle,-20)&0x08080020)==0x08080020;}}
 // Query only geometry. Fail closed if Explorer changes its accessibility tree.
 public static List<Rect> Controls(IntPtr shell,RectPx r,List<Rect> tasks=null,Dictionary<Rect,string> names=null,Action<Rect> start=null,Dictionary<Rect,string> ids=null){
  var items=AutomationElement.FromHandle(shell).FindAll(TreeScope.Descendants,System.Windows.Automation.Condition.TrueCondition);
  var result=new List<Rect>();
  foreach(AutomationElement item in items){
   var b=item.Current.BoundingRectangle;
   if(b.IsEmpty||b.Width<=0||b.Height<=0||!b.IntersectsWith(new Rect(r.x,r.y,r.W,r.H)))continue;
   if((r.W>r.H?b.Width>=r.W*.78:b.Height>=r.H*.78))continue;
   b.Offset(-r.x,-r.y);result.Add(b);
   if(start!=null&&item.Current.ClassName=="ToggleButton"&&item.Current.AutomationId=="StartButton")start(b);
   if(tasks!=null&&item.Current.ClassName=="Taskbar.TaskListButtonAutomationPeer"){
    tasks.Add(b);
    if(ids!=null){
     string id=item.Current.AutomationId;
     if(id!=null&&id.StartsWith("Appid: ")&&id.Length>7)ids[b]=id.Substring(7);
    }
    if(names!=null){
     string name=item.Current.Name??"";int split=name.LastIndexOf(" - ",StringComparison.Ordinal);
     names[b]=split>0?name.Substring(0,split):name;
    }
   }
  }
  return result;
 }
 public static Geometry FreeSpace(List<Rect> bounds,RectPx r,double sx,double sy){
  bool vertical=r.H>r.W;
  var spans=new List<Tuple<double,double>>();
  foreach(var b in bounds)spans.Add(Tuple.Create((vertical?b.Top:b.Left)-5,(vertical?b.Bottom:b.Right)+5));
  spans.Sort((a,b)=>a.Item1.CompareTo(b.Item1));
  var group=new GeometryGroup{FillRule=FillRule.Nonzero};
  double start=0,length=vertical?r.H:r.W;
  spans.Add(Tuple.Create(length,length));
  foreach(var span in spans){
   double end=Math.Min(length,span.Item1);
   if(end-start>=(start>0&&span.Item1<length?Math.Min(160,Math.Min(r.H,r.W)*2.5):12))group.Children.Add(new RectangleGeometry(vertical?
    new Rect(0,start*sy,r.W*sx,(end-start)*sy):new Rect(start*sx,0,(end-start)*sx,r.H*sy)));
   start=Math.Max(start,span.Item2);
  }
  group.Freeze();return group;
 }
 internal static Brush Transition(GeometryGroup gaps,RectPx r,double scale){
  bool vertical=r.H>r.W;
  double length=(vertical?r.H:r.W)*scale;
  var ramp=new LinearGradientBrush{StartPoint=new Point(),EndPoint=vertical?new Point(0,1):new Point(1,0)};
  foreach(var gap in gaps.Children){
   var rect=gap.Bounds;
   double a=vertical?rect.Top:rect.Left,b=vertical?rect.Bottom:rect.Right;
   double fade=Math.Min((b-a)*.28,Math.Min(r.H,r.W)*scale*1.45);
   if(a>0)ramp.GradientStops.Add(new GradientStop(Colors.Transparent,a/length));
   ramp.GradientStops.Add(new GradientStop(Colors.White,(a>0?a+fade:a)/length));
   ramp.GradientStops.Add(new GradientStop(Colors.White,(b<length?b-fade:b)/length));
   if(b<length)ramp.GradientStops.Add(new GradientStop(Colors.Transparent,b/length));
  }
  ramp.Freeze();return ramp;
 }
 // A task button can move half a slot before the accessibility tree catches up.
 readonly Grid motion=new Grid();
 LinearGradientBrush movingArea;
 void FadeButtons(bool hide){
  if(movingArea==null)return;
  if(hide)motion.OpacityMask=movingArea;
  var active=motion.OpacityMask as LinearGradientBrush;
  if(active==null)return;
  foreach(var stop in active.GradientStops){
   if(stop.Color.R!=0)continue;
   stop.BeginAnimation(GradientStop.ColorProperty,new ColorAnimation(hide?Color.FromArgb(0,0,0,0):Colors.Black,TimeSpan.FromMilliseconds(hide?65:135)));
  }
 }
 readonly Border buttons=new Border();
 readonly Grid laneHost=new Grid(),lane=new Grid{ClipToBounds=true};
 readonly Border movingIcons=new Border();
 int shiftX,shiftY;
 Faixa extension;
 internal Rect ExtensionSlot(System.Drawing.Point at){
  if(systemButtons||!IsVisible||!ready||stopped||clipping||Moving||highContrast||!HasCutout||extension==null)return Rect.Empty;
  var pt=new Point(at.X-last.x-shiftX,at.Y-last.y-shiftY);
  if(startButton.Contains(pt))return startButton;
  foreach(var slot in taskSlots)if(slot.Contains(pt))return slot;
  return Rect.Empty;
 }

 // The extra AppBar lies outside Explorer. Only relay an actual click released
 // on the same button, after checking that Explorer still owns the target.
 [StructLayout(LayoutKind.Sequential)] struct MousePacket {
  public uint type,padding;public int x,y;public uint data,flags,time;public UIntPtr info;
 }
 [DllImport("user32.dll")]static extern uint SendInput(uint count,MousePacket[] packets,int size);
 [DllImport("user32.dll")]static extern int GetSystemMetrics(int index);
 internal static int PacketSize {get{return Marshal.SizeOf(typeof(MousePacket));}}
 static MousePacket Travel(System.Drawing.Point p){
  return new MousePacket{flags=0xC001,
   x=(int)(((long)(p.X-GetSystemMetrics(76))*65536+32768)/GetSystemMetrics(78)),
   y=(int)(((long)(p.Y-GetSystemMetrics(77))*65536+32768)/GetSystemMetrics(79))};
 }
 internal void ActivateSlot(Rect slot,System.Windows.Input.MouseButton button){
  uint down;
  switch(button){
   case System.Windows.Input.MouseButton.Left:down=2;break;
   case System.Windows.Input.MouseButton.Right:down=8;break;
   case System.Windows.Input.MouseButton.Middle:down=32;break;
   default:return;
  }
  var at=System.Windows.Forms.Cursor.Position;
  RectPx current;
  if(slot.IsEmpty||ExtensionSlot(at)!=slot||!Measure(lastShell,out current)||!current.Equals(last))return;
  var target=new System.Drawing.Point(last.x+(int)(slot.X+slot.Width/2),last.y+(int)(slot.Y+slot.Height/2));
  if(GetAncestor(WindowFromPoint(target),2)!=lastShell)return;
  var packets=new[]{Travel(target),new MousePacket{flags=down},new MousePacket{flags=down*2},Travel(at)};
  SendInput((uint)packets.Length,packets,PacketSize);
 }
 internal void CenterLane(Faixa extra,int added,int side){
  int delta=added/2;
  int x=side==2?delta:side==3?-delta:0;
  int y=side==1?delta:side==0?-delta:0;
  if(extension==extra&&shiftX==x&&shiftY==y)return;
  extension=extra;shiftX=x;shiftY=y;
  if(extra!=null)extra.ShowIcons(!systemButtons);
  hovered=Rect.Empty;glow.BeginAnimation(OpacityProperty,null);glow.Opacity=0;
  ArrangeLane();
 }
 void ArrangeLane(){
  if(density<=0||last.W<=0||last.H<=0)return;
  bool horizontal=last.W>last.H;
  double w=last.W*density,h=last.H*density;
  laneHost.RenderTransform=new TranslateTransform(shiftX*density,shiftY*density);
  // During a task switch the live frame also contains the clock and tray.
  // Only the app group follows the centered strip.
  var bounds=startButton;
  foreach(var slot in taskSlots)bounds.Union(slot);
  if(bounds.IsEmpty||extension==null){
   movingIcons.Visibility=Visibility.Hidden;buttons.Clip=null;
  }else{
   double room=Math.Min(w,h)*.55;
   var area=horizontal?new Rect(bounds.Left*density-room,0,bounds.Width*density+2*room,h):
    new Rect(0,bounds.Top*density-room,w,bounds.Height*density+2*room);
   var inside=new RectangleGeometry(area);
   movingIcons.Clip=inside;movingIcons.Visibility=Visibility.Visible;
   buttons.Clip=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new Rect(0,0,w,h)),inside);
  }
  if(extension!=null)extension.Align(this,lane,last,density,shiftX,shiftY);
 }

 readonly System.Windows.Threading.DispatcherTimer follow=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
 bool reading;
 DateTime trackUntil;
 void StopTracking(){
  follow.Stop();lamps.Visibility=Visibility.Visible;buttons.Background=movingIcons.Background=null;fringe.Visibility=Visibility.Visible;
  layers.OpacityMask=highContrast?null:cutout;
 }
 void TrackButtons(){
  if(!IsVisible||!Moving||stopped){StopTracking();return;}
  if(DateTime.UtcNow>=trackUntil){follow.Stop();Rescan();return;}
  if(reading)return;
  reading=true;
  int token=revision;var shell=lastShell;var rect=last;var tasks=taskSlots;var ids=appIds;int pixels=iconPixels;var start=startButton;
  var detected=style.Shape==4?null:new List<Mark>();
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   Brush frame=null;
   try{frame=ReadMask(shell,rect,true,tasks,null,null,detected,pixels,start,ids);}catch(Exception){}
   Dispatcher.BeginInvoke(new Action(delegate{
    reading=false;
    if(token!=revision||!follow.IsEnabled||!Moving||stopped)return;
    if(frame==null)return;
    if(detected!=null)Lamps(detected);
    buttons.Background=movingIcons.Background=frame;fringe.Visibility=Visibility.Hidden;layers.OpacityMask=null;
   }));
  });
 }
 // Native dragging changes the button geometry faster than UI Automation.
 // Fall back to the native lane only when no usable button image is available.
 void BeginDrag(Point current){
  if(stopped||!IsVisible||taskSlots.Count==0)return;
  dragging=restoreDrag=true;settleDrag=DateTime.MaxValue;revision++;
  Moving=true;next=DateTime.MaxValue;clickUntil=DateTime.MinValue;
  StopTracking();pressed=false;hovered=Rect.Empty;
  glow.BeginAnimation(OpacityProperty,null);glow.Opacity=0;
  if(PrepareDrag()){MoveDrag(current);return;}
  var lane=Rect.Empty;
  foreach(var slot in taskSlots)lane.Union(slot);
  bool horizontal=last.W>last.H;
  double length=horizontal?last.W:last.H;
  double pad=Math.Min(last.W,last.H);
  double start=Math.Max(0,(horizontal?lane.Left:lane.Top)-pad);
  double end=Math.Min(length,(horizontal?lane.Right:lane.Bottom)+pad);
  var ramp=new LinearGradientBrush{StartPoint=new Point(),EndPoint=horizontal?new Point(1,0):new Point(0,1)};
  if(start>0)ramp.GradientStops.Add(new GradientStop(Colors.White,Math.Max(0,start-pad)/length));
  ramp.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0),start/length));
  ramp.GradientStops.Add(new GradientStop(Color.FromArgb(0,0,0,0),end/length));
  if(end<length)ramp.GradientStops.Add(new GradientStop(Colors.White,Math.Min(length,end+pad)/length));
  motion.OpacityMask=ramp;
 }
 void ResetDrag(){
  ClearDrag();pressOrigin=null;dragging=restoreDrag=false;pressed=false;clickUntil=DateTime.MinValue;
  hovered=Rect.Empty;glow.BeginAnimation(OpacityProperty,null);glow.Opacity=0;
  revision++;
 }
 int revision;
 internal bool Moving {get;private set;}
 public void ReleaseButtons(){
  if(systemButtons||clipping||restoreDrag||stopped||!IsVisible||movingArea==null)return;
  revision++;
  bool first=!Moving;
  Moving=true;
  if(cutout!=null&&!highContrast&&baseColor.HasValue){
   if(!follow.IsEnabled)trackUntil=DateTime.UtcNow.AddMilliseconds(800);
   motion.OpacityMask=null;follow.Start();TrackButtons();
  }else if(first)FadeButtons(true);
  next=DateTime.MaxValue;
 }
 public void Rescan(){
  if(dragging)return;
  next=DateTime.MinValue;
  if(!busy&&pending!=null&&!stopped)Sync(pending,lastShell);
 }
 void Scan(IntPtr shell,RectPx r){
  int scanRevision=revision;
  bool quick=!Moving&&DateTime.UtcNow<clickUntil&&taskSlots.Count!=0&&gaps!=null;
  var ids=quick?appIds:new Dictionary<Rect,string>();var previousSlots=taskSlots;int pixels=iconPixels;var start=quick?startButton:Rect.Empty;
  busy=true;next=DateTime.UtcNow.AddMilliseconds(850);
  var alerts=new List<Rect>();
  var detected=new List<Mark>();bool custom=style.Shape!=4;
  var names=new Dictionary<Rect,string>();var small=minimized;
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   List<Rect> boxes=null;Brush fresh=null,edgeArt=null;var tasks=new List<Rect>();
   var prior=SetThreadDpiAwarenessContext(new IntPtr(-4));
   try{
    RectPx actual;
    if(GetWindowRect(shell,out actual)&&actual.W==r.W&&actual.H==r.H){
     if(quick){tasks=previousSlots;boxes=tasks;}
     else{
      boxes=Controls(shell,actual,tasks,names,value=>start=value,ids);
      if(custom)small=MinimizedSlots(names);
     }
     if(quick||boxes.Count>=2)fresh=ReadMask(shell,r,false,tasks,value=>edgeArt=value,alerts,custom?detected:null,pixels,start,ids);
    }
   }catch(Exception){}
   finally{if(prior!=IntPtr.Zero)SetThreadDpiAwarenessContext(prior);}
   Dispatcher.BeginInvoke(new Action(delegate{
    busy=false;
    if(scanRevision!=revision){if(next==DateTime.MinValue)Rescan();return;}
    if(stopped||shell!=lastShell||!r.Equals(last)||boxes==null)return;
    if(quick){
     if(fresh!=null&&!highContrast){cutout=fresh;layers.OpacityMask=fresh;fringe.Background=edgeArt;ShowAlerts(alerts);Lamps(detected);}
     return;
    }
    if(boxes.Count<2)return;
    if(fresh==null&&cutout!=null&&ready&&!SystemParameters.HighContrast&&DateTime.UtcNow<expires){
     next=DateTime.UtcNow.AddMilliseconds(100);return;
    }
    double scale=96d/Math.Max(1u,GetDpiForWindow(shell));
    var clip=(GeometryGroup)FreeSpace(boxes,r,scale,scale);
    if(clip.Children.Count==0&&(fresh==null||SystemParameters.HighContrast)){Pause("Sem espaço livre.");return;}
    string key=clip.ToString(System.Globalization.CultureInfo.InvariantCulture)+string.Join("|",boxes);
    bool changed=(cutout==null)!=(fresh==null);
    appIds=ids;Apps.Clear();
    foreach(var pair in ids)Apps[pair.Value]=names[pair.Key];
    startButton=start;taskSlots=tasks;cutout=fresh;fringe.Background=SystemParameters.HighContrast?null:edgeArt;
    if(changed||key!=geometry||density!=scale||highContrast!=SystemParameters.HighContrast){
     double room=Math.Min(r.W,r.H)*1.3;
     var safe=(GeometryGroup)FreeSpace(boxes.ConvertAll(b=>Rect.Inflate(b,room,room)),r,scale,scale);
     movingArea=((LinearGradientBrush)Transition(safe,r,scale)).Clone();
     foreach(var stop in movingArea.GradientStops)if(stop.Color.A==0)stop.Color=Colors.Black;
     if(safe.Children.Count==0)movingArea.GradientStops.Add(new GradientStop(Colors.Black,0));
     geometry=key;gaps=clip;density=scale;UpdateMask();
    }else if(!highContrast)layers.OpacityMask=cutout;
    ArrangeLane();
    if(highContrast||fresh==null)alerts.Clear();
    minimized=small;ShowAlerts(alerts);Lamps(detected);
    if(Moving){
     Moving=false;StopTracking();
     if(restoreDrag){ClearDrag();motion.OpacityMask=null;restoreDrag=false;}
     else FadeButtons(false);
    }
    ready=true;expires=DateTime.UtcNow.AddSeconds(6);
    if(pending!=null&&r.Equals(last))Sync(pending,shell);
   }));
  });
 }
 BitmapSource pending;
 bool clipping;
 IntPtr coveringWindow;
 int coveringPid;
 bool captureOwner;
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 internal static bool CaptureOwner(string name){
  return string.Equals(name,"SnippingTool",StringComparison.OrdinalIgnoreCase)||
         string.Equals(name,"ScreenClippingHost",StringComparison.OrdinalIgnoreCase)||
         string.Equals(name,"ScreenSketch",StringComparison.OrdinalIgnoreCase);
 }
 internal bool WasCover(IntPtr window){return window!=IntPtr.Zero&&window==coveringWindow;}
 bool IsCapture(IntPtr window){
  int pid;
  if(GetWindowThreadProcessId(window,out pid)==0)return false;
  if(coveringWindow==window&&coveringPid==pid)return captureOwner;
  coveringWindow=window;coveringPid=pid;captureOwner=false;
  try{
   using(var p=System.Diagnostics.Process.GetProcessById(pid))captureOwner=CaptureOwner(p.ProcessName);
  }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  return captureOwner;
 }
 public void Pause(string reason,bool keepFrame=false){
  SystemButtons(false);clipping=false;
  if(IsVisible){
   ResetDrag();StopTracking();Moving=false;motion.OpacityMask=null;
   Hide();next=DateTime.MinValue;
  }
  if(!keepFrame)ready=false;
  pending=null;Reason=reason;
 }
 bool ShellAbove(IntPtr shell){
  var h=handle;
  for(int n=0;n<256&&h!=IntPtr.Zero;n++){
   h=GetWindow(h,3);
   if(h==shell)return true;
  }
  return false;
 }
 [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr window,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int size);
 bool Covers(IntPtr window,IntPtr shell,System.Drawing.Rectangle screen){
  RectPx fg;
  if(window==IntPtr.Zero||window==handle||window==shell||!GetWindowRect(window,out fg)||
    fg.x>screen.Left||fg.y>screen.Top||fg.right<screen.Right||fg.bottom<screen.Bottom)return false;
  var cls=new System.Text.StringBuilder(128);GetClassName(window,cls,128);
  return cls.ToString()!="Progman"&&cls.ToString()!="WorkerW";
 }
 // Start and Search can promote Explorer above normal topmost windows.
 // In that band Explorer paints the buttons itself and UIA returns no slots.
 bool systemButtons;
 IntPtr checkedFocus;
 bool menuFocus;
 bool NativeAbove(IntPtr shell){
  // Walking backwards from a normal window skips the elevated Shell band.
  var h=shell;
  for(int n=0;n<256&&h!=IntPtr.Zero;n++){
   h=GetWindow(h,2);
   if(h==handle)return true;
  }
  return false;
 }
 bool MenuActive(IntPtr focus){
  if(checkedFocus==focus)return menuFocus;
  checkedFocus=focus;menuFocus=false;
  int pid;
  if(focus!=IntPtr.Zero&&GetWindowThreadProcessId(focus,out pid)!=0){
   try{using(var proc=System.Diagnostics.Process.GetProcessById(pid)){
    var name=proc.ProcessName;
    menuFocus=name=="SearchHost"||name=="StartMenuExperienceHost"||name=="SearchApp";
   }}catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
  }
  return menuFocus;
 }
 void SystemButtons(bool active){
  if(systemButtons==active)return;
  systemButtons=active;ResetDrag();StopTracking();Moving=false;
  motion.OpacityMask=null;
  laneHost.Visibility=active?Visibility.Hidden:Visibility.Visible;
  if(extension!=null)extension.ShowIcons(!active);
  if(active)layers.OpacityMask=null;
  else{UpdateMask();next=DateTime.MinValue;}
 }
 // The shell owns the entire interactive surface. Never capture or redraw its pixels.
 bool backgroundOnly;
 internal bool BehindShell {get{return handle!=IntPtr.Zero&&GetWindow(handle,3)==lastShell;}}
 internal void DrawBehind(BitmapSource src,IntPtr shell,RectPx r){
  if(stopped)return;
  var screen=System.Windows.Forms.Screen.FromHandle(shell).Bounds;
  if(SystemParameters.HighContrast||
     !screen.Contains(new System.Drawing.Rectangle(r.x,r.y,r.W,r.H))){
   Pause(SystemParameters.HighContrast?"Alto contraste.":"Barra recolhida.",true);return;
  }
  // Explorer can drop below a fullscreen window while our adjacent AppBar stays topmost.
  // Check the native strip too when focus is on a different monitor.
  var foreground=GetForegroundWindow();
  bool fullscreen=Covers(foreground,shell,screen);
  if(!fullscreen){
   var middle=new System.Drawing.Point(r.x+r.W/2,r.y+r.H/2);
   fullscreen=Covers(GetAncestor(WindowFromPoint(middle),2),shell,screen);
  }
  if(fullscreen){
   Pause("Em pausa durante a tela cheia.",true);return;
  }
  backgroundOnly=true;
  bool place=!IsVisible||lastShell!=shell||!last.Equals(r)||!InPlace||!BehindShell;
  lastShell=shell;last=r;
  if(place){
   if(!IsVisible)Show();
   hover.Stop();
   if(IsIconic(handle))ShowWindow(handle,4);
   if(!SetWindowPos(handle,shell,r.x,r.y,r.W,r.H,0x210)||!NativeAbove(shell)||!TransparentInput){
    Pause("Camada de fundo indisponível.");return;
   }
  }
  if(art.Source!=src){
   backing.Background=baseColor.HasValue?new SolidColorBrush(baseColor.Value):null;
   art.Source=src;
  }
  Reason="";
 }
 public void Sync(BitmapSource src,IntPtr shell){
  RectPx r;
  var focus=GetForegroundWindow();
  if(shell==IntPtr.Zero||!Measure(shell,out r)){Pause("Aguardando a barra principal.");return;}
  var screen=System.Windows.Forms.Screen.FromHandle(shell).Bounds;
  var area=System.Drawing.Rectangle.Intersect(screen,new System.Drawing.Rectangle(r.x,r.y,r.W,r.H));
  if(area.Width<r.W-1||area.Height<r.H-1){Pause("Barra recolhida.");return;}
  bool fullscreen=Covers(focus,shell,screen);
  bool covered=(GetWindowLong(shell,-20)&8)==0;
  IntPtr cover=fullscreen?focus:IntPtr.Zero;
  if(!fullscreen&&covered){
   var hit=GetAncestor(WindowFromPoint(new System.Drawing.Point(r.x+r.W/2,r.y+r.H/2)),2);
   if(Covers(hit,shell,screen))cover=hit;
  }
  if(HoldForCapture(cover!=IntPtr.Zero&&IsCapture(cover))){
   // Explorer can re-promote the taskbar while the snip surface is still up.
   // Stay below the overlay and above the shell before the desktop is revealed.
   if(IsVisible&&ready&&lastShell==shell&&r.Equals(last)&&!covered&&ShellAbove(shell)){
    var prev=GetWindow(shell,3);
    if(prev!=IntPtr.Zero&&prev!=handle&&(GetWindowLong(prev,-20)&8)!=0)
     SetWindowPos(handle,prev,0,0,0,0,0x213);
   }
   return;
  }
  if(covered&&cover!=IntPtr.Zero){
   Pause("Em pausa durante a tela cheia.",true);return;
  }
  bool takeover=ready&&IsVisible&&shell==lastShell&&last.Equals(r)&&!highContrast&&MenuActive(focus)&&NativeAbove(shell);
  SystemButtons(takeover);
  if(takeover){
   art.Source=src;layers.OpacityMask=null;
   expires=DateTime.UtcNow.AddSeconds(6);
   return;
  }
  Position(src,shell,r);
 }
 bool HoldForCapture(bool capture){
  if(capture){
   // Freeze the current frame behind the clipping surface.
   if(!clipping){
    clipping=true;revision++;follow.Stop();
   }
   return true;
  }
  if(clipping){
   clipping=false;next=DateTime.MinValue;
   if(dragging)ResetDrag();
   if(IsVisible&&ready)expires=DateTime.UtcNow.AddSeconds(6);
  }
  return false;
 }
 internal void Position(BitmapSource src,IntPtr shell,RectPx r){
  pending=src;
  if(lastShell!=shell||!last.Equals(r)){
   ResetDrag();StopTracking();geometry=null;gaps=null;cutout=null;movingArea=null;Moving=false;motion.OpacityMask=null;
   lastShell=shell;last=r;ready=false;art.Clip=backing.Clip=Geometry.Empty;next=DateTime.MinValue;
  }
  if(handle==IntPtr.Zero)new WindowInteropHelper(this).EnsureHandle();
  if(!busy&&DateTime.UtcNow>=next)Scan(shell,r);
  if(!ready){Reason="Localizando os botões da barra…";if(IsVisible)Hide();return;}
  if(dragging)expires=DateTime.UtcNow.AddSeconds(6);
  if(DateTime.UtcNow>expires){Pause("Aguardando o Explorer.");return;}
  if(art.Source!=src||alertKey==null){
   art.Source=src;ShowAlerts(alertSlots);Lamps(marks);
   if(!hovered.IsEmpty)PaintGlow(hovered);
  }
  bool show=!IsVisible;
  if(show)Show();
  if(IsIconic(handle))ShowWindow(handle,4);
  if(show||!InPlace||ShellAbove(shell)){
   var prev=GetWindow(shell,3);
   var target=prev!=IntPtr.Zero&&prev!=handle&&(GetWindowLong(prev,-20)&8)!=0?prev:new IntPtr(-1);
   if(!SetWindowPos(handle,target,r.x,r.y,r.W,r.H,0x10|0x200)||!TransparentInput){
    Pause("Camada indisponível.");return;
   }
  }
  Reason="";
 }
}
