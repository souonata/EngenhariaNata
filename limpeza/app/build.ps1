# Compila o Limpeza Windows (engnata.eu) com o compilador C# que ja vem no Windows (.NET Framework 4.x).
#   .\build.ps1          -> gera ..\..\public\limpeza\LimpezaWindows-Setup.exe (o arquivo que o site oferece para download)
#   .\build.ps1 -Teste   -> gera %TEMP%\LimpezaWindows-teste.exe (sem elevacao, so para conferir a interface)
# Sem acentos de proposito: o Windows PowerShell 5.1 le .ps1 sem BOM como ANSI.
#
# PARA QUEM NUNCA PROGRAMOU
# O arquivo LimpezaWindows.cs e um texto que gente consegue ler, mas o computador nao
# consegue executar. "Compilar" e traduzir esse texto para um programa de verdade (.exe).
# Quem traduz e o "compilador" (csc.exe), que ja vem instalado em todo Windows.
# Este script so prepara os ingredientes e chama o compilador. As linhas que comecam
# com "#" sao comentarios; as palavras que comecam com "$" sao "variaveis", isto e,
# nomes que guardam um valor para usar mais adiante.

# -Teste e uma opcao que se pode acrescentar ao chamar o script.
param([switch]$Teste)

# Se qualquer passo der erro, para tudo em vez de seguir adiante com algo quebrado.
$ErrorActionPreference = 'Stop'

# $aqui = a pasta onde este script esta. $csc = o endereco do compilador. $ico = o icone do programa.
$aqui = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$ico = Join-Path $aqui 'app.ico'
if (-not (Test-Path $ico)) { throw "Icone nao encontrado: $ico" }

# O programa de verdade exige permissao de administrador para abrir (requireAdministrator),
# porque precisa limpar pastas do sistema. A versao de teste abre sem pedir (asInvoker).
$nivel = if ($Teste) { 'asInvoker' } else { 'requireAdministrator' }

# Onde gravar o .exe pronto: na pasta temporaria (teste) ou na pasta public\limpeza do site.
$saida = if ($Teste) { Join-Path $env:TEMP 'LimpezaWindows-teste.exe' }
         else { Join-Path (Resolve-Path (Join-Path $aqui '..\..')) 'public\limpeza\LimpezaWindows-Setup.exe' }
New-Item -ItemType Directory -Force -Path (Split-Path $saida) | Out-Null

# O "manifesto" e uma ficha embutida no .exe que diz ao Windows, entre outras coisas, se o
# programa precisa de administrador. O modelo (app.manifest) tem a palavra LEVEL_PLACEHOLDER
# no lugar do nivel; aqui ela e trocada pelo nivel escolhido acima, numa copia temporaria.
$manifesto = Join-Path $env:TEMP "limpezawindows-$nivel.manifest"
(Get-Content (Join-Path $aqui 'app.manifest') -Raw).Replace('LEVEL_PLACEHOLDER', $nivel) | Set-Content $manifesto -Encoding UTF8

# A chamada ao compilador. Cada item e uma instrucao para ele:
#   /target:winexe    gerar um programa de janelas (sem a tela preta de console)
#   /platform:x64     para Windows de 64 bits
#   /optimize+        deixar o programa mais enxuto e rapido
#   /codepage:65001   ler o codigo como UTF-8, para os acentos sairem certos
#   /out              onde gravar o .exe      /win32icon   o icone      /win32manifest   a ficha acima
#   /r:...            as "caixas de ferramentas" do Windows que o codigo usa (janelas, desenho, discos...)
# O acento grave (`) no fim da linha so quer dizer "o comando continua na linha de baixo".
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
    "/out:$saida" "/win32icon:$ico" "/win32manifest:$manifesto" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:Microsoft.CSharp.dll `
    (Join-Path $aqui 'LimpezaWindows.cs')

# O compilador devolve 0 quando deu certo. Qualquer outro numero e erro.
if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao (codigo $LASTEXITCODE)." }
Remove-Item $manifesto -ErrorAction SilentlyContinue
Write-Host "Compilado: $saida"
