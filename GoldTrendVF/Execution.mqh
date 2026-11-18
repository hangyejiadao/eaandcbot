//+------------------------------------------------------------------+
//|                                                   Execution.mqh  |
//|  黄金中长线因子 EA —— 执行层（规范化、快照平仓与风控下单）        |
//+------------------------------------------------------------------+
#ifndef GTV_EXECUTION_MQH
#define GTV_EXECUTION_MQH

#include "MarketData.mqh"

/// @brief 按当前品种小数位数规范化价格。
/// @param price 原始价格，单位为品种报价。
/// @return 规范化后的价格。
double GFV_NormalizePrice(const double price)
{
   int digits = (int)SymbolInfoInteger(_Symbol, SYMBOL_DIGITS);
   return(NormalizeDouble(price, digits));
}

/// @brief 按当前品种的最小手数、最大手数和步长规范化手数。
/// @param raw_lots 原始计算手数，单位为手。
/// @return 符合品种交易约束的规范化手数。
double GFV_NormalizeLots(const double raw_lots)
{
   double min_lot = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   double max_lot = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX);
   double step    = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);
   if(step <= 0.0)
      step = 0.01;

   double lower = MathMax(min_lot, InpMinLot);
   double upper = MathMin(max_lot, InpMaxLot);
   double lots  = MathFloor(raw_lots / step) * step;
   lots = MathMax(lots, lower);
   lots = MathMin(lots, upper);

   int lot_digits = 0;
   double probe = step;
   while(lot_digits < 8 && MathAbs(probe - MathRound(probe)) > 1e-8)
   {
      probe *= 10.0;
      lot_digits++;
   }
   return(NormalizeDouble(lots, lot_digits));
}

/// @brief 计算下单手数：InpSizeMode=0 按净值风险百分比与 ATR 止损距离反推，InpSizeMode=1 使用固定手数。
/// @param atr_stop_mult 止损距离对应的 ATR 倍数。
/// @return 规范化后的下单手数，单位为手。
double GFV_CalcLot(const double atr_stop_mult)
{
   if(InpSizeMode == 1)
      return(GFV_NormalizeLots(InpFixedLot));

   double equity  = AccountInfoDouble(ACCOUNT_EQUITY);
   double risk    = equity * InpRiskPercent / 100.0;
   double atr_val = GFV_Value(g_atr, 1);

   if(atr_val <= 0.0 || atr_stop_mult <= 0.0 || risk <= 0.0)
      return(GFV_NormalizeLots(InpMinLot));

   double stop_dist = atr_val * atr_stop_mult;
   double tick_size = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
   double tick_val  = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE);
   if(tick_val <= 0.0)
   {
      double contract = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_CONTRACT_SIZE);
      tick_val = contract * tick_size;
   }
   if(tick_size <= 0.0 || tick_val <= 0.0)
      return(GFV_NormalizeLots(InpMinLot));

   double risk_per_lot = (stop_dist / tick_size) * tick_val;
   if(risk_per_lot <= 0.0)
      return(GFV_NormalizeLots(InpMinLot));

   return(GFV_NormalizeLots(risk / risk_per_lot));
}

/// @brief 统计本 EA（当前品种 + InpMagic）在指定方向上的总持仓手数。
/// @param type 持仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
/// @return 匹配的持仓总手数，单位为手。
double GFV_PositionVolume(const ENUM_POSITION_TYPE type)
{
   double vol = 0.0;
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != InpMagic)
         continue;
      if((ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE) == type)
         vol += PositionGetDouble(POSITION_VOLUME);
   }
   return(vol);
}

