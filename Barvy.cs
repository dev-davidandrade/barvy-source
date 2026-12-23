using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using Microsoft.Win32;
using System.Collections.Generic;

[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: AssemblyProduct("Barvy")]
[assembly: AssemblyCompany("David Daniel")]
[assembly: AssemblyTitle("Barvy")]
partial class Barvy {
 class Theme {
  public string Name,FileName; public bool Mirror; Lazy<BitmapSource> source;
  public BitmapSource Source {get{return source.Value;}}
  public int Material,BaseMode=1;
  public double Band,Transparency;
  public Color Custom=Color.FromRgb(16,35,58);
  Color? sampled;
  public Color? BaseColor {
   get{
    if(BaseMode==2)return Custom;
    if(!sampled.HasValue)sampled=Composition.Palette(Source);
    return sampled;
   }
  }
  public IconStyle Icons=new IconStyle();
  Color? extracted;
  public Color ThemeAccent {get{if(Accent.HasValue)return Accent.Value;if(!extracted.HasValue)extracted=IconStyle.Accent(Source);return extracted.Value;}}
  public void Replace(BitmapSource src){source=new Lazy<BitmapSource>(()=>src);sampled=null;extracted=null;}
  public bool ThemeGlow;
  public Color? Accent;
  public int? ThumbnailX;
  public Color Glow=Color.FromRgb(114,224,255);
  public Color Highlight {
   get{
    if(!ThemeGlow)return Glow;
    return ThemeAccent;
   }
  }
  public bool Texture=true;
  public Color Tint {get{return BaseColor.Value;}}
  public double Power=.55;
  public int Mode; public double Zoom=1,X=.5,Y=.5,Alpha=.9;
  public Theme(string n,BitmapSource src,int mode):this(n,()=>src,mode){}
  public Theme(string n,Func<BitmapSource> load,int mode){Name=n;source=new Lazy<BitmapSource>(load);Mode=mode;}
  public Theme Copy(){var copy=(Theme)MemberwiseClone();copy.Icons=Icons.Copy();return copy;}
  public BitmapSource Render(int w,int h){return Art.Render(Source,w,h,Mode,Zoom,X,Y,Alpha);}
  public BitmapSource Pattern(int w,int h,int edge){
   var src=edge>=2&&Source.PixelHeight>Source.PixelWidth?new TransformedBitmap(Source,new RotateTransform(edge==2?270:90)):Source;
   if(Mirror)src=new TransformedBitmap(src,new ScaleTransform(-1,1));
   return Art.Render(src,Math.Max(w,h),Math.Min(w,h),Mode,Zoom,X,Y,Alpha);
  }
  public BitmapSource Frame(int w,int h,int edge){
   if(Texture&&Mode==5&&Material==0&&!Mirror&&Band==0&&Zoom==1&&Alpha==1&&edge<2&&Source.Format==PixelFormats.Pbgra32&&Source.PixelWidth==w&&Source.PixelHeight==h)return Source;
   var art=Texture?Art.Orient(Pattern(w,h,edge),edge):Art.Draw(w,h,g=>{});
   return Composition.Compose(Composition.ReserveCenter(art,Band),edge,Material,Tint,Power,Texture);
  }
 }
 readonly List<Theme> themes=new List<Theme>();
 readonly string[] modes={"Repetir","Recortar","Esticar","Alternar","Pontas","Panorama"};
 Window win;
 StackPanel body;
 int edge; int page,width=2560,height=48;
 bool measured,full;
 Theme selected,applied;
 BitmapSource output,appliedFrame;
 readonly DispatcherTimer renderChanges=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
 readonly DispatcherTimer contrastRefresh=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(45)};
 readonly DispatcherTimer saveChanges=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(480)};
 bool needsPixels;
 void QueueChange(bool redraw=true){
  needsPixels|=redraw;
  if(!renderChanges.IsEnabled)renderChanges.Start();
 }
 void CommitChange(){
  if(!renderChanges.IsEnabled)return;
  renderChanges.Stop();
  bool opacityOnly=targetId==null&&!needsPixels&&applied!=null&&applied.Source==selected.Source&&appliedFrame==output;
  needsPixels=false;
  Refresh(!opacityOnly);
  if(!measured)return;
  if(opacityOnly){
   applied.Transparency=selected.Transparency;
   foreach(var view in surfaces.Values)if(view.Applied==applied)view.Layer.Opacity=1-applied.Transparency;
  }else{
   SetAppearance(output);SyncBars();
  }
  E<Button>("Restore").IsEnabled=true;
  saveChanges.Stop();saveChanges.Start();
 }
 DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
 T E<T>(string name) where T:class{return (T)win.FindName(name);}
 static readonly Dictionary<string,Brush> palette=new Dictionary<string,Brush>();
 static Brush B(string c){
  string mapped;if(light&&day.TryGetValue(c,out mapped))c=mapped;
  Brush brush;
  if(!palette.TryGetValue(c,out brush)){
   brush=(Brush)new BrushConverter().ConvertFromString(c);
   brush.Freeze();palette.Add(c,brush);
  }
  return brush;
 }
 static TextBlock T(string s,int size=15,bool bold=false,string color="#F5F6FF"){
  return new TextBlock{Text=s,Foreground=B(color),FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
    VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 static TextBlock Glyph(string symbol,string color="#F5F6FF"){
  var t=T(symbol,18,false,color);t.FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");return t;
 }
 static Button Btn(object content,Action act){
  var b=new Button{Content=content};b.Click+=delegate{act();};return b;
 }
 static void Right(DockPanel row,UIElement child){DockPanel.SetDock(child,Dock.Right);row.Children.Add(child);}
 void Bind(string id,Action action){E<Button>(id).Click+=delegate{action();};}
 void Status(string s){E<TextBlock>("Status").Text=s;}
 static string Dimensions(int w,int h){return w+" × "+h+" px";}
 static void PreviewScale(StackPanel strip,int pixels,int native){
  double ratio=pixels>0?pixels/(double)(native/2):1;
  foreach(Border cell in strip.Children){
   var glyph=((Grid)cell.Child).Children[0];
   glyph.RenderTransformOrigin=new Point(.5,.5);
   glyph.RenderTransform=new ScaleTransform(ratio,ratio);
  }
 }
 bool deferCenter;
 void Refresh(bool redraw=true){
  if(deferCenter)return;
  int added=PrimaryExtra(),w=width,h=height,edge=this.edge;
  if(targetId!=null)foreach(var surface in surfaces.Values)if(surface.Monitor==targetId){
   added=surface.Added;w=surface.Rect.W;h=surface.Rect.H;edge=surface.Rect.Side;break;
  }
  w+=edge>=2?added:0;h+=edge<2?added:0;
  if(page!=4){
   E<Grid>("Canvas").Height=Math.Max(64,Math.Min(w,h));
   E<StackPanel>("Icons").RenderTransform=Transform.Identity;
  }
  if(redraw||output==null||output.PixelWidth!=w||output.PixelHeight!=h)output=selected.Frame(w,h,edge);
  var view=Art.Orient(output,edge==2?3:edge==3?2:0);
  var preview=E<Image>("Preview");
  var baseColor=selected.BaseColor;
  var canvas=E<Border>("PreviewBase");
  var bg=baseColor??Color.FromRgb(17,23,41);
  canvas.Background=new SolidColorBrush(Color.FromRgb(
    (byte)(bg.R+(17-bg.R)*selected.Transparency),(byte)(bg.G+(23-bg.G)*selected.Transparency),(byte)(bg.B+(41-bg.B)*selected.Transparency)));
  preview.Opacity=1-selected.Transparency;
  var strip=E<StackPanel>("Icons");

  var pixel=new byte[4];
  view.CopyPixels(new Int32Rect(view.PixelWidth/2,view.PixelHeight/2,1,1),pixel,4,0);
  double brightness=pixel[2]*3+pixel[1]*6+pixel[0]+(1-pixel[3]/255d)*(bg.R*3+bg.G*6+bg.B);
  foreach(Border slot in strip.Children)
   ((TextBlock)((Grid)slot.Child).Children[0]).Foreground=brightness*(1-selected.Transparency)>1430?Brushes.Black:Brushes.White;
  int previewPixels=0;
  foreach(var pair in surfaces){
   if(targetId==null?pair.Key!=Bar.Shell:pair.Value.Monitor!=targetId)continue;
   if(!nativeIcons&&Pref(pair.Value.Monitor).Adaptive)previewPixels=Bar.IconPixels(Math.Min(w,h)-added,Math.Min(w,h));
   break;
  }
  PreviewScale(strip,previewPixels,Math.Min(w,h)-added);
  if(!nativeIcons)PreviewIcons(strip,view,bg);
  preview.Source=view;
  preview.Stretch=full?Stretch.Uniform:Stretch.None;
  preview.HorizontalAlignment=full?HorizontalAlignment.Stretch:HorizontalAlignment.Center;
  E<StackPanel>("Icons").Visibility=full?Visibility.Collapsed:Visibility.Visible;
  var title=E<TextBlock>("Label");
  title.Text=selected.Texture?selected.Name+"   ·   "+Composition.Names[selected.Material]:Composition.Names[selected.Material];
  title.MaxWidth=340;title.HorizontalAlignment=HorizontalAlignment.Left;
  E<TextBlock>("PreviewHint").Text=full?"Faixa inteira   ·   Clique para ampliar":"Trecho central   ·   Clique para ver a faixa inteira";
  E<TextBlock>("Size").Text=(targetId==null?"":targetName+"   •   ")+(measured?new[]{"Inferior","Superior","Esquerda","Direita"}[edge]:"Simulação")+"   •   "+Dimensions(w,h)+"   •   "+(selected.Texture?modes[selected.Mode]:"Sem textura");
  if(cardActions!=null)cardActions.IsEnabled=measured;
  if(page==4)PreviewSize();
  E<Button>("Restore").IsEnabled=applied!=null;
 }
 void Tick(){
  if(activate!=null&&activate.WaitOne(0))Wake();
  Bar.RectPx r;
  bool ok=Bar.MeasureBar(out r);
  if(ok!=measured||ok&&(r.W!=width||r.H!=height||edge!=r.Side)){
   measured=ok;
   appliedFrame=null;
   if(ok){width=r.W;height=r.H;edge=r.Side;}
   Refresh();
  }
  if(applied!=null)SyncBars();
  if(watchDisplays){CheckDisplays();CheckTransparency();}
  if(page==4&&monitorList!=MonitorList())Go(4);
 }
 void ApplyAll(){
  if(!measured)return;
  foreach(var screen in System.Windows.Forms.Screen.AllScreens)overrides.Remove(DisplayId(screen));
  generalDraft=targetId==null?null:selected.Copy();
  applied=selected.Copy();appliedFrame=null;previous=null;
  FinishApply();
 }
 void Apply(){
  if(!measured)return;
  SetAppearance(null);FinishApply();
 }
 void FinishApply(){
  saveChanges.Stop();Tick();
  SyncGlass(true);ScheduleTransparency();
  if(page==0)Go(0);
  E<Button>("Restore").IsEnabled=true;SaveState();
 }
 void Restore(){Restore(true);}
 void Restore(bool resetSizes){
  renderChanges.Stop();saveChanges.Stop();needsPixels=false;appliedFrame=null;
  displaySettle.Stop();
  if(resetSizes)ResetSizes();applied=null;CloseLayers();SyncGlass(true);previous=null;if(page==4||page==0)Go(page);else Refresh();E<Button>("Restore").IsEnabled=false;
  Status("Barra restaurada. Sua textura continua na coleção.");SaveState();
 }
 void Import(){
  var f=new OpenFileDialog{Title="Importar textura",Filter="Temas e imagens|*.barvy;*.png;*.jpg;*.jpeg;*.bmp"};
  if(f.ShowDialog(win)!=true)return;
  try{
   var src=LoadTheme(f.FileName);
   var known=themes.Find(t=>string.Equals(t.FileName,f.FileName,StringComparison.OrdinalIgnoreCase));
   showHidden=false;
   if(known!=null){hidden.Remove(known.FileName);known.Replace(src);Choose(known);Go(1);SaveState();return;}
   Choose(new Theme(Path.GetFileNameWithoutExtension(f.FileName),src,IsPackage(f.FileName)?5:src.PixelWidth<width/2&&src.PixelHeight<=height*4?0:1){FileName=f.FileName});
   themes.Insert(0,selected);Go(1);
   Status("Imagem vinculada. Mantenha o arquivo no mesmo local.");SaveState();
  }catch(Exception ex){MessageBox.Show(win,ex.Message,"Barvy · Imagem inválida");}
 }
 int PrimaryExtra(){
  Surface surface;
  return surfaces.TryGetValue(Bar.Shell,out surface)?surface.Added:0;
 }
 void Export(){
  int added=PrimaryExtra(),w=width,h=height,edge=this.edge;
  if(targetId!=null)foreach(var surface in surfaces.Values)if(surface.Monitor==targetId){
   added=surface.Added;w=surface.Rect.W;h=surface.Rect.H;edge=surface.Rect.Side;break;
  }
  w+=edge>=2?added:0;h+=edge<2?added:0;
  var f=new SaveFileDialog{Filter="PNG|*.png",FileName="Barvy-"+w+"x"+h+".png",Title="Exportar faixa sem ícones"};
  if(f.ShowDialog(win)!=true)return;
  try{Art.Save(Art.Orient(selected.Pattern(w,h,edge),edge),f.FileName);Status("Textura exportada sem fundo nem ícones.");}catch(Exception e){MessageBox.Show(win,e.Message,"Barvy");}
 }
 void Nav(StackPanel host,string glyph,string name,Action act,bool chosen){
  var row=new StackPanel{Orientation=Orientation.Horizontal};
  row.Children.Add(Glyph(glyph));var txt=T(name);txt.Margin=new Thickness(16,0,0,0);row.Children.Add(txt);
  var btn=Btn(row,act);btn.Height=44;if(chosen)txt.FontWeight=FontWeights.SemiBold;btn.HorizontalContentAlignment=HorizontalAlignment.Left;
  btn.Background=chosen?B("#383F5E"):Brushes.Transparent;btn.BorderThickness=new Thickness(0);
  var panel=new Grid{Margin=new Thickness(0,0,0,4)};panel.Children.Add(btn);
  if(chosen)panel.Children.Add(new Border{Width=3,Height=26,Background=B("#92ACFF"),CornerRadius=new CornerRadius(2),HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false});
  host.Children.Add(panel);
 }
 void Go(int dest,bool choosing=false){
  if(deferCenter)return;
  bool keepGalleryOffset=page==0&&dest==0;
  var scroll=E<ScrollViewer>("Scroll");
  double offset=scroll.VerticalOffset;
  CommitChange();
  cardActions=null;page=dest;body.Children.Clear();
  if(!keepGalleryOffset)E<ScrollViewer>("Scroll").ScrollToTop();
  var nav=E<StackPanel>("Nav");nav.Children.Clear();
  var foot=E<StackPanel>("Foot");foot.Children.Clear();
  Nav(nav,"\uE790","Temas",delegate{Go(0);},page==0);
  Nav(nav,"\uE81E","Material",delegate{Go(3);},page==3);
  if(!nativeIcons)Nav(nav,"\uE7F4","Ícones",delegate{Go(5);},page==5);
  Nav(nav,"\uE9E9","Ajustar imagem",delegate{Go(1);},page==1);
  Nav(nav,"\uE7C9","Dimensões",delegate{Go(4);},page==4);
  Nav(nav,"\uE70F","Estúdio",OpenStudio,false);
  Nav(nav,"\uE713","Geral",delegate{Go(6);},page==6);
  nav.Children.Add(new Border{Height=1,Background=B("#43495C"),Margin=new Thickness(11,13,11,17)});
  Nav(nav,"\uE895","Atualizações",delegate{Go(7);},page==7);
  Nav(nav,"\uE81C","Recuperação",delegate{Go(8);},page==8);
  Nav(nav,"\uE74E","Exportar PNG",Export,false);
  Nav(foot,"\uE946","Sobre",delegate{Go(2);},page==2);
  var v=T("Versão 1.0.0",13,false,"#B6C1D7");v.Margin=new Thickness(50,0,0,0);foot.Children.Add(v);
  E<TextBlock>("TitleText").Text=new[]{"Temas","Ajustar imagem","Sobre o Barvy","Material da barra","Dimensões","Ícones","Geral","Atualizações","Recuperação"}[page];
  bool customize=page<6&&page!=2;
  foreach(string id in new[]{"ThemePreview","Size","Import","Restore"})E<FrameworkElement>(id).Visibility=customize?Visibility.Visible:Visibility.Collapsed;
  if(page==6)General();else if(page==7)Updates();else if(page==8)Recovery();else if(page==0)Gallery(choosing);else if(page==1)Adjust();else if(page==3)Materials();else if(page==4)SizePage();else if(page==5)IconsPage();else About();
  Refresh();
  if(keepGalleryOffset)scroll.ScrollToVerticalOffset(offset);
 }
 void SwitchTarget(string id,string name){
  CommitChange();
  if(targetId==null)generalDraft=selected.Copy();
  targetId=id;targetName=name;
  if(id==null){selected=generalDraft;generalDraft=null;}
  else selected=(ForDisplay(id)??generalDraft).Copy();
  Go(0);
 }
 readonly HashSet<string> hidden=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 bool showHidden;
 bool Hidden(Theme t){return hidden.Contains(t.FileName??t.Name);}
 void ChangeVisibility(Theme t){
  string id=t.FileName??t.Name;
  if(!hidden.Remove(id))hidden.Add(id);
  SaveState();Go(0);
 }
 Button CollectionAction(string glyph,string label,Action act){
  var b=Btn(Glyph(glyph,"#E1E9FF"),act);
  System.Windows.Automation.AutomationProperties.SetName(b,label);
  b.ToolTip=label;b.Width=b.Height=30;b.Padding=new Thickness(0);b.Margin=new Thickness(4,0,0,0);
  b.Background=B("#191E30");
  return b;
 }
 StackPanel cardActions;
 static Button CardButton(string text,Action action,string hint){
  var b=Btn(text,action);
  b.Height=30;b.FontSize=13;b.FontWeight=FontWeights.SemiBold;b.ToolTip=hint;
  b.Padding=new Thickness(9,0,9,0);b.Margin=new Thickness(2,0,2,0);
  b.Background=B("#A6BDFF");b.Foreground=B("#08132C");b.BorderThickness=new Thickness(0);
  return b;
 }
 void Gallery(bool choosing){
  var targets=new WrapPanel();
  var screens=System.Windows.Forms.Screen.AllScreens;
  bool multiple=screens.Length>1;
  if(multiple)foreach(var screen in screens){
   string id=DisplayId(screen);
   string name=ScreenLabel(screen);
   var button=Btn(name+"  ·  "+(overrides.ContainsKey(id)?overrides[id].Name:"Geral ("+(applied??generalDraft??selected).Name+")"),delegate{SwitchTarget(id,name);});
   if(id==targetId)button.Background=B("#384366");
   button.Margin=new Thickness(0,0,8,4);targets.Children.Add(button);
  }
  if(targetId!=null&&overrides.ContainsKey(targetId)){
   var reset=Btn("Seguir geral",delegate{
    overrides.Remove(targetId);if(applied!=null)SyncBars();SaveState();SwitchTarget(targetId,targetName);
   });
   reset.ToolTip="Remove a escolha desta tela e volta a usar o tema geral ("+(applied??generalDraft).Name+").";
   reset.Margin=new Thickness(0,0,8,4);targets.Children.Add(reset);
  }
  if(targets.Children.Count>0){
   var heading=T("Monitor de destino",20,true);heading.Margin=new Thickness(0,0,0,10);body.Children.Add(heading);
   targets.Margin=new Thickness(0,0,0,12);body.Children.Add(targets);
  }

  var line=new DockPanel{Margin=new Thickness(0,0,0,8)};
  var edit=Btn("Ajustar imagem   →",delegate{Go(1);});edit.Height=32;edit.BorderThickness=new Thickness(0);
  edit.Foreground=B("#AAC1FF");edit.Background=Brushes.Transparent;edit.Padding=new Thickness(6,0,0,0);
  Right(line,edit);
  int count=themes.FindAll(Hidden).Count;
  if(count==0)showHidden=false;
  if(count>0){
   var view=Btn(showHidden?"Voltar à coleção":"Ocultos ("+count+")",delegate{showHidden=!showHidden;Go(0);});
   view.Height=32;view.Margin=new Thickness(8,0,12,0);Right(line,view);
  }
  line.Children.Add(T(showHidden?"Temas ocultos":"Sua coleção",20,true));body.Children.Add(line);
  if(count==themes.Count&&!showHidden)body.Children.Add(T("Todos os temas estão ocultos. Abra Ocultos para trazê-los de volta.",14));
  var grid=new UniformGrid{Columns=2,Margin=new Thickness(-5,0,-5,0)};
  grid.SizeChanged+=delegate{grid.Columns=grid.ActualWidth<(multiple?780:540)?1:2;};
  foreach(var item in themes){
   var theme=item;
   if(Hidden(theme)!=showHidden)continue;
   var stack=new StackPanel();
   var thumb=theme.Source;
   if(theme.ThumbnailX.HasValue)thumb=new CroppedBitmap(thumb,new Int32Rect(theme.ThumbnailX.Value*2,0,720,96));
   stack.Children.Add(new Border{Height=49,CornerRadius=new CornerRadius(9),
    Background=new ImageBrush(thumb){Stretch=Stretch.UniformToFill}});
   bool picked=theme.Source==selected.Source;
   var active=ForDisplay(targetId);
   var row=new DockPanel{Margin=new Thickness(3,5,3,0)};
   if(applied!=null&&active!=null&&theme.Source==active.Source)Right(row,Glyph("\uE73E","#9AB8FF"));
   Right(row,T(Dimensions(theme.Source.PixelWidth,theme.Source.PixelHeight)+"   ",12,false,"#B5BFD6"));
   row.Children.Add(T(theme.Name,16,true));stack.Children.Add(row);
   var button=Btn(stack,delegate{Choose(theme.Copy());Go(0,true);});
   button.Height=96;button.Margin=new Thickness(5);button.Padding=new Thickness(10,8,10,8);
   button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.ToolTip=theme.Name;
   if(picked){button.BorderBrush=B("#94B1FF");button.Background=B("#28304A");button.BorderThickness=new Thickness(2);}
   var pair=new Grid();pair.Children.Add(button);
   if(picked&&choosing){
    var apply=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,
     VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,24,multiple?(theme.FileName!=null?104:70):64,0),IsEnabled=measured};
    cardActions=apply;
    apply.Children.Add(CardButton("Aplicar",Apply,"Aplicar em "+(targetName??"Principal")));
    if(multiple)apply.Children.Add(CardButton("Aplicar a todos",ApplyAll,"Usar este tema como padrão e sincronizar as telas conectadas"));
    pair.Children.Add(apply);
    apply.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(150)));
   }
   var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,
    VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,24,24,0)};
   actions.Children.Add(CollectionAction("\uE70F","Editar no Estúdio",()=>StartProject(theme)));
   actions.Children.Add(CollectionAction(showHidden?"\uE890":"\uED1A",showHidden?"Mostrar na coleção":"Ocultar tema",delegate{ChangeVisibility(theme);}));
   if(theme.FileName!=null)actions.Children.Add(CollectionAction("\uE74D","Excluir da coleção",delegate{
    if(MessageBox.Show(win,"Excluir “"+theme.Name+"” da coleção?\nO arquivo original será mantido."+
     (applied!=null&&applied.FileName==theme.FileName?"\nA barra voltará ao padrão do Windows.":""),
     "Barvy",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes)RemoveImage(theme);
   }));
   pair.Children.Add(actions);grid.Children.Add(pair);
  }
  body.Children.Add(grid);
 }
 void MaterialColor(){
  var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
  var choices=new StackPanel{Orientation=Orientation.Horizontal};
  Right(row,choices);
  row.Children.Add(T("Cor do material",15,true));
  body.Children.Add(row);
  bool automatic=selected.BaseMode==1;
  var active=selected.Tint;
  for(int i=0;i<2;i++){
   bool fromTheme=i==0;
   var choice=Btn(fromTheme?"Cor do tema":"Escolher cor…",delegate{
    if(!fromTheme){
     var c=selected.Custom;
     using(var picker=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb(c.R,c.G,c.B)}){
      if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
      var chosen=Color.FromRgb(picker.Color.R,picker.Color.G,picker.Color.B);
      selected.Custom=chosen;
     }
    }
    selected.BaseMode=fromTheme?1:2;
    RebuildLive(3);
   });
   choice.Height=36;choice.Margin=new Thickness(10,0,0,0);
   if(automatic==fromTheme){
    choice.BorderBrush=B("#95AEFF");choice.Background=new SolidColorBrush(active);
    choice.Foreground=active.R*3+active.G*6+active.B>1430?Brushes.Black:Brushes.White;
   }
   choices.Children.Add(choice);
  }
 }
 void RebuildLive(int dest){Go(dest);QueueChange();}
 void MaterialDivider(){
  body.Children.Add(new Border{Height=1,Background=B("#343A4D"),Margin=new Thickness(0,15,0,15)});
 }
 void Materials(){
  var panel=new DockPanel{Margin=new Thickness(0,0,0,10)};
  var mix=Btn(selected.Texture?"Textura ligada":"Textura desligada",delegate{selected.Texture=!selected.Texture;RebuildLive(3);});
  mix.Height=34;Right(panel,mix);
  panel.Children.Add(T("Acabamento",19,true));body.Children.Add(panel);
  var grid=new UniformGrid{Columns=3,Margin=new Thickness(-4,0,-4,4)};
  for(int i=0;i<Composition.Names.Length;i++){
   int m=i;
   var button=Btn(Composition.Names[m],delegate{selected.Material=m;RebuildLive(3);});
   button.Height=40;button.Margin=new Thickness(4,4,4,4);
   if(selected.Material==m){button.Background=B("#383F5E");button.BorderBrush=B("#95AEFF");}
   button.ToolTip=Composition.Details[m];grid.Children.Add(button);
  }
  body.Children.Add(grid);
  var note=T(Composition.Details[selected.Material],14,false,"#BCC7DD");note.TextWrapping=TextWrapping.Wrap;body.Children.Add(note);
  note.MinHeight=22;
  MaterialDivider();
  MaterialColor();
  MaterialDivider();
  int id=selected.Material;
  SliderRow(id==1?"Opacidade":id==4?"Reflexo":"Intensidade",selected.Power,0,1,v=>selected.Power=v,id!=0&&(id!=2||selected.Texture));
  SliderRow("Textura",selected.Alpha,0,1,v=>selected.Alpha=v,selected.Texture);
  SliderRow("Largura do fundo",selected.Band,0,1,v=>selected.Band=v);
  SliderRow("Transparência",selected.Transparency,0,1,v=>selected.Transparency=v,true,false);
  MaterialDivider();
  body.Children.Add(T("Contraste adaptativo",18,true));
  var cards=new UniformGrid{Columns=2,Margin=new Thickness(-7,12,-7,4),Name="ContrastCards"};
  cards.Children.Add(ContrastCard(false));cards.Children.Add(ContrastCard(true));
  body.Children.Add(cards);
 }
 Border ContrastCard(bool icons){
  var panel=new StackPanel();
  string title=icons?"Ícones":"Data e hora";
  var label=new StackPanel{Orientation=Orientation.Horizontal};
  var glyph=Glyph(icons?"\uECA5":"\uE917");glyph.Margin=new Thickness(0,0,10,0);
  label.Children.Add(glyph);label.Children.Add(T(title,15,true));
  var toggle=new ToggleButton{Content=label,IsChecked=icons?iconContrast:adaptiveContrast,Style=(Style)win.FindResource("ContrastToggle"),
   ToolTip=icons?"Ajustar o fundo do Iniciar e dos aplicativos":"Ajustar o fundo do relógio e da bandeja"};
  System.Windows.Automation.AutomationProperties.SetName(toggle,title);
  panel.Children.Add(toggle);
  var row=new DockPanel{Margin=new Thickness(2,12,2,0),IsEnabled=toggle.IsChecked==true};
  double value=icons?iconStrength:clockStrength;
  var number=T(value.ToString("0%"),14,true,"#B8CAFF");number.Width=58;number.TextAlignment=TextAlignment.Right;Right(row,number);
  var slider=new Slider{Minimum=0,Maximum=150,TickFrequency=1,IsSnapToTickEnabled=true,Value=value*100,
   ToolTip="Intensidade do contraste. 100% mantém o efeito original."};
  System.Windows.Automation.AutomationProperties.SetName(slider,"Intensidade do contraste de "+title);
  slider.ValueChanged+=delegate{
   double gain=slider.Value/100;
   if(icons)iconStrength=gain;else clockStrength=gain;
   number.Text=gain.ToString("0%");
   if(!contrastRefresh.IsEnabled)contrastRefresh.Start();
   saveChanges.Stop();saveChanges.Start();
  };
  toggle.Click+=delegate{
   row.IsEnabled=toggle.IsChecked==true;
   if(icons)iconContrast=row.IsEnabled;else adaptiveContrast=row.IsEnabled;
   foreach(var view in surfaces.Values)view.NextIcons=DateTime.MinValue;
   contrastRefresh.Stop();contrastRefresh.Start();SaveState();
  };
  row.Children.Add(slider);panel.Children.Add(row);
  return new Border{Child=panel,CornerRadius=new CornerRadius(14),Padding=new Thickness(12),Margin=new Thickness(7,0,7,0),
   Background=B("#1A1F30"),BorderBrush=B("#303951"),BorderThickness=new Thickness(1)};
 }
 void Adjust(){
  var panel=new DockPanel{Margin=new Thickness(0,0,0,14)};
  var reset=Btn("Redefinir",delegate{selected.Mirror=false;selected.Zoom=1;selected.X=selected.Y=.5;selected.Alpha=1;selected.Texture=true;RebuildLive(1);});
  reset.Height=34;Right(panel,reset);
  var flip=Btn(selected.Mirror?"✓  Invertida":"Inverter horizontalmente",delegate{selected.Mirror=!selected.Mirror;RebuildLive(1);});
  flip.Height=34;flip.Margin=new Thickness(0,0,10,0);flip.IsEnabled=selected.Texture;
  if(selected.Mirror)flip.Background=B("#384366");
  Right(panel,flip);
  panel.Children.Add(T("Original   •   "+Dimensions(selected.Source.PixelWidth,selected.Source.PixelHeight),17,true));
  body.Children.Add(panel);
  var row=new UniformGrid{Columns=modes.Length,Margin=new Thickness(-4,0,-4,10)};
  for(int i=0;i<modes.Length;i++){
   int mode=i;var button=Btn(modes[i],delegate{selected.Mode=mode;selected.Texture=true;RebuildLive(1);});
   button.Padding=new Thickness(4,0,4,0);button.Margin=new Thickness(4,0,4,0);
   if(mode==selected.Mode){button.Background=B("#383F5E");button.BorderBrush=B("#95AEFF");}
   row.Children.Add(button);
  }
  body.Children.Add(row);
  var tip=T(new[]{"Repete apenas se faltar largura. Se a arte for maior, Horizontal move o recorte.","Preenche a faixa sem deformar. Ajuste o zoom e a posição do recorte.","Ajusta a imagem à largura e à altura da barra, alterando as proporções.","Espelha as cópias quando a arte é menor que a barra. Uma imagem que já cobre a barra aparece uma vez.","Preserva as duas extremidades da arte com uma transição suave para o centro. Texturas curtas são espelhadas.","Combina as duas pontas e suaviza as bordas em barras estreitas. Use Recortar para mover uma cena contínua."}[selected.Mode],14,false,"#BAC5DE");
  tip.TextWrapping=TextWrapping.Wrap;tip.Margin=new Thickness(0,0,0,9);body.Children.Add(tip);
  SliderRow("Opacidade",selected.Alpha,0,1,v=>{selected.Texture=true;selected.Alpha=v;});
  if(selected.Mode!=2){
   SliderRow("Zoom",selected.Zoom,1,4,v=>selected.Zoom=v);
   if(selected.Mode!=4)SliderRow("Horizontal",selected.X,0,1,v=>selected.X=v);
   SliderRow("Vertical",selected.Y,0,1,v=>selected.Y=v);
  }
 }
 void SliderRow(string label,double value,double min,double max,Action<double> set,bool enabled=true,bool redraw=true){
  var row=new DockPanel{Height=page==3?39:36,IsEnabled=enabled,Opacity=enabled?1:.48};
  var caption=T(label);caption.Width=148;row.Children.Add(caption);
  var number=T(value.ToString("0%"),14,true,"#ABC2FF");number.Width=70;number.TextAlignment=TextAlignment.Right;Right(row,number);
  var s=new Slider{Minimum=min,Maximum=max,Value=value,SmallChange=.01,LargeChange=.1,TickFrequency=.01,IsSnapToTickEnabled=true};
  s.ValueChanged+=delegate{set(s.Value);number.Text=s.Value.ToString("0%");QueueChange(redraw);};
  row.Children.Add(s);body.Children.Add(row);
 }
 void About(){
  foreach(var item in new[]{"Como usar","Aplicar muda o tema da tela selecionada. Aplicar a todos define o tema geral e sincroniza as telas conectadas. Seguir geral remove a escolha individual desta tela. Material e Ajustar imagem atualizam a barra ao vivo.",
   "Acabamentos e monitores","A textura fica atrás da barra do Windows. A visibilidade depende da transparência da barra. O Windows controla os ícones e as notificações. Desfoque atua sobre a imagem escolhida. A prévia lateral aparece deitada.",
   "Transparência integrada","ExplorerTAP 2026.4 do projeto TranslucentTB (GPLv3). O componente atua no Explorer enquanto o tema está ativo. Use Restaurar para retornar ao visual do Windows.",
   "David Daniel   •   GPLv3","Software livre, sem garantia. Consulte LICENSE.txt para os termos da GNU GPL v3. O último tema aplicado é restaurado ao abrir. A coleção guarda referências a arquivos locais. Remover uma imagem mantém o arquivo original."}){
   bool h=item.Length<50;var t=T(item,h?18:15,h,h?"#F5F6FF":"#BCC7DD");t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,0,0,h?5:15);body.Children.Add(t);
  }
 }
 bool closeToTray=true;
 System.Windows.Forms.NotifyIcon tray;
 void InstallTray(){
  var menu=new System.Windows.Forms.ContextMenuStrip();
  menu.Items.Add("Abrir central",null,delegate{Wake();});
  var keep=trayKeep=new System.Windows.Forms.ToolStripMenuItem("Continuar em segundo plano ao clicar no X"){Checked=closeToTray,CheckOnClick=true};
  Action hint=delegate{E<Button>("Exit").ToolTip=closeToTray?"Recolher para a bandeja":"Sair do Barvy";};
  hint();
  keep.CheckedChanged+=delegate{closeToTray=keep.Checked;hint();SaveState();};
  menu.Items.Add("Abrir Estúdio",null,delegate{OpenStudio();});
  menu.Items.Add(keep);
  menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
  menu.Items.Add("Sair do Barvy",null,delegate{win.Dispatcher.BeginInvoke(new Action(win.Close));});
  tray=new System.Windows.Forms.NotifyIcon{Text="Barvy • Abrir central",ContextMenuStrip=menu,
   Icon=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location)};
  tray.MouseClick+=delegate(object sender,System.Windows.Forms.MouseEventArgs e){
   if(e.Button==System.Windows.Forms.MouseButtons.Left)TrayClick();
  };
  tray.Visible=true;
 }
 void CloseCenter(){
  if(tray==null||!closeToTray){win.Close();return;}
  CommitChange();SaveState();win.Hide();
 }
 void Start(bool test,bool minimized){
  using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("Central.xaml"))win=(Window)XamlReader.Load(file);
  var work=SystemParameters.WorkArea;
  win.Width=Math.Min(win.Width,work.Width-32);win.Height=Math.Min(win.Height,work.Height-32);
  using(var ico=System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location))
   E<Image>("Logo").Source=win.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(ico.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
  body=E<StackPanel>("Body");
  themes.Add(new Theme("Aurora",()=>Art.Aurora(),1){Accent=Color.FromRgb(201,104,255)});
  themes.Add(new Theme("Horizonte",()=>Art.Mountains(),1){Accent=Color.FromRgb(255,118,89)});
  themes.Add(new Theme("Kyoto",()=>Art.Panorama("kyoto"),5){ThumbnailX=0,Accent=Color.FromRgb(255,140,68)});
  selected=themes[0];
  foreach(string glyph in new[]{"\uE80F","\uE721","\uE8B7","\uE774","\uE790"}){
   var icon=Glyph(glyph);icon.HorizontalAlignment=HorizontalAlignment.Center;
   E<StackPanel>("Icons").Children.Add(new Border{Child=IconSample(icon),Background=Brushes.Transparent,Width=34,Height=34,CornerRadius=new CornerRadius(6),Margin=new Thickness(3,0,3,0)});
  }
  var canvas=E<Grid>("Canvas");canvas.Cursor=System.Windows.Input.Cursors.Hand;
  canvas.MouseLeftButtonUp+=delegate{full=!full;Refresh(false);};
  Bind("Min",delegate{win.WindowState=WindowState.Minimized;});
  Bind("Max",delegate{win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;});
  Bind("Exit",CloseCenter);Bind("Import",Import);Bind("Restore",Restore);
  testing=test;
  nativeIcons=!(test&&(Environment.GetEnvironmentVariable("BARVY_SIZE_QA")=="1"||Environment.GetEnvironmentVariable("BARVY_EDGE_QA")=="1"));
  sizePreview.Tick+=delegate{PreviewSize();};
  if(!test)SystemEvents.DisplaySettingsChanged+=ScreenChanged;
  settle.Tick+=delegate{settle.Stop();foreach(var view in surfaces.Values)view.Layer.Rescan();};
  renderChanges.Tick+=delegate{CommitChange();};
  contrastRefresh.Tick+=delegate{
   contrastRefresh.Stop();
   if(closing||applied==null)return;
   foreach(var view in surfaces.Values)view.Applied=null;
   SyncBars();
  };
  saveChanges.Tick+=delegate{
   saveChanges.Stop();
   SaveState();
  };
  Application.Current.MainWindow=win;
  win.Closing+=(o,e)=>{if(editor!=null&&!editor.MayClose()){e.Cancel=true;return;}CommitChange();};
  win.Closed+=delegate{
   if(!test){SystemEvents.DisplaySettingsChanged-=ScreenChanged;SystemEvents.UserPreferenceChanged-=SystemSkin;}
   if(tray!=null){
    tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Icon.Dispose();tray.Dispose();tray=null;
   }
   closing=true;displaySettle.Stop();contrastRefresh.Stop();sizePreview.Stop();timer.Stop();renderChanges.Stop();saveChanges.Stop();
   if(!test&&!restarting&&applied!=null)SaveState();
   foreach(var hook in hooks)UnhookWinEvent(hook);
   glass.Dispose();CloseLayers();
  };
  Status("Escolha uma textura e aplique na barra.");
  deferCenter=minimized&&!test;
  if(deferCenter)win.StateChanged+=delegate{
   if(deferCenter&&win.WindowState!=WindowState.Minimized){deferCenter=false;Go(0);}
  };
  bool resume=!test&&(!File.Exists(profile)||LoadState());
  Skin();if(!test)SystemEvents.UserPreferenceChanged+=SystemSkin;
  if(!test){if(resume)applied=selected.Copy();InitDisplays();}
  Tick();Go(0);
  timer.Tick+=delegate{Tick();};timer.Start();
  if(!test){
   if(minimized){win.WindowState=WindowState.Minimized;win.ShowActivated=false;}
   InstallTray();Watch();win.Show();
   if(monthly&&DateTime.UtcNow.Ticks-lastCheck>=TimeSpan.FromDays(30).Ticks)CheckUpdates(true);

  }
 }
 [STAThread] static int Main(string[] args){
  Bar.Dpi();
  bool test=args.Length>0&&args[0]=="--test";
  if(test&&args.Length==2&&args[1]=="--window")return ProbeWindow();
  bool first;
  using(var signal=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,test?null:@"Local\Barvy.Central",out first)){
  if(!first&&!test){signal.Set();return 0;}
  try{
   var app=new Application{ShutdownMode=ShutdownMode.OnMainWindowClose};
   var ui=new Barvy();ui.activate=signal;ui.Start(test,args.Length>0&&args[0]=="--minimized");
   if(test&&args.Length==2&&args[1]=="--studio"){
    ui.profile=Path.GetFullPath("obj/studio-preview/profile.xml");ui.InitDisplays();ui.OpenStudio();app.MainWindow=ui.studio;ui.studio.Closed+=delegate{ui.win.Close();};return app.Run();
   }
   if(test){ui.Test();return 0;}
   if(Array.IndexOf(args,"--studio")>=0)ui.OpenStudio();
   int result=app.Run();
   if(ui.restarting){signal.Dispose();System.Diagnostics.Process.Start(Assembly.GetExecutingAssembly().Location);}
   return result;
  }catch(Exception e){
   if(test)File.WriteAllText("obj/error.txt",e.ToString());else MessageBox.Show(e.Message,"Barvy");
   return 1;
  }
  }
 }
}
