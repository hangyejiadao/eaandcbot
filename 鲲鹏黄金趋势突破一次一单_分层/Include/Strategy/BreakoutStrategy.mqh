#ifndef QP_GOLD_BREAKOUT_STRATEGY_MQH
#define QP_GOLD_BREAKOUT_STRATEGY_MQH

#include "../Risk/TradeGuards.mqh"
#include "Indicators.mqh"
#include "../Execution/EntryExecutor.mqh"

//+------------------------------------------------------------------+
//|                     阻力支撑突破策略                             |
//+------------------------------------------------------------------+
/// @brief 检测最近已收盘 K 线的阻力或支撑突破，并在满足过滤条件时开仓。
/// @note CopyRates 返回的 rates 数组按时间倒序排列：索引 0 为当前未收盘 K 线，
///       索引 1 为信号 K 线，索引 2 至 2+InpBreakoutLookback-1 为突破基准区间。
void CheckBreakoutSignal()
{
   if(!CanOpenNewTrade())
      return;

   int required = InpBreakoutLookback + 3;

   MqlRates rates[];
   ArraySetAsSeries(rates, true);

   if(CopyRates(
         g_symbol,
         InpEntryTimeframe,
         0,
         required,
         rates
      ) < required)
   {
      return;
   }

   double atr_value;

   if(!GetATRValue(1, atr_value))
      return;

   double resistance = -DBL_MAX;
   double support    = DBL_MAX;

   // 排除信号K线[1]，使用更早的N根K线构建阻力/支撑
   for(int i = 2; i < 2 + InpBreakoutLookback; i++)
   {
      resistance = MathMax(resistance, rates[i].high);
      support    = MathMin(support, rates[i].low);
   }

   MqlRates signal_bar   = rates[1];
   MqlRates previous_bar = rates[2];

   bool buy_signal =
      signal_bar.close > resistance + InpBreakoutBufferPrice &&
      previous_bar.close <= resistance;

   bool sell_signal =
      signal_bar.close < support - InpBreakoutBufferPrice &&
      previous_bar.close >= support;

   if(InpRequireCandleDirection)
   {
      buy_signal =
         buy_signal &&
         signal_bar.close > signal_bar.open;

      sell_signal =
         sell_signal &&
         signal_bar.close < signal_bar.open;
   }

   if(InpUseBodyFilter)
   {
      double candle_body =
         MathAbs(signal_bar.close - signal_bar.open);

      bool body_valid =
         candle_body >= atr_value * InpMinBodyATRRatio;

      buy_signal  = buy_signal  && body_valid;
      sell_signal = sell_signal && body_valid;
   }

   if(InpUseTrendFilter)
   {
      int trend_direction = GetTrendDirection();

      buy_signal  = buy_signal  && trend_direction == 1;
      sell_signal = sell_signal && trend_direction == -1;
   }

   if(InpAllowBuy && buy_signal)
   {
      OpenPosition(true, atr_value);
      return;
   }

   if(InpAllowSell && sell_signal)
      OpenPosition(false, atr_value);
}
//+------------------------------------------------------------------+
#endif
