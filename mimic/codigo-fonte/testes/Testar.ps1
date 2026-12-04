# Compila e roda os testes contra um mimic.exe (numa pasta temporária, sem mexer nos seus dados).
# Uso: powershell -ExecutionPolicy Bypass -File codigo-fonte\testes\Testar.ps1 [-Exe caminho\mimic.exe]
param([string]$Exe = '')
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (-not $Exe) { $Exe = Join-Path $root 'mimic.exe' }
$tmp = Join-Path $env:TEMP 'mimic-testes'
New-Item -ItemType Directory -Force $tmp | Out-Null
Copy-Item $Exe (Join-Path $tmp 'mimic.exe') -Force
Copy-Item (Join-Path $root 'Microsoft.Web.WebView2.*.dll') $tmp -Force
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /platform:x64 "/out:$tmp\Testes.exe" "/r:$tmp\mimic.exe" /r:System.Web.Extensions.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  /r:System.Core.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  (Join-Path $PSScriptRoot 'Testes.cs') (Join-Path $PSScriptRoot 'TestesNuvem.cs')
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar os testes.' }
& "$tmp\Testes.exe"
exit $LASTEXITCODE
