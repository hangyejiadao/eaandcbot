//+------------------------------------------------------------------+
//|                                           DivergenceCore.mqh      |
//| 判定层：评估一对同类摆动点是否构成背离（纯函数，无状态）            |
//| 依赖主文件先行声明的输入参数 InpRequireBoth / InpIncludeHidden。    |
//+------------------------------------------------------------------+
#ifndef MRDIV_CORE_MQH
#define MRDIV_CORE_MQH

//+------------------------------------------------------------------+
//| 评估一对同类摆动点是否构成背离                                     |
//| 边界定义（全部为严格比较，相等一律按不背离处理）：                  |
//|   常规底背离：价格新低更低，指标新低不更低（抬高）；                |
//|   常规顶背离：价格新高更高，指标新高不更高（降低）；                |
//|   隐藏底背离：价格新低抬高，指标新低降低（趋势延续型）；            |
//|   隐藏顶背离：价格新高降低，指标新高抬高（趋势延续型）。            |
//| @param  bullish    true=在摆动低点上找底背离；false=摆动高点顶背离 |
//| @param  newerShift 较新的摆动点 shift                             |
//| @param  olderShift 较旧的摆动点 shift                             |
//| @param  high       最高价数组（序列索引）                         |
//| @param  low        最低价数组（序列索引）                         |
//| @param  macd       MACD 主线数组（序列索引）                      |
//| @param  rsi        RSI 数组（序列索引）                           |
//| @return 类型码：0=无背离；1=仅 MACD；2=仅 RSI；3=双指标共振；      |
//|         隐藏背离在上述基础上加 10；要求共振时非 3（或 13）返回 0   |
//+------------------------------------------------------------------+
int EvaluatePair(const bool bullish,
                 const int newerShift,
                 const int olderShift,
                 const double &high[],
                 const double &low[],
                 const double &macd[],
                 const double &rsi[])
{
   double macdNewer = macd[newerShift];
   double macdOlder = macd[olderShift];
   double rsiNewer  = rsi[newerShift];
   double rsiOlder  = rsi[olderShift];
   if(!MathIsValidNumber(macdNewer) || !MathIsValidNumber(macdOlder)
      || !MathIsValidNumber(rsiNewer) || !MathIsValidNumber(rsiOlder))
      return 0;

   bool macdDiverges = false;
   bool rsiDiverges  = false;
   bool hidden       = false;
   if(bullish)
   {
      double priceNewer = low[newerShift];
      double priceOlder = low[olderShift];
      if(priceNewer < priceOlder)
      {
         //--- 常规底背离：价格更低的低点，指标更高的低点
         macdDiverges = (macdNewer > macdOlder);
         rsiDiverges  = (rsiNewer > rsiOlder);
      }
      else if(priceNewer > priceOlder && InpIncludeHidden)
      {
         //--- 隐藏底背离：价格更高的低点，指标更低的低点
         hidden       = true;
         macdDiverges = (macdNewer < macdOlder);
         rsiDiverges  = (rsiNewer < rsiOlder);
      }
   }
   else
   {
      double priceNewer = high[newerShift];
      double priceOlder = high[olderShift];
      if(priceNewer > priceOlder)
      {
         //--- 常规顶背离：价格更高的高点，指标更低的高点
         macdDiverges = (macdNewer < macdOlder);
         rsiDiverges  = (rsiNewer < rsiOlder);
      }
      else if(priceNewer < priceOlder && InpIncludeHidden)
      {
         //--- 隐藏顶背离：价格更低的高点，指标更高的高点
         hidden       = true;
         macdDiverges = (macdNewer > macdOlder);
         rsiDiverges  = (rsiNewer > rsiOlder);
      }
   }

   int code = 0;
   if(macdDiverges)
      code += 1;
   if(rsiDiverges)
      code += 2;
   if(code == 0)
      return 0;
   if(InpRequireBoth && code != 3)
      return 0;
   if(hidden)
      code += 10;
   return code;
}

#endif
//+------------------------------------------------------------------+
