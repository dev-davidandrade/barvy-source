using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

partial class Bar {
 // Use the button layer already separated from the backdrop. Nothing in the
 // render callback queries UI Automation, captures pixels or redraws the theme.
 readonly Canvas dragCanvas=new Canvas{IsHitTestVisible=false,ClipToBounds=true};
 BitmapSource pressImage;
 List<Rect> pressSlots;
 bool horizontalDrag;
 int picked,insertAt;
 double grabOffset;
 double[] centers;
 TranslateTransform[] offsets;
 internal int DragShift {get{return insertAt-picked;}}
 internal bool CachedDrag {get{return offsets!=null;}}
 double Axis(Point p){return horizontalDrag?p.X:p.Y;}
 double Center(Rect b){return horizontalDrag?b.X+b.Width/2:b.Y+b.Height/2;}
 void RememberButtons(){
  var image=fringe.Background as ImageBrush;
  pressImage=image==null?null:image.ImageSource as BitmapSource;
  pressSlots=taskSlots;
 }
 bool PrepareDrag(){
  var src=pressImage;
  if(src==null||!pressOrigin.HasValue||src.PixelWidth!=last.W||src.PixelHeight!=last.H||
     !HasCutout||highContrast||pressSlots==null||pressSlots.Count==0)return false;
  horizontalDrag=last.W>last.H;
  var slots=new List<Rect>(pressSlots);
  slots.Sort((a,b)=>Center(a).CompareTo(Center(b)));
  picked=slots.FindIndex(s=>s.Contains(pressOrigin.Value));
  if(picked<0)return false;
  var parts=new List<Image>();
  var holes=new GeometryGroup{FillRule=FillRule.Nonzero};
  var positions=new double[slots.Count];
  var transforms=new TranslateTransform[slots.Count];
  for(int i=0;i<slots.Count;i++){
   Rect s=slots[i];
   int x=(int)Math.Round(s.Left),y=(int)Math.Round(s.Top);
   int w=(int)Math.Round(s.Right)-x,h=(int)Math.Round(s.Bottom)-y;
   if(x<0||y<0||w<18||h<18||w>h*1.6||h>w*1.6||x+w>src.PixelWidth||y+h>src.PixelHeight)return false;
   var part=new CroppedBitmap(src,new Int32Rect(x,y,w,h));part.Freeze();
   var image=new Image{Source=part,Width=w*density,Height=h*density,Stretch=Stretch.Fill};
   Canvas.SetLeft(image,x*density);Canvas.SetTop(image,y*density);
   holes.Children.Add(new RectangleGeometry(new Rect(x*density,y*density,w*density,h*density)));
   transforms[i]=new TranslateTransform();image.RenderTransform=transforms[i];
   positions[i]=Center(s);parts.Add(image);
  }
  insertAt=picked;centers=positions;offsets=transforms;
  grabOffset=Axis(pressOrigin.Value)-centers[picked];
  Panel.SetZIndex(parts[picked],1);
  foreach(var part in parts)dragCanvas.Children.Add(part);
  for(int i=0;i<slots.Count;i++){
   Grid lamp;if(lampBySlot.TryGetValue(slots[i],out lamp))lamp.RenderTransform=transforms[i];
  }
  var outside=new CombinedGeometry(GeometryCombineMode.Exclude,
   new RectangleGeometry(new Rect(0,0,last.W*density,last.H*density)),holes);
  outside.Freeze();fringe.Clip=outside;
  notifications.Visibility=Visibility.Hidden;
  motion.OpacityMask=null;
  CompositionTarget.Rendering+=RenderDrag;
  return true;
 }
 void RenderDrag(object sender,EventArgs args){
  if(!dragging||!pressOrigin.HasValue||!IsVisible)return;
  var p=System.Windows.Forms.Cursor.Position;
  MoveDrag(new Point(p.X-last.x,p.Y-last.y));
 }
 static readonly IEasingFunction easeSlide=new QuadraticEase{EasingMode=EasingMode.EaseOut};
 internal void MoveDrag(Point pointer){
  if(!CachedDrag)return;
  double at=Math.Max(centers[0],Math.Min(centers[centers.Length-1],Axis(pointer)-grabOffset));
  double shift=Math.Round(at-centers[picked])*density;
  if(horizontalDrag)offsets[picked].X=shift;else offsets[picked].Y=shift;
  int dest=insertAt;
  while(dest+1<centers.Length&&at>(centers[dest]+centers[dest+1])*.5+2)dest++;
  while(dest>0&&at<(centers[dest-1]+centers[dest])*.5-2)dest--;
  if(dest==insertAt)return;
  var prop=horizontalDrag?TranslateTransform.XProperty:TranslateTransform.YProperty;
  for(int i=Math.Min(insertAt,dest);i<=Math.Max(insertAt,dest);i++){
   if(i==picked)continue;
   int to=i>picked&&i<=dest?i-1:i<picked&&i>=dest?i+1:i;
   double target=(centers[to]-centers[i])*density;
   var move=new DoubleAnimation((double)offsets[i].GetValue(prop),target,TimeSpan.FromMilliseconds(105)){EasingFunction=easeSlide};
   offsets[i].BeginAnimation(prop,move);
  }
  insertAt=dest;
 }
 void SnapDrag(){
  if(!CachedDrag)return;
  CompositionTarget.Rendering-=RenderDrag;
  var prop=horizontalDrag?TranslateTransform.XProperty:TranslateTransform.YProperty;
  offsets[picked].BeginAnimation(prop,new DoubleAnimation((centers[insertAt]-centers[picked])*density,
   TimeSpan.FromMilliseconds(95)){EasingFunction=easeSlide});
 }
 void ClearDrag(){
  pressSlots=null;pressImage=null;
  if(!CachedDrag)return;
  CompositionTarget.Rendering-=RenderDrag;
  foreach(var lamp in lampBySlot.Values)lamp.RenderTransform=Transform.Identity;
  offsets=null;centers=null;dragCanvas.Children.Clear();fringe.Clip=null;
  notifications.Visibility=Visibility.Visible;
 }
}