[CmdletBinding()]
param([int]$Port=5080)
& (Join-Path $PSScriptRoot 'start-windows-local.ps1') -Port $Port
