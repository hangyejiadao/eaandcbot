//+------------------------------------------------------------------+
//|                                                   HedgeManager.mqh |
//|     趋势对冲马丁 EA：同向首尾对冲 / 趋势反转锁仓 / 权益锁仓          |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __HEDGE_MANAGER_MQH__
#define __HEDGE_MANAGER_MQH__

#include "PositionHelper.mqh"
#include "RiskManager.mqh"

/// @brief 对冲管理器：实现三种可选对冲模式，默认全部关闭。
class CHedgeManager
  {
private:
   string            m_symbol;           ///< 品种名称
   long              m_magicTrend;       ///< 主趋势组魔术码
   long              m_magicHedge;       ///< 对冲组魔术码（magicTrend + 1）
   double            m_baseLot;          ///< 首单手数（首尾对冲小单使用）
   int               m_hedgeStartOrder;  ///< 首尾对冲起始单数
   bool              m_enableHeadToTail; ///< 是否启用同向首尾对冲
   bool              m_enableTrendReverse;///< 是否启用趋势反转锁仓
   bool              m_enableEquityLock; ///< 是否启用权益锁仓
   double            m_equityLockPercent;///< 权益锁仓触发浮亏比例（%）
   bool              m_equityLocked;     ///< 是否已执行静态权益锁仓
   CTrade            m_trade;            ///< 对冲交易对象

   /// @brief 获取反向持仓类型。
   /// @param type 原始方向。
   /// @return 反向持仓类型。
   ENUM_POSITION_TYPE OppositeDir(const ENUM_POSITION_TYPE type);

   /// @brief 以市价开一笔对冲/锁仓单，并做权限与保证金校验。
   /// @param type 开仓方向。
   /// @param volume 请求手数（会归一化）。
   /// @param comment 订单注释。
   /// @return 开仓成功返回 true。
   bool              OpenMarket(const ENUM_POSITION_TYPE type, const double volume, const string comment);

   /// @brief 尝试对指定主组方向执行“首单 + 最新反向对冲单”配对平仓。
   /// @param groupDir 主趋势组方向。
   void              TryPairClose(const ENUM_POSITION_TYPE groupDir);

   /// @brief 尝试对指定主组方向的锁仓组合执行净额 ≥ 0 解锁平仓。
   /// @param groupDir 主趋势组方向。
   void              TryUnlockLockedGroup(const ENUM_POSITION_TYPE groupDir);

public:
   /// @brief 初始化对冲管理器。
   /// @param symbol 品种名称。
   /// @param magicBase 主趋势组魔术码（对冲组自动使用 magicBase+1）。
   /// @param baseLot 首单手数。
   /// @param hedgeStartOrder 首尾对冲起始单数。
   /// @param enableHeadToTail 是否启用同向首尾对冲。
   /// @param enableTrendReverse 是否启用趋势反转锁仓。
   /// @param enableEquityLock 是否启用权益锁仓。
   /// @param equityLockPercent 权益锁仓触发浮亏比例（%）。
   /// @param slippage 最大滑点（点）。
   void              Init(const string symbol,
                          const long magicBase,
                          const double baseLot,
                          const int hedgeStartOrder,
                          const bool enableHeadToTail,
                          const bool enableTrendReverse,
                          const bool enableEquityLock,
                          const double equityLockPercent,
                          const int slippage);

   /// @brief 首尾对冲：在新增同向单后按阈值补开一笔反向小单。
   /// @param groupDir 刚加仓的主趋势组方向。
   void              OnHeadToTailAfterAdd(const ENUM_POSITION_TYPE groupDir);

   /// @brief 每 tick 检查首尾对冲配对平仓条件（最老主单 + 最新反向小单净额 ≥ 0）。
   void              ManageHeadToTailPairs();

   /// @brief 趋势反转：趋势方向翻转时对原趋势组开反向锁仓单。
   /// @param prevTrend 上一次趋势信号。
   /// @param newTrend 本次趋势信号。
   void              OnTrendChanged(const ENUM_TREND_SIGNAL prevTrend, const ENUM_TREND_SIGNAL newTrend);

   /// @brief 每 tick 检查趋势反转锁仓是否满足净额 ≥ 0 解锁条件。
   void              ManageTrendReverseLock();

   /// @brief 权益锁仓：浮亏达到阈值后把 EA 净敞口归零（静态锁仓）。
   /// @param floatingDrawdownPercent 当前浮亏比例（%）。
   void              ManageEquityLock(const double floatingDrawdownPercent);

   /// @brief 风控全平后复位静态锁仓状态，允许下个交易日重新评估。
   void              ResetEquityLock();
  };

