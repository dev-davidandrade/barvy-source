using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Linq;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;

partial class Barvy {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct DisplayInfo {
  public int cb;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string description;
  public int flags;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string id;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string key;
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern bool EnumDisplayDevices(string device,int index,ref DisplayInfo info,uint flags);
 readonly Dictionary<string,string> displayIds=new Dictionary<string,string>();
 string DisplayId(Screen screen){
  string name=screen.DeviceName,id;
  if(displayIds.TryGetValue(name,out id))return id;
  var info=new DisplayInfo{cb=Marshal.SizeOf(typeof(DisplayInfo))};
  id=EnumDisplayDevices(name,0,ref info,1)&&!string.IsNullOrEmpty(info.id)?info.id:name;
  displayIds[name]=id;return id;
 }
 static string ScreenLabel(Screen s){
  return s.Primary?"Principal":"Monitor "+s.DeviceName.Substring(s.DeviceName.LastIndexOf("DISPLAY")+7);
 }
 bool watchDisplays;
 string topology;
 readonly DispatcherTimer displaySettle=new DispatcherTimer();
 // Explorer and the taskbar visuals may finish rebuilding at different times.
 static readonly int[] refreshDelays={800,2200,4500,9000,18000};
 int refreshStep;
 DateTime nextCheck;
 int coveredChecks,repairs;
 void CheckTransparency(){
  if(!nativeIcons||applied==null||surfaces.Count==0||DateTime.UtcNow<nextCheck)return;
  nextCheck=DateTime.UtcNow.AddSeconds(5);
  if(Bar.ExternalGlass)return;
  bool covered=false;
  foreach(var pair in surfaces){
   var v=pair.Value;
   if(v.Applied!=null&&v.Applied.Texture&&v.Applied.Alpha>=.8&&v.Layer.BackgroundCovered(v.Frame)){
    covered=true;break;
   }
  }
  if(!covered){coveredChecks=repairs=0;return;}
  if(++coveredChecks<2){nextCheck=DateTime.UtcNow.AddMilliseconds(900);return;}
  coveredChecks=0;
  if(repairs++<2){
   SyncGlass(true);
   nextCheck=DateTime.UtcNow.AddSeconds(8);
  }else{
   Status("A barra parece opaca. Reaplique o tema para tentar novamente.");
   nextCheck=DateTime.UtcNow.AddMinutes(1);
  }
 }
 void ScheduleTransparency(){
  coveredChecks=repairs=0;nextCheck=DateTime.UtcNow.AddSeconds(2);
  displaySettle.Stop();refreshStep=0;
  if(closing||applied==null)return;
  displaySettle.Interval=TimeSpan.FromMilliseconds(refreshDelays[0]);
  displaySettle.Start();
 }
 void RefreshTransparency(){
  displaySettle.Stop();
  if(closing||applied==null)return;
  SyncGlass(true);
  if(++refreshStep>=refreshDelays.Length)return;
  displaySettle.Interval=TimeSpan.FromMilliseconds(refreshDelays[refreshStep]);
  displaySettle.Start();
 }
 static string TrayState(IntPtr handle){
  Bar.RectPx r;
  return handle.ToString()+(Bar.Measure(handle,out r)?":"+r.W+"x"+r.H:":waiting");
 }
 static string Topology(){
  return string.Join("|",Screen.AllScreens.Select(s=>s.DeviceName+s.Bounds+s.Primary))+";"+string.Join(",",Bar.Shells().Select(TrayState));
 }
 void InitDisplays(){
  watchDisplays=true;
  displaySettle.Tick+=delegate{RefreshTransparency();};
  CheckDisplays();
 }
 void ScreenChanged(object sender,EventArgs args){
  win.Dispatcher.BeginInvoke(new Action(delegate{
   if(closing)return;
   DisplayEvent("Configuração de telas alterada pelo Windows");
   topology=null;monitorList=null;Tick();
  }));
 }
 DateTime nextTopology;
 void CheckDisplays(){
  // Display notifications invalidate topology immediately. Poll as a fallback.
  if(topology!=null&&DateTime.UtcNow<nextTopology)return;
  nextTopology=DateTime.UtcNow.AddSeconds(2);
  string current=Topology();
  if(current==topology)return;
  topology=current;displayIds.Clear();
  var screens=Screen.AllScreens;
  DisplayEvent("Monitores detectados · "+screens.Length+"   Barras visíveis · "+Bar.Shells().Count(h=>{Bar.RectPx r;return Bar.Measure(h,out r);}));
  var screen=screens.FirstOrDefault(x=>DisplayId(x)==targetId)??Screen.PrimaryScreen;
  if(screen==null)return;
  string id=DisplayId(screen);
  if(screens.Length==1&&!overrides.ContainsKey(id))id=null;
  if(targetId!=id){
   if(targetId==null)generalDraft=(applied??selected).Copy();
   if(cardActions==null)selected=(ForDisplay(id)??generalDraft??selected).Copy();
   targetId=id;
   if(id==null)generalDraft=null;
  }
  targetName=id==null?null:ScreenLabel(screen);
  ScheduleTransparency();
  if(page==0||page==5)Go(page,cardActions!=null);
  else Refresh();
 }
 int draftHeight;
 Bar.RectPx draftRect;
 readonly DispatcherTimer sizePreview=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
 // One opacity curve in physical pixels, even where the two windows meet.
 static int FadeDepth(int percent,int native,int added,bool overlay=false){
  // The window and the desktop are different backdrops. Meet the shell at full opacity.
  if(overlay&&added>0){
   if(percent<=0||added<2)return 0;
   return Math.Max(2,(int)Math.Round((added-1)*percent/100d));
  }
  return percent<=0?0:Math.Max(2,(int)Math.Round((added+native/5)*percent/100d));
 }
 static Brush EdgeMask(int side,int length,int offset,int depth){
  if(depth<=offset||length<=0)return null;
  bool reverse=side==1||side==2;
  var end=side<2?new Point(0,1):new Point(1,0);
  var mask=new LinearGradientBrush{StartPoint=reverse?end:new Point(),EndPoint=reverse?new Point():end};
  int count=Math.Min(length,depth-offset);
  for(int i=0;i<count;i++){
   double t=(offset+i)/(double)Math.Max(1,depth-1);
   byte alpha=(byte)Math.Round(255*t*t*(3-2*t));
   mask.GradientStops.Add(new GradientStop(Color.FromArgb(alpha,255,255,255),(i+.5)/length));
  }
  mask.Freeze();return mask;
 }
 void ApplyFade(Surface v){
  int native=Math.Min(v.Rect.W,v.Rect.H),side=v.Rect.Side;
  int depth=FadeDepth(Pref(v.Monitor).Fade,native,v.Added,v.Extra!=null&&v.Extra.Overlay);
  if(v.FadeDepth==depth&&v.FadeSide==side&&v.FadeAdded==v.Added&&v.FadeNative==native)return;
  v.FadeDepth=depth;v.FadeSide=side;v.FadeAdded=v.Added;v.FadeNative=native;
  ((UIElement)v.Layer.Content).OpacityMask=EdgeMask(side,native,v.Added,depth);
  if(v.Extra!=null)((UIElement)v.Extra.Content).OpacityMask=EdgeMask(side,v.Added,0,depth);
 }
 void PreviewSize(){
  sizePreview.Stop();
  if(page!=4||draftHeight==0)return;
  int side=draftRect.Side;
  int w=side<2?draftRect.W:draftHeight,h=side<2?draftHeight:draftRect.H;
  var sample=ForDisplay(chosenScreen)??selected;
  var frame=sample.Frame(w,h,side);
  int native=Math.Min(draftRect.W,draftRect.H);
  int depth=FadeDepth(Pref(chosenScreen).Fade,native,Math.Max(0,draftHeight-native),Pref(chosenScreen).Overlay);
  var preview=E<Image>("Preview");
  E<Border>("PreviewBase").Background=Brushes.Transparent;
  var raw=frame;
  frame=Art.Draw(w,h,g=>{
   if(depth>0)g.PushOpacityMask(EdgeMask(side,draftHeight,0,depth));
   var bounds=new Rect(0,0,w,h);
   g.DrawRectangle(new SolidColorBrush(sample.Tint),null,bounds);
   g.DrawImage(raw,bounds);
   if(depth>0)g.Pop();
  });
  preview.Source=Art.Orient(frame,side==2?3:side==3?2:0);
  preview.Opacity=1-sample.Transparency;
  E<TextBlock>("Size").Text="Prévia   ·   "+Dimensions(w,h)+"   ·   "+sample.Name;
  E<TextBlock>("Label").Text=sample.Name+"   ·   "+Composition.Names[sample.Material];
  E<Grid>("Canvas").Height=160;
  var icons=E<StackPanel>("Icons");
  int pixels=draftAdaptive?Bar.IconPixels(native,draftHeight):0;
  PreviewScale(icons,pixels,native);
  icons.RenderTransform=Transform.Identity;
 }
 sealed class SizePrefs {
  public int Height,Custom=72,Fade;
  public bool Locked=true,Adaptive,Overlay;
 }
 readonly Dictionary<string,SizePrefs> dimensions=new Dictionary<string,SizePrefs>();
 string chosenScreen,monitorList,trialScreen;
 int trialHeight;
 bool draftAdaptive;
 SizePrefs Pref(string id){
  SizePrefs p;
  if(!dimensions.TryGetValue(id,out p))dimensions.Add(id,p=new SizePrefs());
  return p;
 }
 void ResetSizes(){foreach(var p in dimensions.Values)p.Height=0;}
 void SaveSizes(XElement doc){
  foreach(var entry in dimensions){
   var p=entry.Value;
   doc.Add(new XElement("display",new XAttribute("id",entry.Key),new XAttribute("height",p.Height),
    new XAttribute("custom",p.Custom),new XAttribute("overlay",p.Overlay),new XAttribute("fade",p.Fade),new XAttribute("adaptive",p.Adaptive),new XAttribute("locked",p.Locked)));
  }
 }
 void ReadSizes(XElement doc){
  dimensions.Clear();
  foreach(var item in doc.Elements("display")){
   string id=(string)item.Attribute("id");int height,custom;bool locked,adaptive;
   if(String.IsNullOrEmpty(id)||!int.TryParse((string)item.Attribute("height"),out height)||
    (height!=0&&height<32)||height>160||!int.TryParse((string)item.Attribute("custom"),out custom)||
    custom<32||custom>160)continue;
   int fade;int.TryParse((string)item.Attribute("fade"),out fade);
   dimensions[id]=new SizePrefs{Overlay=(bool?)item.Attribute("overlay")??false,Fade=Math.Max(0,Math.Min(100,fade)),Height=height,Custom=custom,Adaptive=bool.TryParse((string)item.Attribute("adaptive"),out adaptive)&&adaptive,Locked=!bool.TryParse((string)item.Attribute("locked"),out locked)||locked};
  }
 }
 static string MonitorList(){
  var list=new List<string>();
  foreach(var shell in Bar.Shells()){
   Bar.RectPx r;
   if(Bar.Measure(shell,out r))list.Add(Screen.FromHandle(shell).DeviceName+":"+r.W+"x"+r.H);
  }
  return string.Join("|",list);
 }
 int ArrangeSize(Surface v,IntPtr shell,Bar.RectPx r){
  var screen=Screen.FromHandle(shell);
  string id=DisplayId(screen);
  int total=trialScreen==id?trialHeight:Pref(id).Height;
  int extra=total-Math.Min(r.W,r.H);
  if(v.Monitor!=id){v.Release();v.Monitor=id;v.Applied=null;}
  if(extra<=0||!screen.Bounds.Contains(new System.Drawing.Rectangle(r.x,r.y,r.W,r.H))){
   v.Release();return 0;
  }
  var prefs=Pref(id);
  bool overlay=nativeIcons&&prefs.Overlay&&prefs.Fade>0;
  if(v.Extra!=null&&v.Extra.Overlay!=overlay){v.Release();v.Applied=null;}
  if(v.Extra==null)v.Extra=new Faixa(nativeIcons?shell:IntPtr.Zero,overlay);
  if(v.Extra.Reserve(r,r.Side,extra))return extra;
  v.Release();return 0;
 }
 bool Reserved(string id,int height){
  foreach(var v in surfaces.Values)
   if(v.Monitor==id&&v.Extra!=null&&v.Extra.Ready&&v.Added>0&&Math.Min(v.Rect.W,v.Rect.H)+v.Added==height)return true;
  return false;
 }
 void TestHeight(string id,int value){
  var p=Pref(id);
  if(p.Locked||applied==null||trialScreen!=null)return;
  trialScreen=id;trialHeight=value;
  try{
   SyncBars();
   if(!Reserved(id,value)){
    MessageBox.Show(win,"O Windows não liberou espaço junto à barra. Verifique a ocultação automática e outras barras encaixadas.","Dimensões");
    return;
   }
   if(ConfirmSize(id,value)){
    p.Height=value;p.Locked=true;SaveState();
   }
  }finally{
   trialScreen=null;
   if(!closing){SyncBars();Go(4);}
  }
 }
 bool ConfirmSize(string id,int value){
  var dialog=new Window{Owner=win,Title="Barvy  ·  Dimensões",Width=450,Height=206,ResizeMode=ResizeMode.NoResize,
   WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=win.Background,FontFamily=win.FontFamily,
   ShowInTaskbar=false,Resources=win.Resources};
  if(testing){dialog.WindowStartupLocation=WindowStartupLocation.Manual;dialog.Left=-30000;dialog.Top=-30000;dialog.ShowActivated=false;}
  var panel=new StackPanel{Margin=new Thickness(21)};
  panel.Children.Add(T("Manter a faixa de "+value+" px?",20,true));
  var label=T("",14,false,"#BAC9EF");label.Margin=new Thickness(0,6,0,18);panel.Children.Add(label);
  var row=new UniformGrid{Columns=2};
  var cancel=Btn("Reverter",delegate{dialog.DialogResult=false;});cancel.IsCancel=true;
  var watch=System.Diagnostics.Stopwatch.StartNew();
  var keep=Btn("Manter e bloquear",delegate{dialog.DialogResult=watch.Elapsed.TotalSeconds<15&&Reserved(id,value);});
  keep.Background=B("#8CA9FF");keep.Foreground=B("#071228");keep.Margin=new Thickness(8,0,0,0);
  row.Children.Add(cancel);row.Children.Add(keep);panel.Children.Add(row);dialog.Content=panel;
  var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
  Action update=delegate{
   int left=15-(int)watch.Elapsed.TotalSeconds;
   if(left<=0||!Reserved(id,value)){dialog.DialogResult=false;return;}
   label.Text="Reversão automática em "+left+" s";
  };
  tick.Tick+=delegate{update();};dialog.Loaded+=delegate{update();tick.Start();};
  try{return dialog.ShowDialog()==true;}finally{tick.Stop();}
 }
 void SizePage(){
  draftHeight=0;monitorList=MonitorList();
  var monitors=new WrapPanel();
  body.Children.Add(T("Monitor",19,true));
  monitors.Margin=new Thickness(0,9,0,13);body.Children.Add(monitors);
  var map=new Dictionary<string,Bar.RectPx>();
  foreach(var h in Bar.Shells()){
   Bar.RectPx r;if(Bar.Measure(h,out r))map[DisplayId(Screen.FromHandle(h))]=r;
  }
  if(map.Count==0){body.Children.Add(T("Nenhuma barra disponível."));return;}
  if(chosenScreen==null||!map.ContainsKey(chosenScreen))chosenScreen=map.Keys.First();
  foreach(var screen in Screen.AllScreens){
   string key=DisplayId(screen);
   var btn=Btn((screen.Primary?"Principal":"Monitor "+screen.DeviceName.Substring(screen.DeviceName.LastIndexOf("DISPLAY")+7))+"   ·   "+Dimensions(screen.Bounds.Width,screen.Bounds.Height),delegate{chosenScreen=key;Go(4);});
   btn.IsEnabled=map.ContainsKey(key);btn.Margin=new Thickness(0,0,8,4);
   if(key==chosenScreen)btn.Background=B("#384366");monitors.Children.Add(btn);
  }
  string id=chosenScreen;
  var p=Pref(id);var rect=map[id];int native=Math.Min(rect.W,rect.H);
  var head=new DockPanel();
  var toggle=Btn(p.Locked?"Desbloquear ajustes":"Bloquear ajustes",delegate{p.Locked=!p.Locked;SaveState();Go(4);});
  Right(head,toggle);
  head.Children.Add(T((p.Locked?"Bloqueado":"Em edição")+"    ·    "+(Reserved(id,p.Height)?p.Height+" px":"Windows · "+native+" px"),17,true));
  body.Children.Add(head);
  var note=T("",14,false,"#B6C1D7");
  note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,9,0,4);body.Children.Add(note);
  var fadeRow=new DockPanel{Height=36,Margin=new Thickness(0,6,0,0)};
  var fadeLabel=T("Suavizar borda",15,true);fadeLabel.Width=148;fadeRow.Children.Add(fadeLabel);
  var amount=T("",14,true,"#ABC2FF");amount.Width=100;amount.TextAlignment=TextAlignment.Right;Right(fadeRow,amount);
  var fade=new Slider{Minimum=0,Maximum=100,Value=p.Fade,TickFrequency=1,IsSnapToTickEnabled=true,
   VerticalAlignment=VerticalAlignment.Center,ToolTip="Largura do degradê junto à área de trabalho. Zero desliga o efeito."};
  Action showFade=delegate{amount.Text=p.Fade==0?"Desligado":p.Fade+"%";};
  var overlay=new ToggleButton{Content=T("Sobrepor o degradê às janelas",15,true),IsChecked=p.Overlay,
   Style=(Style)win.FindResource("ContrastToggle"),
   IsEnabled=p.Fade>0,Foreground=Brushes.White,Margin=new Thickness(0,4,0,0),
   ToolTip="Com a borda suavizada e a barra ampliada, as janelas passam por trás da faixa extra. Os cliques atravessam a faixa."};
  overlay.Click+=delegate{
   p.Overlay=overlay.IsChecked==true;
   if(applied!=null)SyncBars();
   SaveState();
  };
  fade.ValueChanged+=delegate{
   bool wasEnabled=p.Fade>0;
   p.Fade=(int)fade.Value;showFade();
   overlay.IsEnabled=p.Fade>0;
   if(p.Overlay&&wasEnabled!=overlay.IsEnabled&&applied!=null)SyncBars();
   foreach(var v in surfaces.Values)if(nativeIcons&&v.Monitor==id)ApplyFade(v);
   if(!sizePreview.IsEnabled)sizePreview.Start();
   saveChanges.Stop();saveChanges.Start();
  };
  showFade();fadeRow.Children.Add(fade);body.Children.Add(fadeRow);body.Children.Add(overlay);
  MaterialDivider();
  body.Children.Add(T("Perfis de tamanho",18,true));
  var presets=new UniformGrid{Columns=3,Margin=new Thickness(-4,9,-4,14)};
  var row=new DockPanel();
  var readout=T("",16,true);readout.Width=90;readout.TextAlignment=TextAlignment.Right;Right(row,readout);
  var slider=new Slider{Minimum=Math.Max(native,32),Maximum=Math.Max(native,160),Value=Math.Max(native,p.Height>0?p.Height:p.Custom),
   TickFrequency=1,IsSnapToTickEnabled=true,VerticalAlignment=VerticalAlignment.Center};
  var test=Btn("Testar por 15 s",delegate{TestHeight(id,(int)slider.Value);});
  var save=Btn("Salvar personalizado",delegate{p.Custom=(int)slider.Value;SaveState();Go(4);});
  var list=new List<Button>();
  foreach(var preset in new[]{60,72,96}){
   int size=preset;string name=size==60?"Confortável":size==72?"Amplo":"Cinema";
   var b=Btn(name+"   ·   "+size+" px",delegate{slider.Value=size;});
   b.Margin=new Thickness(4);b.IsEnabled=!p.Locked&&size>native;presets.Children.Add(b);list.Add(b);
  }
  body.Children.Add(presets);
  var custom=Btn("Personalizado   ·   "+p.Custom+" px",delegate{slider.Value=p.Custom;});
  custom.IsEnabled=!p.Locked&&p.Custom>native;custom.Margin=new Thickness(0,0,14,0);
  DockPanel.SetDock(custom,Dock.Left);row.Children.Add(custom);row.Children.Add(slider);body.Children.Add(row);
  slider.IsEnabled=!p.Locked&&native<160;
  Action refresh=delegate{
   int size=(int)slider.Value;
   draftHeight=size;draftRect=rect;draftAdaptive=!nativeIcons&&p.Adaptive;
   int pixels=draftAdaptive&&size>native?Bar.IconPixels(native,size):native/2;
   note.Text=nativeIcons?"A textura se expande. Os ícones e o relógio mantêm o tamanho e a posição do Windows.":"Ícones de apps e Iniciar · "+pixels+" px   ·   Ajuste automático disponível em Ícones.";
   if(!sizePreview.IsEnabled)sizePreview.Start();
   readout.Text=size+" px";
   save.IsEnabled=!p.Locked&&size>native&&size!=p.Custom;
   test.IsEnabled=!p.Locked&&size>native&&applied!=null;
   for(int i=0;i<3;i++)list[i].Background=B(size==new[]{60,72,96}[i]?"#384366":"#1F2433");
  };
  slider.ValueChanged+=delegate{refresh();};refresh();
  var hint=T(applied==null?"Aplique um tema para testar.":p.Locked?"Desbloqueie para testar outro tamanho.":"Se você não confirmar, o tamanho anterior volta em 15 segundos.",14,false,"#B6C1D7");
  hint.Margin=new Thickness(0,18,0,12);body.Children.Add(hint);
  var actions=new WrapPanel();
  var reset=Btn("Restaurar tamanho do Windows",delegate{p.Height=0;SaveState();if(applied!=null)SyncBars();Go(4);});
  reset.IsEnabled=p.Height!=0;test.Background=B("#8CA9FF");test.Foreground=B("#071228");
  foreach(var b in new[]{test,save,reset}){b.Margin=new Thickness(0,0,9,4);actions.Children.Add(b);}
  body.Children.Add(actions);
 }
}