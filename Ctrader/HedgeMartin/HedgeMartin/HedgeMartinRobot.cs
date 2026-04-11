namespace HedgeMartin
{
    using cAlgo.API;
    using cAlgo.API.Internals;
    using System.Linq;

    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.FullAccess)]
    public class HedgeMartinRobot : Robot
    {


        [Parameter("Stop Loss (pips)", Group = "Risk", DefaultValue = 30)]
        public double StopLossPips { get; set; }

        [Parameter("Take Profit (pips)", Group = "Risk", DefaultValue = 300)]
        public double TakeProfitPips { get; set; }


        #region 参数设置

        [Parameter("快线周期", DefaultValue = 10, Group = "均线设置", MinValue = 1)]
        public int FastPeriod { get; set; }

        [Parameter("中线周期", DefaultValue = 20, Group = "均线设置", MinValue = 1)]
        public int MediumPeriod { get; set; }

        [Parameter("慢线周期", DefaultValue = 50, Group = "均线设置", MinValue = 1)]
        public int SlowPeriod { get; set; }

        [Parameter("均线类型", DefaultValue = MovingAverageType.Simple, Group = "均线设置")]
        public MovingAverageType MAType { get; set; }

        [Parameter("检查均线斜率", DefaultValue = false, Group = "策略选项")]
        public bool CheckSlope { get; set; }

        [Parameter("斜率检查周期数", DefaultValue = 3, Group = "策略选项", MinValue = 2)]
        public int SlopePeriods { get; set; }

        [Parameter("反向信号时平仓", DefaultValue = true, Group = "策略选项")]
        public bool CloseOnReverse { get; set; }

        [Parameter("手数", DefaultValue = 0.01, Group = "风险管理", MinValue = 0.01)]
        public double LotSize { get; set; }



        [Parameter("订单标签", DefaultValue = "HedgeMartin", Group = "其他")]
        public string Label { get; set; }



        [Parameter("订单标签", DefaultValue = "HedgeMartin", Group = "其他")]
        public double TargetProfitPips { get; set; } = 300;


        [Parameter("LongCycle", DefaultValue = "12", Group = "MACD")]

        public int ShortCycle { get; set; }

        [Parameter("LongCycle", DefaultValue = "26", Group = "MACD")]

        public int LongCycle { get; set; } = 26;


        [Parameter("LongCycle", DefaultValue = "9", Group = "MACD")]
        public int SignalPeriods { get; set; }

 


        MacdStrategy macdStrategy;

        #endregion

        MAAlignmentStrategy mAAlignmentStrategy;

        ClosePositonStrategy closePositonStrategy;

        protected override void OnStart()
        {

            var result = System.Diagnostics.Debugger.Launch();
            mAAlignmentStrategy = new MAAlignmentStrategy();
            closePositonStrategy = new ClosePositonStrategy();

            closePositonStrategy.SetInput(new ClosePositionInputParameter
            {
                Label = Label,
                TargetProfitPips = TargetProfitPips
            });

            mAAlignmentStrategy.SetInput(new MaInputParameter
            {
                FastPeriod = FastPeriod,
                MediumPeriod = MediumPeriod,
                SlowPeriod = SlowPeriod,
                MAType = MAType,
                CheckSlope = CheckSlope,
                SlopePeriods = SlopePeriods,
                CloseOnReverse = CloseOnReverse,
                LotSize = LotSize,
                Label = Label
            });
            mAAlignmentStrategy.OnStart(this);
            if (result is false)
            {
                Print("Debugger launch failed");
            }

            macdStrategy = new MacdStrategy();
            macdStrategy.SetInput(new MacdInputParameter
            {
                ShortCycle = ShortCycle,
                LongCycle = LongCycle,
                SignalPeriods = SignalPeriods,
                CloseOnReverse = CloseOnReverse,
                LotSize = LotSize,
                TakeProfitPips = TakeProfitPips,
                StopLossPips = StopLossPips,
                Label = Label
            });
            macdStrategy.OnStart(this);
        }



        protected override void OnBarClosed()
        {

            macdStrategy.Execute(this);
            closePositonStrategy.Execute(this);
        }



    }
}
