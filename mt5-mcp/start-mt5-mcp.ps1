# MT5 MCP 服务启动脚本
# 由计划任务 MT5McpServer 在用户登录时启动，也可手动运行。
# 服务只绑定 Tailscale 网卡 IP，公网和局域网都访问不到。
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$port = 8000

# 等 Tailscale 网卡就绪（开机/登录初期可能稍晚出现）
$tsIp = $null
for ($i = 0; $i -lt 30 -and -not $tsIp; $i++) {
    $tsIp = (Get-NetIPAddress -InterfaceAlias 'Tailscale' -AddressFamily IPv4 -ErrorAction SilentlyContinue |
        Select-Object -First 1).IPAddress
    if (-not $tsIp) { Start-Sleep -Seconds 10 }
}
if (-not $tsIp) { throw '找不到 Tailscale 网卡 IPv4，请确认 Tailscale 已安装并已登录入网。' }

# 配置同时写 .env 并注入当前进程环境，双保险
@"
MT5_MCP_TRANSPORT=http
MT5_MCP_HOST=$tsIp
MT5_MCP_PORT=$port
"@ | Set-Content -Path (Join-Path $root '.env') -Encoding ascii
$env:MT5_MCP_TRANSPORT = 'http'
$env:MT5_MCP_HOST = $tsIp
$env:MT5_MCP_PORT = "$port"

$exe = Join-Path $root '.venv\Scripts\mt5mcp.exe'
if (-not (Test-Path $exe)) { throw "未找到 $exe，请先运行 install-mt5-mcp.ps1 完成安装。" }

Write-Host "MT5 MCP 启动：http://$tsIp`:$port （仅 Tailscale 网络内可达）"
Write-Host '前提：MT5 终端已在本机打开并登录账户，MCP 才能读到数据。'
& $exe
