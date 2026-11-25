using System.Globalization;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Application.Services;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Logging;

/// <summary>
/// 一次磁盘用量测量的结果，包含总容量、可用空间和使用率，供告警判断与通知文案共用。
/// </summary>
public sealed record DiskUsageSnapshot
{
/// <summary>
/// 获取磁盘总容量，单位为字节。
/// </summary>
public long TotalBytes { get; init;}

/// <summary>
/// 获取磁盘可用空间，单位为字节。
/// </summary>
public long AvailableBytes { get; init;}

/// <summary>
/// 获取磁盘使用率，范围为 0 到 100，保留一位小数。
/// </summary>
public double UsagePercent { get; init;}

/// <summary>
/// 按总容量和可用空间计算使用率；总容量无效时返回 0，避免误报。
/// </summary>
/// <param name="totalBytes">磁盘总容量，单位为字节。</param>
/// <param name="availableBytes">磁盘可用空间，单位为字节。</param>
/// <returns>0 到 100 之间、保留一位小数的使用率。</returns>
public static double CalculateUsagePercent(long totalBytes, long availableBytes)
{
if (totalBytes <= 0)
{
return 0;
}

long usedBytes = totalBytes - Math.Max(availableBytes, 0);
double percent = usedBytes * 100d / totalBytes;
return Math.Round(Math.Clamp(percent, 0, 100), 1);
}

/// <summary>
/// 判断使用率是否达到或超过告警阈值。
/// </summary>
/// <param name="thresholdPercent">告警阈值，单位为百分比。</param>
/// <returns>达到或超过阈值时返回 true。</returns>
public bool IsOverThreshold(double thresholdPercent)
{
return UsagePercent >= thresholdPercent;
}
}

/// <summary>
/// 一次磁盘检查的结果：当前用量、是否超限以及通知实际发出的通道。
/// </summary>
public sealed record DiskMonitorResult
{
/// <summary>
/// 获取本次测得的磁盘用量快照；测量失败时为 null。
/// </summary>
public DiskUsageSnapshot? Snapshot { get; init;}

/// <summary>
/// 获取日志目录占用空间，单位为字节；统计失败时为 -1。
/// </summary>
public long LogDirectoryBytes { get; init;} = -1;

/// <summary>
/// 获取本次检查时磁盘使用率是否达到告警阈值。
/// </summary>
public bool OverThreshold { get; init;}

/// <summary>
/// 获取本次是否已通过微信发出告警。
/// </summary>
public bool WeixinSent { get; init;}

/// <summary>
/// 获取本次是否已通过邮件发出告警。
/// </summary>
public bool EmailSent { get; init;}

/// <summary>
/// 获取本次未通知或测量失败的原因说明；已正常通知时为 null。
/// </summary>
public string? Note { get; init;}
}

