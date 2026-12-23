param(
    [Parameter(Mandatory = $true)]
    [string]$ManifestPath
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)

function Write-DeployLog {
    param([AllowEmptyString()][string]$Message = '')

    # 使用 Console.WriteLine 输出日志，避免 Write-Output 污染函数返回值管道。
    [Console]::WriteLine($Message)
}

function Read-TextAutoEncoding {
    param([Parameter(Mandatory = $true)][string]$Path)

    $bytes = [System.IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -ge 2 -and $bytes[0] -eq 0xFF -and $bytes[1] -eq 0xFE) {
        return [System.Text.Encoding]::Unicode.GetString($bytes, 2, $bytes.Length - 2)
    }
    if ($bytes.Length -ge 2 -and $bytes[0] -eq 0xFE -and $bytes[1] -eq 0xFF) {
        return [System.Text.Encoding]::BigEndianUnicode.GetString($bytes, 2, $bytes.Length - 2)
    }
    if ($bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF) {
        return [System.Text.Encoding]::UTF8.GetString($bytes, 3, $bytes.Length - 3)
    }
    return [System.Text.Encoding]::UTF8.GetString($bytes)
}

function Convert-SetToChartInputs {
    param([Parameter(Mandatory = $true)][string]$PresetPath)

    $setText = Read-TextAutoEncoding -Path $PresetPath
    $lines = [System.Collections.Generic.List[string]]::new()
    foreach ($rawLine in ($setText -split "`r?`n")) {
        $trimmed = $rawLine.Trim()
        if ([string]::IsNullOrWhiteSpace($trimmed) -or $trimmed.StartsWith(';')) {
            continue
        }
        $eqIdx = $trimmed.IndexOf('=')
        if ($eqIdx -le 0) {
            continue
        }
        $key = $trimmed.Substring(0, $eqIdx).Trim()
        if ([string]::IsNullOrWhiteSpace($key)) {
            continue
        }
        $valPart = $trimmed.Substring($eqIdx + 1)
        # 兼容 MetaEditor 带默认/步长元数据的 .set 行（value||default||step||...）
        $pipeIdx = $valPart.IndexOf('||')
        if ($pipeIdx -ge 0) {
            $valPart = $valPart.Substring(0, $pipeIdx)
        }
        $lines.Add("$key=$valPart")
    }
    return @($lines)
}

function Build-ChartExpertBlock {
    param(
        [Parameter(Mandatory = $true)][string]$ExpertName,
        [Parameter(Mandatory = $true)][string]$RelativeEx5Path,
        [string[]]$InputLines = @()
    )

    $parts = [System.Collections.Generic.List[string]]::new()
    $parts.Add('<expert>')
    $parts.Add("name=$ExpertName")
    $parts.Add("path=$RelativeEx5Path")
    $parts.Add('expertmode=5')
    $parts.Add('<inputs>')
    foreach ($line in $InputLines) {
        $parts.Add($line)
    }
    $parts.Add('</inputs>')
    $parts.Add('</expert>')
    return ($parts -join "`r`n")
}

function Build-DefaultChartText {
    param(
        [Parameter(Mandatory = $true)][string]$Symbol,
        [int]$PeriodType = 1,
        [int]$PeriodSize = 1,
        [Parameter(Mandatory = $true)][string]$ExpertBlock
    )

    $lines = @(
        '<chart>'
        'id=0'
        "symbol=$Symbol"
        "period_type=$PeriodType"
        "period_size=$PeriodSize"
        'windows_total=1'
        ''
        $ExpertBlock
        ''
        '<window>'
        'height=100.000000'
        '<indicator>'
        'name=Main'
        'path='
        'apply=1'
        'show_data=1'
        'expertmode=0'
        'fixed_height=-1'
        '</indicator>'
        '</window>'
        '</chart>'
    )
    return ($lines -join "`r`n") + "`r`n"
}

function Compile-Mt5Expert {
    param(
        [Parameter(Mandatory = $true)][string]$MetaEditorPath,
        [Parameter(Mandatory = $true)][string]$MainSource,
        [Parameter(Mandatory = $true)][string]$BuiltEx5,
        [Parameter(Mandatory = $true)][string]$CompileLog,
        [Parameter(Mandatory = $true)][string]$StageEx5
    )

    if (-not (Test-Path -LiteralPath $MainSource -PathType Leaf)) {
        throw "EA main source missing after extraction: $MainSource"
    }
    if (Test-Path -LiteralPath $BuiltEx5) {
        Remove-Item -LiteralPath $BuiltEx5 -Force
    }
    if (Test-Path -LiteralPath $CompileLog) {
        Remove-Item -LiteralPath $CompileLog -Force
    }

    Write-DeployLog "Compiling $MainSource with MetaEditor (/portable)..."
    $compileProcess = Start-Process -FilePath $MetaEditorPath -ArgumentList '/portable', "/compile:`"$MainSource`"", "/log:`"$CompileLog`"" -PassThru -Wait
    Start-Sleep -Seconds 2
    if (-not (Test-Path -LiteralPath $CompileLog -PathType Leaf)) {
        throw "MetaEditor did not produce compile log $CompileLog (exit code $($compileProcess.ExitCode))."
    }

    $compileLogText = Read-TextAutoEncoding -Path $CompileLog
    Write-DeployLog "---- compile log: $([System.IO.Path]::GetFileName($MainSource)) (last 15 lines) ----"
    ($compileLogText -split "`r?`n" | Select-Object -Last 15) | ForEach-Object { Write-DeployLog $_ }
    Write-DeployLog '---- end of compile log ----'

    if ($compileLogText -notmatch 'Result:\s*0 errors') {
        throw "Server-side compilation failed for $MainSource; see compile log above."
    }
    if (-not (Test-Path -LiteralPath $BuiltEx5 -PathType Leaf)) {
        throw "Compilation succeeded but output binary is missing: $BuiltEx5"
    }

    $stageParent = Split-Path -Path $StageEx5 -Parent
    if (-not (Test-Path -LiteralPath $stageParent -PathType Container)) {
        New-Item -ItemType Directory -Force -Path $stageParent | Out-Null
    }
    Copy-Item -LiteralPath $BuiltEx5 -Destination $StageEx5 -Force
    $hash = (Get-FileHash -LiteralPath $StageEx5 -Algorithm SHA256).Hash
    Write-DeployLog "Compiled $([System.IO.Path]::GetFileName($StageEx5)) -> SHA256 $hash"
    return [string]$hash
}

