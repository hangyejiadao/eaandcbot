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

    [int]$StopTimeoutSeconds = 30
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

$parent = Split-Path -Parent $InstallRoot
New-Item -ItemType Directory -Force -Path $parent | Out-Null
New-Item -ItemType Directory -Force -Path $InstallRoot | Out-Null

$staging = Join-Path $parent ("OpenOrders-staging-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $staging | Out-Null

try {
    Expand-Archive -LiteralPath $PackageZip -DestinationPath $staging -Force

    $stagedWeb = Join-Path $staging "web"
    $stagedApi = Join-Path $staging "api"
    $stagedNssm = Join-Path $stagedWeb "nssm.exe"
    $stagedWebApp = Join-Path $stagedWeb "OpenOrders.exe"
    $stagedApiApp = Join-Path $stagedApi "OpenOrders.Api.exe"
    if (-not (Test-Path -LiteralPath $stagedNssm)) {
        throw "NSSM executable is missing from the Web package."
    }
    if (-not (Test-Path -LiteralPath $stagedWebApp)) {
        throw "OpenOrders.exe is missing from the Web package."
    }
    if (-not (Test-Path -LiteralPath $stagedApiApp)) {
        throw "OpenOrders.Api.exe is missing from the API package."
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

    Get-ChildItem -LiteralPath $InstallRoot -Force |
        Where-Object { $_.Name -notin @("App_Data", "logs") } |
        Remove-Item -Recurse -Force

    $webRoot = Join-Path $InstallRoot "Web"
    $apiRoot = Join-Path $InstallRoot "Api"
    New-Item -ItemType Directory -Force -Path $webRoot | Out-Null
    New-Item -ItemType Directory -Force -Path $apiRoot | Out-Null
    Copy-Item -Path (Join-Path $stagedWeb "*") -Destination $webRoot -Recurse -Force
    Copy-Item -Path (Join-Path $stagedApi "*") -Destination $apiRoot -Recurse -Force
    Copy-Item -LiteralPath $stagedNssm -Destination (Join-Path $InstallRoot "nssm.exe") -Force

    $script:NssmPath = Join-Path $InstallRoot "nssm.exe"
    $commonEnvironment = @(
        "ASPNETCORE_ENVIRONMENT=Production",
        "OpenOrders__DataDirectory=$appData",
        "OpenOrders__LogDirectory=$logs",
        "OpenOrdersApi__BaseUrl=http://127.0.0.1:35698/"
    )

    Install-OpenOrdersService `
        -Name $ApiServiceName `
        -ExecutablePath (Join-Path $apiRoot "OpenOrders.Api.exe") `
        -AppDirectory $apiRoot `
        -DisplayName "OpenOrders API" `
        -Description "OpenOrders DDD API and Swagger backend" `
        -Environment $commonEnvironment

    Install-OpenOrdersService `
        -Name $ServiceName `
        -ExecutablePath (Join-Path $webRoot "OpenOrders.exe") `
        -AppDirectory $webRoot `
        -DisplayName "OpenOrders Web" `
        -Description "OpenOrders Razor Pages frontend" `
        -Environment $commonEnvironment

    Write-Host "Services '$ApiServiceName' and '$ServiceName' are running from $InstallRoot."
}
finally {
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}