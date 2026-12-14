$ErrorActionPreference='Stop'
$workspace=Split-Path $PSScriptRoot -Parent
$target=Join-Path $workspace 'artifacts/matrix-ui-harness'
New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item (Join-Path $workspace 'InstrumentPortal.Tests/Ui/matrix/index.html') $target
Copy-Item (Join-Path $workspace 'InstrumentPortal.Client/wwwroot/matrix-grid.js'),(Join-Path $workspace 'InstrumentPortal.Client/wwwroot/matrix.css') $target
Write-Host 'Fixture sintética sem banco: http://127.0.0.1:5083/'
python -m http.server 5083 --bind 127.0.0.1 --directory $target
