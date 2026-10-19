#requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageZip,

    [Parameter(Mandatory = $true)]
    [string]$InstallRoot,

    [Parameter(Mandatory = $true)]
    [string]$ServiceName,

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
        throw "NSSM failed with exit code ${LASTEXITCODE}: $($Arguments -join ' ')"
    }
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

    $stagedNssm = Join-Path $staging "nssm.exe"
    $stagedApp = Join-Path $staging "OpenOrders.exe"
    if (-not (Test-Path -LiteralPath $stagedNssm)) {
        throw "NSSM executable is missing from the package."
    }
    if (-not (Test-Path -LiteralPath $stagedApp)) {
        throw "OpenOrders.exe is missing from the package."
    }

    $script:NssmPath = Join-Path $InstallRoot "nssm.exe"

    $service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if ($null -ne $service -and $service.Status -ne "Stopped") {
        Stop-Service -Name $ServiceName -Force
        (Get-Service -Name $ServiceName).WaitForStatus(
            "Stopped",
            [TimeSpan]::FromSeconds($StopTimeoutSeconds)
        )
    }

    if ($null -ne $service) {
        Invoke-Nssm @("remove", $ServiceName, "confirm")
    }

    $appData = Join-Path $InstallRoot "App_Data"
    $logs = Join-Path $InstallRoot "logs"
    New-Item -ItemType Directory -Force -Path $appData | Out-Null
    New-Item -ItemType Directory -Force -Path $logs | Out-Null

    Get-ChildItem -LiteralPath $InstallRoot -Force |
        Where-Object { $_.Name -notin @("App_Data", "logs") } |
        Remove-Item -Recurse -Force

    Copy-Item -Path (Join-Path $staging "*") -Destination $InstallRoot -Recurse -Force

    $script:NssmPath = Join-Path $InstallRoot "nssm.exe"
    $environment = @("ASPNETCORE_ENVIRONMENT=Production")

    Invoke-Nssm @("install", $ServiceName, (Join-Path $InstallRoot "OpenOrders.exe"))
    Invoke-Nssm @("set", $ServiceName, "AppDirectory", $InstallRoot)
    Invoke-Nssm @("set", $ServiceName, "DisplayName", "OpenOrders")
    Invoke-Nssm @("set", $ServiceName, "Description", "OpenOrders ASP.NET Core application")
    Invoke-Nssm @("set", $ServiceName, "Start", "SERVICE_AUTO_START")
    Invoke-Nssm @("set", $ServiceName, "AppExit", "Default", "Restart")
    Invoke-Nssm @("set", $ServiceName, "AppRestartDelay", "5000")
    Invoke-Nssm @("set", $ServiceName, "AppStdout", (Join-Path $logs "nssm-out.log"))
    Invoke-Nssm @("set", $ServiceName, "AppStderr", (Join-Path $logs "nssm-err.log"))
    Invoke-Nssm @("set", $ServiceName, "AppRotateFiles", "1")
    Invoke-Nssm @("set", $ServiceName, "AppRotateOnline", "1")
    Invoke-Nssm @("set", $ServiceName, "AppRotateBytes", "10485760")
    Invoke-Nssm @("set", $ServiceName, "AppEnvironmentExtra", $environment)

    Start-Service -Name $ServiceName
    (Get-Service -Name $ServiceName).WaitForStatus(
        "Running",
        [TimeSpan]::FromSeconds($StopTimeoutSeconds)
    )

    Write-Host "Service '$ServiceName' is running from $InstallRoot."
}
finally {
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}
