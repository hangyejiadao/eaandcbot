using cAlgo.API;
using PinbarOnnxBot.Core.Domain;
using PinbarOnnxBot.Onnx;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class PinbarOnnxBot : Robot
    {
        /// <summary>单笔交易允许承担的账户权益风险百分比。</summary>
        [Parameter("单笔风险百分比", DefaultValue = StrategyContract.RiskPerTradePercent, MinValue = 0.01, MaxValue = StrategyContract.RiskPerTradePercent, Group = "风险控制")]
        public double RiskPerTradePercent { get; set; }

        /// <summary>允许处理新信号的最大实时点差，单位为 pip。</summary>
        [Parameter("最大点差(pip)", DefaultValue = StrategyContract.MaxSpreadPips, MinValue = 0.1, MaxValue = StrategyContract.MaxSpreadPips, Group = "风险控制")]
        public double MaxSpreadPips { get; set; }

        /// <summary>初始化无交易骨架并校验冻结的品种和周期范围。</summary>
        protected override void OnStart()
        {
            if (!StrategyContract.IsSupportedRuntime(SymbolName, TimeFrame.ToString()))
            {
                Print("Unsupported runtime scope. Expected {0} {1}, received {2} {3}.",
                    StrategyContract.SymbolName,
                    StrategyContract.TimeFrameName,
                    SymbolName,
                    TimeFrame);
                Stop();
                return;
            }

            try
            {
                var score = OnnxCompatibilityProbe.Run();
                if (System.Math.Abs(score - 3.6f) > 0.00001f)
                {
                    Print("ONNX compatibility probe returned {0}; expected 3.6. cBot stopped.", score);
                    Stop();
                    return;
                }

                Print("ONNX compatibility probe passed. Runtime={0}; Architecture={1}; Score={2}.",
                    typeof(Microsoft.ML.OnnxRuntime.InferenceSession).Assembly.GetName().Version,
                    System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture,
                    score);
            }
            catch (System.Exception exception)
            {
                Print("ONNX compatibility probe failed: {0}", exception);
            }

            Stop();
        }

        /// <summary>保留已收盘 K 线信号入口；T1.1 不生成信号或订单。</summary>
        protected override void OnBarClosed()
        {
        }

        /// <summary>记录 cTrader 返回的交易错误；骨架任务不会主动发起交易。</summary>
        /// <param name="error">平台报告的交易错误。</param>
        protected override void OnError(Error error)
        {
            Print("Trade error: {0}", error);
        }

        /// <summary>记录骨架停止事件，供后续资源释放任务扩展。</summary>
        protected override void OnStop()
        {
            Print("{0} skeleton stopped.", StrategyContract.Label);
        }
    }
}
