using System;
using System.Collections.Generic;
using System.Windows;
using System.Runtime.InteropServices;
using System.Text;

partial class Bar {
 delegate bool WindowVisitor(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]static extern bool EnumWindows(WindowVisitor visit,IntPtr param);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder text,int count);
 // A short underline alone cannot distinguish minimized from background windows.
 static HashSet<Rect> MinimizedSlots(Dictionary<Rect,string> names){
  var result=new HashSet<Rect>();var visible=new HashSet<Rect>();
  var title=new StringBuilder(512);
  EnumWindows(delegate(IntPtr hwnd,IntPtr p){
   if(!IsWindowVisible(hwnd)||(GetWindowLong(hwnd,-20)&0x80)!=0||GetWindow(hwnd,4)!=IntPtr.Zero||GetWindowText(hwnd,title,512)==0)return true;
   var label=title.ToString();
   foreach(var item in names){
    string name=item.Value;if(string.IsNullOrWhiteSpace(name))continue;
    if(label.Equals(name,StringComparison.OrdinalIgnoreCase)||label.EndsWith(" - "+name,StringComparison.OrdinalIgnoreCase)||
       label.EndsWith(" — "+name,StringComparison.OrdinalIgnoreCase)||label.EndsWith(" – "+name,StringComparison.OrdinalIgnoreCase)){
     if(IsIconic(hwnd))result.Add(item.Key);else visible.Add(item.Key);
    }
   }
   return true;
  },IntPtr.Zero);
  result.ExceptWith(visible);return result;
 }
}