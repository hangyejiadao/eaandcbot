#requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageZip,

    [Parameter(Mandatory = $true)]
    [string]$InstallRoot,

    [string]$ServiceName = "OpenOrdersNext",

    [string]$TradeXServiceName = "TradeXHub",

    [string]$DatabasePath = "C:\Apps\OpenOrders\App_Data\OpenOrders.db",

    [string]$LogDatabasePath = "C:\Apps\OpenOrders\logs\serilog-log.db",

    [ValidateRange(1, 65535)]
    [int]$Port = 8899,

    [switch]$EnableBackground,

    [switch]$StopLegacy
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

function Wait-HttpReady {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [Parameter(Mandatory = $true)]
        [uri]$Uri,

        [int]$TimeoutSeconds = 300
    )

    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    while ($timer.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $service = Get-Service -Name $Name -ErrorAction Stop
        if ($service.Status -eq "Stopped") {
            throw "Service '$Name' stopped before HTTP readiness was confirmed."
        }

        try {
            $response = Invoke-WebRequest `
                -Uri $Uri `
                -UseBasicParsing `
                -TimeoutSec 5 `
                -ErrorAction Stop
            if ([int]$response.StatusCode -eq 200 -and
                $service.Status -eq "Running") {
                Write-Host "Service '$Name' is HTTP ready at $Uri."
                return
            }
        }
        catch {
        }

        Start-Sleep -Seconds 2
    }

    throw "Service '$Name' did not become HTTP ready within $TimeoutSeconds seconds."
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

if (-not (Test-Path -LiteralPath $DatabasePath)) {
    throw "Existing OpenOrders database was not found: $DatabasePath"
}

