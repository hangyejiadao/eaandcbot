using System;
using System.Collections.Generic;
using System.Linq;

namespace PinbarOnnxBot.Core.Data
{
    /// <summary>将分段历史行情按 UTC 时间去重并升序规范化。</summary>
    public static class HistoricalBarNormalizer
    {
        /// <summary>合并分段行情，对重复时间保留最后出现的记录并按时间升序返回。</summary>
        /// <param name="bars">一个或多个分段产生的历史行情。</param>
        /// <returns>开盘时间唯一且严格升序的历史行情。</returns>
        public static IReadOnlyList<HistoricalBar> Normalize(IEnumerable<HistoricalBar> bars)
        {
            if (bars == null)
                throw new ArgumentNullException(nameof(bars));

            var byOpenTime = new Dictionary<DateTime, HistoricalBar>();
            foreach (var bar in bars)
            {
                if (bar == null)
                    throw new ArgumentException("Historical bar collection contains null.", nameof(bars));

                byOpenTime[bar.OpenTimeUtc] = bar;
            }

            return byOpenTime.Values.OrderBy(bar => bar.OpenTimeUtc).ToArray();
        }
    }
}
