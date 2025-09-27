


using cAlgo.API;
using cAlgo.API.Indicators;

[Robot]
public class DemoRobot : Robot
{

    #region 参数
    #region 四小时

    public int H4_Long_Period = 20;
    public int H4_Short_Period = 10;
    public MovingAverageType H4_MovingAverageType = MovingAverageType.Exponential;
    #endregion


    #region 1小时参数
    public int H1_Long_Period = 20;
    public int H1_Short_Period = 10;
    public MovingAverageType H1_MovingAverageType = MovingAverageType.Exponential;
    #endregion




    #region 5分钟参数
    public int M5_Long_Period = 20;
    public int M5_Short_Period = 10;
    public MovingAverageType M5_MovingAverageType = MovingAverageType.Exponential;
    #endregion


    #endregion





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