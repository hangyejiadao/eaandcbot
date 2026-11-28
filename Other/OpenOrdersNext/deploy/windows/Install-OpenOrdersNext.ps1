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

        [int]$TimeoutSeconds = 120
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
    Invoke-Nssm -Arguments @("set", $Name, "AppParameters", $Parameters)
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
        (Join-Path $stagedApp "openorders\web\app.py"),
        (Join-Path $stagedApp "frontend\dist\index.html"),
        (Join-Path $stagedApp "requirements.txt"),
        (Join-Path $stagedTradeX "hub\server.py"),
        (Join-Path $stagedTradeX "requirements.txt"),
        $stagedNssm
    )

    foreach ($file in $requiredFiles) {
        if (-not (Test-Path -LiteralPath $file)) {
            throw "Deployment package is missing required file: $file"
        }
    }

    # 先把包自带 Python 部署到位并验证核心依赖可导入；验证不过直接中止，
    # 此时还没有停任何服务，旧系统不受影响。
    $stagedPython = Join-Path $staging "python\python.exe"
    $script:UseBundledPython = Test-Path -LiteralPath $stagedPython
    if ($script:UseBundledPython) {
        $bundledRoot = Join-Path $InstallRoot "runtime\python"
        New-Item -ItemType Directory -Force -Path (Join-Path $InstallRoot "runtime") | Out-Null
        if (Test-Path -LiteralPath $bundledRoot) {
            Remove-Item -LiteralPath $bundledRoot -Recurse -Force
        }
        Copy-Item -LiteralPath (Join-Path $staging "python") -Destination $bundledRoot -Recurse -Force
        $bundledPython = Join-Path $bundledRoot "python.exe"
        # 自愈：把 ._pth 写成确定内容。嵌入式 Python 处于路径隔离模式：
        # 不读 PYTHONPATH、也不自动把脚本所在目录加入 sys.path，
        # 所以应用目录与 TradeX hub 目录必须显式写进 ._pth。
        $pthFile = Get-ChildItem $bundledRoot -Filter 'python*._pth' | Select-Object -First 1
        if ($null -ne $pthFile) {
            Set-Content -Path $pthFile.FullName -Encoding ASCII -Value @(
                "python312.zip",
                ".",
                "Lib\site-packages",
                (Join-Path $InstallRoot "app"),
                (Join-Path $InstallRoot "tradex"),
                (Join-Path $InstallRoot "tradex\hub"),
                "import site"
            )
        }
        & $bundledPython -c "import fastapi, uvicorn, numpy, pandas, pyarrow, websockets, MetaTrader5; print('Bundled Python OK')"
        if ($LASTEXITCODE -ne 0) {
            Write-Host "Bundled python sys.path:"
            & $bundledPython -c "import sys; [print(p) for p in sys.path]"
            if ($null -ne $pthFile) {
                Write-Host "pth file content:"
                Get-Content $pthFile.FullName | ForEach-Object { Write-Host $_ }
            }
            Write-Host "site-packages fastapi exists: $(Test-Path (Join-Path $bundledRoot 'Lib\site-packages\fastapi'))"
            Get-ChildItem (Join-Path $bundledRoot "Lib\site-packages") -ErrorAction SilentlyContinue | Select-Object -First 30 | ForEach-Object { Write-Host $_.Name }
            throw "The bundled Python runtime failed its import check; nothing was stopped."
        }
        $script:BundledPythonExe = $bundledPython
    }

    $script:NssmPath = $stagedNssm
    $script:LegacyStopped = $false
    Remove-ManagedService -Name $ServiceName
    Remove-ManagedService -Name $TradeXServiceName

    $preserved = @("runtime", "data", "logs", "secrets")
    foreach ($directoryName in $preserved) {
        New-Item -ItemType Directory -Force -Path (Join-Path $InstallRoot $directoryName) | Out-Null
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
    Copy-Item -LiteralPath $stagedTradeX -Destination $tradexRoot -Recurse -Force
    Copy-Item -LiteralPath $stagedNssm -Destination (Join-Path $InstallRoot "nssm.exe") -Force
    $script:NssmPath = Join-Path $InstallRoot "nssm.exe"

    # Python 运行时已在停服务之前部署并验证完毕（包自带嵌入式 Python 时）；
    # 没有自带运行时才回退到查找/安装系统 Python 的老路。
    if ($script:UseBundledPython) {
        Write-Host "Using the bundled Python runtime from the deployment package."
        $venvPython = $script:BundledPythonExe
    }
    else {
        $python = Find-Python
        if ($null -eq $python) {
            Write-Host "Python 3.10+ was not found; installing Python 3.12."
            Install-Python -DownloadDirectory $staging
            $python = Find-Python
        }
        if ($null -eq $python) {
            throw "Python 3.10+ is still unavailable after installation."
        }

        $runtimeRoot = Join-Path $InstallRoot "runtime"
        $venvPython = Join-Path $runtimeRoot "Scripts\python.exe"
        if (-not (Test-Path -LiteralPath $venvPython)) {
            & $python.Executable @($python.PrefixArguments) -m venv $runtimeRoot
            if ($LASTEXITCODE -ne 0) {
                throw "Failed to create the Python virtual environment."
            }
        }

        & $venvPython -m pip install --upgrade pip
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to update pip."
        }

        & $venvPython -m pip install `
            -r (Join-Path $appRoot "requirements.txt") `
            -r (Join-Path $tradexRoot "requirements.txt") `
            MetaTrader5
        if ($LASTEXITCODE -ne 0) {
            throw "Failed to install Python dependencies."
        }
    }

    # 注册服务前先按服务实际的导入方式验一遍：TradeX 的同级模块与主应用包都能导入，
    # 避免服务注册后才发现导入失败。
    & $venvPython -c "import layouts_store, openorders.web.app; print('Service import check OK')"
    if ($LASTEXITCODE -ne 0) {
        throw "Service import check failed (layouts_store / openorders.web.app)."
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

    $openOrdersEnvironment = @(
        "OPENORDERS_DB=$DatabasePath",
        "OPENORDERS_LOG_DB=$LogDatabasePath",
        "OPENORDERS_SIDECAR_DB=$(Join-Path $InstallRoot "data\openorders-next.db")",
        "OPENORDERS_FRONTEND_DIR=$(Join-Path $appRoot "frontend\dist")",
        "OPENORDERS_HOST=0.0.0.0",
        "OPENORDERS_PORT=$Port",
        "OPENORDERS_ADMIN_PASSWORD=$adminPassword",
        "OPENORDERS_BACKGROUND_ENABLED=$backgroundValue",
        "PYTHONPATH=$appRoot"
    )

    $tradeXEnvironment = @(
        "LOCAL_MT5=1",
        "HUB_HTTP_PORT=8770",
        "HUB_WS_PORT=8765",
        "PYTHONPATH=$tradexRoot"
    )

    Install-ManagedService `
        -Name $TradeXServiceName `
        -ExecutablePath $venvPython `
        -Parameters ('"' + (Join-Path $tradexRoot "hub\server.py") + '"') `
        -AppDirectory $tradexRoot `
        -DisplayName "TradeX Hub" `
        -Description "TradeX chart hub; loopback only, accessed through OpenOrdersNext" `
        -Environment $tradeXEnvironment

    Wait-HttpReady `
        -Name $TradeXServiceName `
        -Uri "http://127.0.0.1:8770/api/status" `
        -TimeoutSeconds 120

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
        -ExecutablePath $venvPython `
        -Parameters "-m openorders.web.app" `
        -AppDirectory $appRoot `
        -DisplayName "OpenOrdersNext" `
        -Description "OpenOrders Python and Vue migration preview" `
        -Environment $openOrdersEnvironment

    Wait-HttpReady `
        -Name $ServiceName `
        -Uri "http://127.0.0.1:$Port/" `
        -TimeoutSeconds 120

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
