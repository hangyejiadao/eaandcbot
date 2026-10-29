//+------------------------------------------------------------------+
//|                                                   StateMachine.mqh |
//|  趋势对冲马丁最终版：状态机编排，反转预警/确认、对冲减仓与风控          |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __FINAL_STATE_MACHINE_MQH__
#define __FINAL_STATE_MACHINE_MQH__

#include "MarketState.mqh"
#include "OrderManager.mqh"
#include "RiskManager.mqh"
#include "HedgeManager.mqh"
#include <Trade/Trade.mqh>

/// @brief 状态机：统一调度入场、马丁、普通对冲、反转对冲减仓与冷却。
class CStateMachine
  {
private:
   CMarketState      m_market;               ///< 市场状态计算器
   CHedgeManager     m_hedge;                ///< 对冲执行器
   CTrade            m_trade;                ///< 主趋势组交易对象

   string            m_symbol;               ///< 品种名称
   SInputs           m_in;                   ///< 输入参数集合
   EA_State          m_state;                ///< 当前状态
   ENUM_SIDE         m_currentSide;          ///< 当前顺势/旧方向
   bool              m_initialized;          ///< 是否已初始化

   datetime          m_lastClosedH1;         ///< 最近一次已收盘 H1 K 线时间
   bool              m_newH1;                ///< 本次 tick 是否出现新已收盘 H1 K 线
   datetime          m_lastEntryBar;         ///< 最近首单开仓的 M15 已收盘 K 线时间

   bool              m_strongReducing;       ///< 强趋势反转直接减仓标志
   bool              m_reduceRefSet;         ///< 减仓参考价是否已设置
   double            m_reduceRefPrice;       ///< 减仓参考价
   int               m_reversalBars;         ///< 反转信号连续满足的 H1 收盘 K 线数
   bool              m_reversalHedgeOpened;  ///< 是否已开反转对冲单
   int               m_switchCooldownRemaining; ///< 状态切换冷却剩余 H1 K 线数
   int               m_cooldownRemaining;    ///< 风控冷却剩余 H1 K 线数
   bool              m_closingPending;       ///< 熔断全平待确认标志（平不干净时屏蔽其他处理、每周期重试，确认后才进冷却）
   bool              m_hedgedNormalClosePending; ///< 普通对冲退出平仓待确认标志（退出意图粘性重试，不因盈亏条件翻转而丢失）

   /// @brief 获取最近已收盘 H1 K 线时间。
   /// @return 已收盘 H1 K 线时间。
   datetime          ClosedH1Time();

   /// @brief 检测是否出现新的已收盘 H1 K 线并更新缓存。
   /// @return 出现新 K 线返回 true。
   bool              IsNewClosedH1();

   /// @brief 反向方向。
   /// @param side 原方向。
   /// @return 反向方向。
   ENUM_SIDE         OppositeSide(const ENUM_SIDE side);

   /// @brief 判断反转信号是否与当前方向相反。
   /// @param side 当前方向。
   /// @param rev 反转信号。
   /// @return 为反向反转时返回 true。
   bool              IsReversalAgainst(const ENUM_SIDE side, const ENUM_REVERSAL_SIGNAL rev);

   /// @brief 开一笔主趋势组市价单。
   /// @param side 开仓方向。
   /// @param volume 手数。
   /// @param comment 订单注释。
   /// @param takeProfitPrice 止盈价（绝对价格，需按品种 digits 规范化；0 表示不设止盈）。
   /// @return 开仓成功返回 true。
   bool              OpenTrendOrder(const ENUM_SIDE side, const double volume, const string comment, const double takeProfitPrice);

   /// @brief 计算无持仓首单的止盈价。
   /// @param side 开仓方向。
   /// @return 止盈价；倍率为 0 时返回 0（不设止盈）；数据无效时返回 -1（跳过首单）。
   /// @note 使用当前品种趋势周期已收盘 ATR（shift=1，缓冲区0）× firstOrderTpAtrMult，单位为价格；多头基于 Ask、空头基于 Bid；
   ///       若距离小于品种 STOPS_LEVEL 最小距离则外扩至该值并输出日志。
   double            FirstOrderTakeProfit(const ENUM_SIDE side);

   /// @brief 获取旧方向持仓总手数。
   /// @param side 方向。
   /// @return 总手数。
   double            GetOldSideVolume(const ENUM_SIDE side);

   /// @brief 获取旧方向持仓数量。
   /// @param side 方向。
   /// @return 持仓数量。
   int               CountOldSide(const ENUM_SIDE side);

   /// @brief 检查本 EA 是否已有持仓。
   /// @return 有持仓返回 true。
   bool              HasEaPositions();

   /// @brief 获取旧方向持仓浮动盈亏合计。
   /// @param side 方向。
   /// @param profit 输出：浮动盈亏合计。
   /// @return 有持仓时返回 true。
   bool              GetOldSideProfit(const ENUM_SIDE side, double &profit);

   /// @brief 获取旧方向最远开仓价（多取最低，空取最高）。
   /// @param side 方向。
   /// @return 最远开仓价；无持仓返回 0。
   double            GetOldSideFarthestPrice(const ENUM_SIDE side);

   /// @brief 全平旧方向持仓并复查确认。
   /// @param side 方向。
   /// @return 全部平仓且复查无残留返回 true；无旧方向持仓返回 true。
   bool              CloseOldSideAll(const ENUM_SIDE side);

   /// @brief 设置减仓参考价为当前 Bid/Ask。
   /// @param side 旧方向。
   void              StartReduce(const ENUM_SIDE side);

   /// @brief 计算当前减仓步长价格。
   /// @return 步长价格；无效返回 0。
   double            ReduceStepPrice();

   /// @brief 计算当前马丁加仓间距价格。
   /// @return 间距价格（报价货币）；POINTS 模式返回 点数×point；
   ///         ATR 模式下趋势周期已收盘 ATR 数据不足时返回 0（本次不加仓，不沿用旧值）。
   double            MartinDistancePrice();

   /// @brief 按减仓步长平掉旧方向最老一层。
   /// @param side 旧方向。
   void              TryReduce(const ENUM_SIDE side);

   /// @brief 尝试在无本 EA 持仓时按趋势周期(H1) ADX +DI/-DI 方向开首单，并附带 ATR 倍数止盈；ATR 或报价无效时跳过首单。
   void              HandleIdle();

   /// @brief 多头/空头马丁状态处理。
   void              HandleMartin();

   /// @brief 普通浮亏对冲状态处理。
   void              HandleHedgedNormal();

   /// @brief 反转对冲减仓状态处理。
   void              HandleHedgedReversal();

   /// @brief 风控冷却状态处理。
   void              HandleCooldown();

   /// @brief 尝试马丁加仓。
   /// @param side 顺势方向。
   void              TryAddMartin(const ENUM_SIDE side);

   /// @brief 尝试马丁篮子退出：整体止盈 / 深层保本 / 超时止损，任一条件满足即整篮确认平仓。
   /// @param side 顺势方向。
   /// @return 本周期已完成退出、或退出平仓未确认需下周期重试时返回 true（调用方跳过本周期其余处理）；无退出条件满足返回 false。
   bool              TryBasketExit(const ENUM_SIDE side);

   /// @brief 尝试进入普通浮亏对冲。
   /// @param side 顺势方向。
   /// @param regime ADX 分段。
   void              TryNormalHedge(const ENUM_SIDE side, const ENUM_ADX_REGIME regime);

   /// @brief 进入反转对冲减仓模式。
   /// @param side 旧方向。
   /// @param rev 反转信号。
   void              EnterReversalHedge(const ENUM_SIDE side, const ENUM_REVERSAL_SIGNAL rev);

   /// @brief 检查全局浮亏熔断；触发后先全平，只有本 EA 持仓确认为零才进入冷却，平不干净则置待全平标志。
   /// @return 触发熔断返回 true。
   bool              CheckGlobalLoss();

   /// @brief 熔断待全平处理：每周期重试全平，确认持仓为零后才进入冷却；未确认时屏蔽其他处理。
   void              HandleClosingPending();

   /// @brief 扫描现有本 EA 持仓并反推状态与内部记录（重启恢复与孤儿仓自愈共用）。
   /// @return 接管到持仓返回 true；无持仓时复位为 IDLE 并返回 false。
   /// @note 反推规则：旧方向持仓定方向；同时有反转对冲单进 HEDGED_REVERSAL、普通对冲单进 HEDGED_NORMAL、无对冲单进 MARTIN；
   ///       无旧方向仅剩对冲单时按对冲单反向推断旧方向（反转对冲单优先），由对应状态的旧仓为空清理分支在下周期平掉孤儿对冲单；
   ///       两方向旧仓并存时以总手数大者为准并输出告警；计数器复位为中性默认值（反转计数 1、切换冷却 0），接管本身不改动任何持仓。
   bool              AdoptExistingPositions();

   /// @brief 检查状态与实际持仓是否一致；不一致时调用接管例程重建内部记录。
   /// @return 一致或接管后状态可用返回 true。
   /// @note 冷却期内不接管（到期回 IDLE 后再由 IDLE 检查接管）；仅含无法识别注释的同 magic 持仓不接管、不刷屏。
   bool              EnsurePositionConsistency();

public:
   /// @brief 初始化状态机。
   /// @param symbol 品种名称。
   /// @param tfTrend 趋势判定周期（H1）。
   /// @param tfEntry 进场执行周期（M15）。
   /// @param inputs 输入参数集合。
   /// @return 初始化成功返回 true。
   bool              InitializeStateMachine(const string symbol,
                          const ENUM_TIMEFRAMES tfTrend,
                          const ENUM_TIMEFRAMES tfEntry,
                          const SInputs &inputs);

   /// @brief 反初始化：释放指标句柄。
   void              ReleaseStateMachine();

   /// @brief 每 tick 主循环。
   /// @note 触发来源为 OnTick；副作用：可能市价开/平仓并切换状态机状态。
   ///       熔断待全平时屏蔽其他处理、每周期重试全平；分发前先做状态与持仓一致性检查，不一致时接管重建。
   void              ProcessStateMachineTick();
  };

