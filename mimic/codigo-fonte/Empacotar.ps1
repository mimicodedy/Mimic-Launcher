# Monta o instalador do mimic. Tudo é montado numa pasta temporária e apagado no fim: nada fica repetido no projeto.
#   ..\mimic-Setup-<versão>.exe   o que o jogador baixa e instala
# Só para publicar (com publicacao.txt ou -Publicar), também cria a pasta publicar\ com os 3 arquivos da Release:
#   publicar\mimic-<versão>.zip            pacote da atualização automática
#   publicar\mimic-Portatil-<versão>.zip   versão portátil
#   publicar\atualizacao.json                  manifesto (versão, endereço e SHA-256)
# O endereço de publicação vem de publicacao.txt (uma linha), ex.: https://github.com/SEU-USUARIO/arcade-hub
# Para distribuição, use -Certificado com a impressão digital do certificado Authenticode e
# -SignTool com o caminho do SignTool do Windows SDK, se ele não estiver no PATH.
param([switch]$Publicar, [switch]$InstaladorManual, [string]$Certificado, [string]$SignTool = 'signtool.exe')
$ErrorActionPreference = 'Stop'
$src = $PSScriptRoot; $root = Split-Path $src -Parent
$v = (Select-String -Path (Join-Path $src 'HubInfo.cs') -Pattern '"([0-9]{4}\.[0-9.]+)"').Matches[0].Groups[1].Value
$pub = Join-Path $src 'publicacao.txt'
$base = ''
if (Test-Path $pub) { $base = (Get-Content $pub | Where-Object { $_ -match '^https://' } | Select-Object -First 1).Trim().TrimEnd('/') }
if ($Publicar -and $InstaladorManual) { throw 'Escolha entre os arquivos da atualização automática e o instalador manual.' }
$release = -not $InstaladorManual -and ($Publicar -or [bool]$base)
if ($release -or $Certificado) {
	if ($Certificado -notmatch '^[a-fA-F0-9]{40}$') {
		throw 'Informe -Certificado com a impressão digital de um certificado Authenticode confiável para publicar.'
	}
	$signer = Get-Command -Name $SignTool -CommandType Application -ErrorAction Stop
}

function Sign-ReleaseFile([string]$file) {
	if (-not $signer) { return }
	& $signer.Source sign /sha1 $Certificado /fd SHA256 /tr 'http://timestamp.digicert.com' /td SHA256 $file
	if ($LASTEXITCODE -ne 0) { throw "Falha ao assinar: $file" }
	$signature = Get-AuthenticodeSignature -LiteralPath $file
	if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Thumbprint -ne $Certificado -or
		-not $signature.TimeStamperCertificate) {
		throw "Assinatura Authenticode ou carimbo de tempo inválido: $file"
	}
}

# pasta de montagem temporária (fora do projeto)
$tmp = Join-Path $env:TEMP ("mimic-pacote-" + [Guid]::NewGuid().ToString('N'))
$app = Join-Path $tmp 'mimic'
New-Item -ItemType Directory $app | Out-Null
try {
	# o mimic.exe do pacote é compilado de novo AQUI, sem o modo de desenvolvedor (nunca o da pasta, que é a versão de dev)
	& (Join-Path $src 'Compilar.ps1') -Release -Saida $app
	if (-not (Test-Path (Join-Path $app 'mimic.exe'))) { throw 'Falha ao compilar a versão dos jogadores.' }
	Sign-ReleaseFile (Join-Path $app 'mimic.exe')
	foreach ($f in 'mimic.html','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll') { Copy-Item (Join-Path $root $f) $app }
	Copy-Item (Join-Path $root 'assets') (Join-Path $app 'assets') -Recurse
	# identificadores PÚBLICOS dos apps OAuth (Google/Microsoft) do mimic — veja docs\CLOUD_SETUP.md
	$oc = Join-Path $root 'oauth-clients.json'
	if (Test-Path $oc) { Copy-Item $oc $app } else { Write-Host 'Aviso: sem oauth-clients.json — o login com Google/Microsoft fica desativado neste pacote.' }
	Set-Content -LiteralPath (Join-Path $app 'versao.txt') -Value $v -Encoding ASCII

	Add-Type -AssemblyName System.IO.Compression.FileSystem
	$zip = Join-Path $tmp "mimic-$v.zip"
	[IO.Compression.ZipFile]::CreateFromDirectory($app, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
	$sha = (Get-FileHash -Algorithm SHA256 $zip).Hash.ToLowerInvariant()

	$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
	$setup = Join-Path $root "mimic-Setup-$v.exe"
	$stagedSetup = Join-Path $tmp (Split-Path $setup -Leaf)
	$icon = @(); $ico = Join-Path $root 'assets\icone.ico'; if (Test-Path $ico) { $icon = @("/win32icon:$ico") }
	$inst = Get-ChildItem (Join-Path $src 'instalador') -Filter *.cs | ForEach-Object FullName
	& $csc /nologo /target:winexe /optimize+ "/out:$stagedSetup" "/resource:$zip,payload.zip" $icon /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll $inst
	if ($LASTEXITCODE -ne 0) { throw 'Falha ao compilar o instalador.' }
	Sign-ReleaseFile $stagedSetup
	Copy-Item -LiteralPath $stagedSetup -Destination $setup -Force

	$out = Join-Path $src 'publicar'
	if ($release) {
		New-Item -ItemType Directory $out -Force | Out-Null
		Copy-Item $zip $out -Force
		$notes = ''; $nov = Join-Path $src 'novidades.txt'; if (Test-Path $nov) { $notes = (Get-Content $nov -Raw -Encoding UTF8).Trim() }
		if ($base -match '^https://github\.com/[^/]+/[^/]+$') { $url = "$base/releases/download/v$v/mimic-$v.zip" } elseif ($base) { $url = "$base/mimic-$v.zip" } else { $url = "https://ENDERECO-DE-PUBLICACAO/mimic-$v.zip" }
		$manifest = [ordered]@{ version = $v; url = $url; sha256 = $sha; notes = $notes }
		[IO.File]::WriteAllText((Join-Path $out 'atualizacao.json'), ($manifest | ConvertTo-Json), (New-Object Text.UTF8Encoding($false)))
		$port = Join-Path $tmp 'portatil'; $portApp = Join-Path $port 'mimic'
		New-Item -ItemType Directory $portApp -Force | Out-Null
		Copy-Item (Join-Path $app '*') $portApp -Recurse
		Set-Content -LiteralPath (Join-Path $portApp 'portatil.txt') -Value "Versão portátil do mimic: tudo fica na pasta Dados, ao lado do mimic.exe." -Encoding UTF8
		[IO.Compression.ZipFile]::CreateFromDirectory($port, (Join-Path $out "mimic-Portatil-$v.zip"), [IO.Compression.CompressionLevel]::Optimal, $false)
	}
	Write-Host "Versão $v pronta: $(Split-Path $setup -Leaf)  ($([int]((Get-Item $setup).Length/1KB)) KB)"
	if ($release) { Write-Host "Arquivos da Release em: $out" }
	elseif (-not $base) { Write-Host 'Para publicar: crie publicacao.txt (veja PASSOS-QUE-DEPENDEM-DE-VOCE.md) ou rode com -Publicar.' }
}
finally {
	Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
