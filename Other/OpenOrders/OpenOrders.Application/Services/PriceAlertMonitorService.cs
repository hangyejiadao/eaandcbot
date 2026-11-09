using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>价格提醒后台监控：每 20 秒按品种读取 EA 的最新一根 M1 收盘价，
/// 命中的提醒置为已触发并经微信队列推送给所属用户；触发为一次性语义，不重复通知。</summary>
/// <param name="scopes">为每轮扫描创建独立作用域（数据库与 EA 客户端均为作用域服务）的工厂。</param>
/// <param name="weixinQueue">把提醒文字排队投递到用户微信的队列（单例）。</param>
/// <param name="logger">后台监控诊断日志。</param>
public sealed class PriceAlertMonitorService(
IServiceScopeFactory scopes,
WeixinOutboundQueue weixinQueue,
ILogger<PriceAlertMonitorService> logger): BackgroundService
{
/// <summary>两轮扫描之间的间隔；过密会给 EA 通道叠加无谓请求。</summary>
private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(20);

/// <summary>循环扫描活跃提醒；单个品种读取失败只跳过该品种，宿主停止时退出。</summary>
/// <param name="stoppingToken">网站宿主停止标记。</param>
/// <returns>后台监控生命周期任务。</returns>
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
try
{
while (!stoppingToken.IsCancellationRequested)
{
try
{
await ScanOnceAsync(stoppingToken);
}
catch (Exception exception) when (exception is not OperationCanceledException)
{
logger.LogError(exception, "价格提醒扫描失败");
}

await Task.Delay(ScanInterval, stoppingToken);
}
}
catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
{
// 正常关闭，未触发的提醒保留在数据库中，下次启动继续监控。
}
}

/// <summary>执行一轮扫描：加载全部活跃提醒，按品种取最新价，命中后先落库再推送微信。</summary>
/// <param name="cancellationToken">宿主停止标记。</param>
/// <returns>本轮扫描任务。</returns>
private async Task ScanOnceAsync(CancellationToken cancellationToken)
{
var triggered = new List<(PriceAlert Alert, decimal Price)>();
await using (AsyncServiceScope scope = scopes.CreateAsyncScope())
{
OpenOrdersDbContext database = scope.ServiceProvider.GetRequiredService<OpenOrdersDbContext>();
EaOrderClient eaOrderClient = scope.ServiceProvider.GetRequiredService<EaOrderClient>();
List<PriceAlert> active = await database.PriceAlerts
.Where(item => item.IsActive)
.ToListAsync(cancellationToken);
foreach (IGrouping<string, PriceAlert> group in active.GroupBy(item => item.Symbol, StringComparer.OrdinalIgnoreCase))
{
decimal? latestPrice = await ReadLatestPriceAsync(eaOrderClient, group.Key, cancellationToken);
if (latestPrice == null)
{
continue;
}

foreach (PriceAlert alert in group)
{
if (PriceAlertEvaluator.ShouldTrigger(alert.Condition, latestPrice.Value, alert.TargetPrice))
{
alert.IsActive = false;
alert.TriggeredUtc = DateTime.UtcNow;
alert.TriggeredPrice = latestPrice.Value;
triggered.Add((alert, latestPrice.Value));
}
}
}

if (triggered.Count > 0)
{
await database.SaveChangesAsync(cancellationToken);
}
}

foreach ((PriceAlert alert, decimal price) in triggered)
{
string directionText = string.Equals(alert.Condition, "Above", StringComparison.OrdinalIgnoreCase)? "高于": "低于";
string noteText = string.IsNullOrWhiteSpace(alert.Note)? "": $"（备注：{alert.Note}）";
string text = $"{alert.Symbol} 现价 {FormatPrice(price)} 已{directionText}提醒价 {FormatPrice(alert.TargetPrice)}{noteText}";
try
{
await weixinQueue.SendAsync(alert.UserName, text, $"price-alert-{alert.Id}", cancellationToken);
logger.LogInformation(
"价格提醒已触发并推送，用户={UserName}，提醒={AlertId}，品种={Symbol}，现价={Price}，目标价={TargetPrice}",
alert.UserName,
alert.Id,
alert.Symbol,
price,
alert.TargetPrice);
}
catch (Exception exception) when (exception is not OperationCanceledException)
{
// 提醒已按一次性语义落库为已触发，推送失败只记录日志，不重复发送。
logger.LogError(exception, "价格提醒微信推送失败，用户={UserName}，提醒={AlertId}", alert.UserName, alert.Id);
}
}
}

/// <summary>经 EA 通道读取指定品种最新一根 M1 K 线的收盘价；通道不可用或数据异常时返回 null 并记录。</summary>
/// <param name="eaOrderClient">本轮扫描作用域内的 EA 客户端。</param>
/// <param name="symbol">待读取的品种名称。</param>
/// <param name="cancellationToken">宿主停止标记。</param>
/// <returns>最新收盘价；读取失败时为 null。</returns>
private async Task<decimal?> ReadLatestPriceAsync(
EaOrderClient eaOrderClient,
string symbol,
CancellationToken cancellationToken)
{
try
{
string request = $"/api/GetChartHistory?Symbol={Uri.EscapeDataString(symbol)}&Period=M1&Count=10";
string response = await eaOrderClient.SendAsync(request, cancellationToken);
using JsonDocument document = JsonDocument.Parse(response);
if (document.RootElement.ValueKind!= JsonValueKind.Array || document.RootElement.GetArrayLength() == 0)
{
return null;
}

JsonElement last = document.RootElement[document.RootElement.GetArrayLength() - 1];
if (last.TryGetProperty("close", out JsonElement close) && close.TryGetDecimal(out decimal price))
{
return price;
}

if (last.TryGetProperty("Close", out JsonElement closePascal) && closePascal.TryGetDecimal(out decimal pricePascal))
{
return pricePascal;
}

return null;
}
catch (Exception exception) when (exception is not OperationCanceledException)
{
logger.LogError(exception, "价格提醒读取最新价失败，品种={Symbol}", symbol);
return null;
}
}

/// <summary>把价格格式化为通知文本：去掉无意义的尾随零，使用固定小数点。</summary>
/// <param name="price">待格式化的价格。</param>
/// <returns>格式化后的价格文本。</returns>
private static string FormatPrice(decimal price)
{
return price.ToString("0.#####", CultureInfo.InvariantCulture);
}
}
