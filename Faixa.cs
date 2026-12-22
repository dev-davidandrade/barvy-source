using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Runtime.InteropServices;

// AppBar adjacente à barra nativa. Cada reserva pertence a uma única janela.
sealed class Faixa : Window {
 [StructLayout(LayoutKind.Sequential)] struct Data {
  public int cb;
  public IntPtr hwnd;
  public uint callback,edge;
  public Bar.RectPx rect;
  public IntPtr param;
 }
 [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint msg,ref Data data);
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int i);
 [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int i,int value);
 [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string message);
 static readonly uint callbackId=RegisterWindowMessage("Barvy.Dimensoes.Posicao");
 static readonly uint restart=RegisterWindowMessage("TaskbarCreated");
 Data data;
 bool registered,dirty=true;
 Bar.RectPx last;
 int amount;
 readonly Image art=new Image{Stretch=Stretch.Fill};
 readonly Border overflow=new Border{IsHitTestVisible=false};
 Bar owner;
 VisualBrush mirror;
 public void ShowIcons(bool visible){overflow.Visibility=visible?Visibility.Visible:Visibility.Hidden;}
 public void Align(Bar bar,Visual lane,Bar.RectPx native,double scale,int x,int y){
  owner=bar;
  var view=new Rect((data.rect.x-native.x-x)*scale,(data.rect.y-native.y-y)*scale,
                    data.rect.W*scale,data.rect.H*scale);
  if(mirror!=null&&mirror.Visual==lane&&mirror.Viewbox==view)return;
  mirror=new VisualBrush(lane){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=view,Stretch=Stretch.Fill};
  overflow.Background=mirror;
 }
 readonly IntPtr shell;
 public readonly bool Overlay;
 public Faixa(IntPtr nativeShell=default(IntPtr),bool overlay=false){
  Overlay=overlay;
  shell=nativeShell;
  WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
  Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;
  var root=new Grid{ClipToBounds=true};root.Children.Add(art);root.Children.Add(overflow);
  Width=Height=1;Content=root;
  data.cb=Marshal.SizeOf(typeof(Data));data.callback=callbackId;
  data.hwnd=new WindowInteropHelper(this).EnsureHandle();
  SetWindowLong(data.hwnd,-20,GetWindowLong(data.hwnd,-20)|0x80000|0x8000080|(shell==IntPtr.Zero?0:0x20));
  HwndSource.FromHwnd(data.hwnd).AddHook(Message);
  PreviewMouseDown+=BeginIconClick;
  PreviewMouseUp+=EndIconClick;
  LostMouseCapture+=delegate{pressed=Rect.Empty;};
 }
 Rect pressed=Rect.Empty;
 MouseButton button;
 void BeginIconClick(object sender,MouseButtonEventArgs e){
  if(owner==null||!pressed.IsEmpty||e.ClickCount<1)return;
  var at=System.Windows.Forms.Cursor.Position;
  var slot=owner.ExtensionSlot(at);
  if(slot.IsEmpty||!CaptureMouse())return;
  pressed=slot;button=e.ChangedButton;e.Handled=true;
 }
 void EndIconClick(object sender,MouseButtonEventArgs e){
  if(pressed.IsEmpty||e.ChangedButton!=button)return;
  var slot=pressed;pressed=Rect.Empty;ReleaseMouseCapture();e.Handled=true;
  if(owner!=null&&IsVisible&&Ready)owner.ActivateSlot(slot,button);
 }
 IntPtr Message(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
  if(msg==callbackId&&w.ToInt64()==1)dirty=true;
  if(msg==restart){registered=false;dirty=true;amount=0;}
  return IntPtr.Zero;
 }
 static bool Send(uint msg,ref Data d){return SHAppBarMessage(msg,ref d)!=UIntPtr.Zero;}
 public static Bar.RectPx Adjacent(Bar.RectPx r,int side,int extra){
  switch(side){
   case 0:r.bottom=r.y;r.y-=extra;break;
   case 1:r.y=r.bottom;r.bottom+=extra;break;
   case 2:r.x=r.right;r.right+=extra;break;
   case 3:r.right=r.x;r.x-=extra;break;
  }
  return r;
 }
 public bool Reserve(Bar.RectPx r,int side,int extra){
  if(!dirty&&(registered||Overlay)&&last.Equals(r)&&amount==extra)return true;
  dirty=false;
  var state=new Data{cb=data.cb};
  if((SHAppBarMessage(4,ref state).ToUInt64()&1)!=0)return false;
  if(Overlay){
   data.rect=Adjacent(r,side,extra);
   last=r;amount=extra;
   return Position();
  }
  if(!registered){registered=Send(0,ref data);if(!registered)return false;}
  data.edge=new uint[]{3,1,0,2}[side];
  var target=Adjacent(r,side,extra);
  data.rect=target;
  if(!Send(2,ref data))return false;
  switch(side){
   case 0:data.rect.y=data.rect.bottom-extra;break;
   case 1:data.rect.bottom=data.rect.y+extra;break;
   case 2:data.rect.right=data.rect.x+extra;break;
   case 3:data.rect.x=data.rect.right-extra;break;
  }
  if(!target.Equals(data.rect))return false;
  if(!last.Equals(r)||amount!=extra||!Placed()){
   if(!Send(3,ref data)||!target.Equals(data.rect))return false;
   if(!Position())return false;
  }
  last=r;amount=extra;return true;
 }
 public bool Ready{get{return (Overlay||registered)&&Placed();}}
 bool Placed(){
  Bar.RectPx rect;return GetWindowRect(data.hwnd,out rect)&&rect.Equals(data.rect);
 }
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Bar.RectPx rect);
 bool Position(){
  var p=data.rect;
  return SetWindowPos(data.hwnd,shell==IntPtr.Zero?new IntPtr(-1):shell,p.x,p.y,p.W,p.H,0x210);
 }
 public void Paint(BitmapSource src,Color? bg,double transparency,bool visible){
  if(art.Source!=src){
   art.Source=src;((Grid)Content).Background=bg.HasValue?new SolidColorBrush(bg.Value):Brushes.Transparent;
  }
  Opacity=1-transparency;
  if(!visible){if(IsVisible)Hide();return;}
  if(!IsVisible){Show();Position();}
  else if(!Placed()||(shell!=IntPtr.Zero&&((GetWindowLong(data.hwnd,-20)^GetWindowLong(shell,-20))&8)!=0))Position();
 }
 protected override void OnClosing(System.ComponentModel.CancelEventArgs e){
  overflow.Background=null;mirror=null;owner=null;
  if(registered){registered=false;Send(1,ref data);}
  base.OnClosing(e);
 }
}