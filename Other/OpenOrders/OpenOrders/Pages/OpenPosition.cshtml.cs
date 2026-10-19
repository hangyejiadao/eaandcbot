using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NetMQ;
using NetMQ.Sockets;
using OpenOrders.Data;
using OpenOrders.Services;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace OpenOrders.Pages
{
    /// <summary>
    /// 表示需要身份验证的开仓页面模型。
    /// </summary>
    [Authorize]
    public class OpenPositionModel : PageModel
    {
        private readonly ILogger<OpenPositionModel> _logger;
        private readonly IConfiguration _configuration;
        private readonly OpenOrdersDbContext _database;
        private readonly GitHubImageUploader _imageUploader;

        public static IReadOnlyList<ChartStudyOption> AvailableStudies { get; } =
        [
            new("RSI", "STD;RSI"),
            new("MACD", "STD;MACD"),
            new("Bollinger Bands", "STD;Bollinger%20Bands"),
            new("Moving Average", "STD;SMA")
        ];

        private static readonly HashSet<string> AllowedStudyIds = AvailableStudies
            .Select(study => study.Id)
            .ToHashSet(StringComparer.Ordinal);

        [BindProperty]
        public string Symbol { get; set; } = string.Empty;

        public string Notice { get; set; } = string.Empty;
        public List<SelectListItem> Symbols { get; set; } = new();
        [BindProperty]
        public string Reason { get; set; } = string.Empty;

        [BindProperty]
        public double Lot { get; set; }

        [BindProperty]
        public double StopLossPrice { get; set; }

        /// <summary>可选的消息面说明；表单空白会绑定为空值，持久化时统一保存为空字符串。</summary>
        [BindProperty]
        public string? News { get; set; }

        [BindProperty]
        public double PendingPrice { get; set; }

        [BindProperty]
        public double ProfitPoint { get; set; }

        [BindProperty]
        public List<string> SelectedStudies { get; set; } = new();

        public string SavedStudiesJson { get; private set; } = "[]";

        [TempData]
        public string? StudySettingsMessage { get; set; }

        public string? ResultMessage { get; set; }

        public string ActiveTab { get; set; } = "normal";

        public OpenPositionModel(
            ILogger<OpenPositionModel> logger,
            IConfiguration configuration,
            OpenOrdersDbContext database,
            GitHubImageUploader imageUploader)
        {
            _logger = logger;
            _configuration = configuration;
            _database = database;
            _imageUploader = imageUploader;
        }

        public async Task OnGetAsync()
        {
            LoadFormOptions();
            await LoadSavedStudiesAsync();
        }

        public async Task<IActionResult> OnPostSaveStudiesAsync()
        {
            string? userName = User.Identity?.Name;
            if (string.IsNullOrWhiteSpace(userName))
            {
                return Challenge();
            }

            List<string> selectedStudies = (SelectedStudies ?? new List<string>())
                .Where(AllowedStudyIds.Contains)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            UserChartSettings? settings = await _database.UserChartSettings
                .SingleOrDefaultAsync(item => item.UserName == userName);

            if (settings == null)
            {
                settings = new UserChartSettings { UserName = userName };
                _database.UserChartSettings.Add(settings);
            }

            settings.StudiesJson = JsonSerializer.Serialize(selectedStudies);
            settings.UpdatedUtc = DateTime.UtcNow;
            await _database.SaveChangesAsync();

            StudySettingsMessage = "Chart studies saved";
            return RedirectToPage("/OpenPosition");
        }

        private async Task LoadSavedStudiesAsync()
        {
            string? userName = User.Identity?.Name;
            UserChartSettings? settings = string.IsNullOrWhiteSpace(userName)
                ? null
                : await _database.UserChartSettings.SingleOrDefaultAsync(item => item.UserName == userName);

            try
            {
                SelectedStudies = settings == null
                    ? new List<string>()
                    : (JsonSerializer.Deserialize<List<string>>(settings.StudiesJson) ?? new List<string>())
                        .Where(AllowedStudyIds.Contains)
                        .Distinct(StringComparer.Ordinal)
                        .ToList();
            }
            catch (JsonException)
            {
                SelectedStudies = new List<string>();
            }

            SavedStudiesJson = JsonSerializer.Serialize(SelectedStudies);
        }

        private void LoadFormOptions()
        {
            List<string> symbols = _configuration
                .GetSection("TradeSettings:Symbols")
                .Get<List<string>>() ?? new List<string>();
            Notice = _configuration["TradeSettings:Notice"] ?? string.Empty;
            Symbols = symbols.Select(s => new SelectListItem
            {
                Value = s,
                Text = s
            }).ToList();
        }

        public async Task<IActionResult> OnPostBuy() => await SubmitOrderAsync("Buy", StringConsts.Buy() + BuildBasicOrderQuery());

        /// <summary>验证开仓订单所需的字段。</summary>
        /// <returns>字段有效时返回 true。</returns>
        public bool IsValidate()
        {
            if (string.IsNullOrWhiteSpace(Reason))
            {
                ResultMessage = "Please enter a trade reason.";
                return false;
            }

            if (StopLossPrice == 0)
            {
                ResultMessage = "Please enter a stop-loss price.";
                return false;
            }
            return true;
        }

        public async Task<IActionResult> OnPostSell() => await SubmitOrderAsync("Sell", StringConsts.Sell() + BuildBasicOrderQuery());

        /// <summary>提交带漂移止损的多单。</summary>
        /// <returns>渲染后的页面响应。</returns>
        public async Task<IActionResult> OnPostDriftBuy()
        {
            ActiveTab = "drift";
            return await SubmitOrderAsync("DriftBuy", StringConsts.BuyWithDriftStopLoss() + BuildDriftOrderQuery());
        }

        /// <summary>提交带漂移止损的空单。</summary>
        /// <returns>渲染后的页面响应。</returns>
        public async Task<IActionResult> OnPostDriftSell()
        {
            ActiveTab = "drift";
            return await SubmitOrderAsync("DriftSell", StringConsts.SellWithDriftStopLoss() + BuildDriftOrderQuery());
        }

        private string BuildBasicOrderQuery() => $"?Symbol={Uri.EscapeDataString(Symbol ?? string.Empty)}&Lot={Lot.ToString(CultureInfo.InvariantCulture)}&Sl={StopLossPrice.ToString(CultureInfo.InvariantCulture)}";
        private string BuildPendingOrderQuery() => $"?Symbol={Uri.EscapeDataString(Symbol ?? string.Empty)}&Lot={Lot.ToString(CultureInfo.InvariantCulture)}&Sl={StopLossPrice.ToString(CultureInfo.InvariantCulture)}&Price={PendingPrice.ToString(CultureInfo.InvariantCulture)}";
        private string BuildDriftOrderQuery() => $"?Symbol={Uri.EscapeDataString(Symbol ?? string.Empty)}&Lot={Lot.ToString(CultureInfo.InvariantCulture)}&Sl={StopLossPrice.ToString(CultureInfo.InvariantCulture)}{(ProfitPoint > 0 ? "&ProfitPoint=" + ProfitPoint.ToString(CultureInfo.InvariantCulture) : string.Empty)}";

        /// <summary>发送一次 EA 请求并保存审核上下文；可选消息面为空时写入空字符串，保存失败仍显示 EA 结果且不重发订单。</summary>
        /// <param name="operation">操作名称。</param>
        /// <param name="request">要发送给 EA 的完整请求。</param>
        /// <returns>渲染后的页面响应。</returns>
        private async Task<IActionResult> SubmitOrderAsync(string operation, string request)
        {
            string response;
            try
            {
                using var client = new RequestSocket(_configuration["Url"] ?? string.Empty);
                client.SendFrame(request);
                response = client.ReceiveFrameString();
            }
            catch (Exception exception)
            {
                response = $"EA request failed: {exception.Message}";
                _logger.LogError(exception, "EA order request failed for {Operation}", operation);
            }
            Dictionary<string, string> screenshotPaths = ExtractScreenshotPaths(response);
            Dictionary<string, string> screenshotUrls = new(StringComparer.OrdinalIgnoreCase);
            foreach ((string timeframe, string path) in screenshotPaths)
            {
                string fileName = $"trade-charts/{DateTime.UtcNow:yyyyMMdd}/{Guid.NewGuid():N}_{timeframe}.png";
                string? url = await _imageUploader.UploadAsync(path, fileName);
                if (!string.IsNullOrWhiteSpace(url))
                {
                    screenshotUrls[timeframe] = url;
                }
            }
            string? screenshotPath = screenshotPaths.Values.FirstOrDefault();
            string? screenshotUrl = screenshotUrls.Values.FirstOrDefault();
            var record = new TradeOrderRecord
            {
                UserName = User.Identity?.Name ?? "anonymous",
                Operation = operation,
                Symbol = Symbol,
                Lot = Lot,
                StopLossPrice = StopLossPrice,
                PendingPrice = PendingPrice > 0 ? PendingPrice : null,
                ProfitPoint = ProfitPoint > 0 ? ProfitPoint : null,
                Reason = Reason,
                News = News ?? string.Empty,
                ChartInterval = _configuration["TradeSettings:ChartInterval"] ?? "60",
                StudiesJson = SavedStudiesJson,
                EaRequest = request,
                EaResponse = response,
                ScreenshotPath = screenshotPath,
                ScreenshotUrl = screenshotUrl,
                ChartScreenshotPathsJson = JsonSerializer.Serialize(screenshotPaths),
                ChartScreenshotUrlsJson = JsonSerializer.Serialize(screenshotUrls)
            };
            _database.TradeOrderRecords.Add(record);
            ResultMessage = response;
            try
            {
                await _database.SaveChangesAsync();
            }
            catch (DbUpdateException exception)
            {
                const string message = "EA 请求结果见上方，复盘记录保存失败。请先检查终端订单，勿重复提交。";
                _logger.LogError("开仓复盘记录保存失败，操作={Operation}，错误类型={ErrorType}", operation, exception.GetType().Name);
                HttpContext.Features.Set(new HandledRequestError(exception.GetType().FullName!, message));
                Response.StatusCode = StatusCodes.Status500InternalServerError;
                ResultMessage = response + Environment.NewLine + message;
            }
            LoadFormOptions();
            await LoadSavedStudiesAsync();
            return Page();
        }

        /// <summary>
        /// 从 EA 分号分隔的响应中提取 H1、H4 和 D1 截图路径。
        /// </summary>
        /// <param name="response">EA 返回的接口文本。</param>
        /// <returns>按周期名称保存的截图路径。</returns>
        private static Dictionary<string, string> ExtractScreenshotPaths(string response)
        {
            Dictionary<string, string> paths = new(StringComparer.OrdinalIgnoreCase);
            foreach (string item in response.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                int separator = item.IndexOf('=');
                if (separator <= 0 || separator == item.Length - 1)
                {
                    continue;
                }
                string key = item[..separator].Trim();
                string path = item[(separator + 1)..].Trim();
                if (key.Equals("ScreenshotPath", StringComparison.OrdinalIgnoreCase))
                {
                    key = "H1";
                }
                else if (key.StartsWith("Screenshot", StringComparison.OrdinalIgnoreCase))
                {
                    key = key["Screenshot".Length..];
                }
                if (key is "H1" or "H4" or "D1")
                {
                    paths[key] = path;
                }
            }
            return paths;
        }

        public async Task<IActionResult> OnPostGuaBuy() => await SubmitOrderAsync("PendingBuy", StringConsts.GuaBuy() + BuildPendingOrderQuery());
        public async Task<IActionResult> OnPostGuaSell() => await SubmitOrderAsync("PendingSell", StringConsts.GuaSell() + BuildPendingOrderQuery());
    }

    /// <summary>
    /// 描述可以为开仓页面保存的图表研究项。
    /// </summary>
    /// <param name="Name">显示给用户的名称。</param>
    /// <param name="Id">发送给图表提供方的标识符。</param>
    public sealed record ChartStudyOption(string Name, string Id);

    /// <summary>
    /// 表示 EA 返回的一条财经日历事件。
    /// </summary>
    public sealed class EconomicCalendarEvent
    {
        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("country")]
        public string Country { get; set; } = string.Empty;

        [JsonPropertyName("date")]
        public string Date { get; set; } = string.Empty;

        [JsonPropertyName("impact")]
        public string Impact { get; set; } = string.Empty;

        [JsonPropertyName("forecast")]
        public string Forecast { get; set; } = string.Empty;

        [JsonPropertyName("previous")]
        public string Previous { get; set; } = string.Empty;

        [JsonPropertyName("localTime")]
        public string LocalTime { get; set; } = string.Empty;
    }

    /// <summary>
    /// 表示 EA 财经日历 API的响应。
    /// </summary>
    public sealed class CalendarApiResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("error")]
        public string Error { get; set; } = string.Empty;

        [JsonPropertyName("events")]
        public List<EconomicCalendarEvent> Events { get; set; } = new();
    }

    public static class StringConsts
    {

        public const string BasePath = "tcp://localhost:";

        public const string SuperEa = "\\MQL5\\Libraries\\SuperEa\\";


        public const string Libraries = "\\MQL5\\Libraries\\";


        public const string Config = "\\{0}Config.json";

        public static string ACCOUNTBALANCE()
        {
            return "/api/ACCOUNTBALANCE";
        }

        public static string GetAccount()
        {
            return "/api/GetAccount";
        }


        /// <summary>
        /// 返回 API路径。
        /// </summary>
        public static string CloseAllOrder()
        {
            return "/api/CloseAllOrder";
        }

        /// <summary>
        /// 返回 API路径。
        /// </summary>
        public static string CloseAllBuyOrder()
        {
            return "/api/CloseAllBuyOrder";
        }

        /// <summary>
        /// 返回 API路径。
        /// </summary>
        public static string CloseAllSellOrder()
        {
            return "/api/CloseAllSellOrder";
        }



        public static string LocalHost()
        {
            return "tcp://localhost:";
        }



        public static string Buy()
        {
            return "/api/Buy";
        }


        public static string Sell()
        {
            return "/api/Sell";
        }


        public static string GetIndicatorData()
        {
            return "/api/GetIndicatorData";
        }

        /// <summary>
        /// 返回获取今日财经日历事件的 API路径。
        /// </summary>
        public static string GetTodayEconomicCalendar()
        {
            return "/api/GetTodayEconomicCalendar";
        }



        public static string SetAllTp()
        {
            return "/api/SetAllTp";
        }



        public static string GuaBuy()
        {
            return "/api/GuaBuy";
        }



        public static string GuaSell()
        {
            return "/api/GuaSell";
        }

        /// <summary>
        /// 返回提交带漂移止损多单的 API路径。
        /// </summary>
        public static string BuyWithDriftStopLoss()
        {
            return "/api/BuyWithDriftStopLoss";
        }

        /// <summary>
        /// 返回提交带漂移止损空单的 API路径。
        /// </summary>
        public static string SellWithDriftStopLoss()
        {
            return "/api/SellWithDriftStopLoss";
        }





        public static bool StartWith(string data, string txt)
        {
            return data.StartsWith(txt);
        }



        /// <summary>
        /// 从请求文本中提取查询字符串。
        /// </summary>
        /// <param name="data">可能包含问号的请求文本。</param>
        /// <returns>返回第一个问号后的文本。</returns>
        public static string getData(string data)
        {
            var txt = data.Substring(data.IndexOf('?') + 1, data.Length - data.IndexOf('?') - 1);
            return txt;
        }


        public static void getGuaData(string txt, ref string guaStartPrice)
        {

        }

        public static string UpBreakBuy()
        {
            return "/api/UpBreak";
        }

        public static string DownBreakSell()
        {
            return "/api/DownBreakSell";
        }

        /// <summary>
        /// 返回 API路径。
        /// </summary>
        /// <returns>返回值。</returns>
        public static string UpVirtualBreakSell()
        {
            return "/api/UpVirtualBreakSell";
        }
        /// <summary>
        /// 返回 API路径。
        /// </summary>
        /// <returns>返回值。</returns>
        public static string DownVirtualBreakBuy()
        {
            return "/api/DownVirtualBreakBuy";
        }
        /// <summary>
        /// 返回 API路径。
        /// </summary>
        /// <returns>返回值。</returns>
        public static string UpRealBeakTrendLineBuy()
        {
            return "/api/UpRealBeakTrendLineBuy";
        }
        /// <summary>
        /// 返回 API路径。
        /// </summary>
        /// <returns>返回值。</returns>
        public static string DownRealBreakTrendLineSell()
        {
            return "/api/DownRealBreakTrendLineSell";
        }
        /// <summary>
        /// 返回 API路径。
        /// </summary>
        /// <returns>返回值。</returns>
        public static string UpVirtualBreakTrendLineSell()
        {
            return "/api/UpVirtualBreakTrendLineSell";
        }
        /// <summary>
        /// 返回 API路径。
        /// </summary>
        /// <returns>返回值。</returns>
        public static string DownVirtualBreakTrendLineBuy()
        {
            return "/api/DownVirtualBreakTrendLineBuy";
        }


        /// <summary>
        /// 返回发送测试通知的 API路径。
        /// </summary>
        /// <returns>返回发送测试通知的 API路径。</returns>
        public static string TestInfo()
        {
            return "/api/TestInfo";
        }
    }

}


