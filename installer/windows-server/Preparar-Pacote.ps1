#Requires -Version 7.0
[CmdletBinding()]
param([string]$Output)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if (!$Output) { $Output = Join-Path $projectRoot 'artifacts/Portal-Docker-Server2019-Offline' }
$out = [IO.Path]::GetFullPath($Output)
$media = Join-Path $out 'midias'
$build = Join-Path $out 'docker'
if (Get-ChildItem -LiteralPath (Join-Path $build 'payload/pacotes') -Filter *.deb -ErrorAction SilentlyContinue) {
    throw 'Este destino ja contem pacotes. Informe -Output com uma pasta nova para nao misturar versoes.'
}
New-Item -ItemType Directory -Force $out,$media,$build,(Join-Path $build 'payload/testes') | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'Verificar-Host.ps1'),(Join-Path $PSScriptRoot 'Criar-VM.ps1'),(Join-Path $PSScriptRoot 'Verificar-Arquivos.ps1') -Destination $out -Force
Copy-Item (Join-Path $projectRoot 'docs/instalacao-docker-server2019.md') (Join-Path $out 'LEIA-ME.md') -Force
$html = (ConvertFrom-Markdown -Path (Join-Path $out 'LEIA-ME.md')).Html
$htmlDocument = @"
<!doctype html><html lang="pt-BR"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Instalacao Docker - Windows Server 2019</title>
<style>body{max-width:1000px;margin:40px auto;padding:0 24px;font:17px/1.6 system-ui,sans-serif;color:#172333}h1,h2{line-height:1.25}h2{margin-top:2em}table{border-collapse:collapse;width:100%;font-size:15px}td,th{padding:10px;border:1px solid #c8d0da;text-align:left}th{background:#edf2f7}pre{padding:16px;background:#edf2f7;overflow:auto;border-radius:6px}code{font-family:Consolas,monospace}a{color:#1456a0}@media print{body{margin:0;max-width:none;font-size:11pt}pre,table{break-inside:avoid}}</style>
<body>$html</body></html>
"@
[IO.File]::WriteAllText((Join-Path $out 'LEIA-ME.html'), $htmlDocument, [Text.UTF8Encoding]::new($false))
Invoke-WebRequest 'https://releases.ubuntu.com/24.04/SHA256SUMS' -OutFile (Join-Path $media 'SHA256SUMS.ubuntu.txt') -UseBasicParsing
$entries = Get-Content (Join-Path $media 'SHA256SUMS.ubuntu.txt') | Where-Object { $_ -match 'ubuntu-24\.04(?:\.\d+)?-live-server-amd64\.iso$' }
if (!$entries) { throw 'Nenhuma ISO Server amd64 encontrada no manifesto oficial.' }
$selected = $entries | Sort-Object { [version]([regex]::Match($_, 'ubuntu-([0-9.]+)-').Groups[1].Value) } | Select-Object -Last 1
$expected = ($selected -split '\s+')[0]
$isoName = ($selected -split '\s+')[-1].TrimStart('*')
$isoPath = Join-Path $media $isoName
if (!(Test-Path $isoPath) -or (Get-FileHash -LiteralPath $isoPath -Algorithm SHA256).Hash -ne $expected) {
    & curl.exe --fail --location --retry 3 --continue-at - --output $isoPath "https://releases.ubuntu.com/24.04/$isoName"
    if ($LASTEXITCODE -ne 0) { throw 'Falha ao baixar a ISO oficial Ubuntu.' }
}
if ((Get-FileHash -LiteralPath $isoPath -Algorithm SHA256).Hash -ne $expected) { throw 'SHA256 da ISO difere do manifesto oficial.' }
docker pull --platform linux/amd64 ubuntu:24.04
if ($LASTEXITCODE -ne 0) { throw 'Falha ao obter o coletor Ubuntu.' }
docker pull --platform linux/amd64 hello-world:linux
if ($LASTEXITCODE -ne 0) { throw 'Falha ao obter a imagem de verificacao.' }
docker save --output (Join-Path $build 'payload/testes/hello-world.tar') hello-world:linux
if ($LASTEXITCODE -ne 0) { throw 'Falha ao exportar a imagem de verificacao.' }
docker run --rm --platform linux/amd64 --mount "type=bind,source=$PSScriptRoot,target=/src,readonly" --mount "type=bind,source=$build,target=/out" ubuntu:24.04 bash /src/coletar-docker.sh
if ($LASTEXITCODE -ne 0) { throw 'Falha ao coletar Docker e dependencias.' }
$outForDocker = $build
docker run --rm --network none --platform linux/amd64 --mount "type=bind,source=$outForDocker,target=/out,readonly" ubuntu:24.04 bash -c 'set -e; for script in /out/payload/*.sh; do bash -n "$script"; done; cd /out/payload; sha256sum --check SHA256SUMS; bash pacotes-offline.sh simular'
if ($LASTEXITCODE -ne 0) { throw 'Verificacao offline das dependencias falhou.' }
@'
VERIFICACAO DO PACOTE DOCKER OFFLINE

ISO Ubuntu: SHA256 comparado ao manifesto oficial recebido por HTTPS.
APT: pacotes obtidos de repositorios Ubuntu e Docker com assinatura verificada.
Docker: fechamento das dependencias resolvido numa base Ubuntu 24.04 amd64 sem rede.
Scripts Linux: bash -n executado no coletor offline.

Limite: instalacao completa em VM Hyper-V Windows Server 2019 ainda nao ensaiada
no servidor de destino. Criar-VM.ps1 e Verificar-Host.ps1 nao foram executados nele.
Nao inclui imagens do portal, backup Neo4j ou senhas.
'@ | Set-Content -LiteralPath (Join-Path $out 'VALIDACAO.txt') -Encoding UTF8
$manifest = foreach ($file in Get-ChildItem -LiteralPath $out -Recurse -File | Where-Object Name -ne 'SHA256SUMS.txt') {
    $relative = $file.FullName.Substring($out.Length + 1).Replace('\','/')
    '{0}  {1}' -f (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $relative
}
$manifest | Set-Content -LiteralPath (Join-Path $out 'SHA256SUMS.txt') -Encoding Ascii
Write-Host "Pacote pronto: $out"
Write-Host 'A ISO Docker inclui instalador, pacotes, dependencias e teste hello-world. As imagens do portal e os dados nao estao incluidos.'
