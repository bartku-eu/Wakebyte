param(
    [switch]$NoSync,
    [switch]$SkipTests,
    [switch]$SkipSigning,
    [string]$Python = '',
    [string]$BuildId = '',
    [string]$Phase = 'Beta'
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot

if (-not $BuildId) {
    if (-not $Python) {
        $projectPython = Join-Path $projectRoot '.venv\Scripts\python.exe'
        $toolsPython = Join-Path $env:LOCALAPPDATA 'Wakebyte-BuildTools\python\Scripts\python.exe'
        if (Test-Path -LiteralPath $projectPython) { $Python = $projectPython }
        elseif (Test-Path -LiteralPath $toolsPython) { $Python = $toolsPython }
        else { $Python = 'python' }
    }
    $allocated = & $Python (Join-Path $PSScriptRoot 'allocate_build_id.py') '--phase' $Phase
    $allocateCode = $LASTEXITCODE
    $BuildId = ($allocated | Out-String).Trim()
    if ($allocateCode -ne 0 -or $BuildId -notmatch '^\d{9}$') { throw "Nie udało się przydzielić Build ID (kod $allocateCode)." }
}
if ($BuildId -notmatch '^\d{9}$') { throw "Niepoprawny Build ID: $BuildId" }

$output = Join-Path $projectRoot "artifacts\build-$BuildId"
$stage = Join-Path ([IO.Path]::GetTempPath()) "wakebyte-build-$BuildId"
$logDirectory = Join-Path ([IO.Path]::GetTempPath()) 'opencode\wakebyte-build-logs'
New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
$logPath = Join-Path $logDirectory "build-$BuildId.log"
$manifestPath = Join-Path $logDirectory "build-$BuildId.json"
$result = 'failed'
$exitCode = 1
$transcriptStarted = $false

try {
    Start-Transcript -Path $logPath -Force | Out-Null
    $transcriptStarted = $true
    Write-Host "Build ID: $BuildId ($Phase, Debug, Windows x64 framework-dependent)"

    if (-not $SkipTests) {
        & (Join-Path $PSScriptRoot 'Test-Local.ps1') -SkipSigning:$SkipSigning -Python $Python -BuildId $BuildId -Phase $Phase
        if ($LASTEXITCODE -ne 0) { throw 'Testy nie powiodły się.' }
    }

    if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }
    if (Test-Path -LiteralPath $output) { throw "Folder artefaktu już istnieje: $output" }

    & dotnet publish (Join-Path $projectRoot 'src\Wakebyte\Wakebyte.csproj') -c Debug -r win-x64 --self-contained false "/p:BuildId=$BuildId" "/p:Phase=$Phase" -p:PublishTrimmed=false -p:PublishSingleFile=false -o $stage
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    foreach ($required in @('Wakebyte.exe', 'Wakebyte.dll', 'Wakebyte.deps.json', 'Wakebyte.runtimeconfig.json')) {
        if (-not (Test-Path -LiteralPath (Join-Path $stage $required))) { throw "Flat publish layout is missing $required." }
    }
    if (Test-Path -LiteralPath (Join-Path $stage 'lib')) { throw 'Unexpected lib folder in flat publish layout.' }
    & (Join-Path $PSScriptRoot 'Copy-Licenses.ps1') -Destination $stage
    if (-not $SkipSigning) {
        & (Join-Path $PSScriptRoot 'Sign-Local.ps1') -Files @((Join-Path $stage 'Wakebyte.exe'), (Join-Path $stage 'Wakebyte.dll'))
    }
    @"
Wakebyte $Phase · Build $BuildId — Windows x64 — Debug, framework-dependent
Build ID: $BuildId
Phase: $Phase
Requires .NET Runtime 10 x64 (Microsoft.NETCore.App), not .NET Framework 4.x.
Start Wakebyte.exe. Keep all files in this folder together, including Lang and LICENSES.
Settings and computers: %LOCALAPPDATA%\Wakebyte. This folder contains no personal configuration.
Languages: copy Lang/EN_US.json, change code/culture/name and translate strings.
"@ | Set-Content -LiteralPath (Join-Path $stage 'START.txt') -Encoding utf8

    $smoke = Join-Path $env:TEMP "wakebyte-smoke-$BuildId.png"
    $process = Start-Process -FilePath (Join-Path $stage 'Wakebyte.exe') -ArgumentList @('--preview-restore','--preview-small',('"--preview-output=' + $smoke + '"')) -WindowStyle Hidden -PassThru
    if (-not $process.WaitForExit(20000)) { $process.Kill(); throw 'Application startup timed out.' }
    $process.Refresh()
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $smoke)) { throw "Application startup failed: $($process.ExitCode)" }
    Remove-Item -LiteralPath $smoke

    New-Item -ItemType Directory -Path (Split-Path -Parent $output) -Force | Out-Null
    Move-Item -LiteralPath $stage -Destination $output
    $rotatePython = $Python
    if (-not (Test-Path -LiteralPath $rotatePython) -and -not (Get-Command $rotatePython -ErrorAction SilentlyContinue)) { $rotatePython = 'python3' }
    & $rotatePython (Join-Path $PSScriptRoot 'rotate_artifacts.py') --root $projectRoot --keep 3
    if ($LASTEXITCODE -ne 0) { Write-Warning 'Nie udało się obrócić starych artefaktów.' }
    if (-not $NoSync) { & (Join-Path $PSScriptRoot 'Sync-GitHub.ps1') -BuildId $BuildId -Version $Phase }
    Write-Host "Debug folder ready: $output"
    $result = 'succeeded'
    $exitCode = 0
}
finally {
    if ($transcriptStarted) { try { Stop-Transcript | Out-Null } catch { } }
    if (Test-Path -LiteralPath $stage) { try { Remove-Item -LiteralPath $stage -Recurse -Force } catch { } }
    [ordered]@{
        buildId = $BuildId
        phase = $Phase
        configuration = 'Debug'
        runtime = 'win-x64'
        selfContained = $false
        targetFramework = 'net10.0'
        result = $result
        exitCode = $exitCode
        artifactDir = if ($result -eq 'succeeded') { $output } else { $null }
        log = $logPath
        completedAtUtc = (Get-Date).ToUniversalTime().ToString('o')
    } | ConvertTo-Json | Set-Content -LiteralPath $manifestPath -Encoding utf8
}
