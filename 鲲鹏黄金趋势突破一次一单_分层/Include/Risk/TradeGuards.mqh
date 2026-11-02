#ifndef QP_GOLD_BREAKOUT_TRADE_GUARDS_MQH
#define QP_GOLD_BREAKOUT_TRADE_GUARDS_MQH

#include "DailyRisk.mqh"
#include "../Config/Inputs.mqh"

//+------------------------------------------------------------------+
//|                         开仓准入                                 |
//+------------------------------------------------------------------+
/// @brief 判断服务器时间是否处于允许交易的开仓时段。
/// @return 未启用时段限制或当前小时合法时返回 true，否则返回 false。
bool IsWithinTradingSession()
{
   if(!InpUseTradingSession)
      return(true);

   MqlDateTime dt;
   TimeToStruct(TimeCurrent(), dt);

   int start_hour = MathMax(0, MathMin(23, InpSessionStartHour));
   int end_hour   = MathMax(0, MathMin(23, InpSessionEndHour));

   if(start_hour == end_hour)
      return(true);

   if(start_hour < end_hour)
      return(dt.hour >= start_hour && dt.hour < end_hour);

   return(dt.hour >= start_hour || dt.hour < end_hour);
}

/// @brief 读取当前交易品种的实时点差。
/// @return Ask 与 Bid 的价差，单位为报价货币价格；报价不可用时返回 DBL_MAX。
double GetCurrentSpreadPrice()
{
   MqlTick tick;

   if(!SymbolInfoTick(g_symbol, tick))
      return(DBL_MAX);

   return(tick.ask - tick.bid);
}

/// @brief 判断距离上次成功开仓是否已经达到最少 K 线间隔。
/// @return 冷却完成或无需冷却时返回 true，否则返回 false。
bool CooldownAllowsEntry()
{
   if(InpMinBarsBetweenTrades <= 0 || g_last_trade_time <= 0)
      return(true);

   int shift = iBarShift(
      g_symbol,
      InpEntryTimeframe,
      g_last_trade_time,
      false
   );

   if(shift < 0)
      return(true);

   return(shift >= InpMinBarsBetweenTrades);
}

/// @brief 汇总交易权限、时段、单日风险、次数、持仓、冷却和点差检查。
/// @return 全部准入条件均满足时返回 true，否则返回 false。
/// @note 单日亏损限制可能在调用过程中触发平仓副作用。
bool CanOpenNewTrade()
{
   if(!TerminalInfoInteger(TERMINAL_TRADE_ALLOWED))
      return(false);

   if(!MQLInfoInteger(MQL_TRADE_ALLOWED))
      return(false);

   long trade_mode = SymbolInfoInteger(g_symbol, SYMBOL_TRADE_MODE);

   if(trade_mode == SYMBOL_TRADE_MODE_DISABLED ||
      trade_mode == SYMBOL_TRADE_MODE_CLOSEONLY)
   {
      return(false);
   }

   if(!IsWithinTradingSession())
      return(false);

   if(!DailyRiskAllowsTrading())
      return(false);

   if(GetTodayEntryCount() >= InpMaxTradesPerDay)
      return(false);

   if(HasStrategyPosition())
      return(false);

   if(!CooldownAllowsEntry())
      return(false);

   if(InpMaxSpreadPrice > 0.0 &&
      GetCurrentSpreadPrice() > InpMaxSpreadPrice)
   {
      return(false);
   }

   return(true);
}
//+------------------------------------------------------------------+
#endif
