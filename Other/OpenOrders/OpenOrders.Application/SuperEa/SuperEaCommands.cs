using System.Globalization;
using System.Text.Json;

namespace OpenOrders.Application.SuperEa;

/// <summary>SuperEa 手动命令与画线获取的请求构造：把页面提交的命令名白名单映射为 EA 侧 ApiHelper 的路由文本，与 WinForm 经 InteractionHelper 发送的文本逐字一致；不在白名单内的命令一律拒绝，避免页面向 EA 通道发送任意文本。</summary>
public static class SuperEaCommands
{
    /// <summary>无参数命令名到 EA 路由的映射：买入、卖出与三类全部平仓，与 StringConsts 中同名方法的返回值一致。</summary>
    private static readonly IReadOnlyDictionary<string, string> PlainRoutes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["buy"] = "/api/Buy",
            ["sell"] = "/api/Sell",
            ["closeAllBuy"] = "/api/CloseAllBuyOrder",
            ["closeAllSell"] = "/api/CloseAllSellOrder",
            ["closeAll"] = "/api/CloseAllOrder"
        };

    /// <summary>带数值参数命令名到 EA 路由的映射：挂单买入、挂单卖出与统一止盈，参数以问号拼接在路由之后，与 WinForm 的拼接方式一致。</summary>
    private static readonly IReadOnlyDictionary<string, string> NumericRoutes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["guaBuy"] = "/api/GuaBuy",
            ["guaSell"] = "/api/GuaSell",
            ["setAllTp"] = "/api/SetAllTp"
        };

    /// <summary>画线获取名到 EA 路由的映射：八个方向与线型组合，与 StringConsts 中画线方法的返回值一致（上破多单的路由为 /api/UpBreak）。</summary>
    private static readonly IReadOnlyDictionary<string, string> LineRoutes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["upBreak"] = "/api/UpBreak",
            ["downBreakSell"] = "/api/DownBreakSell",
            ["upVirtualBreakSell"] = "/api/UpVirtualBreakSell",
            ["downVirtualBreakBuy"] = "/api/DownVirtualBreakBuy",
            ["upRealTrendBuy"] = "/api/UpRealBeakTrendLineBuy",
            ["downRealTrendSell"] = "/api/DownRealBreakTrendLineSell",
            ["upVirtualTrendSell"] = "/api/UpVirtualBreakTrendLineSell",
            ["downVirtualTrendBuy"] = "/api/DownVirtualBreakTrendLineBuy"
        };

    /// <summary>把页面命令名与参数构造为发送给 EA 的完整请求文本：无参数命令直接使用路由；挂单与统一止盈命令要求参数为合法数值，并以不变区域性格式拼接，避免小数点随服务器区域设置变化。</summary>
    /// <param name="command">页面提交的命令名（白名单内取值，不区分大小写）。</param>
    /// <param name="argument">数值参数文本；仅挂单与统一止盈命令使用。</param>
    /// <param name="request">构造出的请求文本；失败时为空字符串。</param>
    /// <param name="error">失败原因（中文）；成功时为空字符串。</param>
    /// <returns>命令在白名单内且参数合法时为 true。</returns>
    public static bool TryBuildCommandRequest(
        string? command,
        string? argument,
        out string request,
        out string error)
    {
        request = "";
        error = "";
        string key = (command ?? "").Trim();
        if (PlainRoutes.TryGetValue(key, out string? plainRoute))
        {
            request = plainRoute;
            return true;
        }

        if (NumericRoutes.TryGetValue(key, out string? numericRoute))
        {
            string text = (argument ?? "").Trim();
            if (text.Length == 0)
            {
                error = "该命令需要填写数值参数。";
                return false;
            }

            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                && !double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out value))
            {
                error = "数值参数格式不正确。";
                return false;
            }

            if (!double.IsFinite(value))
            {
                error = "数值参数必须是有限数值。";
                return false;
            }

            request = numericRoute + "?" + value.ToString(CultureInfo.InvariantCulture);
            return true;
        }

        error = "不支持的命令。";
        return false;
    }

    /// <summary>把画线获取名与策略编号构造为发送给 EA 的请求文本：路由加问号加与 WinForm 的 LineDto 同形的 JSON（仅 StrategyId 字段，值为编号的文本形式），EA 据此读取图表上已画好的线并把线值作为应答返回。</summary>
    /// <param name="line">页面提交的画线获取名（白名单内取值，不区分大小写）。</param>
    /// <param name="strategyId">策略编号；必须为正数。</param>
    /// <param name="request">构造出的请求文本；失败时为空字符串。</param>
    /// <param name="error">失败原因（中文）；成功时为空字符串。</param>
    /// <returns>获取名在白名单内且策略编号合法时为 true。</returns>
    public static bool TryBuildLineRequest(
        string? line,
        long strategyId,
        out string request,
        out string error)
    {
        request = "";
        error = "";
        if (strategyId <= 0)
        {
            error = "策略编号不合法。";
            return false;
        }

        string key = (line ?? "").Trim();
        if (!LineRoutes.TryGetValue(key, out string? route))
        {
            error = "不支持的画线获取类型。";
            return false;
        }

        string json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["StrategyId"] = strategyId.ToString(CultureInfo.InvariantCulture)
        });
        request = route + "?" + json;
        return true;
    }

    /// <summary>批量设置止盈止损的 EA 路由：请求文本为该路由加问号加 JSON 参数（品种、方向与可选的止损价、止盈价），EA 侧 ApiHelper 据此把该品种该方向的全部持仓逐笔改为同一组止盈止损。</summary>
    public const string BatchTpSlRoute = "/api/SetBatchTpSl";

    /// <summary>把批量设置止盈止损的页面参数构造为发送给 EA 的请求文本：品种只允许字母、数字与 . _ - + 字符，方向只允许 buy 或 sell，止损价与止盈价至少填写一个且填写时必须为大于 0 的有限数值（绝对价格）；未填写的一项不出现在 JSON 中，EA 对该项保持持仓原值不改。</summary>
    /// <param name="symbol">交易品种（例如 XAUUSD）。</param>
    /// <param name="direction">持仓方向：buy 为多单，sell 为空单，不区分大小写。</param>
    /// <param name="stopLossPrice">统一止损价（绝对价格）；为 null 时不修改止损。</param>
    /// <param name="takeProfitPrice">统一止盈价（绝对价格）；为 null 时不修改止盈。</param>
    /// <param name="request">构造出的请求文本；失败时为空字符串。</param>
    /// <param name="error">失败原因（中文）；成功时为空字符串。</param>
    /// <returns>参数全部合法时为 true。</returns>
    public static bool TryBuildBatchTpSlRequest(
        string? symbol,
        string? direction,
        double? stopLossPrice,
        double? takeProfitPrice,
        out string request,
        out string error)
    {
        request = "";
        error = "";
        string normalizedSymbol = (symbol ?? "").Trim();
        if (normalizedSymbol.Length == 0)
        {
            error = "请填写交易品种。";
            return false;
        }

        if (normalizedSymbol.Length > 64)
        {
            error = "交易品种不能超过 64 个字符。";
            return false;
        }

        foreach (char character in normalizedSymbol)
        {
            bool allowed = char.IsLetterOrDigit(character)
                || character == '.'
                || character == '_'
                || character == '-'
                || character == '+';
            if (!allowed)
            {
                error = "交易品种包含不允许的字符。";
                return false;
            }
        }

        string normalizedDirection = (direction ?? "").Trim().ToLowerInvariant();
        if (normalizedDirection != "buy" && normalizedDirection != "sell")
        {
            error = "方向只能是多单（buy）或空单（sell）。";
            return false;
        }

        if (stopLossPrice == null && takeProfitPrice == null)
        {
            error = "止损价与止盈价至少填写一个。";
            return false;
        }

        if (!IsValidBatchPrice(stopLossPrice) || !IsValidBatchPrice(takeProfitPrice))
        {
            error = "止损价与止盈价必须是大于 0 的有限数值。";
            return false;
        }

        var payload = new Dictionary<string, object>
        {
            ["Symbol"] = normalizedSymbol,
            ["Direction"] = normalizedDirection
        };
        if (stopLossPrice != null)
        {
            payload["StopLossPrice"] = stopLossPrice.Value;
        }

        if (takeProfitPrice != null)
        {
            payload["TakeProfitPrice"] = takeProfitPrice.Value;
        }

        request = BatchTpSlRoute + "?" + JsonSerializer.Serialize(payload);
        return true;
    }

    /// <summary>校验批量设置中的单个价格：未填写（null）视为合法（表示不修改该项），填写时必须是大于 0 的有限数值。</summary>
    /// <param name="price">待校验的价格；null 表示不修改该项。</param>
    /// <returns>未填写或为大于 0 的有限数值时为 true。</returns>
    private static bool IsValidBatchPrice(double? price)
    {
        if (price == null)
        {
            return true;
        }

        return double.IsFinite(price.Value) && price.Value > 0;
    }
}
