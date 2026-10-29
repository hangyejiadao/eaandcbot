//+------------------------------------------------------------------+
//|                                                  OrderManager.mqh |
//|  趋势对冲马丁最终版：按 Magic + Comment 分层的持仓查询与批量平仓       |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __FINAL_ORDER_MANAGER_MQH__
#define __FINAL_ORDER_MANAGER_MQH__

#include <Trade/Trade.mqh>
#include "Enums.mqh"
#include "RiskManager.mqh"

/// @brief 单个持仓快照，用于稳定遍历与批量平仓。
struct SPositionSnapshot
  {
   ulong              ticket;         ///< 持仓 ticket
   long               magic;          ///< 持仓魔术码
   ENUM_POSITION_TYPE type;           ///< 持仓方向
   double             volume;         ///< 持仓手数
   double             price_open;     ///< 开仓价
   double             profit;         ///< 浮动盈亏（账户货币）
   datetime           open_time;      ///< 开仓时间
   string             comment;        ///< 持仓注释（订单分类标识）
  };

/// @brief 收集指定 symbol 与 magic 下的全部持仓快照。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param list 输出：持仓快照数组（会先清空）。
/// @return 持仓数量。
int CollectPositionsByMagic(const string symbol, const long magic, SPositionSnapshot &list[]);

/// @brief 收集注释以指定前缀开头的持仓快照。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀，例如 "MARTIN_LONG"。
/// @param list 输出：持仓快照数组（会先清空）。
/// @return 持仓数量。
int CollectPositionsByCommentPrefix(const string symbol, const long magic, const string prefix, SPositionSnapshot &list[]);

/// @brief 收集旧方向（首单 + 马丁）持仓快照。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param side 旧方向。
/// @param list 输出：持仓快照数组（会先清空）。
/// @return 持仓数量。
int CollectOldSidePositions(const string symbol, const long magic, const ENUM_SIDE side, SPositionSnapshot &list[]);

/// @brief 统计注释前缀匹配的持仓数量。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @return 持仓数量。
int CountByCommentPrefix(const string symbol, const long magic, const string prefix);

/// @brief 获取注释前缀匹配组的总手数。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @param volume 输出：总手数。
/// @return 组内有持仓时返回 true。
bool GetGroupVolumeByPrefix(const string symbol, const long magic, const string prefix, double &volume);

/// @brief 获取注释前缀匹配组的浮动盈亏合计。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @param profit 输出：浮动盈亏合计。
/// @return 组内有持仓时返回 true。
bool GetGroupProfitByPrefix(const string symbol, const long magic, const string prefix, double &profit);

/// @brief 查找持仓快照数组中开仓时间最早的索引。
/// @param list 持仓快照数组。
/// @return 最早开仓单索引；空数组返回 -1。
int GetOldestIndex(const SPositionSnapshot &list[]);

/// @brief 按稳定 ticket 快照批量平仓，逐笔记录成功/失败。
/// @param list 持仓快照数组。
/// @param trade 交易对象引用。
/// @return 成功平仓笔数。
int CloseTickets(const SPositionSnapshot &list[], CTrade &trade);

/// @brief 平掉注释前缀匹配的全部持仓。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @param trade 交易对象引用。
/// @return 成功平仓笔数。
int ClosePositionsByPrefix(const string symbol, const long magic, const string prefix, CTrade &trade);

/// @brief 全平本 EA 全部持仓（同 magic）。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param trade 交易对象引用。
/// @return 成功平仓笔数。
int CloseAllEaPositions(const string symbol, const long magic, CTrade &trade);

/// @brief 复查快照中的持仓是否已全部消失（平仓确认用）。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param list 平仓前持仓快照数组。
/// @return 快照中全部 ticket 在当前持仓中均不存在返回 true；空快照返回 true。
bool TicketsAllClosed(const string symbol, const long magic, const SPositionSnapshot &list[]);

/// @brief 按快照批量平仓并复查全部持仓消失才算成功。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param list 持仓快照数组。
/// @param trade 交易对象引用。
/// @return 全部平仓且复查无残留返回 true；无持仓返回 true；任一笔失败或残留返回 false。
bool CloseTicketsConfirmed(const string symbol, const long magic, const SPositionSnapshot &list[], CTrade &trade);

/// @brief 平掉注释前缀匹配的全部持仓并复查确认。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @param trade 交易对象引用。
/// @return 全部平仓且复查无残留返回 true；无该前缀持仓返回 true。
bool ClosePositionsByPrefixConfirmed(const string symbol, const long magic, const string prefix, CTrade &trade);

