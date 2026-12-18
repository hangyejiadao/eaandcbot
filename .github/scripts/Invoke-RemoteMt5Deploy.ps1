param(
    [Parameter(Mandatory = $true)][string]$Workspace,
    [Parameter(Mandatory = $true)][string]$RunnerTemp,
    [Parameter(Mandatory = $true)][string]$DeployHost,
    [string]$DeployPort = '22',
    [Parameter(Mandatory = $true)][string]$DeployUser,
    [Parameter(Mandatory = $true)][string]$TerminalExe,
    [Parameter(Mandatory = $true)][string]$RemoteStagingRoot,
    [Parameter(Mandatory = $true)][string]$TaskNamePrefix,
    [Parameter(Mandatory = $true)][string]$StartupConfigName,
    [Parameter(Mandatory = $true)][string]$StartupSymbol,
    [Parameter(Mandatory = $true)][string]$StartupPeriod,
    [Parameter(Mandatory = $true)][string]$PackageDirsCsv,
    [Parameter(Mandatory = $true)][string]$ExpertsJson
)

$ErrorActionPreference = 'Stop'

function Invoke-SshCommand {
    param(
        [Parameter(Mandatory = $true)][string]$Port,
        [Parameter(Mandatory = $true)][string]$Remote,
        [Parameter(Mandatory = $true)][string]$RemoteCommand,
        [Parameter(Mandatory = $true)][string]$ErrorMessage
    )

    & sshpass -e ssh -p $Port `
        -o StrictHostKeyChecking=no `
        -o UserKnownHostsFile=/dev/null `
        -o ConnectTimeout=30 `
        -o PreferredAuthentications=password `
        -o PubkeyAuthentication=no `
        -o KbdInteractiveAuthentication=no `
        -o NumberOfPasswordPrompts=1 `
        $Remote $RemoteCommand
    if ($LASTEXITCODE -ne 0) {
        throw "$ErrorMessage (exit code $LASTEXITCODE)"
    }
}

function Invoke-ScpUpload {
    param(
        [Parameter(Mandatory = $true)][string]$Port,
        [Parameter(Mandatory = $true)][string]$LocalPath,
        [Parameter(Mandatory = $true)][string]$RemoteDest,
        [Parameter(Mandatory = $true)][string]$ErrorMessage
    )

    & sshpass -e scp -P $Port `
        -o StrictHostKeyChecking=no `
        -o UserKnownHostsFile=/dev/null `
        -o ConnectTimeout=30 `
        -o PreferredAuthentications=password `
        -o PubkeyAuthentication=no `
        -o KbdInteractiveAuthentication=no `
        -o NumberOfPasswordPrompts=1 `
        $LocalPath $RemoteDest
    if ($LASTEXITCODE -ne 0) {
        throw "$ErrorMessage (exit code $LASTEXITCODE)"
    }
}

# ---- 1. 校验配置与本地源码/预设文件 ----
$port = if ([string]::IsNullOrWhiteSpace($DeployPort)) { '22' } else { $DeployPort.Trim() }
if ($port -notmatch '^\d{1,5}$' -or [int]$port -lt 1 -or [int]$port -gt 65535) {
    throw "DEPLOY_PORT must be a valid TCP port number: $port"
}

$required = [ordered]@{
    'SERVER_HOST'     = $DeployHost
    'SERVER_USERNAME' = $DeployUser
    'SERVER_PASSWORD' = $env:SSHPASS
    'MT5_TERMINAL_EXE'= $TerminalExe
}
$missing = @($required.GetEnumerator() | Where-Object { [string]::IsNullOrWhiteSpace($_.Value) } | Select-Object -ExpandProperty Key)
if ($missing.Count -gt 0) {
    throw "Configure the missing secrets or variables: $($missing -join ', ')"
}
if ($TerminalExe -notmatch '^(?:[A-Za-z]:[\\/]|\\\\[^\\/]+[\\/][^\\/]+)') {
    throw "MT5_TERMINAL_EXE must be an absolute Windows path to terminal64.exe: $TerminalExe"
}

$remoteDeployScript = Join-Path $Workspace '.github/scripts/Deploy-Mt5Terminal.ps1'
if (-not (Test-Path -LiteralPath $remoteDeployScript -PathType Leaf)) {
    throw "Missing remote deployment script: $remoteDeployScript"
}

$expertsInput = @($ExpertsJson | ConvertFrom-Json)
if ($expertsInput.Count -eq 0) {
    throw 'ExpertsJson must define at least one expert.'
}
$startupCount = @($expertsInput | Where-Object { $_.role -eq 'startup' }).Count
if ($startupCount -ne 1) {
    throw "ExpertsJson must define exactly one expert with role='startup' (got $startupCount)."
}

