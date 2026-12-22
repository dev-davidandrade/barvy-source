using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

// TranslucentTB 2026.4, ExplorerTAP/ITaskbarAppearanceService.idl (GPL-3.0).
internal sealed class TaskbarGlass : IDisposable {
 [ComImport,Guid("5bcf9150-c28a-4ef2-913c-4c3ea2f5ead0"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ITaskbarAppearanceService {
  void SetTaskbarAppearance(IntPtr taskbar,int brush,uint color);
  void SetTaskbarBlur(IntPtr taskbar,uint color,float amount);
  void ReturnTaskbarToDefaultAppearance(IntPtr taskbar);
  void SetTaskbarBorderVisibility(IntPtr taskbar,int visible);
  void RestoreAllTaskbarsToDefault();
  void RestoreAllTaskbarsToDefaultWhenProcessDies(int pid);
 }
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]
 static extern IntPtr FindWindow(string type,string title);
 [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory|DllImportSearchPath.System32)]
 [DllImport(@"Glass2026.4\ExplorerTAP.dll",CallingConvention=CallingConvention.Cdecl)]
 static extern int InjectExplorerTAP(IntPtr taskbar,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out ITaskbarAppearanceService service);
 ITaskbarAppearanceService service;
 bool owner;
 void Connect(){
  var primary=FindWindow("Shell_TrayWnd",null);
  if(primary==IntPtr.Zero||FindWindow("TTB_WorkerWindow",null)!=IntPtr.Zero)throw new InvalidOperationException();
  string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"Glass2026.4\ExplorerTAP.dll");
  using(var file=File.OpenRead(path))
  using(var hash=SHA256.Create()){
   if(BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")!="EE4051D9E1805DC9B940CAA77816423F9CBA31A9F9B5EA51DB840405D365D19C")
    throw new InvalidDataException();
   Guid iid=typeof(ITaskbarAppearanceService).GUID;
   Marshal.ThrowExceptionForHR(InjectExplorerTAP(primary,ref iid,out service));
  }
  using(var process=System.Diagnostics.Process.GetCurrentProcess())
   service.RestoreAllTaskbarsToDefaultWhenProcessDies(process.Id);
  owner=true;
 }
 void Clear(IntPtr tray){
  service.SetTaskbarAppearance(tray,1,0);
  service.SetTaskbarBorderVisibility(tray,0);
 }
 void Release(){
  if(service==null)return;
  try{if(owner)service.RestoreAllTaskbarsToDefault();}
  catch(COMException){}
  finally{owner=false;Marshal.ReleaseComObject(service);service=null;}
 }

 // Serialize COM calls off the WPF thread. Only the latest request matters.
 readonly object gate=new object();
 IntPtr[] pending;
 bool running,closed;
 volatile string status="";
 public string Status {get{return status;}}
 public void Request(IntPtr[] bars){
  lock(gate){
   if(closed)return;
   pending=bars;
   if(running)return;
   running=true;
   ThreadPool.QueueUserWorkItem(Work);
  }
 }
 void Work(object ignored){
  for(;;){
   IntPtr[] bars;
   lock(gate){
    if(pending==null){running=false;Monitor.PulseAll(gate);return;}
    bars=pending;pending=null;
   }
   try{
    if(bars.Length==0||Bar.ExternalGlass){
     Release();
     status=bars.Length==0?"":"Transparência externa";
     continue;
    }
    if(!owner)Connect();
    lock(gate){if(pending!=null)continue;}
    foreach(var tray in bars)
     if(tray==Bar.Shell||Bar.SecondaryTray(tray))Clear(tray);
    status="Transparência integrada";
   }catch(Exception e){
    Release();
    status="Transparência indisponível ("+e.HResult.ToString("X8")+")";
   }
  }
 }
 public void Dispose(){
  lock(gate){
   Request(new IntPtr[0]);closed=true;
   if(running)Monitor.Wait(gate,1200);
  }
 }
}

partial class Barvy {
 readonly TaskbarGlass glass=new TaskbarGlass();
 IntPtr[] glassBars=new IntPtr[0];
 bool externalGlass;
 IntPtr primaryGlass;
 DateTime shellReady;
 bool waitForShell;
 bool suspendedGlass;
 void SyncGlass(bool force){
  if(!watchDisplays||closing||!nativeIcons)return;
  var primary=Bar.Shell;
  if(primaryGlass!=primary){
   // A recreated Explorer exposes the tray before its XAML tree is ready.
   if(primaryGlass!=IntPtr.Zero||waitForShell){
    glass.Request(new IntPtr[0]);
    shellReady=DateTime.UtcNow.AddSeconds(3);
    waitForShell=true;
   }
   primaryGlass=primary;
  }
  bool suspend=System.Windows.SystemParameters.HighContrast||primary==IntPtr.Zero||surfaces.Count==0;
  if(suspend){
   if(!suspendedGlass)glass.Request(new IntPtr[0]);
   suspendedGlass=true;return;
  }
  if(waitForShell){
   if(DateTime.UtcNow<shellReady)return;
   waitForShell=false;force=true;
  }
  if(suspendedGlass){force=true;suspendedGlass=false;}
  bool external=Bar.ExternalGlass;
  if(!force&&external==externalGlass&&glassBars.Length==surfaces.Count&&glassBars.All(surfaces.ContainsKey))return;
  externalGlass=external;
  glassBars=surfaces.Keys.ToArray();
  glass.Request(glassBars);
 }
}