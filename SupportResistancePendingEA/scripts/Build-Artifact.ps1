[CmdletBinding()]
param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\artifacts')
)

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$resolvedOutput = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $resolvedOutput -Force | Out-Null

Push-Location $projectRoot
try {
    docker compose build artifact-builder
    if ($LASTEXITCODE -ne 0) {
        throw 'Docker build failed.'
    }

    docker compose run --rm artifact-builder
    if ($LASTEXITCODE -ne 0) {
        throw 'Artifact export failed.'
    }
}
finally {
    Pop-Location
}

$artifact = Join-Path $resolvedOutput 'SupportResistancePendingBot.algo'
if (-not (Test-Path -LiteralPath $artifact)) {
    throw "Expected artifact not found: $artifact"
}

$cliPath = $env:CTRADER_CLI_PATH
if ([string]::IsNullOrWhiteSpace($cliPath)) {
    $searchRoot = Join-Path $env:LOCALAPPDATA 'Spotware\cTrader'
    $cliPath = Get-ChildItem -Path $searchRoot -Directory -ErrorAction SilentlyContinue |
        ForEach-Object { Join-Path $_.FullName 'ctrader-cli.exe' } |
        Where-Object { Test-Path -LiteralPath $_ } |
        Sort-Object { (Get-Item -LiteralPath $_).LastWriteTime } -Descending |
        Select-Object -First 1
}
if (-not $cliPath) {
    throw 'ctrader-cli.exe was not found. Set CTRADER_CLI_PATH.'
}

$project = Join-Path $projectRoot 'src\SupportResistancePendingBot\SupportResistancePendingBot\SupportResistancePendingBot.csproj'
& $cliPath build $project -q
if ($LASTEXITCODE -ne 0) {
    throw 'ctrader-cli build failed.'
}

& $cliPath metadata $artifact | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'ctrader-cli metadata validation failed.'
}

Get-Item -LiteralPath $artifact | Select-Object FullName, Length, LastWriteTime
