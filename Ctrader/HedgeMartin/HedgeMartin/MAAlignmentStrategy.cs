using System;
using System.Linq;
using cAlgo.API;
using cAlgo.API.Indicators;
using cAlgo.API.Internals;

namespace HedgeMartin
{

    public class MAAlignmentStrategy
    {
 
       

        private MaInputParameter _maInputParameter { get; set; }



        public void SetInput(MaInputParameter input)
        {
            _maInputParameter = input;
        }






        #region 私有变量

        private cAlgo.API.Indicators.MovingAverage _maFast;
        private cAlgo.API.Indicators.MovingAverage _maMedium;
        private cAlgo.API.Indicators.MovingAverage _maSlow;

        private bool _lastBullish = false;
        private bool _lastBearish = false;

        #endregion

        #region 生命周期事件

        public virtual void OnStart(Robot _robot)
        {
            // 初始化均线指标
            _maFast = _robot.Indicators.MovingAverage(_robot.Bars.ClosePrices, _maInputParameter.FastPeriod, _maInputParameter.MAType);
            _maMedium = _robot.Indicators.MovingAverage(_robot.Bars.ClosePrices, _maInputParameter.MediumPeriod, _maInputParameter.MAType);
            _maSlow = _robot.Indicators.MovingAverage(_robot.Bars.ClosePrices, _maInputParameter.SlowPeriod, _maInputParameter.MAType);

            // 验证参数
            if (_maInputParameter.FastPeriod >= _maInputParameter.MediumPeriod || _maInputParameter.MediumPeriod >= _maInputParameter.SlowPeriod)
            {
                _robot.Print("错误: 均线周期必须满足 快线 < 中线 < 慢线");
                _robot.Stop();
                return;
            }

            _robot.Print("均线排列策略已启动");
            _robot.Print($"均线周期: {_maInputParameter.FastPeriod}/{_maInputParameter.MediumPeriod}/{_maInputParameter.SlowPeriod}");
            _robot.Print($"均线类型: {_maInputParameter.MAType}");
            _robot.Print($"检查斜率: {_maInputParameter.CheckSlope}");
        }

        public virtual void Execute(Robot _robot)
        {
            // 等待足够的K线数据
            if (_robot.Bars.Count < _maInputParameter.SlowPeriod + _maInputParameter.SlopePeriods)
                return;

            // 检测信号
            bool isBullish = IsBullishAlignment(_robot);
            bool isBearish = IsBearishAlignment(_robot);

            // 获取当前持仓
            var positions = _robot.Positions.FindAll(_maInputParameter.Label, _robot.SymbolName);
            bool hasLongPosition = positions.Any(p => p.TradeType == TradeType.Buy);
            bool hasShortPosition = positions.Any(p => p.TradeType == TradeType.Sell);

            // 多头排列信号
            if (isBullish && !_lastBullish)
            {
                _robot.Print($"检测到多头排列 @ {_robot.Bars.LastBar.OpenTime}");

                if (!hasLongPosition)
                {
                    // 如果有空单且设置了反向平仓，先平仓
                    if (hasShortPosition && _maInputParameter.CloseOnReverse)
                    {
                        ClosePositions(TradeType.Sell, _robot);
                        _robot.Print("平掉空单");
                    }

                    // 开多单
                    if (!hasShortPosition || _maInputParameter.CloseOnReverse)
                    {
                        OpenPosition(TradeType.Buy, _robot);
                    }
                }
            }

            // 空头排列信号
            if (isBearish && !_lastBearish)
            {
                _robot.Print($"检测到空头排列 @ {_robot.Bars.LastBar.OpenTime}");

                if (!hasShortPosition)
                {
                    // 如果有多单且设置了反向平仓，先平仓
                    if (hasLongPosition && _maInputParameter.CloseOnReverse)
                    {
                        ClosePositions(TradeType.Buy, _robot);
                        _robot.Print("平掉多单");
                    }

                    // 开空单
                    if (!hasLongPosition || _maInputParameter.CloseOnReverse)
                    {
                        OpenPosition(TradeType.Sell, _robot);
                    }
                }
            }

            // 更新状态
            _lastBullish = isBullish;
            _lastBearish = isBearish;
        }

