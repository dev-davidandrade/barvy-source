using System.Reflection;
using System.Windows.Media.Imaging;

static partial class Art {
 public static BitmapSource Panorama(string name){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name+".png")){
   var image=BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
   image.Freeze();return image;
  }
 }
}
