//+------------------------------------------------------------------+
//|                                                 PositionHelper.mqh |
//|       趋势对冲马丁 EA：按 magic 过滤的持仓查询与批量平仓辅助函数       |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __POSITION_HELPER_MQH__
#define __POSITION_HELPER_MQH__

#include <Trade/Trade.mqh>

/// @brief 单个持仓快照，用于稳定遍历与批量平仓。
struct SPositionSnapshot
  {
   ulong              ticket;         ///< 持仓 ticket（交易单号）
   long               magic;          ///< 持仓魔术码
   ENUM_POSITION_TYPE type;           ///< 持仓方向：POSITION_TYPE_BUY / POSITION_TYPE_SELL
   double             volume;         ///< 持仓手数
   double             price_open;     ///< 开仓价
   double             price_current;  ///< 当前参考价（多单用 Bid，空单用 Ask）
   double             profit;         ///< 浮动盈亏（账户货币）
   datetime           open_time;      ///< 开仓时间
  };

/// @brief 收集指定 symbol 与 magic 下的全部持仓快照（不区分方向）。
/// @param symbol 品种名称。
/// @param magic 需要过滤的魔术码。
/// @param list 输出：持仓快照数组（函数会先清空）。
/// @return 收集到的持仓数量。
int CollectPositionsByMagic(const string symbol, const long magic, SPositionSnapshot &list[]);

/// @brief 收集指定 symbol、magic 与方向下的持仓快照。
/// @param symbol 品种名称。
/// @param magic 需要过滤的魔术码。
/// @param type 需要过滤的持仓方向。
/// @param list 输出：持仓快照数组（函数会先清空）。
/// @return 收集到的持仓数量。
int CollectPositionsByMagicDirection(const string symbol, const long magic, const ENUM_POSITION_TYPE type, SPositionSnapshot &list[]);

/// @brief 收集本 EA 全部持仓（magicBase 与 magicBase+1 均属于本 EA）。
/// @param symbol 品种名称。
/// @param magicBase 主趋势组魔术码。
/// @param list 输出：持仓快照数组（函数会先清空）。
/// @return 收集到的持仓数量。
int CollectAllEaPositions(const string symbol, const long magicBase, SPositionSnapshot &list[]);

/// @brief 统计指定 symbol、magic 与方向下的持仓数量。
/// @param symbol 品种名称。
/// @param magic 需要过滤的魔术码。
/// @param type 需要过滤的持仓方向。
/// @return 持仓数量。
int CountPositions(const string symbol, const long magic, const ENUM_POSITION_TYPE type);

/// @brief 获取指定组的总手数。
/// @param symbol 品种名称。
/// @param magic 需要过滤的魔术码。
/// @param type 需要过滤的持仓方向。
/// @param volume 输出：总手数。
/// @return 组内有持仓且总手数大于 0 时返回 true。
bool GetGroupTotalVolume(const string symbol, const long magic, const ENUM_POSITION_TYPE type, double &volume);

/// @brief 获取指定组的手数加权平均开仓价。
/// @param symbol 品种名称。
/// @param magic 需要过滤的魔术码。
/// @param type 需要过滤的持仓方向。
/// @param avgPrice 输出：加权平均开仓价。
/// @return 组内有持仓且总手数大于 0 时返回 true。
bool GetGroupAverageOpenPrice(const string symbol, const long magic, const ENUM_POSITION_TYPE type, double &avgPrice);

/// @brief 获取指定组距当前价格最远的开仓价（多单取最低价，空单取最高价）。
/// @param symbol 品种名称。
/// @param magic 需要过滤的魔术码。
/// @param type 需要过滤的持仓方向。
/// @param price 输出：最远开仓价。
/// @return 组内有持仓时返回 true。
bool GetGroupFarthestOpenPrice(const string symbol, const long magic, const ENUM_POSITION_TYPE type, double &price);

/// @brief 获取指定组的浮动盈亏合计（账户货币）。
/// @param symbol 品种名称。
/// @param magic 需要过滤的魔术码。
/// @param type 需要过滤的持仓方向。
/// @param profit 输出：浮动盈亏合计。
/// @return 组内有持仓时返回 true。
bool GetGroupFloatingProfit(const string symbol, const long magic, const ENUM_POSITION_TYPE type, double &profit);

/// @brief 查找持仓快照数组中开仓时间最早的索引。
/// @param list 持仓快照数组。
/// @return 最早开仓单的索引；数组为空时返回 -1。
int GetOldestIndex(const SPositionSnapshot &list[]);

/// @brief 查找持仓快照数组中开仓时间最晚的索引。
/// @param list 持仓快照数组。
/// @return 最晚开仓单的索引；数组为空时返回 -1。
int GetNewestIndex(const SPositionSnapshot &list[]);

