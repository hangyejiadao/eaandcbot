[CmdletBinding()]
param(
    [string]$Ctid = $env:CTRADER_CTID,
    [string]$PasswordFile = $env:CTRADER_PWD_FILE,
    [string]$Account = $env:CTRADER_ACCOUNT,
    [string]$Symbol = $env:CTRADER_SYMBOL,
    [string]$Period = 'h1',
    [string]$Broker = $env:CTRADER_BROKER,
    [string]$ParameterSetFile,
    [string]$AlgoFile = (Join-Path $PSScriptRoot '..\artifacts\SupportResistancePendingBot.algo'),
    [string]$CliPath = $env:CTRADER_CLI_PATH,
    [switch]$EnableTrading,
    [double]$CommissionPerLot = -1,
    [switch]$UsePatternNecklineFilter,
    [hashtable]$Parameters = @{},
    [switch]$ValidateOnly
)

$ErrorActionPreference = 'Stop'
$resolvedAlgo = (Resolve-Path -LiteralPath $AlgoFile).Path
if ([string]::IsNullOrWhiteSpace($CliPath)) {
    $searchRoot = Join-Path $env:LOCALAPPDATA 'Spotware\cTrader'
    $launcher = Get-ChildItem -Path $searchRoot -Directory -ErrorAction SilentlyContinue |
        ForEach-Object { Join-Path $_.FullName 'ctrader-cli.exe' } |
        Where-Object { Test-Path -LiteralPath $_ } |
        Sort-Object { (Get-Item -LiteralPath $_).LastWriteTime } -Descending |
        Select-Object -First 1
    if (-not $launcher) {
        throw 'ctrader-cli.exe was not found. Set CTRADER_CLI_PATH.'
    }

    $CliPath = $launcher
}

$metadata = & $CliPath metadata $resolvedAlgo
if ($LASTEXITCODE -ne 0) {
    throw 'ctrader-cli metadata validation failed.'
}
if (($metadata -join "`n") -notmatch '"Name"\s*:\s*"SupportResistancePendingBot"') {
    throw 'The .algo metadata does not identify SupportResistancePendingBot.'
}

if ($ValidateOnly) {
    Write-Host "Artifact and ctrader-cli metadata are valid: $resolvedAlgo"
    return
}

if ([string]::IsNullOrWhiteSpace($Ctid)) {
    throw 'Ctid is required. Set CTRADER_CTID or pass -Ctid.'
}
if ([string]::IsNullOrWhiteSpace($PasswordFile) -or -not (Test-Path -LiteralPath $PasswordFile)) {
    throw 'PasswordFile is required. Set CTRADER_PWD_FILE or pass -PasswordFile.'
}
if ([string]::IsNullOrWhiteSpace($Account)) {
    throw 'Account is required. Set CTRADER_ACCOUNT or pass -Account.'
}
if ([string]::IsNullOrWhiteSpace($Symbol)) {
    throw 'Symbol is required. Set CTRADER_SYMBOL or pass -Symbol.'
}
if ($EnableTrading -and $CommissionPerLot -lt 0) {
    throw 'CommissionPerLot must be configured before EnableTrading=true.'
}

$effectiveParameters = @{}
foreach ($key in $Parameters.Keys) {
    $effectiveParameters[[string]$key] = [string]$Parameters[$key]
}
if ($EnableTrading) {
    $effectiveParameters['EnableTrading'] = 'true'
}
if ($CommissionPerLot -ge 0) {
    $effectiveParameters['CommissionPerLot'] = $CommissionPerLot.ToString(
        [System.Globalization.CultureInfo]::InvariantCulture)
}
if ($UsePatternNecklineFilter) {
    $effectiveParameters['UsePatternNecklineConfirmation'] = 'true'
}

$cliArguments = @(
    'run',
    $resolvedAlgo
)
if (-not [string]::IsNullOrWhiteSpace($ParameterSetFile)) {
    $cliArguments += (Resolve-Path -LiteralPath $ParameterSetFile).Path
}
$cliArguments += @(
    "--ctid=$Ctid",
    "--pwd-file=$PasswordFile",
    "--account=$Account",
    "--symbol=$Symbol",
    "--period=$Period",
    '--exit-on-stop'
)
if (-not [string]::IsNullOrWhiteSpace($Broker)) {
    $cliArguments += "--broker=$Broker"
}
foreach ($key in $effectiveParameters.Keys | Sort-Object) {
    $cliArguments += "--CustomParameter$key=$($effectiveParameters[$key])"
}

Write-Host "Launching $resolvedAlgo via ctrader-cli for $Symbol $Period."
& $CliPath @cliArguments
if ($LASTEXITCODE -ne 0) {
    throw "ctrader-cli run exited with code $LASTEXITCODE."
}
