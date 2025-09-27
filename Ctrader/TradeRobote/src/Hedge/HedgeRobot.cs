


using cAlgo.API;
using cAlgo.API.Indicators;

[Robot]
public class HedgeRobot : Robot
{

    #region 参数
    #region 四小时
    [Parameter("H4_Long_Period", DefaultValue = 20)]
    public int H4_Long_Period = 20;
    [Parameter("H4_Short_Period", DefaultValue = 10)]
    public int H4_Short_Period = 10;
    [Parameter("H4_MovingAverageType", DefaultValue = MovingAverageType.Exponential)]
    public MovingAverageType H4_MovingAverageType = MovingAverageType.Exponential;
    #endregion


    #region 1小时参数
    [Parameter("H1_Long_Period", DefaultValue = 20)]
    public int H1_Long_Period = 20;
    [Parameter("H1_Long_Period", DefaultValue = 20)]
    public int H1_Short_Period = 10;
    [Parameter("H1_MovingAverageType", DefaultValue = MovingAverageType.Exponential)]
    public MovingAverageType H1_MovingAverageType = MovingAverageType.Exponential;
    #endregion




    #region 5分钟参数
    [Parameter("M5_Long_Period", DefaultValue = 20)]
    public int M5_Long_Period = 20;
    [Parameter("M5_Short_Period", DefaultValue = 10)]
    public int M5_Short_Period = 10;
    [Parameter("M5_MovingAverageType", DefaultValue = MovingAverageType.Exponential)]
    public MovingAverageType M5_MovingAverageType = MovingAverageType.Exponential;
    #endregion


    #endregion
    [Parameter("Order Lot", DefaultValue = 0.1)]
    public double OrderLot = 0.1;


    



    protected override void OnTick()
    {
         
        Indicators.MovingAverage(MarketData.GetBars(TimeFrame.Hour4).ClosePrices, H4_Long_Period, MovingAverageType.Simple);
        Indicators.MovingAverage(MarketData.GetBars(TimeFrame.Hour4).ClosePrices, H4_Long_Period, MovingAverageType.Simple);
           
         
        base.OnTick();
    }


    protected override void OnBar()
    {
        base.OnBar();
    }


    protected override void OnBarClosed()
    {
        base.OnBarClosed();
    }


     

    protected override void OnTimer()
    {

        base.OnTimer();
    }

}