/// @brief 按稳定 ticket 快照批量平仓，逐笔记录成功与失败。
/// @param list 待平仓的持仓快照数组。
/// @param trade 用于执行平仓的 CTrade 交易对象引用。
/// @return 成功平仓的笔数。
int ClosePositionTickets(const SPositionSnapshot &list[], CTrade &trade);

/// @brief 全平本 EA 全部持仓（magicBase 与 magicBase+1）。
/// @param symbol 品种名称。
/// @param magicBase 主趋势组魔术码。
/// @param trade 用于执行平仓的 CTrade 交易对象引用。
/// @return 成功平仓的笔数。
int CloseAllEaPositions(const string symbol, const long magicBase, CTrade &trade);

/// @brief 获取本 EA 指定方向的总手数（统计 magicBase 与 magicBase+1）。
/// @param symbol 品种名称。
/// @param magicBase 主趋势组魔术码。
/// @param type 需要统计的持仓方向。
/// @return 该方向总手数。
double GetDirectionVolume(const string symbol, const long magicBase, const ENUM_POSITION_TYPE type);

//+------------------------------------------------------------------+
//| 内部实现：按过滤条件收集持仓快照                                     |
//+------------------------------------------------------------------+

/// @brief 内部实现：按 symbol、magic 以及可选方向过滤收集持仓快照。
/// @param symbol 品种名称。
/// @param magic 需要过滤的魔术码。
/// @param list 输出：持仓快照数组。
/// @param filterByType true 时按方向过滤，false 时不区分方向。
/// @param type filterByType 为 true 时使用的方向过滤条件。
/// @return 收集到的持仓数量。
int CollectPositionsInternal(const string symbol, const long magic, SPositionSnapshot &list[], const bool filterByType, const ENUM_POSITION_TYPE type)
  {
   ArrayResize(list, 0);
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

      ENUM_POSITION_TYPE posType = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      if(filterByType && posType != type)
         continue;

      SPositionSnapshot snap;
      snap.ticket        = ticket;
      snap.magic         = magic;
      snap.type          = posType;
      snap.volume        = PositionGetDouble(POSITION_VOLUME);
      snap.price_open    = PositionGetDouble(POSITION_PRICE_OPEN);
      snap.price_current = PositionGetDouble(POSITION_PRICE_CURRENT);
      snap.profit        = PositionGetDouble(POSITION_PROFIT);
      snap.open_time     = (datetime)PositionGetInteger(POSITION_TIME);

      int n = ArraySize(list);
      ArrayResize(list, n + 1);
      list[n] = snap;
     }
   return ArraySize(list);
  }

//+------------------------------------------------------------------+
//| 按 magic 收集（不区分方向）                                        |
//+------------------------------------------------------------------+
int CollectPositionsByMagic(const string symbol, const long magic, SPositionSnapshot &list[])
  {
   return CollectPositionsInternal(symbol, magic, list, false, POSITION_TYPE_BUY);
  }

//+------------------------------------------------------------------+
//| 按 magic + 方向收集                                                |
//+------------------------------------------------------------------+
int CollectPositionsByMagicDirection(const string symbol, const long magic, const ENUM_POSITION_TYPE type, SPositionSnapshot &list[])
  {
   return CollectPositionsInternal(symbol, magic, list, true, type);
  }

//+------------------------------------------------------------------+
//| 收集本 EA 全部持仓                                                 |
//+------------------------------------------------------------------+
int CollectAllEaPositions(const string symbol, const long magicBase, SPositionSnapshot &list[])
  {
   ArrayResize(list, 0);
   int total = PositionsTotal();
   for(int i = total - 1; i >= 0; --i)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != symbol)
         continue;

      long magic = PositionGetInteger(POSITION_MAGIC);
      if(magic != magicBase && magic != magicBase + 1)
         continue;

      SPositionSnapshot snap;
      snap.ticket        = ticket;
      snap.magic         = magic;
      snap.type          = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      snap.volume        = PositionGetDouble(POSITION_VOLUME);
      snap.price_open    = PositionGetDouble(POSITION_PRICE_OPEN);
      snap.price_current = PositionGetDouble(POSITION_PRICE_CURRENT);
      snap.profit        = PositionGetDouble(POSITION_PROFIT);
      snap.open_time     = (datetime)PositionGetInteger(POSITION_TIME);

      int n = ArraySize(list);
      ArrayResize(list, n + 1);
      list[n] = snap;
     }
   return ArraySize(list);
  }

//+------------------------------------------------------------------+
//| 统计持仓数量                                                       |
//+------------------------------------------------------------------+
int CountPositions(const string symbol, const long magic, const ENUM_POSITION_TYPE type)
  {
   SPositionSnapshot list[];
   CollectPositionsByMagicDirection(symbol, magic, type, list);
   return ArraySize(list);
  }

