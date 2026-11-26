using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OpenOrders.Domain.Entities;
using OpenOrders.Infrastructure.Persistence;

namespace OpenOrders.Application.Services;

/// <summary>
/// 黄金因子看板（复刻 Gold Monitor 的结构与口径，全部真算）：经 MT5 MCP 拉 XAUUSD 日线、
/// 经 FRED 拉宏观序列，对齐成日频因子矩阵后做 z-score 标准化；以岭回归拟合「未来 20 日收益」，
/// 因模型是加性的，每个因子的 SHAP 贡献有解析解（权重 × 与训练均值的偏离），瀑布图精确可加；
/// 另含滚动 IC、体制标签的马尔可夫转移预测、因子相关矩阵与样本外信号回测。
/// FRED 或单个因子不可用时按因子降级（剔除出模型），K 线不足时整体报错说明。
/// </summary>
public static class GoldDashboard
{
    /// <summary>顶部因子卡：原始读数、z 分数、52 周百分位、单因子 IC、模型权重与 SHAP 贡献。</summary>
    /// <param name="Code">因子编号（F1、F4 等，与原站编号习惯对应）。</param>
    /// <param name="Name">因子中文名。</param>
    /// <param name="RawText">最新原始读数（含单位）的展示文本；不可用时为占位符。</param>
    /// <param name="ChangeText">原始读数较上一交易日变化的展示文本。</param>
    /// <param name="Z">最新 z 分数（252 日滚动）；不可用时为空。</param>
    /// <param name="Percentile52W">最新原始读数在近 252 日中的百分位（0–100）；不可用时为空。</param>
    /// <param name="Ic">单因子 IC（z 与未来 20 日收益的 Spearman 相关，训练段）；未进模型时为空。</param>
    /// <param name="Weight">岭回归权重（每 1 个 z 对应未来 20 日收益的百分点）；未进模型时为空。</param>
    /// <param name="Contribution">SHAP 贡献（百分点）；未进模型时为空。</param>
    /// <param name="Active">该因子是否可用并进入模型。</param>
    /// <param name="Note">一句解读（按 z 与贡献方向生成的规则文案）。</param>
    public sealed record FactorCard(
        string Code,
        string Name,
        string RawText,
        string ChangeText,
        double? Z,
        double? Percentile52W,
        double? Ic,
        double? Weight,
        double? Contribution,
        bool Active,
        string Note);

    /// <summary>SHAP 瀑布的一行：因子名、z 分数与贡献（百分点）。</summary>
    /// <param name="Name">因子中文名。</param>
    /// <param name="Z">最新 z 分数。</param>
    /// <param name="Contribution">SHAP 贡献（百分点），正为看多、负为看空。</param>
    public sealed record WaterfallItem(string Name, double Z, double Contribution);

    /// <summary>IC 折线的一个点：日期与滚动 IC 值。</summary>
    /// <param name="Date">窗口结束日期（yyyy-MM-dd）。</param>
    /// <param name="Value">滚动 60 日 Spearman IC（信号对未来 5 日收益）。</param>
    public sealed record IcPoint(string Date, double Value);

    /// <summary>单因子 IC 列表项。</summary>
    /// <param name="Name">因子中文名。</param>
    /// <param name="Ic">训练段 Spearman IC（对未来 20 日收益）。</param>
    public sealed record FactorIc(string Name, double Ic);

    /// <summary>IC 追踪区块：汇总指标、折线点与单因子 IC 列表。</summary>
    /// <param name="MeanIc">IC 序列均值。</param>
    /// <param name="Icir">ICIR（IC 均值 / IC 标准差）。</param>
    /// <param name="LatestIc">最新一个 IC 点。</param>
    /// <param name="Points">IC 折线点（按时间正序）。</param>
    /// <param name="FactorIcs">单因子 IC 列表（按 IC 降序）。</param>
    public sealed record IcSection(
        double MeanIc,
        double Icir,
        double LatestIc,
        IReadOnlyList<IcPoint> Points,
        IReadOnlyList<FactorIc> FactorIcs);

    /// <summary>某体制的下一期概率。</summary>
    /// <param name="Regime">体制名。</param>
    /// <param name="Probability">由马尔可夫转移矩阵给出的下一日概率（0–1）。</param>
    public sealed record RegimeForecast(string Regime, double Probability);

    /// <summary>体制区块：当前体制与持续天数、马尔可夫下一期概率、宏观四象限与事件叠加。</summary>
    /// <param name="CurrentRegime">当前体制名。</param>
    /// <param name="CurrentDays">当前体制已持续的交易日数。</param>
    /// <param name="Confidence">下一期概率中的最大值（对当前体制的延续/切换置信度）。</param>
    /// <param name="Forecast">四种体制的下一期概率。</param>
    /// <param name="Quadrant">L1 宏观四象限名（过热/滞胀/通缩/复苏）；宏观数据不可用时为空。</param>
    /// <param name="QuadrantDetail">L1 两轴的读数说明。</param>
    /// <param name="OverlayDelta">L3 事件叠加量（−2 至 +2，负为压制）。</param>
    /// <param name="OverlayFlags">L3 命中的事件标记（如利率冲击、避险美元）。</param>
    /// <param name="Verdict">一句话总判定：主导因子与体制。</param>
    public sealed record RegimeSection(
        string CurrentRegime,
        int CurrentDays,
        double Confidence,
        IReadOnlyList<RegimeForecast> Forecast,
        string? Quadrant,
        string? QuadrantDetail,
        double OverlayDelta,
        IReadOnlyList<string> OverlayFlags,
        string Verdict);

    /// <summary>热力图的一个单元格：月末 z 值与利多/利空着色方向。</summary>
    /// <param name="Z">该因子在该月月末的 z 值；缺失时为空。</param>
    /// <param name="Bullish">按贡献符号着色：权重 × z 为正记利多。</param>
    public sealed record HeatCell(double? Z, bool Bullish);

    /// <summary>热力图的一行：因子名与各月单元格。</summary>
    /// <param name="FactorName">因子中文名。</param>
    /// <param name="Cells">与月份列一一对应的单元格。</param>
    public sealed record HeatRow(string FactorName, IReadOnlyList<HeatCell> Cells);

    /// <summary>Regime 热力图区块：近 7 个月的月末因子 z 矩阵。</summary>
    /// <param name="Months">月份列标签（yy-MM）。</param>
    /// <param name="Rows">因子行。</param>
    public sealed record HeatmapSection(IReadOnlyList<string> Months, IReadOnlyList<HeatRow> Rows);

    /// <summary>相关性区块：因子 Spearman 相关矩阵与高相关预警对。</summary>
    /// <param name="Names">矩阵行列的因子名（仅进入模型的因子）。</param>
    /// <param name="Matrix">相关矩阵（行主序，与 Names 对应）。</param>
    /// <param name="Warnings">|r| 大于 0.7 的因子对说明。</param>
    public sealed record CorrelationSection(
        IReadOnlyList<string> Names,
        IReadOnlyList<IReadOnlyList<double>> Matrix,
        IReadOnlyList<string> Warnings);

    /// <summary>净值曲线的一个点：日期、策略净值与买入持有净值（起始均为 100000）。</summary>
    /// <param name="Date">日期（yyyy-MM-dd）。</param>
    /// <param name="Strategy">策略净值。</param>
    /// <param name="Benchmark">买入持有净值。</param>
    public sealed record CurvePoint(string Date, double Strategy, double Benchmark);

    /// <summary>样本外回测区块：策略按信号符号持仓（训练段拟合权重，样本外不再调参），扣单边成本后的统计。</summary>
    /// <param name="Days">样本外交易日数。</param>
    /// <param name="StrategyReturn">策略总收益（%）。</param>
    /// <param name="BenchmarkReturn">同期买入持有收益（%）。</param>
    /// <param name="Sharpe">策略年化 Sharpe（日频 × √252）。</param>
    /// <param name="MaxDrawdown">策略最大回撤（%，负数）。</param>
    /// <param name="WinRate">按持仓段统计的胜率（%）。</param>
    /// <param name="Calmar">年化收益 / 最大回撤绝对值。</param>
    /// <param name="ProfitFactor">持仓段盈亏比（总盈利 / 总亏损绝对值）。</param>
    /// <param name="Trades">持仓段数量。</param>
    /// <param name="CurrentDrawdown">策略当前回撤（%，负数或 0）。</param>
    /// <param name="RiskMultiplier">按当前回撤给出的风险乘数（规则见页面方法说明）。</param>
    /// <param name="Curve">净值曲线采样点。</param>
    public sealed record BacktestSection(
        int Days,
        double StrategyReturn,
        double BenchmarkReturn,
        double Sharpe,
        double MaxDrawdown,
        double WinRate,
        double Calmar,
        double ProfitFactor,
        int Trades,
        double CurrentDrawdown,
        double RiskMultiplier,
        IReadOnlyList<CurvePoint> Curve);