//+------------------------------------------------------------------+
//| 初始化                                                             |
//+------------------------------------------------------------------+
   /// @brief 初始化状态机。
   /// @param symbol 品种名称。
   /// @param tfTrend 趋势判定周期（H1）。
   /// @param tfEntry 进场执行周期（M15）。
   /// @param inputs 输入参数集合。
   /// @return 初始化成功返回 true。
bool CStateMachine::InitializeStateMachine(const string symbol,
                         const ENUM_TIMEFRAMES tfTrend,
                         const ENUM_TIMEFRAMES tfEntry,
                         const SInputs &inputs)
  {
   m_symbol = symbol;
   m_in     = inputs;

   if(!m_market.InitializeMarketState(symbol, tfTrend, tfEntry, inputs))
      return false;

   m_hedge.InitializeHedgeManager(symbol, inputs.magic, inputs.slippage);

   m_trade.SetExpertMagicNumber(inputs.magic);
   m_trade.SetDeviationInPoints((ulong)inputs.slippage);
   m_trade.LogLevel(LOG_LEVEL_ERRORS);

   m_state                   = STATE_IDLE;
   m_currentSide             = SIDE_NONE;
   m_initialized             = true;
   m_lastClosedH1            = ClosedH1Time();
   m_newH1                   = false;
   m_lastEntryBar            = 0;
   m_strongReducing          = false;
   m_reduceRefSet            = false;
   m_reduceRefPrice          = 0.0;
   m_reversalBars            = 0;
   m_reversalHedgeOpened     = false;
   m_switchCooldownRemaining = 0;
   m_cooldownRemaining       = 0;
   m_closingPending          = false;
   m_hedgedNormalClosePending = false;
   // 不再无条件停在 IDLE：有存量持仓时按持仓反推状态（重启恢复），无持仓时接管例程复位为 IDLE。
   AdoptExistingPositions();
   return true;
  }

//+------------------------------------------------------------------+
//| 反初始化                                                            |
//+------------------------------------------------------------------+
   /// @brief 反初始化：释放指标句柄。
void CStateMachine::ReleaseStateMachine()
  {
   m_market.ReleaseMarketState();
   m_initialized = false;
   m_state = STATE_IDLE;
   m_currentSide = SIDE_NONE;
   m_lastClosedH1 = 0;
   m_newH1 = false;
   m_lastEntryBar = 0;
   m_strongReducing = false;
   m_reduceRefSet = false;
   m_reduceRefPrice = 0.0;
   m_reversalBars = 0;
   m_reversalHedgeOpened = false;
   m_switchCooldownRemaining = 0;
   m_cooldownRemaining = 0;
   m_closingPending = false;
   m_hedgedNormalClosePending = false;
  }

//+------------------------------------------------------------------+
//| 最近已收盘 H1 时间                                                  |
//+------------------------------------------------------------------+
   /// @brief 获取最近已收盘 H1 K 线时间。
   /// @return 已收盘 H1 K 线时间。
datetime CStateMachine::ClosedH1Time()
  {
   return iTime(m_symbol, m_market.GetTrendTimeframe(), 1);
  }

//+------------------------------------------------------------------+
//| 新 H1 收盘 K 线检测                                                  |
//+------------------------------------------------------------------+
   /// @brief 检测是否出现新的已收盘 H1 K 线并更新缓存。
   /// @return 出现新 K 线返回 true。
bool CStateMachine::IsNewClosedH1()
  {
   datetime t = ClosedH1Time();
   if(t != 0 && t != m_lastClosedH1)
     {
      m_lastClosedH1 = t;
      return true;
     }
   return false;
  }

