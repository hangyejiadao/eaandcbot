param(
    [string]$SourcePath = ".\StoVictory.CBot\StoVictoryExperimentalBot.cs"
)

$ErrorActionPreference = "Stop"
$source = Get-Content -LiteralPath $SourcePath -Raw -Encoding UTF8
$errors = [System.Collections.Generic.List[string]]::new()

function Require-Pattern([string]$Pattern, [string]$Message) {
    if ($source -notmatch $Pattern) { $errors.Add($Message) }
}

function Reject-Pattern([string]$Pattern, [string]$Message) {
    if ($source -match $Pattern) { $errors.Add($Message) }
}

Require-Pattern "\[Robot\(TimeZone\s*=\s*TimeZones\.UTC,\s*AccessRights\s*=\s*AccessRights\.None\)\]" "Robot must use UTC and AccessRights.None."
Require-Pattern "private const string Label = `"EAHubs\.StoVictory\.v0\.1`";" "Frozen unique Label is missing."
Require-Pattern "ExecuteMarketOrder\([^\r\n]*stopLossPips" "Market order must include the calculated hard stop distance."
Require-Pattern "if \(!HandleTradeResult\(result" "Market order TradeResult must be checked."
Require-Pattern "HandleTradeResult\(ClosePosition" "Position close TradeResult checks are missing."
Require-Pattern "VolumeForProportionalRisk" "Official proportional-risk volume calculation is missing."
Require-Pattern "AmountRisked" "Normalized volume risk recheck is missing."
Require-Pattern "Positions\.FindAll\(Label, SymbolName\)" "Position isolation must match Label and SymbolName."
Require-Pattern "PendingOrders\.Any\(order => order\.Label == Label && order\.SymbolName == SymbolName\)" "Pending-order isolation check is missing."
Require-Pattern "ExperimentalWarning" "Permanent experimental warning is missing."

Reject-Pattern "using\s+System\.(IO|Net)" "File or network namespace is forbidden."
Reject-Pattern "(HttpClient|WebRequest|File\.|Directory\.|Environment\.GetEnvironmentVariable)" "External file, network, or environment access is forbidden."
Reject-Pattern "(Martingale|GridTrading|AverageDown|AddToPosition)" "Martingale, grid, averaging, or adding to positions is forbidden."
Reject-Pattern "AccessRights\.(FullAccess|FileSystem|Internet)" "Elevated access rights are forbidden."

if ($errors.Count -gt 0) {
    Write-Error ("Sto Victory cBot validation failed:`n" + ($errors -join "`n"))
    exit 1
}

Write-Host "Sto Victory cBot static validation passed."
