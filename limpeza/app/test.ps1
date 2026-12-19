# Compila os testes com a mesma fonte do programa e usa somente uma pasta descartavel.
#
# PARA QUEM NUNCA PROGRAMOU
# Um "teste" e um programinha que usa o programa de verdade e confere se o resultado e o
# esperado. Aqui o codigo do Limpeza Windows (LimpezaWindows.cs) e compilado junto com as
# conferencias (Testes.cs) num executavel separado, que cria arquivos de mentira numa
# pasta descartavel, manda limpar e verifica o que sobrou. Nada do computador e limpo de
# verdade e nenhuma tarefa e agendada.
# Sem acentos de proposito: o Windows PowerShell 5.1 le um .ps1 sem BOM como ANSI.

# Se qualquer passo der erro, para tudo.
$ErrorActionPreference = 'Stop'

# $csc      o compilador de C#, que ja vem com o Windows
# $area     a pasta descartavel; o "guid" e um codigo unico, para o nome nunca se repetir
# $exe      o executavel de testes, gravado dentro dela
# $link     uma "juncao": uma pasta que, na verdade, leva a outra pasta
# $vizinha  a pasta para onde a juncao leva, e que a limpeza NAO pode tocar
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$area = Join-Path ([IO.Path]::GetTempPath()) ("LimpezaWindows-" + [guid]::NewGuid())
$exe = Join-Path $area 'Testes.exe'
$link = Join-Path $area 'alvo\link'
$vizinha = Join-Path $area 'vizinha'

New-Item -ItemType Directory -Path $area | Out-Null
try {
    # Compila os dois arquivos juntos. Diferencas em relacao ao build.ps1:
    #   /target:exe       programa de console (mostra texto, sem janela)
    #   /warnaserror+     qualquer aviso do compilador conta como erro
    #   /main:...         o ponto de partida e o "Main" dos testes, nao o do programa
    & $csc /nologo /target:exe /platform:x64 /codepage:65001 /warnaserror+ /r:System.Management.dll `
        /main:EngNata.LimpezaWindows.Testes "/out:$exe" `
        (Join-Path $PSScriptRoot 'LimpezaWindows.cs') (Join-Path $PSScriptRoot 'Testes.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes.' }

    # Prepara a armadilha do teste "Limites": se a limpeza atravessasse a juncao alvo\link,
    # apagaria arquivos da pasta vizinha, fora do lugar combinado. O teste confere que nao.
    New-Item -ItemType Directory -Path (Join-Path $area 'alvo'), $vizinha | Out-Null
    New-Item -ItemType Junction -Path $link -Target $vizinha | Out-Null
    # Roda os testes. Eles devolvem 0 se tudo passou e 1 se alguma conferencia falhou.
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes.' }
} finally {
    # Desfaz a juncao antes de remover a pasta criada exclusivamente para este teste.
    # Antes de apagar, confere que $area e mesmo a pasta criada acima, e nao uma juncao: um
    # "apagar tudo" na pasta errada seria justamente o acidente que este programa evita.
    # A juncao e removida primeiro e sozinha, para o apagar-tudo nao seguir por ela ate a vizinha.
    $criada = Get-Item -LiteralPath $area
    if ($criada.FullName -ne [IO.Path]::GetFullPath($area) -or $criada.LinkType) {
        throw "Pasta de teste inesperada: $area"
    }
    if ([IO.Directory]::Exists($link)) { [IO.Directory]::Delete($link) }
    Remove-Item -LiteralPath $area -Recurse -Force
}
