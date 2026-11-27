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
        if ($version -lt [Version]"3.11") {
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
            if ($LASTEXITCODE -eq 0 -and $output.Count -ge 2 -and [Version]$output[0] -ge [Version]"3.11") {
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
    Invoke-WebRequest `
        -Uri "https://www.python.org/ftp/python/3.12.8/python-3.12.8-amd64.exe" `
        -OutFile $installer `
        -UseBasicParsing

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

    $script:NssmPath = $stagedNssm
    Remove-ManagedService -Name $ServiceName
    Remove-ManagedService -Name $TradeXServiceName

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
    }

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

    $python = Find-Python
    if ($null -eq $python) {
        Write-Host "Python 3.11+ was not found; installing Python 3.12."
        Install-Python -DownloadDirectory $staging
        $python = Find-Python
    }
    if ($null -eq $python) {
        throw "Python 3.11+ is still unavailable after installation."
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
finally {
    if (Test-Path -LiteralPath $staging) {
        if ([System.IO.Path]::GetFullPath((Split-Path -Parent $staging)) -ne $parent) {
            throw "Refusing to remove a staging path outside the deployment parent."
        }
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}
