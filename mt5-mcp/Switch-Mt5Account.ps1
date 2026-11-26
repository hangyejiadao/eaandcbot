<#
.SYNOPSIS
  把本机 MT5 终端切换到指定账号，并保证启动时把 EA 挂到图表上。

.DESCRIPTION
  原理是 MT5 官方的启动配置（terminal64.exe /config:<ini>）：
    [Common]  Login / Password / Server —— 终端启动即登入这个账号；
    [Experts] Enabled=1、AllowLiveTrading=1、AllowDllImport=1 —— 允许算法交易与 DLL（SuperEa 需要）；
    [StartUp] Expert / Symbol / Period —— 启动后在指定图表上挂上指定 EA。
  脚本流程：生成临时 ini → 优雅关闭正在运行的 terminal64.exe（20 秒未退则强制结束）
  → 用 /config 重新拉起 → 等终端起来后删除含密码的 ini → 重启 MT5 MCP 计划任务，
  让 MCP 重新贴上新终端。密码只出现在临时 ini 里，脚本不打印、不写日志，ini 启动后即删。

  在 47 服务器上、平时登录着 MT5 的那个桌面会话里运行（和手动开终端是同一个会话）。
  若某个新版 MT5 不接受 ini 里的明文密码：先在终端里手动登录一次目标账号并勾选「保存密码」，
  之后运行本脚本时密码直接回车留空，ini 就不会写 Password 行，终端会用它保存的密码。

  前提：目标 EA 的 .ex5 已在该终端的 MQL5\Experts 里（SuperEa 平时部署的那份），
  SuperEa.dll 在 MQL5\Libraries 里，与手动挂 EA 时完全相同。

.EXAMPLE
  .\Switch-Mt5Account.ps1 -Login 504085261 -Server TTPMarkets-Server
  切换到 TTP 演示账号（运行中会安全提示输入密码），XAUUSD/H1 图表挂 SuperEa，并重启 MCP 任务。

.EXAMPLE
  .\Switch-Mt5Account.ps1 -Login 60038884 -Server DecodeGlobal-Server -Symbol XAUUSD -Period H4 -SkipMcpRestart
  指定周期、不重启 MCP 任务的切换。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Login,

    [Parameter(Mandatory = $true)]
    [string]$Server,

    # 账号密码：不传参时运行中安全提示输入；输入为空表示用终端已保存的密码（ini 不写 Password 行）。
    # 密码不会被打印或记录，只写入临时 ini，终端启动后 ini 立即删除。
    [string]$Password,

    [string]$Symbol = 'XAUUSD',
    [string]$Period = 'H1',
    [string]$Expert = 'SuperEa',
    [string]$ExpertParameters,
    [string]$TerminalPath,
    [string]$ExtraArgs,
    [string]$McpTaskName = 'MT5McpServer',
    [switch]$SkipMcpRestart,
    [int]$StartupWaitSeconds = 15
)

$ErrorActionPreference = 'Stop'

function Write-Step([string]$Text)
{
    Write-Host "==> $Text" -ForegroundColor Cyan
}

if ($Login -notmatch '^\d+$')
{
    throw "登录号只能是数字：$Login"
}

