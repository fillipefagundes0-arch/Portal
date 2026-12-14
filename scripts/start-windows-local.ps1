[CmdletBinding()]
param([int]$Port=5080)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$env:Storage__Provider='SQLite'
$env:DataPath=Join-Path $projectRoot 'Dados'
$env:ASPNETCORE_ENVIRONMENT='Development'
$dotnet=Join-Path $env:LOCALAPPDATA 'Microsoft/dotnet/dotnet.exe'
if(!(Test-Path -LiteralPath $dotnet)){$dotnet='dotnet'}
& $dotnet run --project (Join-Path $projectRoot 'InstrumentPortal.Api/InstrumentPortal.Api.csproj') --urls "http://127.0.0.1:$Port"
if($LASTEXITCODE -ne 0){throw 'O portal foi encerrado com erro.'}
