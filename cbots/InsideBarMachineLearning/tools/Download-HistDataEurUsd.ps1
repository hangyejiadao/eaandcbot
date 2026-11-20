param(
    [Parameter(Mandatory = $false)]
    [int]$StartYear = 2018,

    [Parameter(Mandatory = $false)]
    [int]$EndYear = 2025,

    [Parameter(Mandatory = $false)]
    [string]$OutputDirectory = ''
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $PSScriptRoot '..\Data\raw'
}

if ($StartYear -gt $EndYear) {
    throw 'StartYear must not exceed EndYear.'
}

$output = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $output -Force | Out-Null

for ($year = $StartYear; $year -le $EndYear; $year++) {
    $zipPath = Join-Path $output ("HISTDATA_COM_ASCII_EURUSD_M1_{0}.zip" -f $year)
    $extractPath = Join-Path $output $year

    $needsDownload = -not (Test-Path -LiteralPath $zipPath) -or (Get-Item -LiteralPath $zipPath).Length -lt 1024
    if ($needsDownload) {
        $pageUrl = "https://www.histdata.com/download-free-forex-historical-data/?/ascii/1-minute-bar-quotes/eurusd/$year"
        $page = Invoke-WebRequest -Uri $pageUrl -UseBasicParsing
        $tokenMatch = [regex]::Match($page.Content, 'name="tk"[^>]*value="(?<token>[^"]+)"')
        if (-not $tokenMatch.Success) {
            throw "Download token was not found for year $year."
        }

        Write-Host "Downloading EURUSD M1 $year..."
        $formBody = "tk=$($tokenMatch.Groups['token'].Value)&date=$year&datemonth=$year&platform=ASCII&timeframe=M1&fxpair=EURUSD"
        & curl.exe -L -sS -A 'Mozilla/5.0' -e $pageUrl -d $formBody -o $zipPath 'https://www.histdata.com/get.php'
        if ($LASTEXITCODE -ne 0 -or (Get-Item -LiteralPath $zipPath).Length -lt 1024) {
            throw "Download failed for year $year."
        }
    }

    $extractedFiles = @(Get-ChildItem -LiteralPath $extractPath -Recurse -Filter '*.csv' -ErrorAction SilentlyContinue)
    if ($extractedFiles.Count -eq 0) {
        Write-Host "Extracting $year..."
        Expand-Archive -LiteralPath $zipPath -DestinationPath $extractPath -Force
    }
}

Write-Host "HistData download completed: $output"
