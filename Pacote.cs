using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.Serialization.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Barvy {
 [Serializable] sealed class Manifest {
  public int Version=1,Width,Height;
  public string Name;
  public bool Editable;
 }
 static bool IsPackage(string path){return Path.GetExtension(path).Equals(".barvy",StringComparison.OrdinalIgnoreCase);}
 static BitmapSource LoadTheme(string path){
  return IsPackage(path)?Package.Read(path,false).Final:Art.Load(path);
 }
 sealed class Package {
  public bool Editable;
  public StudioProject Doc;
  public BitmapSource Final;
  public Dictionary<string,BitmapSource> Images=new Dictionary<string,BitmapSource>();
  const int MaxPixels=100000000;
  const int MaxBytes=512*1024*1024;
  static void Check(bool ok){if(!ok)throw new InvalidDataException("Pacote Barvy inválido, incompleto ou acima dos limites de tamanho.");}
  static bool Unit(double n){return n>=0&&n<=1;}
  static void Validate(StudioProject doc){
   Check(doc!=null&&doc.Version==1&&doc.Width>0&&doc.Width<=16384&&doc.Height>0&&doc.Height<=1024&&
    !string.IsNullOrWhiteSpace(doc.Name)&&doc.Name.Length<=300&&doc.Layers!=null&&doc.Layers.Count>=1&&doc.Layers.Count<=256);
   foreach(var l in doc.Layers){
    Check(l!=null&&l.Asset!=null&&l.Asset.Length>=13&&l.Asset.StartsWith("imagens/",StringComparison.Ordinal)&&l.Asset.EndsWith(".png",StringComparison.Ordinal)
     &&l.Asset.Length<=100&&l.Asset.IndexOf('/',8)<0&&!l.Asset.Contains("\\")&&!l.Asset.Contains("..")&&l.Name!=null&&l.Name.Length<=512);
    Check(Unit(l.X)&&Unit(l.Y)&&l.Width>0&&l.Height>0&&l.Width<=1&&l.Height<=1&&
     Unit(l.CropX)&&Unit(l.CropY)&&l.CropWidth>0&&l.CropHeight>0&&l.CropX+l.CropWidth<=1.000001&&l.CropY+l.CropHeight<=1.000001&&
     Unit(l.Opacity)&&Unit(l.FadeLeft)&&Unit(l.FadeRight)&&Unit(l.LeftAlpha)&&Unit(l.RightAlpha)&&l.Zoom>=.01&&l.Zoom<=12);
   }
  }
  public static byte[] Json<T>(T data){
   using(var stream=new MemoryStream()){new DataContractJsonSerializer(typeof(T)).WriteObject(stream,data);return stream.ToArray();}
  }
  static MemoryStream Entry(ZipArchive zip,string name,int limit){
   var e=zip.GetEntry(name);Check(e!=null&&e.Length>0&&e.Length<=limit);
   byte[] data=new byte[(int)e.Length];
   using(var s=e.Open()){
    for(int n=0;n<data.Length;){int read=s.Read(data,n,data.Length-n);Check(read>0);n+=read;}
    Check(s.ReadByte()==-1);
   }
   return new MemoryStream(data,false);
  }
  static T ReadJson<T>(ZipArchive zip,string name){
   using(var s=Entry(zip,name,512*1024))return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(s);
  }
  static BitmapSource Png(ZipArchive zip,string name,ref long remaining){
   using(var s=Entry(zip,name,180*1024*1024)){
    var decoder=new PngBitmapDecoder(s,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
    var frame=decoder.Frames[0];long pixels=(long)frame.PixelWidth*frame.PixelHeight;
    Check(frame.PixelWidth<=16384&&frame.PixelHeight<=16384&&pixels<=40000000&&pixels<=remaining);
    remaining-=pixels;
    var copy=new CachedBitmap(frame,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);copy.Freeze();return copy;
   }
  }
  public static Package Read(string path,bool editing){
   using(var file=File.OpenRead(path)){
    Check(file.Length<=MaxBytes);
    using(var zip=new ZipArchive(file,ZipArchiveMode.Read)){
     Check(zip.Entries.Count<=260);
     var m=ReadJson<Manifest>(zip,"metadados.json");
     Check(m!=null&&m.Version==1&&m.Width>0&&m.Width<=16384&&m.Height>0&&m.Height<=1024);
     var pack=new Package();long remaining=(long)m.Width*m.Height;
     pack.Final=Png(zip,"tema.png",ref remaining);Check(pack.Final.PixelWidth==m.Width&&pack.Final.PixelHeight==m.Height);
     if(!editing)return pack;
     pack.Editable=m.Editable;
     if(m.Editable){
      var doc=ReadJson<StudioProject>(zip,"projeto.json");Validate(doc);
      Check(doc.Width==m.Width&&doc.Height==m.Height);
      remaining=MaxPixels;
      foreach(var l in doc.Layers)if(!pack.Images.ContainsKey(l.Asset))pack.Images.Add(l.Asset,Png(zip,l.Asset,ref remaining));
      pack.Doc=doc;
     }else{
      pack.Doc=new StudioProject{Width=m.Width,Height=m.Height,Name=m.Name};
      pack.Doc.Layers.Add(new StudioLayer{Asset="imagens/base.png"});Validate(pack.Doc);
      pack.Images.Add("imagens/base.png",pack.Final);
     }
     return pack;
    }
   }
  }
  static void Put(ZipArchive zip,string name,byte[] data){
   using(var target=zip.CreateEntry(name,CompressionLevel.NoCompression).Open())target.Write(data,0,data.Length);
  }
  static void Picture(ZipArchive zip,string name,BitmapSource image){
   // Converta o alfa pré-multiplicado com arredondamento antes de gravar PNG.
   if(image.Format==PixelFormats.Pbgra32){
    int w=image.PixelWidth,h=image.PixelHeight;
    var bytes=new byte[w*h*4];image.CopyPixels(bytes,w*4,0);
    for(int i=0;i<bytes.Length;i+=4){
     int a=bytes[i+3];if(a==0||a==255)continue;
     for(int j=i;j<i+3;j++)bytes[j]=(byte)Math.Min(255,(bytes[j]*255+a/2)/a);
    }
    image=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,bytes,w*4);
   }
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
   using(var buffer=new MemoryStream()){png.Save(buffer);buffer.Position=0;
    using(var target=zip.CreateEntry(name,CompressionLevel.NoCompression).Open())buffer.CopyTo(target);}
  }
  public void Write(string path,bool editable){
   Validate(Doc);
   if(editable){
    long total=0;foreach(var img in Images.Values)total+=(long)img.PixelWidth*img.PixelHeight;
    if(total>MaxPixels)throw new IOException("O projeto ultrapassa 100 megapixels. Reduza as imagens ou exporte o tema pronto.");
   }
   string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   try{
    using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))
    using(var zip=new ZipArchive(f,ZipArchiveMode.Create)){
     Put(zip,"metadados.json",Json(new Manifest{Width=Doc.Width,Height=Doc.Height,Name=editable?Doc.Name:Path.GetFileNameWithoutExtension(path),Editable=editable}));
     Picture(zip,"tema.png",Final);
     double scale=Math.Min(1,960d/Doc.Width);
     Picture(zip,"preview.png",scale==1?Final:new TransformedBitmap(Final,new ScaleTransform(scale,scale)));
     if(editable){
      Put(zip,"projeto.json",Json(Doc));
      foreach(var pair in Images)Picture(zip,pair.Key,pair.Value);
     }
    }
    Check(new FileInfo(temp).Length<=MaxBytes);
    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
 }

 sealed partial class StudioEditor {
  string currentPath,baseline;
  readonly Dictionary<string,string> localCopies=new Dictionary<string,string>();
  public Theme LocalTheme(string folder,string destination){
   Directory.CreateDirectory(folder);
   string path;
   if(!localCopies.TryGetValue(destination,out path)){
    path=Path.Combine(folder,"Estúdio "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")+" "+Guid.NewGuid().ToString("N").Substring(0,6)+".barvy");
   }
   var pack=new Package{Doc=project,Final=RenderTheme()};
   pack.Write(path,false);localCopies[destination]=path;
   return new Theme(Path.GetFileNameWithoutExtension(path),pack.Final,5){FileName=path,Alpha=1};
  }
  void Guide(){
   var text=new StackPanel{Margin=new Thickness(22,15,22,24)};
   using(var stream=typeof(Barvy).Assembly.GetManifestResourceStream("Guia.md"))
   using(var reader=new StreamReader(stream)){
    string line;
    while((line=reader.ReadLine())!=null){
     if(line.Length==0)continue;
     bool heading=line.StartsWith("#");
     var block=T(line.TrimStart('#',' '),heading?19:14,heading,heading?"#A6BCFF":"#EDF0FF");
     block.TextWrapping=TextWrapping.Wrap;block.Margin=new Thickness(0,heading?16:7,0,0);text.Children.Add(block);
    }
   }
   new Window{Owner=window,Title="Barvy • Guia de criação",FontFamily=window.FontFamily,
    Background=window.Background,Width=Math.Min(710,SystemParameters.WorkArea.Width),
    Height=Math.Min(740,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Content=new ScrollViewer{Content=text,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}.ShowDialog();
  }
  public void MarkSaved(){baseline=Convert.ToBase64String(Package.Json(project));}
  bool Changed(){return baseline!=Convert.ToBase64String(Package.Json(project));}
  public BitmapSource RenderTheme(){
   surface.UpdateLayout();
   return Art.Draw(project.Width,project.Height,g=>{
    var brush=new VisualBrush(surface){ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,project.Width,project.Height)};
    g.DrawRectangle(brush,null,new Rect(0,0,project.Width,project.Height));
   });
  }
  public void WritePackage(string path,bool editable){
   var pack=new Package{Doc=project,Final=RenderTheme()};
   if(editable){
    pack.Images.Add(project.Layers[0].Asset,(BitmapSource)((ImageBrush)backdrop).ImageSource);
    foreach(var p in parts)pack.Images[p.Layer.Asset]=p.Source;
   }
   pack.Write(path,editable);
   if(editable){currentPath=path;MarkSaved();}
  }
  bool Save(bool editable,bool ask){
   try{
    var path=currentPath;
    if(!editable||ask||path==null){
     var dialog=new Microsoft.Win32.SaveFileDialog{Title=editable?"Salvar projeto com as imagens originais":"Exportar somente o tema pronto",Filter="Barvy|*.barvy",DefaultExt=".barvy",FileName=project.Name+(editable?" - Projeto":" - Tema")+".barvy"};
     if(dialog.ShowDialog(window)!=true)return false;
     path=dialog.FileName;
     if(!IsPackage(path))throw new IOException("Use a extensão .barvy.");
    }
    if(!editable&&string.Equals(path,currentPath,StringComparison.OrdinalIgnoreCase))throw new IOException("Escolha outro nome para preservar o projeto editável.");
    WritePackage(path,editable);
    window.Title="Estúdio  •  "+(editable?"Salvo":"Exportado")+"  •  "+Path.GetFileName(path);
    return true;
   }catch(Exception ex){MessageBox.Show(window,ex.Message,"Não foi possível salvar");return false;}
  }
  public bool MayClose(){
   if(!Changed())return true;
   var answer=MessageBox.Show(window,"Salvar as alterações no projeto antes de continuar?","Estúdio",MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Yes);
   return answer==MessageBoxResult.No||answer==MessageBoxResult.Yes&&Save(true,false);
  }
  public void Restore(Package pack,string path){
   var doc=pack.Doc;
   parts.Clear();surface.Children.Clear();past.Clear();future.Clear();gesture=null;active=null;
   project.Width=doc.Width;project.Height=doc.Height;project.Name=doc.Name;
   project.Layers.Clear();project.Layers.Add(doc.Layers[0]);
   backdrop=new ImageBrush(pack.Images[doc.Layers[0].Asset]);
   surface.Width=doc.Width;surface.Height=doc.Height;
   controls[0].Maximum=doc.Width;controls[1].Maximum=doc.Height;
   for(int i=1;i<doc.Layers.Count;i++){
    var l=doc.Layers[i];Append(pack.Images[l.Asset],l.Name,l,false);
   }
   Rebuild(parts.Count==0?null:parts[parts.Count-1]);Buttons();ShowFinish(false);
   localCopies.Clear();currentPath=pack.Editable?path:null;MarkSaved();
   window.Title="Estúdio  •  "+(path==null?project.Name:Path.GetFileName(path));
  }
  public void Files(DockPanel heading,Action refresh,Action create){
   MarkSaved();
   Action open=delegate{
    var dialog=new Microsoft.Win32.OpenFileDialog{Title="Abrir projeto ou tema",Filter="Barvy|*.barvy"};
    if(dialog.ShowDialog(window)!=true||!MayClose())return;
    try{var pack=Package.Read(dialog.FileName,true);Restore(pack,dialog.FileName);refresh();}
    catch(Exception ex){MessageBox.Show(window,ex.Message,"Não foi possível abrir");}
   };
   var file=new Button{Content="Arquivo  ▾"};file.Margin=new Thickness(12,0,0,0);
   DockPanel.SetDock(file,Dock.Right);heading.Children.Insert(1,file);
   var menu=new ContextMenu{Background=B("#1B2032"),Foreground=Brushes.White,FontFamily=window.FontFamily,FontSize=14};
   menu.Foreground=B("#F5F6FF");
   menu.Template=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(
    "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ContextMenu'><Border Background='{TemplateBinding Background}' BorderBrush='#687492' BorderThickness='1' CornerRadius='9' Padding='5'><ItemsPresenter/></Border></ControlTemplate>");
   Action<string,string,Action> command=(label,key,action)=>{
    var item=new MenuItem{Header=label,InputGestureText=key,Padding=new Thickness(10,7,10,7)};
    item.Click+=delegate{action();};menu.Items.Add(item);
   };
   command("Novo tema","Ctrl+N",create);
   command("Abrir projeto ou tema…","Ctrl+O",open);
   command("Salvar projeto","Ctrl+S",()=>Save(true,false));
   command("Salvar projeto como…","Ctrl+Shift+S",()=>Save(true,true));
   menu.Items.Add(new Separator());
   command("Exportar tema para compartilhar…","Ctrl+E",()=>Save(false,true));
   menu.Items.Add(new Separator());command("Guia de criação","F1",Guide);
   file.Click+=delegate{menu.PlacementTarget=file;menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;};
   window.PreviewKeyDown+=(o,e)=>{
    if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.N)create();
    else if(e.Key==Key.F1)Guide();
    else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.O)open();
    else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.E)Save(false,true);
    else if(e.Key==Key.S&&(Keyboard.Modifiers&ModifierKeys.Control)!=0)Save(true,(Keyboard.Modifiers&ModifierKeys.Shift)!=0);
    else return;
    e.Handled=true;
   };
  }
 }
}