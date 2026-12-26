#requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageZip,

    [Parameter(Mandatory = $true)]
    [string]$InstallRoot,

    [string]$ServiceName = "OpenOrdersNext",

    [string]$TradeXServiceName = "TradeXHub",

    [string]$DatabasePath = "",

    [string]$LogDatabasePath = "",

    [string]$Mt5TerminalPath = "",

    [ValidateRange(1, 65535)]
    [int]$Port = 8899,

    [switch]$EnableBackground,

    [switch]$StopLegacy,

    [switch]$PortableMt5,

    [switch]$DesktopSession,

    [string]$DesktopUser = "Administrator",

    [string]$DesktopTaskName = "OpenOrdersNextDesktop"
)

$ErrorActionPreference = "Stop"

function Invoke-Nssm {
    param(
        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string[]]$Arguments
    )

    & $script:NssmPath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "NSSM failed with exit code $LASTEXITCODE."
    }
}

function Remove-ManagedService {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name
    )

    $service = Get-Service -Name $Name -ErrorAction SilentlyContinue
    if ($null -eq $service) {
        return
    }

    if ($service.Status -ne "Stopped") {
        Stop-Service -Name $Name -Force
        (Get-Service -Name $Name).WaitForStatus(
            "Stopped",
            [TimeSpan]::FromSeconds(30)
        )
    }

    Invoke-Nssm -Arguments @("remove", $Name, "confirm")
}

function Test-PythonCandidate {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Executable,

        [string[]]$PrefixArguments = @()
    )

    if (-not (Test-Path -LiteralPath $Executable)) {
        return $null
    }

    try {
        $arguments = @($PrefixArguments) + @(
            "-c",
            "import sys; print(f'{sys.version_info.major}.{sys.version_info.minor}'); print(sys.executable)"
        )
        $output = @(& $Executable @arguments 2>$null)
        if ($LASTEXITCODE -ne 0 -or $output.Count -lt 2) {
            return $null
        }

        $version = [Version]$output[0]
        if ($version -lt [Version]"3.10") {
            return $null
        }

        return [PSCustomObject]@{
            Executable = $output[1]
            PrefixArguments = @()
        }
    }
    catch {
        return $null
    }
}

function Find-Python {
    $pyLauncher = Get-Command "py.exe" -ErrorAction SilentlyContinue
    if ($null -ne $pyLauncher) {
        try {
            $output = @(& $pyLauncher.Source -3 -c "import sys; print(f'{sys.version_info.major}.{sys.version_info.minor}'); print(sys.executable)" 2>$null)
            if ($LASTEXITCODE -eq 0 -and $output.Count -ge 2 -and [Version]$output[0] -ge [Version]"3.10") {
                return [PSCustomObject]@{
                    Executable = $output[1]
                    PrefixArguments = @()
                }
            }
        }
        catch {
        }
    }

    $pythonCommand = Get-Command "python.exe" -ErrorAction SilentlyContinue
    if ($null -ne $pythonCommand) {
        $candidate = Test-PythonCandidate -Executable $pythonCommand.Source
        if ($null -ne $candidate) {
            return $candidate
        }
    }

    $commonPaths = @(
        "C:\Python313\python.exe",
        "C:\Python312\python.exe",
        "C:\Python311\python.exe",
        "C:\Program Files\Python313\python.exe",
        "C:\Program Files\Python312\python.exe",
        "C:\Program Files\Python311\python.exe",
        "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe",
        "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe",
        "$env:LOCALAPPDATA\Programs\Python\Python311\python.exe"
    )

    # 所有用户目录下的 Python 安装：MT5 等服务常把 Python 装在某个登录用户的目录里，
    # SSH 会话用户与桌面登录用户可能不是同一个人，必须全盘扫。
    $userPythons = Get-ChildItem -Path "C:\Users\*\AppData\Local\Programs\Python\Python3*\python.exe" -ErrorAction SilentlyContinue | Sort-Object FullName -Descending
    foreach ($item in $userPythons) {
        $commonPaths += $item.FullName
    }
    # MT5 MCP 的虚拟环境解释器：能跑 MCP 就说明机上有可用的基础解释器。
    $commonPaths += "C:\Apps\Mt5Mcp\.venv\Scripts\python.exe"

    foreach ($path in $commonPaths) {
        $candidate = Test-PythonCandidate -Executable $path
        if ($null -ne $candidate) {
            return $candidate
        }
    }

    return $null
}

