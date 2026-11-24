using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace OpenOrders.Application.Services;

/// <summary>基本面因子面板：从美联储 FRED 公开 CSV 拉取黄金核心宏观读数（10 年期实际收益率、10 年期名义收益率、广义美元指数、VIX、CPI 同比），渲染为供大模型决策参考的文本。数据为官方公布值、带发布滞后（日频约滞后 1 到 3 天、CPI 约滞后一个月），每个读数都标注数据日期；结果缓存 30 分钟，单个序列失败只降级该行。</summary>
public static class FundamentalFactors
{
    /// <summary>单个 FRED 序列的定义：序列代码与面板中的中文名称。</summary>
    /// <param name="Id">FRED 序列代码。</param>
    /// <param name="Label">面板中展示的名称。</param>
    private sealed record SeriesDefinition(string Id, string Label);

    /// <summary>参与面板的 FRED 序列集合。</summary>
    private static readonly SeriesDefinition[] Series =
    [
        new("DFII10", "实际利率（美 10 年期实际收益率）"),
        new("DGS10", "名义利率（美 10 年期国债收益率）"),
        new("DTWEXBGS", "美元（广义美元指数）"),
        new("VIXCLS", "风险情绪（VIX）"),
        new("CPIAUCSL", "通胀（美 CPI）"),
    ];

