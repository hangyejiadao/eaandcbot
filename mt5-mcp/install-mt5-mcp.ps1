# MT5 MCP 服务安装脚本（在 47 服务器上运行，由 GitHub Actions deploy-mt5-mcp 调用，也可手动运行）
# 做五件事：
#   1) 把启动脚本部署到 InstallRoot
#   2) 准备 Python 3.11+（没有就自动装 3.12）+ venv + mcp-metatrader5-server
#   3) 安装 Tailscale 并入网（TS_AUTHKEY 环境变量提供时自动入网，设备名 mt5-server-47）
#   4) 防火墙只放行 Tailscale 网段 (100.64.0.0/10) 到 MCP 端口
#   5) 注册登录自启计划任务 MT5McpServer（在登录用户会话中运行，才能连上同会话的 MT5 终端）
param(
    [string]$InstallRoot = 'C:\Apps\Mt5Mcp',
    [int]$Port = 8000
)
$ErrorActionPreference = 'Stop'

# --- 1. 部署启动脚本 ---
New-Item -ItemType Directory -Force -Path $InstallRoot | Out-Null
$src = Split-Path -Parent $MyInvocation.MyCommand.Path
Copy-Item (Join-Path $src 'start-mt5-mcp.ps1') $InstallRoot -Force
Set-Location $InstallRoot

# --- 2. Python 3.11+ ---
function Find-Python {
    $candidates = @(
        @{ cmd = 'py'; args = @('-3.12') },
        @{ cmd = 'py'; args = @('-3.11') },
        @{ cmd = 'py'; args = @('-3') },
        @{ cmd = 'python'; args = @() }
    )
    foreach ($c in $candidates) {
        try {
            $out = & $c.cmd @($c.args) '-c' 'import sys; print(str(sys.version_info.major) + "." + str(sys.version_info.minor))' 2>$null
            if ($LASTEXITCODE -eq 0 -and $out) {
                $parts = $out.Trim().Split('.')
                if ([int]$parts[0] -eq 3 -and [int]$parts[1] -ge 11) {
                    return $c
                }
            }
        } catch { }
    }
    return $null
}

$py = Find-Python
if (-not $py) {
    Write-Host '未找到 Python 3.11+，自动安装 Python 3.12.7 ...'
    $installer = Join-Path $env:TEMP 'python-3.12.7-amd64.exe'
    Invoke-WebRequest 'https://www.python.org/ftp/python/3.12.7/python-3.12.7-amd64.exe' -OutFile $installer
    Start-Process $installer -ArgumentList '/quiet InstallAllUsers=1 PrependPath=1 Include_test=0' -Wait
    $py = Find-Python
    if (-not $py) { throw 'Python 自动安装后仍无法找到，请手动安装 Python 3.11+ 并勾选 Add to PATH 后重试。' }
}
Write-Host "使用 Python：$($py.cmd) $($py.args -join ' ')"

# --- 3. venv + MCP 服务包（版本锁定） ---
if (-not (Test-Path '.venv\Scripts\python.exe')) {
    & $py.cmd @($py.args) -m venv .venv
}
& .\.venv\Scripts\python.exe -m pip install --upgrade pip
& .\.venv\Scripts\python.exe -m pip install 'mcp-metatrader5-server==0.1.4'
if (-not (Test-Path '.venv\Scripts\mt5mcp.exe')) { throw 'mt5mcp.exe 未生成，mcp-metatrader5-server 安装失败。' }

# --- 4. Tailscale ---
$tsExe = 'C:\Program Files\Tailscale\tailscale.exe'
if (-not (Test-Path $tsExe)) {
    Write-Host '安装 Tailscale ...'
    $msi = Join-Path $env:TEMP 'tailscale-setup-latest-amd64.msi'
    Invoke-WebRequest 'https://pkgs.tailscale.com/stable/tailscale-setup-latest-amd64.msi' -OutFile $msi
    Start-Process msiexec.exe -ArgumentList "/i `"$msi`" /quiet /norestart" -Wait
}
if (-not (Test-Path $tsExe)) { throw 'Tailscale 安装失败。' }
if ($env:TS_AUTHKEY) {
    # --accept-dns=false：不让 Tailscale 改本机 DNS，避免影响服务器上其他服务
    & $tsExe up --authkey $env:TS_AUTHKEY --hostname 'mt5-server-47' --accept-dns=false
} else {
    Write-Host '未提供 TS_AUTHKEY 环境变量：跳过自动入网。请在服务器上手动运行 tailscale up 并在网页批准本设备。'
}

# --- 5. 防火墙：只放行 Tailscale 网段 ---
$ruleName = 'MT5 MCP (Tailscale only)'
if (-not (Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue)) {
    New-NetFirewallRule -DisplayName $ruleName -Direction Inbound -Action Allow -Protocol TCP -LocalPort $Port -RemoteAddress '100.64.0.0/10' | Out-Null
}

# --- 6. 登录自启计划任务 ---
$taskName = 'MT5McpServer'
$action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$InstallRoot\start-mt5-mcp.ps1`""
$trigger = New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)
Register-ScheduledTask -TaskName $taskName -Action $action -Trigger $trigger -Settings $settings -Force | Out-Null
Start-ScheduledTask -TaskName $taskName

Write-Host "安装完成：计划任务 $taskName 已注册并启动，MCP 监听 Tailscale 地址的 $Port 端口。"
Write-Host '注意：MT5 终端需要在本机保持打开并登录，MCP 才能读到账户和行情数据。'
