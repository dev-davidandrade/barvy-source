using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Barvy {
 // Coordenadas proporcionais à faixa e à imagem original, respectivamente.
 [Serializable]
 public sealed class StudioLayer {
  public string Asset,Name="Fundo";
  public bool Locked,Hidden;
  [System.Runtime.Serialization.OptionalField] public int LeftRGB,RightRGB;
  [System.Runtime.Serialization.OptionalField] public double LeftAlpha,RightAlpha;
  public double Zoom=1,Opacity=1,FadeLeft=0,FadeRight=0;
  public StudioLayer Copy(){return (StudioLayer)MemberwiseClone();}
  public double X=0,Y=0,Width=1,Height=1,CropX=0,CropY=0,CropWidth=1,CropHeight=1;
 }
 [Serializable]
 public sealed class StudioProject {
  public int Version=1,Width,Height;
  public string Name;
  public List<StudioLayer> Layers=new List<StudioLayer>();
 }

 sealed partial class StudioEditor {
  sealed class Part {
   public StudioLayer Layer;
   public BitmapSource Source;
   public string Name;

   public Border Photo=new Border();
   public Border Box=new Border{Cursor=Cursors.SizeAll};
   public ImageBrush Brush=new ImageBrush{Stretch=Stretch.Fill};
  }
  readonly List<Part> parts=new List<Part>();
  readonly StudioProject project;
  readonly Window window;
  readonly Canvas surface;
  readonly Action<double> focus;
  readonly Border outline=new Border{IsHitTestVisible=false,BorderBrush=B("#8FE6FF"),BorderThickness=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed};
  double offsetX,offsetY;
  readonly Canvas source=new Canvas{Background=B("#090D18"),ClipToBounds=true,Cursor=Cursors.Cross};
  readonly Image photo=new Image{Stretch=Stretch.Fill};
  readonly Border crop=new Border{BorderBrush=B("#82ECFF"),BorderThickness=new Thickness(2),Background=B("#2200BEFF")};
  readonly TextBlock title=T("",14,true);
  readonly Slider[] controls=new Slider[8];
  readonly TextBlock[] values=new TextBlock[8];
  readonly Border inspector=new Border{CornerRadius=new CornerRadius(14),Background=B("#1B2032"),Padding=new Thickness(14),Margin=new Thickness(0,12,0,0),Visibility=Visibility.Collapsed};
  Part active;
  bool syncing;

  // O histórico compartilha os bitmaps congelados e copia apenas os ajustes.
  sealed class Snapshot {
   public Part[] Items;
   public StudioLayer[] Layers;
   public Part Selected;
   public bool BaseHidden;
  }
  readonly List<Snapshot> past=new List<Snapshot>(),future=new List<Snapshot>();
  readonly StackPanel rows=new StackPanel();
  readonly Border layers=new Border{Background=B("#1B2032"),Width=226,Margin=new Thickness(14,0,0,0),Padding=new Thickness(10),CornerRadius=new CornerRadius(14)};
  Brush backdrop;
  Button undo,redo;
  Snapshot gesture;
  Snapshot Capture(){
   return new Snapshot{Items=parts.ToArray(),Layers=parts.ConvertAll(p=>p.Layer.Copy()).ToArray(),Selected=active,BaseHidden=project.Layers[0].Hidden};
  }
  void Buttons(){
   undo.IsEnabled=past.Count>0;redo.IsEnabled=future.Count>0;
   undo.Opacity=undo.IsEnabled?1:.4;redo.Opacity=redo.IsEnabled?1:.4;
  }
  void Record(Snapshot before){
   if(gesture!=null)return;
   past.Add(before);if(past.Count>40)past.RemoveAt(0);
   future.Clear();Buttons();
  }
  public void Begin(){
   if(gesture==null)gesture=Capture();
  }
  public void End(){
   if(gesture==null)return;
   var prior=gesture;gesture=null;
   if(active==null||prior.Selected!=active)return;
   var a=prior.Layers[parts.IndexOf(active)];var b=active.Layer;
   if(a.X!=b.X||a.Y!=b.Y||a.Width!=b.Width||a.Height!=b.Height||a.CropX!=b.CropX||a.CropY!=b.CropY||a.Zoom!=b.Zoom||a.Opacity!=b.Opacity||a.FadeLeft!=b.FadeLeft||a.FadeRight!=b.FadeRight||a.LeftAlpha!=b.LeftAlpha||a.RightAlpha!=b.RightAlpha)Record(prior);
  }
  public void History(bool forward){
   if(gesture!=null)return;
   var from=forward?future:past;var to=forward?past:future;
   if(from.Count==0)return;
   to.Add(Capture());var state=from[from.Count-1];from.RemoveAt(from.Count-1);
   parts.Clear();parts.AddRange(state.Items);
   for(int i=0;i<parts.Count;i++)parts[i].Layer=state.Layers[i].Copy();
   project.Layers[0].Hidden=state.BaseHidden;
   Rebuild(state.Selected);Buttons();
  }
  static Color Tint(int rgb,double alpha){return Color.FromArgb((byte)Math.Round(alpha*255),(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);}
  readonly Button[] swatches=new Button[2];
  void Pick(int side){
   var l=active.Layer;if(l.Locked)return;
   using(var d=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb((side==0?l.LeftRGB:l.RightRGB)|unchecked((int)0xff000000))}){
    if(d.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
    Record(Capture());int rgb=d.Color.ToArgb()&0xffffff;
    if(side==0){l.LeftRGB=rgb;if(l.LeftAlpha==0)l.LeftAlpha=.5;if(l.FadeLeft==0)l.FadeLeft=.25;}
    else{l.RightRGB=rgb;if(l.RightAlpha==0)l.RightAlpha=.5;if(l.FadeRight==0)l.FadeRight=.25;}
    Select(active,false);
   }
  }
  static void Finish(Part p){
   var l=p.Layer;p.Box.Opacity=l.Opacity;p.Box.Background=null;
   if(l.FadeLeft+l.FadeRight==0){p.Photo.OpacityMask=null;return;}
   // Se as duas transições se cruzarem, preserve a proporção entre elas.
   double span=Math.Max(1,l.FadeLeft+l.FadeRight);
   var mask=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
   if(l.FadeLeft>0)mask.GradientStops.Add(new GradientStop(Colors.Transparent,0));
   mask.GradientStops.Add(new GradientStop(Colors.White,l.FadeLeft/span));
   mask.GradientStops.Add(new GradientStop(Colors.White,1-l.FadeRight/span));
   if(l.FadeRight>0)mask.GradientStops.Add(new GradientStop(Colors.Transparent,1));
   mask.Freeze();p.Photo.OpacityMask=mask;
   if(l.LeftAlpha+l.RightAlpha>0){
    var fill=new LinearGradientBrush{StartPoint=new Point(),EndPoint=new Point(1,0)};
    var left=Tint(l.LeftRGB,l.LeftAlpha);var right=Tint(l.RightRGB,l.RightAlpha);
    if(l.FadeLeft>0)fill.GradientStops.Add(new GradientStop(left,0));
    left.A=0;fill.GradientStops.Add(new GradientStop(left,l.FadeLeft/span));
    var clear=right;clear.A=0;fill.GradientStops.Add(new GradientStop(clear,1-l.FadeRight/span));
    if(l.FadeRight>0)fill.GradientStops.Add(new GradientStop(right,1));
    fill.Freeze();p.Box.Background=fill;
   }
  }
  void Rebuild(Part selected){
   surface.Children.Clear();project.Layers.RemoveRange(1,project.Layers.Count-1);
   surface.Background=project.Layers[0].Hidden?Brushes.Transparent:backdrop;
   foreach(var p in parts){
    var l=p.Layer;project.Layers.Add(l);surface.Children.Add(p.Box);
    p.Box.Visibility=l.Hidden?Visibility.Hidden:Visibility.Visible;p.Box.IsHitTestVisible=!l.Locked;
    SetCrop(p,l.CropX+l.CropWidth/2,l.CropY+l.CropHeight/2);
    Canvas.SetLeft(p.Box,l.X*project.Width);Canvas.SetTop(p.Box,l.Y*project.Height);
    Finish(p);
    p.Brush.Viewbox=new Rect(l.CropX,l.CropY,l.CropWidth,l.CropHeight);
   }
   if(selected!=null)Select(selected,false);
   else{active=null;outline.Visibility=Visibility.Collapsed;photo.Source=null;inspector.Visibility=Visibility.Collapsed;RefreshRows();}
  }
  public void Shift(int delta){
   if(active==null||active.Layer.Locked)return;
   int i=parts.IndexOf(active),j=i+delta;if(j<0||j>=parts.Count)return;
   Record(Capture());parts[i]=parts[j];parts[j]=active;Rebuild(active);
  }
  public void Toggle(bool locked){Toggle(active,locked);}
  void Toggle(Part target,bool locked){
   if(target==null)return;
   Record(Capture());active=target;var l=active.Layer;
   if(locked)l.Locked=!l.Locked;else l.Hidden=!l.Hidden;
   Rebuild(active);
  }
  void ToggleBase(){
   Record(Capture());var l=project.Layers[0];l.Hidden=!l.Hidden;Rebuild(active);
  }
  static Button Tool(string glyph,string hint,Action act){
   var button=Btn(Glyph(glyph),act);button.Width=32;button.Height=32;button.Padding=new Thickness(0);button.ToolTip=hint;
   button.Margin=new Thickness(2,0,0,0);System.Windows.Automation.AutomationProperties.SetName(button,hint);return button;
  }
  Button up,down,remove,geometry,finish;
  readonly StackPanel sizes=new StackPanel(),effects=new StackPanel();
  readonly TextBlock tip=T("",12,false,"#B8C6E2");
  public void ShowFinish(bool show){
   sizes.Visibility=show?Visibility.Collapsed:Visibility.Visible;
   effects.Visibility=show?Visibility.Visible:Visibility.Collapsed;
   geometry.Background=B(show?"#1F2433":"#394E84");
   finish.Background=B(show?"#394E84":"#1F2433");
   tip.Text=show?"Sobreponha as imagens e suavize as bordas para misturá-las.":"Arraste o recorte na foto e mova a imagem na faixa.";
  }
  void RefreshRows(){
   rows.Children.Clear();
   int index=parts.IndexOf(active);
   if(remove!=null){remove.IsEnabled=active!=null&&!active.Layer.Locked;remove.Opacity=remove.IsEnabled?1:.4;}
   up.IsEnabled=active!=null&&!active.Layer.Locked&&index<parts.Count-1;
   down.IsEnabled=active!=null&&!active.Layer.Locked&&index>0;
   up.Opacity=up.IsEnabled?1:.35;down.Opacity=down.IsEnabled?1:.35;
   for(int i=parts.Count-1;i>=0;i--){
    var p=parts[i];var l=p.Layer;
    var row=new DockPanel{Margin=new Thickness(0,2,0,2)};
    Right(row,Tool(l.Hidden?"\uED1A":"\uE7B3",l.Hidden?"Mostrar":"Ocultar",()=>Toggle(p,false)));
    Right(row,Tool(l.Locked?"\uE72E":"\uE785",l.Locked?"Desbloquear":"Bloquear",()=>Toggle(p,true)));
    var label=new DockPanel();
    label.Children.Add(new Image{Source=p.Source,Stretch=Stretch.UniformToFill,Width=26,Height=24,Margin=new Thickness(0,0,6,0)});
    label.Children.Add(T(p.Name,12));label.Opacity=l.Hidden?.55:1;
    var select=Btn(label,()=>Select(p,true));select.ToolTip=p.Name;select.Height=34;select.Padding=new Thickness(5,0,5,0);
    select.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    select.Background=B(p==active?"#394E84":"#1F2433");row.Children.Add(select);rows.Children.Add(row);
    if(p==active)row.Loaded+=delegate{if(p==active)row.BringIntoView();};
   }
   var bg=new DockPanel{Margin=new Thickness(4,4,0,0)};
   Right(bg,Tool(project.Layers[0].Hidden?"\uED1A":"\uE7B3","Mostrar ou ocultar fundo",ToggleBase));
   bg.Children.Add(T("Fundo · "+project.Name,12,false,"#BBC8E7"));rows.Children.Add(bg);
  }
  void SetupLayers(DockPanel body,DockPanel header){
   undo=Tool("\uE7A7","Desfazer (Ctrl+Z)",()=>History(false));
   redo=Tool("\uE7A6","Refazer (Ctrl+Y)",()=>History(true));
   foreach(var b in new[]{undo,redo}){DockPanel.SetDock(b,Dock.Right);header.Children.Insert(1,b);}
   undo.Margin=new Thickness(14,0,0,0);Buttons();
   var panel=new DockPanel();layers.Child=panel;
   var bar=new DockPanel{Margin=new Thickness(4,0,0,6)};DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
   Right(bar,down=Tool("\uE70D","Mover para trás",()=>Shift(-1)));
   Right(bar,up=Tool("\uE70E","Mover para frente",()=>Shift(1)));
   bar.Children.Add(T("Camadas",14,true));
   panel.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
   DockPanel.SetDock(layers,Dock.Right);body.Children.Insert(body.Children.Count-1,layers);
   RefreshRows();
   window.PreviewKeyDown+=(o,e)=>{
    if(Keyboard.Modifiers==ModifierKeys.Control&&(e.Key==Key.Z||e.Key==Key.Y)||
       Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)&&e.Key==Key.Z){
     e.Handled=true;History(e.Key==Key.Y||(Keyboard.Modifiers&ModifierKeys.Shift)!=0);
    }
   };
   window.AddHandler(UIElement.MouseLeftButtonUpEvent,new MouseButtonEventHandler((o,e)=>End()),true);
   window.Deactivated+=delegate{End();};
  }

  static double Limit(double v,double max){return Math.Max(0,Math.Min(max,v));}
  public StudioEditor(Window view,StudioProject model,Canvas art,StackPanel footer,DockPanel header,Action<double> navigate){
   window=view;project=model;surface=art;focus=navigate;
   ((Grid)art.Parent).Children.Add(outline);
   window.Closing+=(o,e)=>{
    e.Cancel=!MayClose();
   };
   var add=Btn("+   Adicionar imagens",Import);
   add.Background=B("#91ACFF");add.Foreground=B("#101525");add.Margin=new Thickness(18,0,0,0);
   DockPanel.SetDock(add,Dock.Right);header.Children.Insert(0,add);
   backdrop=surface.Background;SetupLayers((DockPanel)view.Content,header);
   window.AllowDrop=true;
   window.Drop+=(o,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))Load((string[])e.Data.GetData(DataFormats.FileDrop));};
   footer.Children.Add(inspector);
   var layout=new DockPanel{Height=234};inspector.Child=layout;
   layout.Children.Add(source);source.Margin=new Thickness(0,0,18,0);
   layout.SizeChanged+=delegate{source.Width=Math.Max(140,layout.ActualWidth*.34);};
   source.Children.Add(photo);source.Children.Add(crop);
   source.SizeChanged+=delegate{if(active!=null)DrawCrop();};
   var tools=new StackPanel();layout.Children.Add(tools);
   var row=new DockPanel();tools.Children.Add(row);
   Action<string,Action> button=(label,act)=>{
    var b=Btn(label,act);if(label=="Remover")remove=b;b.Height=32;b.Padding=new Thickness(9,0,9,0);b.Margin=new Thickness(5,0,0,0);Right(row,b);
   };
   button("Remover",Remove);button("Duplicar",Duplicate);
   button("›",()=>Cycle(1));button("‹",()=>Cycle(-1));row.Children.Add(title);
   var tabs=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,5,0,1)};
   geometry=Btn("Recorte",()=>ShowFinish(false));finish=Btn("Acabamento",()=>ShowFinish(true));
   foreach(var tab in new[]{geometry,finish}){tab.Height=28;tab.FontSize=13;tab.Margin=new Thickness(0,0,6,0);tabs.Children.Add(tab);}
   tools.Children.Add(tabs);tools.Children.Add(sizes);tools.Children.Add(effects);
   string[] labels={"Largura","Altura","Zoom do recorte","Opacidade","Degradê esquerdo","Degradê direito","Cor esquerda","Cor direita"};
   for(int i=0;i<labels.Length;i++){
    int k=i;
    var line=new DockPanel{Height=30};(i<3?sizes:effects).Children.Add(line);
    var name=T(labels[i],13);name.Width=136;line.Children.Add(name);
    values[i]=T("",13,true,"#A6C1FF");values[i].Width=70;values[i].TextAlignment=TextAlignment.Right;Right(line,values[i]);
    if(i>=6){var pick=swatches[i-6]=Btn("",()=>Pick(k-6));pick.Width=35;pick.Height=23;pick.Margin=new Thickness(0,0,9,0);pick.ToolTip="Escolher cor • ajuste a opacidade ao lado";line.Children.Add(pick);}
    var slider=controls[i]=new Slider{Minimum=i>=3?0:1,Maximum=i>=3?100:i==2?1200:i==0?model.Width:model.Height,IsSnapToTickEnabled=true,TickFrequency=1};
    System.Windows.Automation.AutomationProperties.SetName(slider,labels[i]);line.Children.Add(slider);
    slider.PreviewMouseLeftButtonDown+=delegate{Begin();};
    slider.LostMouseCapture+=delegate{End();};
    slider.ValueChanged+=delegate{if(!syncing&&active!=null)Resize(k,slider.Value);};
   }
   tools.Children.Add(tip);ShowFinish(false);
   source.MouseLeftButtonDown+=delegate{
    if(active.Layer.Locked)return;
    Begin();var point=Mouse.GetPosition(photo);var l=active.Layer;
    offsetX=offsetY=0;
    if(crop.IsMouseOver){offsetX=l.CropX+l.CropWidth/2-point.X/photo.Width;offsetY=l.CropY+l.CropHeight/2-point.Y/photo.Height;}
    source.CaptureMouse();PointCrop();
   };
   source.LostMouseCapture+=delegate{End();};
   source.MouseMove+=delegate{if(source.IsMouseCaptured)PointCrop();};
   source.MouseLeftButtonUp+=delegate{source.ReleaseMouseCapture();};
   source.MouseWheel+=(o,e)=>controls[2].Value+=Math.Sign(e.Delta)*10;
  }
  void Import(){
   var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Title="Adicionar imagens ao Estúdio",Filter="Imagens|*.png;*.jpg;*.jpeg;*.bmp"};
   if(dlg.ShowDialog(window)==true)Load(dlg.FileNames);
  }
  public void Load(string[] files){
   var before=Capture();var errors=new List<string>();
   var loaded=new Dictionary<string,Part>(StringComparer.OrdinalIgnoreCase);
   foreach(string path in files){
    try{
     Part prior;loaded.TryGetValue(path,out prior);
     var bitmap=prior==null?Art.Load(path):prior.Source;
     Append(bitmap,Path.GetFileNameWithoutExtension(path),null,false);
     var item=parts[parts.Count-1];
     if(prior==null)loaded[path]=item;else item.Layer.Asset=prior.Layer.Asset;
     SetCrop(item,.5,.5);
    }
    catch(Exception ex){errors.Add(Path.GetFileName(path)+" • "+ex.Message);}
   }
   if(parts.Count!=before.Items.Length){
    Record(before);var last=parts[parts.Count-1];Rebuild(last);focus(last.Layer.X+last.Layer.Width/2);
   }
   if(errors.Count>0)MessageBox.Show(window,string.Join("\n",errors),"Não foi possível abrir");
  }
  public void Duplicate(){
   if(active==null)return;
   Record(Capture());var copy=active.Layer.Copy();copy.Locked=copy.Hidden=false;
   copy.X=Limit(copy.X+copy.Width<=1-copy.Width?copy.X+copy.Width:copy.X-copy.Width,1-copy.Width);
   Append(active.Source,active.Name+" · cópia",copy);
  }
  void Append(BitmapSource src,string name,StudioLayer copy=null,bool select=true){
   // Procura o maior intervalo livre sem deslocar os recortes anteriores.
   var ordered=new List<Part>(parts);ordered.Sort((a,b)=>a.Layer.X.CompareTo(b.Layer.X));
   double last=0,left=0,gap=0;
   foreach(var p in ordered){var l=p.Layer;
    if(l.X-last>gap){left=last;gap=l.X-last;}
    last=Math.Max(last,l.X+p.Box.Width/project.Width);
   }
   if(1-last>gap){left=last;gap=1-last;}
   if(gap<1.0/project.Width){gap=.25;left=.375;}
   double size=Math.Max(1,Math.Round(Math.Min(.25,gap)*project.Width))/project.Width;
   var layer=copy??new StudioLayer{Asset="imagens/"+Guid.NewGuid().ToString("N")+".png",X=Limit(left,1-size),Width=size};
   layer.Name=name;
   var item=new Part{Layer=layer,Source=src,Name=name};
   parts.Add(item);project.Layers.Add(layer);
   item.Brush.ImageSource=src;item.Photo.Background=item.Brush;item.Box.Child=item.Photo;
   RenderOptions.SetBitmapScalingMode(item.Box,BitmapScalingMode.HighQuality);
   surface.Children.Add(item.Box);
   Point start=new Point();double x=0,y=0;
   item.Box.MouseLeftButtonDown+=(o,e)=>{
    e.Handled=true;Select(item,false);Begin();start=e.GetPosition(surface);x=item.Layer.X;y=item.Layer.Y;item.Box.CaptureMouse();
   };
   item.Box.LostMouseCapture+=delegate{End();};
   item.Box.MouseMove+=(o,e)=>{
    if(!item.Box.IsMouseCaptured)return;
    var delta=e.GetPosition(surface)-start;
    Move(x+delta.X/project.Width,y+delta.Y/project.Height);
   };
   item.Box.MouseLeftButtonUp+=(o,e)=>{item.Box.ReleaseMouseCapture();e.Handled=true;};
   if(select)Select(item,true);
  }
  public void Move(double x,double y){
   var l=active.Layer;l.X=Limit(x,1-active.Box.Width/project.Width);l.Y=Limit(y,1-active.Box.Height/project.Height);
   Canvas.SetLeft(active.Box,l.X*project.Width);Canvas.SetTop(active.Box,l.Y*project.Height);
   outline.Visibility=l.Hidden||l.Locked?Visibility.Collapsed:Visibility.Visible;outline.Width=active.Box.Width;outline.Height=active.Box.Height;
   outline.Margin=new Thickness(l.X*project.Width,l.Y*project.Height,0,0);
  }
  public void Cycle(int delta){Select(parts[(parts.IndexOf(active)+delta+parts.Count)%parts.Count],true);}
  public void Remove(){
   if(active==null||active.Layer.Locked)return;
   Record(Capture());int i=parts.IndexOf(active);parts.Remove(active);
   Rebuild(parts.Count>0?parts[Math.Min(i,parts.Count-1)]:null);
  }
  void Select(Part item,bool navigate){
   active=item;var l=item.Layer;RefreshRows();
   foreach(var slider in controls)slider.IsEnabled=!l.Locked;
   source.IsEnabled=!l.Locked;
   title.Text=(parts.IndexOf(item)+1)+"/"+parts.Count+"   "+item.Name;
   title.ToolTip=item.Name;photo.Source=item.Source;inspector.Visibility=Visibility.Visible;
   syncing=true;controls[0].Value=l.Width*project.Width;controls[1].Value=l.Height*project.Height;controls[2].Value=l.Zoom*100;
   controls[3].Value=l.Opacity*100;controls[4].Value=l.FadeLeft*100;controls[5].Value=l.FadeRight*100;
   controls[6].Value=l.LeftAlpha*100;controls[7].Value=l.RightAlpha*100;
   syncing=false;RefreshFinish();
   Update(l.CropX+l.CropWidth/2,l.CropY+l.CropHeight/2);
   if(navigate)focus(l.X+l.Width/2);
  }
  void RefreshFinish(){
   var l=active.Layer;Finish(active);
   for(int i=0;i<2;i++){
    swatches[i].Background=new SolidColorBrush(Tint(i==0?l.LeftRGB:l.RightRGB,1));swatches[i].IsEnabled=!l.Locked;
    values[6+i].Text=Math.Round((i==0?l.LeftAlpha:l.RightAlpha)*100)+"%";
   }
   values[3].Text=Math.Round(l.Opacity*100)+"%";
   values[4].Text=Math.Round(l.FadeLeft*100)+"%";
   values[5].Text=Math.Round(l.FadeRight*100)+"%";
  }
  public void Resize(int axis,double value){
   var l=active.Layer;
   if(l.Locked)return;
   if(gesture==null)Record(Capture());
   if(axis>=3){
    if(axis==3)l.Opacity=value/100;
    else if(axis==4)l.FadeLeft=value/100;
    else if(axis==5)l.FadeRight=value/100;
    else if(axis==6)l.LeftAlpha=value/100;
    else l.RightAlpha=value/100;
    RefreshFinish();return;
   }
   if(axis==0)l.Width=value/project.Width;
   else if(axis==1)l.Height=value/project.Height;
   else active.Layer.Zoom=value/100;
   Update(l.CropX+l.CropWidth/2,l.CropY+l.CropHeight/2);
  }
  void PointCrop(){
   if(active==null||photo.Width<=0)return;
   var point=Mouse.GetPosition(photo);Update(point.X/photo.Width+offsetX,point.Y/photo.Height+offsetY);
  }
  void SetCrop(Part item,double cx,double cy){
   var l=item.Layer;var src=item.Source;
   double w=item.Box.Width=l.Width*project.Width,h=item.Box.Height=l.Height*project.Height;
   double scale=Math.Max(w/src.PixelWidth,h/src.PixelHeight)*l.Zoom;
   item.Box.Width=Math.Min(w,src.PixelWidth*scale);item.Box.Height=Math.Min(h,src.PixelHeight*scale);
   l.CropWidth=Math.Min(1,w/(src.PixelWidth*scale));l.CropHeight=Math.Min(1,h/(src.PixelHeight*scale));
   l.CropX=Limit(cx-l.CropWidth/2,1-l.CropWidth);l.CropY=Limit(cy-l.CropHeight/2,1-l.CropHeight);
   item.Brush.Viewbox=new Rect(l.CropX,l.CropY,l.CropWidth,l.CropHeight);
  }
  void Update(double cx,double cy){
   var l=active.Layer;
   SetCrop(active,cx,cy);Move(l.X,l.Y);DrawCrop();
   double w=l.Width*project.Width,h=l.Height*project.Height;
   values[0].Text=Math.Round(w)+" px";values[1].Text=Math.Round(h)+" px";values[2].Text=Math.Round(active.Layer.Zoom*100)+"%";
  }
  void DrawCrop(){
   var src=active.Source;var l=active.Layer;
   double scale=Math.Min(source.ActualWidth/src.PixelWidth,source.ActualHeight/src.PixelHeight);
   double w=photo.Width=src.PixelWidth*scale,h=photo.Height=src.PixelHeight*scale;
   double x=(source.ActualWidth-w)/2,y=(source.ActualHeight-h)/2;
   Canvas.SetLeft(photo,x);Canvas.SetTop(photo,y);
   crop.Width=w*l.CropWidth;crop.Height=h*l.CropHeight;
   Canvas.SetLeft(crop,x+w*l.CropX);Canvas.SetTop(crop,y+h*l.CropY);
  }
 }

 Window studio;
 StudioEditor editor;

 void StudioApplyButton(StackPanel tools){
  var button=new Button{Content="Aplicar na barra",ToolTip="Aplica uma cópia da arte. Ctrl+S salva o projeto editável."};
  button.Margin=new Thickness(10,0,0,0);button.Background=B("#91ACFF");button.Foreground=B("#101525");
  button.Padding=new Thickness(12,0,12,0);tools.Children.Add(button);
  button.Click+=delegate{
   var screens=System.Windows.Forms.Screen.AllScreens;
   Action<string,string> apply=(id,name)=>{
    try{ApplyStudio(id,name);}
    catch(Exception ex){MessageBox.Show(studio,ex.Message,"Não foi possível aplicar");}
   };
   if(screens.Length==1){apply(null,"Monitor principal");return;}
   var menu=new ContextMenu{FontFamily=studio.FontFamily,FontSize=14,PlacementTarget=button,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
   foreach(var screen in screens){
    string id=DisplayId(screen),name=ScreenLabel(screen);
    var item=new MenuItem{Header=name};item.Click+=delegate{apply(id,name);};menu.Items.Add(item);
   }
   menu.Items.Add(new Separator());
   var all=new MenuItem{Header="Aplicar a todos",ToolTip="Substitui as escolhas individuais das telas conectadas"};
   all.Click+=delegate{apply(null,"Todos os monitores");};menu.Items.Add(all);menu.IsOpen=true;
  };
 }
 void ApplyStudio(string id,string name){
  Tick();
  if(!measured)throw new InvalidOperationException("A barra do Windows ainda não está disponível.");
  if(id!=null&&!Array.Exists(System.Windows.Forms.Screen.AllScreens,s=>DisplayId(s)==id))
   throw new InvalidOperationException("O monitor foi desconectado. Escolha outro destino.");
  CommitChange();
  var next=editor.LocalTheme(Path.Combine(Path.GetDirectoryName(profile),"Estudio"),id??"");
  if(id!=null&&id!=targetId)SwitchTarget(id,name);
  var index=themes.FindIndex(t=>t.FileName==next.FileName);
  if(index<0)themes.Insert(0,next);else themes[index]=next;
  hidden.Remove(next.FileName);showHidden=false;
  // O Estúdio já incorporou o acabamento do fundo. Aplique a composição uma única vez.
  selected=next.Copy();output=null;
  if(id==null)ApplyAll();else Apply();
  if(page!=0)Go(0);
  studio.Title="Estúdio  •  Aplicado em "+name;
  Status("Tema do Estúdio aplicado. Salve o projeto para manter as camadas.");
 }

 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 static void StudioCaption(Window view){
  int dark=light?0:1;
  DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(view).Handle,20,ref dark,4);
 }
 static BitmapSource Blank(int w,int h){
  return Art.Draw(w,h,g=>g.DrawRectangle(B("#111421"),null,new Rect(0,0,w,h)));
 }
 Action refreshProject;
 void StartProject(Theme source){
  OpenStudio();
  if(!editor.MayClose())return;
  try{
   Package pack;
   if(source!=null&&source.FileName!=null&&IsPackage(source.FileName))pack=Package.Read(source.FileName,true);
   else{
    var doc=BlankProject();
    if(source!=null)doc.Name=source.Name;
    pack=new Package{Doc=doc};
    pack.Images.Add(doc.Layers[0].Asset,source==null?Blank(doc.Width,doc.Height):source.Frame(doc.Width,doc.Height,0));
   }
   editor.Restore(pack,null);refreshProject();
  }catch(Exception ex){MessageBox.Show(studio,ex.Message,"Estúdio");}
 }
 StudioProject BlankProject(){
  int added=PrimaryExtra(),w=width,h=height,side=edge;
  if(targetId!=null)foreach(var s in surfaces.Values)if(s.Monitor==targetId){
   added=s.Added;w=s.Rect.W;h=s.Rect.H;side=s.Rect.Side;break;
  }
  var doc=new StudioProject{Name="Novo tema",Width=side<2?w:h,Height=(side<2?h:w)+added};
  doc.Layers.Add(new StudioLayer{Asset="imagens/base.png"});
  return doc;
 }
 void OpenStudio(){
  if(studio!=null){
   if(studio.WindowState==WindowState.Minimized)studio.WindowState=WindowState.Normal;
   studio.Activate();return;
  }
  var project=BlankProject();var frame=Blank(project.Width,project.Height);
  var view=new Window{Title="Estúdio  •  Barvy",Icon=win.Icon,FontFamily=win.FontFamily,FontSize=15,
   Width=Math.Min(1160,SystemParameters.WorkArea.Width),Height=Math.Min(860,SystemParameters.WorkArea.Height),
   MinWidth=780,MinHeight=670,WindowStartupLocation=WindowStartupLocation.CenterScreen,
   Background=B("#111421"),UseLayoutRounding=true};
  view.Resources.MergedDictionaries.Add(win.Resources);
  var body=new DockPanel{Margin=new Thickness(26)};
  view.Content=body;
  var heading=new DockPanel{Margin=new Thickness(0,0,0,22)};
  DockPanel.SetDock(heading,Dock.Top);body.Children.Add(heading);
  var dims=T(Dimensions(project.Width,project.Height),14,false,"#ADBCDC");Right(heading,dims);
  var titles=new StackPanel();
  titles.Children.Add(T("BARVY   /   ESTÚDIO",13,true,"#96B4FF"));
  var title=T(project.Name,30,true);titles.Children.Add(title);heading.Children.Add(titles);

  var bottom=new StackPanel{Margin=new Thickness(0,20,0,0)};
  DockPanel.SetDock(bottom,Dock.Bottom);body.Children.Add(bottom);
  bottom.Children.Add(T("Faixa completa",16,true));
  var map=new Grid{Background=B("#080B15"),Cursor=Cursors.Hand,ClipToBounds=true,Margin=new Thickness(0,10,0,10)};

  var mark=new Border{HorizontalAlignment=HorizontalAlignment.Left,BorderBrush=B("#91EDFF"),
   BorderThickness=new Thickness(2),Background=B("#215CBEFF")};
  map.Children.Add(mark);bottom.Children.Add(map);
  bottom.Children.Add(T("Arraste na faixa para navegar. Use a roda do mouse para ampliar a prévia.",13,false,"#ADBCDC"));

  var panel=new DockPanel{Margin=new Thickness(0,0,0,12)};
  DockPanel.SetDock(panel,Dock.Top);body.Children.Add(panel);
  var area=new Grid{Background=B("#090D18"),ClipToBounds=true,Cursor=Cursors.Hand};
  body.Children.Add(new Border{CornerRadius=new CornerRadius(16),Padding=new Thickness(1),
   BorderBrush=B("#38425C"),BorderThickness=new Thickness(1),Background=B("#090D18"),
   Child=new Border{Padding=new Thickness(0,16,0,16),Child=area}});
  var strip=new Grid{Width=project.Width,Height=project.Height};
  var art=new Canvas{Width=project.Width,Height=project.Height,ClipToBounds=true,Background=new ImageBrush(frame)};
  strip.Children.Add(art);
  map.Background=new VisualBrush(art){Stretch=Stretch.Fill};
  var simulated=new Grid{IsHitTestVisible=false,ClipToBounds=true};
  strip.Children.Add(simulated);
  var icons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  foreach(var code in new[]{"\uE80F","\uE721","\uE8B7","\uE774","\uE790"}){
   var glyph=Glyph(code);glyph.HorizontalAlignment=HorizontalAlignment.Center;
   icons.Children.Add(new Border{Child=IconSample(glyph),Width=42,Height=36});
  }
  simulated.Children.Add(icons);
  var clock=T("14:35\n22/12/2026",12);clock.HorizontalAlignment=HorizontalAlignment.Right;
  clock.TextAlignment=TextAlignment.Right;clock.Margin=new Thickness(0,0,14,0);simulated.Children.Add(clock);
  var canvas=new Canvas();canvas.Children.Add(strip);area.Children.Add(canvas);
  var zoom=T("",14,true,"#A5C6FF");
  double center=.5,scale=1;
  bool fit=true;
  Action refresh=delegate{
   double widthPx=area.ActualWidth;
   if(widthPx<=0)return;
   double ratio=widthPx/project.Width;
   double factor=fit?ratio:scale;
   double visible=Math.Min(1,ratio/factor);
   center=Math.Max(visible/2,Math.Min(1-visible/2,center));
   strip.RenderTransform=new ScaleTransform(factor,factor);
   Canvas.SetLeft(strip,Math.Round((widthPx-project.Width*factor)/2+(.5-center)*project.Width*factor));
   Canvas.SetTop(strip,Math.Round((area.ActualHeight-project.Height*factor)/2));
   map.Height=Math.Max(24,Math.Round(map.ActualWidth*project.Height/project.Width));
   mark.Width=visible*map.ActualWidth;mark.Margin=new Thickness((center-visible/2)*map.ActualWidth,0,0,0);
   zoom.Text=Math.Round(factor*100)+"%";
  };
  Action<double> change=delta=>{scale=Math.Max(.25,Math.Min(4,(fit?area.ActualWidth/project.Width:scale)*Math.Pow(2,delta)));fit=false;refresh();};
  var options=new StackPanel{Orientation=Orientation.Horizontal};Right(panel,options);
  Action<Button> add=b=>{b.Margin=new Thickness(6,0,0,0);b.Padding=new Thickness(12,0,12,0);options.Children.Add(b);};
  Button toggle=null;
  toggle=Btn("✓  Ícones e relógio",delegate{
   bool show=simulated.Visibility!=Visibility.Visible;
   simulated.Visibility=show?Visibility.Visible:Visibility.Hidden;
   toggle.Background=B(show?"#364678":"#1F2433");toggle.Content=show?"✓  Ícones e relógio":"Ícones e relógio";
  });
  toggle.Width=178;toggle.Background=B("#364678");add(toggle);
  add(Btn("Encaixar",delegate{fit=true;refresh();}));
  add(Btn("1:1",delegate{fit=false;scale=1;refresh();}));
  add(Btn("−",()=>change(-1)));zoom.Width=62;zoom.TextAlignment=TextAlignment.Center;options.Children.Add(zoom);
  add(Btn("+",()=>change(1)));StudioApplyButton(options);
  area.SizeChanged+=delegate{refresh();};map.SizeChanged+=delegate{refresh();};
  area.MouseWheel+=(o,e)=>change(Math.Sign(e.Delta));
  Action seek=()=>{center=Mouse.GetPosition(map).X/Math.Max(1,map.ActualWidth);refresh();};
  map.MouseLeftButtonDown+=delegate{map.CaptureMouse();seek();};
  map.MouseMove+=delegate{if(map.IsMouseCaptured)seek();};
  map.MouseLeftButtonUp+=delegate{map.ReleaseMouseCapture();};
  double start=0,anchor=0;
  area.MouseLeftButtonDown+=delegate{start=Mouse.GetPosition(area).X;anchor=center;area.CaptureMouse();};
  area.MouseMove+=delegate{if(area.IsMouseCaptured&&!fit){center=anchor+(start-Mouse.GetPosition(area).X)/(project.Width*scale);refresh();}};
  area.MouseLeftButtonUp+=delegate{area.ReleaseMouseCapture();};
  editor=new StudioEditor(view,project,art,bottom,heading,p=>{center=p;refresh();});
  refreshProject=delegate{
   title.Text=project.Name;dims.Text=Dimensions(project.Width,project.Height);
   strip.Width=project.Width;strip.Height=project.Height;fit=true;center=.5;refresh();
  };
  editor.Files(heading,refreshProject,()=>StartProject(null));
  view.SourceInitialized+=delegate{StudioCaption(view);};
  view.Tag=project;view.Closed+=delegate{refreshProject=null;editor=null;studio=null;};studio=view;view.Show();
 }
 void CheckStudio(){
  var original=selected;
  OpenStudio();var first=studio;OpenStudio();first.UpdateLayout();
  Require(first==studio&&selected==original,"studio isolation");
  var serializer=new DataContractJsonSerializer(typeof(StudioProject));
  using(var data=new MemoryStream()){
   serializer.WriteObject(data,first.Tag);data.Position=0;
   var restored=(StudioProject)serializer.ReadObject(data);
   Require(restored.Version==1&&restored.Layers[0].CropWidth==1&&restored.Name=="Novo tema","studio project");
  }
  StartProject(themes[2]);Require(((StudioProject)first.Tag).Name=="Kyoto"&&original==selected,"edit copy");
  StartProject(null);Require(((StudioProject)first.Tag).Name=="Novo tema","new studio");
  var root=(FrameworkElement)first.Content;
  var bitmap=new RenderTargetBitmap((int)first.ActualWidth,(int)first.ActualHeight,96,96,PixelFormats.Pbgra32);
  bitmap.Render(first);Art.Save(bitmap,"obj/studio.png");
  var options=(StackPanel)((DockPanel)((DockPanel)root).Children[2]).Children[0];
  Action<int> click=i=>((Button)options.Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  click(2);click(5);Require(((TextBlock)options.Children[4]).Text=="200%","studio zoom");
  click(0);Require((string)((Button)options.Children[0]).Content=="Ícones e relógio","studio toggle");
  click(1);click(2);Require(((TextBlock)options.Children[4]).Text=="100%","studio reset");
  var doc=(StudioProject)first.Tag;
  var sample=themes[2].Source;
  Art.Save(new CroppedBitmap(sample,new Int32Rect(0,0,Math.Min(sample.PixelWidth,sample.PixelHeight*2),sample.PixelHeight)),"obj/studio-input.png");
  editor.Load(new[]{"obj/studio-input.png","obj/studio-input.png"});
  Require(doc.Layers.Count==3&&doc.Layers[2].X>=doc.Layers[1].Width,"studio placement");
  editor.Resize(0,224);editor.Resize(1,40);editor.Resize(2,200);
  var layer=doc.Layers[2];
  Require(Math.Abs(layer.CropWidth*Math.Min(sample.PixelWidth,sample.PixelHeight*2)/(layer.CropHeight*sample.PixelHeight)-224.0/40)<.001,"studio aspect");
  editor.Move(1,1);Require(Math.Abs(layer.X+layer.Width-1)<.001&&Math.Abs(layer.Y+layer.Height-1)<.001,"studio clamp");
  editor.Resize(2,50);Require(layer.CropWidth==1&&layer.CropHeight>.3,"zoom out");
  editor.Resize(2,200);editor.ShowFinish(true);
  editor.Begin();editor.Resize(3,70);editor.Resize(4,35);editor.Resize(5,15);editor.Resize(6,42);editor.Resize(7,18);editor.End();
  editor.History(false);Require(doc.Layers[2].Opacity==1&&doc.Layers[2].FadeLeft==0,"undo finish");
  editor.History(true);Require(doc.Layers[2].Opacity==.7&&doc.Layers[2].FadeRight==.15&&doc.Layers[2].LeftAlpha==.42,"redo finish");
  click(1);first.UpdateLayout();bitmap.Render(first);Art.Save(bitmap,"obj/editor.png");
  editor.Remove();editor.Remove();Require(doc.Layers.Count==1&&selected==original,"studio remove");
  editor.History(false);editor.History(false);
  Require(doc.Layers.Count==3,"undo remove");
  editor.Cycle(-1);editor.Shift(1);var top=doc.Layers[2].Width;
  editor.Toggle(true);editor.Remove();Require(doc.Layers.Count==3&&doc.Layers[2].Locked,"lock");
  editor.History(false);editor.Toggle(false);Require(doc.Layers[2].Hidden,"hide");
  editor.History(false);editor.History(false);Require(doc.Layers[1].Width==top,"undo order");
  editor.History(true);Require(doc.Layers[2].Width==top,"redo order");
  var old=doc.Layers[2].Width;
  editor.Begin();editor.Resize(0,101);editor.Resize(0,105);editor.End();editor.History(false);
  Require(doc.Layers[2].Width==old,"gesture undo");
  editor.Duplicate();editor.History(true);Require(doc.Layers.Count==4&&doc.Layers[3].Width==old,"redo invalidated");
  editor.History(false);editor.Remove();editor.Remove();
  editor.History(false);editor.History(false);
  editor.Begin();editor.Move(.15,0);editor.Move(.20,0);editor.End();
  editor.History(false);Require(doc.Layers[2].X!=.20,"undo drag");
  editor.History(true);Require(doc.Layers[2].X==.20,"redo drag");
  editor.Remove();editor.Remove();
  editor.History(false);editor.History(false);
  editor.Toggle(true);editor.Toggle(false);
  const string editPath="obj/test-project.barvy",flatPath="obj/test-theme.barvy";
  editor.WritePackage(editPath,true);editor.WritePackage(flatPath,false);
  File.Delete("obj/studio-input.png");
  var pack=Package.Read(editPath,true);var flat=Package.Read(flatPath,true);
  Require(pack.Images.Count==2&&pack.Doc.Layers.Count==3&&pack.Doc.Layers[2].Hidden&&pack.Doc.Layers[2].Locked&&pack.Doc.Layers[1].Opacity==.7,"editable layers");
  Require(flat.Doc.Layers.Count==1&&LoadTheme(flatPath).PixelWidth==doc.Width,"shared theme");
  using(var zip=new System.IO.Compression.ZipArchive(File.OpenRead(flatPath)))Require(zip.Entries.Count==3&&zip.GetEntry("projeto.json")==null,"no source assets");
  var pixels=new byte[doc.Width*doc.Height*4];flat.Final.CopyPixels(pixels,doc.Width*4,0);
  Require(pixels[3]>0,"visible art");
  editor.Restore(pack,editPath);Require(doc.Layers.Count==3&&doc.Layers[1].Name=="studio-input","reopen");
  editor.WritePackage(editPath,true);
  var again=Package.Read(editPath,false);var copyPixels=new byte[pixels.Length];again.Final.CopyPixels(copyPixels,doc.Width*4,0);
  int diff=0;for(int i=0;i<pixels.Length;i++)diff=Math.Max(diff,Math.Abs(pixels[i]-copyPixels[i]));
  Require(diff<=2,"round trip visual "+diff);
  editor.Restore(Package.Read(editPath,true),editPath);editor.WritePackage(editPath,true);
  Package.Read(editPath,false).Final.CopyPixels(pixels,doc.Width*4,0);
  Require(System.Linq.Enumerable.SequenceEqual(pixels,copyPixels),"stable repeated save");
  bool rejected=false;
  try{Package.Read("obj/editor.png",true);}catch(InvalidDataException){rejected=true;}
  Require(rejected,"invalid package");
  Require(typeof(Barvy).Assembly.GetManifestResourceInfo("Guia.md")!=null,"guide resource");
  string savedProfile=profile;profile=Path.GetFullPath("obj/studio-test/profile.xml");
  if(measured){
   ApplyStudio(null,"Teste");
   var local=applied.FileName;
   Require(applied.Frame(applied.Source.PixelWidth,applied.Source.PixelHeight,0)==applied.Source,"reuse studio frame");
   Require(applied.Alpha==1&&applied.Material==0&&Package.Read(local,true).Doc.Layers.Count==1,"apply flattened");
   ApplyStudio(null,"Teste");
   Require(applied.FileName==local&&themes.Count==4,"no duplicate on reapply");
   Require(surfaces.Count>0,"studio taskbar surface");
   Restore(false);themes.RemoveAll(t=>t.FileName==local);selected=original;Go(0);
   File.WriteAllText("obj/studio-apply.txt","OK");
  }
  profile=savedProfile;
  first.Close();Require(studio==null,"studio closed");
 }
}