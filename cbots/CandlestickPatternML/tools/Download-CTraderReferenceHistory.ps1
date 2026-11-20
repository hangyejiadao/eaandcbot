param(
    [string]$McpUrl = "http://127.0.0.1:9876/mcp/",
    [string]$BrokerSymbol = "GOLD",
    [string]$CanonicalSymbol = "XAUUSD",
    [string]$TimeFrame = "h1",
    [string]$CanonicalTimeFrame = "Hour",
    [datetime]$FromUtc = "2018-01-01T00:00:00Z",
    [datetime]$ToUtc = "2024-01-01T00:00:00Z",
    [int]$WindowDays = 40,
    [string]$OutputCsv = ".\.research-data\xauusd_hour_2018_2023.csv"
)

$ErrorActionPreference = "Stop"
$ProtocolVersion = "2025-11-25"
$Source = "cTrader Desktop MCP"

function Invoke-McpRequest {
    param(
        [Parameter(Mandatory = $true)] [hashtable]$Body,
        [string]$SessionId
    )

    $headers = @{
        Accept = "application/json, text/event-stream"
        Origin = "http://127.0.0.1"
    }
    if ($SessionId) {
        $headers["Mcp-Session-Id"] = $SessionId
        $headers["MCP-Protocol-Version"] = $ProtocolVersion
    }

    return Invoke-WebRequest `
        -UseBasicParsing `
        -Method Post `
        -Uri $McpUrl `
        -Headers $headers `
        -ContentType "application/json" `
        -Body ($Body | ConvertTo-Json -Depth 20 -Compress)
}

function Invoke-McpTool {
    param(
        [Parameter(Mandatory = $true)] [string]$SessionId,
        [Parameter(Mandatory = $true)] [int]$RequestId,
        [Parameter(Mandatory = $true)] [string]$ToolName,
        [Parameter(Mandatory = $true)] [hashtable]$Arguments
    )

    $response = Invoke-McpRequest -SessionId $SessionId -Body @{
        jsonrpc = "2.0"
        id = $RequestId
        method = "tools/call"
        params = @{
            name = $ToolName
            arguments = $Arguments
        }
    }
    $envelope = $response.Content | ConvertFrom-Json
    if ($envelope.error) {
        throw "MCP error calling ${ToolName}: $($envelope.error | ConvertTo-Json -Compress)"
    }
    if ($envelope.result.isError) {
        throw "cTrader tool error calling ${ToolName}: $($envelope.result.content[0].text)"
    }

    return $envelope.result.content[0].text | ConvertFrom-Json
}

function Format-Double {
    param([double]$Value)

    return $Value.ToString("R", [Globalization.CultureInfo]::InvariantCulture)
}

if ($FromUtc.Kind -ne [DateTimeKind]::Utc) {
    $FromUtc = $FromUtc.ToUniversalTime()
}
if ($ToUtc.Kind -ne [DateTimeKind]::Utc) {
    $ToUtc = $ToUtc.ToUniversalTime()
}
if ($FromUtc -ge $ToUtc) {
    throw "FromUtc must be earlier than ToUtc."
}
if ($WindowDays -lt 1 -or $WindowDays -gt 40) {
    throw "WindowDays must be between 1 and 40."
}

$initializeResponse = Invoke-McpRequest -Body @{
    jsonrpc = "2.0"
    id = 1
    method = "initialize"
    params = @{
        protocolVersion = $ProtocolVersion
        capabilities = @{}
        clientInfo = @{
            name = "CandlestickPatternML.DataAcquisition"
            version = "1.0.0"
        }
    }
}
$sessionId = $initializeResponse.Headers["Mcp-Session-Id"]
if (-not $sessionId) {
    throw "cTrader MCP did not return a session ID."
}

Invoke-McpRequest -SessionId $sessionId -Body @{
    jsonrpc = "2.0"
    method = "notifications/initialized"
} | Out-Null

$barsByTimestamp = [System.Collections.Generic.SortedDictionary[datetime, object]]::new()
$windowStart = $FromUtc
$requestId = 2
$windowCount = 0
while ($windowStart -lt $ToUtc) {
    $windowEnd = $windowStart.AddDays($WindowDays)
    if ($windowEnd -gt $ToUtc) {
        $windowEnd = $ToUtc
    }

    $result = Invoke-McpTool -SessionId $sessionId -RequestId $requestId -ToolName "get_trendbars" -Arguments @{
        symbolName = $BrokerSymbol
        timeframe = $TimeFrame
        from = $windowStart.ToString("yyyy-MM-ddTHH:mm:ssZ", [Globalization.CultureInfo]::InvariantCulture)
        to = $windowEnd.ToString("yyyy-MM-ddTHH:mm:ssZ", [Globalization.CultureInfo]::InvariantCulture)
        limit = 1000
    }
    if ($result.truncated) {
        throw "cTrader MCP truncated window $windowStart to $windowEnd; reduce WindowDays."
    }

    foreach ($bar in $result.bars) {
        $timestamp = [datetime]::Parse(
            $bar.timestamp,
            [Globalization.CultureInfo]::InvariantCulture,
            [Globalization.DateTimeStyles]::AdjustToUniversal)
        $barsByTimestamp[$timestamp] = $bar
    }

    $windowCount++
    Write-Host ("Fetched {0:u} to {1:u}: {2} bars; total {3}" -f $windowStart, $windowEnd, $result.bars.Count, $barsByTimestamp.Count)
    $windowStart = $windowEnd
    $requestId++
}

if ($barsByTimestamp.Count -eq 0) {
    throw "cTrader MCP returned no bars."
}

$outputPath = [IO.Path]::GetFullPath($OutputCsv)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outputPath)) | Out-Null
$writer = [IO.StreamWriter]::new($outputPath, $false, [Text.UTF8Encoding]::new($false))
$writer.NewLine = "`n"
try {
    $writer.WriteLine("open_time_utc,open,high,low,close,tick_volume,canonical_symbol,broker_symbol,timeframe,source")
    foreach ($entry in $barsByTimestamp.GetEnumerator()) {
        $bar = $entry.Value
        $writer.WriteLine(("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9}" -f
            $entry.Key.ToUniversalTime().ToString("O", [Globalization.CultureInfo]::InvariantCulture),
            (Format-Double ([double]$bar.open)),
            (Format-Double ([double]$bar.high)),
            (Format-Double ([double]$bar.low)),
            (Format-Double ([double]$bar.close)),
            ([long]$bar.volume).ToString([Globalization.CultureInfo]::InvariantCulture),
            $CanonicalSymbol,
            $BrokerSymbol,
            $CanonicalTimeFrame,
            $Source))
    }
}
finally {
    $writer.Dispose()
}

$hash = (Get-FileHash -LiteralPath $outputPath -Algorithm SHA256).Hash.ToLowerInvariant()
$first = $barsByTimestamp.Keys | Select-Object -First 1
$last = $barsByTimestamp.Keys | Select-Object -Last 1
Write-Host "HISTORY_EXPORT_SUCCESS path=$outputPath rows=$($barsByTimestamp.Count) first=$($first.ToString('O')) last=$($last.ToString('O')) bytes=$((Get-Item -LiteralPath $outputPath).Length) sha256=$hash windows=$windowCount"
