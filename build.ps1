param([switch]$StageOnly)
$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
$net="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$argsBase=@('/nologo','/optimize+','/codepage:65001',"/lib:$net\WPF",'/r:System.Xml.Linq.dll,UIAutomationClient.dll,UIAutomationTypes.dll,PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll')
New-Item -ItemType Directory -Force obj | Out-Null
# Pin the official x64 component. Never run the downloaded application.
$glass = Join-Path $PSScriptRoot 'obj\Glass2026.4'
New-Item -ItemType Directory -Force $glass | Out-Null
$dll = Join-Path $glass 'ExplorerTAP.dll'
$expected = 'EE4051D9E1805DC9B940CAA77816423F9CBA31A9F9B5EA51DB840405D365D19C'
if (!(Test-Path $dll)) {
    $zip = Join-Path $PSScriptRoot 'obj\TranslucentTB-portable-x64-2026.4.zip'
    if (!(Test-Path $zip)) {
        Invoke-WebRequest -UseBasicParsing 'https://github.com/TranslucentTB/TranslucentTB/releases/download/2026.4/TranslucentTB-portable-x64.zip' -OutFile $zip
    }
    if ((Get-FileHash $zip).Hash -ne '7c0007cc1a1a1f6a3124fee3551fc3653a301d3162aeba78ed9ecf4cdd16aea3') {
        throw "Arquivo inválido. Verifique $zip antes de compilar."
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry('ExplorerTAP.dll'), $dll)
    } finally { $archive.Dispose() }
}
if ((Get-FileHash $dll).Hash -ne $expected) { throw "ExplorerTAP.dll inválida em $glass" }
if (!$StageOnly) {
    $target = Join-Path $PSScriptRoot 'Glass2026.4'
    New-Item -ItemType Directory -Force $target | Out-Null
    $installed = Join-Path $target 'ExplorerTAP.dll'
    if (!(Test-Path $installed) -or (Get-FileHash $installed).Hash -ne $expected) {
        Copy-Item $dll $installed -Force
    }
}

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
& "$net\csc.exe" @argsBase /target:winexe "/resource:obj/Barvy.g.resources,Barvy.g.resources" /platform:x64 /win32icon:Barvy.ico /resource:Central.xaml,Central.xaml /out:obj\Barvy.exe Barvy.cs TaskbarGlass.cs AppIcons.cs Escala.cs Estado.cs Monitores.cs Faixa.cs Dimensoes.cs Texturas.cs Temas.cs Barra.cs Arraste.cs Indicadores.cs Janelas.cs Icones.cs Composicao.cs Contraste.cs Testes.cs
if($LASTEXITCODE){throw 'Compilação'}
if(!$StageOnly){Copy-Item obj\Barvy.exe . -Force}
