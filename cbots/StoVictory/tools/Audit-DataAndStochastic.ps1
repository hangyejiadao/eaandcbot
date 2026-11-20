param(
    [string]$HistoricalCsv = ".\Data\raw\EURUSD_H1_2018_2025.csv",
    [string]$GoldenBarsCsv = ".\Data\raw\EURUSD_H1_golden_recent.csv",
    [string]$GoldenReferenceJson = ".\Data\golden\ctrader-stochastic-latest.json",
    [string]$OutputJson = ".\Data\reports\T1.2-data-stochastic-audit.json"
)

$ErrorActionPreference = "Stop"
$culture = [Globalization.CultureInfo]::InvariantCulture

function Read-Bars {
    param([Parameter(Mandatory = $true)][string]$Path)

    $rows = Import-Csv -LiteralPath $Path
    $bars = [System.Collections.Generic.List[object]]::new()
    foreach ($row in $rows) {
        $bars.Add([pscustomobject]@{
            TimeUtc = [datetime]::Parse($row.TimeUtc, $culture, [Globalization.DateTimeStyles]::AdjustToUniversal)
            Open = [double]::Parse($row.Open, $culture)
            High = [double]::Parse($row.High, $culture)
            Low = [double]::Parse($row.Low, $culture)
            Close = [double]::Parse($row.Close, $culture)
            TickVolume = [long]::Parse($row.TickVolume, $culture)
        })
    }
    return $bars
}

function Get-Stochastic {
    param([Parameter(Mandatory = $true)]$Bars)

    $rawK = New-Object double[] $Bars.Count
    $slowK = New-Object double[] $Bars.Count
    $percentD = New-Object double[] $Bars.Count
    for ($i = 0; $i -lt $Bars.Count; $i++) {
        $rawK[$i] = [double]::NaN
        $slowK[$i] = [double]::NaN
        $percentD[$i] = [double]::NaN
    }

    for ($i = 13; $i -lt $Bars.Count; $i++) {
        $highest = [double]::NegativeInfinity
        $lowest = [double]::PositiveInfinity
        for ($j = $i - 13; $j -le $i; $j++) {
            $highest = [Math]::Max($highest, $Bars[$j].High)
            $lowest = [Math]::Min($lowest, $Bars[$j].Low)
        }
        $range = $highest - $lowest
        if ($range -gt 0) {
            $rawK[$i] = 100.0 * ($Bars[$i].Close - $lowest) / $range
        }
    }

    for ($i = 15; $i -lt $Bars.Count; $i++) {
        if (-not [double]::IsNaN($rawK[$i - 2]) -and -not [double]::IsNaN($rawK[$i - 1]) -and -not [double]::IsNaN($rawK[$i])) {
            $slowK[$i] = ($rawK[$i - 2] + $rawK[$i - 1] + $rawK[$i]) / 3.0
        }
    }

    for ($i = 17; $i -lt $Bars.Count; $i++) {
        if (-not [double]::IsNaN($slowK[$i - 2]) -and -not [double]::IsNaN($slowK[$i - 1]) -and -not [double]::IsNaN($slowK[$i])) {
            $percentD[$i] = ($slowK[$i - 2] + $slowK[$i - 1] + $slowK[$i]) / 3.0
        }
    }

    return [pscustomobject]@{ RawK = $rawK; SlowK = $slowK; PercentD = $percentD }
}

$bars = Read-Bars -Path $HistoricalCsv
$duplicateCount = 0
$outOfOrderCount = 0
$nonFiniteCount = 0
$ohlcViolationCount = 0
$zeroRangeCount = 0
$negativeVolumeCount = 0
$gaps = [System.Collections.Generic.List[object]]::new()
$seen = [System.Collections.Generic.HashSet[datetime]]::new()

for ($i = 0; $i -lt $bars.Count; $i++) {
    $bar = $bars[$i]
    if (-not $seen.Add($bar.TimeUtc)) { $duplicateCount++ }
    if ($i -gt 0) {
        if ($bar.TimeUtc -le $bars[$i - 1].TimeUtc) { $outOfOrderCount++ }
        $hours = ($bar.TimeUtc - $bars[$i - 1].TimeUtc).TotalHours
        if ($hours -gt 1.0) {
            $holidayBoundary = ($bar.TimeUtc.Month -eq 12 -and $bar.TimeUtc.Day -eq 25) -or ($bar.TimeUtc.Month -eq 1 -and $bar.TimeUtc.Day -eq 1)
            $kind = if ($hours -ge 47 -and $hours -le 75) { "WeekendOrHoliday" } elseif ($hours -gt 75) { "ExtendedHoliday" } elseif ($holidayBoundary -and $hours -ge 20) { "HolidayClosure" } else { "UnexpectedIntraday" }
            $gaps.Add([pscustomobject]@{ FromUtc=$bars[$i-1].TimeUtc.ToString("O"); ToUtc=$bar.TimeUtc.ToString("O"); Hours=$hours; Classification=$kind })
        }
    }
    foreach ($value in @($bar.Open, $bar.High, $bar.Low, $bar.Close)) {
        if ([double]::IsNaN($value) -or [double]::IsInfinity($value)) { $nonFiniteCount++ }
    }
    if ($bar.High -lt [Math]::Max($bar.Open, $bar.Close) -or $bar.Low -gt [Math]::Min($bar.Open, $bar.Close) -or $bar.High -lt $bar.Low) { $ohlcViolationCount++ }
    if ($bar.High -eq $bar.Low) { $zeroRangeCount++ }
    if ($bar.TickVolume -lt 0) { $negativeVolumeCount++ }
}

