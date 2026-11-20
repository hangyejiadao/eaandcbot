[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$CTraderId,

    [Parameter(Mandatory = $true)]
    [string]$PasswordFile,

    [Parameter(Mandatory = $true)]
    [long]$AccountNumber,

    [Parameter(Mandatory = $false)]
    [string]$Broker,

    [Parameter(Mandatory = $false)]
    [string]$CliPath = "$env:LOCALAPPDATA\Spotware\cTrader\abb70432efbee65d18af69e79fe8efe1\ctrader-cli.exe"
)

$ErrorActionPreference = 'Stop'
$workspace = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$algoPath = Join-Path $workspace 'PinbarOnnxBot\PinbarRuleBaselineBot\PinbarRuleBaselineBot\bin\Release\net6.0\win-x64\PinbarRuleBaselineBot.algo'
$outputDirectory = Join-Path $workspace 'PinbarOnnxBot\Backtests\BT1\output'
$htmlReport = Join-Path $outputDirectory 'pinbar-rule-baseline-bt1.html'
$jsonReport = Join-Path $outputDirectory 'pinbar-rule-baseline-bt1.json'

if (-not (Test-Path -LiteralPath $CliPath -PathType Leaf)) {
    throw "cTrader CLI not found: $CliPath"
}
if (-not (Test-Path -LiteralPath $PasswordFile -PathType Leaf)) {
    throw "Password file not found. Keep it outside the repository: $PasswordFile"
}
if (-not (Test-Path -LiteralPath $algoPath -PathType Leaf)) {
    throw "Build the Release cBot before backtesting: $algoPath"
}

New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
$arguments = @(
    'backtest',
    $algoPath,
    '--start=01/01/2016 00:00',
    '--end=31/12/2024 23:59',
    '--data-mode=m1',
    '--balance=10000',
    '--spread=5',
    '--commission=35',
    "--report=$htmlReport",
    "--report-json=$jsonReport",
    "--ctid=$CTraderId",
    "--pwd-file=$PasswordFile",
    "--account=$AccountNumber",
    '--symbol=GOLD',
    '--period=h1',
    '--RiskPerTradePercent=0.5',
    '--MaxSpreadPips=5'
)
if (-not [string]::IsNullOrWhiteSpace($Broker)) {
    $arguments += "--broker=$Broker"
}

& $CliPath @arguments
if ($LASTEXITCODE -ne 0) {
    throw "cTrader backtest failed with exit code $LASTEXITCODE."
}
if (-not (Test-Path -LiteralPath $htmlReport) -or -not (Test-Path -LiteralPath $jsonReport)) {
    throw 'cTrader completed without producing both HTML and JSON reports.'
}

Write-Output "HTML report: $htmlReport"
Write-Output "JSON report: $jsonReport"
