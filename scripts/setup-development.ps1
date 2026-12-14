[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
$projectRoot=Split-Path $PSScriptRoot -Parent
$environmentFile=Join-Path $projectRoot '.env.local'
if(-not(Test-Path -LiteralPath $environmentFile)){
 $graphPassword=[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
 $adminPassword='Portal'+[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
 [IO.File]::WriteAllText($environmentFile,"NEO4J_PASSWORD=$graphPassword`nPORTAL_ADMIN_PASSWORD=$adminPassword`n")
 Write-Host 'Credenciais locais criadas em .env.local (ignorado pelo Git).'
}
Push-Location $projectRoot
try{
 docker compose --env-file .env.local up -d --wait neo4j
 if($LASTEXITCODE -ne 0){throw 'Inicie Docker Desktop e tente novamente.'}
 $dotnetCommand=Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
 if(-not(Test-Path $dotnetCommand)){$dotnetCommand='dotnet'}
 & $dotnetCommand restore Portal.slnx
 if($LASTEXITCODE -ne 0){throw 'Instale o SDK .NET 10 e tente novamente.'}
 Write-Host 'Pronto. Execute .\scripts\start-engineering.ps1 e acesse http://127.0.0.1:5080/.'
}finally{Pop-Location}
