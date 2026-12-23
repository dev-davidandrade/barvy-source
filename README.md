# Barvy · Código-fonte

O Barvy personaliza a barra de tarefas do Windows 11 x64 com Aurora, Horizonte e Kyoto, imagens locais, efeitos e ajustes por monitor. [Downloads e prévias](https://github.com/dev-davidandrade/barvy).

**Versão 1.0.0.** O Barvy desenha a arte atrás dos botões nativos e usa o componente ExplorerTAP do TranslucentTB para tornar transparente o fundo da barra XAML do Windows 11. Feche o aplicativo TranslucentTB antes de testar. Se ele já estiver em execução, a central indica transparência externa.

[Guia de criação de temas no Estúdio](Guia.md) · Também disponível em Arquivo no Estúdio.

## Temas e atualização

Aurora é o padrão na primeira abertura. Os temas incluídos são carregados sob demanda ao iniciar minimizado. A central carrega a coleção ao abrir. Perfis que usavam um tema retirado passam a usar Aurora, preservando os ajustes por monitor. Os perfis desativados continuam desativados. As imagens importadas continuam vinculadas aos arquivos originais.

## Transparência integrada

Ao aplicar um tema, o Barvy solicita o fundo transparente e oculta o contorno da barra. O Explorer continua desenhando os botões, a bandeja e o relógio. Restaurar ou sair pelo menu da bandeja devolve o fundo ao Windows. Fechar só a central pode manter o efeito. O módulo permanece carregado pelo Explorer até o término da sessão desse processo, mesmo depois de restaurar o fundo.

A integração é experimental e depende da versão do Explorer. Com alto contraste ativo, o Barvy suspende a personalização. Em caso de falha, confira o código na central e use Restaurar. Não é necessário instalar o TranslucentTB.

## Compilar no Windows

Use o PowerShell na raiz do projeto em Windows 11 x64 com .NET Framework 4.8 e WPF. Execute `.\build.ps1 -StageOnly` para gerar `obj\Barvy.exe`. Sem esse parâmetro, o script também copia o executável para a raiz do projeto. A compilação gera o ícone e monta o panorama Kyoto a partir de Artes/kyoto.png. Para gerar o instalador, compile Barvy.iss com o Inno Setup 6 após gerar o executável.

A primeira compilação baixa o [ZIP portátil x64 oficial 2026.4](https://github.com/TranslucentTB/TranslucentTB/releases/tag/2026.4), confere o SHA-256 e extrai somente ExplorerTAP.dll. Para compilar offline, coloque o ZIP em `obj\TranslucentTB-portable-x64-2026.4.zip` antes de executar o script. Ao copiar o executável, mantenha a pasta `Glass2026.4` ao lado dele. O instalador já faz isso.

Para o ensaio automatizado execute `.\obj\Barvy.exe --test` a partir da raiz em uma sessão gráfica de teste. O ensaio cria janelas e pode alterar temporariamente a área útil da tela. Consulte `obj\test.txt` ou `obj\error.txt`.

## Uso

Selecione a tela, escolha o tema e clique em Aplicar na miniatura. Aplicar a todos sincroniza as telas conectadas. Seguir geral remove a escolha individual. Para encerrar, use o menu da bandeja. Fechar a central pelo X pode manter o aplicativo ativo. Os perfis ficam em %LOCALAPPDATA%\Barvy. A importação referencia o arquivo original.

## Licença

© 2026 David Daniel. Código, moldes e artes incluídos neste repositório são oferecidos sob a [GNU GPL versão 3](LICENSE.txt) (GPL-3.0-only), na extensão dos direitos disponíveis, sem garantia. Poppins conserva a [SIL OFL 1.1](Fonts/OFL.txt). Imagens importadas pelos usuários mantêm suas próprias licenças. [Código e instruções de compilação](https://github.com/dev-davidandrade/barvy-source).


### Componente de terceiros

ExplorerTAP.dll x64 sem modificações, versão 2026.4, © colaboradores do TranslucentTB, [GPLv3](LICENSE.txt). A interface COM em TaskbarGlass.cs segue o contrato [ITaskbarAppearanceService.idl](https://github.com/TranslucentTB/TranslucentTB/blob/2026.4/ExplorerTAP/ITaskbarAppearanceService.idl). Consulte o [código-fonte da versão utilizada e instruções de compilação](https://github.com/TranslucentTB/TranslucentTB/tree/2026.4) e o [arquivo de fontes](https://github.com/TranslucentTB/TranslucentTB/archive/refs/tags/2026.4.zip).
