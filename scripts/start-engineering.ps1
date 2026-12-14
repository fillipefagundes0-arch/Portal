[CmdletBinding()]
param([int]$Port=5080,[switch]$SkipDatabase,[switch]$Published)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$environmentFile=Join-Path $projectRoot '.env.local'
if(-not(Test-Path $environmentFile)){throw 'Arquivo .env.local ausente. Execute scripts/setup-development.ps1.'}
$settings=@{}
Get-Content -LiteralPath $environmentFile | ForEach-Object {if($_ -match '^([^#=]+)=(.*)$'){$settings[$matches[1]]=$matches[2]}}
$env:Neo4j__Uri='bolt://127.0.0.1:7687'
$env:Storage__Provider='Neo4j'
$env:Neo4j__Password=$settings['NEO4J_PASSWORD']
$env:Bootstrap__Password=$settings['PORTAL_ADMIN_PASSWORD']
$env:Bootstrap__Login='admin'
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:DataPath=Join-Path $projectRoot 'InstrumentPortal.Api/App_Data_v2'
$env:Logging__LogLevel__Default='Warning'
$dotnetCommand=Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if(-not(Test-Path $dotnetCommand)){$dotnetCommand='dotnet'}
Push-Location $projectRoot
try{
 if(-not $SkipDatabase){docker compose --env-file .env.local up -d --wait neo4j;if($LASTEXITCODE -ne 0){throw 'Falha ao iniciar Neo4j.'}}
 if($Published){
  $env:DataPath=Join-Path $projectRoot 'InstrumentPortal.Api/App_Data_v2'
  Push-Location (Join-Path $projectRoot 'artifacts/publish')
  try{& $dotnetCommand InstrumentPortal.Api.dll --urls "http://127.0.0.1:$Port"}finally{Pop-Location}
 }else{& $dotnetCommand run --project InstrumentPortal.Api/InstrumentPortal.Api.csproj --urls "http://127.0.0.1:$Port"}
 if($LASTEXITCODE -ne 0){throw 'A aplicação não iniciou. Verifique os logs.'}
}finally{Pop-Location}
