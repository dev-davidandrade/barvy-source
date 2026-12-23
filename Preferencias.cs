using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Net;
using System.Xml.Linq;
using Microsoft.Win32;
using System.Reflection;
using System.Runtime.Serialization.Json;

partial class Barvy {
 static bool light;
 int appearance,trayAction;
 bool monthly,checking;
 long lastCheck;
 string updateNote;
 System.Windows.Forms.ToolStripMenuItem trayKeep;
 const string Releases="https://github.com/dev-davidandrade/barvy/releases";
 static readonly System.Collections.Generic.Dictionary<string,string> day=new System.Collections.Generic.Dictionary<string,string>{
  {"#AAC1FF","#31529C"},{"#B5BFD6","#52617F"},{"#BAC9EF","#485B83"},{"#111421","#F6F8FF"},{"#181A27","#E9EEFC"},{"#1F2433","#FFFFFF"},{"#F5F6FF","#192341"},
  {"#444E64","#BCC8E0"},{"#414B66","#BCC8E0"},{"#464E65","#C2CDE5"},{"#1E2434","#EBF0FC"},
  {"#23293C","#E7ECFB"},{"#303959","#C6D7FF"},{"#202639","#DCE3F4"},{"#333D56","#D2DBEE"},
  {"#383F5E","#CFDDFF"},{"#384366","#CFDDFF"},{"#28304A","#DBE7FF"},{"#1A1F30","#FFFFFF"},
  {"#303951","#C6D0E6"},{"#343A4D","#C4CDE2"},{"#43495C","#C2CDE5"},{"#191E30","#EFF3FF"},
  {"#BCC7DD","#485877"},{"#BAC5DE","#465779"},{"#B6C1D7","#485877"},{"#B8CAFF","#3455A1"},
  {"#ABC2FF","#3455A1"},{"#DAE3FF","#283959"},{"#C3CFFF","#304980"},{"#E1E9FF","#26395A"},
  {"#B8C6E2","#445679"},{"#ADBCDC","#475B89"},{"#A5C6FF","#3455A1"},{"#A6C1FF","#3455A1"},
  {"#1B2032","#E6ECFA"},{"#394E84","#C1D3FF"},{"#364678","#C1D3FF"},{"#EDF0FF","#293654"},
  {"#A6BCFF","#304D91"},{"#18FFFFFF","#180F3C92"}
 };
 void Skin(){
  light=appearance==1||appearance==2&&Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1))!=0;
  if(studio!=null)StudioCaption(studio);
  foreach(var pair in day)win.Resources["ui"+pair.Key.Substring(1)]=B(pair.Key);
  win.Resources["Side"]=new LinearGradientBrush(light?Color.FromRgb(231,237,252):Color.FromRgb(25,30,46),light?Color.FromRgb(237,231,248):Color.FromRgb(42,32,49),82);
 }
 void SystemSkin(object sender,UserPreferenceChangedEventArgs e){
  if(appearance==2&&!closing&&e.Category!=UserPreferenceCategory.Mouse)win.Dispatcher.BeginInvoke(new Action(delegate{if(!closing){bool old=light;Skin();if(old!=light)Go(page);}}));
 }
 void Heading(string title){
  var line=new DockPanel{Margin=new Thickness(0,14,0,12)};
  var text=T(title,18,true);text.Margin=new Thickness(0,0,14,0);
  line.Children.Add(text);line.Children.Add(new Border{Height=1,Background=B("#43495C"),VerticalAlignment=VerticalAlignment.Center});body.Children.Add(line);
 }
 void Explain(string s){
  var t=T(s,14,false,"#BCC7DD");t.TextWrapping=TextWrapping.Wrap;t.Margin=new Thickness(0,0,0,10);body.Children.Add(t);
 }
 void SettingRow(string label,string action,Action handler){
  var row=new DockPanel();Right(row,Btn(action,delegate{try{handler();}catch(Exception ex){MessageBox.Show(win,ex.Message,"Barvy");}}));
  var text=T(label,15,true);text.TextWrapping=TextWrapping.Wrap;text.Margin=new Thickness(0,0,12,0);row.Children.Add(text);
  body.Children.Add(new Border{Child=row,Background=B("#1E2434"),CornerRadius=new CornerRadius(15),BorderBrush=B("#444E64"),BorderThickness=new Thickness(1),Padding=new Thickness(16,12,14,12),Margin=new Thickness(0,0,0,12)});
 }
 void Choices(string[] names,int index,Action<int> set,bool samples=false){
  var row=new WrapPanel{Margin=new Thickness(0,0,0,12)};
  for(int i=0;i<names.Length;i++){
   int n=i;var button=Btn((i==index?"✓   ":"")+names[i],delegate{set(n);SaveState();Go(page);});
   if(samples){
    var swatch=new StackPanel{Orientation=Orientation.Horizontal};
    for(int j=0;j<(i==2?2:1);j++){
     bool white=i==1||j==1;
     var sample=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
     for(int k=0;k<3;k++)sample.Children.Add(new Border{Height=3,CornerRadius=new CornerRadius(2),Margin=new Thickness(4,1,4,1),Background=k==0?B("#8CA9FF"):(white?B("#BCC9EB"):B("#56668C"))});
     swatch.Children.Add(new Border{Child=sample,Width=i==2?22:44,Height=28,CornerRadius=new CornerRadius(3),Background=white?Brushes.White:B("#101627")});
    }
    swatch.Children.Add(new TextBlock{Text=(string)button.Content,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0)});button.Content=swatch;button.Height=58;
   }
   if(i==index){button.Background=B("#8CA9FF");button.Foreground=B("#071228");button.FontWeight=FontWeights.SemiBold;}
   button.Margin=new Thickness(0,0,8,5);if(!samples)button.Height=44;row.Children.Add(button);
  }
  body.Children.Add(row);
 }
 void Appearance(){
  Heading("Tema da central");
  Choices(new[]{"Escuro","Claro","Sistema"},appearance,n=>{appearance=n;Skin();},true);
 }
 string StartupLink {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Barvy.lnk");}}
 void Startup(){
  if(File.Exists(StartupLink))File.Delete(StartupLink);
  else{
   dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic link=shell.CreateShortcut(StartupLink);
   link.TargetPath=Assembly.GetExecutingAssembly().Location;
   link.WorkingDirectory=Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
   link.Arguments="--minimized";link.Save();
  }
  Go(6);
 }
 void General(){
  Appearance();
  Heading("Inicializar");
  SettingRow("Inicializar com o Windows",File.Exists(StartupLink)?"Desativar":"Ativar",Startup);
  Heading("Ao clicar no item da bandeja");
  Choices(new[]{"Abrir central","Abrir Estúdio","Abrir temas"},trayAction,n=>trayAction=n);
  Explain("Clique com o botão direito no ícone da bandeja para abrir a central ou sair do Barvy.");
  SettingRow("Continuar em segundo plano ao fechar no X",closeToTray?"Desativar":"Ativar",delegate{trayKeep.Checked=!trayKeep.Checked;Go(6);});
 }
 void TrayClick(){
  if(trayAction==1){OpenStudio();return;}
  Wake();if(trayAction==2)Go(0);
 }
 [Serializable] sealed class ReleaseInfo {public string tag_name="";}
 void CheckUpdates(bool automatic){
  if(checking||testing)return;
  checking=true;updateNote="Consultando o GitHub…";if(page==7)Go(7);
  {
   var client=new WebClient();
   client.Headers[HttpRequestHeader.UserAgent]="Barvy/1.0.0";
   client.DownloadDataCompleted+=(sender,e)=>{
    client.Dispose();checking=false;if(closing)return;
    try{
     if(e.Cancelled||e.Error!=null)throw new IOException();
     var release=(ReleaseInfo)new DataContractJsonSerializer(typeof(ReleaseInfo)).ReadObject(new MemoryStream(e.Result));
     var version=new Version(release.tag_name.TrimStart('v','V'));
     bool newer=version>Assembly.GetExecutingAssembly().GetName().Version;
     updateNote=newer?"Versão "+version+" disponível no GitHub.":"Você já usa uma versão igual ou mais recente.";
     if(automatic&&newer&&tray!=null)tray.ShowBalloonTip(6000,"Barvy",updateNote,System.Windows.Forms.ToolTipIcon.Info);
    }catch{updateNote="Não foi possível consultar uma versão estável. Confira as publicações no GitHub.";}
    lastCheck=DateTime.UtcNow.Ticks;SaveState();if(page==7)Go(7);
   };
   client.DownloadDataAsync(new Uri("https://api.github.com/repos/dev-davidandrade/barvy/releases/latest"));
  }
 }
 void Updates(){
  Heading("Versão instalada");
  SettingRow("Barvy "+Assembly.GetExecutingAssembly().GetName().Version.ToString(3),checking?"Consultando…":"Verificar agora",()=>CheckUpdates(false));
  Explain(updateNote??"A verificação consulta as versões estáveis no GitHub. Você decide quando baixar e instalar.");
  SettingRow("Publicações oficiais","Abrir GitHub",()=>System.Diagnostics.Process.Start(Releases));
  Heading("Atualizações automáticas");
  SettingRow("Verificar a cada 30 dias ao abrir",monthly?"Desativar":"Ativar",delegate{monthly=!monthly;SaveState();Go(7);});
 }
 string BackupFile {get{return profile+".backup";}}
 void Backup(){
  CommitChange();WriteProfile(true);var temp=BackupFile+".tmp";File.Copy(profile,temp,true);
  if(File.Exists(BackupFile))File.Replace(temp,BackupFile,null);else File.Move(temp,BackupFile);
  Go(8);Status("Cópia local criada.");
 }
 void RestoreCopy(){
  var saved=XElement.Load(BackupFile);
  if(saved.Name!="barvy"||saved.Element("style")==null)throw new InvalidDataException("Cópia de perfil inválida.");
  if(MessageBox.Show(win,"Restaurar o perfil salvo? O Barvy será reiniciado. Os projetos .barvy serão mantidos.","Recuperação",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
  if(studio!=null){studio.Close();if(studio!=null)return;}
  CommitChange();WriteProfile(true);saveChanges.Stop();
  string tmp=profile+".recover";saved.Save(tmp);File.Replace(tmp,profile,profile+".anterior");
  restarting=true;win.Close();
 }
 bool restarting;
 void Recovery(){
  Heading("Cópia local");
  Explain("Guarde os temas selecionados, os ajustes por monitor e as preferências. A cópia substitui a anterior e mantém referências às imagens. Guarde os arquivos originais e os projetos .barvy separadamente.");
  SettingRow("Perfil atual","Criar cópia",Backup);
  if(File.Exists(BackupFile))SettingRow("Cópia de "+File.GetLastWriteTime(BackupFile).ToString("g"),"Restaurar cópia",RestoreCopy);
  Heading("Barra de tarefas");
  SettingRow("Remover o tema e restaurar as dimensões do Windows","Restaurar barra",Restore);
 }
}
