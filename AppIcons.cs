using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Xml.Linq;

static class AppIcons {
 [ComImport,Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IFactory { [PreserveSig]int GetImage(System.Drawing.Size size,uint flags,out IntPtr hb); }
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHCreateItemFromParsingName(string name,IntPtr ctx,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IFactory item);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr h);
 static BitmapSource Read(string path,int n){
  IFactory item; var id=typeof(IFactory).GUID;
  int hr=SHCreateItemFromParsingName(path,IntPtr.Zero,ref id,out item);
  if(hr<0)return null;
  IntPtr h=IntPtr.Zero;
  try{
   hr=item.GetImage(new System.Drawing.Size(n,n),4,out h);
   if(hr<0||h==IntPtr.Zero)return null;
   var img=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
   img.Freeze();return img;
  }finally{if(h!=IntPtr.Zero)DeleteObject(h);Marshal.ReleaseComObject(item);}
 }

 internal static readonly string[] Keys={"native","shell","camera","video","folder","globe","music","terminal","chat","star","home","game"};
 internal static readonly string[] Titles={"Windows","Alta resolução","Câmera","Filmadora","Pasta","Globo","Música","Terminal","Conversa","Estrela","Casa","Controle"};
 internal static readonly string[] Symbols={"\uE777","\uE8B9","\uE722","\uE714","\uE8B7","\uE774","\uE8D6","\uE756","\uE8BD","\uE734","\uE80F","\uE7FC"};
 static readonly Dictionary<string,string> choices=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 static readonly Dictionary<string,byte[]> cache=new Dictionary<string,byte[]>();
 internal static string Choice(string id){
  lock(choices){
   string value;
   if(choices.TryGetValue(id,out value))return value;
   return id.StartsWith("OpenAI.Codex_",StringComparison.OrdinalIgnoreCase)||id.StartsWith("OpenAI.ChatGPT-Desktop_",StringComparison.OrdinalIgnoreCase)?"shell":"native";
  }
 }
 internal static void Set(string id,string value){
  if(string.IsNullOrWhiteSpace(id)||Array.IndexOf(Keys,value)<0)return;
  lock(choices)choices[id]=value;
 }
 internal static void Save(XElement doc){
  lock(choices)foreach(var pair in choices)doc.Add(new XElement("appIcon",new XAttribute("id",pair.Key),new XAttribute("type",pair.Value)));
 }
 internal static void Load(XElement doc){
  lock(choices){
   choices.Clear();
   foreach(var a in doc.Elements("appIcon"))Set((string)a.Attribute("id"),(string)a.Attribute("type"));
  }
 }
 static BitmapSource Symbol(int index,int size){
  GlyphTypeface font;ushort glyph;
  var type=new Typeface("Segoe Fluent Icons");
  if(!type.TryGetGlyphTypeface(out font)||!font.CharacterToGlyphMap.TryGetValue(Symbols[index][0],out glyph))return null;
  var geometry=font.GetGlyphOutline(glyph,100,100);
  var bounds=geometry.Bounds;
  if(bounds.IsEmpty)return null;
  double scale=(size-2)/Math.Max(bounds.Width,bounds.Height);
  geometry.Transform=new MatrixTransform(scale,0,0,scale,size*.5-(bounds.X+bounds.Width*.5)*scale,size*.5-(bounds.Y+bounds.Height*.5)*scale);
  var visual=new DrawingVisual();
  using(var dc=visual.RenderOpen())dc.DrawGeometry(Brushes.White,null,geometry);
  var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bmp.Render(visual);return bmp;
 }
 internal static byte[] Pixels(string id,string kind,int size){
  string key=(kind=="shell"?id:kind)+"|"+size;
  lock(cache){
   byte[] pixels;
   if(cache.TryGetValue(key,out pixels))return pixels;
   try{
    var bmp=kind=="shell"?Read(@"shell:AppsFolder\"+id,size):Symbol(Array.IndexOf(Keys,kind),size);
    if(bmp==null||bmp.PixelWidth!=size||bmp.PixelHeight!=size)return null;
    pixels=new byte[size*size*4];
    new FormatConvertedBitmap(bmp,PixelFormats.Bgra32,null,0).CopyPixels(pixels,size*4,0);
    int visible=0;
    for(int i=3;i<pixels.Length;i+=4)if(pixels[i]>32)visible++;
    if(visible<size||visible==size*size)return null;
    if(cache.Count>=128)cache.Clear();
    return cache[key]=pixels;
   }catch(Exception){return null;}
  }
 }
 // Preserve the native indicator strip and leave ambiguous alert frames intact.
 internal static void Replace(byte[] dst,int w,int h,Dictionary<Rect,string> ids,List<Rect> alerts,int requested,List<Rect> moving){
  int depth=Math.Min(w,h);
  foreach(var item in ids){
   var slot=item.Key;
   string kind=Choice(item.Value);
   if(kind=="native"||alerts!=null&&alerts.Contains(slot))continue;
   int span=(int)Math.Round(w>h?slot.Width:slot.Height);
   if(span<depth*.65||span>depth*1.4)continue;
   double cx=slot.X+slot.Width/2,cy=slot.Y+slot.Height/2;
   if(moving!=null&&!moving.Exists(a=>Math.Abs(a.X+a.Width/2-cx)<=2&&Math.Abs(a.Y+a.Height/2-cy)<=2))continue;
   int size=Math.Max(depth/2,Math.Min(requested,Math.Min(span-span/4,depth*3/4)));
   int x=(int)Math.Round(cx)-size/2,y=(int)Math.Round(cy)-size/2;
   if(size<8||x<0||y<0||x+size>w||y+size>h)continue;
   var tile=Pixels(item.Value,kind,size);
   if(tile==null)continue;
   for(int row=0;row<size;row++)Buffer.BlockCopy(tile,row*size*4,dst,((y+row)*w+x)*4,size*4);
  }
 }
}