//+------------------------------------------------------------------+
//| 反向方向                                                            |
//+------------------------------------------------------------------+
   /// @brief 反向方向。
   /// @param side 原方向。
   /// @return 反向方向。
ENUM_SIDE CStateMachine::OppositeSide(const ENUM_SIDE side)
  {
   if(side == SIDE_LONG)
      return SIDE_SHORT;
   if(side == SIDE_SHORT)
      return SIDE_LONG;
   return SIDE_NONE;
  }

//+------------------------------------------------------------------+
//| 反转信号是否与当前方向相反                                           |
//+------------------------------------------------------------------+
   /// @brief 判断反转信号是否与当前方向相反。
   /// @param side 当前方向。
   /// @param rev 反转信号。
   /// @return 为反向反转时返回 true。
bool CStateMachine::IsReversalAgainst(const ENUM_SIDE side, const ENUM_REVERSAL_SIGNAL rev)
  {
   if(side == SIDE_LONG)
      return rev == REVERSAL_TO_SHORT;
   if(side == SIDE_SHORT)
      return rev == REVERSAL_TO_LONG;
   return false;
  }

//+------------------------------------------------------------------+
//| 主趋势组市价开仓                                                    |
//+------------------------------------------------------------------+
   /// @brief 开一笔主趋势组市价单。
   /// @param side 开仓方向。
   /// @param volume 手数。
   /// @param comment 订单注释。
   /// @param takeProfitPrice 止盈价（绝对价格，需按品种 digits 规范化；0 表示不设止盈）。
   /// @return 开仓成功返回 true。
bool CStateMachine::OpenTrendOrder(const ENUM_SIDE side, const double volume, const string comment, const double takeProfitPrice)
  {
   if(side == SIDE_NONE)
      return false;

   double lot = NormalizeVolume(m_symbol, volume);
   if(lot <= 0.0)
      return false;

   string reason = "";
   if(!CheckMarketAccess(m_symbol, reason))
     {
      PrintFormat("主趋势组未开仓 symbol=%s side=%s 原因=%s",
                  m_symbol,
                  (side == SIDE_LONG) ? "LONG" : "SHORT",
                  reason);
      return false;
     }

   ENUM_POSITION_TYPE posType = (side == SIDE_LONG) ? POSITION_TYPE_BUY : POSITION_TYPE_SELL;
   if(!CheckDirectionAccess(m_symbol, posType, reason))
     {
      PrintFormat("主趋势组未开仓 symbol=%s side=%s 原因=%s",
                  m_symbol,
                  (side == SIDE_LONG) ? "LONG" : "SHORT",
                  reason);
      return false;
     }
   double ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);
   double bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
   double price = (side == SIDE_LONG) ? ask : bid;

   ENUM_ORDER_TYPE orderType = (side == SIDE_LONG) ? ORDER_TYPE_BUY : ORDER_TYPE_SELL;
   if(!HasFreeMargin(m_symbol, orderType, lot, price))
     {
      PrintFormat("主趋势组未开仓 symbol=%s side=%s 原因=%s",
                  m_symbol,
                  (side == SIDE_LONG) ? "LONG" : "SHORT",
                  "保证金不足或无法计算");
      return false;
     }

   m_trade.SetExpertMagicNumber(m_in.magic);
   ResetLastError();

   bool ok = false;
   if(side == SIDE_LONG)
      ok = m_trade.Buy(lot, m_symbol, price, 0.0, takeProfitPrice, comment);
   else
      ok = m_trade.Sell(lot, m_symbol, price, 0.0, takeProfitPrice, comment);

   uint retcode = m_trade.ResultRetcode();
   if(!ok || !IsTradeResultAccepted(retcode))
     {
      PrintFormat("主趋势组开仓失败 side=%s volume=%.2f retcode=%u desc=%s",
                  (side == SIDE_LONG) ? "LONG" : "SHORT",
                  lot,
                  retcode,
                  m_trade.ResultRetcodeDescription());
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 旧方向总手数                                                        |
//+------------------------------------------------------------------+
   /// @brief 获取旧方向持仓总手数。
   /// @param side 方向。
   /// @return 总手数。
double CStateMachine::GetOldSideVolume(const ENUM_SIDE side)
  {
   SPositionSnapshot list[];
   int count = CollectOldSidePositions(m_symbol, m_in.magic, side, list);
   double volume = 0.0;
   for(int i = 0; i < count; ++i)
      volume += list[i].volume;
   return volume;
  }

//+------------------------------------------------------------------+
//| 旧方向持仓数量                                                       |
//+------------------------------------------------------------------+
   /// @brief 获取旧方向持仓数量。
   /// @param side 方向。
   /// @return 持仓数量。
int CStateMachine::CountOldSide(const ENUM_SIDE side)
  {
   SPositionSnapshot list[];
   CollectOldSidePositions(m_symbol, m_in.magic, side, list);
   return ArraySize(list);
  }

/// @brief 检查本 EA 是否已有持仓。
bool CStateMachine::HasEaPositions()
  {
   SPositionSnapshot list[];
   return CollectPositionsByMagic(m_symbol, m_in.magic, list) > 0;
  }

//+------------------------------------------------------------------+
//| 旧方向浮动盈亏                                                       |
//+------------------------------------------------------------------+
   /// @brief 获取旧方向持仓浮动盈亏合计。
   /// @param side 方向。
   /// @param profit 输出：浮动盈亏合计。
   /// @return 有持仓时返回 true。
bool CStateMachine::GetOldSideProfit(const ENUM_SIDE side, double &profit)
  {
   profit = 0.0;
   SPositionSnapshot list[];
   int count = CollectOldSidePositions(m_symbol, m_in.magic, side, list);
   if(count == 0)
      return false;

   for(int i = 0; i < count; ++i)
      profit += list[i].profit;
   return true;
  }

//+------------------------------------------------------------------+
//| 旧方向最远开仓价                                                    |
//+------------------------------------------------------------------+
   /// @brief 获取旧方向最远开仓价（多取最低，空取最高）。
   /// @param side 方向。
   /// @return 最远开仓价；无持仓返回 0。
double CStateMachine::GetOldSideFarthestPrice(const ENUM_SIDE side)
  {
   SPositionSnapshot list[];
   int count = CollectOldSidePositions(m_symbol, m_in.magic, side, list);
   if(count == 0)
      return 0.0;

   double price = list[0].price_open;
   for(int i = 1; i < count; ++i)
     {
      if(side == SIDE_LONG && list[i].price_open < price)
         price = list[i].price_open;
      else if(side == SIDE_SHORT && list[i].price_open > price)
         price = list[i].price_open;
     }
   return price;
  }

//+------------------------------------------------------------------+
//| 全平旧方向并复查确认                                                 |
//+------------------------------------------------------------------+
   /// @brief 全平旧方向持仓并复查确认。
   /// @param side 方向。
   /// @return 全部平仓且复查无残留返回 true；无旧方向持仓返回 true。
bool CStateMachine::CloseOldSideAll(const ENUM_SIDE side)
  {
   SPositionSnapshot list[];
   CollectOldSidePositions(m_symbol, m_in.magic, side, list);
   return CloseTicketsConfirmed(m_symbol, m_in.magic, list, m_trade);
  }

//+------------------------------------------------------------------+
//| 设置减仓参考价                                                       |
//+------------------------------------------------------------------+
   /// @brief 设置减仓参考价为当前 Bid/Ask。
   /// @param side 旧方向。
void CStateMachine::StartReduce(const ENUM_SIDE side)
  {
   double bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);
   m_reduceRefPrice = (side == SIDE_LONG) ? bid : ask;
   m_reduceRefSet = true;
  }