function Install-Python {
    param(
        [Parameter(Mandatory = $true)]
        [string]$DownloadDirectory
    )

    $installer = Join-Path $DownloadDirectory "python-3.12.8-amd64.exe"
    # 国内服务器直连 python.org 经常慢到连接被重置，先试华为云镜像，再回退官网。
    $downloadUrls = @(
        "https://mirrors.huaweicloud.com/python/3.12.8/python-3.12.8-amd64.exe",
        "https://www.python.org/ftp/python/3.12.8/python-3.12.8-amd64.exe"
    )
    $downloaded = $false
    foreach ($downloadUrl in $downloadUrls) {
        try {
            Write-Host "Downloading Python 3.12.8 from $downloadUrl ..."
            Invoke-WebRequest `
                -Uri $downloadUrl `
                -OutFile $installer `
                -UseBasicParsing `
                -TimeoutSec 600
            if ((Test-Path $installer) -and (Get-Item $installer).Length -gt 20MB) {
                $downloaded = $true
                break
            }
        }
        catch {
            Write-Host "Download from $downloadUrl failed: $($_.Exception.Message)"
        }
    }
    if (-not $downloaded) {
        throw "Failed to download the Python 3.12.8 installer from all mirrors."
    }

    $process = Start-Process `
        -FilePath $installer `
        -ArgumentList @(
            "/quiet",
            "InstallAllUsers=1",
            "PrependPath=1",
            "Include_pip=1",
            "Include_launcher=1"
        ) `
        -Wait `
        -PassThru

    if ($process.ExitCode -ne 0) {
        throw "Python installer failed with exit code $($process.ExitCode)."
    }
}

function Show-ServiceLogTail {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [int]$TailLines = 40
    )

    foreach ($suffix in @("err", "out")) {
        $logPath = Join-Path $InstallRoot "logs\$Name-$suffix.log"
        if (Test-Path -LiteralPath $logPath -PathType Leaf) {
            Write-Host "--- Tail of $logPath ---"
            Get-Content -LiteralPath $logPath -Tail $TailLines -ErrorAction SilentlyContinue | ForEach-Object {
                Write-Host $_
            }
        }
    }
}

function Move-DirectoryWithRetry {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Source,

        [Parameter(Mandatory = $true)]
        [string]$Destination,

        [int]$MaxAttempts = 5,

        [int]$DelaySeconds = 1
    )

    for ($attempt = 1; $attempt -le $MaxAttempts; $attempt++) {
        try {
            Move-Item -LiteralPath $Source -Destination $Destination -ErrorAction Stop
            return
        }
        catch {
            if ($attempt -ge $MaxAttempts) {
                throw
            }
            Write-Warning "Move-Item '$Source' -> '$Destination' attempt $attempt failed ($($_.Exception.Message)); retrying in ${DelaySeconds}s..."
            Start-Sleep -Seconds $DelaySeconds
        }
    }
}

function Wait-HttpReady {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [Parameter(Mandatory = $true)]
        [uri]$Uri,

        [int]$TimeoutSeconds = 300,

        [switch]$RequireTradeX,

        [switch]$SkipServiceCheck
    )

    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    while ($timer.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        if (-not $SkipServiceCheck) {
            $service = Get-Service -Name $Name -ErrorAction Stop
            if ($service.Status -eq "Stopped") {
                Show-ServiceLogTail -Name $Name
                throw "Service '$Name' stopped before HTTP readiness was confirmed."
            }
        }

        try {
            $response = Invoke-WebRequest `
                -Uri $Uri `
                -UseBasicParsing `
                -TimeoutSec 5 `
                -ErrorAction Stop
            if ([int]$response.StatusCode -eq 200 -and
                ($SkipServiceCheck -or $service.Status -eq "Running")) {
                if ($RequireTradeX) {
                    $health = $response.Content | ConvertFrom-Json
                    if ($health.tradex -ne $true) {
                        throw "Embedded TradeX engine is not ready yet (tradex=$($health.tradex))."
                    }
                }
                Write-Host "Service '$Name' is HTTP ready at $Uri."
                return
            }
        }
        catch {
        }

        Start-Sleep -Seconds 2
    }

    Show-ServiceLogTail -Name $Name
    throw "Service '$Name' did not become HTTP ready within $TimeoutSeconds seconds."
}

