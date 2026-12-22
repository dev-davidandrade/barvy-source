using System;
using System.Collections.Generic;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Threading;

partial class Barvy {
 bool nativeIcons=true;
 class Surface {
  public Bar Layer=new Bar();
  public Theme Applied;
  public Bar.RectPx Rect;
  public BitmapSource Frame,ExtraFrame;
  public Faixa Extra;
  public int Added,Span,FadeDepth=-1,FadeSide,FadeAdded,FadeNative;
  public bool Light,Scanning;
  public DateTime NextIcons;
  public System.Windows.Int32Rect Group;
  public string Monitor;
  public void Release(){
   if(Extra!=null){Extra.Close();Extra=null;ExtraFrame=null;FadeDepth=-1;}
  }
  public void Dispose(){Release();Layer.Close();}
 }
 readonly Dictionary<IntPtr,Surface> surfaces=new Dictionary<IntPtr,Surface>();
 delegate void EventProc(IntPtr hook,uint evt,IntPtr hwnd,int obj,int child,uint thread,uint time);
 [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr mod,EventProc callback,uint process,uint thread,uint flags);
 [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
 readonly List<IntPtr> hooks=new List<IntPtr>();
 EventProc callback;
 bool queued,closing;
 readonly DispatcherTimer settle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(540)};
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint direction);
 static bool TaskWindow(IntPtr h){
  int style=GetWindowLong(h,-16),ex=GetWindowLong(h,-20);
  return h!=IntPtr.Zero&&(style&0x40000000)==0&&(ex&0x80)==0&&
    ((ex&0x40000)!=0||GetWindow(h,4)==IntPtr.Zero);
 }
 internal void TaskListChanged(){
  if(nativeIcons)return;
  foreach(var view in surfaces.Values)view.Layer.ReleaseButtons();
  settle.Stop();settle.Start();
 }
 readonly Queue<string> displayHistory=new Queue<string>();
 void DisplayEvent(string description){
  if(displayHistory.Count>=6)displayHistory.Dequeue();
  displayHistory.Enqueue(DateTime.Now.ToString("HH:mm:ss")+"  "+description);
  E<System.Windows.Controls.TextBlock>("Status").ToolTip=string.Join("\n",displayHistory);
 }
 bool trayQueued;
 void SecondaryShown(){
  if(trayQueued)return;
  trayQueued=true;
  win.Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(delegate{
   trayQueued=false;
   if(closing||applied==null)return;
   DisplayEvent("O Windows exibiu a barra secundária");
   displayIds.Clear();
   Tick();
   ScheduleTransparency();
  }));
 }
 void Watch(){
  callback=delegate(IntPtr hook,uint evt,IntPtr hwnd,int obj,int child,uint thread,uint time){
   if(closing||applied==null)return;
   // A newly shown secondary tray is not necessarily in surfaces yet.
   if(evt==0x8002&&obj==0&&child==0&&Bar.SecondaryTray(hwnd)){
    SecondaryShown();return;
   }
   bool coverClosed=false;
   if(evt==0x8003&&obj==0&&child==0)
    foreach(var view in surfaces.Values)if(view.Layer.WasCover(hwnd)){coverClosed=true;break;}
   if(coverClosed){
    win.Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(delegate{
     if(!closing&&applied!=null)SyncBars();
    }));
    return;
   }
   if((evt==0x8002||evt==0x8003)&&obj==0&&child==0&&TaskWindow(hwnd)&&!surfaces.ContainsKey(hwnd)){
    if(!nativeIcons){TaskListChanged();return;}
    foreach(var item in surfaces.Values)item.NextIcons=DateTime.UtcNow.AddMilliseconds(300);
   }
   // Reordering items inside another app does not change taskbar stacking.
   if(nativeIcons&&evt==0x8004&&hwnd!=IntPtr.Zero&&obj!=0&&!surfaces.ContainsKey(hwnd))return;
   if(queued)return;
   if(evt>=0x8000&&hwnd!=IntPtr.Zero&&!surfaces.ContainsKey(hwnd)&&evt!=0x8004)return;
   queued=true;
   win.Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(delegate{
    try{if(!closing&&applied!=null)SyncBars();}
    finally{queued=false;}
   }));
  };
  foreach(uint id in new uint[]{3,6,7,0x16,0x17,0x8002,0x8003,0x8004,0x800B}){
   // Include our own taskbar button, but keep layer reorder events out of the hook.
   uint flags=nativeIcons&&(id==0x8002||id==0x8003)?0u:2u;
   var h=SetWinEventHook(id,id,IntPtr.Zero,callback,0,0,flags);
   if(h!=IntPtr.Zero)hooks.Add(h);
  }
 }
 void CloseLayers(){
  settle.Stop();
  foreach(var item in surfaces.Values)item.Dispose();
  surfaces.Clear();
 }
 readonly Dictionary<string,Theme> overrides=new Dictionary<string,Theme>(StringComparer.OrdinalIgnoreCase);
 string targetId,targetName;
 Theme generalDraft;
 Theme ForDisplay(string id){
  Theme local;
  return id!=null&&overrides.TryGetValue(id,out local)?local:applied;
 }
 void SetAppearance(BitmapSource rendered){
  if(targetId==null){
   applied=selected.Copy();appliedFrame=rendered;
  }else{
   if(applied==null)applied=generalDraft.Copy();
   overrides[targetId]=selected.Copy();
  }
  previous=null;
 }
 void SyncBars(){
  if(nativeIcons&&adaptiveContrast)CheckShellColors();
  int oldExtra=PrimaryExtra();
  var unused=new HashSet<IntPtr>(surfaces.Keys);
  foreach(var shell in Bar.Shells()){
   Bar.RectPx r;
   if(!Bar.Measure(shell,out r))continue;
   unused.Remove(shell);
   Surface view;
   if(!surfaces.TryGetValue(shell,out view))surfaces.Add(shell,view=new Surface());
   int added=ArrangeSize(view,shell,r);
   if(!nativeIcons){
    int native=Math.Min(r.W,r.H);
    bool adapt=Pref(view.Monitor).Adaptive;
    view.Layer.CenterLane(view.Extra,added,r.Side);
    view.Layer.AdaptIcons(adapt?Bar.IconPixels(native,native+added):0);
   }
   var t=ForDisplay(view.Monitor);
   if(!view.Rect.Equals(r)){view.Group=System.Windows.Int32Rect.Empty;view.NextIcons=DateTime.MinValue;}
   ScheduleIcons(view,shell,r);
   int span=nativeIcons&&adaptiveContrast?Bar.TraySpan(shell,r):0;
   if(view.Span!=span||view.Light!=lightShell||view.Applied!=t||!view.Rect.Equals(r)||view.Added!=added){
    view.Added=added;view.Span=span;view.Light=lightShell;
    int w=r.W,h=r.H,side=r.Side;
    view.Applied=t;view.Rect=r;
    view.Layer.SetStyle(t.BaseColor,t.Transparency,t.Highlight,t.Icons,t.ThemeAccent);
    int fw=w+(side>=2?added:0),fh=h+(side<2?added:0);
    var frame=t==applied&&appliedFrame!=null&&appliedFrame.PixelWidth==fw&&appliedFrame.PixelHeight==fh&&side==edge?appliedFrame:t.Frame(fw,fh,side);
    if(nativeIcons&&iconContrast&&!view.Group.IsEmpty)
     frame=Shade(frame,t.Tint,side,Math.Min(w,h),view.Group.X,view.Group.Width,false,iconStrength);
    frame=ContrastFrame(frame,t.Tint,side,Math.Min(w,h),span,lightShell,clockStrength);
    if(added>0){
     view.Frame=new CroppedBitmap(frame,new System.Windows.Int32Rect(side==3?added:0,side==0?added:0,w,h));
     view.ExtraFrame=new CroppedBitmap(frame,new System.Windows.Int32Rect(side==2?w:0,side==1?h:0,side<2?w:added,side<2?added:h));
    }else view.Frame=frame;
   }
   if(nativeIcons)ApplyFade(view);
   if(nativeIcons)view.Layer.DrawBehind(view.Frame,shell,r);
   else view.Layer.Sync(view.Frame,shell);
   if(view.Extra!=null)view.Extra.Paint(view.ExtraFrame,t.BaseColor,t.Transparency,view.Layer.IsVisible);
  }
  foreach(var h in unused){surfaces[h].Dispose();surfaces.Remove(h);}
  if(oldExtra!=PrimaryExtra()&&page!=4)Refresh();
  SyncGlass(false);
  Report();
 }
 string previous;
 void Report(){
  int count=0;string reason="Aguardando o Explorer.";
  foreach(var v in surfaces.Values)if(v.Layer.IsVisible)count++;else reason=v.Layer.Reason;
  string message=count==0?reason:"Ativo   ·   "+count+" de "+surfaces.Count+" barras   ·   "+(overrides.Count==0?Composition.Names[applied.Material]:"Por monitor");
  if(nativeIcons&&count>0)message+="   ·   "+glass.Status;
  if(message!=previous){Status(message);previous=message;}
 }
}