//+------------------------------------------------------------------+
//| 减仓步长价格                                                        |
//+------------------------------------------------------------------+
   /// @brief 计算当前减仓步长价格。
   /// @return 步长价格；无效返回 0。
double CStateMachine::ReduceStepPrice()
  {
   if(m_in.reduceStepMode == REDUCE_STEP_ATR)
     {
      double atr = m_market.GetAtrValue();
      if(atr > 0.0)
         return atr * m_in.reduceAtrMultiplier;
      return 0.0;
     }
   return (double)m_in.reduceStepPoints * GetPoint(m_symbol);
  }

//+------------------------------------------------------------------+
//| 马丁加仓间距价格                                                     |
//+------------------------------------------------------------------+
   /// @brief 计算当前马丁加仓间距价格。
   /// @return 间距价格（报价货币）；POINTS 模式返回 点数×point；
   ///         ATR 模式下趋势周期已收盘 ATR 数据不足时返回 0（本次不加仓，不沿用旧值）。
double CStateMachine::MartinDistancePrice()
  {
   if(m_in.martinDistanceMode == DISTANCE_MODE_ATR)
     {
      double atr = m_market.GetAtrValue();
      if(atr > 0.0)
         return atr * m_in.martinDistanceAtrMult;
      return 0.0;
     }
   return (double)m_in.martinDistancePips * GetPoint(m_symbol);
  }

//+------------------------------------------------------------------+
//| 逐层减仓                                                            |
//+------------------------------------------------------------------+
   /// @brief 按减仓步长平掉旧方向最老一层。
   /// @param side 旧方向。
void CStateMachine::TryReduce(const ENUM_SIDE side)
  {
   if(CountOldSide(side) == 0)
      return;
   if(!m_reduceRefSet)
     {
      StartReduce(side);
      return;
     }

   double step = ReduceStepPrice();
   if(step <= 0.0)
      return;

   double bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);

   bool trigger = false;
   if(side == SIDE_LONG)
      trigger = (bid <= m_reduceRefPrice - step);
   else
      trigger = (ask >= m_reduceRefPrice + step);

   if(!trigger)
      return;

   if(m_hedge.CloseOldestLayer(side))
      m_reduceRefPrice = (side == SIDE_LONG) ? bid : ask;
  }

//+------------------------------------------------------------------+
//| 每 tick 主循环                                                       |
//+------------------------------------------------------------------+
   /// @brief 每 tick 主循环。
   /// @note 触发来源为 OnTick；副作用：可能市价开/平仓并切换状态机状态。
   ///       当非空闲且非冷却状态下检测到本 EA 全部持仓离场（例如首单触发止盈），
   ///       状态机会自动复位回 STATE_IDLE 重新等待首单信号。
void CStateMachine::ProcessStateMachineTick()
  {
   if(!m_initialized)
      return;

   m_newH1 = IsNewClosedH1();
   if(m_newH1)
     {
      if(m_switchCooldownRemaining > 0)
         m_switchCooldownRemaining--;
      if(m_state == STATE_COOLDOWN && m_cooldownRemaining > 0)
         m_cooldownRemaining--;
     }

   // 熔断待全平期间屏蔽其他一切处理：每周期重试全平，确认后才进冷却。
   if(m_closingPending)
     {
      HandleClosingPending();
      return;
     }

   if(CheckGlobalLoss())
      return;

   // 全部持仓离场（如首单止盈触发平仓）时回收状态机；
   // 冷却状态保持原有倒计时逻辑，不在此提前复位。
   if(m_state != STATE_IDLE && m_state != STATE_COOLDOWN && !HasEaPositions())
     {
      PrintFormat("检测到本 EA 持仓已全部离场（symbol=%s），状态机由 %d 回到 IDLE 等待新首单。",
                  m_symbol,
                  (int)m_state);
      m_state               = STATE_IDLE;
      m_currentSide         = SIDE_NONE;
      m_strongReducing      = false;
      m_reduceRefSet        = false;
      m_reversalHedgeOpened = false;
      m_hedgedNormalClosePending = false;
      return;
     }

   // 状态与实际持仓不一致（如重启后存量篮子、孤儿对冲单）时接管重建，接管后继续本周期分发。
   EnsurePositionConsistency();

   switch(m_state)
     {
      case STATE_IDLE:
         HandleIdle();
         break;
      case STATE_MARTIN_LONG:
      case STATE_MARTIN_SHORT:
         HandleMartin();
         break;
      case STATE_HEDGED_NORMAL:
         HandleHedgedNormal();
         break;
      case STATE_HEDGED_REVERSAL:
         HandleHedgedReversal();
         break;
      case STATE_COOLDOWN:
         HandleCooldown();
         break;
     }
  }

//+------------------------------------------------------------------+
//| 全局浮亏熔断                                                        |
//+------------------------------------------------------------------+
   /// @brief 检查全局浮亏熔断；触发后先全平，只有本 EA 持仓确认为零才进入冷却，平不干净则置待全平标志。
   /// @return 触发熔断返回 true。
bool CStateMachine::CheckGlobalLoss()
  {
   double loss = GetAccountFloatingLoss();
   if(m_in.maxGlobalLoss > 0.0 && loss >= m_in.maxGlobalLoss)
     {
      if(CloseAllEaPositionsConfirmed(m_symbol, m_in.magic, m_trade))
        {
         m_state = STATE_COOLDOWN;
         m_cooldownRemaining = m_in.cooldownBars;
         m_currentSide = SIDE_NONE;
         m_strongReducing = false;
         m_reduceRefSet = false;
         m_reversalHedgeOpened = false;
         m_hedgedNormalClosePending = false;
         PrintFormat("全局浮亏熔断触发：浮亏=%.2f >= 上限=%.2f，全平已确认并进入冷却。", loss, m_in.maxGlobalLoss);
        }
      else
        {
         m_closingPending = true;
         PrintFormat("全局浮亏熔断触发：浮亏=%.2f >= 上限=%.2f，但全平未确认（可能休市/断线），进入待全平：屏蔽其他处理、每周期重试，确认后才进冷却。", loss, m_in.maxGlobalLoss);
        }
      return true;
     }
   return false;
  }

