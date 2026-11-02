#ifndef QP_GOLD_BREAKOUT_DAILY_RISK_MQH
#define QP_GOLD_BREAKOUT_DAILY_RISK_MQH

#include "../Core/Utils.mqh"
#include "../Trade/PositionRepository.mqh"

//+------------------------------------------------------------------+
//|                         单日风控                                 |
//+------------------------------------------------------------------+
/// @brief 汇总本 EA 当天全部已平仓成交的净收益。
/// @return 服务器当天净利润，已包含库存费和手续费，单位为账户货币。
double GetTodayClosedProfit()
{
   datetime now       = TimeCurrent();
   datetime day_start = GetDayStart(now);

   if(!HistorySelect(day_start, now))
      return(0.0);

   double total_profit = 0.0;
   int total_deals = HistoryDealsTotal();

   for(int i = 0; i < total_deals; i++)
   {
      ulong ticket = HistoryDealGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = HistoryDealGetString(ticket, DEAL_SYMBOL);
      long magic    = HistoryDealGetInteger(ticket, DEAL_MAGIC);

      if(symbol != g_symbol || (ulong)magic != InpMagicNumber)
         continue;

      long deal_type = HistoryDealGetInteger(ticket, DEAL_TYPE);

      if(deal_type != DEAL_TYPE_BUY && deal_type != DEAL_TYPE_SELL)
         continue;

      total_profit += HistoryDealGetDouble(ticket, DEAL_PROFIT);
      total_profit += HistoryDealGetDouble(ticket, DEAL_SWAP);
      total_profit += HistoryDealGetDouble(ticket, DEAL_COMMISSION);
   }

   return(total_profit);
}

/// @brief 统计本 EA 当天已执行的入场成交次数。
/// @return 服务器当天匹配品种与魔术号的入场成交数量。
int GetTodayEntryCount()
{
   datetime now       = TimeCurrent();
   datetime day_start = GetDayStart(now);

   if(!HistorySelect(day_start, now))
      return(0);

   int count = 0;
   int total_deals = HistoryDealsTotal();

   for(int i = 0; i < total_deals; i++)
   {
      ulong ticket = HistoryDealGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = HistoryDealGetString(ticket, DEAL_SYMBOL);
      long magic    = HistoryDealGetInteger(ticket, DEAL_MAGIC);

      if(symbol != g_symbol || (ulong)magic != InpMagicNumber)
         continue;

      long deal_type  = HistoryDealGetInteger(ticket, DEAL_TYPE);
      long deal_entry = HistoryDealGetInteger(ticket, DEAL_ENTRY);

      if((deal_type == DEAL_TYPE_BUY || deal_type == DEAL_TYPE_SELL) &&
         (deal_entry == DEAL_ENTRY_IN || deal_entry == DEAL_ENTRY_INOUT))
      {
         count++;
      }
   }

   return(count);
}

/// @brief 在自然日切换时重建当日余额基准并复位单日风控状态。
/// @note 当日尚未切换且基准有效时直接返回，避免每个 tick 重复扫描历史。
void RefreshDailyState()
{
   datetime current_day_start = GetDayStart(TimeCurrent());

   if(current_day_start == g_day_start_time && g_day_start_balance > 0.0)
      return;

   g_day_start_time = current_day_start;

   double closed_profit = GetTodayClosedProfit();
   double balance       = AccountInfoDouble(ACCOUNT_BALANCE);

   g_day_start_balance     = balance - closed_profit;
   g_daily_limit_triggered = false;

   if(g_day_start_balance <= 0.0)
      g_day_start_balance = balance;
}

/// @brief 计算当前权益相对当日初始余额的收益率。
/// @return 单日收益率百分比；基准余额无效时返回 0。
double GetDailyReturnPercent()
{
   RefreshDailyState();

   if(g_day_start_balance <= 0.0)
      return(0.0);

   double equity = AccountInfoDouble(ACCOUNT_EQUITY);

   return(
      (equity - g_day_start_balance) /
      g_day_start_balance * 100.0
   );
}

/// @brief 判断单日风控是否仍允许交易，并在达到亏损上限时执行平仓。
/// @return 未触发单日亏损或盈利限制时返回 true，否则返回 false。
/// @note 达到亏损上限且 InpCloseAtDailyLossLimit 为 true 时，会产生批量平仓副作用。
bool DailyRiskAllowsTrading()
{
   double daily_return = GetDailyReturnPercent();

   bool loss_limit_reached =
      InpDailyLossLimitPercent > 0.0 &&
      daily_return <= -InpDailyLossLimitPercent;

   bool profit_limit_reached =
      InpDailyProfitLimitPercent > 0.0 &&
      daily_return >= InpDailyProfitLimitPercent;

   if(loss_limit_reached || profit_limit_reached)
   {
      g_daily_limit_triggered = true;

      if(loss_limit_reached &&
         InpCloseAtDailyLossLimit &&
         HasStrategyPosition())
      {
         CloseAllStrategyPositions();
      }

      return(false);
   }

   return(!g_daily_limit_triggered);
}
//+------------------------------------------------------------------+
#endif
