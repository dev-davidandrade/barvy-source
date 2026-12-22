using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class Marca {
 static Color C(string s){return (Color)ColorConverter.ConvertFromString(s);}
 static LinearGradientBrush Gradient(string top,string bottom){return new LinearGradientBrush(C(top),C(bottom),65);}
 [STAThread] static void Main(){
  int[] sizes={16,20,24,32,40,48,64,128,256};
  using(var icon=new BinaryWriter(File.Create("Barvy.ico"))){
   icon.Write((short)0);icon.Write((short)1);icon.Write((short)sizes.Length);
   int offset=6+sizes.Length*16;
   var frames=new MemoryStream[sizes.Length];
   for(int i=0;i<sizes.Length;i++){
    int n=sizes[i];
    var v=new DrawingVisual();
    using(var g=v.RenderOpen()){
     g.PushTransform(new ScaleTransform(n/256.0,n/256.0));
     g.DrawRoundedRectangle(Gradient("#BBF9FF","#62DCFC"),null,new Rect(43,13,170,102),26,26);
     g.DrawRoundedRectangle(Gradient("#90C5FF","#5678EF"),null,new Rect(25,53,206,117),30,30);
     g.DrawGeometry(Gradient("#668CFF","#4631CE"),null,Geometry.Parse("M 12,120 Q 10,96 36,96 H 79 C 100,96 98,118 119,118 H 137 C 158,118 156,96 177,96 H 220 Q 246,96 244,120 L 233,211 Q 229,242 196,242 H 60 Q 27,242 23,211 Z"));
     var pen=new Pen(Brushes.White,18){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
     g.DrawGeometry(null,pen,Geometry.Parse("M 68,177 H 78 M 109,177 H 147 M 178,177 H 188"));
     g.Pop();
    }
    var bmp=new RenderTargetBitmap(n,n,96,96,PixelFormats.Pbgra32);bmp.Render(v);
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
    var data=frames[i]=new MemoryStream();encoder.Save(data);
    icon.Write((byte)n);icon.Write((byte)n);icon.Write((short)0);icon.Write((short)1);icon.Write((short)32);
    icon.Write((int)data.Length);icon.Write(offset);offset+=(int)data.Length;
   }
   foreach(var frame in frames)icon.Write(frame.ToArray());
  }
 }
}

