using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
partial class Bar {
 internal static bool CheckClipTransitions(){
  var bar=new Bar();
  try{
   bar.ready=true;bar.cutout=Brushes.Black;
   for(int i=0;i<3;i++){
    int token=bar.revision;
    if(!bar.HoldForCapture(true)||!bar.HoldForCapture(true)||bar.revision!=token+1)return false;
    if(bar.HoldForCapture(false)||bar.clipping||!bar.ready||bar.cutout!=Brushes.Black||bar.next!=DateTime.MinValue)return false;
   }
   bar.Pause("fullscreen",true);
   if(!bar.ready)return false;
   bar.Pause("layout");
   return !bar.ready;
  }finally{bar.Close();}
 }
}
partial class Barvy {
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
 static int ProbeWindow(){
  var app=new Application();
  var close=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
  close.Tick+=delegate{app.Shutdown();};close.Start();
  var probe=new Window{Width=160,Height=70,ShowActivated=false,Title="Barvy QA"};
  if(Environment.GetEnvironmentVariable("BARVY_ICON_QA")=="1")
   foreach(var screen in System.Windows.Forms.Screen.AllScreens)if(!screen.Primary){
    probe.WindowStartupLocation=WindowStartupLocation.Manual;probe.Left=screen.Bounds.Left+80;probe.Top=screen.Bounds.Bottom-240;break;
   }
  return app.Run(probe);
 }
 static void Pump(int ms){
  var frame=new DispatcherFrame();
  var check=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
  check.Tick+=delegate{frame.Continue=false;};
  check.Start();Dispatcher.PushFrame(frame);check.Stop();
 }
 void Press(string caption){
  foreach(var panel in body.Children){
   var grid=panel as System.Windows.Controls.Panel;
   if(grid==null)continue;
   foreach(var child in grid.Children){
    var btn=child as System.Windows.Controls.Button;
    if(btn==null||btn.Content as string!=caption)continue;
    btn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));return;
   }
  }
  throw new Exception(caption);
 }
 void CheckState(){
  var pixels=new byte[240*48*4];
  for(int y=40;y<43;y++)for(int x=0;x<240;x++)if((x>=65&&x<81)||(x>=117&&x<123))
   for(int c=0;c<3;c++)pixels[(y*240+x)*4+c]=220;
  var detected=new List<Bar.Mark>();
  var slots=new List<Rect>{new Rect(28,0,44,48),new Rect(72,0,44,48)};
  var mask=(ImageBrush)Bar.Cutout(pixels,240,48,true,slots,null,null,detected);
  Require(mask!=null&&detected.Count==2&&detected[0].X==73&&detected[0].Wide&&detected[1].X==120&&!detected[1].Wide&&pixels[(41*240+73)*4+3]==0,"moving marks");
  Go(3);
  foreach(bool value in new[]{true,false}){
   selected.Texture=value;
   foreach(var name in Composition.Names){Press(name);Require(selected.Texture==value,"texture "+name);}
  }
  CommitChange();Restore();
  var original=selected;
  var imported=new Theme("sample",original.Source,4){FileName=Path.GetFullPath("obj/Aurora.png")};
  themes.Insert(0,imported);
  Choose(imported);selected.Band=.31;selected.Transparency=.62;selected.BaseMode=2;selected.Glow=Colors.Orange;selected.Custom=Colors.Teal;selected.Mirror=true;selected.Material=5;selected.Power=.29;selected.Alpha=.62;
  profile=Path.GetFullPath("obj/test-profile.xml");
  testing=false;applied=selected.Copy();
  overrides["QA"]=original.Copy();overrides["QA"].Zoom=1.7;overrides["QA"].Icons.Size=5;
  clockStrength=.47;closeToTray=false;iconStrength=.63;iconContrast=false;SaveState();clockStrength=1;closeToTray=true;iconContrast=true;iconStrength=1;overrides.Clear();themes.Remove(imported);
  selected=original;applied=null;
  Require(LoadState()&&selected.Band==.31&&selected.Transparency==.62&&selected.Glow==Colors.Orange&&selected.Tint==Colors.Teal&&selected.BaseColor==Colors.Teal&&selected.Mirror&&selected.Power==.29&&selected.Alpha==.62&&selected.Material==5&&selected.Mode==4,"restore profile");
  Require(adaptiveContrast&&!iconContrast&&iconStrength==.63&&clockStrength==.47&&!closeToTray,"contrast profile");clockStrength=1;closeToTray=true;iconContrast=true;iconStrength=1;
  Require(ForDisplay("QA").Source==original.Source&&ForDisplay("QA").Zoom==1.7&&ForDisplay("QA").Icons.Size==5&&ForDisplay("other")==null,"monitor profile");
  overrides.Clear();
  selected.ThemeGlow=true;
  var light=selected.Highlight;selected.Custom=Colors.Red;
  Require(light==selected.Highlight&&light!=selected.Glow&&selected.Tint==Colors.Red,"independent highlight");
  applied=selected.Copy();SaveState();themes.Remove(selected);selected.ThemeGlow=false;Require(LoadState()&&selected.ThemeGlow&&selected.Highlight==light,"theme highlight profile");
  ChangeVisibility(original);ChangeVisibility(selected);hidden.Clear();themes.Remove(selected);
  Require(LoadState()&&Hidden(original)&&Hidden(selected),"persist hidden themes");
  ChangeVisibility(original);Require(!Hidden(original),"unhide");
  RemoveImage(selected);Require(hidden.Count==0,"clear hidden import");
  Require(themes.Count==3&&File.Exists(imported.FileName),"remove");
  RemoveImage(original);Require(themes.Count==3,"builtins");
  Require(!LoadState(),"restore disabled");
  testing=true;selected=themes[0];selected.Band=selected.Transparency=0;selected.Mirror=false;selected.Material=0;selected.Alpha=.9;Status("Escolha uma textura e aplique na barra.");
 }
 static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
 void CheckBlur(List<string> log){
  var src=themes[0].Render(192,48);
  var opaque=Art.Draw(192,48,g=>g.DrawRectangle(Brushes.Gray,null,new Rect(0,0,192,48)));
  foreach(int mode in new[]{2,3,4,5}){
   var frame=Composition.Compose(opaque,0,mode,Colors.Red,.83,true);
   var pixels=new byte[192*48*4];frame.CopyPixels(pixels,192*4,0);
   for(int y=0;y<48;y++){
    int i=(y*192+90)*4;
    Require(pixels[i+3]==255,"opaque blurred edges");
    Require(mode==2?pixels[i+2]==pixels[i]:pixels[i+2]>pixels[i]+20,"material color");
   }
  }
  log.Add("tint and opaque edges OK");
  foreach(int mode in new[]{2,3,5}){
   byte[] prev=new byte[192*48*4];src.CopyPixels(prev,192*4,0);
   double peak=0;string changes="";
   for(int step=1;step<=100;step++){
    var f=Composition.Compose(src,0,mode,Colors.Navy,step/100d,true);
    byte[] now=new byte[prev.Length];f.CopyPixels(now,192*4,0);
    long sum=0;
    for(int i=0;i<now.Length;i++)sum+=Math.Abs(now[i]-prev[i]);
    double delta=sum/(192d*48*3);
    if(step<=2){changes+=" "+delta.ToString("F3");Require(delta>0&&delta<2,"first steps "+delta);}
    peak=Math.Max(peak,delta);prev=now;
   }
   log.Add(Composition.Names[mode]+" RGB delta first two="+changes+" max="+peak.ToString("F3"));
  }
 }
 void CheckLive(List<string> log){
  Go(0);Require(E<System.Windows.Controls.Button>("Apply")==null,"no duplicate apply");
  Go(3);Require(cardActions==null,"material apply");
  var sliders=new List<System.Windows.Controls.Slider>();
  foreach(var element in body.Children){
   var row=element as System.Windows.Controls.DockPanel;
   if(row!=null)foreach(var item in row.Children)if(item is System.Windows.Controls.Slider)sliders.Add((System.Windows.Controls.Slider)item);
  }
  Require(sliders.Count==4,"material sliders");
  var cards=(System.Windows.Controls.Primitives.UniformGrid)body.Children[body.Children.Count-1];
  foreach(System.Windows.Controls.Border card in cards.Children){
   var panel=(System.Windows.Controls.StackPanel)card.Child;
   var row=(System.Windows.Controls.DockPanel)panel.Children[1];
   sliders.Add((System.Windows.Controls.Slider)row.Children[1]);
  }
  sliders[4].Value=41;sliders[5].Value=33;Pump(100);
  Require(clockStrength==.41&&iconStrength==.33,"independent contrast");
  sliders[4].Value=100;sliders[5].Value=100;Pump(100);
  for(int i=0;i<2;i++){
   full=i==1;
   for(int j=1;j<=20;j++)sliders[2].Value=.01*j+i*.1;
   Pump(160);
   Require(full==(i==1)&&Math.Abs(applied.Band-sliders[2].Value)<.0001,"live width and zoom");
  }
  var prior=output;sliders[3].Value=.5;Pump(140);
  Require(prior==output&&applied.Transparency==.5,"opacity reuse");
  foreach(var item in surfaces.Values)Require(item.Layer.Opacity==.5,"real opacity");
  TaskListChanged();
  foreach(var item in surfaces.Values)if(item.Layer.IsVisible)Require(item.Layer.Moving==!nativeIcons,"motion");
  Pump(950);
  foreach(var item in surfaces.Values)if(item.Layer.IsVisible)Require(!item.Layer.Moving,"settle");
  full=false;selected.Transparency=selected.Band=0;
  Restore();
  log.Add("live zoom, final drag, opacity cache, motion recovery OK");
  var sample=selected.Copy();sample.Texture=true;
  foreach(int effect in new[]{0,3}){
   sample.Material=effect;
   var sw=System.Diagnostics.Stopwatch.StartNew();
   for(int i=0;i<10;i++){
    sample.Power=.31+i*.04;
    sample.Frame(2560,48,0);sample.Frame(1080,48,0);
   }
   log.Add("two strips "+Composition.Names[sample.Material]+" ms/frame "+sw.Elapsed.TotalMilliseconds/10);
  }
 }
 static void CheckHover(System.Windows.Controls.Button button){
  var over=(FrameworkElement)button.Template.FindName("over",button);
  Require(over.ActualWidth>0&&over.RenderSize==button.RenderSize,"hover coverage "+button.Name);
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SystemParametersInfo(int what,int param,out Bar.RectPx area,int flags);
 static Bar.RectPx Work(){
  Bar.RectPx r;Require(SystemParametersInfo(48,0,out r,0),"work area");return r;
 }
 void CheckDimensions(List<string> log){
  var a=new Bar.RectPx{x=10,y=20,right=110,bottom=68};
  for(int side=0;side<4;side++){
   var b=Faixa.Adjacent(a,side,24);
   Require((side<2?b.H==24&&b.W==100:b.W==24&&b.H==48),"edge geometry");
  }
  var xml=new System.Xml.Linq.XElement("barvy");
  Require(Bar.IconPixels(48,48)==0&&Bar.IconPixels(48,60)==28&&Bar.IconPixels(48,72)==32&&Bar.IconPixels(48,96)==32&&Bar.IconPixels(72,96)==44,"adaptive curve");
  foreach(bool vertical in new[]{true,false}){
   int width=vertical?48:132;
   var data=new byte[132*48*4];
   for(int x=54;x<78;x++)for(int y=12;y<36;y++)data[(vertical?x*width+y:y*width+x)*4+3]=255;
   Bar.Enlarge(data,width,vertical?132:48,new List<Rect>{vertical?new Rect(0,44,48,44):new Rect(44,0,44,48)},32);
   for(int x=0;x<132;x++)for(int y=0;y<48;y++)
    Require((data[(vertical?x*width+y:y*width+x)*4+3]!=0)==(x>=50&&x<82&&y>=8&&y<40),"icon bounds");
  }
  log.Add("adaptive sizes, horizontal and vertical hit bounds OK");
  dimensions.Clear();Pref("A").Overlay=true;Pref("A").Fade=75;Pref("A").Adaptive=true;Pref("A").Height=72;Pref("B").Custom=93;Pref("B").Locked=false;
  SaveSizes(xml);ReadSizes(xml);
  Require(Pref("A").Overlay&&!Pref("B").Overlay&&Pref("A").Fade==75&&Pref("B").Fade==0&&Pref("A").Adaptive&&!Pref("B").Adaptive&&Pref("A").Height==72&&Pref("A").Locked&&Pref("B").Custom==93&&!Pref("B").Locked&&Pref("B").Height==0,"profiles");
  dimensions.Clear();
  log.Add("edge geometry and independent profiles OK");
  foreach(bool light in new[]{false,true}){
   var image=Art.Draw(640,48,g=>g.DrawRectangle(light?Brushes.Black:Brushes.White,null,new Rect(0,0,640,48)));
   Require(ContrastFrame(image,Colors.Gray,0,48,84,!light)==image,"readable contrast");
   Require(Shade(image,Colors.Gray,0,48,180,180,light,0)==image,"zero strength");
   int lastLevel=0;
   foreach(double gain in new[]{.5,1,1.5}){
    var icon=Shade(image,Colors.Gray,0,48,180,180,light,gain);
    var point=new byte[4];icon.CopyPixels(new Int32Rect(250,24,1,1),point,4,0);
    int level=light?point[0]:255-point[0];
    Require(level>lastLevel,"icon strength");lastLevel=level;
   }
   var changed=ContrastFrame(image,Colors.Gray,0,48,84,light);
   var qaa=new byte[640*48*4];var qab=new byte[qaa.Length];
   image.CopyPixels(qaa,2560,0);changed.CopyPixels(qab,2560,0);
   for(int k=0;k<qaa.Length;k++)if(k%2560<460*4)Require(qaa[k]==qab[k],"outside tray");
   Require(Math.Abs(qaa[2556]-qab[2556])>100,"clock contrast");
  }
  log.Add("Contrast light/dark + untouched background OK");
  if(nativeIcons&&Environment.GetEnvironmentVariable("BARVY_ICON_QA")=="1"){
   hooks.Clear();Watch();
   selected=themes.Find(t=>t.Name=="Kyoto").Copy();selected.Mode=5;selected.Alpha=1;
   System.Diagnostics.Process probe=null;
   try{
    iconContrast=false;adaptiveContrast=true;Apply();Pump(600);
    foreach(var shell in Bar.Shells()){
     if(shell==Bar.Shell)continue;
     var v=surfaces[shell];var area=v.Rect;

     Action<string> shot=delegate(string label){
      for(int wait=0;wait<9;wait++){Pump(180);Tick();}
      log.Add(label+" "+v.Group+" tray="+v.Span);
      Require(v.Layer.BehindShell&&v.Layer.TransparentInput,"native icons");
      using(var bmp=new System.Drawing.Bitmap(area.W,area.H)){
       using(var g=System.Drawing.Graphics.FromImage(bmp))g.CopyFromScreen(area.x,area.y,0,0,bmp.Size);
       bmp.Save("obj/contrast-"+label+".png");
      }
     };
     shot("clock");iconContrast=true;adaptiveContrast=false;Apply();shot("icons");
     Require(!v.Group.IsEmpty&&v.Span==0,"icons only");
     adaptiveContrast=true;Apply();shot("both");int initial=v.Group.Width;
     probe=System.Diagnostics.Process.Start(System.Reflection.Assembly.GetExecutingAssembly().Location,"--test --window");shot("open");int grown=v.Group.Width;
     probe.CloseMainWindow();shot("closed");
     Require(grown>initial&&Math.Abs(v.Group.Width-initial)<=2,"group widths "+initial+"/"+grown+"/"+v.Group.Width);
     var own=new Window{Title="Barvy QA",ShowActivated=false,Width=160,Height=72,WindowStartupLocation=WindowStartupLocation.Manual,Left=area.x+80,Top=area.y-200};
     try{own.Show();shot("own");Require(v.Group.Width>initial,"own icon");}
     finally{own.Close();}
     shot("restored");Require(Math.Abs(v.Group.Width-initial)<=2,"own restored");
     break;
    }
   }finally{if(probe!=null)probe.Dispose();foreach(var hook in hooks)UnhookWinEvent(hook);Restore();}
  }
  if(nativeIcons&&Environment.GetEnvironmentVariable("BARVY_CONTRAST_QA")=="1"){
   try{
    foreach(string name in new[]{"Kyoto","Horizonte"}){
     selected=themes.Find(t=>t.Name==name).Copy();selected.Mode=5;selected.Alpha=1;
     foreach(bool enabled in new[]{false,true}){
      adaptiveContrast=enabled;Apply();Pump(550);Tick();
      foreach(var pair in surfaces){
       var v=pair.Value;var qar=v.Rect;
       Require(v.Layer.BehindShell&&v.Layer.TransparentInput,"behind tray");
       var label=name+"-"+(pair.Key==Bar.Shell?"main":"second")+"-"+enabled;
       log.Add(label+" span="+v.Span);
       using(var qab=new System.Drawing.Bitmap(400,qar.H)){
        using(var g=System.Drawing.Graphics.FromImage(qab))g.CopyFromScreen(qar.right-400,qar.y,0,0,qab.Size);
        qab.Save("obj/"+label+".png");
       }
      }
     }
    }
   }finally{Restore();}
  }
  Require(EdgeMask(0,48,0,0)==null,"fade disabled");
  for(int side=0;side<4;side++){
   int depth=FadeDepth(100,48,48);
   int prior=-1;
   for(int part=0;part<2;part++){
    var mask=EdgeMask(side,48,part*48,depth);
    var bitmap=Art.Draw(48,48,g=>g.DrawRectangle(mask,null,new Rect(0,0,48,48)));
    var bytes=new byte[48*48*4];bitmap.CopyPixels(bytes,192,0);
    for(int pos=0;pos<48;pos++){
     int at=side==1||side==2?47-pos:pos;
     int alpha=bytes[4*(side<2?48*at+20:48*20+at)+3];
     Require(alpha>=prior&&alpha-prior<=9,"smooth edge "+side+" "+pos+" "+prior+" "+alpha);
     if(part==0&&pos==0)Require(alpha<=1,"transparent edge");
     if(part==1&&pos>=9)Require(alpha==255,"opaque icons");
     prior=alpha;
    }
   }
  }
  foreach(int extra in new[]{1,2,12,24,48}){
   for(int percent=0;percent<=100;percent++){
    int d=FadeDepth(percent,48,extra,true);
    Require(d<=extra&&EdgeMask(0,48,extra,d)==null,"overlay leaked into shell");
   }
   if(extra<3)continue;
   foreach(int percent in new[]{74,88,100}){
    int d=FadeDepth(percent,48,extra,true);
    var mask=EdgeMask(0,extra,0,d);
    var strip=Art.Draw(8,extra,g=>g.DrawRectangle(mask,null,new Rect(0,0,8,extra)));
    var data=new byte[32*extra];strip.CopyPixels(data,32,0);
    Require(data[3]<=3&&data[data.Length-1]==255,"overlay endpoints "+extra+" "+percent+" "+data[3]+" "+data[data.Length-1]);
   }
  }
  log.Add("Overlay 60/72/96px at 74/88/100% OK");
  log.Add("Fade disabled, 4 edges, seam and opacity OK");
  if(nativeIcons&&Environment.GetEnvironmentVariable("BARVY_OVERLAY_QA")=="1"){
   var shell=Bar.Shell;
   var key=DisplayId(System.Windows.Forms.Screen.FromHandle(shell));
   var prefTest=Pref(key);prefTest.Height=72;prefTest.Fade=100;
   var normal=Work();
   try{
    Apply();Pump(450);Tick();
    Require(Work().H==normal.H-24,"reserve");
    prefTest.Overlay=true;SyncBars();Pump(500);Tick();
    var v=surfaces[shell];
    Require(Work().Equals(normal)&&v.Extra.Overlay&&Reserved(key,72),"overlay");
    var pt=new System.Drawing.Point(v.Rect.W/2,v.Rect.y-12);
    var hit=WindowFromPoint(pt);
    Require(hit!=IntPtr.Zero&&hit!=new System.Windows.Interop.WindowInteropHelper(v.Extra).Handle,"overlay hit");
    log.Add("Overlay "+normal.H+" click-through OK, visible="+v.Extra.IsVisible);
    prefTest.Overlay=false;SyncBars();Pump(450);Tick();
    Require(Work().H==normal.H-24&&Reserved(key,72),"reserve again");
   }finally{Restore();Pump(350);}
   Require(Work().Equals(normal),"restore overlay");
  }
  if(nativeIcons&&Environment.GetEnvironmentVariable("BARVY_FULLSCREEN_QA")=="1"){
   bool tested=false;
   foreach(var shell in Bar.Shells()){
    var screen=System.Windows.Forms.Screen.FromHandle(shell);
    if(screen.Primary)continue;
    var key=DisplayId(screen);var bounds=screen.Bounds;
    var saved=Pref(key);saved.Height=72;saved.Fade=100;
    var probe=new Window{WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
     ShowActivated=false,Topmost=true,Background=Brushes.MidnightBlue,WindowStartupLocation=WindowStartupLocation.Manual,
     Left=bounds.Left,Top=bounds.Top,Width=bounds.Width,Height=bounds.Height};
    try{
     Apply();Pump(480);Tick();
     var v=surfaces[shell];
     Require(Reserved(key,72)&&v.Added==24&&v.Layer.IsVisible&&v.Extra.IsVisible,"fullscreen reservation");
     probe.Show();Pump(220);Tick();
     for(int n=0;n<5;n++){
      Pump(100);Tick();
      Require(!v.Layer.IsVisible&&!v.Extra.IsVisible&&v.Layer.Reason.Contains("tela cheia"),"fullscreen layers "+v.Layer.Reason);
     }
     probe.Hide();Pump(300);Tick();Pump(260);Tick();
     Require(Reserved(key,72)&&v.Layer.IsVisible&&v.Extra.IsVisible&&v.FadeDepth==33,"fullscreen restore");
     log.Add("Fullscreen: native + 24px fade hidden and restored, 72px reserved");tested=true;
    }finally{probe.Close();Restore();}
   }
   Require(tested,"secondary screen required");
  }
  if(nativeIcons&&Environment.GetEnvironmentVariable("BARVY_NATIVE_SIZE_QA")=="1"){
   foreach(var shell in Bar.Shells()){
    var screen=System.Windows.Forms.Screen.FromHandle(shell);
    Bar.RectPx rect;
    if(screen.Primary||!Bar.Measure(shell,out rect)||rect.Side!=0)continue;
    var key=DisplayId(screen);var saved=Pref(key);saved.Adaptive=true;saved.Fade=100;
    try{
     Apply();Pump(400);chosenScreen=key;Go(4);Pump(200);
     Require(!draftAdaptive,"native preview");
     foreach(int px in new[]{60,72,96,83,0}){
      saved.Height=px;SyncBars();Pump(600);Tick();Pump(250);
      var surface=surfaces[shell];var layer=surface.Layer;
      Require(layer.IsVisible&&layer.BehindShell&&layer.TransparentInput&&!layer.HasCutout&&layer.LampCount==0,"native layer");
      Require(px==0?surface.Extra==null:Reserved(key,px)&&surface.Extra.IsVisible,"native size "+px);
      var h=px==0?rect.H:px;
      using(var b=new System.Drawing.Bitmap(rect.W,h)){
       using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(rect.x,rect.bottom-h,0,0,b.Size);
       b.Save("obj/size-native-"+px+".png");
      }
      if(px==96){
       foreach(int percent in new[]{0,70,100}){
        saved.Fade=percent;ApplyFade(surface);Pump(240);
        using(var b=new System.Drawing.Bitmap(rect.W,h+20)){
         using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(rect.x,rect.bottom-h-20,0,0,b.Size);
         b.Save("obj/fade-"+percent+".png");
        }
       }
      }
      log.Add("Native monitor 2 height "+h+" OK");
     }
    }finally{Restore();Pump(500);}
   }
  }
  if(Environment.GetEnvironmentVariable("BARVY_SIZE_QA")!="1")return;
  Bar.RectPx r;Require(Bar.MeasureBar(out r),"native bar");
  var before=Work();var f=new Faixa();
  try{
   Require(f.Reserve(r,r.Side,24),"appbar reserve");
   var piece=selected.Frame(r.W>r.H?r.W:24,r.W>r.H?24:r.H,r.Side);
   f.Paint(piece,null,0,true);
   Pump(450);
   Require(f.IsVisible&&f.Ready,"physical strip position");
   var during=Work();Require(during.W+during.H==before.W+before.H-24,"reserved "+during.W+"x"+during.H);
   Require(f.Reserve(r,r.Side,48),"resize");Pump(350);
   Require(Work().W+Work().H==before.W+before.H-48,"resize work");
   log.Add("AppBar work area "+before.H+" -> "+during.H+" -> "+Work().H);
  }finally{f.Close();Pump(450);}
  Require(before.Equals(Work()),"restore");log.Add("work area restored "+Work().H);
  new System.Windows.Interop.WindowInteropHelper(win).EnsureHandle();
  var id=DisplayId(System.Windows.Forms.Screen.FromHandle(Bar.Shell));
  int native=Math.Min(r.W,r.H);
  if(native>100)return;
  var pref=Pref(id);pref.Height=native+12;
  try{
   Apply();Pump(300);
   TestHeight(id,native+24);
   Require(Reserved(id,native+12),"lock");
   Go(5);
   System.Windows.Controls.CheckBox adaptive=null;
   foreach(var element in body.Children){
    var panel=element as System.Windows.Controls.DockPanel;
    if(panel==null)continue;
    foreach(var child in panel.Children){
     var check=child as System.Windows.Controls.CheckBox;
     if(check!=null&&id.Equals(check.Tag))adaptive=check;
    }
   }
   Require(adaptive!=null&&adaptive.IsEnabled,"adaptive checkbox while locked");
   foreach(bool enabled in new[]{true,false,true}){
    adaptive.IsChecked=enabled;
    adaptive.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.CheckBox.ClickEvent));
    Require(pref.Adaptive==enabled&&pref.Locked&&Reserved(id,native+12)&&
     surfaces[Bar.Shell].Layer.CurrentIconPixels==(enabled?Bar.IconPixels(native,native+12):0),"live toggle locked");
   }
   log.Add("adaptive live toggle on locked monitor OK");
   pref.Locked=false;
   var elapsed=System.Diagnostics.Stopwatch.StartNew();
   TestHeight(id,native+24);
   Require(elapsed.Elapsed.TotalSeconds>=15&&Reserved(id,native+12)&&pref.Height==native+12&&pref.Adaptive,"timeout");
   log.Add("lock and timeout OK "+elapsed.ElapsedMilliseconds+" ms");
   var accept=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(750)};
   accept.Tick+=delegate{
    accept.Stop();
    foreach(Window dialog in win.OwnedWindows){
     if(!dialog.IsVisible)continue;
     var panel=(System.Windows.Controls.StackPanel)dialog.Content;
     var row=(System.Windows.Controls.Primitives.UniformGrid)panel.Children[2];
     ((System.Windows.Controls.Button)row.Children[1]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));break;
    }
   };
   accept.Start();TestHeight(id,native+24);accept.Stop();
   Require(pref.Locked&&pref.Adaptive&&pref.Height==native+24&&Reserved(id,native+24),"confirm");
   log.Add("confirm and relock OK");
   Pump(1200);Tick();Pump(250);
   var live=surfaces[Bar.Shell];
   if(live.Layer.IsVisible&&r.Side==0){
    Require(live.Layer.TransparentInput&&live.Layer.HasCutout&&live.Layer.InPlace,"adaptive live input");
    using(var b=new System.Drawing.Bitmap(Math.Min(650,r.W),native+24)){
     using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(r.x+(r.W-b.Width)/2,r.y-24,0,0,b.Size);
     b.Save("obj/adaptive-live.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    log.Add("adaptive live click-through and composition OK");
    foreach(int total in new[]{60,72,96,160}){
     if(total<=native)continue;
     pref.Height=total;pref.Adaptive=total!=96;SyncBars();Pump(750);Tick();Pump(240);
     Require(Reserved(id,total)&&live.Layer.InPlace,"centered "+total);
     var slots=new List<Rect>();Bar.Controls(Bar.Shell,r,slots);
     if(slots.Count>0){
      var slot=slots[0];
      var pt=new System.Drawing.Point(r.x+(int)(slot.X+slot.Width/2),r.bottom-total/2);
      Require(live.Layer.ExtensionSlot(pt)==slot&&Bar.PacketSize==40,"center target "+total);
      if(pt.Y<r.y)Require(WindowFromPoint(pt)==new System.Windows.Interop.WindowInteropHelper(live.Extra).Handle,"overflow input "+total);
      else Require(WindowFromPoint(pt)!=new System.Windows.Interop.WindowInteropHelper(live.Extra).Handle,"native input "+total);
     }
     using(var b=new System.Drawing.Bitmap(Math.Min(650,r.W),total)){
      using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(r.x+(r.W-b.Width)/2,r.bottom-total,0,0,b.Size);
      b.Save("obj/center-"+total+".png",System.Drawing.Imaging.ImageFormat.Png);
     }
    }
    log.Add("adaptive centered heights OK");
   }
  }finally{CloseLayers();applied=null;Pump(400);}
  Require(Work().Equals(before),"close release");log.Add("close released work area");
 }
 void Test(){
  timer.Stop();
  CheckStudio();
  win.ShowActivated=false;win.ShowInTaskbar=false;win.Show();
  foreach(int n in new[]{6,7,8,0}){
   appearance=1;Skin();Go(n);win.UpdateLayout();
   Require(E<System.Windows.Controls.Button>("Import").IsVisible==(n==0),"page layout");
   var shot=new System.Windows.Media.Imaging.RenderTargetBitmap((int)win.ActualWidth,(int)win.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
   shot.Render(win);Art.Save(shot,"obj/light"+n+".png");
  }
  appearance=0;Skin();Go(0);win.Hide();
  var previousPath=profile;profile=Path.GetFullPath("obj/front-test.xml");
  trayAction=2;Backup();Require((int)System.Xml.Linq.XElement.Load(BackupFile).Attribute("trayAction")==2,"backup settings");
  trayAction=0;profile=previousPath;Go(0);
  Require(themes.Count==3&&selected.Name=="Aurora"&&themes[1].Name=="Horizonte"&&themes[2].Name=="Kyoto","starter themes");
  var legacy=new System.Xml.Linq.XElement("legacy");WriteStyle(legacy,selected);
  legacy.Element("style").SetAttributeValue("id","Retired");
  Require(ReadStyle(legacy).Name=="Aurora","retired theme");
  legacy.Element("style").SetAttributeValue("id",Path.GetFullPath("obj/missing.png"));
  Require(ReadStyle(legacy)==null,"missing import");
  var log=new List<string>();CheckBlur(log);
  var savedIcons=new System.Xml.Linq.XElement("test");
  AppIcons.Set("test.vms","camera");AppIcons.Save(savedIcons);
  AppIcons.Set("test.vms","native");AppIcons.Load(savedIcons);
  Require(AppIcons.Choice("test.vms")=="camera"&&AppIcons.Choice("other")=="native","icon persistence");
  foreach(var key in AppIcons.Keys)if(key!="native"&&key!="shell")
   Require(AppIcons.Pixels("test.vms",key,32)!=null,"missing glyph "+key);
  var slotTest=new Rect(42,0,44,48);
  var testIds=new Dictionary<Rect,string>{{slotTest,"test.vms"}};
  var tileTest=new byte[128*48*4];
  AppIcons.Replace(tileTest,128,48,testIds,new List<Rect>{slotTest},32,null);
  Require(Array.TrueForAll(tileTest,v=>v==0),"keep alert pixels");
  AppIcons.Replace(tileTest,128,48,testIds,null,32,null);
  Require(Array.Exists(tileTest,v=>v!=0),"paint chosen glyph");
  AppIcons.Load(new System.Xml.Linq.XElement("empty"));
  log.Add("Icon persistence and generic glyphs OK");
  GlyphTypeface face;
  var type=new Typeface(win.FontFamily,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal);
  Require(type.TryGetGlyphTypeface(out face),"font");
  log.Add(face.FontUri.ToString());
  Require(face.FontUri.ToString().Contains("poppins-regular.ttf"),"fallback");
  foreach(char c in "çãáàêéóÍÚõ")Require(face.CharacterToGlyphMap.ContainsKey(c),"glyph "+c);
  foreach(var t in themes){
   var strip=t.Render(width,height);Art.Save(strip,"obj/"+t.Name+".png");
   Require(Art.Load("obj/"+t.Name+".png").PixelWidth==width,"PNG");
  }
  var sky=ContrastFrame(Art.Draw(2560,48,g=>g.DrawRectangle(Brushes.White,null,new Rect(0,0,2560,48))),Colors.Black,0,48,200,false,1.5);
  var clock=new byte[70*34*4];
  sky.CopyPixels(new Int32Rect(2474,7,70,34),clock,280,0);
  for(int i=0;i<clock.Length;i+=4)Require(clock[i+2]*3+clock[i+1]*6+clock[i]<1100&&clock[i+3]>=225,"clock contrast");
  Require(Bar.CaptureOwner("SnippingTool")&&Bar.CaptureOwner("ScreenClippingHost")&&Bar.CaptureOwner("ScreenSketch")&&!Bar.CaptureOwner("player")&&!Bar.CaptureOwner("SnippingToolHelper"),"capture owners");
  Require(Bar.CheckClipTransitions(),"clip transitions");log.Add("capture owners, three clip cycles and fullscreen cache OK");
  CheckState();log.Add("base color, control coverage, material toggles, resume, mirror, user removal, protected gallery, restore OK");
  byte[] pixels={0,0,255,255,255,0,0,255};
  var two=BitmapSource.Create(2,1,96,96,PixelFormats.Bgra32,null,pixels,8);
  var row=new byte[16];
  Art.Render(two,4,1,0,1,0,0,1).CopyPixels(row,16,0);
  Require(row[2]==255&&row[4]==255&&row[10]==255&&row[12]==255,"repeat");
  Art.Render(two,4,1,3,1,0,0,1).CopyPixels(row,16,0);
  Require(row[2]==255&&row[4]==255&&row[8]==255&&row[14]==255,"mirror");
  Art.Render(two,1,1,1,1,1,0,1).CopyPixels(row,4,0);
  Require(row[0]==255&&row[2]==0,"crop");
  Art.Render(two,4,1,2,1,0,0,.5).CopyPixels(row,16,0);
  Require(row[3]>=126&&row[3]<=129&&row[14]==0,"stretch");
  var ends=new byte[32];Art.Render(two,8,1,4,1,0,0,1).CopyPixels(ends,32,0);
  Require(ends[3]==255&&ends[15]==0&&ends[31]==255,"ends");
  var white=Art.Draw(100,8,dc=>dc.DrawRectangle(Brushes.White,null,new Rect(0,0,100,8)));
  byte[] endsFade=new byte[320*8*4];
  Art.Render(white,320,8,4,1,0,0,1).CopyPixels(endsFade,1280,0);
  for(int x=0;x<160;x++){
   int alpha=endsFade[x*4+3];
   Require(Math.Abs(alpha-endsFade[(319-x)*4+3])<=2,"symmetry");
   if(x>0)Require(Math.Abs(alpha-endsFade[x*4-1])<=10,"soft ends");
  }
  Require(endsFade[3]==255&&endsFade[399]<4&&endsFade[639]==0,"edge coverage");
  log.Add("symmetric feathered ends OK");
  var space=themes.Find(t=>t.Name=="Kyoto").Source;
  var reference=Art.Render(space,2560,48,1,1,.75,.5,1);
  var expectedStrip=new byte[2560*48*4];reference.CopyPixels(expectedStrip,10240,0);
  foreach(int mode in new[]{0,3,4}){
   var image=Art.Render(space,2560,48,mode,1,.75,.5,1);
   Art.Save(image,"obj/fit-"+mode+".png");
   var result=new byte[expectedStrip.Length];image.CopyPixels(result,10240,0);
   for(int i=0;i<result.Length;i++){
    int col=(i/4)%2560;
    if(mode!=4||col<400||col>=2160)Require(Math.Abs(result[i]-expectedStrip[i])<=1,"edge "+mode+" at "+col);
   }
   if(mode==4)Require(result[1280*4+3]==0,"empty center");
   else{
    var pan=Art.Render(space,2560,96,mode,1,.75,.5,1);
    var part=new byte[2560*96*4];var actualPart=new byte[part.Length];
    space.CopyPixels(new Int32Rect(1920,0,2560,96),part,10240,0);
    pan.CopyPixels(actualPart,10240,0);
    Require(System.Linq.Enumerable.SequenceEqual(part,actualPart),"pan "+mode);
   }
  }
  log.Add("Kyoto 75% repeat, alternate, ends and Cinema pan OK");
  var screen=new System.Drawing.Rectangle(0,0,2560,1440);
  for(int i=0;i<4;i++){
   var r=new Bar.RectPx{x=i==3?2512:0,y=i==0?1392:0,right=i==2?48:2560,bottom=i==1?48:1440};
   Require(r.Valid&&r.Edge(screen)==i,"orientation");
   var gap=i<2?new Rect(100,0,40,48):new Rect(0,100,48,40);
   var mask=Bar.FreeSpace(new List<Rect>{gap},r,1,1);
   Require(mask.FillContains(new Point(20,20))&&!mask.FillContains(gap.TopLeft+new Vector(2,2)),"mask");

   var bandPixels=new byte[r.W*r.H*4];
   Require(Bar.Cutout((byte[])bandPixels.Clone(),r.W,r.H)==null,"empty mask");
   for(int k=0;k<64;k++)bandPixels[k*4+1]=210;
   var cut=Bar.Cutout(bandPixels,r.W,r.H);
   Require(cut!=null&&bandPixels[3]==0&&bandPixels[300*4+3]==255,"mask pixels");
   foreach(bool moving in new[]{true,false}){
    var test=new byte[bandPixels.Length];
    int rim=(i<2?4*r.W+120:120*r.W+4)*4;
    int center=(i<2?24*r.W+120:120*r.W+24)*4;
    int mark=(i<2?41*r.W+120:120*r.W+41)*4;
    for(int k=0;k<3;k++)test[rim+k]=32;
    for(int k=0;k<40;k++)test[center+4*k+1]=210;
    test[mark]=144;
    Require(Bar.Cutout(test,r.W,r.H,moving,new List<Rect>{gap})!=null&&test[rim+3]==(moving?0:255)&&test[center+3]==(moving?255:0)&&test[mark+3]==test[center+3],"button rim and running mark");
   }
   var fill=Art.Draw(r.W,r.H,dc=>dc.DrawRectangle(Brushes.White,null,new Rect(0,0,r.W,r.H)));
   foreach(double share in new[]{0d,.4,1d}){
    Composition.ReserveCenter(fill,share).CopyPixels(bandPixels,r.W*4,0);
    Require(bandPixels[3]==(share==1?0:255)&&bandPixels[(r.H/2*r.W+r.W/2)*4+3]==(share==0?255:0),"width");
   }
   var brush=Bar.Transition((GeometryGroup)mask,r,1);
   var pixelsMask=new byte[r.W*r.H*4];
   Art.Draw(r.W,r.H,dc=>dc.DrawRectangle(brush,null,new Rect(0,0,r.W,r.H))).CopyPixels(pixelsMask,r.W*4,0);
   int mid=pixelsMask[(i<2?24*r.W+120:120*r.W+24)*4+3];
   Require(mid==0,"protected controls "+mid);
   for(int j=0;j<modes.Length;j++){
    var t=selected.Copy();t.Mode=j;
    var art=Art.Orient(t.Pattern(r.W,r.H,i),i);
    for(int k=0;k<Composition.Names.Length;k++){
     var image=Composition.Compose(art,i,k,t.Tint,t.Power,j%2==0);
     Require(image.PixelWidth==r.W&&image.PixelHeight==r.H,"dimensions");
    }
   }
  }
  foreach(bool moving in new[]{false,true})for(int side=0;side<4;side++){
   int w=side<2?1080:48,h=side<2?48:1080;
   var frame=new byte[w*h*4];
   int start=side==0?0:side==1?(h-1)*w:side==2?0:w-1,step=side<2?1:w;
   for(int k=0;k<1080;k++)if(k<410||k>670)frame[4*(start+k*step)]=66;
   int middle=4*(w*(h/2)+w/2);
   for(int k=0;k<40;k++)frame[middle+4*k+1]=210;
   Require(Bar.Cutout(frame,w,h,moving)!=null,"separator mask");
   Require(frame[middle+3]==(moving?255:0),"preserve controls");
   for(int k=0;k<1080;k++)Require(frame[4*(start+k*step)+3]==(moving?0:255),"separator");
  }
  foreach(bool moving in new[]{false,true}){
   var sample=new byte[128*48*4];
   for(int k=0;k<sample.Length;k++)sample[k]=34;
   int border=(24*128+50)*4;
   for(int k=0;k<3;k++){
    sample[border+k]=144;
    for(int n=1;n<38;n++)sample[border+4*n+k]=255;
   }
   Brush edge=null;
   Require(Bar.Cutout(sample,128,48,moving,new List<Rect>{new Rect(44,0,44,48)},v=>edge=v)!=null,"mask AA");
   if(!moving){
    Require(sample[border+3]==255&&edge!=null,"mask exposes art at contour");
    ((BitmapSource)((ImageBrush)edge).ImageSource).CopyPixels(sample,512,0);
   }
   Require(sample[border+3]>=125&&sample[border+3]<=129&&sample[border]>250,"half white coverage");
  }
  foreach(bool moving in new[]{false,true})foreach(int tile in new[]{15,24,35}){
   var sample=new byte[160*48*4];
   for(int y=4;y<44;y++)for(int x=20;x<60;x++){
    int i=(y*160+x)*4;
    for(int c=0;c<3;c++)sample[i+c]=(byte)tile;
    if(y>=13&&y<35&&x>=30&&x<50){
     sample[i+2]=(byte)(x==30?(255+tile)/2:255);
     sample[i+1]=sample[i]=(byte)(x==30?(tile+1)/2:0);
    }
   }
   Brush edge=null;
   var frame=Bar.Cutout(sample,160,48,moving,new List<Rect>{new Rect(62,0,44,48)},v=>edge=v);
   Require(frame!=null,"hover frame");
   if(!moving)((BitmapSource)((ImageBrush)edge).ImageSource).CopyPixels(sample,640,0);
   int p=(24*160+30)*4;
   Require(sample[p-1]==0&&sample[p+3]>=125&&sample[p+3]<=137&&sample[p+2]>=245,"local hover matte "+tile);
  }
  log.Add("hover and moving contours on three button backgrounds OK");
  foreach(bool moving in new[]{false,true}){
   var sample=new byte[160*48*4];
   for(int y=13;y<=35;y++)for(int x=0;x<160;x++){
    int p=(y*160+x)*4;
    if(x>=24&&x<=45)sample[p]=220;
    if(x>=68&&x<=90){
     byte value=(byte)(x==68||x==90||y==13||y==35?175:18);
     sample[p]=sample[p+1]=sample[p+2]=value;
    }
   }
   // A transparent opening with a single antialiased pixel must stay clear.
   for(int y=16;y<23;y++)for(int x=72;x<79;x++)for(int c=0;c<3;c++)
    sample[(160*y+x)*4+c]=(byte)(x==75&&y==19?15:0);
   Brush glyph=null;
   var result=Bar.Cutout(sample,160,48,moving,new List<Rect>{new Rect(57,0,44,48)},v=>glyph=v,new List<Rect>());
   Require(result!=null,"icon frame");
   if(!moving)((BitmapSource)((ImageBrush)glyph).ImageSource).CopyPixels(sample,640,0);
   int center=(24*160+79)*4;
   Require(sample[(19*160+75)*4+3]==0&&sample[center+3]==255&&sample[center]==18&&sample[center-28*4+3]==0&&sample[center-45*4]==220,"dark fill and start");
  }
  log.Add("dark icon interior and Start in both frames OK");
  var prefs=new IconStyle{Shape=3,Size=5,Light=.2,AlertInk=2,Alert=Colors.Plum};
  var saved=IconStyle.Load(prefs.Save());
  Require(saved.Shape==3&&saved.Size==5&&saved.Light==.2&&saved.Alert==Colors.Plum,"icon persistence");
  foreach(var bg in new[]{Colors.White,Colors.Black,Colors.Gray,Colors.Navy}){
   var c=IconStyle.Resolve(1,Colors.HotPink,Colors.Blue,bg);
   Require(IconStyle.Contrast(c,bg)>=3.5,"adaptive ink");
   Require(IconStyle.Resolve(2,Colors.Pink,Colors.Blue,bg)==Colors.Blue,"manual ink");
  }
  var newArt=new Theme("custom",Art.Draw(320,48,g=>g.DrawRectangle(Brushes.LimeGreen,null,new Rect(0,0,320,48))),1);
  Require(newArt.ThemeAccent.G>newArt.ThemeAccent.R,"import green");
  newArt.Replace(Art.Draw(320,48,g=>g.DrawRectangle(Brushes.OrangeRed,null,new Rect(0,0,320,48))));
  Require(newArt.ThemeAccent.R>newArt.ThemeAccent.G,"replace orange");
  log.Add("icon palette, contrast and settings OK");
  log.Add("static and moving icon antialias OK");
  foreach(bool moving in new[]{false,true})foreach(bool alert in new[]{false,true})
  foreach(int radius in new[]{9,12}){
   var sample=new byte[128*48*4];
   for(int y=0;y<48;y++)for(int x=0;x<128;x++){
    int off=(128*y+x)*4;
    bool tile=x>=44&&x<84&&y>=4&&y<44;
    bool icon=Math.Abs(x-64)<radius&&Math.Abs(y-24)<radius;
    for(int c=0;c<3;c++)sample[off+c]=(byte)(icon?(x==64?0:235):tile?(alert&&c==2?130:65):34);
   }
   sample[(41*128+64)*4+1]=230;
   var signals=new List<Rect>();Brush layer=null;
   var result=Bar.Cutout(sample,128,48,moving,new List<Rect>{new Rect(42,0,44,48)},v=>layer=v,signals);
   Require(result!=null&&signals.Count==(alert?1:0),"notification state");
   if(!moving)((BitmapSource)((ImageBrush)layer).ImageSource).CopyPixels(sample,512,0);
   Require(sample[(24*128+48)*4+3]==0&&sample[(24*128+64)*4+3]==255&&sample[(41*128+64)*4+3]==255,"button background, black detail, running indicator");
  }
  log.Add("pressed and alert button backgrounds, dark detail and indicator OK");
  log.Add("1080 x 48 separator removed on 4 edges, static and moving OK");
  log.Add("4 edges x 6 patterns x 6 finishes OK");
  foreach(string name in new[]{"Aurora","Horizonte"}){
   var scene=themes.Find(t=>t.Name==name).Copy();
   scene.Alpha=1;scene.Zoom=1;scene.X=scene.Y=.5;scene.Material=0;scene.Band=0;
   Require(scene.Source.PixelHeight==96,"Cinema source "+name);
   var frame=scene.Frame(2560,96,0);
   Art.Save(frame,"obj/cinema-"+name+".png");
   if(name=="Aurora"||name=="Horizonte"){
    Require(scene.Source.PixelWidth==5120,"landscape width");
    scene.Mode=1;
    var native=new byte[2560*96*4];var crop=new byte[native.Length];
    scene.Source.CopyPixels(new Int32Rect(1280,0,2560,96),native,10240,0);
    scene.Render(2560,96).CopyPixels(crop,10240,0);
    Require(System.Linq.Enumerable.SequenceEqual(native,crop),"Cinema 1:1 "+name);
    var old=Art.Render(name=="Aurora"?Art.Aurora(1):Art.Mountains(1),2560,96,1,1,.5,.5,1);
    var compare=Art.Draw(660,196,g=>{
     g.DrawImage(old,new Rect(-180,0,2560,96));
     g.DrawImage(scene.Render(2560,96),new Rect(-180,100,2560,96));
    });
    Art.Save(compare,"obj/compare-"+name+".png");
   }
  }
  log.Add("Cinema 96 px sources + 1:1 Aurora and Horizonte OK");
  foreach(var panorama in themes.FindAll(t=>t.ThumbnailX.HasValue)){
   var t=panorama.Copy();t.Alpha=1;t.Mode=5;t.Zoom=1;t.X=t.Y=.5;
   var cinema=t.Render(2560,96);Art.Save(cinema,"obj/cinema-"+t.Name+".png");
   foreach(int x in new[]{0,2250}){
    var expected=new byte[300*96*4];var actual=new byte[expected.Length];
    t.Source.CopyPixels(new Int32Rect(x==0?0:4810,0,300,96),expected,1200,0);
    cinema.CopyPixels(new Int32Rect(x,0,300,96),actual,1200,0);
    Require(System.Linq.Enumerable.SequenceEqual(expected,actual),"panorama edge "+t.Name);
   }
  }
  var marker=Art.Draw(800,96,g=>{
   g.DrawRectangle(Brushes.Red,null,new Rect(0,0,400,96));
   g.DrawRectangle(Brushes.Blue,null,new Rect(400,0,400,96));
  });
  foreach(int mode in new[]{1,5})foreach(int pos in new[]{0,1}){
   var crop=Art.Render(marker,400,96,mode,2,pos,.5,1);
   var pixel=new byte[4];crop.CopyPixels(new Int32Rect(200,48,1,1),pixel,4,0);
   Require(pixel[pos==0?2:0]==255,"zoom and pan");
  }
  var obs=themes.Find(t=>t.Name=="Kyoto").Copy();obs.Alpha=1;
  foreach(int widthTest in new[]{720,1080,1366,1920,2560,3440,5120}){
   foreach(int barHeight in new[]{48,72,96}){
    var sample=obs.Render(widthTest,barHeight);
    var rgbaTest=new byte[widthTest*barHeight*4];sample.CopyPixels(rgbaTest,widthTest*4,0);
    for(int n=3;n<rgbaTest.Length;n+=4)Require(rgbaTest[n]==255,"panorama gap "+widthTest+"x"+barHeight);
    if(widthTest==1080&&barHeight==72){
     Art.Save(sample,"obj/narrow.png");
     var line=new byte[216*4];sample.CopyPixels(new Int32Rect(90,48,216,1),line,line.Length,0);
     Require(Bar.CoveredLine(line,new byte[line.Length])&&!Bar.CoveredLine(line,line),"opaque tray detection");
    }
   }
  }
  log.Add("21 panorama sizes, tray coverage, Cinema edges and zoom/pan OK");
  if(measured)CheckLive(log);
  if(Environment.GetEnvironmentVariable("BARVY_TRAY_QA")=="1"){
   win.WindowStartupLocation=WindowStartupLocation.Manual;win.Top=win.Left=-30000;
   win.ShowActivated=false;win.ShowInTaskbar=false;InstallTray();win.Show();Apply();Pump(300);
   var current=applied;var count=surfaces.Count;
   E<System.Windows.Controls.Button>("Exit").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   Pump(200);
   Require(!win.IsVisible&&tray.Visible&&current==applied&&count==surfaces.Count&&count>0,"hide to tray");
   win.Show();Pump(150);Require(win.IsVisible,"reopen");win.Hide();
   tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Icon.Dispose();tray.Dispose();tray=null;
   Restore();log.Add("Tray close, active theme and reopen OK");
  }
  var accents=new HashSet<Color>();
  foreach(var theme in themes){
   var sample=theme.Copy();sample.ThemeGlow=true;
   Require(accents.Add(sample.Highlight)&&sample.Accent.HasValue,"theme accent "+sample.Name);
   log.Add(sample.Name+" "+sample.Highlight);
  }
  var layout=(FrameworkElement)win.Content;
  win.Content=null;
  layout.DataContext=win;
  var root=new System.Windows.Controls.Border{Background=win.Background,Child=layout};
  root.Resources.MergedDictionaries.Add(win.Resources);
  root.UseLayoutRounding=true;
  TextOptions.SetTextFormattingMode(root,TextFormattingMode.Display);
  System.Windows.Documents.TextElement.SetFontFamily(root,win.FontFamily);
  System.Windows.Documents.TextElement.SetForeground(root,win.Foreground);
  System.Windows.Documents.TextElement.SetFontSize(root,win.FontSize);
  foreach(int p in new[]{0,1,2,3,4,5}){
   if(p==3){selected=themes[2];selected.ThemeGlow=true;selected.Material=3;selected.Alpha=.85;selected.BaseMode=1;}
   Go(p);
   root.Measure(new Size(1140,960));root.Arrange(new Rect(0,0,1140,960));root.UpdateLayout();
   if(p==0){
    var nav=E<System.Windows.Controls.StackPanel>("Nav");
    foreach(var name in new[]{"Min","Max","Exit"})CheckHover(E<System.Windows.Controls.Button>(name));
    foreach(var child in nav.Children){
     var panel=child as System.Windows.Controls.Grid;
     if(panel!=null)CheckHover((System.Windows.Controls.Button)panel.Children[0]);
    }
    log.Add("window and navigation hover bounds OK");
    var scroll=E<System.Windows.Controls.ScrollViewer>("Scroll");
    var before=selected;
    scroll.Height=200;root.UpdateLayout();scroll.ScrollToBottom();root.UpdateLayout();Pump(80);root.UpdateLayout();
    double pos=scroll.VerticalOffset;
    Require(pos>0,"scroll gallery");
    Func<System.Windows.Controls.Grid> lastCard=delegate{
     var cards=(System.Windows.Controls.Primitives.UniformGrid)body.Children[body.Children.Count-1];
     return (System.Windows.Controls.Grid)cards.Children[cards.Children.Count-1];
    };
    Action<int> click=idx=>{
     var b=(System.Windows.Controls.Button)(idx==0?lastCard().Children[0]:cardActions.Children[idx-1]);
     b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
     root.UpdateLayout();Pump(200);root.UpdateLayout();
     Require(scroll.VerticalOffset==pos,"gallery moved "+pos+" to "+scroll.VerticalOffset);
    };
    click(0);Require(selected.Name=="Kyoto"&&lastCard().Children.Count==3,"card preview");
    var shot=new RenderTargetBitmap(1140,960,96,96,PixelFormats.Pbgra32);
    shot.Render(root);Art.Save(shot,"obj/card.png");
    if(measured){
     var displays=System.Windows.Forms.Screen.AllScreens;
     Require(cardActions.Children.Count==(displays.Length>1?2:1),"monitor actions");
     click(1);Require(applied.Name=="Kyoto"&&lastCard().Children.Count==2,"card apply");
     if(displays.Length>1){
      var first=DisplayId(displays[0]);var other=DisplayId(displays[1]);
      overrides[other]=themes[1].Copy();
      SwitchTarget(first,ScreenLabel(displays[0]));click(0);click(1);
      Require(ForDisplay(first).Name=="Kyoto"&&ForDisplay(other).Name=="Horizonte","independent monitors");
      overrides["offline"]=themes[0].Copy();click(0);click(2);
      Require(ForDisplay(first)==applied&&ForDisplay(other)==applied&&overrides.ContainsKey("offline"),"sync connected");
      overrides.Remove("offline");SwitchTarget(null,null);
      ScheduleTransparency();
      for(int step=0;step<refreshDelays.Length;step++){
       Require(displaySettle.IsEnabled&&displaySettle.Interval.TotalMilliseconds==refreshDelays[step],"reconnect delay");
       RefreshTransparency();
      }
      Require(!displaySettle.IsEnabled,"bounded retries");
      ScheduleTransparency();ScheduleTransparency();
      Require(refreshStep==0&&displaySettle.IsEnabled,"reconnect debounce");
      displaySettle.Stop();
      Require(!Bar.SecondaryTray(Bar.Shell),"primary tray excluded");
      foreach(var shell in Bar.Shells())if(shell!=Bar.Shell){
       Require(Bar.SecondaryTray(shell),"secondary class");
       SecondaryShown();SecondaryShown();Pump(150);
       Require(!trayQueued&&displayHistory.Count>0&&surfaces.ContainsKey(shell),"secondary show dispatch");
       displaySettle.Stop();
       log.Add("Secondary show dispatch OK");
      }
      log.Add("Independent and synchronized monitors, bounded tray refresh OK");
     }
     Restore();
    }
    log.Add("Gallery selection and apply measured="+measured+" offset="+pos);
    scroll.Height=double.NaN;selected=before;Go(0);scroll.ScrollToTop();root.UpdateLayout();
   }
   var bmp=new RenderTargetBitmap(1140,960,96,96,PixelFormats.Pbgra32);
   bmp.Render(root);Art.Save(bmp,"obj/page"+p+".png");
  }
  selected.Material=0;selected.Alpha=.9;
  Bar.RectPx rect;
  if(Bar.MeasureBar(out rect)){
   foreach(var h in Bar.Shells()){
    Bar.RectPx size;
    if(Bar.Measure(h,out size)){
     bool ok=Bar.ReadMask(h,size)!=null;
     log.Add("Explorer mask x="+size.x+" "+ok);
     if(Environment.GetEnvironmentVariable("BARVY_QA")=="1")Require(ok,"mask");
    }
   }
   var controls=Bar.Controls(Bar.Shell,rect);
   log.Add("controls="+controls.Count);
   if(Environment.GetEnvironmentVariable("BARVY_EDGE_QA")=="1"&&rect.W>rect.H){
    var slots=new List<Rect>();Rect start=Rect.Empty;
    Bar.Controls(Bar.Shell,rect,slots,null,s=>start=s);
    if(slots.Count>0){
     var bounds=start;foreach(var slot in slots)bounds.Union(slot);
     int left=Math.Max(0,(int)bounds.Left-6),right=Math.Min(rect.W,(int)bounds.Right+6);
     var preview=new RenderTargetBitmap(right-left,rect.H*6,96,96,PixelFormats.Pbgra32);
     var visual=new DrawingVisual();
     using(var dc=visual.RenderOpen()){
      dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(42,56,93)),null,new Rect(0,0,right-left,rect.H*6));
      int index=0;
      foreach(int total in new[]{48,60,72,96,72,96}){
       Brush glyph=null;bool moving=index>=4;
       var mask=Bar.ReadMask(Bar.Shell,rect,moving,slots,a=>glyph=a,moving?null:new List<Rect>(),new List<Bar.Mark>(),Bar.IconPixels(rect.H,total),start);
       Require(mask!=null,"real glyph frame");
       dc.DrawRectangle(moving?mask:glyph,null,new Rect(-left,rect.H*index++,rect.W,rect.H));
      }
     }
     preview.Render(visual);
     var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(preview));
     using(var stream=File.Create("obj/adaptive.png"))png.Save(stream);
     log.Add("adaptive Explorer glyphs "+slots.Count+" Start="+!start.IsEmpty+" OK");
    }
   }
   Require(controls.Count>1,"controls");
   selected.Mode=0;
   if(Environment.GetEnvironmentVariable("BARVY_EDGE_QA")=="1"){
    selected=themes.Find(t=>t.Name=="Kyoto").Copy();
    selected.Material=4;selected.Power=0;selected.Alpha=1;selected.Mode=5;
   }
   Watch();Apply();Pump(1300);Tick();
   for(int retry=0;retry<6;retry++){
    bool waiting=false;
    foreach(var view in surfaces.Values)waiting|=!view.Layer.IsVisible&&view.Layer.Reason.StartsWith("Localizando");
    if(!waiting)break;
    Pump(300);Tick();
   }
   log.Add("hooks="+hooks.Count);Require(hooks.Count>0,"win events");
   foreach(var pair in surfaces){
    var bar=pair.Value.Layer;
    log.Add("screen x="+pair.Value.Rect.x+" indicators="+bar.LampCount+" visible="+bar.IsVisible+" cutout="+bar.HasCutout+" bounds="+bar.InPlace+" clickthrough="+bar.TransparentInput+" "+bar.Reason);
    var r=pair.Value.Rect;
    if(nativeIcons&&bar.IsVisible){
     Require(pair.Value.Added==0&&pair.Value.Extra==null&&!bar.HasCutout&&!bar.Moving&&bar.LampCount==0,"native controls");
     Require(bar.BehindShell&&bar.TransparentInput,"behind Explorer");
     log.Add("Native taskbar background OK");
    }
    if(bar.IsVisible&&pair.Key==Bar.Shell&&Environment.GetEnvironmentVariable("BARVY_EDGE_QA")=="1"){
     var general=applied;
     SwitchTarget(pair.Value.Monitor,"Principal");Choose(themes[2].Copy());Apply();Pump(400);
     Require(pair.Value.Applied!=general&&pair.Value.Applied.Source==themes[2].Source&&ForDisplay("other")==general,"monitor assignment");
     log.Add("before motion="+bar.LampCount);
     var probe=System.Diagnostics.Process.Start(System.Reflection.Assembly.GetExecutingAssembly().Location,"--test --window");
     for(int i=0;i<100&&!bar.Moving;i++)Pump(20);
     Pump(260);
     log.Add("moving indicators="+bar.LampCount+" tracking="+bar.Moving);
     using(var shot=new System.Drawing.Bitmap(r.W,r.H)){
      using(var g=System.Drawing.Graphics.FromImage(shot))g.CopyFromScreen(r.x,r.y,0,0,shot.Size,System.Drawing.CopyPixelOperation.SourceCopy);
      shot.Save("obj/motion-test.png",System.Drawing.Imaging.ImageFormat.Png);
     }
     probe.CloseMainWindow();Pump(900);probe.Dispose();
     Press("Seguir geral");SwitchTarget(null,null);
     Require(pair.Value.Applied==general,"return to general");
    }
    if(bar.IsVisible&&pair.Key!=Bar.Shell){
     var point=new System.Drawing.Point(r.x+r.W/4,r.y+r.H/2);
     var before=WindowFromPoint(point);
     if(Environment.GetEnvironmentVariable("BARVY_QA")=="1"){
      using(var b=new System.Drawing.Bitmap(r.W,r.H)){
       using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(r.x,r.y,0,0,b.Size,System.Drawing.CopyPixelOperation.SourceCopy);
       b.Save("obj/secondary.png",System.Drawing.Imaging.ImageFormat.Png);
      }
     }
     if(Environment.GetEnvironmentVariable("BARVY_QA")=="1"){
      if(bar.LampCount>0){
       var prior=selected.Icons.Copy();
       bar.ReleaseButtons();Pump(260);
       log.Add("moving indicators="+bar.LampCount+" tracking="+bar.Moving);
       using(var shot=new System.Drawing.Bitmap(r.W,r.H)){
        using(var g=System.Drawing.Graphics.FromImage(shot))g.CopyFromScreen(r.x,r.y,0,0,shot.Size,System.Drawing.CopyPixelOperation.SourceCopy);
        shot.Save("obj/moving.png",System.Drawing.Imaging.ImageFormat.Png);
       }
       bar.Rescan();Pump(350);
       foreach(int shape in new[]{0,1,2,3,4,2}){
        selected.Icons.Shape=shape;Apply();Pump(shape==4?1100:350);Tick();
        for(int wait=0;wait<6&&(bar.LampCount==0)!=(shape==4);wait++){Pump(280);Tick();}
        Require((bar.LampCount==0)==(shape==4),"indicator mode "+shape);
       }
       selected.Icons=prior;Apply();Pump(200);
       log.Add("four lamp shapes and native switch OK");
      }
      var slots=new List<Rect>();Bar.Controls(pair.Key,r,slots);
      if(slots.Count>0){
       var origin=new Point(slots[0].X+slots[0].Width*.5,slots[0].Y+slots[0].Height*.5);
       bar.Pointer(origin,true);Require(!bar.DragActive,"press without movement");
       bar.Pointer(origin+new Vector(1,0),true);Require(!bar.DragActive,"click jitter");
       bar.Pointer(origin+new Vector(25,0),true);
       Require(bar.DragActive&&bar.Moving,"start drag");
       Require(bar.CachedDrag,"cached icons");
       var movement=System.Diagnostics.Stopwatch.StartNew();
       for(int i=0;i<1000;i++)bar.MoveDrag(origin+new Vector(i%120,0));
       movement.Stop();
       log.Add("1000 drag updates (UI transforms only) "+movement.Elapsed.TotalMilliseconds.ToString("F2")+" ms");
       if(slots.Count>=3){
        var across=r.W>r.H?new Vector(r.W,0):new Vector(0,r.H);
        for(int pass=0;pass<12;pass++){
         bar.MoveDrag(origin+across);int right=bar.DragShift;
         bar.MoveDrag(origin-across);int left=bar.DragShift;
         Require(right-left==slots.Count-1,"drag reverse range");
         bar.MoveDrag(origin);Require(bar.DragShift==0,"return to original");
        }
        log.Add("12 direction reversals and return to origin OK");
       }
       bar.MoveDrag(origin+new Vector(44,0));
       bar.ReleaseButtons();bar.Rescan();Pump(80);
       Require(bar.DragActive&&bar.TransparentInput,"drag survives events");
       using(var b=new System.Drawing.Bitmap(r.W,r.H)){
        using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(r.x,r.y,0,0,b.Size);
        b.Save("obj/drag.png",System.Drawing.Imaging.ImageFormat.Png);
       }
       Pump(1050);Tick();Pump(140);
       Require(!bar.CachedDrag&&!bar.DragActive&&!bar.Moving&&bar.HasCutout&&bar.IsVisible,"drag recovery");
       using(var b=new System.Drawing.Bitmap(r.W,r.H)){
        using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(r.x,r.y,0,0,b.Size);
        b.Save("obj/released.png",System.Drawing.Imaging.ImageFormat.Png);
       }
       log.Add("secondary simulated drag, click jitter and recompose OK");
      }
      selected.Mode=4;selected.Texture=false;Apply();Pump(300);
      Require(bar.HasCutout==!nativeIcons&&bar.IsVisible&&applied!=null,"plain background");
      using(var b=new System.Drawing.Bitmap(r.W,r.H)){
       using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(r.x,r.y,0,0,b.Size);
       b.Save("obj/pontas.png",System.Drawing.Imaging.ImageFormat.Png);
      }
     }
     if(Environment.GetEnvironmentVariable("BARVY_QA")=="1"){
      selected.Texture=true;selected.Mode=0;selected.BaseMode=2;selected.Band=.40;selected.Custom=Color.FromRgb(10,32,58);Apply();Pump(300);
      using(var b=new System.Drawing.Bitmap(r.W,r.H)){
       using(var g=System.Drawing.Graphics.FromImage(b))g.CopyFromScreen(r.x,r.y,0,0,b.Size);
       b.Save("obj/custom.png",System.Drawing.Imaging.ImageFormat.Png);
      }
     }
     selected.Transparency=.5;Apply();Require(bar.Opacity==.5,"opacity");
     selected.Transparency=0;selected.Band=0;Apply();
     bar.Pause("teste");Pump(60);var after=WindowFromPoint(point);
     Require(before==after&&before!=IntPtr.Zero,"hit test");
     Tick();Pump(650);Tick();Require(bar.IsVisible,"resume");
     log.Add("secondary hit test + layer resume OK");
    }
    Require(bar.IsVisible?bar.InPlace&&bar.TransparentInput:bar.Reason.Contains("tela cheia"),"layer "+bar.Reason);
   }
   Require(surfaces.Count>0,"bars");
   foreach(var hook in hooks)UnhookWinEvent(hook);
   Restore();Require(surfaces.Count==0,"restore");
  }
  CheckDimensions(log);File.WriteAllLines("obj/test.txt",log);
 }
}
