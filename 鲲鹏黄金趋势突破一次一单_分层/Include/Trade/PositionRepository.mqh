#ifndef QP_GOLD_BREAKOUT_POSITION_REPOSITORY_MQH
#define QP_GOLD_BREAKOUT_POSITION_REPOSITORY_MQH

#include "../Config/Inputs.mqh"
#include "../Core/Globals.mqh"

//+------------------------------------------------------------------+
//|                       持仓查询与批量平仓                         |
//+------------------------------------------------------------------+
/// @brief 判断当前是否存在与交易品种和魔术号匹配的策略持仓。
/// @return 存在匹配持仓时返回 true，否则返回 false。
bool HasStrategyPosition()
{
   int total = PositionsTotal();

   for(int i = 0; i < total; i++)
   {
      ulong ticket = PositionGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = PositionGetString(POSITION_SYMBOL);
      long magic    = PositionGetInteger(POSITION_MAGIC);

      if(symbol == g_symbol && (ulong)magic == InpMagicNumber)
         return(true);
   }

   return(false);
}

/// @brief 先生成策略持仓 ticket 快照，再逐笔平掉全部匹配持仓。
/// @note 平仓会改变持仓集合，因此不能在遍历实时持仓索引的同时执行平仓。
void CloseAllStrategyPositions()
{
   ulong tickets[];
   int total = PositionsTotal();

   for(int i = 0; i < total; i++)
   {
      ulong ticket = PositionGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = PositionGetString(POSITION_SYMBOL);
      long magic    = PositionGetInteger(POSITION_MAGIC);

      if(symbol != g_symbol || (ulong)magic != InpMagicNumber)
         continue;

      int size = ArraySize(tickets);
      ArrayResize(tickets, size + 1);
      tickets[size] = ticket;
   }

   for(int i = 0; i < ArraySize(tickets); i++)
   {
      ulong ticket = tickets[i];

      if(!trade.PositionClose(ticket))
      {
         Print(
            "风控平仓失败，ticket=", ticket,
            "，retcode=", trade.ResultRetcode(),
            "，", trade.ResultRetcodeDescription()
         );
      }
   }
}
//+------------------------------------------------------------------+
#endif