/// @brief 全平本 EA 全部持仓（同 magic）并复查确认。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param trade 交易对象引用。
/// @return 全部平仓且复查无残留返回 true；无持仓返回 true。
bool CloseAllEaPositionsConfirmed(const string symbol, const long magic, CTrade &trade);

/// @brief 判断注释是否属于指定旧方向的首单或马丁单。
/// @param comment 持仓注释。
/// @param side 方向。
/// @return 属于旧方向持仓返回 true。
bool IsOldSideComment(const string comment, const ENUM_SIDE side);

//+------------------------------------------------------------------+
//| 内部实现：收集指定 magic 的持仓快照                                   |
//+------------------------------------------------------------------+
/// @brief 收集指定 symbol 与 magic 下的全部持仓快照。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param list 输出：持仓快照数组（会先清空）。
/// @return 持仓数量。
int CollectPositionsByMagic(const string symbol, const long magic, SPositionSnapshot &list[])
  {
   if(ArrayResize(list, 0) < 0)
      return 0;
   int total = PositionsTotal();
   for(int i = total - 1; i >= 0; --i)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != magic)
         continue;

      SPositionSnapshot snap;
      snap.ticket      = ticket;
      snap.magic       = magic;
      snap.type        = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      snap.volume      = PositionGetDouble(POSITION_VOLUME);
      snap.price_open  = PositionGetDouble(POSITION_PRICE_OPEN);
      snap.profit      = PositionGetDouble(POSITION_PROFIT);
      snap.open_time   = (datetime)PositionGetInteger(POSITION_TIME);
      snap.comment     = PositionGetString(POSITION_COMMENT);

      int n = ArraySize(list);
      if(ArrayResize(list, n + 1) < 0)
         return ArraySize(list);
      list[n] = snap;
     }
   return ArraySize(list);
  }

//+------------------------------------------------------------------+
//| 注释前缀过滤                                                        |
//+------------------------------------------------------------------+
/// @brief 收集注释以指定前缀开头的持仓快照。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀，例如 "MARTIN_LONG"。
/// @param list 输出：持仓快照数组（会先清空）。
/// @return 持仓数量。
int CollectPositionsByCommentPrefix(const string symbol, const long magic, const string prefix, SPositionSnapshot &list[])
  {
   if(ArrayResize(list, 0) < 0)
      return 0;
   int total = PositionsTotal();
   for(int i = total - 1; i >= 0; --i)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != magic)
         continue;

      string comment = PositionGetString(POSITION_COMMENT);
      if(StringFind(comment, prefix, 0) != 0)
         continue;

      SPositionSnapshot snap;
      snap.ticket      = ticket;
      snap.magic       = magic;
      snap.type        = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      snap.volume      = PositionGetDouble(POSITION_VOLUME);
      snap.price_open  = PositionGetDouble(POSITION_PRICE_OPEN);
      snap.profit      = PositionGetDouble(POSITION_PROFIT);
      snap.open_time   = (datetime)PositionGetInteger(POSITION_TIME);
      snap.comment     = comment;

      int n = ArraySize(list);
      if(ArrayResize(list, n + 1) < 0)
         return ArraySize(list);
      list[n] = snap;
     }
   return ArraySize(list);
  }

//+------------------------------------------------------------------+
//| 旧方向持仓判断                                                       |
//+------------------------------------------------------------------+
/// @brief 判断注释是否属于指定旧方向的首单或马丁单。
/// @param comment 持仓注释。
/// @param side 方向。
/// @return 属于旧方向持仓返回 true。
bool IsOldSideComment(const string comment, const ENUM_SIDE side)
  {
   if(side == SIDE_LONG)
      return StringFind(comment, COMMENT_INIT_LONG, 0) == 0 || StringFind(comment, COMMENT_MARTIN_LONG, 0) == 0;
   if(side == SIDE_SHORT)
      return StringFind(comment, COMMENT_INIT_SHORT, 0) == 0 || StringFind(comment, COMMENT_MARTIN_SHORT, 0) == 0;
   return false;
  }

