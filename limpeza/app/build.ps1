# Windows PowerShell 5.1 e PowerShell 7. Compila com o C# 5 do .NET Framework.
# .\build.ps1         gera o instalador do site em public\limpeza.
# .\build.ps1 -Teste  gera %TEMP%\LimpezaWindows-teste.exe sem exigir elevacao.
#
# Sem acentos de proposito: o Windows PowerShell 5.1 le um .ps1 sem BOM como ANSI.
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

# Os enderecos de que o script precisa ($PSScriptRoot e a pasta onde este script esta):
#   $raiz   a pasta principal do site, duas pastas acima desta
#   $csc    o compilador      $icone  o icone do programa      $fonte  o codigo a compilar
$raiz = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icone = Join-Path $PSScriptRoot 'app.ico'
$fonte = Join-Path $PSScriptRoot 'LimpezaWindows.cs'

# O programa, as propriedades do arquivo e o manifesto usam a mesma versao do catalogo.
# A versao e lida de config\versions.json (a mesma lista que o site usa) e precisa ter
# o formato numero.numero.numero, como 3.1.2. Qualquer outra coisa interrompe o script.
$versao = (Get-Content -LiteralPath (Join-Path $raiz 'config\versions.json') -Raw -Encoding UTF8 | ConvertFrom-Json).limpeza
if ($versao -notmatch '^\d+\.\d+\.\d+$') { throw "Versao invalida: $versao" }

# O programa de verdade exige permissao de administrador para abrir (requireAdministrator),
# porque precisa limpar pastas do sistema. Ele fica em public\limpeza, de onde o site o
# oferece para download. A versao de teste abre sem pedir permissao (asInvoker) e fica na
# pasta temporaria do Windows.
if ($Teste) {
    $nivel = 'asInvoker'
    $saida = Join-Path $env:TEMP 'LimpezaWindows-teste.exe'
} else {
    $nivel = 'requireAdministrator'
    $saida = Join-Path $raiz 'public\limpeza\LimpezaWindows-Setup.exe'
    New-Item -ItemType Directory -Force -Path (Split-Path $saida) | Out-Null
}

# Cada compilacao tem arquivos auxiliares proprios, inclusive em execucoes simultaneas.
# GetRandomFileName inventa um nome ao acaso, para duas compilacoes ao mesmo tempo nao
# usarem o mesmo arquivo. "try ... finally" quer dizer: tente fazer isto e, dando certo ou
# errado, no fim execute o bloco "finally", que apaga os dois arquivos auxiliares.
$base = Join-Path $env:TEMP ([IO.Path]::GetRandomFileName())
$manifesto = "$base.manifest"
$atributos = "$base.cs"
try {
    # O "manifesto" e uma ficha embutida no .exe que diz ao Windows, entre outras coisas, se o
    # programa precisa de administrador. O modelo (app.manifest) tem duas lacunas no lugar dos
    # valores: LEVEL_PLACEHOLDER (o nivel de permissao) e VERSION_PLACEHOLDER (a versao).
    # Aqui elas sao trocadas pelos valores reais, numa copia temporaria.
    $modelo = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'app.manifest') -Raw -Encoding UTF8
    $modelo.Replace('LEVEL_PLACEHOLDER', $nivel).Replace('VERSION_PLACEHOLDER', "$versao.0") |
        Set-Content -LiteralPath $manifesto -Encoding UTF8

    # Um arquivo .cs minusculo, criado na hora, que carimba a versao no .exe (e o que aparece
    # em Propriedades > Detalhes). O texto entre @" e "@ e gravado tal como esta, com $versao
    # trocada pelo numero. O ".0" completa o quarto numero que o Windows exige.
    @"
using System.Reflection;
[assembly: AssemblyVersion("$versao.0")]
[assembly: AssemblyFileVersion("$versao.0")]
"@ | Set-Content -LiteralPath $atributos -Encoding UTF8

    # A chamada ao compilador. Cada item e uma instrucao para ele:
    #   /nologo           nao mostrar o cabecalho do compilador
    #   /target:winexe    gerar um programa de janelas (sem a tela preta de console)
    #   /platform:x64     para Windows de 64 bits
    #   /optimize+        deixar o programa mais enxuto e rapido
    #   /codepage:65001   ler o codigo como UTF-8, para os acentos sairem certos
    #   /out              onde gravar o .exe      /win32icon   o icone      /win32manifest   a ficha acima
    #   /r:...            uma "caixa de ferramentas" extra do Windows (a que consulta os discos)
    # No fim vem os dois arquivos a compilar. O acento grave (`) no fim da linha so quer
    # dizer "o comando continua na linha de baixo".
    & $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
        "/out:$saida" "/win32icon:$icone" "/win32manifest:$manifesto" `
        /r:System.Management.dll $atributos $fonte
    # O compilador devolve 0 quando deu certo. Qualquer outro numero e erro.
    if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao (codigo $LASTEXITCODE)." }
} finally {
    Remove-Item -LiteralPath $manifesto, $atributos -ErrorAction SilentlyContinue
}

# Mostra onde o .exe ficou. Para o instalador do site, mostra tambem a versao, o tamanho
# em KB e o SHA-256: uma "impressao digital" do arquivo, que muda se um unico byte mudar.
# Sao os valores que precisam ser copiados para a pagina (limpeza.html) e para os textos
# (src\i18n\limpeza.json); o teste instalador.test.js confere se batem.
Write-Host "Compilado: $saida"
if (-not $Teste) {
    Write-Host "Versao $versao | $((Get-Item -LiteralPath $saida).Length / 1KB) KB | SHA-256 $((Get-FileHash -LiteralPath $saida -Algorithm SHA256).Hash)"
}
