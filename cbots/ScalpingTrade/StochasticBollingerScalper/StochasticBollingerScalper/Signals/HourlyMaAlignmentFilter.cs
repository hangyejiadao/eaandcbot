using System;
using cAlgo.API;
using cAlgo.API.Indicators;

namespace cAlgo.Robots.StochasticBollinger
{
    /// <summary>1 小时均线排列方向。</summary>
    internal enum HourlyMaAlignment
    {
        /// <summary>快中慢未严格排序或存在等值。</summary>
        None,
        /// <summary>多头排列：快线 &gt; 中线 &gt; 慢线。</summary>
        Bullish,
        /// <summary>空头排列：快线 &lt; 中线 &lt; 慢线。</summary>
        Bearish
    }

    /// <summary>基于 1 小时均线排列过滤交易方向的过滤器。</summary>
    internal sealed class HourlyMaAlignmentFilter
    {
        private readonly Bars _hourlyBars;
        private readonly MovingAverage _fastMa;
        private readonly MovingAverage _midMa;
        private readonly MovingAverage _slowMa;
        private readonly double _minGap;
        private readonly string _symbolName;

        /// <summary>创建 1H 均线排列过滤器。</summary>
        /// <param name="hourlyBars">1 小时 Bars。</param>
        /// <param name="fastMa">快线均线指标。</param>
        /// <param name="midMa">中线均线指标。</param>
        /// <param name="slowMa">慢线均线指标。</param>
        /// <param name="minGap">最小排列间距（已换算为品种绝对价格单位）。</param>
        /// <param name="symbolName">品种名称，仅用于日志。</param>
        public HourlyMaAlignmentFilter(
            Bars hourlyBars,
            MovingAverage fastMa,
            MovingAverage midMa,
            MovingAverage slowMa,
            double minGap,
            string symbolName)
        {
            _hourlyBars = hourlyBars ?? throw new ArgumentNullException(nameof(hourlyBars));
            _fastMa = fastMa ?? throw new ArgumentNullException(nameof(fastMa));
            _midMa = midMa ?? throw new ArgumentNullException(nameof(midMa));
            _slowMa = slowMa ?? throw new ArgumentNullException(nameof(slowMa));
            _minGap = minGap;
            _symbolName = symbolName ?? string.Empty;
        }

        /// <summary>判断 1H 历史数据是否达到过滤器所需的最低预热数量。</summary>
        /// <param name="slowPeriod">慢线周期，用于计算最低预热 K 线数量。</param>
        /// <returns>数据达到预热要求时返回 true。</returns>
        public bool HasWarmupData(int slowPeriod)
        {
            return _hourlyBars.Count >= slowPeriod + 2;
        }

        /// <summary>获取最新已收盘 1H K 线索引。</summary>
        /// <returns>最新已收盘 1H K 线索引。</returns>
        public int LastClosedBarIndex()
        {
            return _hourlyBars.Count - 2;
        }

        /// <summary>从最新已收盘 1H 均线值判断当前排列状态。</summary>
        /// <returns>多头、空头或无排列。</returns>
        public HourlyMaAlignment GetAlignment()
        {
            if (_hourlyBars.Count < 2)
                return HourlyMaAlignment.None;

            var idx = LastClosedBarIndex();
            if (idx < 0)
                return HourlyMaAlignment.None;

            var fast = _fastMa.Result[idx];
            var mid = _midMa.Result[idx];
            var slow = _slowMa.Result[idx];

            if (!SignalLogic.IsFinite(fast) || !SignalLogic.IsFinite(mid) || !SignalLogic.IsFinite(slow))
                return HourlyMaAlignment.None;

            if (_minGap > 0)
            {
                var gapFM = Math.Abs(fast - mid);
                var gapMS = Math.Abs(mid - slow);
                if (gapFM < _minGap || gapMS < _minGap)
                    return HourlyMaAlignment.None;
            }

            if (fast > mid && mid > slow)
                return HourlyMaAlignment.Bullish;
            if (fast < mid && mid < slow)
                return HourlyMaAlignment.Bearish;
            return HourlyMaAlignment.None;
        }

        /// <summary>判断 1H 均线排列是否允许指定方向的信号。</summary>
        /// <param name="direction">待检查的信号方向。</param>
        /// <returns>排列允许该方向时返回 true。</returns>
        public bool IsDirectionAllowed(SignalDirection direction)
        {
            var alignment = GetAlignment();
            if (alignment == HourlyMaAlignment.None)
                return false;
            if (direction == SignalDirection.Long && alignment == HourlyMaAlignment.Bullish)
                return true;
            if (direction == SignalDirection.Short && alignment == HourlyMaAlignment.Bearish)
                return true;
            return false;
        }
    }
}
