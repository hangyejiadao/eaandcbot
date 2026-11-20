param(
    [string]$InputJson = ".\Backtests\reports\R3.1-v0.3-parameter-research.json",
    [string]$OutputJson = ".\Backtests\reports\R4.1-authorized-candidate.json",
    [string]$SourcePath = "StoVictory/Backtests/reports/R3.1-v0.3-parameter-research.json",
    [string]$SchemaVersion = "sto-victory-r4.1-candidate-v1"
)

$ErrorActionPreference = "Stop"
$results = (Get-Content -Raw -Encoding UTF8 $InputJson | ConvertFrom-Json).Results
$ratios = @(0.618, 0.786)
$pullbackBars = @(24, 36)
$overbought = @(80.0, 75.0)
$buffers = @(0.0, 0.05)
$extensionBars = @(30, 40)
$confirmBars = @(10, 20)
$exitEmas = @(20, 50)

function Get-Index([object[]]$Values, $Value) {
    for ($i = 0; $i -lt $Values.Count; $i++) {
        if ([double]$Values[$i] -eq [double]$Value) { return $i }
    }
    throw "Value $Value is not in the frozen grid."
}

function Test-Neighbor($Left, $Right) {
    if ($Left.Baseline -ne $Right.Baseline) { return $false }
    $distance = 0
    $distance += [Math]::Abs((Get-Index $ratios $Left.MaximumPullbackRatio) - (Get-Index $ratios $Right.MaximumPullbackRatio))
    $distance += [Math]::Abs((Get-Index $pullbackBars $Left.MaximumPullbackBars) - (Get-Index $pullbackBars $Right.MaximumPullbackBars))
    $distance += [Math]::Abs((Get-Index $overbought $Left.Overbought) - (Get-Index $overbought $Right.Overbought))
    $distance += [Math]::Abs((Get-Index $buffers $Left.FinalExtensionBufferAtr) - (Get-Index $buffers $Right.FinalExtensionBufferAtr))
    $distance += [Math]::Abs((Get-Index $extensionBars $Left.FinalExtensionExpiryBars) - (Get-Index $extensionBars $Right.FinalExtensionExpiryBars))
    $distance += [Math]::Abs((Get-Index $confirmBars $Left.EntryConfirmationExpiryBars) - (Get-Index $confirmBars $Right.EntryConfirmationExpiryBars))
    $distance += [Math]::Abs((Get-Index $exitEmas $Left.ExitEmaPeriod) - (Get-Index $exitEmas $Right.ExitEmaPeriod))
    return $distance -eq 1
}

function Get-Median([double[]]$Values) {
    $sorted = @($Values | Sort-Object)
    if ($sorted.Count -eq 0) { return 0.0 }
    if ($sorted.Count % 2 -eq 1) { return [double]$sorted[[int][Math]::Floor($sorted.Count / 2)] }
    return ([double]$sorted[$sorted.Count / 2 - 1] + [double]$sorted[$sorted.Count / 2]) / 2.0
}

$evaluated = [System.Collections.Generic.List[object]]::new()
foreach ($item in $results) {
    $sourceResult = $item | Select-Object -Property * -ExcludeProperty `
        IsEligible, QualifiedNeighborCount, IsStable, ClusterMedianExpectancyR, ClusterMedianProfitFactor
    $eligible =
        $item.Armed -ge 100 -and
        $item.FinalExtensions -ge 60 -and
        $item.PlannedTrades -ge 40 -and
        $item.Trades -ge 35 -and
        [Math]::Min($item.LongTrades, $item.ShortTrades) -ge 10 -and
        @($item.Yearly | Where-Object Trades -gt 0).Count -ge 5 -and
        $item.ExpectancyR -gt 0 -and
        $item.ProfitFactor -ge 1.05 -and
        $item.MaximumDrawdownPercent -le 20 -and
        $item.LongestLosingStreak -le 12 -and
        $item.PositiveYears -ge 4 -and
        $item.MaximumPositiveYearContribution -le 0.55

    $neighbors = @($results | Where-Object {
        (Test-Neighbor $item $_) -and $_.Trades -ge 30 -and $_.ExpectancyR -gt 0 -and $_.ProfitFactor -ge 1.0
    })
    $stable = $eligible -and $neighbors.Count -ge 3
    $clusterExpectancy = if ($stable) { Get-Median @($neighbors.ExpectancyR + $item.ExpectancyR) } else { 0.0 }
    $clusterPf = if ($stable) { Get-Median @($neighbors.ProfitFactor + $item.ProfitFactor) } else { 0.0 }
    $evaluated.Add([pscustomobject][ordered]@{
        ConfigId = $item.ConfigId
        IsEligible = $eligible
        QualifiedNeighborCount = $neighbors.Count
        IsStable = $stable
        ClusterMedianExpectancyR = $clusterExpectancy
        ClusterMedianProfitFactor = $clusterPf
        Result = $sourceResult
    })
}

$stableCandidates = @($evaluated | Where-Object IsStable)
$chosen = $stableCandidates | Sort-Object -Property `
    @{ Expression = "ClusterMedianExpectancyR"; Descending = $true },
    @{ Expression = "ClusterMedianProfitFactor"; Descending = $true },
    @{ Expression = { $_.Result.PositiveYears }; Descending = $true },
    @{ Expression = { $_.Result.MaximumDrawdownPercent }; Descending = $false },
    @{ Expression = { $_.Result.Trades }; Descending = $true },
    @{ Expression = { $_.Result.MaximumPullbackRatio }; Descending = $false },
    @{ Expression = { $_.Result.MaximumPullbackBars }; Descending = $false },
    @{ Expression = { $_.Result.Overbought }; Descending = $true },
    @{ Expression = { $_.Result.FinalExtensionBufferAtr }; Descending = $true },
    @{ Expression = { $_.Result.FinalExtensionExpiryBars }; Descending = $false },
    @{ Expression = { $_.Result.EntryConfirmationExpiryBars }; Descending = $false },
    @{ Expression = { $_.Result.ExitEmaPeriod }; Descending = $false },
    @{ Expression = "ConfigId"; Descending = $false } | Select-Object -First 1

$output = [ordered]@{
    schemaVersion = $SchemaVersion
    sourcePath = $SourcePath
    sourceSha256 = (Get-FileHash -LiteralPath $InputJson -Algorithm SHA256).Hash.ToLowerInvariant()
    authorizedMaximumPositiveYearContribution = 0.55
    evaluatedCount = $evaluated.Count
    eligibleCount = @($evaluated | Where-Object IsEligible).Count
    stableCount = $stableCandidates.Count
    chosenConfigId = if ($chosen) { $chosen.ConfigId } else { $null }
    chosen = $chosen
    eligibleConfigIds = @($evaluated | Where-Object IsEligible | Select-Object -ExpandProperty ConfigId)
}

$outputPath = [IO.Path]::GetFullPath($OutputJson)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outputPath)) | Out-Null
$output | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $outputPath -Encoding UTF8
Write-Host "R4.1 selection complete. Eligible=$($output.eligibleCount), Stable=$($output.stableCount), Chosen=$($output.chosenConfigId)"
