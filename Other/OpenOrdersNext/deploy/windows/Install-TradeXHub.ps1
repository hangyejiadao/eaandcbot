#requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageZip,

    [Parameter(Mandatory = $true)]
    [string]$InstallRoot,

    [string]$ServiceName = "TradeXHub",

    [ValidateRange(1, 65535)]
    [int]$HttpPort = 8770,

    [ValidateRange(1, 65535)]
    [int]$WsPort = 8765
)

$ErrorActionPreference = "Stop"

# TradeXHub 独立发版脚本（CI/CD 拆分后由 deploy-tradex 工作流调用）：
# 只更新 InstallRoot\tradex 与 TradeXHub Windows 服务，绝不停/不改 OpenOrdersNext
# 主服务、不覆盖正在被主服务占用的 nssm.exe、不动 data/logs/secrets/app。
# 更新或健康检查失败时自动回滚到上一版 tradex 并重新拉起服务。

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

function Find-Mt5Terminal {
    $runningTerminal = Get-Process terminal64 -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($null -ne $runningTerminal -and -not [string]::IsNullOrWhiteSpace($runningTerminal.Path)) {
        return $runningTerminal.Path
    }
    foreach ($searchRoot in @("C:\Program Files", "C:\Program Files (x86)")) {
        if (Test-Path $searchRoot) {
            $foundTerminal = Get-ChildItem -Path $searchRoot -Filter "terminal64.exe" -Recurse -Depth 2 -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($null -ne $foundTerminal) {
                return $foundTerminal.FullName
            }
        }
    }
    return $null
}

if (-not (Test-Path -LiteralPath $PackageZip)) {
    throw "TradeXHub package was not found: $PackageZip"
}

$InstallRoot = [System.IO.Path]::GetFullPath($InstallRoot).TrimEnd('\', '/')
if ($InstallRoot -eq [System.IO.Path]::GetPathRoot($InstallRoot).TrimEnd('\', '/')) {
    throw "InstallRoot must not be a drive root."
}

$parent = Split-Path -Parent $InstallRoot
New-Item -ItemType Directory -Force -Path $parent | Out-Null
New-Item -ItemType Directory -Force -Path $InstallRoot | Out-Null

$staging = Join-Path $parent ("TradeXHub-staging-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $staging | Out-Null

$tradexRoot = Join-Path $InstallRoot "tradex"
$tradexBackup = $null
$tradeXEnvironment = $null

try {
    Expand-Archive -LiteralPath $PackageZip -DestinationPath $staging -Force

    $stagedTradeX = Join-Path $staging "tradex"
    if (-not (Test-Path -LiteralPath (Join-Path $stagedTradeX "TradeXHub.exe"))) {
        if (Test-Path -LiteralPath (Join-Path $staging "TradeXHub.exe")) {
            $stagedTradeX = $staging
        } else {
            throw "TradeXHub package is missing TradeXHub.exe."
        }
    }

    # 共享 nssm.exe：若目标机已有 nssm.exe（可能正被运行中的 OpenOrdersNext 占用），
    # 直接复用而不覆盖，避免文件锁冲突。
    $installedNssm = Join-Path $InstallRoot "nssm.exe"
    $stagedNssm = Join-Path $staging "nssm.exe"
    if (-not (Test-Path -LiteralPath $installedNssm)) {
        if (-not (Test-Path -LiteralPath $stagedNssm)) {
            throw "nssm.exe is missing from both InstallRoot and deployment package."
        }
        Copy-Item -LiteralPath $stagedNssm -Destination $installedNssm -Force
    }
    $script:NssmPath = $installedNssm

    foreach ($dirName in @("data", "data\tradex", "logs")) {
        New-Item -ItemType Directory -Force -Path (Join-Path $InstallRoot $dirName) | Out-Null
    }

    # 在 staging 目录内先打好 Vela 图表署名隐藏补丁，再切换目录，缩短停服窗口。
    $velaHtml = Get-ChildItem -LiteralPath $stagedTradeX -Recurse -Filter "vela.html" -File |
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

    $terminalPath = Find-Mt5Terminal
    if ([string]::IsNullOrWhiteSpace($terminalPath)) {
        Write-Host "MT5 terminal64.exe not found; TradeXHub MT5 direct features stay unavailable."
    } else {
        Write-Host "MT5 terminal detected: $terminalPath"
    }

    $tradeXEnvironment = @(
        "LOCAL_MT5=1",
        "HUB_HTTP_PORT=$HttpPort",
        "HUB_WS_PORT=$WsPort",
        "TRADEX_DATA=$(Join-Path $InstallRoot "data\tradex")"
    )
    if (-not [string]::IsNullOrWhiteSpace($terminalPath)) {
        $tradeXEnvironment += "MT5_TERMINAL_PATH=$terminalPath"
    }

    Remove-ManagedService -Name $ServiceName

    if (Test-Path -LiteralPath $tradexRoot) {
        $tradexBackup = Join-Path $InstallRoot ("tradex.bak-" + (Get-Date -Format "yyyyMMddHHmmss"))
        Move-Item -LiteralPath $tradexRoot -Destination $tradexBackup
    }

    Move-Item -LiteralPath $stagedTradeX -Destination $tradexRoot

    Install-ManagedService `
        -Name $ServiceName `
        -ExecutablePath (Join-Path $tradexRoot "TradeXHub.exe") `
        -Parameters "" `
        -AppDirectory $tradexRoot `
        -DisplayName "TradeX Hub" `
        -Description "TradeX chart hub; loopback only, accessed through OpenOrdersNext" `
        -Environment $tradeXEnvironment

    Wait-HttpReady `
        -Name $ServiceName `
        -Uri "http://127.0.0.1:$HttpPort/api/status" `
        -TimeoutSeconds 120

    if ($null -ne $tradexBackup -and (Test-Path -LiteralPath $tradexBackup)) {
        Remove-Item -LiteralPath $tradexBackup -Recurse -Force -ErrorAction SilentlyContinue
    }

    Write-Host "TradeXHub deployed successfully to $tradexRoot (OpenOrdersNext untouched)."
}
catch {
    if ($null -ne $tradexBackup -and (Test-Path -LiteralPath $tradexBackup)) {
        Write-Host "TradeXHub deployment failed; rolling back to previous version..."
        try {
            Remove-ManagedService -Name $ServiceName
        }
        catch {
        }
        try {
            if (Test-Path -LiteralPath $tradexRoot) {
                Remove-Item -LiteralPath $tradexRoot -Recurse -Force
            }
            Move-Item -LiteralPath $tradexBackup -Destination $tradexRoot
            if ($null -ne $tradeXEnvironment -and (Test-Path -LiteralPath (Join-Path $tradexRoot "TradeXHub.exe"))) {
                Install-ManagedService `
                    -Name $ServiceName `
                    -ExecutablePath (Join-Path $tradexRoot "TradeXHub.exe") `
                    -Parameters "" `
                    -AppDirectory $tradexRoot `
                    -DisplayName "TradeX Hub" `
                    -Description "TradeX chart hub; loopback only, accessed through OpenOrdersNext" `
                    -Environment $tradeXEnvironment
            }
        }
        catch {
            Write-Host "TradeXHub rollback warning: $($_.Exception.Message)"
        }
    }
    throw
}
finally {
    if (Test-Path -LiteralPath $staging) {
        if ([System.IO.Path]::GetFullPath((Split-Path -Parent $staging)) -ne $parent) {
            throw "Refusing to remove a path outside the deployment parent."
        }
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}