function Get-TargetMt5Processes {
    param(
        [Parameter(Mandatory = $true)][string]$TerminalPath,
        [Parameter(Mandatory = $true)][string]$DataRoot
    )

    $terminalName = [System.IO.Path]::GetFileName($TerminalPath)
    $normalizedDataRoot = [System.IO.Path]::GetFullPath($DataRoot).TrimEnd('\', '/') + '\'
    $processNames = @($terminalName, 'terminal64.exe', 'metaeditor64.exe', 'metatester64.exe') | Select-Object -Unique
    $filter = ($processNames | ForEach-Object { "Name='" + $_.Replace("'", "\'") + "'" }) -join ' OR '

    # 仅匹配当前目标目录及桌面/portable 终端，忽略同机其他目录及 Session 0 非 portable 服务进程。
    return @(Get-CimInstance Win32_Process -Filter $filter -ErrorAction Stop | Where-Object {
        if ([string]::IsNullOrWhiteSpace($_.ExecutablePath)) { return $false }
        $exeFullPath = [System.IO.Path]::GetFullPath($_.ExecutablePath)
        if ($_.Name -in @($terminalName, 'terminal64.exe')) {
            return [string]::Equals($exeFullPath, $TerminalPath, [System.StringComparison]::OrdinalIgnoreCase) -and
                   ($_.SessionId -gt 0 -or ($_.CommandLine -match '(?i)/portable'))
        }
        return $exeFullPath.StartsWith($normalizedDataRoot, [System.StringComparison]::OrdinalIgnoreCase)
    })
}

function Stop-TargetMt5Processes {
    param(
        [Parameter(Mandatory = $true)][string]$TerminalPath,
        [Parameter(Mandatory = $true)][string]$DataRoot,
        [Parameter(Mandatory = $true)][string]$TaskName
    )

    if (Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue) {
        Stop-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue | Out-Null
    }

    $terminalName = [System.IO.Path]::GetFileName($TerminalPath)
    $processes = Get-TargetMt5Processes -TerminalPath $TerminalPath -DataRoot $DataRoot
    $requestedGracefulClose = $false
    foreach ($p in $processes) {
        if ($p.Name -in @($terminalName, 'terminal64.exe')) {
            try {
                $proc = Get-Process -Id $p.ProcessId -ErrorAction SilentlyContinue
                if ($null -ne $proc -and $proc.MainWindowHandle -ne [IntPtr]::Zero) {
                    if ($proc.CloseMainWindow()) {
                        Write-DeployLog "已向目标 MT5 发送优雅关闭信号：$($p.Name)，PID $($p.ProcessId)，会话 $($p.SessionId)。"
                        $requestedGracefulClose = $true
                    }
                }
            }
            catch { }
        }
    }

    if ($requestedGracefulClose) {
        $graceDeadline = [DateTime]::UtcNow.AddSeconds(5)
        while ([DateTime]::UtcNow -lt $graceDeadline) {
            if ((Get-TargetMt5Processes -TerminalPath $TerminalPath -DataRoot $DataRoot).Count -eq 0) { break }
            Start-Sleep -Milliseconds 250
        }
    }

    $processes = Get-TargetMt5Processes -TerminalPath $TerminalPath -DataRoot $DataRoot
    foreach ($p in $processes) {
        Write-DeployLog "正在强制结束目标 MT5 进程：$($p.Name)，PID $($p.ProcessId)，会话 $($p.SessionId)。"
        try {
            Stop-Process -Id $p.ProcessId -Force -ErrorAction Stop
        }
        catch {
            $stopError = $_
            $stillRunning = @(Get-CimInstance Win32_Process -Filter "ProcessId=$($p.ProcessId)" -ErrorAction Stop)
            if ($stillRunning.Count -gt 0) {
                throw "无法结束目标 MT5 进程 $($p.Name) (PID $($p.ProcessId))：$($stopError.Exception.Message)"
            }
        }
    }

    $stopDeadline = [DateTime]::UtcNow.AddSeconds(30)
    do {
        $remaining = Get-TargetMt5Processes -TerminalPath $TerminalPath -DataRoot $DataRoot
        if ($remaining.Count -eq 0) { break }
        if ([DateTime]::UtcNow -ge $stopDeadline) {
            $details = ($remaining | ForEach-Object { "$($_.Name) (PID $($_.ProcessId), 会话 $($_.SessionId))" }) -join ', '
            throw "目标 MT5 进程在 30 秒内未全部退出：$details"
        }
        Start-Sleep -Milliseconds 250
    } while ($true)

    Write-DeployLog "目标终端进程已全部退出：$TerminalPath"
}

function Install-ZmqLibraries {
    param(
        [Parameter(Mandatory = $true)][string]$SrcRoot,
        [Parameter(Mandatory = $true)][string]$DataRoot
    )

    $zmqSourceDir = Join-Path $SrcRoot 'zmq\Library\MT5'
    if (-not (Test-Path -LiteralPath $zmqSourceDir -PathType Container)) {
        return
    }

    $libTargetDir = Join-Path $DataRoot 'MQL5\Libraries'
    New-Item -ItemType Directory -Force -Path $libTargetDir | Out-Null
    foreach ($dll in @(Get-ChildItem -LiteralPath $zmqSourceDir -Filter '*.dll' -File)) {
        $targetDll = Join-Path $libTargetDir $dll.Name
        $srcHash = (Get-FileHash -LiteralPath $dll.FullName -Algorithm SHA256).Hash
        $needCopy = $true
        if (Test-Path -LiteralPath $targetDll -PathType Leaf) {
            $dstHash = (Get-FileHash -LiteralPath $targetDll -Algorithm SHA256).Hash
            if ($srcHash -eq $dstHash) {
                $needCopy = $false
            }
        }
        if ($needCopy) {
            Copy-Item -LiteralPath $dll.FullName -Destination $targetDll -Force
            Write-DeployLog "已同步 ZeroMQ 运行库：$targetDll (SHA256 $srcHash)"
        }
    }
}

function Resolve-PreservedChartExpert {
    param(
        [Parameter(Mandatory = $true)][string]$ExpertSectionText,
        [array]$ChartExperts = @()
    )

    foreach ($ce in $ChartExperts) {
        $escapedName = [regex]::Escape($ce.name)
        if ($ExpertSectionText -match "(?im)^name=$escapedName\r?$" -or
            $ExpertSectionText -match "(?im)^path=.*[\\/]$escapedName\.ex5\r?$") {
            return $ce
        }
    }
    return $null
}

function Sync-Mt5ChartsAndTemplates {
    param(
        [Parameter(Mandatory = $true)][string]$DataRoot,
        [array]$ChartExperts = @(),
        [Parameter(Mandatory = $true)][string]$PresetsStageDir
    )

    $seenPreserved = @{}
    $chartProfileRoots = @((Join-Path $DataRoot 'MQL5\Profiles\Charts'), (Join-Path $DataRoot 'Profiles\Charts'))
    foreach ($profileRoot in $chartProfileRoots) {
        if (-not (Test-Path -LiteralPath $profileRoot -PathType Container)) { continue }
        foreach ($profileDir in @(Get-ChildItem -LiteralPath $profileRoot -Directory -ErrorAction SilentlyContinue)) {
            $removedChartNames = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
            $orderWndPath = Join-Path $profileDir.FullName 'order.wnd'
            $listedCharts = $null
            if (Test-Path -LiteralPath $orderWndPath -PathType Leaf) {
                $listedCharts = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
                foreach ($entry in @(Get-Content -LiteralPath $orderWndPath -ErrorAction Stop)) {
                    $trimmed = $entry.Trim()
                    if (-not [string]::IsNullOrWhiteSpace($trimmed)) {
                        [void]$listedCharts.Add($trimmed)
                    }
                }
            }

            foreach ($chrFile in @(Get-ChildItem -LiteralPath $profileDir.FullName -Filter '*.chr' -File -ErrorAction Stop | Sort-Object Name)) {
                $chrText = Read-TextAutoEncoding -Path $chrFile.FullName
                $expertMatch = [regex]::Match($chrText, '(?is)<expert\b.*?</expert>')
                $hasExpert = $expertMatch.Success
                $matchedPreserved = if ($hasExpert) { Resolve-PreservedChartExpert -ExpertSectionText $expertMatch.Value -ChartExperts $ChartExperts } else { $null }
                $isOrphan = ($null -ne $listedCharts) -and (-not $listedCharts.Contains($chrFile.Name))

                $isDuplicatePreserved = ($null -ne $matchedPreserved) -and $seenPreserved.ContainsKey($matchedPreserved.name)
                if ($isOrphan -or ($hasExpert -and $null -eq $matchedPreserved) -or $isDuplicatePreserved) {
                    Remove-Item -LiteralPath $chrFile.FullName -Force -ErrorAction Stop
                    [void]$removedChartNames.Add($chrFile.Name)
                    $reason = if ($isOrphan) { '未在 order.wnd 中的残留图表' } elseif ($isDuplicatePreserved) { "重复的 $($matchedPreserved.name) 图表" } else { '含非保留 EA 挂载记录' }
                    Write-DeployLog "已清理旧图表文件（$reason）：$($chrFile.FullName)"
                    continue
                }

                if ($null -ne $matchedPreserved) {
                    $seenPreserved[$matchedPreserved.name] = $true
                    $presetStagePath = Join-Path $PresetsStageDir $matchedPreserved.presetFileName
                    $inputLines = Convert-SetToChartInputs -PresetPath $presetStagePath
                    $relDirWin = $matchedPreserved.targetRelDir -replace '/', '\'
                    $newExpertBlock = Build-ChartExpertBlock -ExpertName $matchedPreserved.name -RelativeEx5Path "Experts\$relDirWin\$($matchedPreserved.ex5Name)" -InputLines $inputLines
                    $expertRegex = [regex]'(?is)<expert\b.*?</expert>'
                    $evaluator = [System.Text.RegularExpressions.MatchEvaluator]{ param($m) $newExpertBlock }
                    $updatedChrText = $expertRegex.Replace($chrText, $evaluator, 1)
                    [System.IO.File]::WriteAllText($chrFile.FullName, $updatedChrText, [System.Text.Encoding]::Unicode)
                    Write-DeployLog "已保留并同步图表 EA 参数 [$($matchedPreserved.name)]：$($chrFile.FullName)"
                }
            }

            if ($removedChartNames.Count -gt 0 -and (Test-Path -LiteralPath $orderWndPath -PathType Leaf)) {
                $updatedEntries = @(Get-Content -LiteralPath $orderWndPath -ErrorAction Stop | Where-Object {
                    $name = $_.Trim()
                    -not [string]::IsNullOrWhiteSpace($name) -and (-not $removedChartNames.Contains($name))
                })
                $orderContent = if ($updatedEntries.Count -gt 0) { ($updatedEntries -join "`r`n") + "`r`n" } else { '' }
                [System.IO.File]::WriteAllText($orderWndPath, $orderContent, [System.Text.Encoding]::Unicode)
                Write-DeployLog "已更新图表顺序文件 $orderWndPath（剩余 $($updatedEntries.Count) 个图表）。"
            }
        }
    }

    # 若保留类 EA 在所有图表配置中都缺失，则在 Default 配置中自动补建图表文件。
    $defaultProfileDir = Join-Path $DataRoot 'MQL5\Profiles\Charts\Default'
    foreach ($ce in $ChartExperts) {
        if ($seenPreserved.ContainsKey($ce.name)) { continue }
        New-Item -ItemType Directory -Force -Path $defaultProfileDir | Out-Null

        $preferredName = if ([string]::IsNullOrWhiteSpace($ce.chartFileName)) { 'chart01.chr' } else { $ce.chartFileName }
        $chosenName = $null
        if (-not (Test-Path -LiteralPath (Join-Path $defaultProfileDir $preferredName))) {
            $chosenName = $preferredName
        }
        else {
            for ($idx = 1; $idx -le 99; $idx++) {
                $candidate = ('chart{0:D2}.chr' -f $idx)
                if (-not (Test-Path -LiteralPath (Join-Path $defaultProfileDir $candidate))) {
                    $chosenName = $candidate
                    break
                }
            }
        }
        if ([string]::IsNullOrWhiteSpace($chosenName)) {
            throw "无法为 $($ce.name) 找到空闲图表文件名。"
        }

        $presetStagePath = Join-Path $PresetsStageDir $ce.presetFileName
        $inputLines = Convert-SetToChartInputs -PresetPath $presetStagePath
        $relDirWin = $ce.targetRelDir -replace '/', '\'
        $expertBlock = Build-ChartExpertBlock -ExpertName $ce.name -RelativeEx5Path "Experts\$relDirWin\$($ce.ex5Name)" -InputLines $inputLines
        $symbol = if ([string]::IsNullOrWhiteSpace($ce.chartSymbol)) { 'XAUUSD' } else { $ce.chartSymbol }
        $periodType = if ($null -ne $ce.chartPeriodType) { [int]$ce.chartPeriodType } else { 1 }
        $periodSize = if ($null -ne $ce.chartPeriodSize) { [int]$ce.chartPeriodSize } else { 1 }
        $chrContent = Build-DefaultChartText -Symbol $symbol -PeriodType $periodType -PeriodSize $periodSize -ExpertBlock $expertBlock
        $chrTargetPath = Join-Path $defaultProfileDir $chosenName
        [System.IO.File]::WriteAllText($chrTargetPath, $chrContent, [System.Text.Encoding]::Unicode)

        $defaultOrderWnd = Join-Path $defaultProfileDir 'order.wnd'
        $existingOrder = @()
        if (Test-Path -LiteralPath $defaultOrderWnd -PathType Leaf) {
            $existingOrder = @(Get-Content -LiteralPath $defaultOrderWnd -ErrorAction Stop | ForEach-Object { $_.Trim() } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
        }
        if ($existingOrder -notcontains $chosenName) {
            $existingOrder += $chosenName
        }
        [System.IO.File]::WriteAllText($defaultOrderWnd, (($existingOrder -join "`r`n") + "`r`n"), [System.Text.Encoding]::Unicode)
        Write-DeployLog "已为 $($ce.name) 自动补建图表 $chrTargetPath 并加入 order.wnd。"
    }

    $templateDirs = @((Join-Path $DataRoot 'MQL5\Profiles\Templates'), (Join-Path $DataRoot 'Profiles\Templates'))
    foreach ($templateDir in $templateDirs) {
        if (-not (Test-Path -LiteralPath $templateDir -PathType Container)) { continue }
        foreach ($tplName in @('Default.tpl', 'default.tpl')) {
            $tplPath = Join-Path $templateDir $tplName
            if (Test-Path -LiteralPath $tplPath -PathType Leaf) {
                $tplText = Read-TextAutoEncoding -Path $tplPath
                if ($null -ne $tplText -and $tplText -match '(?is)<expert\b.*?</expert>') {
                    $cleanedTpl = [regex]::Replace($tplText, '(?is)<expert\b.*?</expert>\r?\n?', '')
                    [System.IO.File]::WriteAllText($tplPath, $cleanedTpl, [System.Text.Encoding]::Unicode)
                    Write-DeployLog "已从默认模板移除旧 EA 挂载段：$tplPath"
                }
            }
        }
    }
}

function Install-Mt5Artifacts {
    param(
        [Parameter(Mandatory = $true)][object]$Manifest,
        [Parameter(Mandatory = $true)][string]$ArtifactsRoot,
        [Parameter(Mandatory = $true)][string]$PresetsStageDir,
        [Parameter(Mandatory = $true)][string]$DataRoot,
        [Parameter(Mandatory = $true)][hashtable]$CompiledHashes
    )

    $presetsDirectory = Join-Path $DataRoot 'MQL5\Presets'
    New-Item -ItemType Directory -Force -Path $presetsDirectory | Out-Null

    foreach ($expert in $Manifest.experts) {
        $relDirWin = $expert.targetRelDir -replace '/', '\'
        $targetDir = Join-Path $DataRoot (Join-Path 'MQL5\Experts' $relDirWin)
        New-Item -ItemType Directory -Force -Path $targetDir | Out-Null

        $stagedEx5 = Join-Path $ArtifactsRoot $expert.ex5Name
        $targetEx5 = Join-Path $targetDir $expert.ex5Name
        Copy-Item -LiteralPath $stagedEx5 -Destination $targetEx5 -Force
        $installedEx5Hash = (Get-FileHash -LiteralPath $targetEx5 -Algorithm SHA256).Hash
        if ($installedEx5Hash -ne $CompiledHashes[$expert.name]) {
            throw "Installed EA hash mismatch for $($expert.ex5Name)."
        }

        $stagedPreset = Join-Path $PresetsStageDir $expert.presetFileName
        $targetPreset = Join-Path $presetsDirectory $expert.presetFileName
        Copy-Item -LiteralPath $stagedPreset -Destination $targetPreset -Force
        $installedPresetHash = (Get-FileHash -LiteralPath $targetPreset -Algorithm SHA256).Hash
        if ($installedPresetHash -ne $expert.presetSha256) {
            throw "Installed preset hash mismatch for $($expert.presetFileName)."
        }

        Write-DeployLog "已安装 $($expert.name): $targetEx5 (SHA256 $installedEx5Hash), Preset=$targetPreset"
    }
}

function Start-Mt5InActiveDesktopSession {
    param(
        [Parameter(Mandatory = $true)][string]$TerminalPath,
        [Parameter(Mandatory = $true)][string]$StartArguments,
        [Parameter(Mandatory = $true)][string]$WorkingDirectory,
        [Parameter(Mandatory = $true)][string]$TaskName
    )

    $explorer = Get-Process -Name explorer -ErrorAction SilentlyContinue |
        Where-Object { $_.SessionId -gt 0 } |
        Sort-Object SessionId -Descending |
        Select-Object -First 1
    if ($null -eq $explorer) {
        return $false
    }

    $targetSession = [int]$explorer.SessionId
    $helperTaskName = "$TaskName-SessionLauncher"
    $tempRoot = Join-Path $env:SystemRoot 'Temp'
    $helperPath = Join-Path $tempRoot "$helperTaskName.ps1"
    $logPath = Join-Path $tempRoot "$helperTaskName.log"
    $argsB64 = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($StartArguments))

    $helperScript = @'
param(
    [int]$SessionId,
    [string]$ExePath,
    [string]$ArgumentsB64,
    [string]$WorkingDir,
    [string]$LogPath
)

$Arguments = [System.Text.Encoding]::UTF8.GetString([System.Convert]::FromBase64String($ArgumentsB64))
$code = @"
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class Mt5SessionLauncher
{
    private const uint MAXIMUM_ALLOWED = 0x02000000;
    private const uint CREATE_UNICODE_ENVIRONMENT = 0x00000400;
    private const uint NORMAL_PRIORITY_CLASS = 0x00000020;
    private const int TokenElevationType = 18;
    private const int TokenLinkedToken = 19;
    private const int TokenElevationTypeLimited = 3;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct STARTUPINFO
    {
        public int cb;
        public string lpReserved;
        public string lpDesktop;
        public string lpTitle;
        public int dwX;
        public int dwY;
        public int dwXSize;
        public int dwYSize;
        public int dwXCountChars;
        public int dwYCountChars;
        public int dwFillAttribute;
        public int dwFlags;
        public short wShowWindow;
        public short cbReserved2;
        public IntPtr lpReserved2;
        public IntPtr hStdInput;
        public IntPtr hStdOutput;
        public IntPtr hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION
    {
        public IntPtr hProcess;
        public IntPtr hThread;
        public int dwProcessId;
        public int dwThreadId;
    }

    [DllImport("wtsapi32.dll", SetLastError = true)]
    private static extern bool WTSQueryUserToken(uint sessionId, out IntPtr phToken);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool DuplicateTokenEx(
        IntPtr hExistingToken,
        uint dwDesiredAccess,
        IntPtr lpTokenAttributes,
        int ImpersonationLevel,
        int TokenType,
        out IntPtr phNewToken);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(
        IntPtr TokenHandle,
        int TokenInformationClass,
        IntPtr TokenInformation,
        int TokenInformationLength,
        out int ReturnLength);

    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool CreateEnvironmentBlock(out IntPtr lpEnvironment, IntPtr hToken, bool bInherit);

    [DllImport("userenv.dll", SetLastError = true)]
    private static extern bool DestroyEnvironmentBlock(IntPtr lpEnvironment);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessAsUserW(
        IntPtr hToken,
        string lpApplicationName,
        StringBuilder lpCommandLine,
        IntPtr lpProcessAttributes,
        IntPtr lpThreadAttributes,
        bool bInheritHandles,
        uint dwCreationFlags,
        IntPtr lpEnvironment,
        string lpCurrentDirectory,
        ref STARTUPINFO lpStartupInfo,
        out PROCESS_INFORMATION lpProcessInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    public static string Launch(uint sessionId, string exePath, string arguments, string workingDir)
    {
        IntPtr userToken = IntPtr.Zero;
        IntPtr primaryToken = IntPtr.Zero;
        IntPtr envBlock = IntPtr.Zero;
        try
        {
            if (!WTSQueryUserToken(sessionId, out userToken))
                throw new Exception("WTSQueryUserToken failed: Win32=" + Marshal.GetLastWin32Error());

            IntPtr tokenToDup = userToken;
            IntPtr linkedToken = IntPtr.Zero;
            try
            {
                IntPtr pElevType = Marshal.AllocHGlobal(4);
                try
                {
                    int retLen;
                    if (GetTokenInformation(userToken, TokenElevationType, pElevType, 4, out retLen))
                    {
                        int elevType = Marshal.ReadInt32(pElevType);
                        if (elevType == TokenElevationTypeLimited)
                        {
                            IntPtr pLinked = Marshal.AllocHGlobal(IntPtr.Size);
                            try
                            {
                                if (GetTokenInformation(userToken, TokenLinkedToken, pLinked, IntPtr.Size, out retLen))
                                {
                                    linkedToken = Marshal.ReadIntPtr(pLinked);
                                    if (linkedToken != IntPtr.Zero)
                                        tokenToDup = linkedToken;
                                }
                            }
                            finally { Marshal.FreeHGlobal(pLinked); }
                        }
                    }
                }
                finally { Marshal.FreeHGlobal(pElevType); }

                if (!DuplicateTokenEx(tokenToDup, MAXIMUM_ALLOWED, IntPtr.Zero, 2, 1, out primaryToken))
                    throw new Exception("DuplicateTokenEx failed: Win32=" + Marshal.GetLastWin32Error());
            }
            finally
            {
                if (linkedToken != IntPtr.Zero) CloseHandle(linkedToken);
            }

            if (!CreateEnvironmentBlock(out envBlock, primaryToken, false))
                throw new Exception("CreateEnvironmentBlock failed: Win32=" + Marshal.GetLastWin32Error());

            STARTUPINFO si = new STARTUPINFO();
            si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
            si.lpDesktop = "winsta0\\default";

            StringBuilder cmdLine = new StringBuilder("\"" + exePath + "\" " + arguments);
            PROCESS_INFORMATION pi;
            if (!CreateProcessAsUserW(
                primaryToken,
                exePath,
                cmdLine,
                IntPtr.Zero,
                IntPtr.Zero,
                false,
                CREATE_UNICODE_ENVIRONMENT | NORMAL_PRIORITY_CLASS,
                envBlock,
                workingDir,
                ref si,
                out pi))
            {
                throw new Exception("CreateProcessAsUserW failed: Win32=" + Marshal.GetLastWin32Error());
            }

            int pid = pi.dwProcessId;
            CloseHandle(pi.hThread);
            CloseHandle(pi.hProcess);
            return "OK PID=" + pid;
        }
        finally
        {
            if (envBlock != IntPtr.Zero) DestroyEnvironmentBlock(envBlock);
            if (primaryToken != IntPtr.Zero) CloseHandle(primaryToken);
            if (userToken != IntPtr.Zero) CloseHandle(userToken);
        }
    }
}
"@

try {
    Add-Type -TypeDefinition $code -Language CSharp
    $res = [Mt5SessionLauncher]::Launch([uint32]$SessionId, $ExePath, $Arguments, $WorkingDir)
    [System.IO.File]::WriteAllText($LogPath, $res, [System.Text.Encoding]::UTF8)
} catch {
    [System.IO.File]::WriteAllText($LogPath, ("ERROR: " + $_.Exception.ToString()), [System.Text.Encoding]::UTF8)
    exit 1
}
'@

    try {
        if (Test-Path -LiteralPath $logPath) { Remove-Item -LiteralPath $logPath -Force -ErrorAction SilentlyContinue }
        [System.IO.File]::WriteAllText($helperPath, $helperScript, [System.Text.Encoding]::UTF8)

        $psArgs = "-NoProfile -ExecutionPolicy Bypass -File `"$helperPath`" -SessionId $targetSession -ExePath `"$TerminalPath`" -ArgumentsB64 $argsB64 -WorkingDir `"$WorkingDirectory`" -LogPath `"$logPath`""
        $action = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument $psArgs
        $principal = New-ScheduledTaskPrincipal -UserId 'NT AUTHORITY\SYSTEM' -LogonType ServiceAccount -RunLevel Highest
        $settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
        Register-ScheduledTask -TaskName $helperTaskName -Action $action -Principal $principal -Settings $settings -Force | Out-Null

        Write-DeployLog "检测到活动桌面会话 SessionId=$targetSession (explorer PID=$($explorer.Id))，正在定向拉起 MT5 ($TerminalPath $StartArguments)..."
        Start-ScheduledTask -TaskName $helperTaskName | Out-Null

        for ($i = 0; $i -lt 60; $i++) {
            Start-Sleep -Seconds 1
            if (Test-Path -LiteralPath $logPath -PathType Leaf) { break }
        }
        if (Test-Path -LiteralPath $logPath -PathType Leaf) {
            $launchResult = (Get-Content -LiteralPath $logPath -Raw -ErrorAction SilentlyContinue).Trim()
            Write-DeployLog "桌面会话拉起结果：$launchResult"
            if ($launchResult -like 'OK PID=*') {
                return $true
            }
        }
        else {
            Write-DeployLog "桌面会话拉起未返回结果日志，将回退到普通交互计划任务。"
        }
        return $false
    }
    catch {
        Write-DeployLog "桌面会话定向拉起异常（将回退普通交互计划任务）：$($_.Exception.Message)"
        return $false
    }
    finally {
        Unregister-ScheduledTask -TaskName $helperTaskName -Confirm:$false -ErrorAction SilentlyContinue | Out-Null
        Remove-Item -LiteralPath $helperPath, $logPath -Force -ErrorAction SilentlyContinue
    }
}

function Start-And-VerifyMt5Terminal {
    param(
        [Parameter(Mandatory = $true)][object]$Manifest,
        [Parameter(Mandatory = $true)][string]$TerminalPath,
        [Parameter(Mandatory = $true)][string]$DataRoot,
        [Parameter(Mandatory = $true)][string]$TaskName
    )

    $startupExpert = @($Manifest.experts | Where-Object { $_.role -eq 'startup' }) | Select-Object -First 1
    if ($null -eq $startupExpert) {
        throw 'Manifest must declare one expert with role=startup.'
    }

    $startupRelWin = $startupExpert.targetRelDir -replace '/', '\'
    $configPath = Join-Path $DataRoot $Manifest.startupConfigName
    $startupConfig = @(
        '[StartUp]'
        "Expert=$startupRelWin\$($startupExpert.name)"
        "ExpertParameters=$($startupExpert.presetFileName)"
        "Symbol=$($Manifest.startupSymbol)"
        "Period=$($Manifest.startupPeriod)"
    ) -join "`r`n"
    $startupConfig += "`r`n"
    [System.IO.File]::WriteAllText($configPath, $startupConfig, [System.Text.Encoding]::Unicode)

    $terminalName = [System.IO.Path]::GetFileName($TerminalPath)
    $startArguments = '/portable /config:"' + $configPath + '"'
    $identity = [System.Security.Principal.WindowsIdentity]::GetCurrent()
    $action = New-ScheduledTaskAction -Execute $TerminalPath -Argument $startArguments -WorkingDirectory $DataRoot
    $principal = New-ScheduledTaskPrincipal -UserId $identity.Name -LogonType Interactive -RunLevel Highest
    $settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    Register-ScheduledTask -TaskName $TaskName -Action $action -Principal $principal -Settings $settings -Force | Out-Null

    $deployStartLocal = Get-Date
    $deployStartDateStr = $deployStartLocal.ToString('yyyyMMdd')
    $launchedDirect = Start-Mt5InActiveDesktopSession -TerminalPath $TerminalPath -StartArguments $startArguments -WorkingDirectory $DataRoot -TaskName $TaskName
    if (-not $launchedDirect) {
        Write-DeployLog "Starting MT5 via scheduled task $TaskName as $($identity.Name) ($TerminalPath $startArguments)..."
        Start-ScheduledTask -TaskName $TaskName | Out-Null
    }

    $started = @()
    for ($attempt = 0; $attempt -lt 15; $attempt++) {
        Start-Sleep -Seconds 2
        $started = @(Get-CimInstance Win32_Process -Filter "Name='$terminalName'" | Where-Object {
            $_.SessionId -gt 0 -and $_.ExecutablePath -and [string]::Equals(
                [System.IO.Path]::GetFullPath($_.ExecutablePath), $TerminalPath,
                [System.StringComparison]::OrdinalIgnoreCase)
        })
        if ($started.Count -gt 0) { break }
    }
    if ($started.Count -eq 0) {
        $taskInfo = Get-ScheduledTaskInfo -TaskName $TaskName
        throw "MT5 did not start in a desktop session for $TerminalPath. Task result: $($taskInfo.LastTaskResult)."
    }
    if ($started.Count -gt 1) {
        $pids = ($started | ForEach-Object { $_.ProcessId }) -join ', '
        throw "检测到多个桌面 MT5 进程同时运行（PIDs: $pids），无法保证单实例运行。"
    }

    $targetPid = $started[0].ProcessId
    $expectedNames = @($Manifest.experts | ForEach-Object { $_.name })
    $printedLogLines = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::Ordinal)
    $loadCounts = @{}
    $allLoaded = $false
    # 双端 MT5 在低内存主机并发冷启动可能耗时 60~130 秒，放宽至 180 秒截止时间且就绪即提前退出。
    $verifyDeadline = [DateTime]::UtcNow.AddSeconds(180)

    while ([DateTime]::UtcNow -lt $verifyDeadline) {
        Start-Sleep -Seconds 3
        Get-Process -Id $targetPid -ErrorAction Stop | Out-Null

        $logDateStr = (Get-Date).ToString('yyyyMMdd')
        $terminalLogPath = Join-Path $DataRoot ("Logs\" + $logDateStr + '.log')
        if (-not (Test-Path -LiteralPath $terminalLogPath -PathType Leaf)) { continue }

        foreach ($en in $expectedNames) { $loadCounts[$en] = 0 }
        $cutoffTime = if ($logDateStr -eq $deployStartDateStr) { $deployStartLocal.AddSeconds(-2).TimeOfDay } else { [TimeSpan]::Zero }
        $recentLines = @(Get-Content -LiteralPath $terminalLogPath -Tail 250 -ErrorAction SilentlyContinue)

        foreach ($line in $recentLines) {
            if ($line -match '^[^\t]+\t\d+\t(\d{2}:\d{2}:\d{2}\.\d{3})\t(Startup|Experts|MQL5)\t(.*)$') {
                $ts = [TimeSpan]::Zero
                if ([TimeSpan]::TryParse($Matches[1], [ref]$ts) -and $ts -ge $cutoffTime) {
                    $src = $Matches[2]
                    $msg = $Matches[3]

                    foreach ($expert in $Manifest.experts) {
                        $escaped = [regex]::Escape($expert.name)
                        if ($src -eq 'Experts' -and $msg -match "expert\s+$escaped\b.*initialization failed") {
                            throw "检测到 $($expert.name) 初始化失败：$line"
                        }
                        if ($src -eq 'Experts' -and $msg -match "expert\s+$escaped\b.*loaded successfully") {
                            $loadCounts[$expert.name]++
                        }
                    }

                    $expertPattern = ($expectedNames | ForEach-Object { [regex]::Escape($_) }) -join '|'
                    $presetPattern = ($Manifest.experts | ForEach-Object { [regex]::Escape($_.presetFileName) }) -join '|'
                    $cfgPattern = [regex]::Escape($Manifest.startupConfigName)
                    if ($msg -match "$expertPattern|$presetPattern|$cfgPattern") {
                        if ($printedLogLines.Add($line)) {
                            Write-DeployLog "MT5 启动日志：$line"
                        }
                    }
                }
            }
        }

        foreach ($expert in $Manifest.experts) {
            if ($expert.expectSingleLoad -and $loadCounts[$expert.name] -gt 1) {
                throw "检测到本次重启加载了 $($loadCounts[$expert.name]) 个 $($expert.name) 实例，违反单实例约束。"
            }
        }

        $missingLoads = @($Manifest.experts | Where-Object { $loadCounts[$_.name] -lt 1 } | ForEach-Object { $_.name })
        if ($missingLoads.Count -eq 0) {
            $allLoaded = $true
            break
        }
    }

    if (-not $allLoaded) {
        $missing = @($Manifest.experts | Where-Object { $loadCounts[$_.name] -lt 1 } | ForEach-Object { $_.name })
        throw "超时未在终端日志中观察到以下 EA 加载成功：$($missing -join ', ')"
    }

    try {
        $tcp = @(Get-NetTCPConnection -ErrorAction SilentlyContinue | Where-Object { $_.LocalPort -eq 9977 -or $_.RemotePort -eq 9977 })
        foreach ($conn in $tcp) {
            Write-DeployLog "TCP 9977 状态：$($conn.LocalAddress):$($conn.LocalPort) -> $($conn.RemoteAddress):$($conn.RemotePort) State=$($conn.State) PID=$($conn.OwningProcess)"
        }
    }
    catch { }

    Write-DeployLog "Deployment verified: PID $targetPid (session $($started[0].SessionId)) loaded [$($expectedNames -join ', ')] cleanly."
}

function Suspend-OpenOrdersNextIfTargetMt5 {
    param([Parameter(Mandatory = $true)][string]$TerminalPath)

    $svc = Get-Service -Name 'OpenOrdersNext' -ErrorAction SilentlyContinue
    if ($null -eq $svc -or $svc.Status -ne 'Running') {
        return $false
    }

    $boundPath = $null
    $regPath = 'HKLM:\SYSTEM\CurrentControlSet\Services\OpenOrdersNext\Parameters'
    if (Test-Path -LiteralPath $regPath) {
        $envList = @((Get-ItemProperty -LiteralPath $regPath -ErrorAction SilentlyContinue).AppEnvironmentExtra)
        foreach ($item in $envList) {
            if ($item -match '^(?:OPENORDERS_MT5_TERMINAL_PATH|MT5_TERMINAL_PATH)=(.+)$') {
                $boundPath = $Matches[1].Trim()
                break
            }
        }
    }

    if ([string]::IsNullOrWhiteSpace($boundPath)) {
        return $false
    }
    if (-not [string]::Equals([System.IO.Path]::GetFullPath($boundPath), $TerminalPath, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $false
    }

    Write-DeployLog "检测到 OpenOrdersNext 服务绑定了当前主 MT5（$TerminalPath），重启 MT5 前先暂停该服务以防抢占 IPC/MCP 端口..."
    Stop-Service -Name 'OpenOrdersNext' -Force -ErrorAction Stop
    (Get-Service -Name 'OpenOrdersNext').WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))

    # 清理可能残留的 Session 0 同路径 terminal64.exe，避免占用 IPC 与 22346 MCP 端口
    $terminalName = [System.IO.Path]::GetFileName($TerminalPath)
    $stray = @(Get-CimInstance Win32_Process -Filter "Name='$terminalName'" -ErrorAction SilentlyContinue | Where-Object {
        $_.SessionId -eq 0 -and $_.ExecutablePath -and [string]::Equals(
            [System.IO.Path]::GetFullPath($_.ExecutablePath), $TerminalPath,
            [System.StringComparison]::OrdinalIgnoreCase)
    })
    foreach ($p in $stray) {
        Write-DeployLog "正在清理残留 Session 0 终端进程：$($p.Name) (PID $($p.ProcessId))"
        Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
    }
    return $true
}

function Resume-OpenOrdersNextService {
    $svc = Get-Service -Name 'OpenOrdersNext' -ErrorAction SilentlyContinue
    if ($null -eq $svc) { return }
    if ($svc.Status -ne 'Running') {
        Write-DeployLog "正在恢复 OpenOrdersNext 服务..."
        Start-Service -Name 'OpenOrdersNext' -ErrorAction Stop
        (Get-Service -Name 'OpenOrdersNext').WaitForStatus('Running', [TimeSpan]::FromSeconds(30))
        Write-DeployLog "OpenOrdersNext 服务已恢复运行。"
    }
}

# ---- 主入口 ----
$pausedOpenOrdersNext = $false
try {
    $manifest = Get-Content -LiteralPath $ManifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $terminalPath = [System.IO.Path]::GetFullPath($manifest.terminalExe)
    $dataRoot = Split-Path -Path $terminalPath -Parent
    $metaEditorPath = Join-Path $dataRoot 'metaeditor64.exe'

    if (-not (Test-Path -LiteralPath $terminalPath -PathType Leaf)) {
        throw "MT5 terminal executable not found: $terminalPath"
    }
    if (-not (Test-Path -LiteralPath $metaEditorPath -PathType Leaf)) {
        throw "MetaEditor executable not found: $metaEditorPath"
    }

    $stagingRoot = [System.IO.Path]::GetFullPath($manifest.remoteStagingRoot)
    $buildRoot = Join-Path $stagingRoot 'build'
    $srcRoot = Join-Path $buildRoot 'src'
    $presetsStageDir = Join-Path $stagingRoot 'presets'
    $artifactsRoot = Join-Path $stagingRoot 'artifacts'

    foreach ($expert in $manifest.experts) {
        $stagedPreset = Join-Path $presetsStageDir $expert.presetFileName
        if (-not (Test-Path -LiteralPath $stagedPreset -PathType Leaf)) {
            throw "Uploaded preset missing: $stagedPreset"
        }
        $actualPresetHash = (Get-FileHash -LiteralPath $stagedPreset -Algorithm SHA256).Hash
        if ($actualPresetHash -ne $expert.presetSha256) {
            throw "Uploaded preset hash mismatch for $($expert.presetFileName): expected $($expert.presetSha256), got $actualPresetHash"
        }
    }

    if (Test-Path -LiteralPath $srcRoot) {
        Remove-Item -LiteralPath $srcRoot -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $srcRoot | Out-Null
    Expand-Archive -LiteralPath (Join-Path $buildRoot 'sources.zip') -DestinationPath $srcRoot -Force

    $compiledHashes = @{}
    foreach ($expert in $manifest.experts) {
        $sourceRelWin = $expert.sourceRel -replace '/', '\'
        $mainSource = Join-Path $srcRoot $sourceRelWin
        $builtEx5 = [System.IO.Path]::ChangeExtension($mainSource, '.ex5')
        $compileLog = Join-Path $buildRoot ("compile-$($expert.name).log")
        $stageEx5 = Join-Path $artifactsRoot $expert.ex5Name
        $compiledHashes[$expert.name] = Compile-Mt5Expert -MetaEditorPath $metaEditorPath -MainSource $mainSource -BuiltEx5 $builtEx5 -CompileLog $compileLog -StageEx5 $stageEx5
    }

    $pathBytes = [Text.Encoding]::Unicode.GetBytes($terminalPath.ToLowerInvariant())
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $taskSuffix = ([BitConverter]::ToString($sha.ComputeHash($pathBytes))).Replace('-', '').Substring(0, 12)
    }
    finally {
        $sha.Dispose()
    }
    $taskName = "$($manifest.taskNamePrefix)-$taskSuffix"

    $pausedOpenOrdersNext = Suspend-OpenOrdersNextIfTargetMt5 -TerminalPath $terminalPath

    Stop-TargetMt5Processes -TerminalPath $terminalPath -DataRoot $dataRoot -TaskName $taskName

    Install-ZmqLibraries -SrcRoot $srcRoot -DataRoot $dataRoot

    $chartExperts = @($manifest.experts | Where-Object { $_.role -eq 'chart' })
    Sync-Mt5ChartsAndTemplates -DataRoot $dataRoot -ChartExperts $chartExperts -PresetsStageDir $presetsStageDir

    Install-Mt5Artifacts -Manifest $manifest -ArtifactsRoot $artifactsRoot -PresetsStageDir $presetsStageDir -DataRoot $dataRoot -CompiledHashes $compiledHashes

    Start-And-VerifyMt5Terminal -Manifest $manifest -TerminalPath $terminalPath -DataRoot $dataRoot -TaskName $taskName
}
catch {
    Write-DeployLog ("MT5 deployment failed: " + $_.Exception.Message)
    Write-DeployLog $_.ScriptStackTrace
    Write-Error $_ -ErrorAction Continue
    exit 1
}
finally {
    if ($pausedOpenOrdersNext) {
        try {
            Resume-OpenOrdersNextService
        }
        catch {
            Write-DeployLog ("恢复 OpenOrdersNext 服务失败: " + $_.Exception.Message)
        }
    }
}
