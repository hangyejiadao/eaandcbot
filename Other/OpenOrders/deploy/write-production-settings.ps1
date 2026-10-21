#requires -Version 7.0

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$OutputPath
)

$ErrorActionPreference = "Stop"
$json = $env:APPSETTINGS_PRODUCTION_JSON
if ([string]::IsNullOrWhiteSpace($json)) {
    throw "Missing GitHub Actions secret APPSETTINGS_PRODUCTION_JSON."
}

try {
    $settings = ConvertFrom-Json -InputObject $json -AsHashtable -Depth 100 -ErrorAction Stop
}
catch {
    # 不输出解析异常，避免异常文本包含配置中的凭据。
    throw "Production settings must be valid JSON. Check ASCII quotes and commas; configuration contents are withheld."
}

if ($settings -isnot [System.Collections.IDictionary] -or
    $settings.Authentication -isnot [System.Collections.IDictionary] -or
    [string]::IsNullOrWhiteSpace($settings.Authentication.UserName) -or
    [string]::IsNullOrWhiteSpace($settings.Authentication.Password)) {
    throw "Production settings must contain Authentication.UserName and Authentication.Password."
}

[System.IO.File]::WriteAllText(
    [System.IO.Path]::GetFullPath($OutputPath),
    $json,
    [System.Text.UTF8Encoding]::new($false)
)
Write-Host "Production settings JSON validated and written."
