[CmdletBinding()]
param([string]$Output,[string]$DataSource)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
if(!$Output){$Output=Join-Path $projectRoot 'artifacts/Portal-Windows'}
$outputPath=[IO.Path]::GetFullPath($Output)
if(Test-Path -LiteralPath $outputPath){throw 'O destino ja existe. Use -Output com uma pasta nova para preservar executaveis e dados anteriores.'}
$work=Join-Path $projectRoot ('artifacts/windows-build-'+[guid]::NewGuid().ToString('N'))
$server=Join-Path $work 'server'
$launcher=Join-Path $work 'launcher'
$payload=Join-Path $work 'portal-payload.zip'
New-Item -ItemType Directory -Force $work,$outputPath | Out-Null
$dotnet=Join-Path $env:LOCALAPPDATA 'Microsoft/dotnet/dotnet.exe'
if(!(Test-Path -LiteralPath $dotnet)){$dotnet='dotnet'}
& $dotnet publish (Join-Path $projectRoot 'InstrumentPortal.Api/InstrumentPortal.Api.csproj') -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=10.0.16 -p:DebugType=None -o $server
if($LASTEXITCODE -ne 0){throw 'Falha ao publicar servidor.'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($server,$payload,[IO.Compression.CompressionLevel]::Optimal,$false)
& $dotnet publish (Join-Path $projectRoot 'Portal.Windows/Portal.Windows.csproj') -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=10.0.16 "-p:PortalPayload=$payload" -o $launcher
if($LASTEXITCODE -ne 0){throw 'Falha ao publicar executavel.'}
Copy-Item (Join-Path $launcher 'Portal.exe') $outputPath
Copy-Item (Join-Path $projectRoot 'docs/executavel-windows.md') (Join-Path $outputPath 'LEIA-ME.md')
if($DataSource){
 $source=(Resolve-Path -LiteralPath $DataSource).Path
 if(!(Test-Path -LiteralPath (Join-Path $source 'portal.db'))){throw 'A origem dos dados deve conter portal.db. Use uma copia consistente, com o portal encerrado.'}
 if(Test-Path -LiteralPath (Join-Path $source 'portal.db-wal')){throw 'A origem tem WAL ativo. Encerre o portal e gere backup consistente antes de empacotar.'}
 Copy-Item -LiteralPath $source -Destination (Join-Path $outputPath 'Dados') -Recurse
}
if(!$DataSource){Write-Host 'Base limpa: nenhum banco, conta, anexo ou dado de demonstracao incluido.'}
Write-Host "Pronto: $outputPath. Execute Portal.exe. Nenhuma instalacao separada e necessaria."
