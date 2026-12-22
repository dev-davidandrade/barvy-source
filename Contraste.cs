using System;
using System.Windows.Automation;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Bar {
 internal static int TraySpan(IntPtr shell,RectPx r){
  bool horizontal=r.W>r.H;
  int length=Math.Max(r.W,r.H);
  RectPx tray;
  var child=FindWindowEx(shell,IntPtr.Zero,"TrayNotifyWnd",null);
  if(child!=IntPtr.Zero&&Measure(child,out tray)){
   int start=horizontal?tray.x-r.x:tray.y-r.y;
   int end=horizontal?tray.right-r.x:tray.bottom-r.y;
   if(start>=0&&end<=length&&end-start<length/2)
    return start<length/2?-end:length-start;
  }
  int dpi=(int)GetDpiForWindow(shell);
  int span=(shell==Shell?200:84)*(dpi>0?dpi:96)/96;
  return Math.Min(length/4,span);
 }
}
partial class Barvy {
 double iconStrength=1,clockStrength=1;
 bool adaptiveContrast=true,iconContrast=true,lightShell;
 // Only query geometry. Explorer can temporarily expose no buttons while Start is open.
 static Int32Rect IconBounds(IntPtr shell,Bar.RectPx r){
  var root=AutomationElement.FromHandle(shell);
  var filter=new OrCondition(
   new PropertyCondition(AutomationElement.ClassNameProperty,"Taskbar.TaskListButtonAutomationPeer"),
   new PropertyCondition(AutomationElement.AutomationIdProperty,"StartButton"));
  var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None};
  cache.Add(AutomationElement.BoundingRectangleProperty);
  var bounds=Rect.Empty;
  var bar=new Rect(r.x,r.y,r.W,r.H);
  using(cache.Activate()){
   foreach(AutomationElement button in root.FindAll(TreeScope.Descendants,filter)){
    var b=button.Cached.BoundingRectangle;
    b.Intersect(bar);
    if(!b.IsEmpty&&b.Width>0&&b.Height>0)bounds.Union(b);
   }
  }
  if(bounds.IsEmpty)return Int32Rect.Empty;
  bool vertical=r.H>r.W;
  int first=(int)Math.Floor(vertical?bounds.Top-r.y:bounds.Left-r.x);
  int last=(int)Math.Ceiling(vertical?bounds.Bottom-r.y:bounds.Right-r.x);
  return new Int32Rect(first,0,last-first,1);
 }
 void ScheduleIcons(Surface v,IntPtr shell,Bar.RectPx r){
  if(!nativeIcons||!iconContrast||v.Scanning||DateTime.UtcNow<v.NextIcons)return;
  v.Scanning=true;v.NextIcons=DateTime.UtcNow.AddSeconds(5);
  var dispatcher=win.Dispatcher;
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   Int32Rect found=Int32Rect.Empty;
   try{Bar.Dpi();found=IconBounds(shell,r);}
   catch(ElementNotAvailableException){}
   catch(System.Runtime.InteropServices.COMException){}
   catch(InvalidOperationException){}
   catch(ArgumentException){}
   catch(TimeoutException){}
   if(dispatcher.HasShutdownStarted)return;
   dispatcher.BeginInvoke(new Action(delegate{
    v.Scanning=false;
    Surface current;
    if(closing||!iconContrast||applied==null||!surfaces.TryGetValue(shell,out current)||current!=v||!v.Rect.Equals(r))return;
    if(found.IsEmpty||found==v.Group)return;
    // Explorer may still be interpolating the first and last button.
    v.NextIcons=DateTime.UtcNow.AddMilliseconds(350);
    v.Group=found;v.Applied=null;SyncBars();
   }));
  });
 }
 DateTime nextShellCheck;
 void CheckShellColors(){
  if(DateTime.UtcNow<nextShellCheck)return;
  nextShellCheck=DateTime.UtcNow.AddSeconds(3);
  try{
   lightShell=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))!=0;
  }catch(System.Security.SecurityException){}catch(UnauthorizedAccessException){}catch(System.IO.IOException){}
 }
 // The signed span selects the leading or trailing end. Sample only the native strip.
 static BitmapSource ContrastFrame(BitmapSource src,Color bg,int side,int native,int span,bool light,double gain=1){
  if(span==0)return src;
  int length=side>=2?src.PixelHeight:src.PixelWidth;
  return Shade(src,bg,side,native,span<0?0:length-span,Math.Abs(span),light,gain);
 }
 static BitmapSource Shade(BitmapSource src,Color bg,int side,int native,int start,int size,bool light,double gain=1){
  bool vertical=side>=2;
  int w=src.PixelWidth,h=src.PixelHeight,length=vertical?h:w;
  if(gain<=0||size<=0||start<0||start+size>length)return src;
  int cross=side==0?h-native:side==3?w-native:0;
  var region=vertical?new Int32Rect(cross,start,native,size):new Int32Rect(start,cross,size,native);
  var pixels=new byte[size*native*4];
  BitmapSource sample=src.Format==PixelFormats.Pbgra32?src:new FormatConvertedBitmap(src,PixelFormats.Pbgra32,null,0);
  sample.CopyPixels(region,pixels,region.Width*4,0);
  // Ignore tiny highlights and use the brightest (or darkest) decile for legibility.
  int[] hist=new int[256];
  int baseY=(54*bg.R+183*bg.G+19*bg.B)/256;
  for(int i=0;i<pixels.Length;i+=4){
   int y=(54*pixels[i+2]+183*pixels[i+1]+19*pixels[i])/256+baseY*(255-pixels[i+3])/255;
   hist[light?255-y:y]++;
  }
  int level=255,remaining=Math.Max(1,size*native/10);
  while(level>0&&(remaining-=hist[level])>0)level--;
  int target=light?116:105;
  if(level<=target)return src;
  double strength=Math.Min(.9,gain*Math.Min(.74,(level-target)/(level-18d)));
  Color ink=Color.FromRgb((byte)(bg.R/8),(byte)(bg.G/8),(byte)(bg.B/8));
  if(light)ink=Color.FromRgb((byte)(224+ink.R),(byte)(224+ink.G),(byte)(224+ink.B));
  int fade=Math.Min(length/4,native*2);
  int left=Math.Min(start,fade),right=Math.Min(length-start-size,fade);
  int offset=start-left,extent=size+left+right;
  var brush=new LinearGradientBrush{StartPoint=new Point(),EndPoint=vertical?new Point(0,1):new Point(1,0)};
  for(int i=0;i<=12;i++){
   double x=i/12d;
   ink.A=(byte)Math.Round(255*strength*x*x*(3-2*x));
   if(left>0||i==12)brush.GradientStops.Add(new GradientStop(ink,x*left/extent));
   if(right>0||i==12)brush.GradientStops.Add(new GradientStop(ink,1-x*right/extent));
  }
  return Art.Draw(w,h,g=>{
   g.DrawImage(src,new Rect(0,0,w,h));
   g.DrawRectangle(brush,null,vertical?new Rect(0,offset,w,extent):new Rect(offset,0,extent,h));
  });
 }
}
