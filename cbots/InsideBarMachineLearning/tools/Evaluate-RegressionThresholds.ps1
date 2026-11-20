param(
    [Parameter(Mandatory = $true)] [string]$DatasetCsv,
    [Parameter(Mandatory = $true)] [string]$DirectionPredictionsCsv,
    [Parameter(Mandatory = $true)] [string]$RegressionPredictionsCsv,
    [Parameter(Mandatory = $true)] [string]$OutputCsv
)

$ErrorActionPreference = "Stop"
$LongThresholds = @(0.60, 0.65, 0.70, 0.75, 0.80)
$ShortThresholds = @(0.55, 0.60, 0.65, 0.70, 0.75)
$Advantages = @(0.05, 0.10, 0.15, 0.20)
$NetRThresholds = @(-0.20, -0.10, 0.00, 0.10, 0.20)
$ExcursionEdges = @(-0.20, 0.00, 0.20, 0.40)

$dataset = Import-Csv $DatasetCsv | Where-Object {
    $_.dataset_split -eq "validation" -and
    $_.is_baseline_eligible -eq "True" -and
    $_.label_quality -eq "Valid"
}
$directions = @{}
Import-Csv $DirectionPredictionsCsv | ForEach-Object { $directions[$_.signal_identity] = $_ }
$regressions = @{}
Import-Csv $RegressionPredictionsCsv | ForEach-Object { $regressions[$_.signal_identity] = $_ }

$results = [System.Collections.Generic.List[object]]::new()
foreach ($longThreshold in $LongThresholds) {
    foreach ($shortThreshold in $ShortThresholds) {
        foreach ($advantage in $Advantages) {
            foreach ($netRThreshold in $NetRThresholds) {
                foreach ($excursionEdge in $ExcursionEdges) {
                    $candidates = 0
                    $trades = 0
                    $longTrades = 0
                    $shortTrades = 0
                    $winningTrades = 0
                    $totalNetR = 0.0

                    foreach ($row in $dataset) {
                        $direction = $directions[$row.signal_identity]
                        $regression = $regressions[$row.signal_identity]
                        if ($null -eq $direction -or $null -eq $regression) {
                            throw "Missing prediction for $($row.signal_identity)"
                        }

                        $up = [double]$direction.score_Up
                        $down = [double]$direction.score_Down
                        $selectedDirection = $null
                        if ($up -ge $longThreshold -and
                            $up - $down -ge $advantage -and
                            [double]$regression.predicted_up_net_r -ge $netRThreshold -and
                            ([double]$regression.predicted_up_mfe_r - [double]$regression.predicted_up_mae_r) -ge $excursionEdge) {
                            $selectedDirection = "Up"
                        }
                        elseif ($down -ge $shortThreshold -and
                                $down - $up -ge $advantage -and
                                [double]$regression.predicted_down_net_r -ge $netRThreshold -and
                                ([double]$regression.predicted_down_mfe_r - [double]$regression.predicted_down_mae_r) -ge $excursionEdge) {
                            $selectedDirection = "Down"
                        }

                        if ($null -eq $selectedDirection) {
                            continue
                        }
                        $candidates++
                        if ($selectedDirection -ne $row.direction_label -or [string]::IsNullOrWhiteSpace($row.net_r)) {
                            continue
                        }

                        $trades++
                        if ($selectedDirection -eq "Up") { $longTrades++ } else { $shortTrades++ }
                        $realizedNetR = [double]$row.net_r
                        $totalNetR += $realizedNetR
                        if ($realizedNetR -gt 0) { $winningTrades++ }
                    }

                    $results.Add([pscustomobject]@{
                        LongThreshold = $longThreshold
                        ShortThreshold = $shortThreshold
                        MinimumAdvantage = $advantage
                        PredictedNetRThreshold = $netRThreshold
                        PredictedExcursionEdge = $excursionEdge
                        AcceptedCandidates = $candidates
                        ExecutedTrades = $trades
                        LongTrades = $longTrades
                        ShortTrades = $shortTrades
                        WinningTrades = $winningTrades
                        TotalNetR = $totalNetR
                        AverageNetRPerCandidate = if ($candidates -gt 0) { $totalNetR / $candidates } else { 0.0 }
                    })
                }
            }
        }
    }
}

$outputPath = [IO.Path]::GetFullPath($OutputCsv)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outputPath)) | Out-Null
$results | Export-Csv -LiteralPath $outputPath -NoTypeInformation -Encoding utf8
$selected = $results |
    Where-Object {
        $_.AcceptedCandidates -ge 80 -and
        $_.ExecutedTrades -ge 40 -and
        $_.LongTrades -ge 15 -and
        $_.ShortTrades -ge 15
    } |
    Sort-Object AverageNetRPerCandidate -Descending |
    Select-Object -First 1

if ($null -eq $selected) {
    throw "No regression threshold combination satisfied the frozen sample constraints."
}

Write-Host ("Selected regression grid: Candidates={0}, Trades={1}, TotalR={2:F4}" -f $selected.AcceptedCandidates, $selected.ExecutedTrades, $selected.TotalNetR)