//+------------------------------------------------------------------+
//| 熔断待全平处理                                                      |
//+------------------------------------------------------------------+
   /// @brief 熔断待全平处理：每周期重试全平，确认持仓为零后才进入冷却；未确认时屏蔽其他处理。
void CStateMachine::HandleClosingPending()
  {
   if(CloseAllEaPositionsConfirmed(m_symbol, m_in.magic, m_trade))
     {
      m_closingPending = false;
      m_state = STATE_COOLDOWN;
      m_cooldownRemaining = m_in.cooldownBars;
      m_currentSide = SIDE_NONE;
      m_strongReducing = false;
      m_reduceRefSet = false;
      m_reversalHedgeOpened = false;
      m_hedgedNormalClosePending = false;
      PrintFormat("熔断待全平已确认：本 EA 持仓为零，进入冷却 %d 根 H1。", m_in.cooldownBars);
     }
   else
     {
      PrintFormat("熔断待全平重试未完成：仍有本 EA 持仓残留（可能休市/断线），继续屏蔽其他处理、下周期重试。");
     }
  }

//+------------------------------------------------------------------+
//| 扫描现有持仓并反推状态（重启恢复与孤儿自愈共用）                         |
//+------------------------------------------------------------------+
   /// @brief 扫描现有本 EA 持仓并反推状态与内部记录（重启恢复与孤儿仓自愈共用）。
   /// @return 接管到持仓返回 true；无持仓时复位为 IDLE 并返回 false。
   /// @note 反推规则：旧方向持仓定方向；同时有反转对冲单进 HEDGED_REVERSAL、普通对冲单进 HEDGED_NORMAL、无对冲单进 MARTIN；
   ///       无旧方向仅剩对冲单时按对冲单反向推断旧方向（反转对冲单优先），由对应状态的旧仓为空清理分支在下周期平掉孤儿对冲单；
   ///       两方向旧仓并存时以总手数大者为准并输出告警；计数器复位为中性默认值（反转计数 1、切换冷却 0），接管本身不改动任何持仓。
bool CStateMachine::AdoptExistingPositions()
  {
   SPositionSnapshot list[];
   int total = CollectPositionsByMagic(m_symbol, m_in.magic, list);
   if(total == 0)
     {
      m_state = STATE_IDLE;
      m_currentSide = SIDE_NONE;
      m_strongReducing = false;
      m_reduceRefSet = false;
      m_reversalHedgeOpened = false;
      m_hedgedNormalClosePending = false;
      return false;
     }

   double longVolume = 0.0;
   double shortVolume = 0.0;
   int longCount = 0;
   int shortCount = 0;
   bool hasHedgeNormal = false;
   bool hasHedgeReversal = false;
   for(int i = 0; i < total; ++i)
     {
      if(IsOldSideComment(list[i].comment, SIDE_LONG))
        {
         longCount++;
         longVolume += list[i].volume;
        }
      else if(IsOldSideComment(list[i].comment, SIDE_SHORT))
        {
         shortCount++;
         shortVolume += list[i].volume;
        }
      else if(StringFind(list[i].comment, COMMENT_HEDGE_NORMAL, 0) == 0)
         hasHedgeNormal = true;
      else if(StringFind(list[i].comment, COMMENT_HEDGE_REVERSAL, 0) == 0)
         hasHedgeReversal = true;
     }

   if(longCount == 0 && shortCount == 0 && !hasHedgeNormal && !hasHedgeReversal)
     {
      m_state = STATE_IDLE;
      m_currentSide = SIDE_NONE;
      PrintFormat("接管告警：本 EA 魔术码下仅有无法识别注释的持仓（总数=%d），不接管、不改动持仓，请人工核查。", total);
      return false;
     }

   ENUM_SIDE side = SIDE_NONE;
   if(longCount > 0 && shortCount > 0)
     {
      side = (longVolume >= shortVolume) ? SIDE_LONG : SIDE_SHORT;
      PrintFormat("接管告警：旧方向多空并存（多=%d 空=%d），按总手数大者反推方向 side=%s，另一方向残仓需人工核查。",
                  longCount, shortCount, (side == SIDE_LONG) ? "LONG" : "SHORT");
     }
   else if(longCount > 0)
      side = SIDE_LONG;
   else if(shortCount > 0)
      side = SIDE_SHORT;
   else
     {
      // 仅剩对冲单（孤儿）：对冲单方向与旧方向相反，据此反推旧方向；反转对冲单优先。
      ENUM_SIDE hedgeSide = SIDE_NONE;
      for(int i = 0; i < total; ++i)
        {
         if(StringFind(list[i].comment, COMMENT_HEDGE_REVERSAL, 0) == 0)
           {
            hedgeSide = (list[i].type == POSITION_TYPE_BUY) ? SIDE_LONG : SIDE_SHORT;
            break;
           }
        }
      if(hedgeSide == SIDE_NONE)
        {
         for(int i = 0; i < total; ++i)
           {
            if(StringFind(list[i].comment, COMMENT_HEDGE_NORMAL, 0) == 0)
              {
               hedgeSide = (list[i].type == POSITION_TYPE_BUY) ? SIDE_LONG : SIDE_SHORT;
               break;
              }
           }
        }
      side = OppositeSide(hedgeSide);
     }

   m_currentSide = side;
   m_strongReducing = false;
   m_reduceRefSet = false;
   m_reversalHedgeOpened = hasHedgeReversal;
   m_hedgedNormalClosePending = false;
   m_reversalBars = 1;
   m_switchCooldownRemaining = 0;
   if(hasHedgeReversal)
      m_state = STATE_HEDGED_REVERSAL;
   else if(hasHedgeNormal)
      m_state = STATE_HEDGED_NORMAL;
   else
      m_state = (side == SIDE_LONG) ? STATE_MARTIN_LONG : STATE_MARTIN_SHORT;

   PrintFormat("接管现有持仓：总数=%d 旧多=%d 旧空=%d 普通对冲=%s 反转对冲=%s，反推状态=%d 方向=%s（重启恢复/孤儿自愈）。",
               total, longCount, shortCount,
               hasHedgeNormal ? "有" : "无",
               hasHedgeReversal ? "有" : "无",
               (int)m_state,
               (side == SIDE_LONG) ? "LONG" : (side == SIDE_SHORT) ? "SHORT" : "NONE");
   return true;
  }

//+------------------------------------------------------------------+
//| 状态与持仓一致性检查                                                 |
//+------------------------------------------------------------------+
   /// @brief 检查状态与实际持仓是否一致；不一致时调用接管例程重建内部记录。
   /// @return 一致或接管后状态可用返回 true。
   /// @note 冷却期内不接管（到期回 IDLE 后再由 IDLE 检查接管）；仅含无法识别注释的同 magic 持仓不接管、不刷屏。
