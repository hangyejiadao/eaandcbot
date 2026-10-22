#requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageZip,

    [Parameter(Mandatory = $true)]
    [string]$InstallRoot,

    [Parameter(Mandatory = $true)]
    [string]$ServiceName,

    [string]$ApiServiceName = "OpenOrders.Api",

    [ValidateRange(1, 600)]
    [int]$StopTimeoutSeconds = 30,

    [ValidateRange(1, 600)]
    [int]$StartupTimeoutSeconds = 90,

    [uri]$HealthCheckUri = "http://127.0.0.1:35697/api/system/health"
)

$ErrorActionPreference = "Stop"

function Invoke-Nssm {
    param(
        [Parameter(Mandatory = $true)]
        [string[]]$Arguments
    )

    & $script:NssmPath @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "NSSM failed with exit code ${LASTEXITCODE} while applying service configuration."
    }
}

function Stop-OpenOrdersService {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name
    )

    $service = Get-Service -Name $Name -ErrorAction SilentlyContinue
    if ($null -eq $service) {
        return $false
    }

    if ($service.Status -ne "Stopped") {
        Stop-Service -Name $Name -Force
        (Get-Service -Name $Name).WaitForStatus(
            "Stopped",
            [TimeSpan]::FromSeconds($StopTimeoutSeconds)
        )
    }

    return $true
}

function Wait-OpenOrdersReady {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [Parameter(Mandatory = $true)]
        [uri]$Uri,

        [Parameter(Mandatory = $true)]
        [int]$TimeoutSeconds
    )

    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $consecutiveSuccesses = 0
    while ($timer.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        $service = Get-Service -Name $Name -ErrorAction Stop
        if ($service.Status -eq "Stopped") {
            throw "Service '$Name' stopped before HTTP readiness was confirmed."
        }

        try {
            $response = Invoke-WebRequest -Uri $Uri -UseBasicParsing -TimeoutSec 5 -ErrorAction Stop
            $health = ConvertFrom-Json -InputObject $response.Content -ErrorAction Stop
            if ([int]$response.StatusCode -eq 200 -and
                $health.status -eq "ok" -and
                $service.Status -eq "Running") {
                $consecutiveSuccesses++
                if ($consecutiveSuccesses -ge 3) {
                    Write-Host "Service '$Name' passed consecutive HTTP readiness checks."
                    return
                }
            }
            else {
                $consecutiveSuccesses = 0
            }
        }
        catch {
            $consecutiveSuccesses = 0
        }

        Start-Sleep -Seconds 2
    }

    throw "Service '$Name' did not become HTTP ready within $TimeoutSeconds seconds."
}

function Get-DeploymentDatabaseFiles {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Root
    )

    $databaseExtensions = @(".db", ".db-wal", ".db-shm", ".db-journal", ".sqlite", ".sqlite3")
    return @(
        Get-ChildItem -LiteralPath $Root -Recurse -File -Force |
            Where-Object { $databaseExtensions -contains $_.Extension }
    )
}

function Install-OpenOrdersService {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Name,

        [Parameter(Mandatory = $true)]
        [string]$ExecutablePath,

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
    Invoke-Nssm -Arguments @("set", $Name, "AppDirectory", $AppDirectory)
    Invoke-Nssm -Arguments @("set", $Name, "DisplayName", $DisplayName)
    Invoke-Nssm -Arguments @("set", $Name, "Description", $Description)
    Invoke-Nssm -Arguments @("set", $Name, "Start", "SERVICE_AUTO_START")
    Invoke-Nssm -Arguments @("set", $Name, "AppExit", "Default", "Restart")
    Invoke-Nssm -Arguments @("set", $Name, "AppRestartDelay", "5000")
    Invoke-Nssm -Arguments @("set", $Name, "AppStdout", (Join-Path $InstallRoot "logs\$Name-out.log"))
    Invoke-Nssm -Arguments @("set", $Name, "AppStderr", (Join-Path $InstallRoot "logs\$Name-err.log"))
    Invoke-Nssm -Arguments @("set", $Name, "AppRotateFiles", "1")
    Invoke-Nssm -Arguments @("set", $Name, "AppRotateOnline", "1")
    Invoke-Nssm -Arguments @("set", $Name, "AppRotateBytes", "10485760")
    Invoke-Nssm -Arguments (@("set", $Name, "AppEnvironmentExtra") + $Environment)

    Start-Service -Name $Name
    (Get-Service -Name $Name).WaitForStatus(
        "Running",
        [TimeSpan]::FromSeconds($StopTimeoutSeconds)
    )
}

if (-not (Test-Path -LiteralPath $PackageZip)) {
    throw "Deployment package was not found: $PackageZip"
}

