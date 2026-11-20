using System;

namespace PinbarOnnxBot.Core.Domain
{
    /// <summary>保存 v0.1 冻结研究范围中跨项目共享的运行契约。</summary>
    public static class StrategyContract
    {
        /// <summary>策略订单与仓位使用的唯一标签。</summary>
        public const string Label = "EAHubs.PinbarOnnx.XAUUSD.H1.v1";

        /// <summary>首版唯一允许的 cTrader 品种名称。</summary>
        public const string SymbolName = "XAUUSD";

        /// <summary>当前模拟账户中 Gold vs US Dollar 使用的经纪商符号别名。</summary>
        public const string BrokerSymbolName = "GOLD";

        /// <summary>首版唯一允许的周期规范名称。</summary>
        public const string TimeFrameName = "Hour";

        /// <summary>单笔交易允许承担的账户权益风险百分比。</summary>
        public const double RiskPerTradePercent = 0.25;

        /// <summary>允许开仓的最大实时点差，单位为 pip。</summary>
        public const double MaxSpreadPips = 35.0;

        /// <summary>允许存在的最大策略仓位数量。</summary>
        public const int MaxStrategyPositions = 1;

        /// <summary>判断给定品种和周期是否符合冻结运行范围。</summary>
        /// <param name="symbolName">cTrader 当前图表品种名称。</param>
        /// <param name="timeFrameName">cTrader 当前图表周期规范名称。</param>
        /// <returns>品种与周期都符合冻结值时返回 true。</returns>
        public static bool IsSupportedRuntime(string symbolName, string timeFrameName)
        {
            var isSupportedSymbol = string.Equals(symbolName, SymbolName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(symbolName, BrokerSymbolName, StringComparison.OrdinalIgnoreCase);

            return isSupportedSymbol
                && string.Equals(timeFrameName, TimeFrameName, StringComparison.OrdinalIgnoreCase);
        }
    }
}
