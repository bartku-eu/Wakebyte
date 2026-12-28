param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$licenses = Join-Path $Destination 'LICENSES'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $projectRoot 'tools\build-support\licenses\MIT.txt'), (Join-Path $projectRoot 'tools\build-support\licenses\Inter-OFL.txt') -Destination $licenses
$assets = Get-Content -LiteralPath (Join-Path $projectRoot 'src\Wakebyte\obj\project.assets.json') -Raw | ConvertFrom-Json
$nugetRoot = $assets.packageFolders.PSObject.Properties.Name | Select-Object -First 1
foreach ($library in $assets.libraries.PSObject.Properties) {
    if ($library.Value.type -ne 'package' -or $library.Name -match 'NativeAssets\.(Linux|macOS|WebAssembly)|BuildServices') { continue }
    $libraryDirectory = Join-Path $nugetRoot $library.Value.path
    $prefix = $library.Name.Replace('/','-')
    Get-ChildItem -LiteralPath $libraryDirectory -File | Where-Object { $_.Extension -eq '.nuspec' -or $_.Name -match '^(LICENSE|COPYING|THIRD.PARTY|NOTICE)' } | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $licenses ($prefix + '-' + $_.Name)) }
}
