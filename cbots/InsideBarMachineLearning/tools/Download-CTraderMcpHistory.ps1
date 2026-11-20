param(
    [string]$McpUrl = "http://127.0.0.1:9876/mcp/",
    [string]$SymbolName = "GOLD",
    [string]$Timeframe = "h1",
    [datetime]$FromUtc = "2018-01-01T00:00:00Z",
    [datetime]$ToUtc = "2026-01-01T00:00:00Z",
    [double]$SpreadPips = 90.0,
    [string]$OutputCsv = ".\Data\processed\GOLD_H1_2018_2025.csv",
    [string]$MetadataJson = ".\Data\reports\GOLD_H1_2018_2025_mcp.json"
)

$ErrorActionPreference = "Stop"
$ProtocolVersion = "2025-11-25"
$WindowDays = 40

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

if ($FromUtc.Kind -ne [DateTimeKind]::Utc) {
    $FromUtc = $FromUtc.ToUniversalTime()
}
if ($ToUtc.Kind -ne [DateTimeKind]::Utc) {
    $ToUtc = $ToUtc.ToUniversalTime()
}
if ($FromUtc -ge $ToUtc) {
    throw "FromUtc must be earlier than ToUtc."
}
if ($SpreadPips -lt 0 -or [double]::IsNaN($SpreadPips) -or [double]::IsInfinity($SpreadPips)) {
    throw "SpreadPips must be a finite non-negative number."
}

$initializeResponse = Invoke-McpRequest -Body @{
    jsonrpc = "2.0"
    id = 1
    method = "initialize"
    params = @{
        protocolVersion = $ProtocolVersion
        capabilities = @{}
        clientInfo = @{
            name = "InsideBarMachineLearning.DataAcquisition"
            version = "1.0.0"
        }
    }
}
$sessionId = $initializeResponse.Headers["Mcp-Session-Id"]
if (-not $sessionId) {
    throw "cTrader MCP did not return a session ID."
}
$initializeEnvelope = $initializeResponse.Content | ConvertFrom-Json
$serverInfo = $initializeEnvelope.result.serverInfo

Invoke-McpRequest -SessionId $sessionId -Body @{
    jsonrpc = "2.0"
    method = "notifications/initialized"
} | Out-Null

$symbol = Invoke-McpTool -SessionId $sessionId -RequestId 2 -ToolName "get_symbol_details" -Arguments @{
    symbolName = $SymbolName
}

$barsByTimestamp = [System.Collections.Generic.SortedDictionary[datetime, object]]::new()
$discardedZeroRangeBars = 0
$windowStart = $FromUtc
$requestId = 3
$windowCount = 0
while ($windowStart -lt $ToUtc) {
    $windowEnd = $windowStart.AddDays($WindowDays)
    if ($windowEnd -gt $ToUtc) {
        $windowEnd = $ToUtc
    }

    $result = Invoke-McpTool -SessionId $sessionId -RequestId $requestId -ToolName "get_trendbars" -Arguments @{
        symbolName = $SymbolName
        timeframe = $Timeframe
        from = $windowStart.ToString("yyyy-MM-ddTHH:mm:ssZ", [Globalization.CultureInfo]::InvariantCulture)
        to = $windowEnd.ToString("yyyy-MM-ddTHH:mm:ssZ", [Globalization.CultureInfo]::InvariantCulture)
        limit = 1000
    }
    if ($result.truncated) {
        throw "cTrader MCP truncated window $windowStart to $windowEnd; reduce WindowDays."
    }

    foreach ($bar in $result.bars) {
        if ([double]$bar.high -le [double]$bar.low) {
            $discardedZeroRangeBars++
            continue
        }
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
    Start-Sleep -Milliseconds 100
}

$outputPath = [IO.Path]::GetFullPath($OutputCsv)
$metadataPath = [IO.Path]::GetFullPath($MetadataJson)
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($outputPath)) | Out-Null
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($metadataPath)) | Out-Null

$writer = [IO.StreamWriter]::new($outputPath, $false, [Text.UTF8Encoding]::new($false))
try {
    $writer.WriteLine("TimeUtc,Open,High,Low,Close,SpreadPips")
    foreach ($entry in $barsByTimestamp.GetEnumerator()) {
        $bar = $entry.Value
        $writer.WriteLine(("{0},{1},{2},{3},{4},{5}" -f
            $entry.Key.ToString("O", [Globalization.CultureInfo]::InvariantCulture),
            ([double]$bar.open).ToString("R", [Globalization.CultureInfo]::InvariantCulture),
            ([double]$bar.high).ToString("R", [Globalization.CultureInfo]::InvariantCulture),
            ([double]$bar.low).ToString("R", [Globalization.CultureInfo]::InvariantCulture),
            ([double]$bar.close).ToString("R", [Globalization.CultureInfo]::InvariantCulture),
            $SpreadPips.ToString("R", [Globalization.CultureInfo]::InvariantCulture)))
    }
}
finally {
    $writer.Dispose()
}

$hash = (Get-FileHash -LiteralPath $outputPath -Algorithm SHA256).Hash
$firstTimestamp = if ($barsByTimestamp.Count -gt 0) { $barsByTimestamp.Keys | Select-Object -First 1 } else { $null }
$lastTimestamp = if ($barsByTimestamp.Count -gt 0) { $barsByTimestamp.Keys | Select-Object -Last 1 } else { $null }
$metadata = [ordered]@{
    source = "cTrader Desktop MCP"
    mcpUrl = $McpUrl
    serverName = $serverInfo.name
    serverVersion = $serverInfo.version
    symbol = $symbol
    timeframe = $Timeframe
    requestedFromUtc = $FromUtc.ToString("O")
    requestedToUtc = $ToUtc.ToString("O")
    firstBarUtc = if ($firstTimestamp) { $firstTimestamp.ToString("O") } else { $null }
    lastBarUtc = if ($lastTimestamp) { $lastTimestamp.ToString("O") } else { $null }
    barCount = $barsByTimestamp.Count
    windowCount = $windowCount
    discardedZeroRangeBars = $discardedZeroRangeBars
    spreadPipsAssumption = $SpreadPips
    outputCsv = $outputPath
    sha256 = $hash
}
$metadata | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $metadataPath -Encoding utf8

Write-Host "cTrader MCP download completed. Bars=$($barsByTimestamp.Count), DiscardedZeroRange=$discardedZeroRangeBars, SHA256=$hash"
