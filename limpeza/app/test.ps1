# Compila os testes com a mesma fonte do programa e usa somente uma pasta descartavel.
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$area = Join-Path ([IO.Path]::GetTempPath()) ("LimpezaWindows-" + [guid]::NewGuid())
$exe = Join-Path $area 'Testes.exe'
$link = Join-Path $area 'alvo\link'
$vizinha = Join-Path $area 'vizinha'

New-Item -ItemType Directory -Path $area | Out-Null
try {
    & $csc /nologo /target:exe /platform:x64 /codepage:65001 /warnaserror+ /r:System.Management.dll `
        /main:EngNata.LimpezaWindows.Testes "/out:$exe" `
        (Join-Path $PSScriptRoot 'LimpezaWindows.cs') (Join-Path $PSScriptRoot 'Testes.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes.' }

    New-Item -ItemType Directory -Path (Join-Path $area 'alvo'), $vizinha | Out-Null
    New-Item -ItemType Junction -Path $link -Target $vizinha | Out-Null
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'Falha nos testes.' }
} finally {
    # Desfaz a juncao antes de remover a pasta criada exclusivamente para este teste.
    $criada = Get-Item -LiteralPath $area
    if ($criada.FullName -ne [IO.Path]::GetFullPath($area) -or $criada.LinkType) {
        throw "Pasta de teste inesperada: $area"
    }
    if ([IO.Directory]::Exists($link)) { [IO.Directory]::Delete($link) }
    Remove-Item -LiteralPath $area -Recurse -Force
}