    /// <summary>看板完整响应。</summary>
    /// <param name="Symbol">交易品种。</param>
    /// <param name="Price">最新收盘价（日线）。</param>
    /// <param name="PriceChangePercent">较上一交易日涨跌幅（%）。</param>
    /// <param name="Baseline">模型基准值 E[f(x)]（训练段未来 20 日收益均值，%）。</param>
    /// <param name="Prediction">当前预测值（未来 20 日收益，%）。</param>
    /// <param name="BullishTotal">看多贡献合计（%）。</param>
    /// <param name="BearishTotal">看空贡献合计（%，负数）。</param>
    /// <param name="Factors">因子卡列表（全 10 个，含不可用因子）。</param>
    /// <param name="Waterfall">SHAP 瀑布行（按贡献绝对值降序）。</param>
    /// <param name="Ic">IC 追踪区块；数据不足时为空。</param>
    /// <param name="Regime">体制区块。</param>
    /// <param name="Heatmap">Regime 热力图区块。</param>
    /// <param name="Correlation">相关性区块；可用因子不足 2 个时为空。</param>
    /// <param name="Backtest">样本外回测区块；样本外天数不足时为空。</param>
    /// <param name="TrainSamples">模型训练样本数（完整因子行且有未来 20 日收益的天数）。</param>
    /// <param name="ActiveFactorCount">进入模型的因子数。</param>
    /// <param name="Error">整体不可用时的说明；可用时为空。</param>
    /// <param name="Note">口径提示（如短历史模式说明）；无提示时为空。</param>
    /// <param name="GeneratedAt">本响应的生成时刻（UTC），命中缓存时为缓存生成时刻。</param>
    public sealed record DashboardPayload(
        string Symbol,
        double Price,
        double PriceChangePercent,
        double Baseline,
        double Prediction,
        double BullishTotal,
        double BearishTotal,
        IReadOnlyList<FactorCard> Factors,
        IReadOnlyList<WaterfallItem> Waterfall,
        IcSection? Ic,
        RegimeSection Regime,
        HeatmapSection Heatmap,
        CorrelationSection? Correlation,
        BacktestSection? Backtest,
        int TrainSamples,
        int ActiveFactorCount,
        string? Error,
        string? Note,
        DateTimeOffset GeneratedAt);

    /// <summary>因子定义：编号、名称、原始值单位与解读文案的高/低态短语。</summary>
    /// <param name="Code">因子编号。</param>
    /// <param name="Name">因子中文名。</param>
    /// <param name="Unit">原始值单位后缀（如 %、idx）。</param>
    /// <param name="Decimals">原始值展示的小数位数。</param>
    /// <param name="HighText">z 明显为正时的状态短语。</param>
    /// <param name="LowText">z 明显为负时的状态短语。</param>
    private sealed record FactorDefinition(string Code, string Name, string Unit, int Decimals, string HighText, string LowText);

    /// <summary>因子顺序与编号（与原站习惯对应：F1 美元、F4 通胀、F5 地缘、F6 波动、F10 利差、F11 美元动量、F14 波动动量）。</summary>
    private static readonly FactorDefinition[] Definitions =
    [
        new("F1", "美元指数", " idx", 2, "美元强势", "美元弱势"),
        new("F2", "实际利率", "%", 2, "实际利率高企", "实际利率低迷"),
        new("F4", "通胀预期 BEI", "%", 2, "通胀预期升温", "通胀预期降温"),
        new("F5", "地缘政治风险", "", 1, "地缘风险高企", "地缘压力缓和"),
        new("F6", "黄金波动率 GVZ", "", 1, "GVZ 高位，恐慌溢价", "GVZ 低位，情绪平稳"),
        new("F10", "实际利率-通胀利差", "%", 2, "利差走阔，持有成本上升", "利差收窄，持有成本下降"),
        new("F11", "美元动量 20D", "%", 2, "美元加速走强", "美元动量转弱"),
        new("F12", "均线偏离 50D", "%", 2, "价格远高于 50 日线", "价格远低于 50 日线"),
        new("F13", "金价动量 20/60D", "%", 2, "金价动量强劲", "金价动量疲弱"),
        new("F14", "波动率动量", "%", 1, "波动率急升", "波动率回落"),
    ];

    /// <summary>体制名的固定顺序（马尔可夫矩阵与概率展示共用）。</summary>
    private static readonly string[] RegimeNames = ["趋势上行", "趋势下行", "震荡", "高波动"];

    /// <summary>日线拉取窗口（天）：覆盖 z 的 252 日窗口、训练与样本外回测。</summary>
    private const int DailyWindowDays = 1700;

    /// <summary>D1 根数不足时改拉 H4 聚合的最大根数。</summary>
    private const int H4FallbackBars = 4200;

    /// <summary>看板缓存有效期：重计算较贵（长历史 + FRED），10 分钟足够新。</summary>
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(10);

    /// <summary>保护缓存字典的锁。</summary>
    private static readonly object CacheLock = new();

    /// <summary>按“用户|品种”缓存的看板响应。</summary>
    private static readonly Dictionary<string, (DateTimeOffset At, DashboardPayload Payload)> Cache = new();

    /// <summary>清空黄金看板缓存：切换 MT5 账号后调用，避免短时间内继续展示旧账号终端算出的看板。</summary>
    public static void ClearCache()
    {
        lock (CacheLock)
        {
            Cache.Clear();
        }
    }

    /// <summary>拉取 FRED 序列的共享 HTTP 客户端（fredgraph 公开端点，无需密钥）。</summary>
    private static readonly HttpClient FredHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    /// <summary>一根日线：日期与 OHLC。</summary>
    /// <param name="Date">交易日（服务器时间日期）。</param>
    /// <param name="Open">开盘价。</param>
    /// <param name="High">最高价。</param>
    /// <param name="Low">最低价。</param>
    /// <param name="Close">收盘价。</param>
    private sealed record DailyBar(DateOnly Date, double Open, double High, double Low, double Close);

    /// <summary>
    /// 取得黄金看板响应：优先返回 10 分钟内的缓存；MCP 未配置或日线不足时返回带错误说明的响应。
    /// </summary>
    /// <param name="database">读取用户 MCP 配置的数据库上下文。</param>
    /// <param name="mcp">调用 MT5 MCP 工具的客户端。</param>
    /// <param name="protection">解开 MCP 凭证的数据保护服务。</param>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="owner">已认证用户名（MCP 配置按用户隔离）。</param>
    /// <param name="symbol">交易品种（须已经过 ValidateSymbol 校验）。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>黄金看板响应。</returns>
    public static async Task<DashboardPayload> GetDashboardAsync(
        OpenOrdersDbContext database,
        McpClientService mcp,
        IDataProtectionProvider protection,
        ILogger logger,
        string owner,
        string symbol,
        CancellationToken cancellationToken)
    {
        string cacheKey = owner + "|" + symbol.ToUpperInvariant();
        lock (CacheLock)
        {
            if (Cache.TryGetValue(cacheKey, out (DateTimeOffset At, DashboardPayload Payload) cached)
                && DateTimeOffset.UtcNow - cached.At < CacheLifetime)
            {
                return cached.Payload;
            }
        }

        AiConfiguration configuration;
        string token;
        try
        {
            (configuration, token) = await ResolveMcpAsync(database, protection, owner, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "黄金看板解析 MCP 配置失败，用户={Owner}", owner);
            string message = exception is ArgumentException
                ? exception.Message
                : "MCP 配置不可用，黄金看板暂时无法计算。";
            return ErrorPayload(symbol, message);
        }

        Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>>> fredTask =
            LoadFredAsync(logger, cancellationToken);
        List<DailyBar> bars;
        try
        {
            bars = await LoadDailyBarsAsync(mcp, configuration, token, symbol, logger, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "黄金看板拉取日线失败，品种={Symbol}", symbol);
            return ErrorPayload(symbol, "MT5 日线拉取失败，黄金看板暂时不可用。");
        }

        if (bars.Count < 200)
        {
            return ErrorPayload(symbol, $"日线数据不足（仅 {bars.Count} 根，至少需要 200 根），黄金看板暂时不可用。");
        }

        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>> fred = await fredTask;
        DashboardPayload payload = Build(bars, fred, symbol, logger);
        if (payload.Error is null)
        {
            lock (CacheLock)
            {
                Cache[cacheKey] = (payload.GeneratedAt, payload);
            }
        }

        return payload;
    }

