param([string]$Output = (Join-Path (Split-Path -Parent $PSScriptRoot) 'docs/Screenshots'))
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
& dotnet build (Join-Path $projectRoot 'tests/Wakebyte.Checks/Wakebyte.Checks.csproj') -c Debug --no-self-contained
if ($LASTEXITCODE -ne 0) { throw 'Kompilacja generatora zrzutów nie powiodła się.' }
New-Item -ItemType Directory -Path $Output -Force | Out-Null
& dotnet (Join-Path $projectRoot 'tests/Wakebyte.Checks/bin/Debug/net10.0/Wakebyte.Checks.dll') --screenshots $Output --preview-screenshots --preview-grid
if ($LASTEXITCODE -ne 0) { throw 'Generowanie zrzutów nie powiodło się.' }
Write-Host "Zrzuty: $Output"
