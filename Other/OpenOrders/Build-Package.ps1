<#
.SYNOPSIS
生成 Windows x64 发布目录和 ZIP，保留 wwwroot、配置与 NSSM。
.DESCRIPTION
程序及运行环境合并为 OpenOrders.exe；网页、配置和 nssm.exe 保留为外部文件。
在临时副本中构建，不修改源码、发布配置或数据库。仅用户表为空时初始化账户。
.PARAMETER InitialPassword
首次初始化账户的密码。默认读取 OPENORDERS_INITIAL_PASSWORD，未设置时安全提示输入。
.PARAMETER InitialUserName
首次初始化账户的用户名，默认为 admin。
.PARAMETER OutputDirectory
新发布目录；必须不存在，避免覆盖已有部署及业务数据。
.EXAMPLE
.\Build-Package.ps1
.EXAMPLE
.\Build-Package.ps1 -InitialUserName admin -OutputDirectory D:\Releases\OpenOrders
#>
[CmdletBinding()]
param(
    [string]$InitialPassword = $env:OPENORDERS_INITIAL_PASSWORD,
    [string]$InitialUserName = 'admin',
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$utf8 = [Text.UTF8Encoding]::new($false)
Get-Command dotnet -ErrorAction Stop | Out-Null

if ([string]::IsNullOrWhiteSpace($InitialUserName)) {
    throw '初始化用户名不能为空。'
}
if ([string]::IsNullOrEmpty($InitialPassword)) {
    $securePassword = Read-Host '请输入首次初始化账户的密码' -AsSecureString
    $credential = [Management.Automation.PSCredential]::new($InitialUserName, $securePassword)
    $InitialPassword = $credential.GetNetworkCredential().Password
}
if ($InitialPassword.Length -lt 6 -or $InitialPassword.Length -gt 128) {
    throw '初始化密码长度必须在 6 到 128 个字符之间。'
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $PSScriptRoot "artifacts\OpenOrders-$stamp"
}
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$archivePath = "$OutputDirectory.zip"
if ((Test-Path -LiteralPath $OutputDirectory) -or (Test-Path -LiteralPath $archivePath)) {
    throw '输出目录或 ZIP 已存在，请指定新的 OutputDirectory。'
}
$stageRoot = Join-Path ([IO.Path]::GetTempPath()) ('OpenOrders-package-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stageRoot | Out-Null

foreach ($name in @('OpenOrders', 'OpenOrders.Application', 'OpenOrders.Domain', 'OpenOrders.Infrastructure')) {
    $sourcePath = Join-Path $PSScriptRoot $name
    $stagePath = Join-Path $stageRoot $name
    & robocopy $sourcePath $stagePath /E /XD bin obj App_Data logs .codex .vscode .config nssm-2.24 _release-test-20261019 /XF *.db *.db-wal *.db-shm *.sqlite *.sqlite3 *.zip *.user nssm.exe /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) {
        throw "复制项目失败：$name"
    }
}

$hostDirectory = Join-Path $stageRoot 'OpenOrders'
$programPath = Join-Path $hostDirectory 'Program.cs'
$program = [IO.File]::ReadAllText($programPath)
$originalBuilder = 'var builder = WebApplication.CreateBuilder(args);'
if (!$program.Contains($originalBuilder)) {
    throw 'Program.cs 的启动代码已变更，请检查打包脚本的路径适配。'
}
$replacementBuilder = @'
// 发布包始终从 EXE 所在目录读取配置和网页，兼容 NSSM 的工作目录。
        string executableDirectory = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = executableDirectory
        });
'@
$program = $program.Replace($originalBuilder, $replacementBuilder)
$program = $program.Replace('Path.Combine(builder.Environment.ContentRootPath, "..", "App_Data")', 'Path.Combine(builder.Environment.ContentRootPath, "App_Data")')
$program = $program.Replace('app.MapStaticAssets();', 'app.MapStaticAssets(Path.Combine(builder.Environment.ContentRootPath, "OpenOrders.staticwebassets.endpoints.json"));')
$program = $program.Replace('app.MapRazorPages().WithStaticAssets();', 'app.MapRazorPages().WithStaticAssets(Path.Combine(builder.Environment.ContentRootPath, "OpenOrders.staticwebassets.endpoints.json"));')
[IO.File]::WriteAllText($programPath, $program, $utf8)

