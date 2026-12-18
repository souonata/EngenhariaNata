# Compila o Limpeza Windows (engnata.eu) com o compilador C# que ja vem no Windows (.NET Framework 4.x).
#   .\build.ps1          -> gera ..\..\public\limpeza\LimpezaWindows-Setup.exe (o arquivo que o site oferece para download)
#   .\build.ps1 -Teste   -> gera %TEMP%\LimpezaWindows-teste.exe (sem elevacao, so para conferir a interface)
# Sem acentos de proposito: o Windows PowerShell 5.1 le .ps1 sem BOM como ANSI.
param([switch]$Teste)

$ErrorActionPreference = 'Stop'
$aqui = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$ico = Join-Path $aqui 'app.ico'
if (-not (Test-Path $ico)) { throw "Icone nao encontrado: $ico" }

$nivel = if ($Teste) { 'asInvoker' } else { 'requireAdministrator' }
$saida = if ($Teste) { Join-Path $env:TEMP 'LimpezaWindows-teste.exe' }
         else { Join-Path (Resolve-Path (Join-Path $aqui '..\..')) 'public\limpeza\LimpezaWindows-Setup.exe' }
New-Item -ItemType Directory -Force -Path (Split-Path $saida) | Out-Null

$manifesto = Join-Path $env:TEMP "limpezawindows-$nivel.manifest"
(Get-Content (Join-Path $aqui 'app.manifest') -Raw).Replace('LEVEL_PLACEHOLDER', $nivel) | Set-Content $manifesto -Encoding UTF8

& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 `
    "/out:$saida" "/win32icon:$ico" "/win32manifest:$manifesto" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:Microsoft.CSharp.dll `
    (Join-Path $aqui 'LimpezaWindows.cs')
if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao (codigo $LASTEXITCODE)." }
Remove-Item $manifesto -ErrorAction SilentlyContinue
Write-Host "Compilado: $saida"
