// 信号层：确认拐点及放量，仅更新拐点状态，不执行交易。
#ifndef PVB_SIGNALS_MQH
#define PVB_SIGNALS_MQH

#include "State.mqh"

/// @brief 用左右已收盘 K 线确认拐点并更新策略的高低点状态。
/// @param rates 交易品种工作周期的动态时间序列，0 为当前 K 线。
/// @param shift 候选拐点偏移，左右各检查输入指定的根数。
void DetectSwing(const MqlRates &rates[], const int shift)
{
   int total = ArraySize(rates);
   int s = InpPivotStrength;
   if(shift + s >= total || shift - s < 1)
      return;

   bool is_high = true;
   bool is_low  = true;
   for(int k = 1; k <= s; k++)
   {
      if(rates[shift].high <= rates[shift - k].high || rates[shift].high <= rates[shift + k].high)
         is_high = false;
      if(rates[shift].low >= rates[shift - k].low || rates[shift].low >= rates[shift + k].low)
         is_low = false;
   }
   if(is_high)
   {
      g_swing_high = rates[shift].high;
      g_swing_high_time = rates[shift].time;
   }
   if(is_low)
   {
      g_swing_low = rates[shift].low;
      g_swing_low_time = rates[shift].time;
   }
}

/// @brief 比较最近已收盘 K 线的 tick 量与此前均量。
/// @param rates 交易品种工作周期的动态时间序列；1 为突破柱，2 起为均量样本。
/// @return 关闭过滤或量比达到阈值时返回 true，样本不足或均量非正返回 false。
bool VolumeSurge(const MqlRates &rates[])
{
   if(!InpUseVolumeFilter)
      return(true);
   int need = InpVolumeAvgPeriod + 2;
   if(ArraySize(rates) < need)
      return(false);
   double sum = 0.0;
   for(int i = 2; i < 2 + InpVolumeAvgPeriod; i++)
      sum += (double)rates[i].tick_volume;
   double avg = sum / InpVolumeAvgPeriod;
   if(avg <= 0.0)
      return(false);
   return((double)rates[1].tick_volume >= avg * InpVolumeMultiplier);
}

/// @brief 判断已收盘柱是否新鲜上穿高点并满足方向和放量条件，不发送交易请求。
/// @param rates 交易品种工作周期的时间序列，至少三根；1 为最近收盘柱，2 为前一根。
/// @return 满足突破、方向和放量条件时返回 true，数据不足时返回 false。
bool PvbBuySignal(const MqlRates &rates[])
{
   if(ArraySize(rates) < 3)
      return(false);
   double buffer = InpBreakoutBufferPrice;
   bool crossed = (rates[1].close > g_swing_high + buffer) &&
            (rates[2].close <= g_swing_high + buffer);
   bool candle_ok = (!InpRequireCandleDir || rates[1].close > rates[1].open);
   return(crossed && candle_ok && VolumeSurge(rates));
}

/// @brief 判断已收盘柱是否新鲜下破低点并满足方向和放量条件，不发送交易请求。
/// @param rates 交易品种工作周期的时间序列，至少三根；1 为最近收盘柱，2 为前一根。
/// @return 满足突破、方向和放量条件时返回 true，数据不足时返回 false。
bool PvbSellSignal(const MqlRates &rates[])
{
   if(ArraySize(rates) < 3)
      return(false);
   double buffer = InpBreakoutBufferPrice;
   bool crossed = (rates[1].close < g_swing_low - buffer) &&
            (rates[2].close >= g_swing_low - buffer);
   bool candle_ok = (!InpRequireCandleDir || rates[1].close < rates[1].open);
   return(crossed && candle_ok && VolumeSurge(rates));
}

#endif