//+------------------------------------------------------------------+
//| 收集旧方向持仓                                                       |
//+------------------------------------------------------------------+
/// @brief 收集旧方向（首单 + 马丁）持仓快照。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param side 旧方向。
/// @param list 输出：持仓快照数组（会先清空）。
/// @return 持仓数量。
int CollectOldSidePositions(const string symbol, const long magic, const ENUM_SIDE side, SPositionSnapshot &list[])
  {
   if(ArrayResize(list, 0) < 0)
      return 0;
   int total = PositionsTotal();
   for(int i = total - 1; i >= 0; --i)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != magic)
         continue;

      string comment = PositionGetString(POSITION_COMMENT);
      if(!IsOldSideComment(comment, side))
         continue;

      SPositionSnapshot snap;
      snap.ticket      = ticket;
      snap.magic       = magic;
      snap.type        = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      snap.volume      = PositionGetDouble(POSITION_VOLUME);
      snap.price_open  = PositionGetDouble(POSITION_PRICE_OPEN);
      snap.profit      = PositionGetDouble(POSITION_PROFIT);
      snap.open_time   = (datetime)PositionGetInteger(POSITION_TIME);
      snap.comment     = comment;

      int n = ArraySize(list);
      if(ArrayResize(list, n + 1) < 0)
         return ArraySize(list);
      list[n] = snap;
     }
   return ArraySize(list);
  }

//+------------------------------------------------------------------+
//| 前缀计数                                                           |
//+------------------------------------------------------------------+
/// @brief 统计注释前缀匹配的持仓数量。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @return 持仓数量。
int CountByCommentPrefix(const string symbol, const long magic, const string prefix)
  {
   SPositionSnapshot list[];
   CollectPositionsByCommentPrefix(symbol, magic, prefix, list);
   return ArraySize(list);
  }

//+------------------------------------------------------------------+
//| 前缀组总手数                                                        |
//+------------------------------------------------------------------+
/// @brief 获取注释前缀匹配组的总手数。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @param volume 输出：总手数。
/// @return 组内有持仓时返回 true。
bool GetGroupVolumeByPrefix(const string symbol, const long magic, const string prefix, double &volume)
  {
   volume = 0.0;
   SPositionSnapshot list[];
   int count = CollectPositionsByCommentPrefix(symbol, magic, prefix, list);
   if(count == 0)
      return false;

   for(int i = 0; i < count; ++i)
      volume += list[i].volume;
   return volume > 0.0;
  }

//+------------------------------------------------------------------+
//| 前缀组浮动盈亏                                                      |
//+------------------------------------------------------------------+
/// @brief 获取注释前缀匹配组的浮动盈亏合计。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @param profit 输出：浮动盈亏合计。
/// @return 组内有持仓时返回 true。
bool GetGroupProfitByPrefix(const string symbol, const long magic, const string prefix, double &profit)
  {
   profit = 0.0;
   SPositionSnapshot list[];
   int count = CollectPositionsByCommentPrefix(symbol, magic, prefix, list);
   if(count == 0)
      return false;

   for(int i = 0; i < count; ++i)
      profit += list[i].profit;
   return true;
  }

//+------------------------------------------------------------------+
//| 最早开仓索引                                                        |
//+------------------------------------------------------------------+
/// @brief 查找持仓快照数组中开仓时间最早的索引。
/// @param list 持仓快照数组。
/// @return 最早开仓单索引；空数组返回 -1。
int GetOldestIndex(const SPositionSnapshot &list[])
  {
   int count = ArraySize(list);
   if(count == 0)
      return -1;

   int oldest = 0;
   for(int i = 1; i < count; ++i)
     {
      if(list[i].open_time < list[oldest].open_time)
         oldest = i;
     }
   return oldest;
  }

//+------------------------------------------------------------------+
//| 批量平仓                                                            |
//+------------------------------------------------------------------+
/// @brief 按稳定 ticket 快照批量平仓，逐笔记录成功/失败。
/// @param list 持仓快照数组。
/// @param trade 交易对象引用。
/// @return 成功平仓笔数。
int CloseTickets(const SPositionSnapshot &list[], CTrade &trade)
  {
   int closed = 0;
   int count = ArraySize(list);
   for(int i = count - 1; i >= 0; --i)
     {
      if(list[i].ticket == 0)
         continue;

      ResetLastError();
      bool closeOk = trade.PositionClose(list[i].ticket);
      uint retcode = trade.ResultRetcode();
      if(closeOk && IsTradeResultAccepted(retcode))
        {
         closed++;
         PrintFormat("平仓成功 ticket=%I64u comment=%s", list[i].ticket, list[i].comment);
        }
      else
        {
         PrintFormat("平仓失败 ticket=%I64u retcode=%u desc=%s comment=%s",
                     list[i].ticket,
                     trade.ResultRetcode(),
                     trade.ResultRetcodeDescription(),
                     list[i].comment);
        }
     }
   return closed;
  }

