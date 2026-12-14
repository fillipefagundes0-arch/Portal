[CmdletBinding()]
param([string]$Output,[string]$DataSource)
$parameters=@{}
if($Output){$parameters.Output=$Output}
if($DataSource){$parameters.DataSource=$DataSource}
& (Join-Path (Split-Path $PSScriptRoot -Parent) 'scripts/publicar-windows.ps1') @parameters
