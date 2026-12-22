# Barvy · Código-fonte

O Barvy personaliza a barra de tarefas do Windows 11 x64 com 21 temas, imagens locais, efeitos e ajustes por monitor. [Downloads e prévias](https://github.com/dev-davidandrade/barvy).

**Protótipo 0.8.16.** O programa desenha a arte atrás dos botões nativos. Se a barra estiver opaca, ela pode cobrir a imagem. A integração atual reconhece o TranslucentTB em execução e solicita uma atualização após mudanças de monitor. O Barvy ainda não oferece transparência nativa independente. O pacote não inclui o TranslucentTB.

## Compilar no Windows

Use o PowerShell na raiz do projeto em Windows 11 x64 com .NET Framework 4.8 e WPF. Execute `.\build.ps1 -StageOnly` para gerar `obj\Barvy.exe`. Sem esse parâmetro, o script também copia o executável para a raiz do projeto. A compilação gera o ícone e monta os panoramas usando as artes em Artes. Para gerar o instalador, compile Barvy.iss com o Inno Setup 6 após gerar o executável.

Para o ensaio automatizado execute `.\obj\Barvy.exe --test` a partir da raiz em uma sessão gráfica de teste. O ensaio cria janelas e pode alterar temporariamente a área útil da tela. Consulte `obj\test.txt` ou `obj\error.txt`.

## Uso

Selecione a tela, escolha o tema e clique em Aplicar na miniatura. Aplicar a todos sincroniza as telas conectadas. Seguir geral remove a escolha individual. Para encerrar, use o menu da bandeja. Fechar a central pelo X pode manter o aplicativo ativo. Os perfis ficam em %LOCALAPPDATA%\Barvy. A importação referencia o arquivo original.

## Licença

© 2026 David Daniel. Código, moldes e artes incluídos neste repositório são oferecidos sob a [GNU GPL versão 3](LICENSE.txt) (GPL-3.0-only), na extensão dos direitos disponíveis, sem garantia. Poppins conserva a [SIL OFL 1.1](Fonts/OFL.txt). Imagens importadas pelos usuários mantêm suas próprias licenças. [Código e instruções de compilação](https://github.com/dev-davidandrade/barvy-source).