/// @brief 基于稳定的 ticket 快照逐笔关闭本 EA 在当前品种上的全部持仓，并校验每笔平仓结果。
/// @return 全部目标仓位均平仓成功时返回 true，任一仓位平仓失败返回 false。
bool GFV_CloseAll()
{
   ulong tickets[];
   int count = 0;
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != InpMagic)
         continue;
      ArrayResize(tickets, count + 1);
      tickets[count] = ticket;
      count++;
   }

   bool all_ok = true;
   for(int i = 0; i < count; i++)
   {
      ResetLastError();
      bool closed = trade.PositionClose(tickets[i]);
      uint retcode = trade.ResultRetcode();
      if(!closed || (retcode != TRADE_RETCODE_DONE && retcode != TRADE_RETCODE_DONE_PARTIAL))
      {
         int err = GetLastError();
         PrintFormat("[GoldTrendVF] 平仓失败: symbol=%s ticket=%I64u magic=%I64d retcode=%u err=%d",
                     _Symbol, tickets[i], InpMagic, retcode, err);
         all_ok = false;
      }
   }
   return(all_ok);
}

/// @brief 执行市价开仓，校验实时报价、点差、StopsLevel 约束及返回码。
/// @param desired 目标方向：1=开多，-1=开空。
/// @param atr_val 最近已收盘 K 线的 ATR，单位为价格。
/// @param atr_pct 最近已收盘 K 线的 ATR/Close 百分比，单位为 %。
/// @param ir_val 最近已收盘 K 线的 IR_Mom 因子值。
/// @return 下单成功（TRADE_RETCODE_DONE）返回 true，否则返回 false。
bool GFV_OpenPosition(const int desired,
                      const double atr_val,
                      const double atr_pct,
                      const double ir_val)
{
   if(desired == 0)
      return(false);

   long spread = GFV_SpreadPoints();
   if(InpMaxSpreadPoints > 0 && spread > InpMaxSpreadPoints)
   {
      if(InpVerbose)
         PrintFormat("[GoldTrendVF] 点差过大跳过开仓: symbol=%s spread=%d > max=%d",
                     _Symbol, spread, InpMaxSpreadPoints);
      return(false);
   }

   double lot = GFV_CalcLot(InpAtrStopMult);
   if(lot <= 0.0)
      return(false);

   MqlTick tick;
   ResetLastError();
   if(!SymbolInfoTick(_Symbol, tick) || tick.ask <= 0.0 || tick.bid <= 0.0)
   {
      PrintFormat("[GoldTrendVF] 获取报价失败: symbol=%s err=%d", _Symbol, GetLastError());
      return(false);
   }

   double price = (desired > 0) ? tick.ask : tick.bid;
   double sl = 0.0;
   if(InpUseProtectiveStop && atr_val > 0.0 && InpAtrStopMult > 0.0)
   {
      double point = SymbolInfoDouble(_Symbol, SYMBOL_POINT);
      long stops_level = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL);
      double min_stop_dist = (double)stops_level * point;
      double stop_dist = MathMax(InpAtrStopMult * atr_val, min_stop_dist);
      sl = (desired > 0) ? GFV_NormalizePrice(price - stop_dist)
                         : GFV_NormalizePrice(price + stop_dist);
   }

   ResetLastError();
   bool ok = false;
   if(desired > 0)
      ok = trade.Buy(lot, _Symbol, price, sl, 0.0, "GoldTrendVF");
   else
      ok = trade.Sell(lot, _Symbol, price, sl, 0.0, "GoldTrendVF");

   uint retcode = trade.ResultRetcode();
   if(ok && (retcode == TRADE_RETCODE_DONE || retcode == TRADE_RETCODE_DONE_PARTIAL))
   {
      PrintFormat("[GoldTrendVF] 开%s成功: symbol=%s tf=%s lot=%.2f price=%.2f sl=%.2f ATR=%.2f ATR%%=%.2f%% IR=%.3f ticket=%I64u",
                  (desired > 0 ? "多" : "空"), _Symbol, EnumToString(InpWorkTimeframe),
                  lot, price, sl, atr_val, atr_pct, ir_val, trade.ResultOrder());
      return(true);
   }

   if(InpVerbose)
      PrintFormat("[GoldTrendVF] 下单失败: symbol=%s dir=%d lot=%.2f retcode=%u err=%d",
                  _Symbol, desired, lot, retcode, GetLastError());
   return(false);
}

#endif
