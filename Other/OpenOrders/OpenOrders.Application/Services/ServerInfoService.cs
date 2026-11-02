using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;

namespace OpenOrders.Application.Services;

/// <summary>采集运行本网站的服务器的硬件与系统信息（CPU 型号与使用率、内存、磁盘、系统与进程），供服务器信息页展示；单个指标采集失败只影响该字段，不影响整份快照。</summary>
/// <param name="logger">记录采集异常的日志组件。</param>
public sealed class ServerInfoService(ILogger<ServerInfoService> logger)
{
    /// <summary>采集一份完整的服务器信息快照；CPU 使用率通过两次系统时间采样（间隔约 500 毫秒）计算。</summary>
    /// <param name="cancellationToken">取消采样的标记。</param>
    /// <returns>服务器信息快照；采集失败的指标以空值或 -1 表示。</returns>
    public async Task<ServerInfoDto> GetServerInfoAsync(CancellationToken cancellationToken)
    {
        double? cpuUsagePercent = await GetCpuUsagePercentAsync(cancellationToken);
        (long totalMemory, long availableMemory) = GetMemoryBytes();
        List<DriveInfoDto> drives = GetDrives();
        using Process currentProcess = Process.GetCurrentProcess();
        ServerInfoDto info = new ServerInfoDto
        {
            MachineName = Environment.MachineName,
            OsDescription = RuntimeInformation.OSDescription,
            CpuName = GetCpuName(),
            LogicalProcessors = Environment.ProcessorCount,
            CpuUsagePercent = cpuUsagePercent,
            TotalMemoryBytes = totalMemory,
            AvailableMemoryBytes = availableMemory,
            Drives = drives,
            SystemUptimeSeconds = Environment.TickCount64 / 1000,
            ProcessWorkingSetBytes = currentProcess.WorkingSet64,
            ProcessPrivateBytes = currentProcess.PrivateMemorySize64,
            ProcessStartedLocal = currentProcess.StartTime,
            FrameworkDescription = RuntimeInformation.FrameworkDescription,
            SampledAtUtc = DateTime.UtcNow
        };
        return info;
    }

