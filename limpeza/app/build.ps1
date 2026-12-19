# Windows PowerShell 5.1 e PowerShell 7. Compila com o C# 5 do .NET Framework.
# .\build.ps1         gera o instalador do site em public\limpeza.
# .\build.ps1 -Teste  gera %TEMP%\LimpezaWindows-teste.exe sem exigir elevacao.
param([switch]$Teste)

$ErrorActionPreference = 'Stop'
$raiz = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$icone = Join-Path $PSScriptRoot 'app.ico'
$fonte = Join-Path $PSScriptRoot 'LimpezaWindows.cs'

# O programa, as propriedades do arquivo e o manifesto usam a mesma versao do catalogo.
$versao = (Get-Content -LiteralPath (Join-Path $raiz 'config\versions.json') -Raw -Encoding UTF8 | ConvertFrom-Json).limpeza
if ($versao -notmatch '^\d+\.\d+\.\d+$') { throw "Versao invalida: $versao" }

if ($Teste) {
    $nivel = 'asInvoker'
    $saida = Join-Path $env:TEMP 'LimpezaWindows-teste.exe'
} else {
    $nivel = 'requireAdministrator'
    $saida = Join-Path $raiz 'public\limpeza\LimpezaWindows-Setup.exe'
    New-Item -ItemType Directory -Force -Path (Split-Path $saida) | Out-Null
}

# Cada compilacao tem arquivos auxiliares proprios, inclusive em execucoes simultaneas.
$base = Join-Path $env:TEMP ([IO.Path]::GetRandomFileName())
$manifesto = "$base.manifest"
$atributos = "$base.cs"
try {
    $modelo = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'app.manifest') -Raw -Encoding UTF8
    $modelo.Replace('LEVEL_PLACEHOLDER', $nivel).Replace('VERSION_PLACEHOLDER', "$versao.0") |
        Set-Content -LiteralPath $manifesto -Encoding UTF8
    @"
using System.Reflection;
[assembly: AssemblyVersion("$versao.0")]
[assembly: AssemblyFileVersion("$versao.0")]
"@ | Set-Content -LiteralPath $atributos -Encoding UTF8

    & $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
        "/out:$saida" "/win32icon:$icone" "/win32manifest:$manifesto" `
        /r:System.Management.dll $atributos $fonte
    if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao (codigo $LASTEXITCODE)." }
} finally {
    Remove-Item -LiteralPath $manifesto, $atributos -ErrorAction SilentlyContinue
}

Write-Host "Compilado: $saida"
if (-not $Teste) {
    Write-Host "Versao $versao | $((Get-Item -LiteralPath $saida).Length / 1KB) KB | SHA-256 $((Get-FileHash -LiteralPath $saida -Algorithm SHA256).Hash)"
}
