using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class Barvy {
 static Grid IconSample(TextBlock icon){
  var cell=new Grid();cell.Children.Add(icon);
  var mark=new Grid{Width=34,Height=14,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,-7)};
  mark.Children.Add(new Border());mark.Children.Add(new Border());cell.Children.Add(mark);return cell;
 }
 void PreviewIcons(StackPanel strip,System.Windows.Media.Imaging.BitmapSource view,Color bg){
  var s=selected.Icons;
  for(int i=0;i<strip.Children.Count;i++){
   var slot=(Border)strip.Children[i];var mark=(Grid)((Grid)slot.Child).Children[1];
   mark.Visibility=page==5&&i!=0?Visibility.Visible:Visibility.Collapsed;
   slot.Background=Brushes.Transparent;
   if(page!=5||i==0)continue;
   var px=new byte[4];
   int x=Math.Max(0,Math.Min(view.PixelWidth-1,view.PixelWidth/2+(i-2)*40));
   view.CopyPixels(new Int32Rect(x,Math.Max(0,view.PixelHeight-7),1,1),px,4,0);
   var local=px[3]<180?bg:Color.FromRgb(px[2],px[1],px[0]);
   var accent=selected.ThemeAccent;
   if(i==2)slot.Background=Bar.HighlightBrush(IconStyle.Resolve(s.HoverInk,accent,selected.Glow,local));
   if(i==4)slot.Background=Bar.HighlightBrush(IconStyle.Resolve(s.AlertInk,accent,s.Alert,local));
   bool native=s.Shape==4;
   Bar.DrawLamp(mark,native?new IconStyle{Light=0}:s,native?Colors.Gray:IconStyle.Resolve(s.Ink,accent,s.Custom,local),false,i==2,!native&&i==3,false,false);
  }
 }
 void AdaptiveOptions(){
  var screens=System.Windows.Forms.Screen.AllScreens;
  foreach(var screen in screens){
   string id=DisplayId(screen);
   if(targetId!=null&&targetId!=id)continue;
   var pref=Pref(id);
   string name=screen.Primary?"Principal":"Monitor "+screen.DeviceName.Substring(screen.DeviceName.LastIndexOf("DISPLAY")+7);
   var row=new DockPanel{Margin=new Thickness(0,0,0,5)};
   var value=T("",14,false,"#BAC5DE");
   Right(row,value);
   var toggle=new CheckBox{Content="Adaptar os ícones ao tamanho da barra",Tag=id,IsChecked=pref.Adaptive,
    Foreground=Brushes.White,FontSize=15,VerticalContentAlignment=VerticalAlignment.Center};
   Action describe=delegate{
    value.Text=name;
    foreach(var view in surfaces.Values)if(view.Monitor==id){
     int native=Math.Min(view.Rect.W,view.Rect.H);
     int size=pref.Adaptive&&view.Added>0?Bar.IconPixels(native,native+view.Added):native/2;
     value.Text=name+"   ·   "+size+" px";break;
    }
   };
   toggle.Click+=delegate{
    pref.Adaptive=toggle.IsChecked==true;
    if(applied!=null)SyncBars();
    SaveState();Refresh(false);describe();
   };
   describe();row.Children.Add(toggle);body.Children.Add(row);
  }
  var hint=T("O Iniciar e os apps crescem com a barra. O relógio e a bandeja mantêm o tamanho original.",14,false,"#BAC5DE");
  hint.TextWrapping=TextWrapping.Wrap;body.Children.Add(hint);
  MaterialDivider();
 }
 string chosenApp;
 void AppOptions(){
  var apps=new System.Collections.Generic.Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var surface in surfaces.Values)foreach(var pair in surface.Layer.Apps)apps[pair.Key]=pair.Value;
  var header=new DockPanel();
  var refresh=Btn("Atualizar lista",delegate{Go(5);});refresh.Height=32;Right(header,refresh);
  header.Children.Add(T("Ícone por aplicativo",18,true));body.Children.Add(header);
  if(apps.Count==0){
   body.Children.Add(T("Aplique um tema e atualize a lista para ver os aplicativos na barra.",14,false,"#BAC5DE"));
   MaterialDivider();return;
  }
  var row=new DockPanel{Margin=new Thickness(0,8,0,8)};
  var status=T("",14,false,"#BAC5DE");Right(row,status);
  var list=new ComboBox{Width=250,HorizontalAlignment=HorizontalAlignment.Left,FontSize=15,Foreground=Brushes.Black};
  int index=0;
  foreach(var pair in apps){
   if(pair.Key==chosenApp||chosenApp==null&&pair.Key.EndsWith(@"\VMS.exe",StringComparison.OrdinalIgnoreCase))index=list.Items.Count;
   list.Items.Add(new ComboBoxItem{Content=string.IsNullOrWhiteSpace(pair.Value)?pair.Key:pair.Value,Tag=pair.Key,Foreground=Brushes.Black});
  }
  row.Children.Add(list);body.Children.Add(row);
  var grid=new UniformGrid{Columns=6,Margin=new Thickness(-3,0,-3,4)};
  body.Children.Add(grid);
  Action redraw=delegate{
   string kind=AppIcons.Choice(chosenApp);
   status.Text="Todos os monitores   ·   "+AppIcons.Titles[Array.IndexOf(AppIcons.Keys,kind)];
   for(int i=0;i<grid.Children.Count;i++){
    var tile=(Button)grid.Children[i];bool on=AppIcons.Keys[i]==kind;
    tile.Background=B(on?"#384366":"#202534");tile.BorderBrush=B(on?"#95AEFF":"#454D64");
   }
  };
  for(int i=0;i<AppIcons.Keys.Length;i++){
   string key=AppIcons.Keys[i];
   var content=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
   var glyph=Glyph(AppIcons.Symbols[i]);glyph.HorizontalAlignment=HorizontalAlignment.Center;
   content.Children.Add(glyph);content.Children.Add(T(AppIcons.Titles[i],12));
   var tile=Btn(content,delegate{
    AppIcons.Set(chosenApp,key);SaveState();redraw();
    foreach(var surface in surfaces.Values)surface.Layer.IconsChanged();
   });
   tile.Height=52;tile.Margin=new Thickness(3);tile.Padding=new Thickness(1);tile.HorizontalContentAlignment=HorizontalAlignment.Center;
   System.Windows.Automation.AutomationProperties.SetName(tile,AppIcons.Titles[i]);grid.Children.Add(tile);
  }
  list.SelectionChanged+=delegate{chosenApp=(string)((ComboBoxItem)list.SelectedItem).Tag;redraw();};
  list.SelectedIndex=index;
  body.Children.Add(T("Salvo neste PC. Escolha Windows para voltar ao ícone original.",13,false,"#BAC5DE"));
  MaterialDivider();
 }
 void IconsPage(){
  AdaptiveOptions();
  AppOptions();
  var s=selected.Icons;
  var head=new DockPanel();
  var reset=Btn("Redefinir",delegate{selected.Icons=new IconStyle();selected.ThemeGlow=true;RebuildLive(5);});
  reset.Height=34;Right(head,reset);head.Children.Add(T("Indicador de aplicativo aberto",18,true));body.Children.Add(head);
  var options=new UniformGrid{Columns=5,Margin=new Thickness(-4,12,-4,8)};
  string[] labels={"Ponto","Linha","Cápsula","Neon","Windows"};
  for(int i=0;i<labels.Length;i++){
   int index=i;
   var b=Btn(labels[i],delegate{s.Shape=index;RebuildLive(5);});
   b.Margin=new Thickness(4,0,4,0);b.Padding=new Thickness(3,0,3,0);
   if(s.Shape==i){b.Background=B("#384366");b.BorderBrush=B("#95AEFF");}
   options.Children.Add(b);
  }
  body.Children.Add(options);
  var tip=T(s.Shape==4?"Mantém o indicador original do Windows.":"O indicador se expande em foco. Janelas identificadas como minimizadas recebem um ponto.",14,false,"#BAC5DE");
  tip.TextWrapping=TextWrapping.Wrap;body.Children.Add(tip);
  MaterialDivider();
  body.Children.Add(T("Cores",18,true));
  var desc=T("Automática ajusta o contraste com o fundo de cada ícone. Imagens importadas ganham uma cor própria.",14,false,"#BAC5DE");
  desc.TextWrapping=TextWrapping.Wrap;desc.Margin=new Thickness(0,5,0,10);body.Children.Add(desc);
  IconColors("Ao passar o mouse",0,s.HoverInk,selected.Glow);
  IconColors("Indicador",1,s.Ink,s.Custom);
  IconColors("Notificação",2,s.AlertInk,s.Alert);
  MaterialDivider();
  body.Children.Add(T("Acabamento",18,true));
  SliderRow("Brilho",s.Light,0,1,v=>s.Light=v,s.Shape!=4);
  var row=new DockPanel{Height=38,IsEnabled=s.Shape!=4};
  var caption=T("Espessura");caption.Width=148;row.Children.Add(caption);
  var value=T(s.Size+" px",14,true,"#ABC2FF");value.TextAlignment=TextAlignment.Right;value.Width=70;Right(row,value);
  var slider=new Slider{Minimum=1,Maximum=6,Value=s.Size,TickFrequency=1,IsSnapToTickEnabled=true,SmallChange=1,LargeChange=1};
  slider.ValueChanged+=delegate{s.Size=slider.Value;value.Text=s.Size+" px";QueueChange();};
  row.Children.Add(slider);body.Children.Add(row);
 }
 void IconColors(string title,int part,int mode,Color custom){
  var row=new DockPanel{Margin=new Thickness(0,5,0,5),IsEnabled=part!=1||selected.Icons.Shape!=4};
  var choices=new WrapPanel();Right(row,choices);
  row.Children.Add(T(title,15,true));body.Children.Add(row);
  for(int i=0;i<3;i++){
   int choice=i;
   var b=Btn(new[]{"Cor do tema","Automática","Escolher cor…"}[i],delegate{
    Color c=custom;
    if(choice==2){
     using(var picker=new System.Windows.Forms.ColorDialog{FullOpen=true,Color=System.Drawing.Color.FromArgb(c.R,c.G,c.B)}){
      if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
      c=Color.FromRgb(picker.Color.R,picker.Color.G,picker.Color.B);
     }
    }
    var s=selected.Icons;
    if(part==0){selected.Glow=c;selected.ThemeGlow=choice!=2;s.HoverInk=choice;}
    else if(part==1){s.Custom=c;s.Ink=choice;}
    else{s.Alert=c;s.AlertInk=choice;}
    RebuildLive(5);
   });
   b.Height=36;b.Margin=new Thickness(7,0,0,0);b.Padding=new Thickness(12,0,12,0);
   if(i==mode){
    var color=IconStyle.Resolve(mode,selected.ThemeAccent,custom,selected.Tint);
    b.Background=new SolidColorBrush(color);
    b.Foreground=IconStyle.Contrast(color,Colors.Black)>4.5?Brushes.Black:Brushes.White;
    b.BorderBrush=B("#95AEFF");
   }
   choices.Children.Add(b);
  }
 }
}