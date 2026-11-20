param(
    [Parameter(Mandatory = $true)] [string]$InputCsv,
    [Parameter(Mandatory = $true)] [int]$ExpectedMinutes,
    [Parameter(Mandatory = $true)] [string]$OutputJson
)

$ErrorActionPreference = "Stop"
if ($ExpectedMinutes -lt 1) { throw "ExpectedMinutes must be positive." }

$rows = Import-Csv -LiteralPath $InputCsv
if ($rows.Count -eq 0) { throw "Input CSV has no bars." }

$duplicates = 0
$outOfOrder = 0
$invalidOhlc = 0
$zeroRange = 0
$gaps = [System.Collections.Generic.List[object]]::new()
$previous = $null
foreach ($row in $rows) {
    $time = [datetime]::Parse($row.TimeUtc).ToUniversalTime()
    $open = [double]$row.Open
    $high = [double]$row.High
    $low = [double]$row.Low
    $close = [double]$row.Close
    if (($high - $low) -eq 0) { $zeroRange++ }
    if ($high -lt [Math]::Max($open, $close) -or $low -gt [Math]::Min($open, $close) -or $high -lt $low) { $invalidOhlc++ }
    if ($previous) {
        $minutes = ($time - $previous).TotalMinutes
        if ($minutes -eq 0) { $duplicates++ }
        if ($minutes -lt 0) { $outOfOrder++ }
        if ($minutes -gt $ExpectedMinutes) {
            $gaps.Add([pscustomobject][ordered]@{
                fromUtc = $previous.ToString("O")
                toUtc = $time.ToString("O")
                minutes = $minutes
                classification = if ($minutes -ge 720) { "ScheduledOrHolidayClosure" } else { "UnexpectedIntradayGap" }
            })
        }
    }
    $previous = $time
}

$unexpected = @($gaps | Where-Object classification -eq "UnexpectedIntradayGap")
$scheduled = @($gaps | Where-Object classification -eq "ScheduledOrHolidayClosure")
$output = [ordered]@{
    schemaVersion = "sto-victory-timeframe-audit-v1"
    inputPath = "StoVictory/Data/raw/$([IO.Path]::GetFileName($InputCsv))"
    sha256 = (Get-FileHash -LiteralPath $InputCsv -Algorithm SHA256).Hash.ToLowerInvariant()
    expectedMinutes = $ExpectedMinutes
    barCount = $rows.Count
    firstBarUtc = ([datetime]::Parse($rows[0].TimeUtc).ToUniversalTime()).ToString("O")
    lastBarUtc = ([datetime]::Parse($rows[-1].TimeUtc).ToUniversalTime()).ToString("O")
    duplicateTimestamps = $duplicates
    outOfOrderTimestamps = $outOfOrder
    invalidOhlcBars = $invalidOhlc
    zeroRangeBars = $zeroRange
    gapCount = $gaps.Count
    scheduledOrHolidayClosureGapCount = $scheduled.Count
    unexpectedIntradayGapCount = $unexpected.Count
    unexpectedIntradayGaps = $unexpected
    gatePassed = $duplicates -eq 0 -and $outOfOrder -eq 0 -and $invalidOhlc -eq 0
}

$outputPath = [IO.Path]::GetFullPath($OutputJson)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outputPath)) | Out-Null
$output | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $outputPath -Encoding UTF8
Write-Host "Audit complete. Bars=$($output.barCount), InvalidOHLC=$invalidOhlc, ZeroRange=$zeroRange, UnexpectedGaps=$($unexpected.Count), GatePassed=$($output.gatePassed)"