//+------------------------------------------------------------------+
//| 组总手数                                                           |
//+------------------------------------------------------------------+
bool GetGroupTotalVolume(const string symbol, const long magic, const ENUM_POSITION_TYPE type, double &volume)
  {
   volume = 0.0;
   SPositionSnapshot list[];
   int count = CollectPositionsByMagicDirection(symbol, magic, type, list);
   if(count == 0)
      return false;

   for(int i = 0; i < count; ++i)
      volume += list[i].volume;

   return volume > 0.0;
  }

//+------------------------------------------------------------------+
//| 组加权平均开仓价                                                    |
//+------------------------------------------------------------------+
bool GetGroupAverageOpenPrice(const string symbol, const long magic, const ENUM_POSITION_TYPE type, double &avgPrice)
  {
   avgPrice = 0.0;
   SPositionSnapshot list[];
   int count = CollectPositionsByMagicDirection(symbol, magic, type, list);
   if(count == 0)
      return false;

   double totalVolume = 0.0;
   double volumePrice = 0.0;
   for(int i = 0; i < count; ++i)
     {
      totalVolume += list[i].volume;
      volumePrice += list[i].volume * list[i].price_open;
     }

   if(totalVolume <= 0.0)
      return false;

   avgPrice = volumePrice / totalVolume;
   return true;
  }

//+------------------------------------------------------------------+
//| 组最远开仓价                                                       |
//+------------------------------------------------------------------+
bool GetGroupFarthestOpenPrice(const string symbol, const long magic, const ENUM_POSITION_TYPE type, double &price)
  {
   price = 0.0;
   SPositionSnapshot list[];
   int count = CollectPositionsByMagicDirection(symbol, magic, type, list);
   if(count == 0)
      return false;

   price = list[0].price_open;
   for(int i = 1; i < count; ++i)
     {
      if(type == POSITION_TYPE_BUY && list[i].price_open < price)
         price = list[i].price_open;
      else if(type == POSITION_TYPE_SELL && list[i].price_open > price)
         price = list[i].price_open;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 组浮动盈亏合计                                                     |
//+------------------------------------------------------------------+
bool GetGroupFloatingProfit(const string symbol, const long magic, const ENUM_POSITION_TYPE type, double &profit)
  {
   profit = 0.0;
   SPositionSnapshot list[];
   int count = CollectPositionsByMagicDirection(symbol, magic, type, list);
   if(count == 0)
      return false;

   for(int i = 0; i < count; ++i)
      profit += list[i].profit;
   return true;
  }

//+------------------------------------------------------------------+
//| 最早开仓索引                                                       |
//+------------------------------------------------------------------+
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
//| 最晚开仓索引                                                       |
//+------------------------------------------------------------------+
int GetNewestIndex(const SPositionSnapshot &list[])
  {
   int count = ArraySize(list);
   if(count == 0)
      return -1;

   int newest = 0;
   for(int i = 1; i < count; ++i)
     {
      if(list[i].open_time > list[newest].open_time)
         newest = i;
     }
   return newest;
  }

//+------------------------------------------------------------------+
//| 批量平仓（稳定 ticket 快照）                                       |
//+------------------------------------------------------------------+
int ClosePositionTickets(const SPositionSnapshot &list[], CTrade &trade)
  {
   int closed = 0;
   int count = ArraySize(list);
   for(int i = count - 1; i >= 0; --i)
     {
      if(list[i].ticket == 0)
         continue;

      ResetLastError();
      if(trade.PositionClose(list[i].ticket))
        {
         closed++;
        }
      else
        {
         uint retcode = trade.ResultRetcode();
         PrintFormat("平仓失败 ticket=%I64u retcode=%u desc=%s",
                     list[i].ticket,
                     retcode,
                     trade.ResultRetcodeDescription());
        }
     }
   return closed;
  }

//+------------------------------------------------------------------+
//| 全平本 EA 持仓                                                     |
//+------------------------------------------------------------------+
int CloseAllEaPositions(const string symbol, const long magicBase, CTrade &trade)
  {
   SPositionSnapshot list[];
   CollectAllEaPositions(symbol, magicBase, list);
   return ClosePositionTickets(list, trade);
  }

//+------------------------------------------------------------------+
//| 本 EA 指定方向总手数（主组 + 对冲组）                               |
//+------------------------------------------------------------------+
double GetDirectionVolume(const string symbol, const long magicBase, const ENUM_POSITION_TYPE type)
  {
   double volume = 0.0;
   int total = PositionsTotal();
   for(int i = total - 1; i >= 0; --i)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != symbol)
         continue;

      long magic = PositionGetInteger(POSITION_MAGIC);
      if(magic != magicBase && magic != magicBase + 1)
         continue;
      if((ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE) != type)
         continue;

      volume += PositionGetDouble(POSITION_VOLUME);
     }
   return volume;
  }

#endif