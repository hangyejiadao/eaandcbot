#ifndef QP_GOLD_BREAKOUT_UTILS_MQH
#define QP_GOLD_BREAKOUT_UTILS_MQH

#include "Globals.mqh"

//+------------------------------------------------------------------+
//|                         通用工具                                 |
//+------------------------------------------------------------------+
/// @brief 将数值限制在闭区间内。
/// @param value 待限制的数值。
/// @param minimum 允许的最小值。
/// @param maximum 允许的最大值。
/// @return 限制后的数值。
double ClampValue(const double value,
                  const double minimum,
                  const double maximum)
{
   return(MathMax(minimum, MathMin(maximum, value)));
}

/// @brief 按当前交易品种的小数位数规范化报价。
/// @param price 待规范化的价格，单位为报价货币价格。
/// @return 按品种小数位数四舍五入后的价格。
double NormalizePrice(const double price)
{
   int digits = (int)SymbolInfoInteger(g_symbol, SYMBOL_DIGITS);
   return(NormalizeDouble(price, digits));
}

/// @brief 计算手数步长需要保留的小数位数。
/// @param step 品种允许的手数步长，单位为手。
/// @return 手数步长对应的小数位数，最大为 8。
int VolumeDigits(const double step)
{
   int digits = 0;
   double value = step;

   while(digits < 8 && MathAbs(value - MathRound(value)) > 1e-8)
   {
      value *= 10.0;
      digits++;
   }

   return(digits);
}

/// @brief 按当前品种的最小手数、最大手数和步长规范化请求手数。
/// @param requested_volume 请求的交易手数，单位为手。
/// @return 对品种合法且向步长下限取整后的手数。
double NormalizeVolume(const double requested_volume)
{
   double min_volume = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_MIN);
   double max_volume = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_MAX);
   double step       = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_STEP);

   if(step <= 0.0)
      step = min_volume;

   double volume = ClampValue(requested_volume, min_volume, max_volume);
   volume = MathFloor(volume / step + 1e-8) * step;

   return(NormalizeDouble(volume, VolumeDigits(step)));
}

/// @brief 获取指定服务器时间所在自然日的零点时间。
/// @param current_time 待处理的服务器时间。
/// @return 当天 00:00:00 对应的服务器时间。
datetime GetDayStart(const datetime current_time)
{
   MqlDateTime dt;
   TimeToStruct(current_time, dt);

   dt.hour = 0;
   dt.min  = 0;
   dt.sec  = 0;

   return(StructToTime(dt));
}
//+------------------------------------------------------------------+
#endif
