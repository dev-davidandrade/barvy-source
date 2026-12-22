#define Version GetFileVersion("obj\Barvy.exe")
#define Release Copy(Version, 1, RPos(".", Version)-1)
[Setup]
AppId=DavidDaniel.Barvy
AppName=Barvy
AppVersion={#Release}
AppPublisher=David Daniel
VersionInfoVersion={#Version}
VersionInfoDescription=Instalador do Barvy
DefaultDirName={localappdata}\Programs\Barvy
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
MinVersion=10.0.22000
OutputDir=.
OutputBaseFilename=Barvy-{#Release}-Setup
SetupIconFile=Barvy.ico
UninstallDisplayIcon={app}\Barvy.exe
WizardStyle=modern
DisableProgramGroupPage=yes
DisableDirPage=auto
Compression=lzma2
SolidCompression=yes
CloseApplications=yes
RestartApplications=no
ChangesAssociations=no

[Languages]
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; Flags: unchecked
Name: "startup"; Description: "Iniciar o Barvy minimizado ao entrar no Windows"; Flags: unchecked

[Files]
Source: "obj\Glass2026.4\ExplorerTAP.dll"; DestDir: "{app}\Glass2026.4"; Flags: onlyifdoesntexist uninsrestartdelete
Source: "LICENSE.txt"; DestDir: "{app}"
Source: "obj\Barvy.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.md"; DestDir: "{app}"
Source: "Fonts\OFL.txt"; DestDir: "{app}"
Source: "Moldes\Aurora.png"; DestDir: "{app}\Moldes"
Source: "Moldes\Horizonte.png"; DestDir: "{app}\Moldes"

[Icons]
Name: "{userprograms}\Barvy"; Filename: "{app}\Barvy.exe"; WorkingDir: "{app}"
Name: "{userdesktop}\Barvy"; Filename: "{app}\Barvy.exe"; WorkingDir: "{app}"; Tasks: desktopicon
Name: "{userstartup}\Barvy"; Filename: "{app}\Barvy.exe"; Parameters: "--minimized"; WorkingDir: "{app}"; Tasks: startup

[Run]
Filename: "{app}\Barvy.exe"; Description: "Abrir o Barvy"; Flags: nowait postinstall skipifsilent