//+------------------------------------------------------------------+
//| 反向持仓类型                                                        |
//+------------------------------------------------------------------+
ENUM_POSITION_TYPE CHedgeManager::OppositeDir(const ENUM_POSITION_TYPE type)
  {
   return (type == POSITION_TYPE_BUY) ? POSITION_TYPE_SELL : POSITION_TYPE_BUY;
  }

//+------------------------------------------------------------------+
//| 初始化                                                             |
//+------------------------------------------------------------------+
void CHedgeManager::Init(const string symbol,
                         const long magicBase,
                         const double baseLot,
                         const int hedgeStartOrder,
                         const bool enableHeadToTail,
                         const bool enableTrendReverse,
                         const bool enableEquityLock,
                         const double equityLockPercent,
                         const int slippage)
  {
   m_symbol            = symbol;
   m_magicTrend        = magicBase;
   m_magicHedge        = magicBase + 1;
   m_baseLot           = baseLot;
   m_hedgeStartOrder   = hedgeStartOrder;
   m_enableHeadToTail  = enableHeadToTail;
   m_enableTrendReverse = enableTrendReverse;
   m_enableEquityLock  = enableEquityLock;
   m_equityLockPercent = equityLockPercent;
   m_equityLocked      = false;

   m_trade.SetExpertMagicNumber(m_magicHedge);
   m_trade.SetDeviationInPoints((ulong)slippage);
   m_trade.LogLevel(LOG_LEVEL_ERRORS);
  }

