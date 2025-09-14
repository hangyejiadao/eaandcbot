using cAlgo.API;

using Common.Entities;

namespace SuperTrade.StrategyEntities
{
    public static class StrategyImp
    {
        public static void ExecuteMacdCross(  Robot robot, Strategy strage, out bool result)
        {
            var macdCross = strage.MacdCrossEntities.Where(x => x.IsActive);
            result = true;
            //robot.MarketData.GetBars(TimeFrame.);
            foreach (var item in macdCross)
            {
                //DataSeries source, int periods, MovingAverageType maType

                //robot.Indicators.MovingAverage(DataSeries d, 15, MovingAverageType.Simple);
            }
        }
        public static void ExecuteMaCross(  Robot robot, Strategy strage, out bool result)
        {


            var macdCross = strage.MaCrossEntity.Where(x => x.IsActive);
            result = true;
            foreach (var item in macdCross)
            {
                var bars = robot.MarketData.GetBars(item.Time);
                //获取K线数据
                //开始计算均线的值
                //DataSeries source, int periods, MovingAverageType maType

                  //robot.Indicators.mac(DataSeries d, 15, MovingAverageType.Simple);
               
            }
        }
    }
}