        protected virtual void OnStop(Robot _robot)
        {
            _robot.Print("均线排列策略已停止");
        }

        #endregion

        #region 信号检测方法

        /// <summary>
        /// 检测是否为多头排列
        /// </summary>
        private bool IsBullishAlignment(Robot _robot)
        {
            int index = _robot.Bars.Count - 1; // 最新完成的K线

            // 获取均线值
            double maFast = _maFast.Result[index];
            double maMedium = _maMedium.Result[index];
            double maSlow = _maSlow.Result[index];
            double price = _robot.Bars.ClosePrices[index];

            // 检查基本排列: 快线 > 中线 > 慢线
            bool alignment = maFast > maMedium && maMedium > maSlow;

            // 检查价格在快线上方
            bool priceAbove = price > maFast;

            // 可选：检查均线斜率向上
            bool slopeUp = true;
            if (_maInputParameter.CheckSlope)
            {
                slopeUp = GetMASlope(_maFast, index) > 0 &&
                          GetMASlope(_maMedium, index) > 0 &&
                          GetMASlope(_maSlow, index) > 0;
            }

            return alignment && priceAbove && slopeUp;
        }

        /// <summary>
        /// 检测是否为空头排列
        /// </summary>
        private bool IsBearishAlignment(Robot _robot)
        {
            int index = _robot.Bars.Count - 1; // 最新完成的K线

            // 获取均线值
            double maFast = _maFast.Result[index];
            double maMedium = _maMedium.Result[index];
            double maSlow = _maSlow.Result[index];
            double price = _robot.Bars.ClosePrices[index];

            // 检查基本排列: 快线 < 中线 < 慢线
            bool alignment = maFast < maMedium && maMedium < maSlow;

            // 检查价格在快线下方
            bool priceBelow = price < maFast;

            // 可选：检查均线斜率向下
            bool slopeDown = true;
            if (_maInputParameter.CheckSlope)
            {
                slopeDown = GetMASlope(_maFast, index) < 0 &&
                            GetMASlope(_maMedium, index) < 0 &&
                            GetMASlope(_maSlow, index) < 0;
            }

            return alignment && priceBelow && slopeDown;
        }

        /// <summary>
        /// 计算均线斜率
        /// </summary>
        private double GetMASlope(cAlgo.API.Indicators.MovingAverage ma, int index)
        {
            if (index < _maInputParameter.SlopePeriods)
                return 0;

            double currentValue = ma.Result[index];
            double previousValue = ma.Result[index - _maInputParameter.SlopePeriods];

            return currentValue - previousValue;
        }

        #endregion

        #region 交易执行方法

        /// <summary>
        /// 开仓
        /// </summary>
        private void OpenPosition(TradeType tradeType, Robot _robot)
        {
            double volumeInUnits = _robot.Symbol.QuantityToVolumeInUnits(_maInputParameter.LotSize);

            double? stopLoss = null;
            double? takeProfit = null;

            if (_maInputParameter.StopLossPips > 0)
                stopLoss = _maInputParameter.StopLossPips;

            if (_maInputParameter.TakeProfitPips > 0)
                takeProfit = _maInputParameter.TakeProfitPips;

            var result = _robot.ExecuteMarketOrder(tradeType, _robot.SymbolName, volumeInUnits, _maInputParameter.Label, stopLoss, takeProfit);

            if (result.IsSuccessful)
            {
                _robot.Print($"开仓成功: {tradeType} {_maInputParameter.LotSize} 手 @ {result.Position.EntryPrice}");
            }
            else
            {
                _robot.Print($"开仓失败: {result.Error}");
            }
        }

        /// <summary>
        /// 平掉指定方向的所有仓位
        /// </summary>
        private void ClosePositions(TradeType tradeType, Robot _robot)
        {
            var positions = _robot.Positions.FindAll(_maInputParameter.Label, _robot.SymbolName, tradeType);

            foreach (var position in positions)
            {
                var result = _robot.ClosePosition(position);

                if (result.IsSuccessful)
                {
                    _robot.Print($"平仓成功: {position.TradeType} {position.VolumeInUnits} @ {position.EntryPrice}");
                }
                else
                {
                    _robot.Print($"平仓失败: {result.Error}");
                }
            }
        }

        #endregion
    }
}
