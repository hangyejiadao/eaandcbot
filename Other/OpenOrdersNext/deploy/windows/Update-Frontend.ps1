#requires -Version 5.1

[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageZip,

    [Parameter(Mandatory = $true)]
    [string]$InstallRoot
)

$ErrorActionPreference = "Stop"

# 前端独立发版（CI/CD 拆分后由 deploy-frontend 工作流调用）：
# 只替换 app\frontend\dist，不停任何服务——主程序按请求从磁盘
# 读 dist 文件（FileResponse），换完立即生效。新包校验不过或
# 移动失败时自动把旧 dist 换回来；旧版本备份只留最近 2 个。

if (-not (Test-Path -LiteralPath $PackageZip)) {
    throw "Frontend package was not found: $PackageZip"
}

$InstallRoot = [System.IO.Path]::GetFullPath($InstallRoot).TrimEnd('\', '/')
$frontendDir = Join-Path $InstallRoot "app\frontend"
$distDir = Join-Path $frontendDir "dist"

$parent = Split-Path -Parent $InstallRoot
$staging = Join-Path $parent ("OpenOrdersNext-frontend-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force -Path $staging | Out-Null

try {
    Expand-Archive -LiteralPath $PackageZip -DestinationPath $staging -Force

    $stagedDist = Join-Path $staging "dist"
    if (-not (Test-Path -LiteralPath (Join-Path $stagedDist "index.html"))) {
        $nested = Get-ChildItem -LiteralPath $staging -Recurse -Filter "index.html" -File |
            Select-Object -First 1
        if ($null -eq $nested) {
            throw "Frontend package has no index.html; refusing to deploy."
        }
        $stagedDist = $nested.Directory.FullName
    }

    New-Item -ItemType Directory -Force -Path $frontendDir | Out-Null

    $backup = $null
    if (Test-Path -LiteralPath $distDir) {
        $backup = Join-Path $frontendDir ("dist.bak-" + (Get-Date -Format "yyyyMMddHHmmss"))
        Move-Item -LiteralPath $distDir -Destination $backup
    }

    try {
        Move-Item -LiteralPath $stagedDist -Destination $distDir
    }
    catch {
        if ($null -ne $backup -and -not (Test-Path -LiteralPath $distDir)) {
            Move-Item -LiteralPath $backup -Destination $distDir
        }
        throw
    }

    if ($null -ne $backup) {
        Get-ChildItem -LiteralPath $frontendDir -Directory -Filter "dist.bak-*" |
            Sort-Object Name -Descending |
            Select-Object -Skip 2 |
            Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    }

    Write-Host "Frontend deployed to $distDir (services untouched)."
}
finally {
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
}