    /// <summary>构造一个只带错误说明的空响应。</summary>
    /// <param name="symbol">交易品种。</param>
    /// <param name="error">错误说明。</param>
    /// <returns>空响应。</returns>
    private static DashboardPayload ErrorPayload(string symbol, string error)
    {
        var regime = new RegimeSection("未知", 0, 0, [], null, null, 0, [], string.Empty);
        var heatmap = new HeatmapSection([], []);
        return new DashboardPayload(
            symbol, 0, 0, 0, 0, 0, 0, [], [], null, regime, heatmap, null, null, 0, 0, error, null, DateTimeOffset.UtcNow);
    }

    /// <summary>找到当前用户启用中的第一个 MT5 MCP 配置并读出其凭证（与自动交易引擎同一解析口径）。</summary>
    /// <param name="database">数据库上下文。</param>
    /// <param name="protection">数据保护服务。</param>
    /// <param name="owner">已认证用户名。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>MCP 配置与明文凭证。</returns>
    /// <exception cref="ArgumentException">尚未配置任何启用的 MCP 时抛出。</exception>
    private static async Task<(AiConfiguration Configuration, string Token)> ResolveMcpAsync(
        OpenOrdersDbContext database,
        IDataProtectionProvider protection,
        string owner,
        CancellationToken cancellationToken)
    {
        (AiConfiguration Configuration, string Token)? pinned = await Mt5AccountService.ResolvePinnedMcpAsync(
            database,
            protection,
            owner,
            cancellationToken);
        if (pinned != null)
        {
            return pinned.Value;
        }

        AiConfiguration? configuration = await database.AiConfigurations
            .AsNoTracking()
            .Where(item => item.UserName == owner && item.Kind == "mcp" && item.Enabled)
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (configuration == null)
        {
            throw new ArgumentException("尚未配置 MT5 MCP：请先在「MCP 管理」中保存并启用 MT5 的 MCP 配置。");
        }

        return (configuration, ReadSecret(protection, configuration));
    }

    /// <summary>兼容数据保护密文和历史明文凭证，不将明文写入日志（与自动交易引擎同一口径）。</summary>
    /// <param name="protection">数据保护服务。</param>
    /// <param name="configuration">当前用户的 MCP 配置。</param>
    /// <returns>可用于本次请求的凭证。</returns>
    private static string ReadSecret(IDataProtectionProvider protection, AiConfiguration configuration)
    {
        string secret = configuration.Secret;
        if (secret.StartsWith("CfDJ8", StringComparison.Ordinal))
        {
            return protection.CreateProtector("OpenOrders.AiSecrets.v1").Unprotect(secret);
        }

        return secret.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? secret[7..].Trim() : secret.Trim();
    }

    /// <summary>
    /// 拉取日线：先按 D1 分段拉约 1700 天窗口（分段绕开 MCP 单次返回的根数上限）；
    /// 根数不足 350 时改拉 H4 分段并按日聚合（部分终端 D1 历史残缺）。
    /// </summary>
    /// <param name="mcp">MCP 客户端。</param>
    /// <param name="configuration">已解析的 MT5 MCP 配置。</param>
    /// <param name="token">MCP 凭证。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>按日期正序的日线列表。</returns>
    private static async Task<List<DailyBar>> LoadDailyBarsAsync(
        McpClientService mcp,
        AiConfiguration configuration,
        string token,
        string symbol,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        List<DailyBar> daily = await LoadBarsChunkedAsync(
            mcp, configuration, token, symbol, "D1", DailyWindowDays * 1440.0, 300.0 * 1440, cancellationToken);
        if (daily.Count >= 350)
        {
            return daily;
        }

        logger.LogWarning("黄金看板 D1 仅 {Count} 根，改拉 H4 聚合，品种={Symbol}", daily.Count, symbol);
        List<DailyBar> h4 = await LoadBarsChunkedAsync(
            mcp, configuration, token, symbol, "H4", H4FallbackBars * 240.0, 1000.0 * 240, cancellationToken);
        return AggregateDaily(h4);
    }

    /// <summary>
    /// 分段拉取 K 线：把总窗口按 chunkMinutes 切成多段依次请求，按日期合并去重后正序返回。
    /// 单次请求根数过多时 MCP 服务端可能截断，分段可绕开该上限；终端历史本身不足时结果不变。
    /// </summary>
    /// <param name="mcp">MCP 客户端。</param>
    /// <param name="configuration">已解析的 MT5 MCP 配置。</param>
    /// <param name="token">MCP 凭证。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="period">周期代码（D1 或 H4）。</param>
    /// <param name="totalMinutes">总窗口（分钟）。</param>
    /// <param name="chunkMinutes">每段窗口（分钟）。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>合并后的 K 线列表：D1 按日期去重并正序；H4 保留全部（同日多根，聚合时按序取首开末收）。</returns>
    private static async Task<List<DailyBar>> LoadBarsChunkedAsync(
        McpClientService mcp,
        AiConfiguration configuration,
        string token,
        string symbol,
        string period,
        double totalMinutes,
        double chunkMinutes,
        CancellationToken cancellationToken)
    {
        var serverNow = DateTime.UtcNow.AddHours(3);
        var merged = new List<DailyBar>();
        double offset = 0;
        while (offset < totalMinutes)
        {
            double span = Math.Min(chunkMinutes, totalMinutes - offset);
            DateTime to = serverNow.AddMinutes(-offset);
            DateTime from = to.AddMinutes(-span);
            List<DailyBar> part = await LoadBarsRangeAsync(
                mcp, configuration, token, symbol, period, from, to, cancellationToken);
            merged.AddRange(part);
            offset += span;
        }

        if (period == "D1")
        {
            return merged
                .GroupBy(bar => bar.Date)
                .Select(group => group.First())
                .OrderBy(bar => bar.Date)
                .ToList();
        }

        return merged.OrderBy(bar => bar.Date).ToList();
    }

    /// <summary>拉取指定时间范围内的 K 线并转成带日期的列表（时间字段兼容文本与 Unix 秒）。</summary>
    /// <param name="mcp">MCP 客户端。</param>
    /// <param name="configuration">已解析的 MT5 MCP 配置。</param>
    /// <param name="token">MCP 凭证。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="period">周期代码（D1 或 H4）。</param>
    /// <param name="fromServer">起始时刻（MT5 服务器时间 UTC+3 的字面标签）。</param>
    /// <param name="toServer">结束时刻（同上）。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>按日期正序的 K 线列表（H4 时一根一条，日期为该 K 线的服务器日期）。</returns>
    private static async Task<List<DailyBar>> LoadBarsRangeAsync(
        McpClientService mcp,
        AiConfiguration configuration,
        string token,
        string symbol,
        string period,
        DateTime fromServer,
        DateTime toServer,
        CancellationToken cancellationToken)
    {
        // 与自动交易引擎同口径：工具按 MT5 服务器时间（UTC+3）字面标签筛选。
        var arguments = new
        {
            symbol,
            period,
            datetime_from = fromServer.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            datetime_to = toServer.AddHours(2).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
        };
        JsonNode result = await mcp.CallToolAsync(
            configuration,
            token,
            "get_chart_history",
            JsonSerializer.SerializeToElement(arguments),
            cancellationToken);
        JsonNode payload = Mt5TradeManagementService.ExtractPayload(result);
        var bars = new List<DailyBar>();
        if (payload["history"] is not JsonArray history)
        {
            return bars;
        }

        foreach (JsonNode? item in history)
        {
            if (item is not JsonObject barObject)
            {
                continue;
            }

            DateOnly? date = ParseBarDate(barObject["time"]);
            if (date is null)
            {
                continue;
            }

            bars.Add(new DailyBar(
                date.Value,
                ReadValue(barObject, "open"),
                ReadValue(barObject, "high"),
                ReadValue(barObject, "low"),
                ReadValue(barObject, "close")));
        }

        bars.Sort((left, right) => left.Date.CompareTo(right.Date));
        return bars;
    }

