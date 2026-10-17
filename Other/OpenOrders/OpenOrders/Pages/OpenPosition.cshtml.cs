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
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenOrders.Pages
{
    /// <summary>
    /// 鎻愪緵闇€瑕佺櫥褰曞悗璁块棶鐨勫紑浠撻〉闈€?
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
        public string Symbol { get; set; }

        public string Notice { get; set; }
        public List<SelectListItem> Symbols { get; set; }
        [BindProperty]
        public string Reason { get; set; }

        [BindProperty]
        public double Lot { get; set; }

        [BindProperty]
        public double StopLossPrice { get; set; }

        [BindProperty]
        public string News { get; set; }

        [BindProperty]
        public double PendingPrice { get; set; }

        [BindProperty]
        public double ProfitPoint { get; set; }

        [BindProperty]
        public List<string> SelectedStudies { get; set; } = new();

        public string SavedStudiesJson { get; private set; } = "[]";

        [TempData]
        public string? StudySettingsMessage { get; set; }

        public string ResultMessage { get; set; }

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
            var symbols = _configuration
          .GetSection("TradeSettings:Symbols")
          .Get<List<string>>();
            Notice = _configuration["TradeSettings:Notice"];
            Symbols = symbols.Select(s => new SelectListItem
            {
                Value = s,
                Text = s
            }).ToList();
        }

        public async Task<IActionResult> OnPostBuy() => await SubmitOrderAsync("Buy", StringConsts.Buy() + BuildBasicOrderQuery());

        /// <summary>Validates the required order fields.</summary>
        /// <returns>True when the order fields are valid.</returns>
        public bool IsValidate()
        {
            if (string.IsNullOrWhiteSpace(Reason)) { ResultMessage = "???????"; return false; }
            if (StopLossPrice == 0) { ResultMessage = "???????"; return false; }
            return true;
        }

        public async Task<IActionResult> OnPostSell() => await SubmitOrderAsync("Sell", StringConsts.Sell() + BuildBasicOrderQuery());

        /// <summary>Submits a drift stop loss buy order.</summary>
        /// <returns>The rendered page.</returns>
        public async Task<IActionResult> OnPostDriftBuy() { ActiveTab = "drift"; return await SubmitOrderAsync("DriftBuy", StringConsts.BuyWithDriftStopLoss() + BuildDriftOrderQuery()); }

        /// <summary>Submits a drift stop loss sell order.</summary>
        /// <returns>The rendered page.</returns>
        public async Task<IActionResult> OnPostDriftSell() { ActiveTab = "drift"; return await SubmitOrderAsync("DriftSell", StringConsts.SellWithDriftStopLoss() + BuildDriftOrderQuery()); }

        private string BuildBasicOrderQuery() => $"?Symbol={Uri.EscapeDataString(Symbol ?? string.Empty)}&Lot={Lot.ToString(CultureInfo.InvariantCulture)}&Sl={StopLossPrice.ToString(CultureInfo.InvariantCulture)}";
        private string BuildPendingOrderQuery() => $"?Symbol={Uri.EscapeDataString(Symbol ?? string.Empty)}&Lot={Lot.ToString(CultureInfo.InvariantCulture)}&Sl={StopLossPrice.ToString(CultureInfo.InvariantCulture)}&Price={PendingPrice.ToString(CultureInfo.InvariantCulture)}";
        private string BuildDriftOrderQuery() => $"?Symbol={Uri.EscapeDataString(Symbol ?? string.Empty)}&Lot={Lot.ToString(CultureInfo.InvariantCulture)}&Sl={StopLossPrice.ToString(CultureInfo.InvariantCulture)}{(ProfitPoint > 0 ? "&ProfitPoint=" + ProfitPoint.ToString(CultureInfo.InvariantCulture) : string.Empty)}";

        /// <summary>Submits an order and stores its complete review context.</summary>
        /// <param name="operation">The operation name.</param>
        /// <param name="request">The exact EA request.</param>
        /// <returns>The rendered page.</returns>
        private async Task<IActionResult> SubmitOrderAsync(string operation, string request)
        {
            string response;
            try { using var client = new RequestSocket(_configuration["Url"] ?? string.Empty); client.SendFrame(request); response = client.ReceiveFrameString(); }
            catch (Exception exception) { response = $"EA????: {exception.Message}"; _logger.LogError(exception, "EA order request failed for {Operation}", operation); }
            string? screenshotPath = ExtractScreenshotPath(response);
            string? screenshotUrl = screenshotPath == null ? null : await _imageUploader.UploadAsync(screenshotPath, $"trade-charts/{DateTime.UtcNow:yyyyMMdd}/{Guid.NewGuid():N}.png");
            var record = new TradeOrderRecord { UserName = User.Identity?.Name ?? "anonymous", Operation = operation, Symbol = Symbol ?? string.Empty, Lot = Lot, StopLossPrice = StopLossPrice, PendingPrice = PendingPrice > 0 ? PendingPrice : null, ProfitPoint = ProfitPoint > 0 ? ProfitPoint : null, Reason = Reason ?? string.Empty, News = News ?? string.Empty, ChartInterval = _configuration["TradeSettings:ChartInterval"] ?? "60", StudiesJson = SavedStudiesJson, EaRequest = request, EaResponse = response, ScreenshotPath = screenshotPath, ScreenshotUrl = screenshotUrl };
            _database.TradeOrderRecords.Add(record);
            await _database.SaveChangesAsync();
            ResultMessage = response;
            LoadFormOptions(); await LoadSavedStudiesAsync(); return Page();
        }

        private static string? ExtractScreenshotPath(string response)
        {
            const string prefix = "ScreenshotPath="; int start = response.IndexOf(prefix, StringComparison.OrdinalIgnoreCase);
            return start < 0 ? null : response[(start + prefix.Length)..].Split(';', 2)[0].Trim();
        }

        public async Task<IActionResult> OnPostGuaBuy() => await SubmitOrderAsync("PendingBuy", StringConsts.GuaBuy() + BuildPendingOrderQuery());
        public async Task<IActionResult> OnPostGuaSell() => await SubmitOrderAsync("PendingSell", StringConsts.GuaSell() + BuildPendingOrderQuery());
    }

    public sealed record ChartStudyOption(string Name, string Id);

    /// <summary>
    /// 琛ㄧず璐㈢粡鏃ュ巻涓殑涓€鏉′簨浠惰褰曘€?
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
    /// 琛ㄧず EA 杩斿洖鐨勮储缁忔棩鍘嗘帴鍙ｅ搷搴斻€?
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
        /// 鍏抽棴鎵€鏈夎鍗?
        /// </summary>
        public static string CloseAllOrder()
        {
            return "/api/CloseAllOrder";
        }

        /// <summary>
        /// 鍏抽棴鎵€鏈夊鍗?
        /// </summary>
        public static string CloseAllBuyOrder()
        {
            return "/api/CloseAllBuyOrder";
        }

        /// <summary>
        /// 鍏抽棴鎵€鏈夌┖鍗?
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
        /// 鑾峰彇浠婃棩璐㈢粡鏃ュ巻浜嬩欢銆?
        /// </summary>
        /// <returns>浠婃棩璐㈢粡鏃ュ巻API璺緞銆?/returns>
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
        /// 婕傜Щ姝㈡崯澶氬崟鎺ュ彛銆?
        /// </summary>
        /// <returns>婕傜Щ姝㈡崯澶氬崟API璺緞銆?/returns>
        public static string BuyWithDriftStopLoss()
        {
            return "/api/BuyWithDriftStopLoss";
        }

        /// <summary>
        /// 婕傜Щ姝㈡崯绌哄崟鎺ュ彛銆?
        /// </summary>
        /// <returns>婕傜Щ姝㈡崯绌哄崟API璺緞銆?/returns>
        public static string SellWithDriftStopLoss()
        {
            return "/api/SellWithDriftStopLoss";
        }





        public static bool StartWith(string data, string txt)
        {
            return data.StartsWith(txt);
        }



        /// <summary>
        /// getData
        /// </summary>
        /// <param name="data"></param>
        /// <returns></returns>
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
        /// 涓婅櫄鐮寸┖鍗?
        /// </summary>
        /// <returns></returns>
        public static string UpVirtualBreakSell()
        {
            return "/api/UpVirtualBreakSell";
        }
        /// <summary>
        /// 涓嬭櫄鐮村鍗?
        /// </summary>
        /// <returns></returns>
        public static string DownVirtualBreakBuy()
        {
            return "/api/DownVirtualBreakBuy";
        }
        /// <summary>
        /// 涓婂疄鐮磋秼鍔跨嚎澶氬崟
        /// </summary>
        /// <returns></returns>
        public static string UpRealBeakTrendLineBuy()
        {
            return "/api/UpRealBeakTrendLineBuy";
        }
        /// <summary>
        /// 涓嬪疄鐮磋秼鍔跨嚎绌哄崟
        /// </summary>
        /// <returns></returns>
        public static string DownRealBreakTrendLineSell()
        {
            return "/api/DownRealBreakTrendLineSell";
        }
        /// <summary>
        /// 涓婅櫄鐮磋秼鍔跨嚎绌哄崟
        /// </summary>
        /// <returns></returns>
        public static string UpVirtualBreakTrendLineSell()
        {
            return "/api/UpVirtualBreakTrendLineSell";
        }
        /// <summary>
        /// 涓嬭櫄鐮磋秼鍔跨嚎澶氬崟
        /// </summary>
        /// <returns></returns>
        public static string DownVirtualBreakTrendLineBuy()
        {
            return "/api/DownVirtualBreakTrendLineBuy";
        }


        /// <summary>
        /// 娴嬭瘯閫氱煡
        /// </summary>
        /// <returns></returns>
        public static string TestInfo()
        {
            return "/api/TestInfo";
        }
    }

}