$InstallRoot = [System.IO.Path]::GetFullPath($InstallRoot).TrimEnd('\', '/')
if ($InstallRoot -eq [System.IO.Path]::GetPathRoot($InstallRoot).TrimEnd('\', '/')) {
    throw "InstallRoot must not be a drive root."
}
$parent = Split-Path -Parent $InstallRoot
New-Item -ItemType Directory -Force -Path $parent | Out-Null
New-Item -ItemType Directory -Force -Path $InstallRoot | Out-Null

$staging = Join-Path $parent ("OpenOrders-staging-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $staging | Out-Null

try {
    Expand-Archive -LiteralPath $PackageZip -DestinationPath $staging -Force

    $stagedWeb = Join-Path $staging "web"
    $stagedNssm = Join-Path $stagedWeb "nssm.exe"
    $stagedWebApp = Join-Path $stagedWeb "OpenOrders.exe"
    if (-not (Test-Path -LiteralPath $stagedNssm)) {
        throw "NSSM executable is missing from the Web package."
    }
    if (-not (Test-Path -LiteralPath $stagedWebApp)) {
        throw "OpenOrders.exe is missing from the Web package."
    }

    $settingsPath = Join-Path $stagedWeb "appsettings.Production.json"
    try {
        $settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 |
            ConvertFrom-Json -ErrorAction Stop
    }
    catch {
        throw "The package must include valid appsettings.Production.json; existing services have not been stopped."
    }
    if ($settings -isnot [pscustomobject] -or
        [string]::IsNullOrWhiteSpace($settings.Authentication.UserName) -or
        [string]::IsNullOrWhiteSpace($settings.Authentication.Password)) {
        throw "Production authentication settings are missing; existing services have not been stopped."
    }

    if (Test-Path -LiteralPath (Join-Path $stagedWeb "App_Data")) {
        throw "The package must not contain App_Data; existing services have not been stopped."
    }
    $stagedDatabaseFiles = @(Get-DeploymentDatabaseFiles -Root $stagedWeb)
    if ($stagedDatabaseFiles.Count -gt 0) {
        throw "The package must not contain database files; existing services have not been stopped."
    }

    $script:NssmPath = $stagedNssm
    $webExists = Stop-OpenOrdersService -Name $ServiceName
    $apiExists = Stop-OpenOrdersService -Name $ApiServiceName
    if ($webExists) {
        Invoke-Nssm -Arguments @("remove", $ServiceName, "confirm")
    }
    if ($apiExists) {
        Invoke-Nssm -Arguments @("remove", $ApiServiceName, "confirm")
    }

    $appData = Join-Path $InstallRoot "App_Data"
    $logs = Join-Path $InstallRoot "logs"
    New-Item -ItemType Directory -Force -Path $appData | Out-Null
    New-Item -ItemType Directory -Force -Path $logs | Out-Null

    foreach ($item in (Get-ChildItem -LiteralPath $InstallRoot -Force)) {
        if ($item.Name -in @("App_Data", "logs")) {
            continue
        }
        if (-not $item.FullName.StartsWith($InstallRoot + '\', [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing to remove a path outside InstallRoot."
        }
        Remove-Item -LiteralPath $item.FullName -Recurse -Force
    }

    $webRoot = Join-Path $InstallRoot "Web"
    New-Item -ItemType Directory -Force -Path $webRoot | Out-Null
    Copy-Item -Path (Join-Path $stagedWeb "*") -Destination $webRoot -Recurse -Force
    Copy-Item -LiteralPath $stagedNssm -Destination (Join-Path $InstallRoot "nssm.exe") -Force

    $script:NssmPath = Join-Path $InstallRoot "nssm.exe"
    $commonEnvironment = @(
        "ASPNETCORE_ENVIRONMENT=Production",
        "OpenOrders__DataDirectory=$appData",
        "OpenOrders__LogDirectory=$logs"
    )

    Install-OpenOrdersService `
        -Name $ServiceName `
        -ExecutablePath (Join-Path $webRoot "OpenOrders.exe") `
        -AppDirectory $webRoot `
        -DisplayName "OpenOrders Web" `
        -Description "OpenOrders pages, controllers and background tasks" `
        -Environment $commonEnvironment

    Wait-OpenOrdersReady -Name $ServiceName -Uri $HealthCheckUri -TimeoutSeconds $StartupTimeoutSeconds
    Write-Host "Service '$ServiceName' is HTTP ready from $InstallRoot."
}
catch {
    Write-Warning "Deployment failed. Inspect protected server logs under '$InstallRoot\logs': $ServiceName-err.log, $ServiceName-out.log and web-log-*.txt."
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