$InstallRoot = [System.IO.Path]::GetFullPath($InstallRoot).TrimEnd('\', '/')
if ($InstallRoot -eq [System.IO.Path]::GetPathRoot($InstallRoot).TrimEnd('\', '/')) {
    throw "InstallRoot must not be a drive root."
}

$parent = Split-Path -Parent $InstallRoot
New-Item -ItemType Directory -Force -Path $parent | Out-Null
New-Item -ItemType Directory -Force -Path $InstallRoot | Out-Null

$staging = Join-Path $parent ("OpenOrdersNext-staging-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $staging | Out-Null

try {
    Expand-Archive -LiteralPath $PackageZip -DestinationPath $staging -Force

    $stagedApp = Join-Path $staging "app"
    $stagedTradeX = Join-Path $staging "tradex"
    $stagedNssm = Join-Path $staging "nssm.exe"
    $requiredFiles = @(
        (Join-Path $stagedApp "OpenOrdersNext.exe"),
        $stagedNssm
    )

    foreach ($file in $requiredFiles) {
        if (-not (Test-Path -LiteralPath $file)) {
            throw "Deployment package is missing required file: $file"
        }
    }

    # 前后端 CI/CD 拆分后，后端包不再带前端 dist：包里没有时保留
    # 已安装的前端（下面清目录前先复制保全、装完再放回）；包里有
    # 就照旧装包里的。两边都没有说明是首次安装，缺前端直接报错。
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

    # 后端 CI/CD 拆分后，后端包不再带 TradeXHub（部署口径是 TradeX
    # untouched）：包里没有时保留已安装的 tradex（下面清目录前先复制
    # 保全、装完再放回，hub 服务不卸载、不重启）；包里有就照旧装包
    # 里的。两边都没有说明是首次安装，缺 hub 直接报错。
    $stagedTradeXExe = Join-Path $stagedTradeX "TradeXHub.exe"
    $installedTradeXExe = Join-Path $InstallRoot "tradex\TradeXHub.exe"
    $keepInstalledTradeX = $false
    if (-not (Test-Path -LiteralPath $stagedTradeXExe)) {
        if (Test-Path -LiteralPath $installedTradeXExe) {
            $keepInstalledTradeX = $true
            Write-Host "Package has no TradeXHub; keeping the installed TradeX hub untouched."
        }
        else {
            $hubService = Get-Service -Name $TradeXServiceName `
                -ErrorAction SilentlyContinue
            if ($null -ne $hubService `
                -and $hubService.Status -eq "Running") {
                $keepInstalledTradeX = $true
                Write-Warning "TradeXHub.exe is missing from disk but the TradeXHub service is running; keeping it untouched. Deploy a full package later to restore the hub files."
            }
            else {
                throw "Deployment package has no TradeXHub and none is installed yet; deploy the full package first."
            }
        }
    }

    # 部署包是 PyInstaller 打好的 exe（自带运行时），服务器不需要 Python。

    $script:NssmPath = $stagedNssm
    $script:LegacyStopped = $false
    Remove-ManagedService -Name $ServiceName
    if (-not $keepInstalledTradeX) {
        Remove-ManagedService -Name $TradeXServiceName
    }

    $preserved = @("data", "logs", "secrets")
    if ($keepInstalledTradeX) {
        # tradex 整目录与根目录的 nssm.exe 都被运行中的 hub 服务
        # 占用（hub 的宿主进程就是 InstallRoot 下的 nssm.exe 在跑），
        # 清理时一律跳过，否则 Remove-Item 必然被拒绝。
        $preserved += "tradex"
        $preserved += "nssm.exe"
    }
    foreach ($directoryName in $preserved) {
        New-Item -ItemType Directory -Force -Path (Join-Path $InstallRoot $directoryName) | Out-Null
    }

    $preservedFrontend = $null
    if ($keepInstalledFrontend) {
        $preservedFrontend = Join-Path $staging "preserved-frontend"
        Copy-Item -LiteralPath (Join-Path $InstallRoot "app\frontend") `
            -Destination $preservedFrontend -Recurse -Force
    }

    foreach ($item in (Get-ChildItem -LiteralPath $InstallRoot -Force)) {
        if ($item.Name -in $preserved) {
            continue
        }
        if (-not $item.FullName.StartsWith(
            $InstallRoot + '\',
            [StringComparison]::OrdinalIgnoreCase
        )) {
            throw "Refusing to remove a path outside InstallRoot."
        }
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
    }

    $appRoot = Join-Path $InstallRoot "app"
    $tradexRoot = Join-Path $InstallRoot "tradex"
    Copy-Item -LiteralPath $stagedApp -Destination $appRoot -Recurse -Force
    if ($null -ne $preservedFrontend) {
        Copy-Item -LiteralPath $preservedFrontend `
            -Destination (Join-Path $appRoot "frontend") -Recurse -Force
        Write-Host "Installed frontend restored from the preserved copy."
    }
    if ($keepInstalledTradeX) {
        Write-Host "TradeX directory left untouched."
    }
    else {
        Copy-Item -LiteralPath $stagedTradeX -Destination $tradexRoot -Recurse -Force
    }

    # TradeX 图表左下角的 Vela 引擎标记（attribution）：给装机后的 vela.html 注入一段 CSS 隐藏。
    # 图表级与工作区级两个标记元素（.vela-attribution / .vela-attribution-custom）一并盖住；
    # 上游源码不动，补丁随每次部署重新打；锚点不存在或已打过补丁时自动跳过，不让装机失败。
    $velaHtml = Get-ChildItem -LiteralPath $tradexRoot -Recurse -Filter "vela.html" -File |
        Select-Object -First 1
    if ($velaHtml) {
        $velaText = [System.IO.File]::ReadAllText($velaHtml.FullName)
        if (-not $velaText.Contains("OO_HIDE_ATTRIBUTION") -and $velaText.Contains("</head>")) {
            $velaStyle = "<style id=`"oo-hide-attribution`">.vela-attribution,.vela-attribution-custom{display:none!important}</style> <!-- OO_HIDE_ATTRIBUTION -->`n</head>"
            $velaText = $velaText.Replace("</head>", $velaStyle)
            $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
            [System.IO.File]::WriteAllText($velaHtml.FullName, $velaText, $utf8NoBom)
            Write-Host "Patched vela.html: Vela chart attribution hidden (CSS)."
        }
    }

    if (-not $keepInstalledTradeX) {
        Copy-Item -LiteralPath $stagedNssm -Destination (Join-Path $InstallRoot "nssm.exe") -Force
    }
    $script:NssmPath = Join-Path $InstallRoot "nssm.exe"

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
    # 必须把 terminal64.exe 的完整路径显式写进两个服务的环境变量。
    # 顺序:正在运行的 terminal64 进程 -> Program Files 下两层内搜索。
    $terminalPath = $null
    $runningTerminal = Get-Process terminal64 -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $runningTerminal -and -not [string]::IsNullOrWhiteSpace($runningTerminal.Path)) {
        $terminalPath = $runningTerminal.Path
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
    if ([string]::IsNullOrWhiteSpace($terminalPath)) {
        Write-Host "MT5 terminal64.exe not found; MT5 direct features stay unavailable."
    } else {
        Write-Host "MT5 terminal detected: $terminalPath"
    }

    $openOrdersEnvironment = @(
        "OPENORDERS_DB=$DatabasePath",
        "OPENORDERS_LOG_DB=$LogDatabasePath",
        "OPENORDERS_SIDECAR_DB=$(Join-Path $InstallRoot "data\openorders-next.db")",
        "OPENORDERS_FRONTEND_DIR=$(Join-Path $appRoot "frontend\dist")",
        "OPENORDERS_HOST=0.0.0.0",
        "OPENORDERS_PORT=$Port",
        "OPENORDERS_ADMIN_PASSWORD=$adminPassword",
        "OPENORDERS_BACKGROUND_ENABLED=$backgroundValue"
    )

    $tradeXEnvironment = @(
        "LOCAL_MT5=1",
        "HUB_HTTP_PORT=8770",
        "HUB_WS_PORT=8765",
        "TRADEX_DATA=$(Join-Path $InstallRoot "data\tradex")"
    )

    if (-not [string]::IsNullOrWhiteSpace($terminalPath)) {
        $openOrdersEnvironment += "OPENORDERS_MT5_TERMINAL_PATH=$terminalPath"
        $tradeXEnvironment += "MT5_TERMINAL_PATH=$terminalPath"
    }

    if (-not $keepInstalledTradeX) {
    Install-ManagedService `
        -Name $TradeXServiceName `
        -ExecutablePath (Join-Path $tradexRoot "TradeXHub.exe") `
        -Parameters "" `
        -AppDirectory $tradexRoot `
        -DisplayName "TradeX Hub" `
        -Description "TradeX chart hub; loopback only, accessed through OpenOrdersNext" `
        -Environment $tradeXEnvironment

    Wait-HttpReady `
        -Name $TradeXServiceName `
        -Uri "http://127.0.0.1:8770/api/status" `
        -TimeoutSeconds 300
    }

    # TradeX 已确认能跑起来之后才停旧系统；停服之后任何一步失败，
    # catch 里会自动把旧系统重新拉起来回滚。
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
            }
        }
        $script:LegacyStopped = $true
    }

    Install-ManagedService `
        -Name $ServiceName `
        -ExecutablePath (Join-Path $appRoot "OpenOrdersNext.exe") `
        -Parameters "" `
        -AppDirectory $appRoot `
        -DisplayName "OpenOrdersNext" `
        -Description "OpenOrders Python and Vue migration preview" `
        -Environment $openOrdersEnvironment

    Wait-HttpReady `
        -Name $ServiceName `
        -Uri "http://127.0.0.1:$Port/" `
        -TimeoutSeconds 300

    Write-Host "OpenOrdersNext deployed successfully."
    Write-Host "Background tasks enabled: $backgroundValue"
    Write-Host "Local URL: http://127.0.0.1:$Port/"
}
catch {
    if ($script:LegacyStopped) {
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