$manifestExperts = [System.Collections.Generic.List[object]]::new()
$presetLocalFiles = [System.Collections.Generic.List[string]]::new()
foreach ($exp in $expertsInput) {
    $sourceFull = Join-Path $Workspace ($exp.sourceRel -replace '\\', '/')
    if (-not (Test-Path -LiteralPath $sourceFull -PathType Leaf)) {
        throw "EA source file missing from checkout: $($exp.sourceRel)"
    }
    $presetFull = Join-Path $Workspace ($exp.presetRepoRel -replace '\\', '/')
    if (-not (Test-Path -LiteralPath $presetFull -PathType Leaf) -or (Get-Item -LiteralPath $presetFull).Length -eq 0) {
        throw "EA parameter file missing or empty: $($exp.presetRepoRel)"
    }
    $presetHash = (Get-FileHash -LiteralPath $presetFull -Algorithm SHA256).Hash
    $presetFileName = [System.IO.Path]::GetFileName($presetFull)
    $presetLocalFiles.Add($presetFull)

    $manifestExperts.Add([ordered]@{
        name             = $exp.name
        role             = $exp.role
        sourceRel        = ($exp.sourceRel -replace '/', '\')
        targetRelDir     = ($exp.targetRelDir -replace '/', '\')
        ex5Name          = $exp.ex5Name
        presetFileName   = $presetFileName
        presetSha256     = $presetHash
        expectSingleLoad = [bool]$exp.expectSingleLoad
        chartFileName    = $exp.chartFileName
        chartSymbol      = $exp.chartSymbol
        chartPeriodType  = $exp.chartPeriodType
        chartPeriodSize  = $exp.chartPeriodSize
    })
}

# ---- 2. 打包源码 ZIP（强制剔除任何 .ex5，确保由服务器编译产出）----
$workDir = Join-Path $RunnerTemp ('mt5-deploy-' + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$stageRoot = Join-Path $workDir 'src'
New-Item -ItemType Directory -Force -Path $stageRoot | Out-Null

foreach ($rawDir in ($PackageDirsCsv -split ',')) {
    $relDir = $rawDir.Trim() -replace '\\', '/'
    if ([string]::IsNullOrWhiteSpace($relDir)) { continue }
    $srcDir = Join-Path $Workspace $relDir
    if (-not (Test-Path -LiteralPath $srcDir -PathType Container)) {
        throw "Package directory not found in checkout: $relDir"
    }
    $dstDir = Join-Path $stageRoot $relDir
    $dstParent = Split-Path -Path $dstDir -Parent
    New-Item -ItemType Directory -Force -Path $dstParent | Out-Null
    Copy-Item -LiteralPath $srcDir -Destination $dstDir -Recurse -Force
}

Get-ChildItem -LiteralPath $stageRoot -Recurse -Filter '*.ex5' -File | Remove-Item -Force
$zipPath = Join-Path $workDir 'sources.zip'
Compress-Archive -Path (Join-Path $stageRoot '*') -DestinationPath $zipPath -Force
if (-not (Test-Path -LiteralPath $zipPath -PathType Leaf)) {
    throw "Failed to create source package: $zipPath"
}

# ---- 3. 生成部署清单并规范化 UTF-8 BOM（确保 Windows PowerShell 5.1 正常读取）----
$remoteRootScp = ($RemoteStagingRoot.TrimEnd('\', '/') -replace '\\', '/')
if ($remoteRootScp -match '\s') {
    throw "RemoteStagingRoot must not contain whitespace: $RemoteStagingRoot"
}
$remoteRootWin = ($remoteRootScp -replace '/', '\')

$manifestObj = [ordered]@{
    terminalExe       = $TerminalExe
    remoteStagingRoot = $remoteRootWin
    taskNamePrefix    = $TaskNamePrefix
    startupConfigName = $StartupConfigName
    startupSymbol     = $StartupSymbol
    startupPeriod     = $StartupPeriod
    experts           = @($manifestExperts)
}
$manifestPath = Join-Path $workDir 'deploy-manifest.json'
$manifestJsonText = $manifestObj | ConvertTo-Json -Depth 6
[System.IO.File]::WriteAllText($manifestPath, $manifestJsonText, [System.Text.UTF8Encoding]::new($false))

$scriptCopyPath = Join-Path $workDir 'Deploy-Mt5Terminal.ps1'
$scriptRawText = [System.IO.File]::ReadAllText($remoteDeployScript, [System.Text.Encoding]::UTF8)
[System.IO.File]::WriteAllText($scriptCopyPath, $scriptRawText, [System.Text.UTF8Encoding]::new($true))

# ---- 4. 上传并在目标 Windows 主机执行编译与安装 ----
$remote = "$DeployUser@$DeployHost"
$createStagePs = @"
`$ErrorActionPreference = 'Stop'
foreach (`$sub in @('build', 'presets', 'artifacts', 'scripts')) {
    `$dir = Join-Path '$($remoteRootWin.Replace("'", "''"))' `$sub
    New-Item -ItemType Directory -Force -Path `$dir | Out-Null
}
"@
$encodedCreate = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($createStagePs))
Invoke-SshCommand -Port $port -Remote $remote `
    -RemoteCommand "powershell.exe -NoProfile -NonInteractive -EncodedCommand $encodedCreate" `
    -ErrorMessage 'Could not create remote staging directories'

Invoke-ScpUpload -Port $port -LocalPath $zipPath -RemoteDest "${remote}:${remoteRootScp}/build/sources.zip" `
    -ErrorMessage 'Could not upload MT5 source package'
Invoke-ScpUpload -Port $port -LocalPath $scriptCopyPath -RemoteDest "${remote}:${remoteRootScp}/scripts/Deploy-Mt5Terminal.ps1" `
    -ErrorMessage 'Could not upload Deploy-Mt5Terminal.ps1'
Invoke-ScpUpload -Port $port -LocalPath $manifestPath -RemoteDest "${remote}:${remoteRootScp}/deploy-manifest.json" `
    -ErrorMessage 'Could not upload deploy-manifest.json'

foreach ($presetFile in $presetLocalFiles) {
    $presetName = [System.IO.Path]::GetFileName($presetFile)
    Invoke-ScpUpload -Port $port -LocalPath $presetFile -RemoteDest "${remote}:${remoteRootScp}/presets/$presetName" `
        -ErrorMessage "Could not upload preset $presetName"
}

$remoteExecCmd = "powershell.exe -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $remoteRootScp/scripts/Deploy-Mt5Terminal.ps1 -ManifestPath $remoteRootScp/deploy-manifest.json"
Invoke-SshCommand -Port $port -Remote $remote -RemoteCommand $remoteExecCmd `
    -ErrorMessage 'MT5 compilation, installation, or startup verification failed'
