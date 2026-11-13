#requires -Version 7.0

$ErrorActionPreference = "Stop"
$deployRoot = Split-Path -Parent $PSScriptRoot
$writer = Join-Path $deployRoot "write-production-settings.ps1"
$installer = Join-Path $deployRoot "install-service.ps1"
$temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("OpenOrders-tests-" + [guid]::NewGuid().ToString("N"))
$previousSettings = $env:APPSETTINGS_PRODUCTION_JSON
New-Item -ItemType Directory -Path $temporaryRoot | Out-Null

function Assert-True {
    param([bool]$Condition, [string]$Message)
    if (-not $Condition) {
        throw $Message
    }
}

function Assert-Fails {
    param([scriptblock]$Action, [string]$ExpectedMessage)
    $failure = $null
    try {
        & $Action
    }
    catch {
        $failure = $_.Exception.Message
    }
    Assert-True ($null -ne $failure) "Expected an operation to fail."
    Assert-True ($failure.Contains($ExpectedMessage)) "The operation returned an unexpected error."
    Assert-True (-not $failure.Contains("sentinel-secret")) "An error exposed a secret."
}

try {
    $output = Join-Path $temporaryRoot "settings.json"
    $notice = [string][char]0x4ea4 + [char]0x6613
    $env:APPSETTINGS_PRODUCTION_JSON = @{
        TradeSettings = @{ Notice = $notice }
    } | ConvertTo-Json -Depth 5
    & $writer -OutputPath $output
    $bytes = [System.IO.File]::ReadAllBytes($output)
    Assert-True (-not ($bytes[0] -eq 0xef -and $bytes[1] -eq 0xbb -and $bytes[2] -eq 0xbf)) "Settings must use UTF-8 without BOM."
    $settings = Get-Content -LiteralPath $output -Raw -Encoding UTF8 | ConvertFrom-Json
    Assert-True ($settings.TradeSettings.Notice -eq $notice) "Settings must preserve Unicode."

    $env:APPSETTINGS_PRODUCTION_JSON = '{"TradeSettings":{"Notice' + [char]0x201c + ':"sentinel-secret"}}'
    Assert-Fails { & $writer -OutputPath $output } "must be valid JSON"
    $settings = Get-Content -LiteralPath $output -Raw -Encoding UTF8 | ConvertFrom-Json
    Assert-True ($settings.TradeSettings.Notice -eq $notice) "Invalid input must not overwrite existing settings."
    $env:APPSETTINGS_PRODUCTION_JSON = '{"TradeSettings":{"Notice":"no-authentication-section"}}'
    & $writer -OutputPath $output
    $settingsWithoutAuthentication = Get-Content -LiteralPath $output -Raw -Encoding UTF8 | ConvertFrom-Json
    Assert-True ($settingsWithoutAuthentication.TradeSettings.Notice -eq "no-authentication-section") "Settings without an Authentication section must be accepted."
    $env:APPSETTINGS_PRODUCTION_JSON = ""
    Assert-Fails { & $writer -OutputPath $output } "Missing GitHub Actions secret"

    $tokens = $null
    $parseErrors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($installer, [ref]$tokens, [ref]$parseErrors)
    Assert-True ($parseErrors.Count -eq 0) "Installer must parse without errors."
    $readyFunction = $ast.Find({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq "Wait-OpenOrdersReady" }, $true)
    . ([scriptblock]::Create($readyFunction.Extent.Text))
    $databaseFunction = $ast.Find({ param($node) $node -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -eq "Get-DeploymentDatabaseFiles" }, $true)
    Assert-True ($null -ne $databaseFunction) "Installer must define Get-DeploymentDatabaseFiles."
    . ([scriptblock]::Create($databaseFunction.Extent.Text))

    $cleanScan = Join-Path $temporaryRoot "clean-scan"
    New-Item -ItemType Directory -Path $cleanScan -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $cleanScan "OpenOrders.dll"), "test")
    [System.IO.File]::WriteAllText((Join-Path $cleanScan "OpenOrders.deps.json"), "test")
    Assert-True (@(Get-DeploymentDatabaseFiles -Root $cleanScan).Count -eq 0) "A clean directory must not report database files."
    [System.IO.File]::WriteAllText((Join-Path $cleanScan "OpenOrders.db"), "test")
    Assert-True (@(Get-DeploymentDatabaseFiles -Root $cleanScan).Count -eq 1) "Database files must be detected."
    Remove-Item -LiteralPath (Join-Path $cleanScan "OpenOrders.db") -Force
    [System.IO.File]::WriteAllText((Join-Path $cleanScan "OpenOrders.db-wal"), "test")
    Assert-True (@(Get-DeploymentDatabaseFiles -Root $cleanScan).Count -eq 1) "SQLite sidecar files must be detected."

    function Get-Service { param($Name, $ErrorAction) [pscustomobject]@{ Status = $script:serviceStatus } }
    function Start-Sleep { param($Seconds) }
    function Invoke-WebRequest {
        param($Uri, [switch]$UseBasicParsing, $TimeoutSec, $ErrorAction)
        $script:requestCount++
        if ($script:responseMode -eq "intermittent" -and $script:requestCount -eq 2) {
            throw "Connection reset."
        }
        if ($script:responseMode -eq "unhealthy") {
            return [pscustomobject]@{ StatusCode = 200; Content = '{"status":"error"}' }
        }
        return [pscustomobject]@{ StatusCode = 200; Content = '{"status":"ok"}' }
    }

    $script:serviceStatus = "Running"
    $script:responseMode = "healthy"
    $script:requestCount = 0
    Wait-OpenOrdersReady -Name "Test" -Uri "http://127.0.0.1/health" -TimeoutSeconds 2
    Assert-True ($script:requestCount -eq 3) "Readiness must require three consecutive successes."
    $script:responseMode = "intermittent"
    $script:requestCount = 0
    Wait-OpenOrdersReady -Name "Test" -Uri "http://127.0.0.1/health" -TimeoutSeconds 2
    Assert-True ($script:requestCount -eq 5) "Readiness must reset its success count after a failure."
    $script:responseMode = "unhealthy"
    Assert-Fails { Wait-OpenOrdersReady -Name "Test" -Uri "http://127.0.0.1/health" -TimeoutSeconds 1 } "did not become HTTP ready"
    $script:serviceStatus = "Stopped"
    Assert-Fails { Wait-OpenOrdersReady -Name "Test" -Uri "http://127.0.0.1/health" -TimeoutSeconds 1 } "stopped before HTTP readiness"

    $packageRoot = Join-Path $temporaryRoot "package"
    $web = Join-Path $packageRoot "web"
    New-Item -ItemType Directory -Path $web -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $web "nssm.exe"), "test")
    [System.IO.File]::WriteAllText((Join-Path $web "OpenOrders.exe"), "test")
    [System.IO.File]::WriteAllText((Join-Path $web "appsettings.Production.json"), '{"Password":sentinel-secret}')
    $zip = Join-Path $temporaryRoot "invalid.zip"
    Compress-Archive -Path $web -DestinationPath $zip
    $script:stopCalled = $false
    function Stop-Service { param($Name, [switch]$Force) $script:stopCalled = $true }
    Assert-Fails { & $installer -PackageZip $zip -InstallRoot (Join-Path $temporaryRoot "app") -ServiceName "Test" -WarningAction SilentlyContinue } "existing services have not been stopped"
    Assert-True (-not $script:stopCalled) "Invalid settings must not stop the existing service."

    $databasePackage = Join-Path $temporaryRoot "database-package"
    $databaseWeb = Join-Path $databasePackage "web"
    New-Item -ItemType Directory -Path (Join-Path $databaseWeb "App_Data") -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $databaseWeb "nssm.exe"), "test")
    [System.IO.File]::WriteAllText((Join-Path $databaseWeb "OpenOrders.exe"), "test")
    [System.IO.File]::WriteAllText((Join-Path $databaseWeb "appsettings.Production.json"), '{"TradeSettings":{"Notice":"test"}}')
    [System.IO.File]::WriteAllText((Join-Path $databaseWeb "App_Data\OpenOrders.db"), "test")
    $databaseZip = Join-Path $temporaryRoot "database.zip"
    Compress-Archive -Path (Join-Path $databasePackage "*") -DestinationPath $databaseZip
    $script:stopCalled = $false
    Assert-Fails { & $installer -PackageZip $databaseZip -InstallRoot (Join-Path $temporaryRoot "app") -ServiceName "Test" -WarningAction SilentlyContinue } "must not contain App_Data"
    Assert-True (-not $script:stopCalled) "A package containing a database must not stop the existing service."

    $looseDatabasePackage = Join-Path $temporaryRoot "loose-database-package"
    $looseDatabaseWeb = Join-Path $looseDatabasePackage "web"
    New-Item -ItemType Directory -Path $looseDatabaseWeb -Force | Out-Null
    [System.IO.File]::WriteAllText((Join-Path $looseDatabaseWeb "nssm.exe"), "test")
    [System.IO.File]::WriteAllText((Join-Path $looseDatabaseWeb "OpenOrders.exe"), "test")
    [System.IO.File]::WriteAllText((Join-Path $looseDatabaseWeb "appsettings.Production.json"), '{"TradeSettings":{"Notice":"test"}}')
    [System.IO.File]::WriteAllText((Join-Path $looseDatabaseWeb "OpenOrders.db"), "test")
    $looseDatabaseZip = Join-Path $temporaryRoot "loose-database.zip"
    Compress-Archive -Path (Join-Path $looseDatabasePackage "*") -DestinationPath $looseDatabaseZip
    $script:stopCalled = $false
    Assert-Fails { & $installer -PackageZip $looseDatabaseZip -InstallRoot (Join-Path $temporaryRoot "app") -ServiceName "Test" -WarningAction SilentlyContinue } "must not contain database files"
    Assert-True (-not $script:stopCalled) "A package with a loose database file must not stop the existing service."

    Write-Host "Deployment checks passed."
}
finally {
    $env:APPSETTINGS_PRODUCTION_JSON = $previousSettings
    $resolvedRoot = [System.IO.Path]::GetFullPath($temporaryRoot)
    $expectedParent = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\', '/')
    if ((Split-Path -Parent $resolvedRoot).TrimEnd('\', '/') -ne $expectedParent -or
        -not (Split-Path -Leaf $resolvedRoot).StartsWith("OpenOrders-tests-")) {
        throw "Refusing to remove a test directory outside the temporary root."
    }
    Remove-Item -LiteralPath $resolvedRoot -Recurse -Force
}
