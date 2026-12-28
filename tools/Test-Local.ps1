param(
    [string]$Python = (Join-Path (Split-Path -Parent $PSScriptRoot) '.venv\Scripts\python.exe'),
    [switch]$SkipSigning,
    [switch]$FeaturesOnly,
    [string]$BuildId = '',
    [string]$Phase = 'Beta'
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
if (-not $PSBoundParameters.ContainsKey('Python') -and -not (Test-Path -LiteralPath $Python)) {
    $Python = Join-Path $env:LOCALAPPDATA 'Wakebyte-BuildTools\python\Scripts\python.exe'
}
if (-not (Test-Path -LiteralPath $Python) -and -not (Get-Command $Python -ErrorAction SilentlyContinue)) { throw 'Create .venv with Python and install tests\Wakebyte.Checks\requirements.txt, or pass -Python.' }
& $Python -c 'import paramiko'
if ($LASTEXITCODE -ne 0) { throw 'Install tests\Wakebyte.Checks\requirements.txt in the selected Python environment.' }
$buildArguments = @((Join-Path $projectRoot 'tests\Wakebyte.Checks\Wakebyte.Checks.csproj'), '-c', 'Debug', '--no-self-contained')
if ($BuildId) { $buildArguments += "/p:BuildId=$BuildId"; $buildArguments += "/p:Phase=$Phase" }
& dotnet build @buildArguments
if ($LASTEXITCODE -ne 0) { throw 'Kompilacja testów nie powiodła się.' }
if (-not $SkipSigning) {
    $files = @('Wakebyte.dll','Wakebyte.Checks.dll','Wakebyte.Checks.exe') | ForEach-Object { Join-Path $projectRoot "tests\Wakebyte.Checks\bin\Debug\net10.0\$_" }
    & (Join-Path $PSScriptRoot 'Sign-Local.ps1') -Files $files
}
$runDirectory = Join-Path $env:LOCALAPPDATA ('Wakebyte-TestRuns\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
New-Item -ItemType Directory -Path $runDirectory -Force | Out-Null
$fixtureScript = Join-Path $projectRoot 'tests\Wakebyte.Checks\ssh_fixture.py'
$fixtureProcess = Start-Process -FilePath $Python -ArgumentList @('"' + $fixtureScript + '"','"' + $runDirectory + '"') -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runDirectory 'fixture-stdout.log') -RedirectStandardError (Join-Path $runDirectory 'fixture-stderr.log')
try {
    $readyFile = Join-Path $runDirectory 'server.json'
    for ($attempt=0; $attempt -lt 50 -and -not (Test-Path -LiteralPath $readyFile); $attempt++) {
        $fixtureProcess.Refresh(); if ($fixtureProcess.HasExited) { break }; Start-Sleep -Milliseconds 100
    }
    if (-not (Test-Path -LiteralPath $readyFile)) { throw 'Serwer testowy nie wystartował. Sprawdź instalację paramiko w wybranym Pythonie.' }
    if ($FeaturesOnly) { & dotnet (Join-Path $projectRoot 'tests\Wakebyte.Checks\bin\Debug\net10.0\Wakebyte.Checks.dll') $runDirectory --features-only }
    else { & dotnet (Join-Path $projectRoot 'tests\Wakebyte.Checks\bin\Debug\net10.0\Wakebyte.Checks.dll') $runDirectory }
    if ($LASTEXITCODE -ne 0) { throw "Testy nie powiodły się. Raport: $runDirectory" }
    Write-Host "Raport: $runDirectory"
} finally {
    $fixtureProcess.Refresh()
    if (-not $fixtureProcess.HasExited) { Stop-Process -Id $fixtureProcess.Id }
}
