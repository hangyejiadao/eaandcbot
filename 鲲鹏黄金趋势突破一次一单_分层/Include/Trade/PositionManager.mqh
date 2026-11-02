#ifndef QP_GOLD_BREAKOUT_POSITION_MANAGER_MQH
#define QP_GOLD_BREAKOUT_POSITION_MANAGER_MQH

#include "../Core/Utils.mqh"
#include "../Config/Inputs.mqh"

//+------------------------------------------------------------------+
//|                     持仓保护与追踪止盈                           |
//+------------------------------------------------------------------+
/// @brief 遍历本策略持仓，并按盈利距离更新保本或追踪止损。
/// @note 使用实时 Bid/Ask 判断多空持仓盈利；只修改止损，不改变原止盈。
///       距当前价格过近或与现价差别小于一个 point 的修改会被跳过。
void ManageOpenPositions()
{
   MqlTick tick;

   if(!SymbolInfoTick(g_symbol, tick))
      return;

   double point = SymbolInfoDouble(g_symbol, SYMBOL_POINT);
   double minimum_stop_distance =
      MathMax(
         SymbolInfoInteger(g_symbol, SYMBOL_TRADE_STOPS_LEVEL) * point,
         point
      );

   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = PositionGetString(POSITION_SYMBOL);
      long magic    = PositionGetInteger(POSITION_MAGIC);

      if(symbol != g_symbol || (ulong)magic != InpMagicNumber)
         continue;

      long position_type =
         PositionGetInteger(POSITION_TYPE);

      double open_price =
         PositionGetDouble(POSITION_PRICE_OPEN);

      double current_sl =
         PositionGetDouble(POSITION_SL);

      double current_tp =
         PositionGetDouble(POSITION_TP);

      double new_sl = current_sl;
      bool need_modify = false;

      if(position_type == POSITION_TYPE_BUY)
      {
         double profit_distance = tick.bid - open_price;

         if(InpUseBreakEven &&
            profit_distance >= InpBreakEvenTriggerPrice)
         {
            double break_even_sl =
               open_price + InpBreakEvenLockPrice;

            if(current_sl == 0.0 ||
               break_even_sl > new_sl)
            {
               new_sl = break_even_sl;
               need_modify = true;
            }
         }

         if(InpUseTrailingStop &&
            profit_distance >= InpTrailingStartPrice)
         {
            double trailing_sl =
               tick.bid - InpTrailingDistancePrice;

            if((current_sl == 0.0 ||
                trailing_sl >= current_sl + InpTrailingStepPrice) &&
               trailing_sl > new_sl)
            {
               new_sl = trailing_sl;
               need_modify = true;
            }
         }

         new_sl = MathMin(
            new_sl,
            tick.bid - minimum_stop_distance
         );
      }
      else if(position_type == POSITION_TYPE_SELL)
      {
         double profit_distance = open_price - tick.ask;

         if(InpUseBreakEven &&
            profit_distance >= InpBreakEvenTriggerPrice)
         {
            double break_even_sl =
               open_price - InpBreakEvenLockPrice;

            if(current_sl == 0.0 ||
               break_even_sl < new_sl)
            {
               new_sl = break_even_sl;
               need_modify = true;
            }
         }

         if(InpUseTrailingStop &&
            profit_distance >= InpTrailingStartPrice)
         {
            double trailing_sl =
               tick.ask + InpTrailingDistancePrice;

            if((current_sl == 0.0 ||
                trailing_sl <= current_sl - InpTrailingStepPrice) &&
               (new_sl == 0.0 || trailing_sl < new_sl))
            {
               new_sl = trailing_sl;
               need_modify = true;
            }
         }

         new_sl = MathMax(
            new_sl,
            tick.ask + minimum_stop_distance
         );
      }

      if(!need_modify)
         continue;

      new_sl = NormalizePrice(new_sl);

      if(MathAbs(new_sl - current_sl) < point)
         continue;

      if(!trade.PositionModify(ticket, new_sl, current_tp))
      {
         Print(
            "修改保护止损失败，ticket=", ticket,
            "，retcode=", trade.ResultRetcode(),
            "，", trade.ResultRetcodeDescription()
         );
      }
   }
}
//+------------------------------------------------------------------+
#endif