function Start-ConfiguredRuntime {
    if ($DesktopSession) {
        Install-DesktopRunner `
            -TaskName $DesktopTaskName `
            -UserName $DesktopUser `
            -InstallRoot $InstallRoot `
            -ExecutablePath (Join-Path $appRoot "OpenOrdersNext.exe") `
            -LogName $ServiceName `
            -Environment $openOrdersEnvironment
        return
    }
    # AppDirectory uses $InstallRoot instead of $appRoot so detached child processes
    # (e.g. Session 0 MT5 terminal64.exe spawned by MetaTrader5.initialize) do not hold
    # a CWD handle on $appRoot and block Move-Item during subsequent deployments.
    Install-ManagedService `
        -Name $ServiceName `
        -ExecutablePath (Join-Path $appRoot "OpenOrdersNext.exe") `
        -Parameters "" `
        -AppDirectory $InstallRoot `
        -DisplayName "OpenOrdersNext" `
        -Description "OpenOrdersNext unified service (web, trading, and embedded TradeX)" `
        -Environment $openOrdersEnvironment
}

function Stop-DesktopRunner {
    param(
        [Parameter(Mandatory = $true)]
        [string]$TaskName,

        [Parameter(Mandatory = $true)]
        [string]$AppDirectory
    )

    $task = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
    if ($null -ne $task) {
        try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch {}
    }
    $procs = Get-CimInstance Win32_Process -Filter "Name='OpenOrdersNext.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($AppDirectory, [System.StringComparison]::OrdinalIgnoreCase) }
    foreach ($p in $procs) {
        Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
    }
    $wrappers = Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.CommandLine -and $_.CommandLine -like "*Start-OpenOrdersNextDesktop.ps1*" }
    foreach ($w in $wrappers) {
        Stop-Process -Id $w.ProcessId -Force -ErrorAction SilentlyContinue
    }
    Start-Sleep -Seconds 1
}

function Install-DesktopRunner {
    param(
        [Parameter(Mandatory = $true)]
        [string]$TaskName,

        [Parameter(Mandatory = $true)]
        [string]$UserName,

        [Parameter(Mandatory = $true)]
        [string]$InstallRoot,

        [Parameter(Mandatory = $true)]
        [string]$ExecutablePath,

        [Parameter(Mandatory = $true)]
        [string]$LogName,

        [Parameter(Mandatory = $true)]
        [string[]]$Environment
    )

    $envFile = Join-Path $InstallRoot "secrets\desktop-env.json"
    $envMap = @{}
    foreach ($entry in $Environment) {
        if ($entry -match "^([^=]+)=(.*)$") {
            $envMap[$matches[1]] = $matches[2]
        }
    }
    $envJson = $envMap | ConvertTo-Json -Depth 2
    [System.IO.File]::WriteAllText($envFile, $envJson, (New-Object System.Text.UTF8Encoding($false)))

    $runnerPath = Join-Path $InstallRoot "Start-OpenOrdersNextDesktop.ps1"
    $runnerScript = @"
#requires -Version 5.1
`$ErrorActionPreference = "Stop"
`$installRoot = "$InstallRoot"
`$appExe = "$ExecutablePath"
`$envFile = "$envFile"
`$logDir = Join-Path `$installRoot "logs"
`$outLog = Join-Path `$logDir "$LogName-out.log"
`$errLog = Join-Path `$logDir "$LogName-err.log"
New-Item -ItemType Directory -Path `$logDir -Force | Out-Null

`$createdNew = `$false
`$mutex = New-Object System.Threading.Mutex(`$true, "Local\OpenOrdersNextDesktopRunner", [ref]`$createdNew)
if (-not `$createdNew) { exit 0 }

function Rotate-Log([string]`$path) {
    if (Test-Path -LiteralPath `$path) {
        `$bak = "`$path.prev"
        if (Test-Path -LiteralPath `$bak) { Remove-Item -LiteralPath `$bak -Force -ErrorAction SilentlyContinue }
        Move-Item -LiteralPath `$path -Destination `$bak -Force -ErrorAction SilentlyContinue
    }
}

