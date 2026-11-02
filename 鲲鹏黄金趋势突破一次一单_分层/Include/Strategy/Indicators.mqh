#ifndef QP_GOLD_BREAKOUT_INDICATORS_MQH
#define QP_GOLD_BREAKOUT_INDICATORS_MQH

#include "../Config/Inputs.mqh"
#include "../Core/Globals.mqh"

//+------------------------------------------------------------------+
//|                         指标读取                                 |
//+------------------------------------------------------------------+
/// @brief 从入场周期 ATR 指标的第 0 号缓冲区读取指定 K 线的值。
/// @param shift K 线位移，单位为根；1 表示最近一根已收盘 K 线，0 表示当前未收盘 K 线。
/// @param atr_value 输出 ATR 数值，单位为报价货币价格。
/// @return 句柄有效、历史数量充足且读取到正数 ATR 时返回 true。
bool GetATRValue(const int shift, double &atr_value)
{
   if(g_atr_handle == INVALID_HANDLE)
      return(false);

   if(BarsCalculated(g_atr_handle) < shift + 1)
      return(false);

   double buffer[1];

   if(CopyBuffer(g_atr_handle, 0, shift, 1, buffer) != 1)
      return(false);

   if(!MathIsValidNumber(buffer[0]) || buffer[0] <= 0.0)
      return(false);

   atr_value = buffer[0];

   return(true);
}

/// @brief 使用趋势周期 EMA 与最近两根已收盘 K 线判断趋势方向。
/// @return 1 表示多头趋势，-1 表示空头趋势，0 表示趋势过滤关闭或方向不明确。
/// @note EMA 的第 1、2 根已收盘 K 线均被读取；启用斜率过滤时还要求 EMA 方向一致。
int GetTrendDirection()
{
   if(!InpUseTrendFilter)
      return(0);

   if(g_trend_ema_handle == INVALID_HANDLE)
      return(0);

   if(BarsCalculated(g_trend_ema_handle) < 3)
      return(0);

   double ema_current[1];
   double ema_previous[1];

   if(CopyBuffer(g_trend_ema_handle, 0, 1, 1, ema_current) != 1)
      return(0);

   if(CopyBuffer(g_trend_ema_handle, 0, 2, 1, ema_previous) != 1)
      return(0);

   if(!MathIsValidNumber(ema_current[0]) ||
      !MathIsValidNumber(ema_previous[0]))
   {
      return(0);
   }

   double close_value = iClose(g_symbol, InpTrendTimeframe, 1);

   if(close_value <= 0.0)
      return(0);

   bool uptrend = close_value > ema_current[0];
   bool downtrend = close_value < ema_current[0];

   if(InpRequireEMASlope)
   {
      uptrend   = uptrend   && ema_current[0] > ema_previous[0];
      downtrend = downtrend && ema_current[0] < ema_previous[0];
   }

   if(uptrend)
      return(1);

   if(downtrend)
      return(-1);

   return(0);
}
//+------------------------------------------------------------------+
#endif
