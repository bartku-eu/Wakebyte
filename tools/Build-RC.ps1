param([switch]$NoSync, [switch]$SkipTests, [switch]$SkipSigning, [string]$Python = '', [string]$BuildId = '')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $projectRoot 'src\Wakebyte\Wakebyte.csproj'
[xml]$project = Get-Content -LiteralPath $projectFile
$version = [string]$project.Project.PropertyGroup.Version
if (-not $BuildId) {
    if (-not $Python) {
        if (Get-Command python -ErrorAction SilentlyContinue) { $Python = 'python' }
        elseif (Get-Command python3 -ErrorAction SilentlyContinue) { $Python = 'python3' }
        else { throw 'Python is required to allocate a Build ID.' }
    }
    $allocated = & $Python (Join-Path $PSScriptRoot 'allocate_build_id.py') '--phase' 'RC'
    $allocateCode = $LASTEXITCODE
    $BuildId = ($allocated | Out-String).Trim()
    if ($allocateCode -ne 0 -or $BuildId -notmatch '^\d{9}$') { throw 'Build ID allocation failed.' }
}
if ($BuildId -notmatch '^\d{9}$') { throw "Invalid Build ID: $BuildId" }
$releaseRoot = Join-Path $projectRoot "Releases\Wakebyte-RC-$BuildId"

function Remove-GeneratedDirectory([string]$RelativePath) {
    $target = [IO.Path]::GetFullPath((Join-Path $projectRoot $RelativePath))
    if (-not $target.StartsWith($projectRoot + '\', [StringComparison]::OrdinalIgnoreCase)) { throw 'Cleanup path outside project.' }
    if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
}

if (-not $SkipTests) {
    & (Join-Path $PSScriptRoot 'Test-Local.ps1') -SkipSigning:$SkipSigning -Python $Python -BuildId $BuildId -Phase 'RC'
    if ($LASTEXITCODE -ne 0) { throw 'Testy nie powiodły się.' }
}
Remove-GeneratedDirectory "Releases\Wakebyte-RC-$BuildId"
foreach ($variant in @('framework-dependent', 'self-contained')) {
    $selfContained = $variant -eq 'self-contained'
    $output = Join-Path $releaseRoot "Wakebyte-RC-$BuildId-win-x64-$variant"
    $publishArguments = @(
        'publish', $projectFile, '-c', 'Release', '-r', 'win-x64',
        '--self-contained', $selfContained.ToString().ToLowerInvariant(),
        "/p:BuildId=$BuildId", '-p:Phase=RC',
        '-p:PublishTrimmed=false', '-p:DebugType=None', '-p:DebugSymbols=false', '-o', $output
    )
    if ($selfContained) {
        $publishArguments += @('-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true')
    } else {
        $publishArguments += @('-p:PublishSingleFile=false')
    }
    & dotnet @publishArguments
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $variant" }
    Get-ChildItem -LiteralPath $output -Recurse -File -Filter '*.pdb' | ForEach-Object { Remove-Item -LiteralPath $_.FullName }
    & (Join-Path $PSScriptRoot 'Copy-Licenses.ps1') -Destination $output
    if ($selfContained) {
        $assets = Get-Content -LiteralPath (Join-Path $projectRoot 'src\Wakebyte\obj\project.assets.json') -Raw | ConvertFrom-Json
        $nugetRoot = $assets.packageFolders.PSObject.Properties.Name | Select-Object -First 1
        $runtimeConfig = Get-Content -LiteralPath (Join-Path $projectRoot 'src\Wakebyte\bin\Release\net10.0\win-x64\Wakebyte.runtimeconfig.json') -Raw | ConvertFrom-Json
        $runtimeVersion = ($runtimeConfig.runtimeOptions.includedFrameworks | Where-Object name -EQ 'Microsoft.NETCore.App').version
        if (-not $runtimeVersion) { throw 'Bundled .NET runtime version missing.' }
        $runtimeDirectory = Join-Path $nugetRoot "microsoft.netcore.app.runtime.win-x64\$runtimeVersion"
        foreach ($notice in @('LICENSE.TXT', 'THIRD-PARTY-NOTICES.TXT')) {
            Copy-Item -LiteralPath (Join-Path $runtimeDirectory $notice) -Destination (Join-Path $output "LICENSES\dotnet-$notice")
        }
    }
    if (-not $selfContained) {
        foreach ($required in @('Wakebyte.exe', 'Wakebyte.dll', 'Wakebyte.deps.json', 'Wakebyte.runtimeconfig.json')) {
            if (-not (Test-Path -LiteralPath (Join-Path $output $required))) { throw "Flat publish layout is missing $required." }
        }
        if (Test-Path -LiteralPath (Join-Path $output 'lib')) { throw 'Unexpected lib folder in flat publish layout.' }
    } else {
        if (-not (Test-Path -LiteralPath (Join-Path $output 'Wakebyte.exe'))) { throw 'Self-contained output is missing Wakebyte.exe.' }
        if (Test-Path -LiteralPath (Join-Path $output 'lib')) { throw 'Unexpected lib folder in self-contained layout.' }
    }
    if (-not $SkipSigning) {
        $signFiles = @((Join-Path $output 'Wakebyte.exe'))
        if (-not $selfContained) { $signFiles += Join-Path $output 'Wakebyte.dll' }
        & (Join-Path $PSScriptRoot 'Sign-Local.ps1') -Files $signFiles
    }
    $requirement = if ($selfContained) { 'Includes .NET 10. No separate .NET installation required. Native libraries extract automatically to the user temporary directory.' } else { 'Requires .NET Runtime 10 x64 (Microsoft.NETCore.App), not .NET Framework 4.x.' }
    $signLine = if ($SkipSigning) { 'Unsigned build (local signing skipped).' } else { 'Local signing certificate: Bartku Software. Trust on another device depends on its Windows certificate configuration.' }
    @"
Wakebyte RC · Build $BuildId | Windows 11 x64 | Release | $variant
$requirement
Start Wakebyte.exe. Copy this entire folder, including Lang and LICENSES.
Personal settings and computers are stored separately in %LOCALAPPDATA%\Wakebyte.
$signLine
"@ | Set-Content -LiteralPath (Join-Path $output 'START.txt') -Encoding utf8
    $smoke = Join-Path $env:TEMP "wakebyte-rc-$BuildId-$variant.png"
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
    Write-Host "RC verified: $output"
}
if (-not $NoSync) { & (Join-Path $PSScriptRoot 'Sync-GitHub.ps1') -BuildId $BuildId -Version 'RC' }
Write-Host "Windows RC folders ready: $releaseRoot"
