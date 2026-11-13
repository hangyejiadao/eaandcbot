namespace MacdRsiDivergence.Core
{
    /// <summary>
    /// 背离检测的全部可调参数（核心层配置对象，与平台无关）。
    /// 由指标/机器人把各自的界面参数映射进来，核心层只读不写。
    /// </summary>
    public sealed class DivergenceSettings
    {
        /// <summary>摆动点左侧确认根数（根）。</summary>
        public int LeftBars { get; set; }

        /// <summary>摆动点右侧确认根数（根），同时也是信号滞后根数。</summary>
        public int RightBars { get; set; }

        /// <summary>两个同类摆动点之间的最小间隔（根），小于此间隔不配对判定。</summary>
        public int MinPivotDistance { get; set; }

        /// <summary>true = MACD 与 RSI 必须同时背离（共振）才产生信号；false = 任一背离即产生信号。</summary>
        public bool RequireBoth { get; set; }

        /// <summary>是否同时检测隐藏背离（趋势延续型）。</summary>
        public bool IncludeHidden { get; set; }
    }

    /// <summary>
    /// 一个已确认的背离信号（核心层输出模型）。
    /// 类型码：1 = 仅 MACD 背离，2 = 仅 RSI 背离，3 = 双指标共振；隐藏背离在基础码上加 10。
    /// </summary>
    public struct DivergenceSignal
    {
        /// <summary>true = 底背离（在摆动低点上确认）；false = 顶背离（在摆动高点上确认）。</summary>
        public bool Bullish;

        /// <summary>较新摆动点的 K 线下标（信号位置）。</summary>
        public int NewerIndex;

        /// <summary>较旧摆动点的 K 线下标（连线起点）。</summary>
        public int OlderIndex;

        /// <summary>类型码（含义见类说明）。</summary>
        public int Code;

        /// <summary>基础类型码：隐藏背离去掉 +10 偏移，常规背离即类型码本身。</summary>
        public int BaseCode
        {
            get { return Code > 10 ? Code - 10 : Code; }
        }

        /// <summary>是否为隐藏背离。</summary>
        public bool IsHidden
        {
            get { return Code > 10; }
        }
    }
}
