param([Parameter(Mandatory)][string]$BuildStamp, [string]$Version = '1.0.0-dev')
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location $projectRoot
try {
    $remote = & git remote get-url origin
    if ($LASTEXITCODE -ne 0 -or $remote -ne 'https://github.com/baciany/Wakebyte.git') { throw 'Unexpected GitHub repository.' }
    $branch = & git branch --show-current
    if ($branch -ne 'main') { throw 'Automatic build sync expects main. Push this branch manually.' }
    & git add --all
    if ($LASTEXITCODE -ne 0) { throw 'Git staging failed.' }
    & git diff --cached --check
    if ($LASTEXITCODE -ne 0) { throw 'Fix whitespace errors before upload.' }
    & git commit --allow-empty -m "Build $Version ($BuildStamp)"
    if ($LASTEXITCODE -ne 0) { throw 'Git commit failed.' }
    & git -c credential.interactive=never push --set-upstream origin main
    if ($LASTEXITCODE -ne 0) { throw 'Build succeeded locally, but GitHub sync failed. The local commit is preserved; retry git push.' }
    Write-Host 'Sources uploaded. GitHub Actions stores Windows Debug builds from main and RTM folders from version tags.'
} finally { Pop-Location }
