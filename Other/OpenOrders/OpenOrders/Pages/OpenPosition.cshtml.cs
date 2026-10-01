using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NetMQ;
using NetMQ.Sockets;
using OpenOrders.Data;
using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpenOrders.Pages
{
    /// <summary>
    /// 提供需要登录后访问的开仓页面。
    /// </summary>
    [Authorize]
    public class OpenPositionModel : PageModel
    {
        private readonly ILogger<OpenPositionModel> _logger;
        private readonly IConfiguration _configuration;
        private readonly OpenOrdersDbContext _database;

        public static IReadOnlyList<ChartStudyOption> AvailableStudies { get; } =
        [
            new("RSI", "STD;RSI"),
            new("MACD", "STD;MACD"),
            new("布林带", "STD;Bollinger%20Bands"),
            new("移动平均线", "STD;SMA")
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
            OpenOrdersDbContext database)
        {
            _logger = logger;
            _configuration = configuration;
            _database = database;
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

            StudySettingsMessage = "默认指标已保存。";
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

        public async Task<IActionResult> OnPostBuy()
        {
            ResultMessage = $"已提交开多单，手数 {Lot}，止损 {StopLossPrice}";

            // 调用交易API
            // TradeService.Buy(...)

            string _path = _configuration["Url"];

            using (var client = new RequestSocket(_path))
            {
                string info = StringConsts.Buy() + @$"?Symbol={Symbol}&Lot={Lot}&Sl={StopLossPrice}";
                client.SendFrame(info);
                var res = client.ReceiveFrameString();
                _logger.LogError($"path:{_path}" + $"  api:{StringConsts.Buy()}" + $" res:{res}");

            }
            LoadFormOptions();
            await LoadSavedStudiesAsync();
            return Page();
        }

        public bool IsValidate()
        {
            if (string.IsNullOrWhiteSpace(Reason))
            {

                ResultMessage = "请填写开仓理由";
                return false;
            }
            if (StopLossPrice == 0)
            {

                ResultMessage = "请填写止损价格";
                return false;
            }

            return true;
        }

        public async Task<IActionResult> OnPostSell()
        {
            ResultMessage = $"已提交开空单，手数 {Lot}，止损 {StopLossPrice}";

            // TradeService.Sell(...)
            string _path = _configuration["Url"];
            using (var client = new RequestSocket(_path))
            {
                string info = StringConsts.Sell() + @$"?Symbol={Symbol}&Lot={Lot}&Sl={StopLossPrice}";
                client.SendFrame(info);
                var res = client.ReceiveFrameString();
                _logger.LogError($"path:{_path}" + $"  api:{StringConsts.Buy()}" + $" res:{res}");

            }
            LoadFormOptions();
            await LoadSavedStudiesAsync();
            return Page();
        }

        /// <summary>
        /// 提交漂移止损多单请求。
        /// </summary>
        /// <returns>当前开仓页面。</returns>
        public async Task<IActionResult> OnPostDriftBuy()
        {
            string _path = _configuration["Url"] ?? string.Empty;
            using (var client = new RequestSocket(_path))
            {
                string info = StringConsts.BuyWithDriftStopLoss() + BuildDriftOrderQuery();
                client.SendFrame(info);
                var res = client.ReceiveFrameString();
                _logger.LogError($"path:{_path}" + $"  api:{StringConsts.BuyWithDriftStopLoss()}" + $" res:{res}");
                ResultMessage = res;
            }
            LoadFormOptions();
            await LoadSavedStudiesAsync();
            ActiveTab = "drift";
            return Page();
        }

        /// <summary>
        /// 提交漂移止损空单请求。
        /// </summary>
        /// <returns>当前开仓页面。</returns>
        public async Task<IActionResult> OnPostDriftSell()
        {
            string _path = _configuration["Url"] ?? string.Empty;
            using (var client = new RequestSocket(_path))
            {
                string info = StringConsts.SellWithDriftStopLoss() + BuildDriftOrderQuery();
                client.SendFrame(info);
                var res = client.ReceiveFrameString();
                _logger.LogError($"path:{_path}" + $"  api:{StringConsts.SellWithDriftStopLoss()}" + $" res:{res}");
                ResultMessage = res;
            }
            LoadFormOptions();
            await LoadSavedStudiesAsync();
            ActiveTab = "drift";
            return Page();
        }

        /// <summary>
        /// 生成漂移止损开仓接口的查询参数。
        /// </summary>
        /// <returns>包含品种、手数、止损价格和可选止盈点数的查询字符串。</returns>
        private string BuildDriftOrderQuery()
        {
            string lot = Lot.ToString(CultureInfo.InvariantCulture);
            string stopLossPrice = StopLossPrice.ToString(CultureInfo.InvariantCulture);
            string query = @$"?Symbol={Symbol}&Lot={lot}&Sl={stopLossPrice}";

            if (ProfitPoint > 0)
            {
                query += $"&ProfitPoint={ProfitPoint.ToString(CultureInfo.InvariantCulture)}";
            }

            return query;
        }

        public async Task<IActionResult> OnPostGuaBuy()
        {
            string _path = _configuration["Url"];
            using (var client = new RequestSocket(_path))
            {
                string info = StringConsts.GuaBuy() + @$"?Symbol={Symbol}&Lot={Lot}&Sl={StopLossPrice}&Price={PendingPrice}";
                client.SendFrame(info);
                var res = client.ReceiveFrameString();
                _logger.LogError($"path:{_path}" + $"  api:{StringConsts.GuaBuy()}" + $" res:{res}");
                ResultMessage = res;
            }
            LoadFormOptions();
            await LoadSavedStudiesAsync();
            return Page();
        }

        public async Task<IActionResult> OnPostGuaSell()
        {
            string _path = _configuration["Url"];
            using (var client = new RequestSocket(_path))
            {
                string info = StringConsts.GuaSell() + @$"?Symbol={Symbol}&Lot={Lot}&Sl={StopLossPrice}&Price={PendingPrice}";
                client.SendFrame(info);
                var res = client.ReceiveFrameString();
                _logger.LogError($"path:{_path}" + $"  api:{StringConsts.GuaSell()}" + $" res:{res}");
                ResultMessage = res;
            }
            LoadFormOptions();
            await LoadSavedStudiesAsync();
            return Page();
        }
    }

    public sealed record ChartStudyOption(string Name, string Id);

    /// <summary>
    /// 表示财经日历中的一条事件记录。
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
    /// 表示 EA 返回的财经日历接口响应。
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
        /// 关闭所有订单
        /// </summary>
        public static string CloseAllOrder()
        {
            return "/api/CloseAllOrder";
        }

        /// <summary>
        /// 关闭所有多单
        /// </summary>
        public static string CloseAllBuyOrder()
        {
            return "/api/CloseAllBuyOrder";
        }

        /// <summary>
        /// 关闭所有空单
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
        /// 获取今日财经日历事件。
        /// </summary>
        /// <returns>今日财经日历API路径。</returns>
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
        /// 漂移止损多单接口。
        /// </summary>
        /// <returns>漂移止损多单API路径。</returns>
        public static string BuyWithDriftStopLoss()
        {
            return "/api/BuyWithDriftStopLoss";
        }

        /// <summary>
        /// 漂移止损空单接口。
        /// </summary>
        /// <returns>漂移止损空单API路径。</returns>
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
        /// 上虚破空单
        /// </summary>
        /// <returns></returns>
        public static string UpVirtualBreakSell()
        {
            return "/api/UpVirtualBreakSell";
        }
        /// <summary>
        /// 下虚破多单
        /// </summary>
        /// <returns></returns>
        public static string DownVirtualBreakBuy()
        {
            return "/api/DownVirtualBreakBuy";
        }
        /// <summary>
        /// 上实破趋势线多单
        /// </summary>
        /// <returns></returns>
        public static string UpRealBeakTrendLineBuy()
        {
            return "/api/UpRealBeakTrendLineBuy";
        }
        /// <summary>
        /// 下实破趋势线空单
        /// </summary>
        /// <returns></returns>
        public static string DownRealBreakTrendLineSell()
        {
            return "/api/DownRealBreakTrendLineSell";
        }
        /// <summary>
        /// 上虚破趋势线空单
        /// </summary>
        /// <returns></returns>
        public static string UpVirtualBreakTrendLineSell()
        {
            return "/api/UpVirtualBreakTrendLineSell";
        }
        /// <summary>
        /// 下虚破趋势线多单
        /// </summary>
        /// <returns></returns>
        public static string DownVirtualBreakTrendLineBuy()
        {
            return "/api/DownVirtualBreakTrendLineBuy";
        }


        /// <summary>
        /// 测试通知
        /// </summary>
        /// <returns></returns>
        public static string TestInfo()
        {
            return "/api/TestInfo";
        }
    }

}