//+------------------------------------------------------------------+
//| 按前缀平仓                                                          |
//+------------------------------------------------------------------+
/// @brief 平掉注释前缀匹配的全部持仓。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param prefix 注释前缀。
/// @param trade 交易对象引用。
/// @return 成功平仓笔数。
int ClosePositionsByPrefix(const string symbol, const long magic, const string prefix, CTrade &trade)
  {
   SPositionSnapshot list[];
   CollectPositionsByCommentPrefix(symbol, magic, prefix, list);
   return CloseTickets(list, trade);
  }

//+------------------------------------------------------------------+
//| 全平本 EA 持仓                                                      |
//+------------------------------------------------------------------+
/// @brief 全平本 EA 全部持仓（同 magic）。
/// @param symbol 品种名称。
/// @param magic 魔术码。
/// @param trade 交易对象引用。
/// @return 成功平仓笔数。
int CloseAllEaPositions(const string symbol, const long magic, CTrade &trade)
  {
   SPositionSnapshot list[];
   CollectPositionsByMagic(symbol, magic, list);
   return CloseTickets(list, trade);
  }

//+------------------------------------------------------------------+
//| 平仓复查确认                                                        |
//+------------------------------------------------------------------+
   /// @brief 复查快照中的持仓是否已全部消失（平仓确认用）。
   /// @param symbol 品种名称。
   /// @param magic 魔术码。
   /// @param list 平仓前持仓快照数组。
   /// @return 快照中全部 ticket 在当前持仓中均不存在返回 true；空快照返回 true。
   /// @note 仅凭成交回报（retcode）不足以确认：部分平仓会保留同 ticket 持仓，休市/断线时回报也可能滞后，
   ///       故以重新扫描持仓、逐 ticket 比对消失为准。
bool TicketsAllClosed(const string symbol, const long magic, const SPositionSnapshot &list[])
  {
   int count = ArraySize(list);
   if(count == 0)
      return true;

   SPositionSnapshot current[];
   CollectPositionsByMagic(symbol, magic, current);
   int currentCount = ArraySize(current);
   for(int i = 0; i < count; ++i)
     {
      if(list[i].ticket == 0)
         continue;
      for(int j = 0; j < currentCount; ++j)
        {
         if(current[j].ticket == list[i].ticket)
            return false;
        }
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 按快照批量平仓并复查确认                                             |
//+------------------------------------------------------------------+
   /// @brief 按快照批量平仓并复查全部持仓消失才算成功。
   /// @param symbol 品种名称。
   /// @param magic 魔术码。
   /// @param list 持仓快照数组。
   /// @param trade 交易对象引用。
   /// @return 全部平仓且复查无残留返回 true；无持仓返回 true；任一笔失败或残留返回 false。
bool CloseTicketsConfirmed(const string symbol, const long magic, const SPositionSnapshot &list[], CTrade &trade)
  {
   int count = ArraySize(list);
   if(count == 0)
      return true;

   int closed = CloseTickets(list, trade);
   if(closed != count)
     {
      PrintFormat("平仓确认失败：请求=%d 成功=%d，存在未平仓位。", count, closed);
      return false;
     }
   if(!TicketsAllClosed(symbol, magic, list))
     {
      PrintFormat("平仓确认失败：成交回报成功但复查仍有残留持仓。");
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 按前缀平仓并复查确认                                                 |
//+------------------------------------------------------------------+
   /// @brief 平掉注释前缀匹配的全部持仓并复查确认。
   /// @param symbol 品种名称。
   /// @param magic 魔术码。
   /// @param prefix 注释前缀。
   /// @param trade 交易对象引用。
   /// @return 全部平仓且复查无残留返回 true；无该前缀持仓返回 true。
bool ClosePositionsByPrefixConfirmed(const string symbol, const long magic, const string prefix, CTrade &trade)
  {
   SPositionSnapshot list[];
   CollectPositionsByCommentPrefix(symbol, magic, prefix, list);
   return CloseTicketsConfirmed(symbol, magic, list, trade);
  }

//+------------------------------------------------------------------+
//| 全平本 EA 持仓并复查确认                                             |
//+------------------------------------------------------------------+
   /// @brief 全平本 EA 全部持仓（同 magic）并复查确认。
   /// @param symbol 品种名称。
   /// @param magic 魔术码。
   /// @param trade 交易对象引用。
   /// @return 全部平仓且复查无残留返回 true；无持仓返回 true。
bool CloseAllEaPositionsConfirmed(const string symbol, const long magic, CTrade &trade)
  {
   SPositionSnapshot list[];
   CollectPositionsByMagic(symbol, magic, list);
   return CloseTicketsConfirmed(symbol, magic, list, trade);
  }

#endif