# 密码：参数没给就安全提示输入；直接回车表示用终端已保存的密码。
$plainPassword = $Password
if ([string]::IsNullOrEmpty($plainPassword))
{
    $secure = Read-Host "请输入账号 $Login 的 MT5 密码（直接回车 = 用终端已保存的密码，ini 不写密码）" -AsSecureString
    if ($secure.Length -gt 0)
    {
        $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
        try
        {
            $plainPassword = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
        }
        finally
        {
            [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
        }
    }
}

# 1) 定位 terminal64.exe：参数 > 正在运行的进程 > 常见安装路径。
if ([string]::IsNullOrWhiteSpace($TerminalPath))
{
    $running = Get-Process terminal64 -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($running -and $running.Path)
    {
        $TerminalPath = $running.Path
    }
}
if ([string]::IsNullOrWhiteSpace($TerminalPath))
{
    $candidates = @(
        'C:\Program Files\MetaTrader 5\terminal64.exe',
        'C:\Program Files (x86)\MetaTrader 5\terminal64.exe'
    )
    foreach ($candidate in $candidates)
    {
        if (Test-Path $candidate)
        {
            $TerminalPath = $candidate
            break
        }
    }
}
if ([string]::IsNullOrWhiteSpace($TerminalPath) -or -not (Test-Path $TerminalPath))
{
    throw '找不到 terminal64.exe：请用 -TerminalPath 指定 MT5 终端路径。'
}
Write-Step "终端：$TerminalPath"

# 2) 生成启动 ini（Unicode 编码，即 MT5 自身配置文件的原生编码）。
$iniPath = Join-Path $env:TEMP ("mt5-startup-{0}.ini" -f $Login)
$lines = @('[Common]', "Login=$Login", "Server=$Server")
if (-not [string]::IsNullOrEmpty($plainPassword))
{
    $lines += "Password=$plainPassword"
}
$lines += @('', '[Experts]', 'Enabled=1', 'AllowLiveTrading=1', 'AllowDllImport=1', '', '[StartUp]', "Expert=$Expert")
if (-not [string]::IsNullOrWhiteSpace($ExpertParameters))
{
    $lines += "ExpertParameters=$ExpertParameters"
}
$lines += @("Symbol=$Symbol", "Period=$Period")
Set-Content -Path $iniPath -Value $lines -Encoding Unicode
Write-Step "启动配置已生成（临时文件，终端启动后删除）"

try
{
    # 3) 优雅关闭正在运行的终端，20 秒内没退就强制结束。
    $existing = Get-Process terminal64 -ErrorAction SilentlyContinue
    if ($existing)
    {
        Write-Step '正在关闭当前终端...'
        foreach ($proc in $existing)
        {
            [void]$proc.CloseMainWindow()
        }
        $deadline = (Get-Date).AddSeconds(20)
        while ((Get-Process terminal64 -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline)
        {
            Start-Sleep -Seconds 1
        }
        if (Get-Process terminal64 -ErrorAction SilentlyContinue)
        {
            Write-Host '终端未在 20 秒内退出，强制结束。' -ForegroundColor Yellow
            Get-Process terminal64 | Stop-Process -Force
            Start-Sleep -Seconds 2
        }
    }

    # 4) 用启动配置重新拉起终端：自动登入目标账号并把 EA 挂到图表上。
    $arguments = "/config:`"$iniPath`""
    if (-not [string]::IsNullOrWhiteSpace($ExtraArgs))
    {
        $arguments = "$arguments $ExtraArgs"
    }
    Write-Step "正在启动终端，并在 $Symbol/$Period 图表上加载 $Expert ..."
    Start-Process -FilePath $TerminalPath -ArgumentList $arguments | Out-Null

    $deadline = (Get-Date).AddSeconds(30)
    while (-not (Get-Process terminal64 -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline)
    {
        Start-Sleep -Seconds 1
    }
    Start-Sleep -Seconds $StartupWaitSeconds
    if (-not (Get-Process terminal64 -ErrorAction SilentlyContinue))
    {
        throw '终端启动后没有检测到 terminal64 进程，请到桌面上确认终端状态。'
    }
}
finally
{
    # 5) 无论成败都删掉含密码的 ini（终端在启动时已经读完它）。
    if (Test-Path $iniPath)
    {
        Remove-Item $iniPath -Force -ErrorAction SilentlyContinue
        if (Test-Path $iniPath)
        {
            Write-Host "注意：临时启动配置没有删掉，请手动删除：$iniPath" -ForegroundColor Yellow
        }
        else
        {
            Write-Step '临时启动配置已删除。'
        }
    }
    $plainPassword = $null
}

# 6) 重启 MT5 MCP 计划任务，让 MCP 重新贴上新终端。
if (-not $SkipMcpRestart)
{
    $task = Get-ScheduledTask -TaskName $McpTaskName -ErrorAction SilentlyContinue
    if ($task)
    {
        Write-Step "正在重启 MCP 计划任务 $McpTaskName ..."
        Stop-ScheduledTask -TaskName $McpTaskName -ErrorAction SilentlyContinue
        Start-Sleep -Seconds 2
        Start-ScheduledTask -TaskName $McpTaskName
    }
    else
    {
        Write-Host "没找到计划任务 $McpTaskName，跳过 MCP 重启（若 MCP 连不上，请手动重启它）。" -ForegroundColor Yellow
    }
}

Write-Host ''
Write-Host "完成：终端应已登入 $Login@$Server 并挂上 $Expert。" -ForegroundColor Green
Write-Host '下一步：打开 OpenOrders 的「MT5 账号」页看对账；若当前档案还不是这个账号，在页面上对同一账号点一次切换（会重复登录一次，无副作用），让网站标记与 EA 策略配置推送一并对齐。'