//+------------------------------------------------------------------+
//| 市价开对冲单                                                        |
//+------------------------------------------------------------------+
bool CHedgeManager::OpenMarket(const ENUM_POSITION_TYPE type, const double volume, const string comment)
  {
   double lot = NormalizeVolume(m_symbol, volume);
   if(lot <= 0.0)
      return false;

   string reason = "";
   if(!CheckMarketAccess(m_symbol, reason) || !CheckDirectionAccess(m_symbol, type, reason))
      return false;

   double ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);
   double bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
   double price = (type == POSITION_TYPE_BUY) ? ask : bid;

   ENUM_ORDER_TYPE orderType = (type == POSITION_TYPE_BUY) ? ORDER_TYPE_BUY : ORDER_TYPE_SELL;
   if(!HasFreeMargin(m_symbol, orderType, lot, price))
      return false;

   m_trade.SetExpertMagicNumber(m_magicHedge);
   ResetLastError();

   bool ok = false;
   if(type == POSITION_TYPE_BUY)
      ok = m_trade.Buy(lot, m_symbol, price, 0.0, 0.0, comment);
   else
      ok = m_trade.Sell(lot, m_symbol, price, 0.0, 0.0, comment);

   if(!ok)
     {
      PrintFormat("对冲开仓失败 type=%s volume=%.2f retcode=%u desc=%s",
                  (type == POSITION_TYPE_BUY) ? "BUY" : "SELL",
                  lot,
                  m_trade.ResultRetcode(),
                  m_trade.ResultRetcodeDescription());
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 首尾对冲：新增同向单后补反向小单                                    |
//+------------------------------------------------------------------+
void CHedgeManager::OnHeadToTailAfterAdd(const ENUM_POSITION_TYPE groupDir)
  {
   if(!m_enableHeadToTail)
      return;

   int count = CountPositions(m_symbol, m_magicTrend, groupDir);
   if(count < m_hedgeStartOrder)
      return;

   ENUM_POSITION_TYPE hedgeDir = OppositeDir(groupDir);
   OpenMarket(hedgeDir, m_baseLot, "HeadToTailHedge");
  }

//+------------------------------------------------------------------+
//| 首尾对冲配对平仓检查                                                 |
//+------------------------------------------------------------------+
void CHedgeManager::ManageHeadToTailPairs()
  {
   if(!m_enableHeadToTail)
      return;

   TryPairClose(POSITION_TYPE_BUY);
   TryPairClose(POSITION_TYPE_SELL);
  }

//+------------------------------------------------------------------+
//| 尝试配对平仓                                                        |
//+------------------------------------------------------------------+
void CHedgeManager::TryPairClose(const ENUM_POSITION_TYPE groupDir)
  {
   SPositionSnapshot group[];
   SPositionSnapshot hedge[];

   int groupCount = CollectPositionsByMagicDirection(m_symbol, m_magicTrend, groupDir, group);
   int hedgeCount = CollectPositionsByMagicDirection(m_symbol, m_magicHedge, OppositeDir(groupDir), hedge);
   if(groupCount == 0 || hedgeCount == 0)
      return;

   int oldest = GetOldestIndex(group);
   int newest = GetNewestIndex(hedge);
   if(oldest < 0 || newest < 0)
      return;

   double net = group[oldest].profit + hedge[newest].profit;
   if(net >= 0.0)
     {
      SPositionSnapshot toClose[2];
      toClose[0] = group[oldest];
      toClose[1] = hedge[newest];
      ClosePositionTickets(toClose, m_trade);
     }
  }

//+------------------------------------------------------------------+
//| 趋势反转：开锁仓单                                                   |
//+------------------------------------------------------------------+
void CHedgeManager::OnTrendChanged(const ENUM_TREND_SIGNAL prevTrend, const ENUM_TREND_SIGNAL newTrend)
  {
   if(!m_enableTrendReverse)
      return;
   if(prevTrend == TREND_NONE || newTrend == TREND_NONE || prevTrend == newTrend)
      return;

   ENUM_POSITION_TYPE groupDir = (prevTrend == TREND_BULLISH) ? POSITION_TYPE_BUY : POSITION_TYPE_SELL;
   ENUM_POSITION_TYPE lockDir  = OppositeDir(groupDir);

   if(CountPositions(m_symbol, m_magicHedge, lockDir) > 0)
      return;

   double groupVolume = 0.0;
   if(!GetGroupTotalVolume(m_symbol, m_magicTrend, groupDir, groupVolume) || groupVolume <= 0.0)
      return;

   OpenMarket(lockDir, groupVolume, "TrendReverseLock");
  }

//+------------------------------------------------------------------+
//| 趋势反转锁仓解锁检查                                                 |
//+------------------------------------------------------------------+
void CHedgeManager::ManageTrendReverseLock()
  {
   if(!m_enableTrendReverse)
      return;

   TryUnlockLockedGroup(POSITION_TYPE_BUY);
   TryUnlockLockedGroup(POSITION_TYPE_SELL);
  }

//+------------------------------------------------------------------+
//| 尝试净额解锁                                                        |
//+------------------------------------------------------------------+
void CHedgeManager::TryUnlockLockedGroup(const ENUM_POSITION_TYPE groupDir)
  {
   SPositionSnapshot group[];
   SPositionSnapshot lock[];

   int groupCount = CollectPositionsByMagicDirection(m_symbol, m_magicTrend, groupDir, group);
   int lockCount  = CollectPositionsByMagicDirection(m_symbol, m_magicHedge, OppositeDir(groupDir), lock);
   if(groupCount == 0 || lockCount == 0)
      return;

   double net = 0.0;
   for(int i = 0; i < groupCount; ++i)
      net += group[i].profit;
   for(int i = 0; i < lockCount; ++i)
      net += lock[i].profit;

   if(net >= 0.0)
     {
      ClosePositionTickets(group, m_trade);
      ClosePositionTickets(lock, m_trade);
     }
  }

//+------------------------------------------------------------------+
//| 权益锁仓                                                            |
//+------------------------------------------------------------------+
void CHedgeManager::ManageEquityLock(const double floatingDrawdownPercent)
  {
   if(!m_enableEquityLock)
      return;
   if(m_equityLocked)
      return;
   if(floatingDrawdownPercent < m_equityLockPercent)
      return;

   double longVolume  = GetDirectionVolume(m_symbol, m_magicTrend, POSITION_TYPE_BUY);
   double shortVolume = GetDirectionVolume(m_symbol, m_magicTrend, POSITION_TYPE_SELL);
   double net = longVolume - shortVolume;

   bool ok = true;
   if(net > 0.0)
      ok = OpenMarket(POSITION_TYPE_SELL, net, "EquityLock");
   else if(net < 0.0)
      ok = OpenMarket(POSITION_TYPE_BUY, -net, "EquityLock");

   if(ok)
      m_equityLocked = true;
  }

//+------------------------------------------------------------------+
//| 复位静态锁仓状态                                                     |
//+------------------------------------------------------------------+
void CHedgeManager::ResetEquityLock()
  {
   m_equityLocked = false;
  }

#endif