using System;
using cAlgo.API;

namespace BreakoutOnnxBot
{
    /// <summary>
    /// 风控辅助：点差检查、交易时段判断、手数合法化与风险百分比手数反推。
    /// 所有约束与设计文档 §11（风控体系）/ §12（参数表）一致。
    /// 注意：cTrader.Automate 1.0.x 的编译期 API 中公开类型为 SymbolInfo，
    /// 点差用实时 Ask/Bid 换算（历史 K 线接口不提供点差）。
    /// </summary>
    public static class RiskManager
    {
        /// <summary>
        /// 判断当前点差是否在允许范围内（超限放弃订单，防止滑点扩大）。
        /// </summary>
        /// <param name="ask">实时卖价。</param>
        /// <param name="bid">实时买价。</param>
        /// <param name="pipSize">品种 pip 大小。</param>
        /// <param name="maxSpreadPips">最大允许点差（pips）。</param>
        /// <returns>点差未超限返回 true。</returns>
        public static bool IsSpreadWithinLimit(double ask, double bid, double pipSize, double maxSpreadPips)
        {
            if (pipSize <= 0)
            {
                return false; // pip 大小无效时保守放弃，不允许绕过点差风控
            }

            return (ask - bid) / pipSize <= maxSpreadPips;
        }

        /// <summary>
        /// 按单笔风险金额与止损距离反推手数（units）。
        /// </summary>
        /// <param name="riskAmount">单笔允许亏损金额（账户货币）。</param>
        /// <param name="slPips">止损距离（pips）。</param>
        /// <param name="pipValuePerUnit">每单位手数每 pip 的价值。</param>
        /// <returns>手数（units）；止损距离或 pip 价值非法时返回 0。</returns>
        public static double ComputeRiskVolume(double riskAmount, double slPips, double pipValuePerUnit)
        {
            if (slPips <= 0 || pipValuePerUnit <= 0)
            {
                return 0;
            }

            return riskAmount / (slPips * pipValuePerUnit);
        }

        /// <summary>
        /// 手数合法化：按品种步长向下取整并夹到最小/最大交易量区间。
        /// </summary>
        /// <param name="symbol">品种信息（Symbols.GetSymbolInfo 获取）。</param>
        /// <param name="volume">原始手数（units）。</param>
        /// <returns>合法化后的手数（units）。</returns>
        public static double NormalizeVolume(SymbolInfo symbol, double volume)
        {
            double v = symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
            if (v < symbol.VolumeInUnitsMin)
            {
                v = symbol.VolumeInUnitsMin;
            }

            if (v > symbol.VolumeInUnitsMax)
            {
                v = symbol.VolumeInUnitsMax;
            }

            return v;
        }

        /// <summary>
        /// 判断服务器小时是否在交易时段内（支持跨零点时段，如 22~6）。
        /// </summary>
        /// <param name="hour">服务器当前小时（0-23）。</param>
        /// <param name="startHour">时段开始小时（含）。</param>
        /// <param name="endHour">时段结束小时（不含）。</param>
        /// <returns>在时段内返回 true。</returns>
        public static bool IsWithinSession(int hour, int startHour, int endHour)
        {
            if (startHour < endHour)
            {
                return hour >= startHour && hour < endHour;
            }

            // 跨零点：如 22 点开始、次日 6 点结束
            return hour >= startHour || hour < endHour;
        }
    }
}
