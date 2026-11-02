#ifndef QP_GOLD_BREAKOUT_ENTRY_EXECUTOR_MQH
#define QP_GOLD_BREAKOUT_ENTRY_EXECUTOR_MQH

#include "../Core/Utils.mqh"
#include "../Config/Inputs.mqh"

//+------------------------------------------------------------------+
//|                         开仓执行                                 |
//+------------------------------------------------------------------+
/// @brief 根据经纪商最小止损距离修正止损和止盈报价。
/// @param is_buy true 表示多单，false 表示空单。
/// @param entry_price 预估入场价格，单位为报价货币价格。
/// @param stop_loss 输入原始止损价，输出修正后的止损价。
/// @param take_profit 输入原始止盈价，输出修正后的止盈价。
/// @note 修正结果会按品种小数位数规范化，避免违反 SYMBOL_TRADE_STOPS_LEVEL。
void AdjustStopsForBroker(const bool is_buy,
                          const double entry_price,
                          double &stop_loss,
                          double &take_profit)
{
   double point = SymbolInfoDouble(g_symbol, SYMBOL_POINT);

   long stops_level_points =
      SymbolInfoInteger(g_symbol, SYMBOL_TRADE_STOPS_LEVEL);

   double minimum_distance =
      MathMax(stops_level_points * point, point);

   if(is_buy)
   {
      stop_loss   = MathMin(stop_loss, entry_price - minimum_distance);
      take_profit = MathMax(take_profit, entry_price + minimum_distance);
   }
   else
   {
      stop_loss   = MathMax(stop_loss, entry_price + minimum_distance);
      take_profit = MathMin(take_profit, entry_price - minimum_distance);
   }

   stop_loss   = NormalizePrice(stop_loss);
   take_profit = NormalizePrice(take_profit);
}

/// @brief 按 ATR 风险距离和固定手数建立一笔市价单。
/// @param is_buy true 表示买入，false 表示卖出。
/// @param atr_value 入场周期 ATR 数值，单位为报价货币价格。
/// @return 下单成功返回 true；报价、手数或经纪商执行失败时返回 false。
/// @note 成功后更新 g_last_trade_time，用于后续 K 线冷却；失败会输出交易返回码。
bool OpenPosition(const bool is_buy,
                  const double atr_value)
{
   MqlTick tick;

   if(!SymbolInfoTick(g_symbol, tick))
      return(false);

   double volume = NormalizeVolume(InpFixedLot);

   if(volume <= 0.0)
   {
      Print("开仓失败，规范化后的手数无效，请求手数=", InpFixedLot);
      return(false);
   }

   double stop_distance = ClampValue(
      atr_value * InpStopATRMultiplier,
      InpMinStopPrice,
      InpMaxStopPrice
   );

   double take_profit_distance = ClampValue(
      stop_distance * InpRiskReward,
      InpMinTakeProfitPrice,
      InpMaxTakeProfitPrice
   );

   double entry_price = is_buy ? tick.ask : tick.bid;

   double stop_loss;
   double take_profit;

   if(is_buy)
   {
      stop_loss   = entry_price - stop_distance;
      take_profit = entry_price + take_profit_distance;
   }
   else
   {
      stop_loss   = entry_price + stop_distance;
      take_profit = entry_price - take_profit_distance;
   }

   AdjustStopsForBroker(
      is_buy,
      entry_price,
      stop_loss,
      take_profit
   );

   string comment = is_buy ?
      "Gold Breakout BUY" :
      "Gold Breakout SELL";

   bool result;

   if(is_buy)
   {
      result = trade.Buy(
         volume,
         g_symbol,
         0.0,
         stop_loss,
         take_profit,
         comment
      );
   }
   else
   {
      result = trade.Sell(
         volume,
         g_symbol,
         0.0,
         stop_loss,
         take_profit,
         comment
      );
   }

   if(result)
   {
      g_last_trade_time = TimeCurrent();

      Print(
         comment,
         " 成功，手数=", DoubleToString(volume, 2),
         "，SL=", DoubleToString(stop_loss, 2),
         "，TP=", DoubleToString(take_profit, 2)
      );

      return(true);
   }

   Print(
      comment,
      " 失败，retcode=", trade.ResultRetcode(),
      "，", trade.ResultRetcodeDescription()
   );

   return(false);
}
//+------------------------------------------------------------------+
#endif
