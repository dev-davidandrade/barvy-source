using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Windows.Media;
using System.Threading;
using System.Windows;

partial class Barvy {
 string profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Barvy","perfil.xml");
 bool testing;
 EventWaitHandle activate;
 static void WriteStyle(XElement doc,Theme t){
   doc.Add(t.Icons.Save());
   doc.Add(new XElement("style",new XAttribute("id",t.FileName??t.Name),new XAttribute("finish",t.Material),
    new XAttribute("framing",1),new XAttribute("pattern",t.Mode),new XAttribute("texture",t.Texture),new XAttribute("mirror",t.Mirror),
    new XAttribute("band",t.Band),new XAttribute("transparency",t.Transparency),
    new XAttribute("base",t.BaseMode),new XAttribute("custom",t.Custom.ToString()),new XAttribute("themeGlow",t.ThemeGlow),
    new XAttribute("glow",t.Glow.ToString()),new XAttribute("power",t.Power),new XAttribute("opacity",t.Alpha),
    new XAttribute("zoom",t.Zoom),new XAttribute("x",t.X),new XAttribute("y",t.Y)));
 }
 Theme ReadStyle(XElement doc){
   var e=doc.Element("style");
   string key=(string)e.Attribute("id");
   var t=themes.Find(a=>(a.FileName??a.Name)==key);
   // Imported images have absolute paths. Only retired built-ins migrate to Aurora.
   if(t==null&&!string.IsNullOrEmpty(key)&&!Path.IsPathRooted(key))
    t=themes.Find(a=>a.FileName==null&&a.Name=="Aurora");
   if(t==null)return null;
   var copy=t.Copy();
   copy.Material=(int)e.Attribute("finish");copy.Mode=(int)e.Attribute("pattern");
   if(copy.Material<0||copy.Material>=Composition.Names.Length||copy.Mode<0||copy.Mode>=modes.Length)throw new InvalidDataException();
   copy.Texture=(bool)e.Attribute("texture");copy.Mirror=(bool)e.Attribute("mirror");
   copy.Band=e.Attribute("band")==null?0:Scalar(e,"band");
   copy.Transparency=e.Attribute("transparency")==null?0:Scalar(e,"transparency");
   copy.BaseMode=(int?)e.Attribute("base")??1;
   if(copy.BaseMode==0)copy.BaseMode=1;
   if(copy.BaseMode<0||copy.BaseMode>2)throw new InvalidDataException();
   copy.ThemeGlow=(bool?)e.Attribute("themeGlow")??false;
   if(e.Attribute("custom")!=null)copy.Custom=(Color)ColorConverter.ConvertFromString((string)e.Attribute("custom"));
   if((bool?)e.Attribute("overrideTint")==true&&e.Attribute("tint")!=null){
    copy.Custom=(Color)ColorConverter.ConvertFromString((string)e.Attribute("tint"));copy.BaseMode=2;
   }
   if(e.Attribute("glow")!=null)copy.Glow=(Color)ColorConverter.ConvertFromString((string)e.Attribute("glow"));
   copy.Power=Scalar(e,"power");copy.Alpha=Scalar(e,"opacity");copy.Zoom=Math.Max(1,Scalar(e,"zoom",4));
   copy.X=Scalar(e,"x");copy.Y=Scalar(e,"y");
   if(e.Attribute("framing")==null&&copy.ThumbnailX.HasValue&&copy.Mode==2){
    copy.Mode=5;copy.Zoom=1;copy.X=copy.Y=.5;
   }
   copy.Icons=IconStyle.Load(doc.Element("icons"));
   if(doc.Element("icons")==null&&!copy.ThemeGlow)copy.Icons.HoverInk=2;
   return copy;
 }
 void SaveState(){WriteProfile(false);}
 void WriteProfile(bool required){
  if(testing&&!required)return;
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(profile));
   var doc=new XElement("barvy",new XAttribute("active",applied!=null));
   doc.SetAttributeValue("adaptiveContrast",adaptiveContrast);
   foreach(var id in hidden)doc.Add(new XElement("hidden",id));
   foreach(var theme in themes)if(theme.FileName!=null)doc.Add(new XElement("image",theme.FileName));
   doc.SetAttributeValue("clockStrength",clockStrength);
   doc.SetAttributeValue("appearance",appearance);doc.SetAttributeValue("trayAction",trayAction);
   doc.SetAttributeValue("monthly",monthly);doc.SetAttributeValue("lastCheck",lastCheck);
   doc.SetAttributeValue("closeToTray",closeToTray);
   doc.SetAttributeValue("iconStrength",iconStrength);
   doc.SetAttributeValue("iconContrast",iconContrast);
   SaveSizes(doc);AppIcons.Save(doc);
   WriteStyle(doc,applied??generalDraft??selected);
   foreach(var pair in overrides){
    var node=new XElement("appearance",new XAttribute("monitor",pair.Key));
    WriteStyle(node,pair.Value);doc.Add(node);
   }
   string tmp=profile+".tmp";doc.Save(tmp);
   if(File.Exists(profile))File.Replace(tmp,profile,null);else File.Move(tmp,profile);
  }catch(Exception){if(required)throw;Status("Não foi possível salvar o perfil local.");}
 }
 static double Scalar(XElement e,string key,double max=1){
  double v=(double)e.Attribute(key);
  if(double.IsNaN(v)||v<0||v>max)throw new InvalidDataException();
  return v;
 }
 bool LoadState(){
  if(!File.Exists(profile))return false;
  try{
   var doc=XElement.Load(profile);
   adaptiveContrast=(bool?)doc.Attribute("adaptiveContrast")??true;
   appearance=Math.Max(0,Math.Min(2,(int?)doc.Attribute("appearance")??0));
   trayAction=Math.Max(0,Math.Min(2,(int?)doc.Attribute("trayAction")??0));
   monthly=(bool?)doc.Attribute("monthly")??false;lastCheck=(long?)doc.Attribute("lastCheck")??0;
   closeToTray=(bool?)doc.Attribute("closeToTray")??true;
   clockStrength=doc.Attribute("clockStrength")==null?1:Scalar(doc,"clockStrength",1.5);
   iconStrength=doc.Attribute("iconStrength")==null?1:Scalar(doc,"iconStrength",1.5);
   iconContrast=(bool?)doc.Attribute("iconContrast")??true;
   ReadSizes(doc);AppIcons.Load(doc);
   foreach(var item in doc.Elements("image").Reverse()){
    string path=item.Value;
    try{
     if(!Path.IsPathRooted(path)||path.StartsWith(@"\\")||!File.Exists(path))continue;
     themes.Insert(0,new Theme(Path.GetFileNameWithoutExtension(path),LoadTheme(path),IsPackage(path)?5:0){FileName=path});
    }catch(Exception){}
   }
   hidden.Clear();
   foreach(var entry in doc.Elements("hidden"))hidden.Add(entry.Value);
   overrides.Clear();
   foreach(var node in doc.Elements("appearance")){
    try{
     string id=(string)node.Attribute("monitor");
     var saved=ReadStyle(node);
     if(saved!=null&&!string.IsNullOrEmpty(id))overrides[id]=saved;
    }catch(Exception){continue;}
   }
   var copy=ReadStyle(doc);
   if(copy==null){Status("Imagem ausente. Escolha outra textura.");return false;}
   themes[themes.FindIndex(a=>(a.FileName??a.Name)==(copy.FileName??copy.Name))]=selected=copy;
   return (bool)doc.Attribute("active");
  }catch(Exception){Status("Perfil inválido. Escolha um novo tema.");return false;}
 }
 void Choose(Theme t){
  t.Band=selected.Band;t.Transparency=selected.Transparency;
  t.Icons=selected.Icons.Copy();
  t.BaseMode=selected.BaseMode;t.Custom=selected.Custom;t.ThemeGlow=selected.ThemeGlow;
  t.Material=selected.Material;t.Power=selected.Power;t.Glow=selected.Glow;
  t.Mirror=selected.Mirror;t.Alpha=selected.Alpha;t.Texture=true;selected=t;
 }
 void RemoveImage(Theme t){
  if(t.FileName==null||!themes.Remove(t))return;
  hidden.Remove(t.FileName);
  foreach(var id in overrides.Where(a=>a.Value.FileName==t.FileName).Select(a=>a.Key).ToArray())overrides.Remove(id);
  if(generalDraft!=null&&generalDraft.FileName==t.FileName)generalDraft=themes.Find(a=>a.FileName==null).Copy();
  if(selected.FileName==t.FileName)Choose(themes.Find(a=>a.FileName==null).Copy());
  if(applied!=null&&applied.FileName==t.FileName)Restore(false);
  else if(applied!=null)SyncBars();
  Go(0);Status("Removida da coleção. O arquivo original foi mantido.");SaveState();
 }
 void Wake(){
  if(win.WindowState==WindowState.Minimized)win.WindowState=WindowState.Normal;
  win.Show();win.Activate();
 }
}
