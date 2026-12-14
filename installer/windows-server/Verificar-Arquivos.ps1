[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($PSScriptRoot) + [IO.Path]::DirectorySeparatorChar
$count = 0
foreach ($line in Get-Content -LiteralPath (Join-Path $root 'SHA256SUMS.txt')) {
    if ($line -notmatch '^([0-9a-fA-F]{64})  (.+)$') { throw 'Linha invalida no manifesto SHA256.' }
    $expected = $Matches[1]
    $relative = $Matches[2]
    $path = [IO.Path]::GetFullPath((Join-Path $root $relative))
    if (!$path.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) { throw 'Caminho fora da pasta do pacote no manifesto.' }
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Arquivo ausente: $relative" }
    if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $expected) { throw "SHA256 divergente: $relative" }
    $count++
}
if ($count -eq 0) { throw 'Manifesto sem arquivos.' }
Write-Host "$count arquivos conferidos. Todos os hashes SHA256 correspondem ao manifesto."
