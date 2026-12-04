# Compila o mimic a partir desta pasta e coloca o mimic.exe na pasta de cima (ao lado da interface e das DLLs).
# Uso: powershell -ExecutionPolicy Bypass -File codigo-fonte\Compilar.ps1 [-Abrir]
#      powershell -ExecutionPolicy Bypass -File codigo-fonte\Compilar.ps1 -Saida C:\pasta   (só compila ali: não fecha nem troca o mimic.exe)
#      powershell -ExecutionPolicy Bypass -File codigo-fonte\Compilar.ps1 -Release -Saida C:\pasta   (versão dos jogadores: sem o modo de desenvolvedor)
# Sem -Release, compila a VERSÃO DE DESENVOLVEDOR (Loja com fichas infinitas, só para testar). Empacotar.ps1 sempre usa -Release.
param([switch]$Abrir, [string]$Saida = '', [switch]$Release)
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot; $app = Split-Path $src -Parent
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
# compila com o nome final (o nome do arquivo vira o nome do programa, que os testes usam)
$bdir = if ($Saida) { $Saida } else { Join-Path $env:TEMP 'mimic-build' }   # fora do projeto: nada fica repetido
New-Item -ItemType Directory -Force $bdir | Out-Null
$out = Join-Path $bdir 'mimic.exe'
$files = Get-ChildItem $src -Filter *.cs | ForEach-Object FullName
$icon = @(); $ico = Join-Path $app 'assets\icone.ico'; if (Test-Path $ico) { $icon = @("/win32icon:$ico") }   # ícone mimic (exe, janela, barra de tarefas e bandeja)
$defs = @(); if (-not $Release) { $defs = @('/define:DEV') }
& $csc /nologo /target:winexe /optimize+ /platform:x64 "/out:$out" @icon @defs `
  "/r:$app\Microsoft.Web.WebView2.Core.dll" "/r:$app\Microsoft.Web.WebView2.WinForms.dll" `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll `
  /r:System.Xml.dll /r:System.Security.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.VisualBasic.dll `
  "/r:$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF\UIAutomationClient.dll" "/r:$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF\UIAutomationTypes.dll" $files
if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar.' }
if ($Saida) { Write-Host "Compilado em: $out (o mimic.exe instalado não foi alterado)"; return }
# fecha o programa aberto (o nome novo e, se ainda existir, o antigo).
# Primeiro pede com "--sair" (fecha direito e tira o ícone da bandeja); matar o processo deixa ícones fantasmas repetidos.
if (Get-Process mimic, ArcadeHub -ErrorAction SilentlyContinue) {
  Start-Process $out -ArgumentList '--sair' -Wait
  for ($i = 0; $i -lt 20 -and (Get-Process mimic, ArcadeHub -ErrorAction SilentlyContinue | Where-Object { $_.Path -ne $out }); $i++) { Start-Sleep -Milliseconds 500 }
}
Get-Process mimic, ArcadeHub -ErrorAction SilentlyContinue | Where-Object { $_.Path -ne $out } | ForEach-Object { $_.CloseMainWindow() | Out-Null; Start-Sleep 1; if (-not $_.HasExited) { Stop-Process $_ -Force } }
Start-Sleep 1
Move-Item $out (Join-Path $app 'mimic.exe') -Force
Write-Host 'Compilado: mimic.exe'
if ($Abrir) { Start-Process (Join-Path $app 'mimic.exe') }
