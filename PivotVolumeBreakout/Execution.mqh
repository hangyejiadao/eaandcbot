// 执行层：品种规范化、持仓查询及市价交易。
#ifndef PVB_EXECUTION_MQH
#define PVB_EXECUTION_MQH

#include "State.mqh"

/// @brief 将数值限制在上下限内。
/// @param value 待限制的数值。
/// @param minimum 下限，与数值单位一致。
/// @param maximum 上限，与数值单位一致。
/// @return 限制后的数值。
double ClampValue(const double value, const double minimum, const double maximum)
{
   return(MathMax(minimum, MathMin(maximum, value)));
}

/// @brief 按当前交易品种的小数位规范化价格。
/// @param price 原始价格，单位为报价价格。
/// @return 规范化后的价格。
double PvbNormalizePrice(const double price)
{
   int digits = (int)SymbolInfoInteger(g_symbol, SYMBOL_DIGITS);
   return(NormalizeDouble(price, digits));
}

/// @brief 按当前交易品种的最小、最大及步长约束固定手数。
/// @param requested 请求手数，单位为手。
/// @return 规范化后的手数，沿用原策略的向下取整及上下限处理。
double NormalizeVolume(const double requested)
{
   double min_volume = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_MIN);
   double max_volume = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_MAX);
   double step       = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_STEP);
   if(step <= 0.0)
      step = min_volume;
   double volume = MathFloor(requested / step) * step;
   volume = MathMax(min_volume, MathMin(max_volume, volume));
   int digits = 0;
   double probe = step;
   while(digits < 8 && MathAbs(probe - MathRound(probe)) > 1e-8)
   {
      probe *= 10.0;
      digits++;
   }
   return(NormalizeDouble(volume, digits));
}

/// @brief 按交易品种和魔术码检查本策略是否已有仓位。
/// @return 存在匹配仓位时返回 true。
bool HasOwnPosition()
{
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) == g_symbol &&
         PositionGetInteger(POSITION_MAGIC) == (long)InpMagicNumber)
         return(true);
   }
   return(false);
}

/// @brief 使用当前交易品种报价执行市价入场，设置 ATR 止损和止盈。
/// @param is_buy true 为买入，false 为卖出。
/// @param atr 最近已收盘 K 线的 ATR，单位为价格距离。
/// @return 沿用原执行语义，返回 CTrade 请求结果；报价失败或价差超限返回 false。
bool OpenTrade(const bool is_buy, const double atr)
{
   MqlTick tick;
   if(!SymbolInfoTick(g_symbol, tick))
      return(false);
   double spread = tick.ask - tick.bid;
   if(spread > InpMaxSpreadPrice)
   {
      PrintFormat("价差过大跳过：%.2f > %.2f", spread, InpMaxSpreadPrice);
      return(false);
   }

   double stop_distance = ClampValue(atr * InpStopATRMultiplier, InpMinStopPrice, InpMaxStopPrice);
   double take_distance = atr * InpTakeATRMultiplier;
   double volume = NormalizeVolume(InpFixedLot);
   bool ok = false;

   if(is_buy)
   {
      double sl = PvbNormalizePrice(tick.ask - stop_distance);
      double tp = PvbNormalizePrice(tick.ask + take_distance);
      ok = trade.Buy(volume, g_symbol, tick.ask, sl, tp, "拐点突破放量-多");
   }
   else
   {
      double sl = PvbNormalizePrice(tick.bid + stop_distance);
      double tp = PvbNormalizePrice(tick.bid - take_distance);
      ok = trade.Sell(volume, g_symbol, tick.bid, sl, tp, "拐点突破放量-空");
   }

   if(!ok)
      PrintFormat("下单失败：retcode=%d %s", trade.ResultRetcode(), trade.ResultRetcodeDescription());
   return(ok);
}

#endif
