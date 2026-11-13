//+------------------------------------------------------------------+
//|                                        DivergenceScanner.mqh      |
//| 扫描层：遍历一侧摆动点序列，配对相邻摆动点并驱动判定与输出          |
//| 依赖枢轴层 IsPivotHigh/IsPivotLow、判定层 EvaluatePair、            |
//| 输出层 EmitSignal（包含顺序由主文件保证）。                         |
//+------------------------------------------------------------------+
#ifndef MRDIV_SCANNER_MQH
#define MRDIV_SCANNER_MQH

//+------------------------------------------------------------------+
//| 扫描一侧（高点或低点）的全部摆动点，评估相邻摆动点对并发出信号     |
//| @param  bullish true=扫描摆动低点找底背离；false=摆动高点找顶背离 |
//| @param  limit   本次计算的最老 shift 上限（不含）                 |
//| @param  time    K 线时间数组（序列索引）                          |
//| @param  high    最高价数组（序列索引）                            |
//| @param  low     最低价数组（序列索引）                            |
//| @param  macd    MACD 主线数组（序列索引）                         |
//| @param  rsi     RSI 数组（序列索引）                              |
//+------------------------------------------------------------------+
void EvaluatePivots(const bool bullish,
                    const int limit,
                    const datetime &time[],
                    const double &high[],
                    const double &low[],
                    const double &macd[],
                    const double &rsi[])
{
   int previousShift = -1;
   //--- shift 的左右邻域都必须落在已复制范围内：shift+InpLeftBars 不超过 limit-1
   int oldestShift = limit - 1 - InpLeftBars;
   for(int shift = InpRightBars + 1; shift <= oldestShift; shift++)
   {
      bool isPivot = bullish ? IsPivotLow(low, shift) : IsPivotHigh(high, shift);
      if(!isPivot)
         continue;
      if(previousShift > 0)
      {
         int distance = shift - previousShift;
         if(distance >= InpMinPivotDistance)
         {
            int code = EvaluatePair(bullish, previousShift, shift, high, low, macd, rsi);
            if(code > 0)
               EmitSignal(bullish, previousShift, shift, code, time, high, low);
         }
      }
      previousShift = shift;
   }
}

#endif
//+------------------------------------------------------------------+