    /// <summary>把 H4 K 线按服务器日期聚合成日线：开=当日首根开、高/低=极值、收=当日末根收。</summary>
    /// <param name="bars">按时间正序的 H4 K 线（日期字段为每根的日期）。</param>
    /// <returns>按日期正序的日线列表。</returns>
    private static List<DailyBar> AggregateDaily(List<DailyBar> bars)
    {
        var result = new List<DailyBar>();
        foreach (IGrouping<DateOnly, DailyBar> group in bars.GroupBy(bar => bar.Date).OrderBy(group => group.Key))
        {
            List<DailyBar> day = group.ToList();
            result.Add(new DailyBar(
                group.Key,
                day[0].Open,
                day.Max(item => item.High),
                day.Min(item => item.Low),
                day[^1].Close));
        }

        return result;
    }

    /// <summary>解析 K 线时间字段：支持 Unix 秒（数值或数字文本）与常见日期时间文本。</summary>
    /// <param name="node">time 字段的 JSON 节点。</param>
    /// <returns>日期；无法解析时为空。</returns>
    private static DateOnly? ParseBarDate(JsonNode? node)
    {
        if (node is not JsonValue value)
        {
            return null;
        }

        if (value.TryGetValue<double>(out double unix))
        {
            return DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds((long)unix).UtcDateTime);
        }

