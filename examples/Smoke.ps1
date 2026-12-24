param([string]$PackageDirectory)
$ErrorActionPreference = 'Stop'
if (-not $PackageDirectory) { $PackageDirectory = Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts' }
$feed = (Resolve-Path -LiteralPath $PackageDirectory).Path
$run = Join-Path $feed ('smoke-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run | Out-Null
$config = Join-Path $run 'NuGet.Config'
$escaped = [Security.SecurityElement]::Escape($feed)
[IO.File]::WriteAllText($config, ('<configuration><packageSources><clear/><add key="local" value="' + $escaped + '"/></packageSources></configuration>'))
$oldCache = $env:NUGET_PACKAGES
try {
    $env:NUGET_PACKAGES = Join-Path $run 'packages'
    $toolDir = Join-Path $run 'tool'
    dotnet tool install AnnotationAgreement.Tool --version 0.1.0 --tool-path $toolDir --configfile $config --no-cache
    if ($LASTEXITCODE -ne 0) { throw 'Installation failed.' }
    $tool = Join-Path $toolDir 'annotation-agreement'
    $version = & $tool --version
    if ($LASTEXITCODE -ne 0 -or $version.Trim() -ne '0.1.0') { throw 'Version mismatch.' }
    $example = Join-Path $PSScriptRoot 'annotations.jsonl'
    $audit = & $tool audit $example | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $audit.total -ne 5 -or $audit.paired -ne 3 -or [Math]::Abs($audit.cohensKappa - 0.4) -gt 0.000001) {
        throw 'Audit example failed.'
    }
    $review = & $tool review $example --limit 1 | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or $review.id -ne 'sample-003') { throw 'Review example failed.' }
    Write-Output 'Installed package smoke passed.'
    $global:LASTEXITCODE = 0
} finally {
    $env:NUGET_PACKAGES = $oldCache
}