//+------------------------------------------------------------------+
//|                                          DivergencePivot.mqh      |
//| 枢轴层：摆动高/低点判定（严格比较，相等按非摆动点处理）             |
//| 依赖主文件先行声明的输入参数 InpLeftBars / InpRightBars。           |
//+------------------------------------------------------------------+
#ifndef MRDIV_PIVOT_MQH
#define MRDIV_PIVOT_MQH

//+------------------------------------------------------------------+
//| 判断指定 shift 是否为摆动高点（严格大于左右两侧全部 K 线最高价）   |
//| @param  high  最高价数组（序列索引）                              |
//| @param  shift 待判断的 K 线 shift，必须已收盘且左右邻域完整         |
//| @return 是摆动高点返回 true；出现相等值按非摆动点处理              |
//+------------------------------------------------------------------+
bool IsPivotHigh(const double &high[], const int shift)
{
   double center = high[shift];
   if(!MathIsValidNumber(center))
      return false;
   for(int i = 1; i <= InpLeftBars; i++)
   {
      if(!MathIsValidNumber(high[shift + i]) || high[shift + i] >= center)
         return false;
   }
   for(int i = 1; i <= InpRightBars; i++)
   {
      if(!MathIsValidNumber(high[shift - i]) || high[shift - i] >= center)
         return false;
   }
   return true;
}

//+------------------------------------------------------------------+
//| 判断指定 shift 是否为摆动低点（严格小于左右两侧全部 K 线最低价）   |
//| @param  low   最低价数组（序列索引）                              |
//| @param  shift 待判断的 K 线 shift，必须已收盘且左右邻域完整         |
//| @return 是摆动低点返回 true；出现相等值按非摆动点处理              |
//+------------------------------------------------------------------+
bool IsPivotLow(const double &low[], const int shift)
{
   double center = low[shift];
   if(!MathIsValidNumber(center))
      return false;
   for(int i = 1; i <= InpLeftBars; i++)
   {
      if(!MathIsValidNumber(low[shift + i]) || low[shift + i] <= center)
         return false;
   }
   for(int i = 1; i <= InpRightBars; i++)
   {
      if(!MathIsValidNumber(low[shift - i]) || low[shift - i] <= center)
         return false;
   }
   return true;
}

#endif
//+------------------------------------------------------------------+
