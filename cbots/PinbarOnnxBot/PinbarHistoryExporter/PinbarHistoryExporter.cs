using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using cAlgo.API;
using PinbarOnnxBot.Core.Data;
using PinbarOnnxBot.Core.Domain;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class PinbarHistoryExporter : Robot
    {
        private readonly List<HistoricalBar> _bars = new List<HistoricalBar>();
        private bool _isRuntimeSupported;

        /// <summary>标识当前分段的名称，只允许字母、数字、短横线和下划线。</summary>
        [Parameter("数据分段名称", DefaultValue = "segment", Group = "导出配置")]
        public string SegmentName { get; set; }

        /// <summary>校验运行范围并初始化无交易历史数据收集器。</summary>
        protected override void OnStart()
        {
            _isRuntimeSupported = StrategyContract.IsSupportedRuntime(SymbolName, TimeFrame.ToString());
            if (!_isRuntimeSupported)
            {
                Print("Unsupported export scope. Expected XAUUSD/GOLD Hour, received {0} {1}.", SymbolName, TimeFrame);
                Stop();
                return;
            }

            if (!HistoricalBarCsvSerializer.IsValidSegmentName(SegmentName))
            {
                Print("Invalid segment name. Only letters, digits, '-' and '_' are allowed.");
                Stop();
                return;
            }

            Print("History exporter started for {0} {1}; segment={2}.", SymbolName, TimeFrame, SegmentName);
        }

        /// <summary>收集回测引擎依次关闭的 H1 K 线，不执行任何交易操作。</summary>
        protected override void OnBarClosed()
        {
            if (!_isRuntimeSupported || Bars.Count == 0)
                return;

            var bar = Bars.LastBar;
            _bars.Add(new HistoricalBar(
                DateTime.SpecifyKind(bar.OpenTime, DateTimeKind.Utc),
                bar.Open,
                bar.High,
                bar.Low,
                bar.Close,
                bar.TickVolume));
        }

        /// <summary>记录平台错误；导出器不调用交易 API。</summary>
        /// <param name="error">cTrader 报告的运行错误。</param>
        protected override void OnError(Error error)
        {
            Print("History exporter error: {0}", error);
        }

        /// <summary>去重排序并将当前分段写入工作区外的固定临时目录。</summary>
        protected override void OnStop()
        {
            if (!_isRuntimeSupported || _bars.Count == 0)
            {
                Print("History exporter stopped without bars.");
                return;
            }

            try
            {
                var normalized = HistoricalBarNormalizer.Normalize(_bars);
                var outputDirectory = Path.Combine(Path.GetTempPath(), "EAHubs", "PinbarOnnx", "Raw");
                Directory.CreateDirectory(outputDirectory);
                var first = normalized.First().OpenTimeUtc;
                var last = normalized.Last().OpenTimeUtc;
                var fileName = HistoricalBarCsvSerializer.BuildFileName(
                    StrategyContract.SymbolName,
                    StrategyContract.TimeFrameName,
                    first,
                    last,
                    SegmentName);
                var outputPath = Path.Combine(outputDirectory, fileName);
                var csv = HistoricalBarCsvSerializer.Serialize(
                    normalized,
                    StrategyContract.SymbolName,
                    SymbolName,
                    StrategyContract.TimeFrameName,
                    "cTrader CLI backtest");
                System.IO.File.WriteAllText(outputPath, csv, new System.Text.UTF8Encoding(false));

                Print("HISTORY_EXPORT_SUCCESS path={0} rows={1} first={2:O} last={3:O}", outputPath, normalized.Count, first, last);
            }
            catch (Exception exception)
            {
                Print("HISTORY_EXPORT_FAILED {0}", exception);
            }
        }

    }
}