bool CStateMachine::EnsurePositionConsistency()
  {
   SPositionSnapshot list[];
   int total = CollectPositionsByMagic(m_symbol, m_in.magic, list);
   if(total == 0)
      return true;

   bool hasOldLong = false;
   bool hasOldShort = false;
   bool hasHedgeNormal = false;
   bool hasHedgeReversal = false;
   for(int i = 0; i < total; ++i)
     {
      if(IsOldSideComment(list[i].comment, SIDE_LONG))
         hasOldLong = true;
      else if(IsOldSideComment(list[i].comment, SIDE_SHORT))
         hasOldShort = true;
      else if(StringFind(list[i].comment, COMMENT_HEDGE_NORMAL, 0) == 0)
         hasHedgeNormal = true;
      else if(StringFind(list[i].comment, COMMENT_HEDGE_REVERSAL, 0) == 0)
         hasHedgeReversal = true;
     }

   // 仅含无法识别注释的同 magic 持仓：不接管、不刷屏，沿用原有 IDLE 阻塞语义。
   if(!hasOldLong && !hasOldShort && !hasHedgeNormal && !hasHedgeReversal)
      return true;

   bool consistent = true;
   switch(m_state)
     {
      case STATE_IDLE:
         consistent = false;
         break;
      case STATE_MARTIN_LONG:
         consistent = hasOldLong && !hasHedgeNormal && !hasHedgeReversal;
         break;
      case STATE_MARTIN_SHORT:
         consistent = hasOldShort && !hasHedgeNormal && !hasHedgeReversal;
         break;
      case STATE_HEDGED_NORMAL:
         consistent = hasHedgeNormal || m_hedgedNormalClosePending;
         break;
      case STATE_HEDGED_REVERSAL:
         consistent = (m_reversalHedgeOpened == hasHedgeReversal) && !(hasOldLong && hasOldShort);
         break;
      case STATE_COOLDOWN:
         consistent = true;
         break;
     }

   if(!consistent)
     {
      PrintFormat("状态与持仓不一致：状态=%d 旧多=%s 旧空=%s 普通对冲=%s 反转对冲=%s，执行接管重建。",
                  (int)m_state,
                  hasOldLong ? "有" : "无",
                  hasOldShort ? "有" : "无",
                  hasHedgeNormal ? "有" : "无",
                  hasHedgeReversal ? "有" : "无");
      AdoptExistingPositions();
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 首单止盈价                                                          |
//+------------------------------------------------------------------+
   /// @brief 计算无持仓首单的止盈价。
   /// @param side 开仓方向。
   /// @return 止盈价；倍率为 0 时返回 0（不设止盈）；数据无效时返回 -1（跳过首单）。
   /// @note 使用当前品种趋势周期已收盘 ATR（shift=1，缓冲区0）× firstOrderTpAtrMult，单位为价格；多头基于 Ask、空头基于 Bid；
   ///       若距离小于品种 STOPS_LEVEL 最小距离则外扩至该值并输出日志。
double CStateMachine::FirstOrderTakeProfit(const ENUM_SIDE side)
  {
   if(side != SIDE_LONG && side != SIDE_SHORT)
      return -1.0;
   if(m_in.firstOrderTpAtrMult == 0.0)
      return 0.0;
   if(!MathIsValidNumber(m_in.firstOrderTpAtrMult) || m_in.firstOrderTpAtrMult < 0.0)
      return -1.0;

   double atr = m_market.GetAtrValue();
   if(!MathIsValidNumber(atr) || atr <= 0.0)
      return -1.0;

   MqlTick tick;
   double point = GetPoint(m_symbol);
   double tickSize = SymbolInfoDouble(m_symbol, SYMBOL_TRADE_TICK_SIZE);
   if(!SymbolInfoTick(m_symbol, tick) || !MathIsValidNumber(tick.ask) || !MathIsValidNumber(tick.bid) ||
      tick.bid <= 0.0 || tick.ask < tick.bid || point <= 0.0 || tickSize <= 0.0)
      return -1.0;

   double distance = atr * m_in.firstOrderTpAtrMult;
   if(!MathIsValidNumber(distance) || distance <= 0.0)
      return -1.0;
   int stopsLevelPoints = (int)SymbolInfoInteger(m_symbol, SYMBOL_TRADE_STOPS_LEVEL);
   double minDistance = (double)stopsLevelPoints * point;
   if(distance < minDistance)
     {
      PrintFormat("首单 ATR 止盈距离 %.8f 小于品种最小距离 %.8f，已外扩。symbol=%s",
                  distance, minDistance, m_symbol);
      distance = minDistance;
     }

   // 按最小价格步长向盈利方向取整，避免缩短止盈距离。
   int digits = (int)SymbolInfoInteger(m_symbol, SYMBOL_DIGITS);
   double price = (side == SIDE_LONG)
                  ? MathCeil((tick.ask + distance) / tickSize) * tickSize
                  : MathFloor((tick.bid - distance) / tickSize) * tickSize;
   if(!MathIsValidNumber(price) || price <= 0.0)
      return -1.0;
   return NormalizeDouble(price, digits);
  }

//+------------------------------------------------------------------+
//| 首单进场                                                            |
//+------------------------------------------------------------------+
   /// @brief 尝试在无本 EA 持仓时按趋势周期(H1) ADX +DI/-DI 方向开首单，并附带 ATR 倍数止盈；ATR 或报价无效时跳过首单。
void CStateMachine::HandleIdle()
  {
   // 只有本 EA 无持仓时才允许首单，避免重启或状态错位时重复开仓。
   if(HasEaPositions())
      return;

   // 首单规则：仅以 H1 最近已收盘 K 线 +DI/-DI 关系定方向：
   // +DI > -DI 开首个多单，-DI > +DI 开首个空单，相等或数据不足不交易。
   ENUM_SIDE side = m_market.GetDiSide();
   if(side == SIDE_NONE)
      return;

   // 进场执行周期(M15)新 K 线防重复：同一根 M15 内只尝试一次首单。
   datetime entryBar = iTime(m_symbol, m_market.GetEntryTimeframe(), 1);
   if(entryBar != 0 && entryBar == m_lastEntryBar)
      return;

   double takeProfit = FirstOrderTakeProfit(side);
   if(takeProfit < 0.0)
      return;
   if(!OpenTrendOrder(side, m_in.lotInitial, (side == SIDE_LONG) ? COMMENT_INIT_LONG : COMMENT_INIT_SHORT, takeProfit))
     {
      if(entryBar != 0)
         m_lastEntryBar = entryBar;
      return;
     }

   m_lastEntryBar = entryBar;
   m_currentSide = side;
   m_state = (side == SIDE_LONG) ? STATE_MARTIN_LONG : STATE_MARTIN_SHORT;
   m_strongReducing = false;
   m_reduceRefSet = false;
  }

//+------------------------------------------------------------------+
//| 马丁状态处理                                                         |
//+------------------------------------------------------------------+
   /// @brief 多头/空头马丁状态处理。
void CStateMachine::HandleMartin()
  {
   ENUM_SIDE side = m_currentSide;
   if(side == SIDE_NONE)
     {
      m_state = STATE_IDLE;
      return;
     }

   // 篮子退出优先于加仓与对冲判定：止盈/保本/超时任一满足即整篮离场，本周期不再做其他处理。
   if(TryBasketExit(side))
      return;

   ENUM_ADX_REGIME regime = m_market.GetAdxRegime();
   ENUM_REVERSAL_SIGNAL rev = m_market.GetReversalSignal();
   bool reversalAgainst = IsReversalAgainst(side, rev);

   // 强趋势：反转直接逐层减仓，不使用反转对冲
   if(regime == REGIME_STRONG)
     {
      if(reversalAgainst)
        {
         if(!m_strongReducing)
           {
            StartReduce(side);
            m_strongReducing = true;
           }
         TryReduce(side);
         if(CountOldSide(side) == 0)
           {
            m_strongReducing = false;
            m_reduceRefSet = false;
            m_state = STATE_IDLE;
            m_currentSide = SIDE_NONE;
           }
        }
      else
        {
         m_strongReducing = false;
         m_reduceRefSet = false;
         TryAddMartin(side);
        }
      return;
     }

   // 非强趋势：反转进入反转对冲减仓，暂停旧方向马丁
   if(reversalAgainst)
     {
      if(m_switchCooldownRemaining <= 0)
         EnterReversalHedge(side, rev);
      return;
     }

   TryAddMartin(side);
   TryNormalHedge(side, regime);
  }

//+------------------------------------------------------------------+
//| 马丁加仓                                                            |
//+------------------------------------------------------------------+
   /// @brief 尝试马丁加仓。
   /// @param side 顺势方向。
void CStateMachine::TryAddMartin(const ENUM_SIDE side)
  {
   ENUM_ADX_REGIME regime = m_market.GetAdxRegime();
   int maxLayers = m_in.maxMartinLayer;
   if(regime == REGIME_RANGING)
      maxLayers = 1; // 震荡只顺势轻仓一层

   int count = CountOldSide(side);
   if(count <= 0 || count >= maxLayers)
      return;

   double farthest = GetOldSideFarthestPrice(side);
   if(farthest <= 0.0)
      return;

   // 间距由 MartinDistancePrice 统一计算：POINTS 模式按 point 数，ATR 模式按
   // 趋势周期已收盘 ATR × 倍率；返回 0 表示数据不足，本次跳过加仓。
   double distance = MartinDistancePrice();
   if(distance <= 0.0)
      return;

   double bid = SymbolInfoDouble(m_symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(m_symbol, SYMBOL_ASK);

   bool trigger = false;
   if(side == SIDE_LONG)
      trigger = (ask <= farthest - distance);
   else
      trigger = (bid >= farthest + distance);

   if(!trigger)
      return;

   double nextLot = m_in.lotInitial * MathPow(m_in.martinMultiplier, count);
   nextLot = NormalizeVolume(m_symbol, nextLot);
   if(nextLot <= 0.0)
      return;

   // 马丁加仓单不带止盈，由篮子退出（TryBasketExit）与对冲/减仓逻辑统一管理退出。
   OpenTrendOrder(side, nextLot, (side == SIDE_LONG) ? COMMENT_MARTIN_LONG : COMMENT_MARTIN_SHORT, 0.0);
  }

//+------------------------------------------------------------------+
//| 马丁篮子退出                                                       |
//+------------------------------------------------------------------+
   /// @brief 尝试马丁篮子退出：整体止盈 / 深层保本 / 超时止损，任一条件满足即整篮确认平仓。
   /// @param side 顺势方向。
   /// @return 已完成退出、或退出平仓未确认需下周期重试时返回 true（本周期不再加仓/对冲）；无退出条件满足返回 false。
   /// @note 篮子 = 旧方向首单 + 全部马丁单（CollectOldSidePositions 口径）；浮盈为各单 POSITION_PROFIT 合计（不含库存费，与普通对冲触发口径一致）。
   ///       平仓走 CloseOldSideAll 确认平仓：全部平净才切 IDLE；未平净时保持原状态，下周期重新评估条件并继续尝试
   ///       （超时条件恒成立；止盈/保本条件以当周期浮盈是否仍满足为准）。
bool CStateMachine::TryBasketExit(const ENUM_SIDE side)
  {
   if(m_in.basketTakeProfit <= 0.0 && m_in.basketBreakEvenLayers <= 0 && m_in.basketMaxHoldHours <= 0)
      return false;

   SPositionSnapshot list[];
   int count = CollectOldSidePositions(m_symbol, m_in.magic, side, list);
   if(count == 0)
      return false;

   double profit = 0.0;
   datetime oldest = 0;
   for(int i = 0; i < count; ++i)
     {
      profit += list[i].profit;
      if(oldest == 0 || list[i].open_time < oldest)
         oldest = list[i].open_time;
     }

   string reason = "";
   if(m_in.basketTakeProfit > 0.0 && profit >= m_in.basketTakeProfit)
      reason = "整体止盈";
   else if(m_in.basketBreakEvenLayers > 0 && count >= m_in.basketBreakEvenLayers && profit >= m_in.basketBreakEvenProfit)
      reason = "深层保本退出";
   else if(m_in.basketMaxHoldHours > 0 && oldest > 0 && (TimeCurrent() - oldest) >= (long)m_in.basketMaxHoldHours * 3600)
      reason = "超时止损";

   if(reason == "")
      return false;

   if(CloseOldSideAll(side))
     {
      PrintFormat("马丁篮子退出（%s）：方向=%d，层数=%d，篮子浮盈=%.2f，已整篮平仓，状态机回到 IDLE。",
                  reason, (int)side, count, profit);
      m_state = STATE_IDLE;
      m_currentSide = SIDE_NONE;
      m_strongReducing = false;
      m_reduceRefSet = false;
     }
   else
     {
      PrintFormat("马丁篮子退出（%s）平仓未确认：方向=%d，层数=%d，篮子浮盈=%.2f，保持原状态、下周期继续重试。",
                  reason, (int)side, count, profit);
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 普通对冲                                                            |
//+------------------------------------------------------------------+
   /// @brief 尝试进入普通浮亏对冲。
   /// @param side 顺势方向。
   /// @param regime ADX 分段。
void CStateMachine::TryNormalHedge(const ENUM_SIDE side, const ENUM_ADX_REGIME regime)
  {
   if(regime == REGIME_STRONG)
      return;
   if(CountByCommentPrefix(m_symbol, m_in.magic, COMMENT_HEDGE_NORMAL) > 0)
      return;

   double profit = 0.0;
   if(!GetOldSideProfit(side, profit))
      return;

   if(profit <= -m_in.hedgeTriggerLoss)
     {
      ENUM_SIDE hedgeSide = OppositeSide(side);
      if(m_hedge.OpenHedge(hedgeSide, m_in.hedgeNormalLot, COMMENT_HEDGE_NORMAL))
        {
         m_state = STATE_HEDGED_NORMAL;
         m_currentSide = side;
         m_switchCooldownRemaining = m_in.stateSwitchCoolBars;
        }
     }
  }

//+------------------------------------------------------------------+
//| 普通对冲状态处理                                                     |
//+------------------------------------------------------------------+
   /// @brief 普通浮亏对冲状态处理。
void CStateMachine::HandleHedgedNormal()
  {
   ENUM_SIDE side = m_currentSide;
   if(side == SIDE_NONE)
     {
      m_state = STATE_IDLE;
      return;
     }

   // 退出意图粘性重试：上次退出平仓未确认时，不论当前盈亏是否仍满足条件都继续重试全平，避免退出意图丢失。
   if(m_hedgedNormalClosePending)
     {
      if(CloseOldSideAll(side) && m_hedge.CloseByPrefixConfirmed(COMMENT_HEDGE_NORMAL))
        {
         m_hedgedNormalClosePending = false;
         m_state = STATE_IDLE;
         m_currentSide = SIDE_NONE;
        }
      else
        {
         PrintFormat("普通对冲退出平仓重试未完成：仍有残留持仓，保持原状态、下周期继续重试。");
        }
      return;
     }

   // 孤儿清理：旧仓已空（如被外部平掉）时只剩对冲单，直接平掉对冲单回 IDLE，避免对冲单无人管理。
   if(CountOldSide(side) == 0)
     {
      if(m_hedge.CloseByPrefixConfirmed(COMMENT_HEDGE_NORMAL))
        {
         m_state = STATE_IDLE;
         m_currentSide = SIDE_NONE;
        }
      else
        {
         PrintFormat("普通对冲旧仓已空但对冲单平仓未确认，保持原状态、下周期继续重试。");
        }
      return;
     }

   double groupProfit = 0.0;
   GetOldSideProfit(side, groupProfit);

   double hedgeProfit = 0.0;
   GetGroupProfitByPrefix(m_symbol, m_in.magic, COMMENT_HEDGE_NORMAL, hedgeProfit);

   if(groupProfit + hedgeProfit >= 0.0)
     {
      if(CloseOldSideAll(side) && m_hedge.CloseByPrefixConfirmed(COMMENT_HEDGE_NORMAL))
        {
         m_state = STATE_IDLE;
         m_currentSide = SIDE_NONE;
        }
      else
        {
         m_hedgedNormalClosePending = true;
         PrintFormat("普通对冲退出平仓未确认：仍有残留持仓，保持原状态、下周期粘性重试。");
        }
     }
   else if(m_in.allowMartinInNormalHedge)
     {
      ENUM_ADX_REGIME regime = m_market.GetAdxRegime();
      if(regime == REGIME_MODERATE)
         TryAddMartin(side);
     }
  }

//+------------------------------------------------------------------+
//| 进入反转对冲减仓                                                     |
//+------------------------------------------------------------------+
   /// @brief 进入反转对冲减仓模式。
   /// @param side 旧方向。
   /// @param rev 反转信号。
void CStateMachine::EnterReversalHedge(const ENUM_SIDE side, const ENUM_REVERSAL_SIGNAL rev)
  {
   double oldVolume = GetOldSideVolume(side);
   if(oldVolume <= 0.0)
      return;

   double hedgeLot = NormalizeVolume(m_symbol, oldVolume * m_in.hedgeReduceRatio);
   if(hedgeLot <= 0.0)
      return;

   ENUM_SIDE hedgeSide = OppositeSide(side);
   if(!m_reversalHedgeOpened)
     {
      if(!m_hedge.OpenHedge(hedgeSide, hedgeLot, COMMENT_HEDGE_REVERSAL))
         return;
      m_reversalHedgeOpened = true;
     }

   m_state = STATE_HEDGED_REVERSAL;
   m_currentSide = side;
   m_reversalBars = 1;
   StartReduce(side);
   m_strongReducing = false;
   m_switchCooldownRemaining = m_in.stateSwitchCoolBars;
  }

//+------------------------------------------------------------------+
//| 反转对冲减仓状态处理                                                  |
//+------------------------------------------------------------------+
   /// @brief 反转对冲减仓状态处理。
void CStateMachine::HandleHedgedReversal()
  {
   ENUM_SIDE side = m_currentSide;
   if(side == SIDE_NONE)
     {
      m_state = STATE_IDLE;
      return;
     }

   ENUM_REVERSAL_SIGNAL rev = m_market.GetReversalSignal();
   bool stillAgainst = IsReversalAgainst(side, rev);

   // 假反转：信号消失，平掉反转对冲单，恢复原马丁；平仓未确认时保持原状态、不清标志，下周期重试。
   if(!stillAgainst)
     {
      if(m_hedge.CloseByPrefixConfirmed(COMMENT_HEDGE_REVERSAL))
        {
         m_reversalHedgeOpened = false;
         m_state = (side == SIDE_LONG) ? STATE_MARTIN_LONG : STATE_MARTIN_SHORT;
         m_currentSide = side;
         m_reduceRefSet = false;
         m_strongReducing = false;
         m_switchCooldownRemaining = m_in.stateSwitchCoolBars;
        }
      else
        {
         PrintFormat("假反转恢复平仓未确认：反转对冲单仍有残留，保持反转对冲状态、下周期重试。");
        }
      return;
     }

   // 真反转持续：按已收盘 H1 计数
   if(m_newH1)
      m_reversalBars++;

   // 确认后逐层平旧仓
   if(m_reversalBars >= m_in.reversalConfirmBars)
      TryReduce(side);

   // 旧仓清空 -> 平掉工具对冲单，回 IDLE 等新方向突破；平仓未确认时保持原状态，下周期重试。
   if(CountOldSide(side) == 0)
     {
      if(m_hedge.CloseByPrefixConfirmed(COMMENT_HEDGE_REVERSAL))
        {
         m_reversalHedgeOpened = false;
         m_state = STATE_IDLE;
         m_currentSide = SIDE_NONE;
         m_reduceRefSet = false;
         m_strongReducing = false;
        }
      else
        {
         PrintFormat("反转减仓旧仓已空但工具对冲单平仓未确认，保持反转对冲状态、下周期重试。");
        }
     }
  }

//+------------------------------------------------------------------+
//| 冷却状态处理                                                         |
//+------------------------------------------------------------------+
   /// @brief 风控冷却状态处理。
void CStateMachine::HandleCooldown()
  {
   if(m_cooldownRemaining <= 0)
     {
      m_state = STATE_IDLE;
      m_currentSide = SIDE_NONE;
      m_strongReducing = false;
      m_reduceRefSet = false;
      m_reversalHedgeOpened = false;
      m_hedgedNormalClosePending = false;
     }
  }

#endif
