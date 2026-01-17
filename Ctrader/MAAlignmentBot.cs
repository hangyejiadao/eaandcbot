using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;

namespace cAlgo.Robots
{
    [Robot(TimeZone = TimeZones.UTC, AccessRights = AccessRights.None)]
    public class MAAlignmentBot : Robot
    {
        #region 参数设置
        
        [Parameter("=== 均线参数 ===", DefaultValue = "")]
        public string Separator1 { get; set; }
        
        [Parameter("均线类型", DefaultValue = MovingAverageType.Exponential)]
        public MovingAverageType MaType { get; set; }
        
        [Parameter("快速均线周期", DefaultValue = 10, MinValue = 1)]
        public int FastPeriod { get; set; }
        
        [Parameter("中速均线周期", DefaultValue = 20, MinValue = 1)]
        public int MediumPeriod { get; set; }
        
        [Parameter("慢速均线周期", DefaultValue = 50, MinValue = 1)]
        public int SlowPeriod { get; set; }
        
        [Parameter("=== 交易设置 ===", DefaultValue = "")]
        public string Separator2 { get; set; }
        
        [Parameter("手数 (Lots)", DefaultValue = 0.01, MinValue = 0.01)]
        public double LotSize { get; set; }
        
        [Parameter("使用风险百分比", DefaultValue = false)]
        public bool UseRiskPercent { get; set; }
        
        [Parameter("风险百分比 (%)", DefaultValue = 2.0, MinValue = 0.1, MaxValue = 10)]
        public double RiskPercent { get; set; }
        
        [Parameter("止损 (点数, 0=不设置)", DefaultValue = 0, MinValue = 0)]
        public int StopLossPips { get; set; }
        
        [Parameter("止盈 (点数, 0=不设置)", DefaultValue = 0, MinValue = 0)]
        public int TakeProfitPips { get; set; }
        
        [Parameter("使用追踪止损", DefaultValue = false)]
        public bool UseTrailingStop { get; set; }
        
        [Parameter("追踪止损距离 (点数)", DefaultValue = 20, MinValue = 1)]
        public int TrailingStopPips { get; set; }
        
        [Parameter("=== 策略设置 ===", DefaultValue = "")]
        public string Separator3 { get; set; }
        
        [Parameter("排列反转时反手", DefaultValue = true)]
        public bool ReverseOnSignal { get; set; }
        
        [Parameter("魔术编号", DefaultValue = 100001)]
        public int MagicNumber { get; set; }
        
        [Parameter("标签", DefaultValue = "MA_Alignment")]
        public string Label { get; set; }
        
        #endregion
        
        #region 私有变量
        
        // 1小时时间框架的均线
        private MovingAverage _h1MaFast;
        private MovingAverage _h1MaMedium;
        private MovingAverage _h1MaSlow;
        
        // 4小时时间框架的均线
        private MovingAverage _h4MaFast;
        private MovingAverage _h4MaMedium;
        private MovingAverage _h4MaSlow;
        
        // 时间框架数据
        private Bars _h1Bars;
        private Bars _h4Bars;
        
        #endregion
        
        protected override void OnStart()
        {
            Print("═══════════════════════════════════");
            Print("  双时间框架均线排列策略启动");
            Print("═══════════════════════════════════");
            Print($"品种: {SymbolName}");
            Print($"均线类型: {MaType}");
            Print($"均线周期: {FastPeriod} / {MediumPeriod} / {SlowPeriod}");
            Print($"手数: {LotSize}");
            Print($"止损: {StopLossPips} pips, 止盈: {TakeProfitPips} pips");
            Print($"排列反转时反手: {ReverseOnSignal}");
            Print("═══════════════════════════════════");
            
            // 获取1小时和4小时的K线数据
            _h1Bars = MarketData.GetBars(TimeFrame.Hour);
            _h4Bars = MarketData.GetBars(TimeFrame.Hour4);
            
            // 初始化1小时均线
            _h1MaFast = Indicators.MovingAverage(_h1Bars.ClosePrices, FastPeriod, MaType);
            _h1MaMedium = Indicators.MovingAverage(_h1Bars.ClosePrices, MediumPeriod, MaType);
            _h1MaSlow = Indicators.MovingAverage(_h1Bars.ClosePrices, SlowPeriod, MaType);
            
            // 初始化4小时均线
            _h4MaFast = Indicators.MovingAverage(_h4Bars.ClosePrices, FastPeriod, MaType);
            _h4MaMedium = Indicators.MovingAverage(_h4Bars.ClosePrices, MediumPeriod, MaType);
            _h4MaSlow = Indicators.MovingAverage(_h4Bars.ClosePrices, SlowPeriod, MaType);
            
            Print("均线指标初始化完成");
        }
        
        protected override void OnTick()
        {
            // 更新追踪止损
            if (UseTrailingStop)
            {
                UpdateTrailingStop();
            }
        }
        
        protected override void OnBar()
        {
            // 检查均线排列信号
            CheckTradingSignals();
        }
        