    /// <summary>读取 CPU 型号名称：Windows 从注册表读处理器名字符串，其他平台返回空。</summary>
    /// <returns>CPU 型号名称；读取失败时为 <see langword="null"/>。</returns>
    private string? GetCpuName()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            string? name = key?.GetValue("ProcessorNameString") as string;
            return string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "读取 CPU 型号名称失败。");
            return null;
        }
    }

    /// <summary>读取物理内存总量与可用量（字节）：Windows 用 GlobalMemoryStatusEx，其他平台解析 /proc/meminfo。</summary>
    /// <returns>总量与可用量；读取失败时均为 -1。</returns>
    private (long Total, long Available) GetMemoryBytes()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                MemoryStatusEx status = new MemoryStatusEx();
                status.Length = (uint)Marshal.SizeOf<MemoryStatusEx>();
                if (GlobalMemoryStatusEx(ref status))
                {
                    return ((long)status.TotalPhys, (long)status.AvailPhys);
                }

                return (-1, -1);
            }

            long totalKb = -1;
            long availableKb = -1;
            foreach (string line in File.ReadLines("/proc/meminfo"))
            {
                if (line.StartsWith("MemTotal:", StringComparison.Ordinal))
                {
                    totalKb = ParseMeminfoKb(line);
                }
                else if (line.StartsWith("MemAvailable:", StringComparison.Ordinal))
                {
                    availableKb = ParseMeminfoKb(line);
                }
            }

            long total = totalKb > 0 ? totalKb * 1024 : -1;
            long available = availableKb > 0 ? availableKb * 1024 : -1;
            return (total, available);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "读取物理内存信息失败。");
            return (-1, -1);
        }
    }

    /// <summary>解析 /proc/meminfo 中一行（如 "MemTotal: 16384000 kB"）的千字节数值。</summary>
    /// <param name="line">meminfo 的一行文本。</param>
    /// <returns>千字节数值；解析失败时为 -1。</returns>
    private static long ParseMeminfoKb(string line)
    {
        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && long.TryParse(parts[1], out long value))
        {
            return value;
        }

        return -1;
    }

    /// <summary>枚举本机全部就绪的固定磁盘，返回各自的总量、可用量与使用率。</summary>
    /// <returns>磁盘信息列表；单个磁盘读取失败时跳过该盘。</returns>
    private List<DriveInfoDto> GetDrives()
    {
        List<DriveInfoDto> drives = new List<DriveInfoDto>();
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady || drive.DriveType != DriveType.Fixed)
                {
                    continue;
                }

                long total = drive.TotalSize;
                long free = drive.AvailableFreeSpace;
                DriveInfoDto dto = new DriveInfoDto
                {
                    Name = drive.Name,
                    Label = drive.VolumeLabel,
                    TotalBytes = total,
                    FreeBytes = free,
                    UsedPercent = total > 0 ? Math.Round((total - free) * 100.0 / total, 1) : 0
                };
                drives.Add(dto);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "读取磁盘 {DriveName} 信息失败。", drive.Name);
            }
        }

        return drives;
    }

    /// <summary>采样计算整机 CPU 使用率：间隔约 500 毫秒取两次系统时间（Windows）或 /proc/stat（Linux），按空闲占比换算。</summary>
    /// <param name="cancellationToken">取消采样的标记。</param>
    /// <returns>CPU 使用率百分比（0–100，保留一位小数）；平台不支持或采样失败时为 <see langword="null"/>。</returns>
    private async Task<double?> GetCpuUsagePercentAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                if (!GetSystemTimes(out long idle1, out long kernel1, out long user1))
                {
                    return null;
                }

                await Task.Delay(500, cancellationToken);
                if (!GetSystemTimes(out long idle2, out long kernel2, out long user2))
                {
                    return null;
                }

                long idleDelta = idle2 - idle1;
                long totalDelta = (kernel2 - kernel1) + (user2 - user1);
                return ComputeUsagePercent(idleDelta, totalDelta);
            }

            (long idleA, long totalA) = await ReadProcStatAsync(cancellationToken);
            if (totalA <= 0)
            {
                return null;
            }

            await Task.Delay(500, cancellationToken);
            (long idleB, long totalB) = await ReadProcStatAsync(cancellationToken);
            if (totalB <= 0)
            {
                return null;
            }

            return ComputeUsagePercent(idleB - idleA, totalB - totalA);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "采样 CPU 使用率失败。");
            return null;
        }
    }

    /// <summary>按空闲增量与总增量换算 CPU 使用率百分比。</summary>
    /// <param name="idleDelta">采样间隔内的空闲时间增量。</param>
    /// <param name="totalDelta">采样间隔内的总时间增量。</param>
    /// <returns>使用率百分比（0–100，保留一位小数）；总增量不为正时为 <see langword="null"/>。</returns>
    public static double? ComputeUsagePercent(long idleDelta, long totalDelta)
    {
        if (totalDelta <= 0)
        {
            return null;
        }

        double usage = (1.0 - (double)idleDelta / totalDelta) * 100.0;
        return Math.Round(Math.Clamp(usage, 0.0, 100.0), 1);
    }

    /// <summary>读取 Linux /proc/stat 第一行 cpu 累计时间，返回空闲（idle+iowait）与总计。</summary>
    /// <param name="cancellationToken">取消读取的标记。</param>
    /// <returns>空闲与总时间（单位为系统节拍）；读取失败时总计为 -1。</returns>
    private static async Task<(long Idle, long Total)> ReadProcStatAsync(CancellationToken cancellationToken)
    {
        string firstLine = string.Empty;
        await foreach (string line in File.ReadLinesAsync("/proc/stat", cancellationToken))
        {
            firstLine = line;
            break;
        }

        if (!firstLine.StartsWith("cpu ", StringComparison.Ordinal))
        {
            return (0, -1);
        }

        string[] parts = firstLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        long total = 0;
        for (int index = 1; index <= 8 && index < parts.Length; index++)
        {
            if (long.TryParse(parts[index], out long value))
            {
                total += value;
            }
        }

        long idle = 0;
        if (parts.Length > 4 && long.TryParse(parts[4], out long idleValue))
        {
            idle += idleValue;
        }

        if (parts.Length > 5 && long.TryParse(parts[5], out long iowaitValue))
        {
            idle += iowaitValue;
        }

        return (idle, total);
    }

    /// <summary>Windows API：读取整机物理内存状态。</summary>
    /// <param name="buffer">调用前需填好 Length 字段的状态结构。</param>
    /// <returns>调用成功返回 true。</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

    /// <summary>Windows API：读取系统空闲、内核与用户累计时间（内核时间含空闲时间）。</summary>
    /// <param name="idleTime">空闲累计时间（100 纳秒单位）。</param>
    /// <param name="kernelTime">内核累计时间（100 纳秒单位，含空闲）。</param>
    /// <param name="userTime">用户累计时间（100 纳秒单位）。</param>
    /// <returns>调用成功返回 true。</returns>
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out long idleTime, out long kernelTime, out long userTime);

    /// <summary>GlobalMemoryStatusEx 使用的内存状态结构（字段单位为字节）。</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MemoryStatusEx
    {
        /// <summary>结构长度，调用前由调用方填入。</summary>
        public uint Length;

        /// <summary>内存使用率百分比。</summary>
        public uint MemoryLoad;

        /// <summary>物理内存总量（字节）。</summary>
        public ulong TotalPhys;

        /// <summary>可用物理内存（字节）。</summary>
        public ulong AvailPhys;

        /// <summary>页文件总量（字节）。</summary>
        public ulong TotalPageFile;

        /// <summary>可用页文件（字节）。</summary>
        public ulong AvailPageFile;

        /// <summary>虚拟地址空间总量（字节）。</summary>
        public ulong TotalVirtual;

        /// <summary>可用虚拟地址空间（字节）。</summary>
        public ulong AvailVirtual;

        /// <summary>扩展虚拟地址空间可用量（字节）。</summary>
        public ulong AvailExtendedVirtual;
    }
}