    /// <summary>拉取 FRED 数据的共享 HTTP 客户端（fredgraph 公开端点，无需密钥）。</summary>
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(10),
    };

    /// <summary>保护缓存读写的信号量，避免同一时刻重复拉取。</summary>
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>面板缓存有效期；宏观数据变化慢，30 分钟足够。</summary>
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(30);

    /// <summary>已缓存的面板文本；从未成功生成时为 null。</summary>
    private static string? CachedPanel;

    /// <summary>缓存面板的生成时刻（UTC）。</summary>
    private static DateTimeOffset CachedAt;

    /// <summary>取得基本面因子面板文本：优先返回 30 分钟内的缓存；拉取失败且无缓存时返回不可用说明（不抛异常，由调用方决定降级）。</summary>
    /// <param name="logger">记录单序列拉取异常的日志。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>多行基本面面板文本，或不可用说明。</returns>
    public static async Task<string> GetPanelTextAsync(
        ILogger logger,
        CancellationToken cancellationToken)
    {
        if (CachedPanel != null && DateTimeOffset.UtcNow - CachedAt < CacheLifetime)
        {
            return CachedPanel;
        }

        await Gate.WaitAsync(cancellationToken);
        try
        {
            if (CachedPanel != null && DateTimeOffset.UtcNow - CachedAt < CacheLifetime)
            {
                return CachedPanel;
            }

            var fetchTasks = new List<Task<(SeriesDefinition Definition, IReadOnlyList<(DateOnly Date, double Value)> Points)>>();
            foreach (SeriesDefinition definition in Series)
            {
                fetchTasks.Add(FetchSeriesPairAsync(definition, logger, cancellationToken));
            }

            (SeriesDefinition Definition, IReadOnlyList<(DateOnly Date, double Value)> Points)[] results =
                await Task.WhenAll(fetchTasks);
            var data = new Dictionary<string, IReadOnlyList<(DateOnly Date, double Value)>>();
            foreach ((SeriesDefinition definition, IReadOnlyList<(DateOnly Date, double Value)> points) in results)
            {
                if (points.Count > 0)
                {
                    data[definition.Id] = points;
                }
            }

            if (data.Count == 0)
            {
                return CachedPanel
                    ?? "（基本面因子不可用：FRED 数据源暂时无法访问，本轮仅凭技术面与持仓决策。）";
            }

            string panel = BuildPanelText(data);
            CachedPanel = panel;
            CachedAt = DateTimeOffset.UtcNow;
            return panel;
        }
        finally
        {
            Gate.Release();
        }
    }

    /// <summary>拉取单个序列并把结果与序列定义配对返回（供多序列并行拉取后汇总）。</summary>
    /// <param name="definition">序列定义。</param>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>序列定义与读数列表的配对。</returns>
    private static async Task<(SeriesDefinition Definition, IReadOnlyList<(DateOnly Date, double Value)> Points)> FetchSeriesPairAsync(
        SeriesDefinition definition,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<(DateOnly Date, double Value)> points =
            await FetchSeriesAsync(definition, logger, cancellationToken);
        return (definition, points);
    }

    /// <summary>拉取并解析单个 FRED 序列最近约 550 天的数据；失败时记录异常并返回空列表（该序列在面板中标注不可用）。</summary>
    /// <param name="definition">序列定义。</param>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="cancellationToken">取消标记。</param>
    /// <returns>按日期正序的读数列表；失败时为空。</returns>
    private static async Task<IReadOnlyList<(DateOnly Date, double Value)>> FetchSeriesAsync(
        SeriesDefinition definition,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            string cosd = DateTime.UtcNow.AddDays(-550).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string url = string.Format(
                CultureInfo.InvariantCulture,
                "https://fred.stlouisfed.org/graph/fredgraph.csv?id={0}&cosd={1}",
                definition.Id,
                cosd);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("OpenOrders/1.0");
            using HttpResponseMessage response = await Http.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            string csv = await response.Content.ReadAsStringAsync(cancellationToken);
            return ParseSeries(csv);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // 注意：HttpClient.Timeout 触发的是 TaskCanceledException（OperationCanceledException 的子类），
            // 但此时调用方令牌并未取消，必须按拉取失败处理；只有调用方真的取消时才向上抛。
            logger.LogError(exception, "基本面因子拉取失败，序列={SeriesId}", definition.Id);
            return [];
        }
    }

    /// <summary>解析 fredgraph 的 CSV 文本（首行为表头，缺失值以“.”表示）为日期与数值序列。</summary>
    /// <param name="csv">CSV 原文。</param>
    /// <returns>按日期正序的读数列表（已剔除缺失值）。</returns>
    public static IReadOnlyList<(DateOnly Date, double Value)> ParseSeries(string csv)
    {
        var points = new List<(DateOnly Date, double Value)>();
        foreach (string rawLine in csv.Split('\n'))
        {
            string line = rawLine.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            int comma = line.IndexOf(',');
            if (comma <= 0)
            {
                continue;
            }

            string dateText = line[..comma];
            string valueText = line[(comma + 1)..];
            if (!DateOnly.TryParseExact(
                    dateText,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateOnly date))
            {
                continue;
            }

            if (!double.TryParse(
                    valueText,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double value))
            {
                continue;
            }

            points.Add((date, value));
        }

        points.Sort((left, right) => left.Date.CompareTo(right.Date));
        return points;
    }

    /// <summary>把已拉取的各序列读数渲染为面板文本；缺失的序列标注不可用。</summary>
    /// <param name="data">以序列代码为键的读数集合。</param>
    /// <returns>多行基本面面板文本。</returns>
    public static string BuildPanelText(
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>> data)
    {
        var builder = new StringBuilder();
        builder.AppendLine("基本面因子（数据来源 FRED，读数标注数据日期；实际利率与美元是黄金的核心驱动）：");
        builder.AppendLine(FormatYieldLine("DFII10", "实际利率", data));
        builder.AppendLine(FormatYieldLine("DGS10", "名义利率", data));
        builder.AppendLine(FormatIndexLine(data));
        builder.AppendLine(FormatVixLine(data));
        builder.AppendLine(FormatCpiLine(data));
        return builder.ToString().TrimEnd();
    }

    /// <summary>渲染收益率类序列的一行：最新值、数据日期与近 20 期变化（基点）。</summary>
    /// <param name="seriesId">FRED 序列代码。</param>
    /// <param name="label">行首名称。</param>
    /// <param name="data">读数集合。</param>
    /// <returns>该行文本。</returns>
    private static string FormatYieldLine(
        string seriesId,
        string label,
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>> data)
    {
        if (!data.TryGetValue(seriesId, out IReadOnlyList<(DateOnly Date, double Value)>? points)
            || points.Count == 0)
        {
            return label + "：不可用";
        }

        (DateOnly date, double value) = points[^1];
        string change = "不可用";
        if (points.Count > 20)
        {
            double basisPoints = (value - points[^21].Value) * 100.0;
            change = basisPoints.ToString("+0;-0", CultureInfo.InvariantCulture) + "bp";
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "{0}：{1}（{2}），近 20 期 {3}",
            label,
            value.ToString("0.00", CultureInfo.InvariantCulture) + "%",
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            change);
    }

    /// <summary>渲染广义美元指数的一行：最新值、数据日期与近 20 期涨跌幅。</summary>
    /// <param name="data">读数集合。</param>
    /// <returns>该行文本。</returns>
    private static string FormatIndexLine(
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>> data)
    {
        if (!data.TryGetValue("DTWEXBGS", out IReadOnlyList<(DateOnly Date, double Value)>? points)
            || points.Count == 0)
        {
            return "美元：不可用";
        }

        (DateOnly date, double value) = points[^1];
        string change = "不可用";
        if (points.Count > 20 && points[^21].Value > 0)
        {
            double percent = (value / points[^21].Value - 1.0) * 100.0;
            change = percent.ToString("+0.00;-0.00", CultureInfo.InvariantCulture) + "%";
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "美元：广义美元指数 {0}（{1}），近 20 期 {2}",
            value.ToString("0.00", CultureInfo.InvariantCulture),
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            change);
    }

    /// <summary>渲染 VIX 的一行：最新值、数据日期与近 5 期点数变化。</summary>
    /// <param name="data">读数集合。</param>
    /// <returns>该行文本。</returns>
    private static string FormatVixLine(
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>> data)
    {
        if (!data.TryGetValue("VIXCLS", out IReadOnlyList<(DateOnly Date, double Value)>? points)
            || points.Count == 0)
        {
            return "风险情绪：不可用";
        }

        (DateOnly date, double value) = points[^1];
        string change = "不可用";
        if (points.Count > 5)
        {
            double delta = value - points[^6].Value;
            change = delta.ToString("+0.00;-0.00", CultureInfo.InvariantCulture);
        }

        return string.Format(
            CultureInfo.InvariantCulture,
            "风险情绪：VIX {0}（{1}），近 5 期 {2}",
            value.ToString("0.00", CultureInfo.InvariantCulture),
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            change);
    }

    /// <summary>渲染 CPI 的一行：最新数据月的同比涨幅。</summary>
    /// <param name="data">读数集合。</param>
    /// <returns>该行文本。</returns>
    private static string FormatCpiLine(
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>> data)
    {
        if (!data.TryGetValue("CPIAUCSL", out IReadOnlyList<(DateOnly Date, double Value)>? points)
            || points.Count <= 12)
        {
            return "通胀：不可用";
        }

        (DateOnly date, double value) = points[^1];
        double yearAgo = points[^13].Value;
        if (yearAgo <= 0)
        {
            return "通胀：不可用";
        }

        double yearOverYear = (value / yearAgo - 1.0) * 100.0;
        return string.Format(
            CultureInfo.InvariantCulture,
            "通胀：CPI 同比 {0}（数据月 {1}）",
            yearOverYear.ToString("+0.00;-0.00", CultureInfo.InvariantCulture) + "%",
            date.ToString("yyyy-MM", CultureInfo.InvariantCulture));
    }
}