try {
    if (Test-Path -LiteralPath `$envFile) {
        `$loaded = Get-Content -LiteralPath `$envFile -Raw | ConvertFrom-Json
        foreach (`$prop in `$loaded.PSObject.Properties) {
            [Environment]::SetEnvironmentVariable(`$prop.Name, [string]`$prop.Value, "Process")
        }
    }
    `$terminalPath = [Environment]::GetEnvironmentVariable("OPENORDERS_MT5_TERMINAL_PATH", "Process")
    if ([string]::IsNullOrWhiteSpace(`$terminalPath)) { `$terminalPath = "C:\Program Files\MetaTrader 5\terminal64.exe" }
    `$portable = [Environment]::GetEnvironmentVariable("MT5_PORTABLE", "Process") -eq "1"
    `$currentSessionId = [System.Diagnostics.Process]::GetCurrentProcess().SessionId
    Set-Location -LiteralPath `$installRoot

    while (`$true) {
        `$desktopMt5 = Get-CimInstance Win32_Process -Filter "Name='terminal64.exe'" -ErrorAction SilentlyContinue |
            Where-Object { `$_.SessionId -eq `$currentSessionId } | Select-Object -First 1
        if (`$null -eq `$desktopMt5 -and (Test-Path -LiteralPath `$terminalPath)) {
            if (`$portable) {
                Start-Process -FilePath `$terminalPath -ArgumentList "/portable" -WorkingDirectory (Split-Path -Parent `$terminalPath) | Out-Null
            } else {
                Start-Process -FilePath `$terminalPath -WorkingDirectory (Split-Path -Parent `$terminalPath) | Out-Null
            }
            Start-Sleep -Seconds 8
        }
        Rotate-Log `$outLog
        Rotate-Log `$errLog
        `$proc = Start-Process -FilePath `$appExe -WorkingDirectory `$installRoot -RedirectStandardOutput `$outLog -RedirectStandardError `$errLog -WindowStyle Hidden -PassThru
        `$proc.WaitForExit()
        Start-Sleep -Seconds 5
    }
}
finally {
    try { `$mutex.ReleaseMutex() } catch {}
    `$mutex.Dispose()
}
"@
    [System.IO.File]::WriteAllText($runnerPath, $runnerScript, (New-Object System.Text.UTF8Encoding($false)))

    $existingTask = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
    if ($null -ne $existingTask) {
        try { Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue } catch {}
        Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
    }
    $action = New-ScheduledTaskAction -Execute "powershell.exe" `
        -Argument "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$runnerPath`"" `
        -WorkingDirectory $InstallRoot
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $UserName
    $principal = New-ScheduledTaskPrincipal -UserId $UserName -LogonType Interactive -RunLevel Highest
    $settings = New-ScheduledTaskSettingsSet `
        -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries `
        -ExecutionTimeLimit ([TimeSpan]::Zero) `
        -MultipleInstances IgnoreNew `
        -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)
    Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings | Out-Null
    Start-ScheduledTask -TaskName $TaskName
}

function Install-ManagedService {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [Parameter(Mandatory = $true)]
        [string]$ExecutablePath,

        [Parameter(Mandatory = $true)]
        [AllowEmptyString()]
        [string]$Parameters,

        [Parameter(Mandatory = $true)]
        [string]$AppDirectory,

        [Parameter(Mandatory = $true)]
        [string]$DisplayName,

        [Parameter(Mandatory = $true)]
        [string]$Description,

        [Parameter(Mandatory = $true)]
        [string[]]$Environment
    )

    Invoke-Nssm -Arguments @("install", $Name, $ExecutablePath)
    if (-not [string]::IsNullOrEmpty($Parameters)) {
        Invoke-Nssm -Arguments @("set", $Name, "AppParameters", $Parameters)
    }
    Invoke-Nssm -Arguments @("set", $Name, "AppDirectory", $AppDirectory)
    Invoke-Nssm -Arguments @("set", $Name, "DisplayName", $DisplayName)
    Invoke-Nssm -Arguments @("set", $Name, "Description", $Description)
    Invoke-Nssm -Arguments @("set", $Name, "Start", "SERVICE_AUTO_START")
    Invoke-Nssm -Arguments @("set", $Name, "AppExit", "Default", "Restart")
    Invoke-Nssm -Arguments @("set", $Name, "AppRestartDelay", "5000")
    Invoke-Nssm -Arguments @(
        "set",
        $Name,
        "AppStdout",
        (Join-Path $InstallRoot "logs\$Name-out.log")
    )
    Invoke-Nssm -Arguments @(
        "set",
        $Name,
        "AppStderr",
        (Join-Path $InstallRoot "logs\$Name-err.log")
    )
    Invoke-Nssm -Arguments @("set", $Name, "AppRotateFiles", "1")
    Invoke-Nssm -Arguments @("set", $Name, "AppRotateOnline", "1")
    Invoke-Nssm -Arguments @("set", $Name, "AppRotateBytes", "10485760")
    Invoke-Nssm -Arguments (@("set", $Name, "AppEnvironmentExtra") + $Environment)

    Start-Service -Name $Name
    (Get-Service -Name $Name).WaitForStatus(
        "Running",
        [TimeSpan]::FromSeconds(30)
    )
}

if (-not (Test-Path -LiteralPath $PackageZip)) {
    throw "Deployment package was not found: $PackageZip"
}

$InstallRoot = [System.IO.Path]::GetFullPath($InstallRoot).TrimEnd('\', '/')
if ($InstallRoot -eq [System.IO.Path]::GetPathRoot($InstallRoot).TrimEnd('\', '/')) {
    throw "InstallRoot must not be a drive root."
}

# 统一单库策略：
# - 显式传入 -DatabasePath 时直接使用；
# - 否则若本机存在旧版 C:\Apps\OpenOrders\App_Data\OpenOrders.db（老服升级）则继续沿用；
# - 全新服务器默认使用 $InstallRoot\data\openorders-next.db（首次启动自动建表，无需拆多个库）。
if ([string]::IsNullOrWhiteSpace($DatabasePath)) {
    $legacyMainDb = "C:\Apps\OpenOrders\App_Data\OpenOrders.db"
    if (Test-Path -LiteralPath $legacyMainDb -PathType Leaf) {
        $DatabasePath = $legacyMainDb
        Write-Host "Using existing legacy database: $DatabasePath"
    }
    else {
        $DatabasePath = Join-Path $InstallRoot "data\openorders-next.db"
        Write-Host "Using unified single database: $DatabasePath"
    }
}

$parent = Split-Path -Parent $InstallRoot
New-Item -ItemType Directory -Force -Path $parent | Out-Null
New-Item -ItemType Directory -Force -Path $InstallRoot | Out-Null

$staging = Join-Path $parent ("OpenOrdersNext-staging-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $staging | Out-Null

$appRoot = Join-Path $InstallRoot "app"
$tradexRoot = Join-Path $InstallRoot "tradex"
$appBackup = $null
$openOrdersEnvironment = $null
$legacyTradeXEnvironment = $null
$legacyTradeXRemoved = $false
$serviceRemoved = $false

try {
    Expand-Archive -LiteralPath $PackageZip -DestinationPath $staging -Force

    $stagedApp = Join-Path $staging "app"
    $stagedNssm = Join-Path $staging "nssm.exe"

    if (-not (Test-Path -LiteralPath (Join-Path $stagedApp "OpenOrdersNext.exe"))) {
        throw "Deployment package is missing required file: $(Join-Path $stagedApp 'OpenOrdersNext.exe')"
    }

    # 前后端 CI/CD 拆分后，后端包不再带前端 dist：包里没有时保留
    # 已安装的前端；包里有就照旧装包里的。两边都没有说明是首次安装，缺前端直接报错。
    $stagedFrontendIndex = Join-Path $stagedApp "frontend\dist\index.html"
    $installedFrontendIndex = Join-Path $InstallRoot "app\frontend\dist\index.html"
    $keepInstalledFrontend = $false
    if (-not (Test-Path -LiteralPath $stagedFrontendIndex)) {
        if (-not (Test-Path -LiteralPath $installedFrontendIndex)) {
            throw "Deployment package has no frontend dist and none is installed yet; deploy the frontend first."
        }
        $keepInstalledFrontend = $true
        Write-Host "Package has no frontend dist; keeping the installed frontend."
    }

    # 部署包是 PyInstaller 打好的单 exe（已内嵌 TradeX 引擎，自带运行时），服务器不需要 Python。
    $installedNssm = Join-Path $InstallRoot "nssm.exe"
    if (Test-Path -LiteralPath $installedNssm -PathType Container) {
        Remove-Item -LiteralPath $installedNssm -Recurse -Force
    }
    if (-not (Test-Path -LiteralPath $installedNssm -PathType Leaf)) {
        if (-not (Test-Path -LiteralPath $stagedNssm -PathType Leaf)) {
            throw "nssm.exe is missing from both InstallRoot and deployment package."
        }
        Copy-Item -LiteralPath $stagedNssm -Destination $installedNssm -Force
    }
    $script:NssmPath = $installedNssm
    $script:LegacyStopped = $false

    $preserved = @("data", "data\tradex", "logs", "secrets")
    foreach ($directoryName in $preserved) {
        New-Item -ItemType Directory -Force -Path (Join-Path $InstallRoot $directoryName) | Out-Null
    }

    # 若沿用已安装的前端，先在停服前复制到 staging，把停服时间压到最短。
    if ($keepInstalledFrontend) {
        Copy-Item -LiteralPath (Join-Path $appRoot "frontend") `
            -Destination (Join-Path $stagedApp "frontend") -Recurse -Force
        Write-Host "Prepared preserved frontend inside staged app directory."
    }

    $secretPath = Join-Path $InstallRoot "secrets\admin-password.txt"
    $adminPassword = ""
    if (Test-Path -LiteralPath $secretPath) {
        $adminPassword = (Get-Content -LiteralPath $secretPath -Raw).Trim()
    }
    if ($adminPassword.Length -lt 24) {
        $adminPassword = [guid]::NewGuid().ToString("N") + [guid]::NewGuid().ToString("N")
        Set-Content -LiteralPath $secretPath -Value $adminPassword -Encoding ASCII -NoNewline
    }

    $firewallRuleName = "OpenOrdersNext-$Port"
    $existingRule = Get-NetFirewallRule -Name $firewallRuleName -ErrorAction SilentlyContinue
    if ($null -ne $existingRule) {
        Remove-NetFirewallRule -Name $firewallRuleName
    }
    New-NetFirewallRule `
        -Name $firewallRuleName `
        -DisplayName "OpenOrdersNext TCP $Port" `
        -Direction Inbound `
        -Protocol TCP `
        -LocalPort $Port `
        -Action Allow | Out-Null

    $backgroundValue = "0"
    if ($EnableBackground) {
        $backgroundValue = "1"
    }

    # 定位 MT5 终端:服务在会话 0 里自动发现不到桌面会话中运行的终端,
    # 必须把 terminal64.exe 的完整路径显式写进服务的环境变量。
    # 双端 MT5 同机场景（如主端 SuperEa + 从端 C:\mt5_2 FollowEaClient）下，
    # 不能简单按 PID 取第一个 terminal64 进程，避免误绑到从端导致网站与 EA 串台：
    # 顺序：显式 -Mt5TerminalPath -> 含 SuperEa 特征的主端运行进程 -> Program Files 主端目录 -> 其他运行进程兜底。
    $terminalPath = $null
    if (-not [string]::IsNullOrWhiteSpace($Mt5TerminalPath) -and (Test-Path -LiteralPath $Mt5TerminalPath -PathType Leaf)) {
        $terminalPath = $Mt5TerminalPath
    }
    $runningTerminals = @(Get-Process terminal64 -ErrorAction SilentlyContinue | Where-Object {
        -not [string]::IsNullOrWhiteSpace($_.Path)
    })
    if ([string]::IsNullOrWhiteSpace($terminalPath) -and $runningTerminals.Count -gt 0) {
        $primaryCandidate = $runningTerminals | Where-Object {
            $dir = Split-Path -Parent $_.Path
            $hasSuperEa = (Test-Path -LiteralPath (Join-Path $dir "superea-startup.ini")) -or
                          (Test-Path -LiteralPath (Join-Path $dir "MQL5\Experts\eaandcbot\SuperEa\SuperEa.ex5")) -or
                          (Test-Path -LiteralPath (Join-Path $dir "MQL5\Experts\SuperEa.ex5"))
            $isFollowClientOnly = (Test-Path -LiteralPath (Join-Path $dir "followclient-startup.ini")) -and (-not $hasSuperEa)
            $hasSuperEa -and (-not $isFollowClientOnly)
        } | Select-Object -First 1
        if ($null -ne $primaryCandidate) {
            $terminalPath = $primaryCandidate.Path
        }
    }
    if ([string]::IsNullOrWhiteSpace($terminalPath)) {
        foreach ($searchRoot in @("C:\Program Files", "C:\Program Files (x86)")) {
            if (-not [string]::IsNullOrWhiteSpace($terminalPath)) {
                break
            }
            if (Test-Path $searchRoot) {
                $foundTerminal = Get-ChildItem -Path $searchRoot -Filter "terminal64.exe" -Recurse -Depth 2 -ErrorAction SilentlyContinue | Select-Object -First 1
                if ($null -ne $foundTerminal) {
                    $terminalPath = $foundTerminal.FullName
                }
            }
        }
    }
    if ([string]::IsNullOrWhiteSpace($terminalPath) -and $runningTerminals.Count -gt 0) {
        $terminalPath = $runningTerminals[0].Path
    }
    if ([string]::IsNullOrWhiteSpace($terminalPath)) {
        Write-Host "MT5 terminal64.exe not found; MT5 direct features stay unavailable."
    } else {
        Write-Host "MT5 terminal detected: $terminalPath"
    }

    $openOrdersEnvironment = @(
        "OPENORDERS_DB=$DatabasePath",
        "OPENORDERS_FRONTEND_DIR=$(Join-Path $appRoot "frontend\dist")",
        "OPENORDERS_HOST=0.0.0.0",
        "OPENORDERS_PORT=$Port",
        "OPENORDERS_ADMIN_PASSWORD=$adminPassword",
        "OPENORDERS_BACKGROUND_ENABLED=$backgroundValue",
        "LOCAL_MT5=1",
        "TRADEX_DATA=$(Join-Path $InstallRoot "data\tradex")"
    )
    if (-not [string]::IsNullOrWhiteSpace($LogDatabasePath)) {
        $openOrdersEnvironment += "OPENORDERS_LOG_DB=$LogDatabasePath"
    }
    # 老服从拆库升级到单库时，若存在独立旧边车库，传入环境变量供首次启动自动无损合并数据
    $legacySidecarDb = Join-Path $InstallRoot "data\openorders-next.db"
    if ((Test-Path -LiteralPath $legacySidecarDb -PathType Leaf) -and
        -not [string]::Equals([System.IO.Path]::GetFullPath($legacySidecarDb), [System.IO.Path]::GetFullPath($DatabasePath), [System.StringComparison]::OrdinalIgnoreCase)) {
        $openOrdersEnvironment += "OPENORDERS_LEGACY_SIDECAR_DB=$legacySidecarDb"
    }
    if (-not [string]::IsNullOrWhiteSpace($terminalPath)) {
        $openOrdersEnvironment += "OPENORDERS_MT5_TERMINAL_PATH=$terminalPath"
        $openOrdersEnvironment += "MT5_TERMINAL_PATH=$terminalPath"
    }
    if ($PortableMt5 -or $DesktopSession) {
        $openOrdersEnvironment += "MT5_PORTABLE=1"
    }

    # TradeX 已合并进 OpenOrdersNext 单进程：若服务器上仍存在旧版独立 TradeXHub 服务，
    # 先停服并移除服务（保留原 tradex 目录待新服务就绪后再清理，失败时可无损回滚）。
    $legacyTradeXService = Get-Service -Name $TradeXServiceName -ErrorAction SilentlyContinue
    if ($null -ne $legacyTradeXService) {
        $legacyTradeXEnvironment = @(
            "LOCAL_MT5=1",
            "HUB_HTTP_PORT=8770",
            "HUB_WS_PORT=8765",
            "TRADEX_DATA=$(Join-Path $InstallRoot "data\tradex")"
        )
        if (-not [string]::IsNullOrWhiteSpace($terminalPath)) {
            $legacyTradeXEnvironment += "MT5_TERMINAL_PATH=$terminalPath"
        }
        Remove-ManagedService -Name $TradeXServiceName
        $legacyTradeXRemoved = $true
        Write-Host "Legacy standalone service '$TradeXServiceName' stopped and removed (now merged into '$ServiceName')."
    }

    # 若旧版 .NET 服务仍在运行，先停服再拉起 OpenOrdersNext（失败自动回滚）。
    if ($StopLegacy) {
        foreach ($legacyName in @("OpenOrders", "OpenOrders.Api")) {
            $legacy = Get-Service -Name $legacyName -ErrorAction SilentlyContinue
            if ($null -ne $legacy) {
                if ($legacy.Status -ne "Stopped") {
                    Stop-Service -Name $legacyName -Force
                    (Get-Service -Name $legacyName).WaitForStatus(
                        "Stopped",
                        [TimeSpan]::FromSeconds(30)
                    )
                }
                Set-Service -Name $legacyName -StartupType Disabled
                Write-Host "Legacy service '$legacyName' stopped and disabled."
                $script:LegacyStopped = $true
            }
        }
    }

    Remove-ManagedService -Name $ServiceName
    $serviceRemoved = $true
    if ($DesktopSession) {
        Stop-DesktopRunner -TaskName $DesktopTaskName -AppDirectory $appRoot
        $s0Mt5 = Get-CimInstance Win32_Process -Filter "Name='terminal64.exe'" -ErrorAction SilentlyContinue |
            Where-Object { $_.SessionId -eq 0 }
        foreach ($p in $s0Mt5) {
            Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
        }
    }

    if (Test-Path -LiteralPath $appRoot) {
        $appBackup = Join-Path $InstallRoot ("app.bak-" + (Get-Date -Format "yyyyMMddHHmmss"))
        Move-DirectoryWithRetry -Source $appRoot -Destination $appBackup
    }
    Move-DirectoryWithRetry -Source $stagedApp -Destination $appRoot

    Start-ConfiguredRuntime

    Wait-HttpReady `
        -Name $ServiceName `
        -Uri "http://127.0.0.1:$Port/" `
        -TimeoutSeconds 300 `
        -SkipServiceCheck:$DesktopSession

    Wait-HttpReady `
        -Name $ServiceName `
        -Uri "http://127.0.0.1:$Port/api/system/health" `
        -TimeoutSeconds 60 `
        -RequireTradeX `
        -SkipServiceCheck:$DesktopSession

    if ($null -ne $appBackup -and (Test-Path -LiteralPath $appBackup)) {
        Remove-Item -LiteralPath $appBackup -Recurse -Force -ErrorAction SilentlyContinue
    }
    # 新单服务验证通过后，再清理已淘汰的旧版独立 tradex 程序目录（data\tradex 保留不动）。
    if (Test-Path -LiteralPath $tradexRoot) {
        Remove-Item -LiteralPath $tradexRoot -Recurse -Force -ErrorAction SilentlyContinue
        Write-Host "Removed legacy standalone TradeX directory: $tradexRoot (preserved data\tradex)."
    }

    Write-Host "OpenOrdersNext (with embedded TradeX) deployed successfully."
    Write-Host "Background tasks enabled: $backgroundValue"
    Write-Host "Local URL: http://127.0.0.1:$Port/"
    Write-Host "Chart URL: http://127.0.0.1:$Port/tradex/"
}
catch {
    $hasAppBackup = ($null -ne $appBackup -and (Test-Path -LiteralPath $appBackup))
    if ($hasAppBackup) {
        Write-Host "OpenOrdersNext deployment failed; rolling back app directory..."
        try {
            Remove-ManagedService -Name $ServiceName
            if ($DesktopSession) {
                Stop-DesktopRunner -TaskName $DesktopTaskName -AppDirectory $appRoot
            }
        }
        catch {
        }
        try {
            if (Test-Path -LiteralPath $appRoot) {
                Remove-Item -LiteralPath $appRoot -Recurse -Force
            }
            Move-DirectoryWithRetry -Source $appBackup -Destination $appRoot
            if ($null -ne $openOrdersEnvironment -and (Test-Path -LiteralPath (Join-Path $appRoot "OpenOrdersNext.exe"))) {
                Start-ConfiguredRuntime
            }
        }
        catch {
            Write-Host "OpenOrdersNext app rollback warning: $($_.Exception.Message)"
        }
    }
    elseif ($serviceRemoved -and $null -ne $openOrdersEnvironment -and (Test-Path -LiteralPath (Join-Path $appRoot "OpenOrdersNext.exe"))) {
        Write-Host "OpenOrdersNext deployment failed before app swap completed; restoring previous service..."
        try {
            Remove-ManagedService -Name $ServiceName
            if ($DesktopSession) {
                Stop-DesktopRunner -TaskName $DesktopTaskName -AppDirectory $appRoot
            }
        }
        catch {
        }
        try {
            Start-ConfiguredRuntime
        }
        catch {
            Write-Host "OpenOrdersNext service restore warning: $($_.Exception.Message)"
        }
    }
    if ($legacyTradeXRemoved -and $null -ne $legacyTradeXEnvironment -and (Test-Path -LiteralPath (Join-Path $tradexRoot "TradeXHub.exe"))) {
        Write-Host "Restoring legacy standalone '$TradeXServiceName' service after failed cutover..."
        try {
            Install-ManagedService `
                -Name $TradeXServiceName `
                -ExecutablePath (Join-Path $tradexRoot "TradeXHub.exe") `
                -Parameters "" `
                -AppDirectory $tradexRoot `
                -DisplayName "TradeX Hub" `
                -Description "TradeX chart hub; loopback only, accessed through OpenOrdersNext" `
                -Environment $legacyTradeXEnvironment
        }
        catch {
            Write-Host "Legacy TradeXHub rollback warning: $($_.Exception.Message)"
        }
    }
    if ($script:LegacyStopped -and -not $hasAppBackup -and -not (Get-Service -Name $ServiceName -ErrorAction SilentlyContinue)) {
        Write-Host "Deployment failed after the legacy service was stopped; rolling back to the legacy service."
        foreach ($legacyName in @("OpenOrders", "OpenOrders.Api")) {
            try {
                $legacy = Get-Service -Name $legacyName -ErrorAction SilentlyContinue
                if ($null -ne $legacy) {
                    Set-Service -Name $legacyName -StartupType Automatic
                    if ($legacy.Status -ne "Running") {
                        Start-Service -Name $legacyName
                    }
                }
            }
            catch {
                Write-Host "Rollback for legacy service '$legacyName' failed: $($_.Exception.Message)"
            }
        }
    }
    throw
}
finally {
    if (Test-Path -LiteralPath $staging) {
        if ([System.IO.Path]::GetFullPath((Split-Path -Parent $staging)) -ne $parent) {
            throw "Refusing to remove a staging path outside the deployment parent."
        }
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}