/// <summary>服务器信息快照：主机、系统、CPU、内存、磁盘与本站进程状态。</summary>
public sealed class ServerInfoDto
{
    /// <summary>主机名。</summary>
    public string MachineName { get; init; } = "";

    /// <summary>操作系统描述（含版本与架构）。</summary>
    public string OsDescription { get; init; } = "";

    /// <summary>CPU 型号名称；非 Windows 或读取失败时为空。</summary>
    public string? CpuName { get; init; }

    /// <summary>逻辑处理器数量。</summary>
    public int LogicalProcessors { get; init; }

    /// <summary>整机 CPU 使用率百分比（0–100）；采样失败时为空。</summary>
    public double? CpuUsagePercent { get; init; }

    /// <summary>物理内存总量（字节）；读取失败时为 -1。</summary>
    public long TotalMemoryBytes { get; init; }

    /// <summary>可用物理内存（字节）；读取失败时为 -1。</summary>
    public long AvailableMemoryBytes { get; init; }

    /// <summary>固定磁盘列表。</summary>
    public List<DriveInfoDto> Drives { get; init; } = new List<DriveInfoDto>();

    /// <summary>系统已运行秒数（自开机）。</summary>
    public long SystemUptimeSeconds { get; init; }

    /// <summary>本站进程工作集内存（字节）。</summary>
    public long ProcessWorkingSetBytes { get; init; }

    /// <summary>本站进程专用内存（字节）。</summary>
    public long ProcessPrivateBytes { get; init; }

    /// <summary>本站进程启动时间（服务器本地时间）。</summary>
    public DateTime ProcessStartedLocal { get; init; }

    /// <summary>运行时描述（如 .NET 版本）。</summary>
    public string FrameworkDescription { get; init; } = "";

    /// <summary>本次采样的 UTC 时间。</summary>
    public DateTime SampledAtUtc { get; init; }
}

/// <summary>单个固定磁盘的信息。</summary>
public sealed class DriveInfoDto
{
    /// <summary>盘符或挂载点（如 "C:\"）。</summary>
    public string Name { get; init; } = "";

    /// <summary>卷标；未设置时为空字符串。</summary>
    public string Label { get; init; } = "";

    /// <summary>总容量（字节）。</summary>
    public long TotalBytes { get; init; }

    /// <summary>可用空间（字节）。</summary>
    public long FreeBytes { get; init; }

    /// <summary>已用百分比（0–100，保留一位小数）。</summary>
    public double UsedPercent { get; init; }
}