        /// <summary>
        /// 检查交易信号
        /// </summary>
        private void CheckTradingSignals()
        {
            // 获取当前均线值
            int h1Index = _h1Bars.Count - 1;
            int h4Index = _h4Bars.Count - 1;
            
            // 1小时均线值
            double h1Fast = _h1MaFast.Result[h1Index];
            double h1Medium = _h1MaMedium.Result[h1Index];
            double h1Slow = _h1MaSlow.Result[h1Index];
            
            // 4小时均线值
            double h4Fast = _h4MaFast.Result[h4Index];
            double h4Medium = _h4MaMedium.Result[h4Index];
            double h4Slow = _h4MaSlow.Result[h4Index];
            
            // 判断1小时排列
            bool h1Bullish = h1Fast > h1Medium && h1Medium > h1Slow;
            bool h1Bearish = h1Fast < h1Medium && h1Medium < h1Slow;
            
            // 判断4小时排列
            bool h4Bullish = h4Fast > h4Medium && h4Medium > h4Slow;
            bool h4Bearish = h4Fast < h4Medium && h4Medium < h4Slow;
            
            // 双时间框架确认
            bool bullishSignal = h1Bullish && h4Bullish;
            bool bearishSignal = h1Bearish && h4Bearish;
            
            // 获取当前持仓
            var positions = Positions.FindAll(Label, SymbolName, MagicNumber);
            bool hasBuyPosition = positions.Any(p => p.TradeType == TradeType.Buy);
            bool hasSellPosition = positions.Any(p => p.TradeType == TradeType.Sell);
            
            // 多头信号处理
            if (bullishSignal)
            {
                if (!hasBuyPosition)
                {
                    Print("检测到多头排列信号 (H1 & H4)");
                    
                    // 如果有空单且启用反手，先平仓
                    if (hasSellPosition && ReverseOnSignal)
                    {
                        CloseAllPositions(TradeType.Sell);
                        Print("平掉所有空单");
                    }
                    
                    // 开多单
                    OpenPosition(TradeType.Buy);
                }
            }
            // 空头信号处理
            else if (bearishSignal)
            {
                if (!hasSellPosition)
                {
                    Print("检测到空头排列信号 (H1 & H4)");
                    
                    // 如果有多单且启用反手，先平仓
                    if (hasBuyPosition && ReverseOnSignal)
                    {
                        CloseAllPositions(TradeType.Buy);
                        Print("平掉所有多单");
                    }
                    
                    // 开空单
                    OpenPosition(TradeType.Sell);
                }
            }
            // 均线排列混乱时的处理
            else
            {
                // 可选：当均线排列不明确时平仓
                // if (ReverseOnSignal && (hasBuyPosition || hasSellPosition))
                // {
                //     CloseAllPositions();
                //     Print("均线排列混乱，平掉所有持仓");
                // }
            }
        }
        
        /// <summary>
        /// 开仓
        /// </summary>
        private void OpenPosition(TradeType tradeType)
        {
            double volume = CalculateVolume();
            double? stopLoss = null;
            double? takeProfit = null;
            
            // 计算止损止盈
            if (StopLossPips > 0)
            {
                stopLoss = StopLossPips;
            }
            
            if (TakeProfitPips > 0)
            {
                takeProfit = TakeProfitPips;
            }
            
            // 执行开仓
            var result = ExecuteMarketOrder(tradeType, SymbolName, volume, Label, stopLoss, takeProfit, MagicNumber);
            
            if (result.IsSuccessful)
            {
                Print($"✓ {tradeType} 订单开立成功");
                Print($"  手数: {volume}");
                Print($"  开仓价: {result.Position.EntryPrice}");
                if (stopLoss.HasValue)
                    Print($"  止损: {result.Position.StopLoss}");
                if (takeProfit.HasValue)
                    Print($"  止盈: {result.Position.TakeProfit}");
            }
            else
            {
                Print($"✗ {tradeType} 订单失败: {result.Error}");
            }
        }
        
        /// <summary>
        /// 计算交易手数
        /// </summary>
        private double CalculateVolume()
        {
            if (UseRiskPercent && StopLossPips > 0)
            {
                // 基于风险百分比计算手数
                double riskAmount = Account.Balance * RiskPercent / 100.0;
                double stopLossInQuoteCurrency = StopLossPips * Symbol.PipValue * Symbol.VolumeInUnitsMin;
                double volume = riskAmount / stopLossInQuoteCurrency;
                
                // 规范化手数
                volume = Symbol.NormalizeVolumeInUnits(volume, RoundingMode.Down);
                
                // 限制在最小和最大手数之间
                volume = Math.Max(Symbol.VolumeInUnitsMin, Math.Min(Symbol.VolumeInUnitsMax, volume));
                
                return volume;
            }
            else
            {
                // 使用固定手数
                return Symbol.QuantityToVolumeInUnits(LotSize);
            }
        }
        
        /// <summary>
        /// 关闭所有指定方向的持仓
        /// </summary>
        private void CloseAllPositions(TradeType? tradeType = null)
        {
            var positions = Positions.FindAll(Label, SymbolName, MagicNumber);
            
            foreach (var position in positions)
            {
                if (tradeType == null || position.TradeType == tradeType)
                {
                    ClosePosition(position);
                }
            }
        }
        
        /// <summary>
        /// 更新追踪止损
        /// </summary>
        private void UpdateTrailingStop()
        {
            var positions = Positions.FindAll(Label, SymbolName, MagicNumber);
            
            foreach (var position in positions)
            {
                double distance = TrailingStopPips * Symbol.PipSize;
                
                if (position.TradeType == TradeType.Buy)
                {
                    double newStopLoss = Symbol.Bid - distance;
                    
                    if (position.StopLoss == null || newStopLoss > position.StopLoss)
                    {
                        ModifyPosition(position, newStopLoss, position.TakeProfit);
                    }
                }
                else // Sell
                {
                    double newStopLoss = Symbol.Ask + distance;
                    
                    if (position.StopLoss == null || newStopLoss < position.StopLoss)
                    {
                        ModifyPosition(position, newStopLoss, position.TakeProfit);
                    }
                }
            }
        }
        
        protected override void OnStop()
        {
            Print("═══════════════════════════════════");
            Print("  双时间框架均线排列策略已停止");
            Print("═══════════════════════════════════");
        }
    }
}
