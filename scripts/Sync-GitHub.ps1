param([Parameter(Mandatory)][string]$BuildStamp)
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
    & git commit --allow-empty -m "Build 0.2.0-dev.$BuildStamp"
    if ($LASTEXITCODE -ne 0) { throw 'Git commit failed.' }
    & git -c credential.interactive=never push --set-upstream origin main
    if ($LASTEXITCODE -ne 0) { throw 'Build succeeded locally, but GitHub sync failed. The local commit is preserved; retry git push.' }
    Write-Host 'Sources uploaded. GitHub Actions builds and stores the Windows Debug application without creating a Release.'
} finally { Pop-Location }