        if (!value.TryGetValue<string>(out string? text) || string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out long seconds))
        {
            return DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime);
        }

        if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTime parsed))
        {
            return DateOnly.FromDateTime(parsed);
        }

        return null;
    }

    /// <summary>读取 K 线 JSON 对象中的数值字段。</summary>
    /// <param name="entry">单根 K 线对象。</param>
    /// <param name="name">字段名。</param>
    /// <returns>数值；缺失或不可解析时返回 0。</returns>
    private static double ReadValue(JsonObject entry, string name)
    {
        return entry[name] is JsonValue value && value.TryGetValue<double>(out double parsed) ? parsed : 0;
    }

    /// <summary>
    /// 并行拉取看板需要的 FRED 序列（约 1500 天）：实际利率、名义利率、通胀预期、广义美元、VIX、黄金波动率、地缘风险（月频）。
    /// 单个序列失败只降级该序列（对应因子置不可用），全部失败返回空字典。
    /// </summary>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>序列代码到读数列表的字典（只含成功序列）。</returns>
    private static async Task<IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>>> LoadFredAsync(
        ILogger logger,
        CancellationToken cancellationToken)
    {
        string[] ids = ["DFII10", "DGS10", "T5YIFR", "DTWEXBGS", "VIXCLS", "GVZCLS", "GPR"];
        var tasks = new List<Task<(string Id, IReadOnlyList<(DateOnly Date, double Value)> Points)>>();
        foreach (string id in ids)
        {
            tasks.Add(FetchFredSeriesAsync(id, logger, cancellationToken));
        }

        (string Id, IReadOnlyList<(DateOnly Date, double Value)> Points)[] results = await Task.WhenAll(tasks);
        var data = new Dictionary<string, IReadOnlyList<(DateOnly Date, double Value)>>();
        foreach ((string id, IReadOnlyList<(DateOnly Date, double Value)> points) in results)
        {
            if (points.Count > 0)
            {
                data[id] = points;
            }
        }

        return data;
    }

    /// <summary>拉取并解析单个 FRED 序列；失败时记录异常并返回空列表。</summary>
    /// <param name="id">FRED 序列代码。</param>
    /// <param name="logger">记录拉取异常的日志。</param>
    /// <param name="cancellationToken">请求取消标记。</param>
    /// <returns>序列代码与读数列表的配对。</returns>
    private static async Task<(string Id, IReadOnlyList<(DateOnly Date, double Value)> Points)> FetchFredSeriesAsync(
        string id,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        try
        {
            string cosd = DateTime.UtcNow.AddDays(-1500).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string url = string.Format(
                CultureInfo.InvariantCulture,
                "https://fred.stlouisfed.org/graph/fredgraph.csv?id={0}&cosd={1}",
                id,
                cosd);
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("OpenOrders/1.0");
            using HttpResponseMessage response = await FredHttp.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();
            string csv = await response.Content.ReadAsStringAsync(cancellationToken);
            return (id, FundamentalFactors.ParseSeries(csv));
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // HttpClient 超时抛 TaskCanceledException（调用方未取消），按拉取失败降级，不向上穿透。
            logger.LogError(exception, "黄金看板拉取 FRED 序列失败，序列={SeriesId}", id);
            return (id, []);
        }
    }

    /// <summary>
    /// 分析主流程：对齐宏观序列 → 计算因子原始矩阵与 z 分数 → 岭回归拟合未来 20 日收益 →
    /// 生成因子卡、SHAP 瀑布、IC、体制、热力图、相关性与样本外回测等全部区块。
    /// </summary>
    /// <param name="bars">按日期正序的日线（不少于 320 根）。</param>
    /// <param name="fred">FRED 序列字典（可为空或缺序列，按因子降级）。</param>
    /// <param name="symbol">交易品种。</param>
    /// <param name="logger">记录异常的日志（本方法内部不预期抛错，保留参数与其它入口一致）。</param>
    /// <returns>看板完整响应。</returns>
    private static DashboardPayload Build(
        List<DailyBar> bars,
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>> fred,
        string symbol,
        ILogger logger)
    {
        int n = bars.Count;
        double[] closes = bars.Select(bar => bar.Close).ToArray();

        // 短历史模式：终端日线不足 400 根时（如演示终端只给约一年），z 窗口与训练门槛同比缩短，
        // 看板照常出数但在响应里标注口径差异；历史补足后自动恢复完整口径。
        bool shortHistory = n < 400;
        int zWindow = shortHistory ? 120 : 252;
        int zMinCount = shortHistory ? 60 : 120;
        int coverageMin = shortHistory ? (int)(n * 0.8) : 250;
        int trainMin = shortHistory ? 60 : 120;

        // 宏观序列按交易日对齐（前向填充：取日期不晚于当日的最晚读数）。
        double?[] dxy = Align(fred, "DTWEXBGS", bars);
        double?[] real = Align(fred, "DFII10", bars);
        double?[] bei = Align(fred, "T5YIFR", bars);
        double?[] gpr = Align(fred, "GPR", bars);
        double?[] gvz = Align(fred, "GVZCLS", bars);

        // 因子原始矩阵（行=因子，列=交易日），顺序与 Definitions 一致。
        var raw = new double?[Definitions.Length][];
        for (int j = 0; j < Definitions.Length; j++)
        {
            raw[j] = new double?[n];
        }

        double?[] ma50 = MovingAverage(closes, 50);
        for (int t = 0; t < n; t++)
        {
            raw[0][t] = dxy[t];
            raw[1][t] = real[t];
            raw[2][t] = bei[t];
            raw[3][t] = gpr[t];
            raw[4][t] = gvz[t];
            raw[5][t] = real[t] is double rv && bei[t] is double bv ? rv - bv : null;
            raw[6][t] = PercentChange(dxy, t, 20);
            raw[7][t] = ma50[t] is double ma && ma != 0 ? (closes[t] / ma - 1) * 100 : null;
            raw[8][t] = t >= 60
                ? ((closes[t] / closes[t - 20] - 1) + (closes[t] / closes[t - 60] - 1)) / 2 * 100
                : null;
            raw[9][t] = PercentChange(gvz, t, 20);
        }

        // 可用因子：非空读数达到覆盖门槛（完整口径 250，短历史按 80% 根数）且最新读数存在。
        var active = new List<int>();
        for (int j = 0; j < Definitions.Length; j++)
        {
            int count = raw[j].Count(value => value is not null);
            if (count >= coverageMin && raw[j][n - 1] is not null)
            {
                active.Add(j);
            }
        }

        if (active.Count < 2)
        {
            return ErrorPayload(symbol, "可用因子不足（宏观与价格因子均缺失），黄金看板暂时不可用。");
        }

        // z 分数（滚动窗口与最少读数随历史长度取完整/短历史口径）。
        var z = new double?[Definitions.Length][];
        foreach (int j in active)
        {
            z[j] = RollingZ(raw[j], zWindow, zMinCount);
        }

        // 完整行（全部可用因子都有 z 的交易日）与未来收益。
        double?[] fwd20 = ForwardReturn(closes, 20);
        double?[] fwd5 = ForwardReturn(closes, 5);
        var complete = new List<int>();
        for (int t = 0; t < n; t++)
        {
            bool ok = true;
            foreach (int j in active)
            {
                if (z[j][t] is null)
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
            {
                complete.Add(t);
            }
        }

        List<int> train = complete.Where(t => fwd20[t] is not null).ToList();
        if (train.Count < trainMin)
        {
            return ErrorPayload(symbol, $"模型训练样本不足（{train.Count} 天，至少需要 {trainMin} 天），黄金看板暂时不可用。");
        }

        int k = active.Count;
        double[][] trainX = train.Select(t => active.Select(j => z[j][t]!.Value).ToArray()).ToArray();
        double[] trainY = train.Select(t => fwd20[t]!.Value).ToArray();
        (double[] weights, double intercept, double[] featureMeans, double targetMean) = FitRidge(trainX, trainY);

        // 当前预测取最后一个完整行（通常就是最新交易日）。
        int lastComplete = complete[^1];
        double[] latestZ = active.Select(j => z[j][lastComplete]!.Value).ToArray();
        double prediction = intercept;
        var contributions = new double[k];
        for (int j = 0; j < k; j++)
        {
            contributions[j] = weights[j] * (latestZ[j] - featureMeans[j]);
            prediction += weights[j] * latestZ[j];
        }

        double bullish = contributions.Where(value => value > 0).Sum();
        double bearish = contributions.Where(value => value < 0).Sum();

        // 单因子 IC（训练段 Spearman：因子 z 对未来 20 日收益）。
        var factorIcs = new double?[Definitions.Length];
        for (int a = 0; a < k; a++)
        {
            double[] xs = train.Select(t => z[active[a]][t]!.Value).ToArray();
            factorIcs[active[a]] = Spearman(xs, trainY);
        }

        List<FactorCard> cards = BuildCards(raw, z, active, weights, contributions, factorIcs, n);
        var waterfall = new List<WaterfallItem>();
        for (int a = 0; a < k; a++)
        {
            waterfall.Add(new WaterfallItem(Definitions[active[a]].Name, latestZ[a], contributions[a]));
        }

        waterfall.Sort((left, right) => Math.Abs(right.Contribution).CompareTo(Math.Abs(left.Contribution)));
        IcSection? ic = BuildIcSection(complete, z, active, weights, intercept, fwd5, bars, factorIcs);
        RegimeSection regime = BuildRegimeSection(bars, closes, dxy, real, bei, z, active, contributions);
        HeatmapSection heatmap = BuildHeatmap(bars, z, active, weights);
        CorrelationSection? correlation = BuildCorrelation(raw, active, n);
        BacktestSection? backtest = BuildBacktest(complete, z, active, fwd20, closes, bars);
        double priceChange = n >= 2 && closes[n - 2] != 0 ? (closes[n - 1] / closes[n - 2] - 1) * 100 : 0;
        return new DashboardPayload(
            symbol,
            closes[n - 1],
            priceChange,
            targetMean,
            prediction,
            bullish,
            bearish,
            cards,
            waterfall,
            ic,
            regime,
            heatmap,
            correlation,
            backtest,
            train.Count,
            k,
            null,
            shortHistory
                ? $"终端日线历史较短（{n} 根），已按短历史模式计算（z 窗口 {zWindow} 日、训练门槛 {trainMin} 天）；在 MT5 终端加载更长历史后将自动恢复完整口径。"
                : null,
            DateTimeOffset.UtcNow);
    }

    /// <summary>组装 10 张因子卡：原始读数与日变动、z、52 周百分位、IC、权重、贡献与一句解读。</summary>
    /// <param name="raw">因子原始矩阵。</param>
    /// <param name="z">因子 z 矩阵（仅可用因子有值）。</param>
    /// <param name="active">可用因子下标列表。</param>
    /// <param name="weights">模型权重（与 active 对应）。</param>
    /// <param name="contributions">SHAP 贡献（与 active 对应）。</param>
    /// <param name="factorIcs">单因子 IC（按因子下标）。</param>
    /// <param name="n">交易日总数。</param>
    /// <returns>因子卡列表（顺序与 Definitions 一致）。</returns>
    private static List<FactorCard> BuildCards(
        double?[][] raw,
        double?[][] z,
        List<int> active,
        double[] weights,
        double[] contributions,
        double?[] factorIcs,
        int n)
    {
        var cards = new List<FactorCard>();
        for (int j = 0; j < Definitions.Length; j++)
        {
            FactorDefinition definition = Definitions[j];
            int activeIndex = active.IndexOf(j);
            bool isActive = activeIndex >= 0;
            int lastIdx = -1;
            int prevIdx = -1;
            for (int t = n - 1; t >= 0; t--)
            {
                if (raw[j][t] is not null)
                {
                    if (lastIdx < 0)
                    {
                        lastIdx = t;
                    }
                    else
                    {
                        prevIdx = t;
                        break;
                    }
                }
            }

            if (lastIdx < 0)
            {
                cards.Add(new FactorCard(
                    definition.Code, definition.Name, "不可用", string.Empty, null, null, null, null, null, false,
                    "数据不可用（数据源缺失或历史不足）"));
                continue;
            }

            double latest = raw[j][lastIdx]!.Value;
            string rawText = latest.ToString("F" + definition.Decimals, CultureInfo.InvariantCulture) + definition.Unit;
            string changeText = prevIdx >= 0
                ? (latest - raw[j][prevIdx]!.Value).ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture)
                : string.Empty;
            double? percentile = null;
            var windowValues = new List<double>();
            for (int t = Math.Max(0, lastIdx - 251); t <= lastIdx; t++)
            {
                if (raw[j][t] is double value)
                {
                    windowValues.Add(value);
                }
            }

            if (windowValues.Count >= 30)
            {
                int below = windowValues.Count(value => value <= latest);
                percentile = (double)below / windowValues.Count * 100;
            }

            double? zValue = isActive ? z[j][lastIdx] : null;
            double? weight = isActive ? weights[activeIndex] : null;
            double? contribution = isActive ? contributions[activeIndex] : null;
            string note;
            if (!isActive)
            {
                note = "未进入模型（历史不足 250 日或最新读数缺失）";
            }
            else
            {
                string state = zValue!.Value >= 0.5
                    ? definition.HighText
                    : zValue.Value <= -0.5
                        ? definition.LowText
                        : "处于中性区间";
                string effect = contribution!.Value >= 0
                    ? $"贡献看多 {contribution.Value:+0.00}%"
                    : $"贡献看空 {contribution.Value:0.00}%";
                note = state + "，" + effect;
            }

            cards.Add(new FactorCard(
                definition.Code,
                definition.Name,
                rawText,
                changeText,
                zValue,
                percentile,
                isActive ? factorIcs[j] : null,
                weight,
                contribution,
                isActive,
                note));
        }

        return cards;
    }

    /// <summary>组装 IC 区块：合成信号的滚动 60 日 Spearman IC（对未来 5 日收益，每 5 日取一个点）与单因子 IC 列表。</summary>
    /// <param name="complete">完整行（交易日下标）列表。</param>
    /// <param name="z">因子 z 矩阵。</param>
    /// <param name="active">可用因子下标列表。</param>
    /// <param name="weights">模型权重。</param>
    /// <param name="intercept">模型截距。</param>
    /// <param name="fwd5">未来 5 日收益序列。</param>
    /// <param name="bars">日线列表（取日期）。</param>
    /// <param name="factorIcs">单因子 IC（按因子下标）。</param>
    /// <returns>IC 区块；点数不足时为空。</returns>
    private static IcSection? BuildIcSection(
        List<int> complete,
        double?[][] z,
        List<int> active,
        double[] weights,
        double intercept,
        double?[] fwd5,
        List<DailyBar> bars,
        double?[] factorIcs)
    {
        var signal = new Dictionary<int, double>();
        foreach (int t in complete)
        {
            double value = intercept;
            for (int a = 0; a < active.Count; a++)
            {
                value += weights[a] * z[active[a]][t]!.Value;
            }

            signal[t] = value;
        }

        var points = new List<IcPoint>();
        for (int e = 65; e < bars.Count; e += 5)
        {
            var xs = new List<double>();
            var ys = new List<double>();
            for (int t = e - 60; t <= e; t++)
            {
                if (signal.TryGetValue(t, out double s) && fwd5[t] is double f)
                {
                    xs.Add(s);
                    ys.Add(f);
                }
            }

            if (xs.Count >= 30)
            {
                double? ic = Spearman(xs.ToArray(), ys.ToArray());
                if (ic is not null)
                {
                    points.Add(new IcPoint(bars[e].Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ic.Value));
                }
            }
        }

        if (points.Count > 24)
        {
            points = points.Skip(points.Count - 24).ToList();
        }

        var factorList = new List<FactorIc>();
        foreach (int j in active)
        {
            if (factorIcs[j] is double value)
            {
                factorList.Add(new FactorIc(Definitions[j].Name, value));
            }
        }

        factorList.Sort((left, right) => right.Ic.CompareTo(left.Ic));
        if (points.Count < 3)
        {
            return null;
        }

        double[] values = points.Select(point => point.Value).ToArray();
        double mean = values.Average();
        double std = Math.Sqrt(values.Select(value => (value - mean) * (value - mean)).Average());
        return new IcSection(mean, std > 0 ? mean / std : 0, values[^1], points, factorList);
    }

    /// <summary>
    /// 组装体制区块：日频体制标签（趋势 × 波动）→ 马尔可夫转移矩阵给出下一期概率；
    /// L1 宏观四象限用通胀预期与美元的 60 日变化判定；L3 事件叠加由波动类 z 合成。
    /// </summary>
    /// <param name="bars">日线列表。</param>
    /// <param name="closes">收盘价序列。</param>
    /// <param name="dxy">对齐后的广义美元序列。</param>
    /// <param name="real">对齐后的实际利率序列。</param>
    /// <param name="bei">对齐后的通胀预期序列。</param>
    /// <param name="z">因子 z 矩阵。</param>
    /// <param name="active">可用因子下标列表。</param>
    /// <param name="contributions">SHAP 贡献（与 active 对应）。</param>
    /// <returns>体制区块。</returns>
    private static RegimeSection BuildRegimeSection(
        List<DailyBar> bars,
        double[] closes,
        double?[] dxy,
        double?[] real,
        double?[] bei,
        double?[][] z,
        List<int> active,
        double[] contributions)
    {
        int n = bars.Count;
        double?[] ma50 = MovingAverage(closes, 50);
        double?[] ma200 = MovingAverage(closes, 200);
        double[] atrPercent = AtrPercent(bars, 14);
        var labels = new int?[n];
        for (int t = 199; t < n; t++)
        {
            double volRank = PercentileRank(atrPercent, t, 252);
            if (volRank >= 0.8)
            {
                labels[t] = 3;
            }
            else if (closes[t] > ma200[t]!.Value && ma50[t]!.Value > ma200[t]!.Value)
            {
                labels[t] = 0;
            }
            else if (closes[t] < ma200[t]!.Value && ma50[t]!.Value < ma200[t]!.Value)
            {
                labels[t] = 1;
            }
            else
            {
                labels[t] = 2;
            }
        }

        int current = labels[n - 1] ?? 2;
        int days = 0;
        for (int t = n - 1; t >= 0 && labels[t] == current; t--)
        {
            days++;
        }

        var counts = new double[4, 4];
        for (int t = 200; t < n; t++)
        {
            if (labels[t - 1] is int from && labels[t] is int to)
            {
                counts[from, to] += 1;
            }
        }

        var forecast = new List<RegimeForecast>();
        double rowSum = 0;
        for (int j = 0; j < 4; j++)
        {
            rowSum += counts[current, j];
        }

        double confidence = 0;
        for (int j = 0; j < 4; j++)
        {
            double probability = rowSum > 0 ? counts[current, j] / rowSum : 0.25;
            confidence = Math.Max(confidence, probability);
            forecast.Add(new RegimeForecast(RegimeNames[j], probability));
        }

        string? quadrant = null;
        string? quadrantDetail = null;
        if (bei[n - 1] is not null && bei[n - 61] is not null && dxy[n - 1] is not null && dxy[n - 61] is not null)
        {
            double inflationChange = bei[n - 1]!.Value - bei[n - 61]!.Value;
            double usdChange = (dxy[n - 1]!.Value / dxy[n - 61]!.Value - 1) * 100;
            bool growthUp = usdChange <= 0;
            bool inflationUp = inflationChange >= 0;
            quadrant = (growthUp, inflationUp) switch
            {
                (true, true) => "过热",
                (false, true) => "滞胀",
                (false, false) => "通缩",
                (true, false) => "复苏"
            };
            quadrantDetail = string.Create(
                CultureInfo.InvariantCulture,
                $"通胀轴：BEI 60 日 {(inflationChange >= 0 ? "上行" : "回落")} {inflationChange:+0.00;-0.00}pp；增长轴：美元 60 日 {usdChange:+0.00;-0.00}%（美元弱≈增长强）");
        }

        double stress = 0;
        int stressCount = 0;
        foreach (int j in new[] { 4, 9 })
        {
            int a = active.IndexOf(j);
            if (a >= 0)
            {
                int lastComplete = n - 1;
                while (lastComplete >= 0 && z[j][lastComplete] is null)
                {
                    lastComplete--;
                }

                if (lastComplete >= 0)
                {
                    stress += z[j][lastComplete]!.Value;
                    stressCount++;
                }
            }
        }

        double overlay = stressCount > 0 ? Math.Clamp(-stress / stressCount, -2, 2) : 0;
        var flags = new List<string>();
        if (real[n - 1] is not null && real[n - 21] is not null
            && Math.Abs(real[n - 1]!.Value - real[n - 21]!.Value) >= 0.2)
        {
            flags.Add("利率冲击");
        }

        int dxyActive = active.IndexOf(0);
        if (dxyActive >= 0 && z[0][n - 1] is double dxyZ && dxyZ >= 1.5)
        {
            flags.Add("避险美元");
        }

        int gvzActive = active.IndexOf(4);
        if (gvzActive >= 0 && z[4][n - 1] is double gvzZ && gvzZ >= 1.5)
        {
            flags.Add("恐慌溢价");
        }

        int dominant = 0;
        for (int a = 1; a < contributions.Length; a++)
        {
            if (Math.Abs(contributions[a]) > Math.Abs(contributions[dominant]))
            {
                dominant = a;
            }
        }

        string verdict = string.Create(
            CultureInfo.InvariantCulture,
            $"主导因子：{Definitions[active[dominant]].Name}（贡献 {contributions[dominant]:+0.00;-0.00}%）；当前体制：{RegimeNames[current]}");
        return new RegimeSection(
            RegimeNames[current], days, confidence, forecast, quadrant, quadrantDetail, overlay, flags, verdict);
    }

    /// <summary>组装热力图：近 7 个月每月月末的因子 z（着色按权重 × z 的贡献符号）。</summary>
    /// <param name="bars">日线列表。</param>
    /// <param name="z">因子 z 矩阵。</param>
    /// <param name="active">可用因子下标列表。</param>
    /// <param name="weights">模型权重（与 active 对应）。</param>
    /// <returns>热力图区块。</returns>
    private static HeatmapSection BuildHeatmap(List<DailyBar> bars, double?[][] z, List<int> active, double[] weights)
    {
        var monthEnds = new List<int>();
        for (int t = 0; t < bars.Count; t++)
        {
            bool isEnd = t == bars.Count - 1
                || bars[t + 1].Date.Year != bars[t].Date.Year
                || bars[t + 1].Date.Month != bars[t].Date.Month;
            if (isEnd)
            {
                monthEnds.Add(t);
            }
        }

        if (monthEnds.Count > 7)
        {
            monthEnds = monthEnds.Skip(monthEnds.Count - 7).ToList();
        }

        var months = monthEnds
            .Select(t => bars[t].Date.ToString("yy-MM", CultureInfo.InvariantCulture))
            .ToList();
        var rows = new List<HeatRow>();
        for (int a = 0; a < active.Count; a++)
        {
            int j = active[a];
            var cells = new List<HeatCell>();
            foreach (int t in monthEnds)
            {
                double? value = z[j][t];
                cells.Add(new HeatCell(value, value is double v && weights[a] * v >= 0));
            }

            rows.Add(new HeatRow(Definitions[j].Name, cells));
        }

        return new HeatmapSection(months, rows);
    }

    /// <summary>组装相关性区块：近 252 日因子原始值的两两 Spearman 相关与 |r| 大于 0.7 的预警对。</summary>
    /// <param name="raw">因子原始矩阵。</param>
    /// <param name="active">可用因子下标列表。</param>
    /// <param name="n">交易日总数。</param>
    /// <returns>相关性区块；可用因子不足 2 个时为空。</returns>
    private static CorrelationSection? BuildCorrelation(double?[][] raw, List<int> active, int n)
    {
        if (active.Count < 2)
        {
            return null;
        }

        int from = Math.Max(0, n - 252);
        var names = active.Select(j => Definitions[j].Name).ToList();
        var matrix = new List<IReadOnlyList<double>>();
        var warnings = new List<string>();
        for (int a = 0; a < active.Count; a++)
        {
            var row = new List<double>();
            for (int b = 0; b < active.Count; b++)
            {
                if (a == b)
                {
                    row.Add(1);
                    continue;
                }

                var xs = new List<double>();
                var ys = new List<double>();
                for (int t = from; t < n; t++)
                {
                    if (raw[active[a]][t] is double x && raw[active[b]][t] is double y)
                    {
                        xs.Add(x);
                        ys.Add(y);
                    }
                }

                double value = xs.Count >= 60 ? Spearman(xs.ToArray(), ys.ToArray()) ?? 0 : 0;
                row.Add(value);
                if (b > a && Math.Abs(value) > 0.7)
                {
                    warnings.Add(string.Create(
                        CultureInfo.InvariantCulture,
                        $"{names[a]} × {names[b]}：{value:0.00}"));
                }
            }

            matrix.Add(row);
        }

        return new CorrelationSection(names, matrix, warnings);
    }

    /// <summary>
    /// 样本外回测：前 60% 完整行拟合权重，其后交易日按信号符号持仓（|信号| 小于 0.05% 时空仓），
    /// 日收益扣单边 0.03% 的换仓成本；与买入持有对比并给出分段胜率等统计。
    /// </summary>
    /// <param name="complete">完整行（交易日下标）列表。</param>
    /// <param name="z">因子 z 矩阵。</param>
    /// <param name="active">可用因子下标列表。</param>
    /// <param name="fwd20">未来 20 日收益序列。</param>
    /// <param name="closes">收盘价序列。</param>
    /// <param name="bars">日线列表（取日期）。</param>
    /// <returns>回测区块；样本外天数不足时为空。</returns>
    private static BacktestSection? BuildBacktest(
        List<int> complete,
        double?[][] z,
        List<int> active,
        double?[] fwd20,
        double[] closes,
        List<DailyBar> bars)
    {
        int splitPos = (int)(complete.Count * 0.6);
        List<int> trainRows = complete.Take(splitPos).Where(t => fwd20[t] is not null).ToList();
        int startBar = complete[splitPos];
        if (trainRows.Count < 60 || bars.Count - startBar < 30)
        {
            return null;
        }

        double[][] trainX = trainRows.Select(t => active.Select(j => z[j][t]!.Value).ToArray()).ToArray();
        double[] trainY = trainRows.Select(t => fwd20[t]!.Value).ToArray();
        (double[] weights, double intercept, _, _) = FitRidge(trainX, trainY);
        var signalByBar = new Dictionary<int, double>();
        foreach (int t in complete)
        {
            double value = intercept;
            for (int a = 0; a < active.Count; a++)
            {
                value += weights[a] * z[active[a]][t]!.Value;
            }

            signalByBar[t] = value;
        }

        const double cost = 0.0003;
        double equity = 100000;
        double peak = equity;
        double maxDrawdown = 0;
        var dailyReturns = new List<double>();
        var curve = new List<CurvePoint>();
        var segments = new List<double>();
        int position = 0;
        double segmentGrowth = 1;
        bool inSegment = false;
        double benchStart = closes[startBar];
        for (int t = startBar; t < bars.Count - 1; t++)
        {
            int next = position;
            if (signalByBar.TryGetValue(t, out double signal))
            {
                next = Math.Abs(signal) < 0.05 ? 0 : Math.Sign(signal);
            }

            double changeCost = Math.Abs(next - position) * cost;
            if (next != position)
            {
                if (inSegment)
                {
                    segments.Add(segmentGrowth - 1 - 2 * cost);
                    inSegment = false;
                }

                position = next;
                segmentGrowth = 1;
                inSegment = position != 0;
            }

            double grossReturn = position * (closes[t + 1] / closes[t] - 1);
            if (inSegment)
            {
                segmentGrowth *= 1 + grossReturn;
            }

            double net = grossReturn - changeCost;
            equity *= 1 + net;
            dailyReturns.Add(net);
            peak = Math.Max(peak, equity);
            maxDrawdown = Math.Min(maxDrawdown, equity / peak - 1);
            curve.Add(new CurvePoint(
                bars[t + 1].Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                equity,
                closes[t + 1] / benchStart * 100000));
        }

        if (inSegment)
        {
            segments.Add(segmentGrowth - 1 - 2 * cost);
        }

        if (curve.Count == 0)
        {
            return null;
        }

        if (curve.Count > 150)
        {
            var sampled = new List<CurvePoint>();
            double step = (double)curve.Count / 150;
            for (int i = 0; i < 150; i++)
            {
                sampled.Add(curve[(int)(i * step)]);
            }

            sampled.Add(curve[^1]);
            curve = sampled;
        }

        double totalReturn = equity / 100000 - 1;
        double benchmarkReturn = closes[^1] / benchStart - 1;
        double meanDaily = dailyReturns.Average();
        double stdDaily = Math.Sqrt(dailyReturns.Select(value => (value - meanDaily) * (value - meanDaily)).Average());
        double sharpe = stdDaily > 0 ? meanDaily / stdDaily * Math.Sqrt(252) : 0;
        double currentDrawdown = equity / peak - 1;
        double annualized = Math.Pow(equity / 100000, 252.0 / dailyReturns.Count) - 1;
        double calmar = maxDrawdown < 0 ? annualized / Math.Abs(maxDrawdown) : 0;
        int wins = segments.Count(value => value > 0);
        double grossWin = segments.Where(value => value > 0).Sum();
        double grossLoss = Math.Abs(segments.Where(value => value < 0).Sum());
        double profitFactor = grossLoss > 0 ? grossWin / grossLoss : (grossWin > 0 ? 99 : 0);
        double riskMultiplier = currentDrawdown >= -0.03 ? 1.0 : currentDrawdown >= -0.08 ? 0.7 : 0.4;
        return new BacktestSection(
            dailyReturns.Count,
            totalReturn * 100,
            benchmarkReturn * 100,
            sharpe,
            maxDrawdown * 100,
            segments.Count > 0 ? (double)wins / segments.Count * 100 : 0,
            calmar,
            Math.Min(profitFactor, 99),
            segments.Count,
            currentDrawdown * 100,
            riskMultiplier,
            curve);
    }

    /// <summary>把 FRED 序列按交易日对齐：每个交易日取日期不晚于当日的最晚读数（前向填充）；序列缺失时全为空。</summary>
    /// <param name="fred">FRED 序列字典。</param>
    /// <param name="id">序列代码。</param>
    /// <param name="bars">日线列表。</param>
    /// <returns>与 bars 等长的对齐序列。</returns>
    private static double?[] Align(
        IReadOnlyDictionary<string, IReadOnlyList<(DateOnly Date, double Value)>> fred,
        string id,
        List<DailyBar> bars)
    {
        var result = new double?[bars.Count];
        if (!fred.TryGetValue(id, out IReadOnlyList<(DateOnly Date, double Value)>? points) || points.Count == 0)
        {
            return result;
        }

        int pointer = 0;
        double? current = null;
        for (int t = 0; t < bars.Count; t++)
        {
            while (pointer < points.Count && points[pointer].Date <= bars[t].Date)
            {
                current = points[pointer].Value;
                pointer++;
            }

            result[t] = current;
        }

        return result;
    }

    /// <summary>计算序列在 t 处回望 lag 日的百分比变化；任一端缺失时为空。</summary>
    /// <param name="series">对齐后的序列。</param>
    /// <param name="t">当前下标。</param>
    /// <param name="lag">回望天数。</param>
    /// <returns>百分比变化（%）；不可计算时为空。</returns>
    private static double? PercentChange(double?[] series, int t, int lag)
    {
        if (t < lag || series[t] is not double now || series[t - lag] is not double before || before == 0)
        {
            return null;
        }

        return (now / before - 1) * 100;
    }

    /// <summary>简单移动平均（窗口不足时为空）。</summary>
    /// <param name="values">数值序列。</param>
    /// <param name="window">窗口长度。</param>
    /// <returns>与输入等长的均线序列。</returns>
    private static double?[] MovingAverage(double[] values, int window)
    {
        var result = new double?[values.Length];
        double sum = 0;
        for (int t = 0; t < values.Length; t++)
        {
            sum += values[t];
            if (t >= window)
            {
                sum -= values[t - window];
            }

            if (t >= window - 1)
            {
                result[t] = sum / window;
            }
        }

        return result;
    }

    /// <summary>滚动 z 分数：以 t 结尾的 window 个读数（跳过空值）求均值与总体标准差，读数不足 minCount 时为空。</summary>
    /// <param name="series">原始序列。</param>
    /// <param name="window">窗口长度（按下标跨度）。</param>
    /// <param name="minCount">窗口内最少读数个数。</param>
    /// <returns>z 分数序列。</returns>
    private static double?[] RollingZ(double?[] series, int window, int minCount)
    {
        var result = new double?[series.Length];
        for (int t = 0; t < series.Length; t++)
        {
            if (series[t] is not double current)
            {
                continue;
            }

            var values = new List<double>();
            for (int i = Math.Max(0, t - window + 1); i <= t; i++)
            {
                if (series[i] is double value)
                {
                    values.Add(value);
                }
            }

            if (values.Count < minCount)
            {
                continue;
            }

            double mean = values.Average();
            double variance = values.Select(value => (value - mean) * (value - mean)).Average();
            double std = Math.Sqrt(variance);
            result[t] = std > 0 ? (current - mean) / std : 0;
        }

        return result;
    }

    /// <summary>未来 horizon 日的收益率序列（%）；越界处为空。</summary>
    /// <param name="closes">收盘价序列。</param>
    /// <param name="horizon">未来天数。</param>
    /// <returns>未来收益序列。</returns>
    private static double?[] ForwardReturn(double[] closes, int horizon)
    {
        var result = new double?[closes.Length];
        for (int t = 0; t + horizon < closes.Length; t++)
        {
            result[t] = closes[t] != 0 ? (closes[t + horizon] / closes[t] - 1) * 100 : null;
        }

        return result;
    }

    /// <summary>ATR 占价比序列（%）：真实波幅的 period 日简单平均除以收盘价。</summary>
    /// <param name="bars">日线列表。</param>
    /// <param name="period">ATR 周期。</param>
    /// <returns>ATR% 序列（前 period 日为 0）。</returns>
    private static double[] AtrPercent(List<DailyBar> bars, int period)
    {
        var result = new double[bars.Count];
        var trueRanges = new double[bars.Count];
        for (int t = 1; t < bars.Count; t++)
        {
            double highLow = bars[t].High - bars[t].Low;
            double highClose = Math.Abs(bars[t].High - bars[t - 1].Close);
            double lowClose = Math.Abs(bars[t].Low - bars[t - 1].Close);
            trueRanges[t] = Math.Max(highLow, Math.Max(highClose, lowClose));
        }

        for (int t = period; t < bars.Count; t++)
        {
            double sum = 0;
            for (int i = t - period + 1; i <= t; i++)
            {
                sum += trueRanges[i];
            }

            result[t] = bars[t].Close != 0 ? sum / period / bars[t].Close * 100 : 0;
        }

        return result;
    }

    /// <summary>计算 values[t] 在回望 window 个值中的百分位（不大于它的占比，0–1）。</summary>
    /// <param name="values">数值序列。</param>
    /// <param name="t">当前下标。</param>
    /// <param name="window">回望跨度。</param>
    /// <returns>百分位（0–1）。</returns>
    private static double PercentileRank(double[] values, int t, int window)
    {
        int from = Math.Max(0, t - window + 1);
        int count = 0;
        int belowOrEqual = 0;
        for (int i = from; i <= t; i++)
        {
            count++;
            if (values[i] <= values[t])
            {
                belowOrEqual++;
            }
        }

        return count > 0 ? (double)belowOrEqual / count : 0;
    }

    /// <summary>
    /// 岭回归：最小化 Σ(y − b − w·x)² + λΣw²，λ 取样本数 × 0.02；返回权重、截距、特征均值与目标均值。
    /// </summary>
    /// <param name="x">特征矩阵（行=样本，列=因子 z）。</param>
    /// <param name="y">目标（未来 20 日收益，%）。</param>
    /// <returns>权重、截距、特征均值与目标均值。</returns>
    private static (double[] Weights, double Intercept, double[] FeatureMeans, double TargetMean) FitRidge(
        double[][] x,
        double[] y)
    {
        int n = y.Length;
        int k = x[0].Length;
        var featureMeans = new double[k];
        for (int j = 0; j < k; j++)
        {
            featureMeans[j] = x.Average(row => row[j]);
        }

        double targetMean = y.Average();
        var xtx = new double[k, k];
        var xty = new double[k];
        for (int i = 0; i < n; i++)
        {
            double centeredY = y[i] - targetMean;
            for (int a = 0; a < k; a++)
            {
                double centeredA = x[i][a] - featureMeans[a];
                xty[a] += centeredA * centeredY;
                for (int b = 0; b < k; b++)
                {
                    xtx[a, b] += centeredA * (x[i][b] - featureMeans[b]);
                }
            }
        }

        double lambda = n * 0.02;
        for (int j = 0; j < k; j++)
        {
            xtx[j, j] += lambda;
        }

        double[] weights = SolveLinear(xtx, xty);
        double intercept = targetMean;
        for (int j = 0; j < k; j++)
        {
            intercept -= weights[j] * featureMeans[j];
        }

        return (weights, intercept, featureMeans, targetMean);
    }

    /// <summary>高斯消元（列主元）求解线性方程组 A·x = b。</summary>
    /// <param name="a">系数矩阵（会被复制，不修改入参）。</param>
    /// <param name="b">右端向量。</param>
    /// <returns>解向量；矩阵奇异时返回零向量。</returns>
    private static double[] SolveLinear(double[,] a, double[] b)
    {
        int k = b.Length;
        var matrix = new double[k, k + 1];
        for (int i = 0; i < k; i++)
        {
            for (int j = 0; j < k; j++)
            {
                matrix[i, j] = a[i, j];
            }

            matrix[i, k] = b[i];
        }

        for (int col = 0; col < k; col++)
        {
            int pivot = col;
            for (int row = col + 1; row < k; row++)
            {
                if (Math.Abs(matrix[row, col]) > Math.Abs(matrix[pivot, col]))
                {
                    pivot = row;
                }
            }

            if (Math.Abs(matrix[pivot, col]) < 1e-12)
            {
                return new double[k];
            }

            if (pivot != col)
            {
                for (int j = col; j <= k; j++)
                {
                    (matrix[col, j], matrix[pivot, j]) = (matrix[pivot, j], matrix[col, j]);
                }
            }

            for (int row = col + 1; row < k; row++)
            {
                double factor = matrix[row, col] / matrix[col, col];
                for (int j = col; j <= k; j++)
                {
                    matrix[row, j] -= factor * matrix[col, j];
                }
            }
        }

        var solution = new double[k];
        for (int i = k - 1; i >= 0; i--)
        {
            double sum = matrix[i, k];
            for (int j = i + 1; j < k; j++)
            {
                sum -= matrix[i, j] * solution[j];
            }

            solution[i] = sum / matrix[i, i];
        }

        return solution;
    }

    /// <summary>Spearman 秩相关：对两序列取秩（并列取平均秩）后求 Pearson 相关；样本不足或无方差时为空。</summary>
    /// <param name="x">序列一。</param>
    /// <param name="y">序列二（与 x 等长）。</param>
    /// <returns>秩相关系数（−1 至 1）；不可计算时为空。</returns>
    private static double? Spearman(double[] x, double[] y)
    {
        if (x.Length != y.Length || x.Length < 10)
        {
            return null;
        }

        double[] rankX = Ranks(x);
        double[] rankY = Ranks(y);
        double meanX = rankX.Average();
        double meanY = rankY.Average();
        double covariance = 0;
        double varianceX = 0;
        double varianceY = 0;
        for (int i = 0; i < x.Length; i++)
        {
            double dx = rankX[i] - meanX;
            double dy = rankY[i] - meanY;
            covariance += dx * dy;
            varianceX += dx * dx;
            varianceY += dy * dy;
        }

        if (varianceX <= 0 || varianceY <= 0)
        {
            return null;
        }

        return covariance / Math.Sqrt(varianceX * varianceY);
    }

    /// <summary>计算秩数组：最小值秩为 1，并列取平均秩。</summary>
    /// <param name="values">数值序列。</param>
    /// <returns>与输入等长的秩数组。</returns>
    private static double[] Ranks(double[] values)
    {
        var order = values
            .Select((value, index) => (Value: value, Index: index))
            .OrderBy(item => item.Value)
            .ToArray();
        var ranks = new double[values.Length];
        int i = 0;
        while (i < order.Length)
        {
            int j = i;
            while (j + 1 < order.Length && order[j + 1].Value == order[i].Value)
            {
                j++;
            }

            double averageRank = (i + j) / 2.0 + 1;
            for (int m = i; m <= j; m++)
            {
                ranks[order[m].Index] = averageRank;
            }

            i = j + 1;
        }

        return ranks;
    }
}
