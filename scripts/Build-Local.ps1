param([switch]$NoSync, [switch]$SkipTests, [switch]$SkipSigning)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$output = Join-Path $projectRoot 'artifacts\current-debug'
$stamp = (Get-Date).ToUniversalTime().ToString('yyyyMMdd.HHmmss')
if (-not $SkipTests) { & (Join-Path $PSScriptRoot 'Test-Local.ps1') -SkipSigning:$SkipSigning }
if (Test-Path -LiteralPath $output) {
    $resolved = (Resolve-Path -LiteralPath $output).Path
    if ($resolved -ne [IO.Path]::GetFullPath((Join-Path $projectRoot 'artifacts\current-debug'))) { throw 'Unexpected output directory.' }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
& dotnet publish (Join-Path $projectRoot 'Wakebyte.csproj') -c Debug -r win-x64 --self-contained false "-p:BuildStamp=$stamp" -p:WakebyteFolderLayout=true -p:PublishTrimmed=false -p:PublishSingleFile=false -o $output
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
& (Join-Path $PSScriptRoot 'Copy-Licenses.ps1') -Destination $output
if (-not $SkipSigning) {
    & (Join-Path $PSScriptRoot 'Sign-Local.ps1') -Files @((Join-Path $output 'Wakebyte.exe'), (Join-Path $output 'lib\Wakebyte.dll'))
}
@"
Wakebyte 1.0.0-dev.$stamp — Windows x64 — Debug, framework-dependent
Requires .NET Runtime 10 x64 (Microsoft.NETCore.App), not .NET Framework 4.x.
Start Wakebyte.exe. Keep lib, Lang and LICENSES together with the executable.
Settings and computers: %LOCALAPPDATA%\Wakebyte. This folder contains no personal configuration.
Languages: copy Lang/EN_US.json, change code/culture/name and translate strings.
"@ | Set-Content -LiteralPath (Join-Path $output 'START.txt') -Encoding utf8
$smoke = Join-Path $env:TEMP "wakebyte-smoke-$stamp.png"
$process = Start-Process -FilePath (Join-Path $output 'Wakebyte.exe') -ArgumentList @('--preview-restore','--preview-small',('"--preview-output=' + $smoke + '"')) -WindowStyle Hidden -PassThru
if (-not $process.WaitForExit(20000)) { $process.Kill(); throw 'Application startup timed out.' }
$process.Refresh()
if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $smoke)) { throw "Application startup failed: $($process.ExitCode)" }
Remove-Item -LiteralPath $smoke
if (-not $NoSync) { & (Join-Path $PSScriptRoot 'Sync-GitHub.ps1') -BuildStamp $stamp }
Write-Host "Debug folder ready: $output"
