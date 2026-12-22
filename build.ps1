param([switch]$StageOnly)
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$net="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$argsBase=@('/nologo','/optimize+','/codepage:65001',"/lib:$net\WPF",'/r:System.Xml.Linq.dll,UIAutomationClient.dll,UIAutomationTypes.dll,PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll')
New-Item -ItemType Directory -Force obj | Out-Null
& "$net\csc.exe" @argsBase /out:obj\Marca.exe Marca.cs
if($LASTEXITCODE){throw 'Marca'}
& .\obj\Marca.exe
if($LASTEXITCODE){throw 'Ícone'}
& "$net\csc.exe" /nologo /optimize+ /r:System.Drawing.dll /out:obj\Panorama.exe Artes\Panorama.cs
if($LASTEXITCODE){throw 'Compilador de panoramas'}
& ./obj/Panorama.exe
if($LASTEXITCODE){throw 'Panoramas'}
foreach($art in 'space','tide','sakura','night','fire','koi','raijin','kyoto','hanabi','abismo','eclipse','nebula','vapor','carbon','obsidiana','ronin','origami'){$argsBase+="/resource:obj/art-$art.png,$art.png"}
& ./Fonts/Embed.ps1 "obj/Barvy.g.resources"
& "$net\csc.exe" @argsBase /target:winexe "/resource:obj/Barvy.g.resources,Barvy.g.resources" /platform:x64 /win32icon:Barvy.ico /resource:Central.xaml,Central.xaml /out:obj\Barvy.exe Barvy.cs AppIcons.cs Escala.cs Estado.cs Monitores.cs Faixa.cs Dimensoes.cs Texturas.cs Temas.cs Barra.cs Arraste.cs Indicadores.cs Janelas.cs Icones.cs Composicao.cs Contraste.cs Testes.cs
if($LASTEXITCODE){throw 'Compilação'}
if(!$StageOnly){Copy-Item obj\Barvy.exe . -Force}