$configPath = Join-Path $hostDirectory 'appsettings.json'
$configText = [IO.File]::ReadAllText($configPath)
# 兼容当前源码中重复的 OpenOrders 节点，保留原来的端口设置。
$configText = [regex]::Replace($configText, ',\s*"OpenOrders"\s*:\s*\{\s*"DataDirectory"\s*:\s*""\s*\}\s*\}', "`n}")
$config = $configText | ConvertFrom-Json
$config | Add-Member -NotePropertyName Authentication -NotePropertyValue ([ordered]@{
    UserName = $InitialUserName
    Password = $InitialPassword
}) -Force
# 发布包不携带开发环境的图床令牌；需要时在发布配置中单独填写。
foreach ($providerName in @('GitHubImage', 'GiteeImage')) {
    $provider = $config.PSObject.Properties[$providerName]
    if ($null -ne $provider -and $null -ne $provider.Value.PSObject.Properties['Token']) {
        $provider.Value.Token = ''
    }
}
[IO.File]::WriteAllText($configPath, ($config | ConvertTo-Json -Depth 30), $utf8)

$releaseText = "OpenOrders Windows x64 package`nBuilt: $(Get-Date -Format o)"
if (Get-Command git -ErrorAction SilentlyContinue) {
    $gitLog = & git -C $PSScriptRoot log -1 --no-color --date=iso-strict --format=fuller 2>$null
    if ($LASTEXITCODE -eq 0) {
        $releaseText += "`n" + ($gitLog -join "`n")
    }
}
[IO.File]::WriteAllText((Join-Path $hostDirectory 'release.log'), $releaseText, $utf8)

$projectPath = Join-Path $hostDirectory 'OpenOrders.csproj'
$project = [IO.File]::ReadAllText($projectPath)
$project = [regex]::Replace($project, '(?s)\s*<Target Name="GenerateReleaseLog".*?</Target>', '')
$project = $project.Replace('</Project>', @'
  <ItemGroup>
    <None Update="release.log">
      <CopyToPublishDirectory>Always</CopyToPublishDirectory>
      <ExcludeFromSingleFile>true</ExcludeFromSingleFile>
    </None>
  </ItemGroup>
</Project>
'@)
[IO.File]::WriteAllText($projectPath, $project, $utf8)

$nssmCandidates = @(
    (Join-Path $PSScriptRoot 'OpenOrders\nssm-2.24\nssm-2.24\win64\nssm.exe'),
    (Join-Path $PSScriptRoot 'OpenOrders\nssm.exe')
)
$nssmPath = $nssmCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (!$nssmPath) {
    throw '找不到 NSSM，请将 win64 版 nssm.exe 放入 OpenOrders 项目目录。'
}

# BotSharp 使用程序集物理路径，因此需要运行时解压程序集；网页和配置保持外置。
& dotnet publish $projectPath -c Release -r win-x64 --self-contained true -o $OutputDirectory '-p:PublishSingleFile=true' '-p:IncludeAllContentForSelfExtract=true' '-p:IncludeNativeLibrariesForSelfExtract=true' '-p:EnableCompressionInSingleFile=true' '-p:PublishTrimmed=false' '-p:DebugType=None' '-p:DebugSymbols=false'
if ($LASTEXITCODE -ne 0) {
    throw 'dotnet publish 失败。'
}
Copy-Item -LiteralPath $nssmPath -Destination (Join-Path $OutputDirectory 'nssm.exe')
foreach ($required in @('OpenOrders.exe', 'wwwroot', 'appsettings.json', 'OpenOrders.staticwebassets.endpoints.json', 'nssm.exe', 'release.log')) {
    if (!(Test-Path -LiteralPath (Join-Path $OutputDirectory $required))) {
        throw "发布文件缺失：$required"
    }
}
$databases = Get-ChildItem -LiteralPath $OutputDirectory -Recurse -File | Where-Object { $_.Name -match '\.(db|sqlite|sqlite3)(-wal|-shm)?$' }
if ($databases) {
    throw '发布目录中存在数据库文件，已停止生成 ZIP。'
}
Compress-Archive -LiteralPath $OutputDirectory -DestinationPath $archivePath -CompressionLevel Optimal
Write-Output "发布目录：$OutputDirectory"
Write-Output "压缩包：$archivePath"
Write-Output '用户表为空时初始化配置的账户；已有用户不会新增或重置。'
Write-Output "构建临时目录：$stageRoot"
