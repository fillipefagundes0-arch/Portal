[CmdletBinding()]
param([switch]$UnitOnly)
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$dotnetCommand=Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if(-not(Test-Path $dotnetCommand)){$dotnetCommand='dotnet'}
Push-Location $projectRoot
try{
 if($UnitOnly){& $dotnetCommand run --project InstrumentPortal.Tests -- --unit}
 else{
  $settings=@{};Get-Content .env.local | ForEach-Object {if($_ -match '^([^#=]+)=(.*)$'){$settings[$matches[1]]=$matches[2]}}
  $env:TEST_NEO4J_PASSWORD=$settings['NEO4J_PASSWORD']
  docker compose --env-file .env.local --profile test up -d neo4j-test
  if($LASTEXITCODE -ne 0){throw 'Falha ao iniciar o banco isolado.'}
  & $dotnetCommand run --project InstrumentPortal.Tests
 }
 if($LASTEXITCODE -ne 0){throw 'Os testes falharam.'}
}finally{Pop-Location}