$goldenBars = Read-Bars -Path $GoldenBarsCsv
$reference = Get-Content -Raw -Encoding UTF8 $GoldenReferenceJson | ConvertFrom-Json
$calculated = Get-Stochastic -Bars $goldenBars
$sampleCount = $reference.slowK.Count
if ($sampleCount -ne 100 -or $goldenBars.Count -lt $sampleCount) { throw "Golden sample must contain 100 reference values and enough bars." }
$offset = $goldenBars.Count - $sampleCount
$samples = [System.Collections.Generic.List[object]]::new()
$maxKError = 0.0
$maxDError = 0.0
$overbought = 0
$oversold = 0
$upCross = 0
$downCross = 0
for ($i = 0; $i -lt $sampleCount; $i++) {
    $barIndex = $offset + $i
    $kError = [Math]::Abs($calculated.SlowK[$barIndex] - [double]$reference.slowK[$i])
    $dError = [Math]::Abs($calculated.PercentD[$barIndex] - [double]$reference.percentD[$i])
    $maxKError = [Math]::Max($maxKError, $kError)
    $maxDError = [Math]::Max($maxDError, $dError)
    $kValue = $calculated.SlowK[$barIndex]
    $dValue = $calculated.PercentD[$barIndex]
    if ($kValue -ge 80) { $overbought++ }
    if ($kValue -le 20) { $oversold++ }
    if ($i -gt 0) {
        $previousIndex = $barIndex - 1
        if ($calculated.SlowK[$previousIndex] -le $calculated.PercentD[$previousIndex] -and $kValue -gt $dValue) { $upCross++ }
        if ($calculated.SlowK[$previousIndex] -ge $calculated.PercentD[$previousIndex] -and $kValue -lt $dValue) { $downCross++ }
    }
    $samples.Add([pscustomobject]@{
        TimeUtc = $goldenBars[$barIndex].TimeUtc.ToString("O")
        CTraderK = [double]$reference.slowK[$i]
        LocalK = $kValue
        KAbsoluteError = $kError
        CTraderD = [double]$reference.percentD[$i]
        LocalD = $dValue
        DAbsoluteError = $dError
    })
}

$unexpectedGaps = @($gaps | Where-Object Classification -eq "UnexpectedIntraday")
$output = [ordered]@{
    schemaVersion = "sto-victory-t1.2-audit-v1"
    sourceCsvSha256 = (Get-FileHash -LiteralPath $HistoricalCsv -Algorithm SHA256).Hash.ToLowerInvariant()
    barCount = $bars.Count
    firstBarUtc = $bars[0].TimeUtc.ToString("O")
    lastBarUtc = $bars[$bars.Count - 1].TimeUtc.ToString("O")
    duplicateCount = $duplicateCount
    outOfOrderCount = $outOfOrderCount
    nonFiniteValueCount = $nonFiniteCount
    ohlcViolationCount = $ohlcViolationCount
    zeroRangeCount = $zeroRangeCount
    negativeVolumeCount = $negativeVolumeCount
    gapCount = $gaps.Count
    unexpectedIntradayGapCount = $unexpectedGaps.Count
    gaps = $gaps
    stochastic = [ordered]@{
        parameters = [ordered]@{ KPeriods=14; KSlowing=3; DPeriods=3; MaType="Simple" }
        sampleCount = $sampleCount
        firstSampleUtc = $samples[0].TimeUtc
        lastSampleUtc = $samples[$samples.Count - 1].TimeUtc
        maxKAbsoluteError = $maxKError
        maxDAbsoluteError = $maxDError
        tolerance = 1e-8
        overboughtCount = $overbought
        oversoldCount = $oversold
        upwardCrossCount = $upCross
        downwardCrossCount = $downCross
        samples = $samples
    }
}

$outputPath = [IO.Path]::GetFullPath($OutputJson)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outputPath)) | Out-Null
$output | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $outputPath -Encoding UTF8
Write-Host "Audit complete. Bars=$($bars.Count), UnexpectedGaps=$($unexpectedGaps.Count), ZeroRange=$zeroRangeCount, MaxKErr=$maxKError, MaxDErr=$maxDError"
