param(
    [string]$BotSource = (Join-Path $PSScriptRoot '..\StoVictory.CBot\StoVictoryExperimentalBot.cs'),
    [string]$Preset = (Join-Path $PSScriptRoot '..\StoVictory.CBot\presets\StoVictory-H1-research.cbotset'),
    [string]$CrossValidationReport = (Join-Path $PSScriptRoot '..\Backtests\reports\T6.1-ctrader-cross-validation.json')
)

$ErrorActionPreference = 'Stop'

$source = Get-Content -Raw -Encoding utf8 -LiteralPath $BotSource
$presetJson = Get-Content -Raw -Encoding utf8 -LiteralPath $Preset | ConvertFrom-Json
$crossValidation = Get-Content -Raw -Encoding utf8 -LiteralPath $CrossValidationReport | ConvertFrom-Json

if ($source -notmatch '\[Robot\(TimeZone = TimeZones\.UTC, AccessRights = AccessRights\.None\)\]') { throw 'Robot UTC/None metadata is missing.' }
if ($source -notmatch 'private const string Label = "EAHubs\.StoVictory\.v0\.1";') { throw 'Frozen Label is missing.' }
if ($source -notmatch 'DeploymentProbeStopSeconds') { throw 'Deployment stop probe is missing.' }
if ($presetJson.Chart.Symbol -ne 'EURUSD' -or $presetJson.Chart.Period -ne 'h1') { throw 'Preset must target EURUSD h1.' }
if ([double]$presetJson.Parameters.RiskPerTradePercent -ne 0.1) { throw 'Preset risk must remain 0.1 percent.' }
if ([double]$presetJson.Parameters.MaximumSpreadPips -ne 2) { throw 'Preset maximum spread must remain 2 pips.' }
if ([int]$presetJson.Parameters.MaximumConsecutiveLosses -ne 3) { throw 'Preset consecutive loss limit must remain 3.' }
if ([int]$presetJson.Parameters.ReplayBars -lt 2500) { throw 'Preset replay history is insufficient.' }
if ([int]$presetJson.Parameters.DeploymentProbeStopSeconds -ne 0) { throw 'Deployment probe must be disabled in the research preset.' }
if (-not [bool]$crossValidation.GatePassed) { throw 'T6.1 cross-validation gate has not passed.' }

$serialized = $presetJson | ConvertTo-Json -Depth 8
if ($serialized -match '(?i)password|token|ctid|account(number|id)?|@') { throw 'Preset contains a sensitive field.' }

Write-Output 'Sto Victory deployment validation passed.'
