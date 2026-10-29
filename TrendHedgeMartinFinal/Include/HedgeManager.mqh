//+------------------------------------------------------------------+
//|                                                  HedgeManager.mqh |
//|     趋势对冲马丁最终版：普通对冲与反转拆解对冲的下单/平仓执行         |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __FINAL_HEDGE_MANAGER_MQH__
#define __FINAL_HEDGE_MANAGER_MQH__

#include "OrderManager.mqh"
#include "RiskManager.mqh"

/// @brief 对冲执行器：负责市价开对冲单、按注释平对冲单、逐层平旧仓。
class CHedgeManager {
private:
   string            m_symbol;      ///< 品种名称
   long              m_magic;       ///< 统一魔术码
   int               m_slippage;    ///< 最大滑点（点）
   CTrade            m_trade;       ///< 对冲交易对象

public:
   /// @brief 初始化对冲执行器。
   /// @param symbol 品种名称。
   /// @param magic 统一魔术码。
   /// @param slippage 最大滑点（点）。
   void              InitializeHedgeManager(const string symbol, const long magic, const int slippage);

   /// @brief 市价开一笔对冲单，并做权限与保证金校验。
   /// @param side 开仓方向。
   /// @param volume 请求手数（会归一化）。
   /// @param comment 订单注释（HEDGE_NORMAL 或 HEDGE_REVERSAL）。
   /// @return 开仓成功返回 true。
   bool              OpenHedge(const ENUM_SIDE side, const double volume, const string comment);

   /// @brief 平掉注释前缀匹配的全部对冲单。
   /// @param prefix 注释前缀。
   /// @return 成功平仓笔数。
   int               CloseByPrefix(const string prefix);

   /// @brief 平掉注释前缀匹配的全部对冲单并复查确认。
   /// @param prefix 注释前缀。
   /// @return 全部平仓且复查无残留返回 true；无该前缀持仓返回 true。
   bool              CloseByPrefixConfirmed(const string prefix);

   /// @brief 市价平掉指定旧方向最老的一层持仓并复查确认。
   /// @param side 旧方向。
   /// @return 平仓且复查持仓消失返回 true。
   bool              CloseOldestLayer(const ENUM_SIDE side);
};

//+------------------------------------------------------------------+
//| 初始化                                                             |
//+------------------------------------------------------------------+
   /// @brief 初始化对冲执行器。
   /// @param symbol 品种名称。
   /// @param magic 统一魔术码。
   /// @param slippage 最大滑点（点）。
void CHedgeManager::InitializeHedgeManager(const string symbol, const long magic, const int slippage) {
   m_symbol   = symbol;
   m_magic    = magic;
   m_slippage = slippage;

   m_trade.SetExpertMagicNumber(m_magic);
   m_trade.SetDeviationInPoints((ulong)m_slippage);
   m_trade.LogLevel(LOG_LEVEL_ERRORS);
}

//+------------------------------------------------------------------+
//| 开对冲单                                                            |
//+------------------------------------------------------------------+
   /// @brief 市价开一笔对冲单，并做权限与保证金校验。
   /// @param side 开仓方向。
   /// @param volume 请求手数（会归一化）。
   /// @param comment 订单注释（HEDGE_NORMAL 或 HEDGE_REVERSAL）。
   /// @return 开仓成功返回 true。
bool CHedgeManager::OpenHedge(const ENUM_SIDE side, const double volume, const string comment) {
   if(side == SIDE_NONE)
      return false;

   double lot = NormalizeVolume(m_symbol, volume);
   if(lot <= 0.0)
      return false;

   string reason = "";
   if(!CheckMarketAccess(m_symbol, reason))
      {
       PrintFormat("对冲未开仓 symbol=%s side=%s 原因=%s", m_symbol, (side == SIDE_LONG) ? "LONG" : "SHORT", reason);
       return false;
      }

   ENUM_POSITION_TYPE posType = (side == SIDE_LONG) ? POSITION_TYPE_BUY : POSITION_TYPE_SELL;
   if(!CheckDirectionAccess(m_symbol, posType, reason))
      {
       PrintFormat("对冲未开仓 symbol=%s side=%s 原因=%s", m_symbol, (side == SIDE_LONG) ? "LONG" : "SHORT", reason);
       return false;
      }

   double ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);
   double bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
   double price = (side == SIDE_LONG) ? ask : bid;

   ENUM_ORDER_TYPE orderType = (side == SIDE_LONG) ? ORDER_TYPE_BUY : ORDER_TYPE_SELL;
   if(!HasFreeMargin(m_symbol, orderType, lot, price))
      {
       PrintFormat("对冲未开仓 symbol=%s side=%s 原因=%s", m_symbol, (side == SIDE_LONG) ? "LONG" : "SHORT", "保证金不足或无法计算");
       return false;
      }

   m_trade.SetExpertMagicNumber(m_magic);
   ResetLastError();

   bool ok = false;
   if(side == SIDE_LONG)
      ok = m_trade.Buy(lot, m_symbol, price, 0.0, 0.0, comment);
   else
      ok = m_trade.Sell(lot, m_symbol, price, 0.0, 0.0, comment);

   uint retcode = m_trade.ResultRetcode();
   if(!ok || !IsTradeResultAccepted(retcode)) {
      PrintFormat("对冲开仓失败 side=%s volume=%.2f retcode=%u desc=%s",
                  (side == SIDE_LONG) ? "LONG" : "SHORT",
                  lot,
                  retcode,
                  m_trade.ResultRetcodeDescription());
      return false;
   }
   return true;
}

//+------------------------------------------------------------------+
//| 按前缀平对冲单                                                       |
//+------------------------------------------------------------------+
   /// @brief 平掉注释前缀匹配的全部对冲单。
   /// @param prefix 注释前缀。
   /// @return 成功平仓笔数。
int CHedgeManager::CloseByPrefix(const string prefix) {
   return ClosePositionsByPrefix(m_symbol, m_magic, prefix, m_trade);
}

//+------------------------------------------------------------------+
//| 按前缀平对冲单并复查确认                                             |
//+------------------------------------------------------------------+
   /// @brief 平掉注释前缀匹配的全部对冲单并复查确认。
   /// @param prefix 注释前缀。
   /// @return 全部平仓且复查无残留返回 true；无该前缀持仓返回 true。
bool CHedgeManager::CloseByPrefixConfirmed(const string prefix) {
   return ClosePositionsByPrefixConfirmed(m_symbol, m_magic, prefix, m_trade);
}

//+------------------------------------------------------------------+
//| 平最老一层旧仓并复查确认                                             |
//+------------------------------------------------------------------+
   /// @brief 市价平掉指定旧方向最老的一层持仓并复查确认。
   /// @param side 旧方向。
   /// @return 平仓且复查持仓消失返回 true。
bool CHedgeManager::CloseOldestLayer(const ENUM_SIDE side) {
   SPositionSnapshot list[];
   int count = CollectOldSidePositions(m_symbol, m_magic, side, list);
   if(count == 0)
      return false;

   int oldest = GetOldestIndex(list);
   if(oldest < 0)
      return false;

   SPositionSnapshot one[1];
   one[0] = list[oldest];
   return CloseTicketsConfirmed(m_symbol, m_magic, one, m_trade);
}

#endif
//+------------------------------------------------------------------+