/// <summary>
/// 检查应用所在磁盘的使用率；达到阈值时通过已绑定的微信私聊和已配置的邮件同时发出告警，
/// 同一次超限在冷却期内只通知一次，使用率回落到阈值以下后自动重新布防。
/// </summary>
/// <param name="database">读取微信绑定与邮件配置的主数据库。</param>
/// <param name="weixinDelivery">向已绑定微信私聊直接投递文字的服务。</param>
/// <param name="emailService">按已配置的邮件配置发送邮件的服务。</param>
/// <param name="configuration">提供日志目录配置的应用配置。</param>
/// <param name="environment">提供应用内容根目录的宿主环境。</param>
/// <param name="clock">提供当前 UTC 时间。</param>
/// <param name="logger">记录检查结果与通知失败原因。</param>
public sealed class DiskMonitorService(
OpenOrdersDbContext database,
WeixinDirectDeliveryService weixinDelivery,
AiEmailService emailService,
IConfiguration configuration,
IHostEnvironment environment,
TimeProvider clock,
ILogger<DiskMonitorService> logger)
{
/// <summary>
/// 磁盘使用率告警阈值的默认值，单位为百分比；可通过配置 OpenOrders:DiskMonitorThresholdPercent 覆盖。
/// </summary>
public const double DefaultThresholdPercent = 90;

/// <summary>
/// 同一次超限两次通知之间的最短间隔，避免告警刷屏。
/// </summary>
public static readonly TimeSpan NotifyCooldown = TimeSpan.FromHours(24);

/// <summary>
/// 保护通知冷却状态的同步锁；冷却状态只保存在进程内，应用重启后重新计时。
/// </summary>
private static readonly object StateLock = new();

/// <summary>
/// 最近一次成功发出告警的 UTC 时间；从未发出时为最小值。
/// </summary>
private static DateTime lastNotifiedUtc = DateTime.MinValue;

/// <summary>
/// 执行一次磁盘检查；超限且不在冷却期内时同时发出微信和邮件告警。
/// </summary>
/// <param name="cancellationToken">宿主取消标记。</param>
/// <returns>本次检查与通知结果。</returns>
public async Task<DiskMonitorResult> CheckAsync(CancellationToken cancellationToken)
{
string logDirectory = ResolveLogDirectory();
DiskUsageSnapshot snapshot;
try
{
string? root = Path.GetPathRoot(logDirectory);
var drive = new DriveInfo(string.IsNullOrWhiteSpace(root)? logDirectory: root);
snapshot = new DiskUsageSnapshot
{
TotalBytes = drive.TotalSize,
AvailableBytes = drive.AvailableFreeSpace,
UsagePercent = DiskUsageSnapshot.CalculateUsagePercent(drive.TotalSize, drive.AvailableFreeSpace)
};
}
catch (Exception exception)
{
logger.LogError(exception, "磁盘监控读取磁盘用量失败，日志目录={LogDirectory}", logDirectory);
return new DiskMonitorResult
{
Note = "读取磁盘用量失败，详见服务日志。"
};
}

long logDirectoryBytes = MeasureDirectoryBytes(logDirectory);
double thresholdPercent = ResolveThresholdPercent();
bool overThreshold = snapshot.IsOverThreshold(thresholdPercent);
if (!overThreshold)
{
lock (StateLock)
{
lastNotifiedUtc = DateTime.MinValue;
}

logger.LogInformation(
"磁盘监控：使用率 {UsagePercent}%，未达到告警阈值 {ThresholdPercent}%",
snapshot.UsagePercent,
thresholdPercent);
return new DiskMonitorResult
{
Snapshot = snapshot,
LogDirectoryBytes = logDirectoryBytes
};
}

DateTime nowUtc = clock.GetUtcNow().UtcDateTime;
lock (StateLock)
{
if (nowUtc - lastNotifiedUtc < NotifyCooldown)
{
logger.LogInformation(
"磁盘监控：使用率 {UsagePercent}% 已超限，但距上次通知不足 {CooldownHours} 小时，本次不重复通知",
snapshot.UsagePercent,
NotifyCooldown.TotalHours);
return new DiskMonitorResult
{
Snapshot = snapshot,
LogDirectoryBytes = logDirectoryBytes,
OverThreshold = true,
Note = "已超限，处于通知冷却期。"
};
}
}

string message = BuildAlertMessage(snapshot, logDirectoryBytes, nowUtc);
string alertKey = $"disk-monitor-{nowUtc:yyyyMMddHH}";
bool weixinSent = await SendWeixinAsync(message, alertKey, cancellationToken);
bool emailSent = await SendEmailAsync(message, snapshot, alertKey, cancellationToken);
if (weixinSent || emailSent)
{
lock (StateLock)
{
lastNotifiedUtc = nowUtc;
}
}

string? note = weixinSent || emailSent? null: "已超限，但微信与邮件均未发出，下个周期将重试。";
return new DiskMonitorResult
{
Snapshot = snapshot,
LogDirectoryBytes = logDirectoryBytes,
OverThreshold = true,
WeixinSent = weixinSent,
EmailSent = emailSent,
Note = note
};
}

/// <summary>
/// 读取磁盘告警阈值配置 OpenOrders:DiskMonitorThresholdPercent；未配置或不在 0 到 100 之间时回退默认值。
/// </summary>
/// <returns>生效的告警阈值，单位为百分比。</returns>
private double ResolveThresholdPercent()
{
string? configured = configuration["OpenOrders:DiskMonitorThresholdPercent"];
if (double.TryParse(configured, NumberStyles.Float, CultureInfo.InvariantCulture, out double percent)
&& percent > 0
&& percent <= 100)
{
return percent;
}

return DefaultThresholdPercent;
}

/// <summary>
/// 按与 Program.cs 相同的规则解析日志目录：读取 OpenOrders:LogDirectory 配置，相对路径以内容根目录为基准。
/// </summary>
/// <returns>日志目录的完整路径。</returns>
private string ResolveLogDirectory()
{
string configuredLogDirectory = configuration["OpenOrders:LogDirectory"]?? "logs";
return Path.GetFullPath(configuredLogDirectory, environment.ContentRootPath);
}

/// <summary>
/// 递归统计目录占用空间；个别文件读取失败时跳过并在最后统一记录一次。
/// </summary>
/// <param name="directory">需要统计的目录完整路径。</param>
/// <returns>目录占用字节数；目录不存在时为 0，整体统计失败时为 -1。</returns>
private long MeasureDirectoryBytes(string directory)
{
if (!Directory.Exists(directory))
{
return 0;
}

long totalBytes = 0;
int failedFiles = 0;
Exception? firstFailure = null;
try
{
foreach (string filePath in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
{
try
{
totalBytes += new FileInfo(filePath).Length;
}
catch (Exception exception)
{
failedFiles++;
firstFailure??= exception;
}
}
}
catch (Exception exception)
{
logger.LogError(exception, "磁盘监控统计日志目录大小失败，目录={LogDirectory}", directory);
return -1;
}

if (firstFailure!= null)
{
logger.LogError(
firstFailure,
"磁盘监控统计日志目录时有 {FailedFiles} 个文件读取失败，目录={LogDirectory}",
failedFiles,
directory);
}

return totalBytes;
}

/// <summary>
/// 生成告警正文：当前使用率、剩余空间、日志目录占用和检查时间（北京时间）。
/// </summary>
/// <param name="snapshot">本次测得的磁盘用量快照。</param>
/// <param name="logDirectoryBytes">日志目录占用字节数；统计失败时为 -1。</param>
/// <param name="nowUtc">本次检查的 UTC 时间。</param>
/// <returns>可直接发送到微信和邮件的纯文本告警。</returns>
private static string BuildAlertMessage(DiskUsageSnapshot snapshot, long logDirectoryBytes, DateTime nowUtc)
{
TimeZoneInfo beijingZone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
DateTime beijingNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, beijingZone);
string percent = snapshot.UsagePercent.ToString("0.0", CultureInfo.InvariantCulture);
string available = FormatGigabytes(snapshot.AvailableBytes);
string total = FormatGigabytes(snapshot.TotalBytes);
string logSize = logDirectoryBytes < 0? "统计失败": FormatGigabytes(logDirectoryBytes);
string time = beijingNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
return $"\n服务器磁盘使用率已达 {percent}%（剩余 {available} / 共 {total}），日志目录占用 {logSize}。\n文件日志已设置为只保留最近 3 天；如使用率持续上升，请检查 Docker 日志、旧部署包等大文件。\n时间：{time}（北京时间）";
}

/// <summary>
/// 把字节数格式化为保留一位小数的 GB 文本。
/// </summary>
/// <param name="bytes">字节数。</param>
/// <returns>例如 12.3 GB 的文本。</returns>
private static string FormatGigabytes(long bytes)
{
double gigabytes = bytes / 1024d / 1024d / 1024d;
return gigabytes.ToString("0.0", CultureInfo.InvariantCulture) + " GB";
}

/// <summary>
/// 把告警发送到最早绑定的可用微信私聊；没有可用绑定或发送失败时记录原因并返回 false。
/// </summary>
/// <param name="message">告警正文。</param>
/// <param name="alertKey">本轮告警的幂等标识。</param>
/// <param name="cancellationToken">宿主取消标记。</param>
/// <returns>微信接口确认接收时返回 true。</returns>
private async Task<bool> SendWeixinAsync(string message, string alertKey, CancellationToken cancellationToken)
{
string? owner = await database.WeixinAccounts
.AsNoTracking()
.Where(item => item.Status!= "expired" && item.AllowedUserId!= "")
.OrderBy(item => item.UserName)
.Select(item => item.UserName)
.FirstOrDefaultAsync(cancellationToken);
if (owner == null)
{
logger.LogWarning("磁盘告警未发送微信：尚无可用的微信绑定。");
return false;
}

using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
timeout.CancelAfter(TimeSpan.FromSeconds(20));
try
{
await weixinDelivery.SendAsync(owner, message, alertKey, timeout.Token);
return true;
}
catch (Exception exception)
{
logger.LogError(exception, "磁盘告警微信发送失败，用户={UserName}", owner);
return false;
}
}

/// <summary>
/// 把告警发送到第一个已启用邮件配置的固定收件邮箱；没有可用配置或发送失败时记录原因并返回 false。
/// </summary>
/// <param name="message">告警正文。</param>
/// <param name="snapshot">本次测得的磁盘用量快照，用于生成邮件主题。</param>
/// <param name="alertKey">本轮告警的去重键。</param>
/// <param name="cancellationToken">宿主取消标记。</param>
/// <returns>邮件发送成功时返回 true。</returns>
private async Task<bool> SendEmailAsync(
string message,
DiskUsageSnapshot snapshot,
string alertKey,
CancellationToken cancellationToken)
{
var configuration = await database.AiConfigurations
.AsNoTracking()
.Where(item => item.Kind == "email" && item.Enabled && item.Secret!= "")
.OrderBy(item => item.Id)
.Select(item => new { item.Id, item.UserName})
.FirstOrDefaultAsync(cancellationToken);
if (configuration == null)
{
logger.LogWarning("磁盘告警未发送邮件：尚未配置已启用的邮件配置。");
return false;
}

string percent = snapshot.UsagePercent.ToString("0.0", CultureInfo.InvariantCulture);
string subject = $"服务器磁盘使用率告警：{percent}%";
using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
timeout.CancelAfter(TimeSpan.FromSeconds(30));
try
{
AiEmailResult result = await emailService.SendAsync(
configuration.UserName,
configuration.Id,
subject,
message,
alertKey,
0,
timeout.Token);
if (!result.Success)
{
logger.LogWarning("磁盘告警邮件未发送成功：{Message}", result.Message);
}

return result.Success;
}
catch (Exception exception)
{
logger.LogError(exception, "磁盘告警邮件发送失败，配置编号={ConfigurationId}", configuration.Id);
return false;
}
}
}
