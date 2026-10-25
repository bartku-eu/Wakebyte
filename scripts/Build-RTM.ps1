param([switch]$NoSync, [switch]$SkipTests, [switch]$SkipSigning)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
[xml]$project = Get-Content -LiteralPath (Join-Path $projectRoot 'Wakebyte.csproj')
$version = [string]$project.Project.PropertyGroup.Version
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'RTM requires a stable version.' }
$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd.HHmmss')
$releaseRoot = Join-Path $projectRoot "artifacts\RTM-$version"

function Remove-GeneratedDirectory([string]$RelativePath) {
    $target = [IO.Path]::GetFullPath((Join-Path $projectRoot $RelativePath))
    if (-not $target.StartsWith($projectRoot + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Cleanup path outside project.' }
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
}

if (-not $SkipTests) { & (Join-Path $PSScriptRoot 'Test-Local.ps1') -SkipSigning:$SkipSigning }
Remove-GeneratedDirectory "artifacts\RTM-$version"
foreach ($variant in @('framework-dependent', 'self-contained')) {
    $selfContained = $variant -eq 'self-contained'
    $output = Join-Path $releaseRoot "Wakebyte-$version-win-x64-$variant"
    $publishArguments = @(
        'publish', (Join-Path $projectRoot 'Wakebyte.csproj'), '-c', 'Release', '-r', 'win-x64',
        '--self-contained', $selfContained.ToString().ToLowerInvariant(), "-p:BuildStamp=$stamp",
        '-p:PublishTrimmed=false', '-p:DebugType=None', '-p:DebugSymbols=false', '-o', $output
    )
    if ($selfContained) {
        $publishArguments += @('-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true')
    } else {
        $publishArguments += @('-p:WakebyteFolderLayout=true', '-p:PublishSingleFile=false')
    }
    & dotnet @publishArguments
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $variant" }
    Get-ChildItem -LiteralPath $output -Recurse -File -Filter '*.pdb' | ForEach-Object { Remove-Item -LiteralPath $_.FullName }
    & (Join-Path $PSScriptRoot 'Copy-Licenses.ps1') -Destination $output
    if ($selfContained) {
        $assets = Get-Content -LiteralPath (Join-Path $projectRoot 'obj\project.assets.json') -Raw | ConvertFrom-Json
        $nugetRoot = $assets.packageFolders.PSObject.Properties.Name | Select-Object -First 1
        $runtimeConfig = Get-Content -LiteralPath (Join-Path $projectRoot 'bin\Release\net10.0\win-x64\Wakebyte.runtimeconfig.json') -Raw | ConvertFrom-Json
        $runtimeVersion = ($runtimeConfig.runtimeOptions.includedFrameworks | Where-Object name -EQ 'Microsoft.NETCore.App').version
        if (-not $runtimeVersion) { throw 'Bundled .NET runtime version missing.' }
        $runtimeDirectory = Join-Path $nugetRoot "microsoft.netcore.app.runtime.win-x64\$runtimeVersion"
        foreach ($notice in @('LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT')) {
            Copy-Item -LiteralPath (Join-Path $runtimeDirectory $notice) -Destination (Join-Path $output "LICENSES\dotnet-$notice")
        }
    }
    if (-not $SkipSigning) {
        $signFiles = @((Join-Path $output 'Wakebyte.exe'))
        if (-not $selfContained) { $signFiles += Join-Path $output 'lib\Wakebyte.dll' }
        & (Join-Path $PSScriptRoot 'Sign-Local.ps1') -Files $signFiles
    }
    $requirement = if ($selfContained) { 'Includes .NET 10. No separate .NET installation required. Native libraries extract automatically to the user temporary directory.' } else { 'Requires .NET Runtime 10 x64 (Microsoft.NETCore.App), not .NET Framework 4.x.' }
    @"
Wakebyte $version RTM | Windows x64 | Release | $variant
Build (UTC): $stamp
$requirement
Start Wakebyte.exe. Copy this entire folder, including Lang, LICENSES and lib (where present).
Personal settings and computers are stored separately in %LOCALAPPDATA%\Wakebyte.
Local signing certificate: Bartku Software. Trust on another device depends on its Windows certificate configuration.
"@ | Set-Content -LiteralPath (Join-Path $output 'START.txt') -Encoding utf8
    $smoke = Join-Path $env:TEMP "wakebyte-rtm-$stamp-$variant.png"
    $process = Start-Process -FilePath (Join-Path $output 'Wakebyte.exe') -ArgumentList @('--preview-restore', '--preview-small', ('"--preview-output=' + $smoke + '"')) -WindowStyle Hidden -PassThru
    if (-not $process.WaitForExit(30000)) { $process.Kill(); throw "Startup timed out: $variant" }
    $process.Refresh()
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $smoke)) { throw "Startup failed: $variant ($($process.ExitCode))" }
    Remove-Item -LiteralPath $smoke
    $checksumLines = Get-ChildItem -LiteralPath $output -Recurse -File | Sort-Object FullName | ForEach-Object {
        $relative = $_.FullName.Substring($output.Length + 1).Replace('\', '/')
        '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $relative
    }
    $checksumLines | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS.txt') -Encoding utf8
    Write-Host "RTM verified: $output"
}
foreach ($relative in @('bin', 'obj', 'Tests\bin', 'Tests\obj', 'Tests\__pycache__', 'artifacts\current-debug')) {
    Remove-GeneratedDirectory $relative
}
if (-not $NoSync) { & (Join-Path $PSScriptRoot 'Sync-GitHub.ps1') -BuildStamp $stamp -Version "$version RTM" }
Write-Host "Windows RTM folders ready: $releaseRoot"
