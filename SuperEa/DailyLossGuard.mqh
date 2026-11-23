//+------------------------------------------------------------------+
//|                                               DailyLossGuard.mqh |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#ifndef SUPEREA_DAILY_LOSS_GUARD_MQH
#define SUPEREA_DAILY_LOSS_GUARD_MQH

#include <Trade/Trade.mqh>

/// @brief 当日盈亏统计快照结构体，所有金额单位均为账户货币。
struct DailyLossSnapshot {
   /// @brief 数据是否完整有效；历史读取失败或存在 NaN/无穷大数值时为 false。
   bool     valid;
   /// @brief 统计起始时间（交易服务器当日 00:00:00，单位为秒）。
   datetime dayStart;
   /// @brief 统计时刻的交易服务器时间（单位为秒）。
   datetime serverTime;
   /// @brief 当日已平仓交易净盈亏（含利润、隔夜息、手续费与费用，单位为账户货币，负值表示亏损）。
   double   realizedPnl;
   /// @brief 当前全部持仓浮动盈亏与隔夜息之和（单位为账户货币，负值表示浮亏）。
   double   floatingPnl;
   /// @brief 当日总净盈亏（realizedPnl + floatingPnl，单位为账户货币）。
   double   totalPnl;
   /// @brief 当日亏损金额（totalPnl < 0 时为 -totalPnl，否则为 0.0，单位为账户货币）。
   double   dailyLoss;
   /// @brief 统计时刻账户当前持仓总笔数。
   int      positionCount;
   /// @brief 统计时刻账户当前挂单总笔数。
   int      pendingOrderCount;

   /// @brief 重置快照全部字段为初始不可用状态。
   void Reset() {
      valid = false;
      dayStart = 0;
      serverTime = 0;
      realizedPnl = 0.0;
      floatingPnl = 0.0;
      totalPnl = 0.0;
      dailyLoss = 0.0;
      positionCount = 0;
      pendingOrderCount = 0;
   }
};

/// @brief 批量撤单与全平执行结果统计结构体。
struct DailyLossLiquidationReport {
   /// @brief 本次平仓成功的持仓笔数。
   int closedPositions;
   /// @brief 本次平仓失败的持仓笔数。
   int failedPositions;
   /// @brief 本次撤单成功的挂单笔数。
   int deletedOrders;
   /// @brief 本次撤单失败的挂单笔数。
   int failedOrders;

   /// @brief 重置全部统计计数为 0。
   void Reset() {
      closedPositions = 0;
      failedPositions = 0;
      deletedOrders = 0;
      failedOrders = 0;
   }
};

/// @brief 计算给定交易服务器时间对应的当日零点（00:00:00）。
/// @param serverTime 交易服务器时间戳，单位为秒。
/// @return 当日 00:00:00 的时间戳，单位为秒；输入小于等于 0 时返回 0。
datetime CalcServerDayStart(const datetime serverTime) {
   if(serverTime <= 0)
      return 0;
   MqlDateTime dt;
   TimeToStruct(serverTime, dt);
   dt.hour = 0;
   dt.min = 0;
   dt.sec = 0;
   return StructToTime(dt);
}

/// @brief 将当日总净盈亏换算为非负的当日亏损金额。
/// @param totalPnl 当日总净盈亏（已平仓净盈亏与浮动盈亏之和），单位为账户货币，负值表示亏损。
/// @return 当 totalPnl 为有限负数时返回 -totalPnl，否则返回 0.0。
double CalcDailyLossAmount(const double totalPnl) {
   if(!MathIsValidNumber(totalPnl) || totalPnl >= 0.0)
      return 0.0;
   return -totalPnl;
}

/// @brief 判断当日总净盈亏是否已达到或超过每日最大亏损上限。
/// @param totalPnl 当日总净盈亏（已平仓净盈亏与浮动盈亏之和），单位为账户货币，负值表示亏损。
/// @param maxLossAmount 每日最大亏损金额上限，单位为账户货币，必须为大于 0 的有限数值。
/// @return 当日亏损金额大于或等于上限（即 totalPnl <= -maxLossAmount）时返回 true；未达到上限或参数无效时返回 false。
/// @note 相等边界视为已触发风控，避免后续点差或滑点导致当日亏损继续扩大超过上限。
bool IsDailyLossThresholdReached(const double totalPnl, const double maxLossAmount) {
   if(!MathIsValidNumber(totalPnl) || !MathIsValidNumber(maxLossAmount) || maxLossAmount <= 0.0)
      return false;
   return CalcDailyLossAmount(totalPnl) >= maxLossAmount;
}

/// @brief 校验每日最大亏损配置参数是否合法。
/// @param enabled 是否启用每日最大亏损控制。
/// @param maxLossAmount 每日最大亏损金额上限，单位为账户货币。
/// @return 未启用，或已启用且上限为大于 0 的有限数值时返回 true；否则返回 false。
bool ValidateDailyMaxLossConfig(const bool enabled, const double maxLossAmount) {
   if(!enabled)
      return true;
   return MathIsValidNumber(maxLossAmount) && maxLossAmount > 0.0;
}

/// @brief 判断平仓请求的交易服务器返回码是否表示成功或已受理。
/// @param retcode 交易服务器返回码（MqlTradeResult.retcode）。
/// @return 返回码为 TRADE_RETCODE_DONE、TRADE_RETCODE_DONE_PARTIAL 或 TRADE_RETCODE_PLACED 时返回 true。
bool IsCloseRetcodeSuccess(const uint retcode) {
   return (retcode == TRADE_RETCODE_DONE ||
           retcode == TRADE_RETCODE_DONE_PARTIAL ||
           retcode == TRADE_RETCODE_PLACED);
}

/// @brief 判断撤单请求的交易服务器返回码是否表示成功或已受理。
/// @param retcode 交易服务器返回码（MqlTradeResult.retcode）。
/// @return 返回码为 TRADE_RETCODE_DONE 或 TRADE_RETCODE_PLACED 时返回 true。
bool IsDeleteRetcodeSuccess(const uint retcode) {
   return (retcode == TRADE_RETCODE_DONE ||
           retcode == TRADE_RETCODE_PLACED);
}

/// @brief 每日最大亏损风控守护类：统计账户当日已平仓与浮动盈亏，触发上限后当日锁定并自动全平全部持仓与挂单。
class DailyLossGuard {
private:
   /// @brief 标准交易执行器，用于按稳定 ticket 快照执行撤单与平仓。
   CTrade   m_trade;
   /// @brief 是否启用每日最大亏损控制开关。
   bool     m_enabled;
   /// @brief 每日最大亏损金额上限，单位为账户货币，必须大于 0。
   double   m_maxLossAmount;
   /// @brief 平仓允许的最大滑点偏差，单位为点（points）。
   ulong    m_deviationPoints;
   /// @brief 平仓或撤单失败后的重试冷却时长，单位为秒。
   int      m_retryCooldownSec;
   /// @brief 历史读取或权限异常日志的限流间隔，单位为秒。
   int      m_errorLogCooldownSec;
   /// @brief 重复全平成功通知的限流间隔，单位为秒。
   int      m_actionNotifyCooldownSec;
   /// @brief 全平失败通知的限流间隔，单位为秒。
   int      m_failureNotifyCooldownSec;
   /// @brief 已触发每日最大亏损熔断的交易服务器当日零点时间戳（单位为秒）；0 表示当日未触发。
   datetime m_breachedDayStart;
   /// @brief 最近一次已发送首次熔断通知的交易服务器当日零点时间戳（单位为秒）。
   datetime m_lastNotifiedDayStart;
   /// @brief 最近一次全平或撤单出现失败时的交易服务器时间（单位为秒）；全部成功时归零。
   datetime m_lastFailureTime;
   /// @brief 最近一次输出错误日志时的交易服务器时间（单位为秒）。
   datetime m_lastErrorLogTime;
   /// @brief 最近一次生成全平成功通知时的交易服务器时间（单位为秒）。
   datetime m_lastActionNotifyTime;
   /// @brief 最近一次生成全平失败通知时的交易服务器时间（单位为秒）。
   datetime m_lastFailureNotifyTime;
   /// @brief 防重入标记，避免同一执行链路内递归触发全平。
   bool     m_isEnforcing;

   /// @brief 检测是否进入新的交易服务器自然日，若是则重置当日熔断与节流状态。
   /// @param dayStart 当前交易服务器当日 00:00:00 时间戳，单位为秒。
   void     ResetIfNewDay(const datetime dayStart);

   /// @brief 按限流间隔打印错误日志，避免休市或历史异常时刷屏。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @param message 日志正文。
   void     LogThrottledError(const datetime serverTime, const string message);

   /// @brief 检查终端、账户及指定品种是否允许执行平仓或撤单操作。
   /// @param symbol 待检查的交易品种。
   /// @param requireValidQuote 是否要求品种具备有效买卖报价（平仓为 true，撤单为 false）。
   /// @param reason 输出不可交易的原因说明。
   /// @return 允许发送交易请求时返回 true，否则返回 false。
   bool     CanExecuteCloseOrDelete(const string symbol, const bool requireValidQuote, string &reason);

   /// @brief 读取账户交易服务器当日已平仓净盈亏与当前全部持仓浮动盈亏。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @param dayStart 当前交易服务器当日 00:00:00 时间戳，单位为秒。
   /// @param snapshot 输出当日盈亏快照；任一历史或浮点校验失败时 valid 为 false。
   /// @return 历史与持仓数据均完整有效时返回 true，否则返回 false。
   /// @note 仅统计 DEAL_TYPE_BUY 与 DEAL_TYPE_SELL 成交，排除出入金与信用调整；包含利润、隔夜息、手续费与费用。
   bool     TryBuildSnapshot(const datetime serverTime, const datetime dayStart, DailyLossSnapshot &snapshot);

   /// @brief 基于稳定的 ticket 快照撤销全部挂单并平掉全部持仓。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @param report 输出本次批量撤单与平仓的成功和失败笔数。
   /// @note 先撤全部挂单再平全部持仓，逐笔检查返回值与 ResultRetcode，记录部分成功状态且不阻塞重试。
   void     LiquidateAllAccountOrders(const datetime serverTime, DailyLossLiquidationReport &report);

public:
   /// @brief 构造每日最大亏损风控守护对象并初始化默认参数与状态。
   DailyLossGuard();

   /// @brief 配置每日最大亏损开关与金额上限，并重置当日熔断缓存以便按新配置重新评估。
   /// @param enabled 是否启用每日最大亏损控制。
   /// @param maxLossAmount 每日最大亏损金额上限，单位为账户货币，启用时必须大于 0。
   /// @return 参数合法时返回 true；已启用但上限无效时禁用风控并返回 false。
   bool     Configure(const bool enabled, const double maxLossAmount);

   /// @brief 查询每日最大亏损控制当前是否处于启用状态。
   /// @return 已启用且上限有效时返回 true，否则返回 false。
   bool     IsEnabled() const;

   /// @brief 查询当前交易日是否已处于每日最大亏损熔断状态。
   /// @param serverTime 待查询的交易服务器时间，单位为秒。
   /// @return 已启用且在 serverTime 所在交易日已触发熔断时返回 true。
   bool     IsBreachedOnDay(const datetime serverTime) const;

   /// @brief 执行一次每日最大亏损检查；若当日亏损达到或超过上限，则触发熔断并在存在任何持仓或挂单时全平撤单。
   /// @param noticeMessage 输出需要推送给外部通知通道的中文提示文本；无需发送通知时为空字符串。
   /// @return 当日已触发每日最大亏损熔断时返回 true；未启用、数据不可用或未达上限时返回 false。
   /// @note 本方法非阻塞，不调用 Sleep；存在平仓失败时会按冷却间隔退避，等待后续报价或定时器重试。
   bool     Enforce(string &noticeMessage);
};

/// @brief 构造每日最大亏损风控守护对象并初始化默认参数与状态。
DailyLossGuard::DailyLossGuard() {
   m_enabled = false;
   m_maxLossAmount = 0.0;
   m_deviationPoints = 100;
   m_retryCooldownSec = 3;
   m_errorLogCooldownSec = 30;
   m_actionNotifyCooldownSec = 10;
   m_failureNotifyCooldownSec = 60;
   m_breachedDayStart = 0;
   m_lastNotifiedDayStart = 0;
   m_lastFailureTime = 0;
   m_lastErrorLogTime = 0;
   m_lastActionNotifyTime = 0;
   m_lastFailureNotifyTime = 0;
   m_isEnforcing = false;
   m_trade.SetAsyncMode(false);
}

/// @brief 配置每日最大亏损开关与金额上限，并重置当日熔断缓存。
/// @note 配置变更后由下一次 Enforce 按最新上限重新判定是否触发熔断。
bool DailyLossGuard::Configure(const bool enabled, const double maxLossAmount) {
   m_breachedDayStart = 0;
   m_lastNotifiedDayStart = 0;
   m_lastFailureTime = 0;
   m_lastErrorLogTime = 0;
   m_lastActionNotifyTime = 0;
   m_lastFailureNotifyTime = 0;
   m_isEnforcing = false;

   if(!ValidateDailyMaxLossConfig(enabled, maxLossAmount)) {
      m_enabled = false;
      m_maxLossAmount = 0.0;
      PrintFormat("[每日最大亏损风控] 配置无效：已启用但每日最大亏损金额=%.4f 必须大于 0", maxLossAmount);
      return false;
   }

   m_enabled = enabled;
   m_maxLossAmount = enabled ? maxLossAmount : 0.0;
   m_trade.SetDeviationInPoints(m_deviationPoints);
   return true;
}

/// @brief 查询每日最大亏损控制当前是否处于启用状态。
bool DailyLossGuard::IsEnabled() const {
   return m_enabled && MathIsValidNumber(m_maxLossAmount) && m_maxLossAmount > 0.0;
}

/// @brief 查询指定交易服务器时间所在自然日是否已触发每日最大亏损熔断。
bool DailyLossGuard::IsBreachedOnDay(const datetime serverTime) const {
   if(!IsEnabled())
      return false;
   datetime dayStart = CalcServerDayStart(serverTime);
   return (dayStart > 0 && m_breachedDayStart == dayStart);
}

/// @brief 跨入新交易服务器自然日时重置熔断标记与限流时间戳。
void DailyLossGuard::ResetIfNewDay(const datetime dayStart) {
   if(m_breachedDayStart > 0 && m_breachedDayStart != dayStart) {
      PrintFormat("[每日最大亏损风控] 跨入新交易日(%s)，自动解除上一交易日(%s)的熔断状态",
                  TimeToString(dayStart, TIME_DATE),
                  TimeToString(m_breachedDayStart, TIME_DATE));
      m_breachedDayStart = 0;
      m_lastNotifiedDayStart = 0;
      m_lastFailureTime = 0;
      m_lastErrorLogTime = 0;
      m_lastActionNotifyTime = 0;
      m_lastFailureNotifyTime = 0;
   }
}

/// @brief 按限流间隔记录错误日志，避免频繁打印重复错误。
void DailyLossGuard::LogThrottledError(const datetime serverTime, const string message) {
   if(m_lastErrorLogTime == 0 || (serverTime - m_lastErrorLogTime) >= m_errorLogCooldownSec) {
      m_lastErrorLogTime = serverTime;
      Print(message);
   }
}

/// @brief 检查终端连接、账户权限、品种交易模式及报价是否满足平仓或撤单条件。
/// @note 允许在 SYMBOL_TRADE_MODE_CLOSEONLY 模式下执行平仓和撤单；回测环境下不强制检查终端在线状态。
bool DailyLossGuard::CanExecuteCloseOrDelete(const string symbol, const bool requireValidQuote, string &reason) {
   reason = "";
   bool isTester = (bool)MQLInfoInteger(MQL_TESTER);
   if(!isTester && !TerminalInfoInteger(TERMINAL_CONNECTED)) {
      reason = "终端未连接交易服务器";
      return false;
   }
   if(!TerminalInfoInteger(TERMINAL_TRADE_ALLOWED)) {
      reason = "终端未开启自动交易权限";
      return false;
   }
   if(!MQLInfoInteger(MQL_TRADE_ALLOWED)) {
      reason = "EA 未被授予自动交易权限";
      return false;
   }
   if(!AccountInfoInteger(ACCOUNT_TRADE_ALLOWED) || !AccountInfoInteger(ACCOUNT_TRADE_EXPERT)) {
      reason = "账户未允许 EA 自动交易";
      return false;
   }

   ENUM_SYMBOL_TRADE_MODE tradeMode = (ENUM_SYMBOL_TRADE_MODE)SymbolInfoInteger(symbol, SYMBOL_TRADE_MODE);
   if(tradeMode == SYMBOL_TRADE_MODE_DISABLED) {
      reason = "品种当前禁止交易";
      return false;
   }

   if(requireValidQuote) {
      double bid = SymbolInfoDouble(symbol, SYMBOL_BID);
      double ask = SymbolInfoDouble(symbol, SYMBOL_ASK);
      if(!MathIsValidNumber(bid) || !MathIsValidNumber(ask) || bid <= 0.0 || ask <= 0.0) {
         reason = "品种当前无有效买卖报价";
         return false;
      }
   }
   return true;
}

/// @brief 构建交易服务器当日的完整盈亏快照，实现见类声明处说明。
/// @note 历史查询上限向后预留 60 秒以防成交时间戳抖动；任何历史或浮点无效时返回 false 且不输出半成品快照。
bool DailyLossGuard::TryBuildSnapshot(const datetime serverTime, const datetime dayStart, DailyLossSnapshot &snapshot) {
   snapshot.Reset();
   if(serverTime <= 0 || dayStart <= 0)
      return false;

   ResetLastError();
   if(!HistorySelect(dayStart, serverTime + 60)) {
      int err = GetLastError();
      LogThrottledError(serverTime,
                        StringFormat("[每日最大亏损风控] 读取当日成交历史失败，dayStart=%s serverTime=%s err=%d",
                                     TimeToString(dayStart, TIME_DATE | TIME_SECONDS),
                                     TimeToString(serverTime, TIME_DATE | TIME_SECONDS),
                                     err));
      return false;
   }

   int dealsTotal = HistoryDealsTotal();
   double realized = 0.0;
   for(int i = 0; i < dealsTotal; i++) {
      ulong dealTicket = HistoryDealGetTicket(i);
      if(dealTicket == 0)
         continue;

      datetime dealTime = (datetime)HistoryDealGetInteger(dealTicket, DEAL_TIME);
      if(dealTime < dayStart)
         continue;

      long dealType = HistoryDealGetInteger(dealTicket, DEAL_TYPE);
      if(dealType != DEAL_TYPE_BUY && dealType != DEAL_TYPE_SELL)
         continue;

      double dealProfit = HistoryDealGetDouble(dealTicket, DEAL_PROFIT);
      double dealSwap = HistoryDealGetDouble(dealTicket, DEAL_SWAP);
      double dealCommission = HistoryDealGetDouble(dealTicket, DEAL_COMMISSION);
      double dealFee = HistoryDealGetDouble(dealTicket, DEAL_FEE);
      if(!MathIsValidNumber(dealProfit) || !MathIsValidNumber(dealSwap) ||
         !MathIsValidNumber(dealCommission) || !MathIsValidNumber(dealFee)) {
         LogThrottledError(serverTime,
                           StringFormat("[每日最大亏损风控] 当日成交包含非法数值，dealTicket=%I64u", dealTicket));
         return false;
      }
      realized += dealProfit + dealSwap + dealCommission + dealFee;
   }

   int posTotal = PositionsTotal();
   double floating = 0.0;
   for(int i = 0; i < posTotal; i++) {
      ulong posTicket = PositionGetTicket(i);
      if(posTicket == 0)
         continue;
      double posProfit = PositionGetDouble(POSITION_PROFIT);
      double posSwap = PositionGetDouble(POSITION_SWAP);
      if(!MathIsValidNumber(posProfit) || !MathIsValidNumber(posSwap)) {
         LogThrottledError(serverTime,
                           StringFormat("[每日最大亏损风控] 当前持仓包含非法盈亏数值，posTicket=%I64u", posTicket));
         return false;
      }
      floating += posProfit + posSwap;
   }

   double totalPnl = realized + floating;
   if(!MathIsValidNumber(totalPnl))
      return false;

   snapshot.valid = true;
   snapshot.dayStart = dayStart;
   snapshot.serverTime = serverTime;
   snapshot.realizedPnl = realized;
   snapshot.floatingPnl = floating;
   snapshot.totalPnl = totalPnl;
   snapshot.dailyLoss = CalcDailyLossAmount(totalPnl);
   snapshot.positionCount = posTotal;
   snapshot.pendingOrderCount = OrdersTotal();
   return true;
}

/// @brief 先生成全部挂单与持仓的稳定 ticket 快照，再逐笔撤单与平仓，实现见类声明处说明。
/// @note 每笔交易都会调用 ResetLastError 并同时检查函数返回值与 ResultRetcode。
void DailyLossGuard::LiquidateAllAccountOrders(const datetime serverTime, DailyLossLiquidationReport &report) {
   report.Reset();

   // 1. 生成全部挂单 ticket 快照
   int ordCount = OrdersTotal();
   ulong orderTickets[];
   ArrayResize(orderTickets, ordCount);
   int orderSnapshotSize = 0;
   for(int i = 0; i < ordCount; i++) {
      ulong ticket = OrderGetTicket(i);
      if(ticket > 0) {
         orderTickets[orderSnapshotSize] = ticket;
         orderSnapshotSize++;
      }
   }
   ArrayResize(orderTickets, orderSnapshotSize);

   // 2. 生成全部持仓 ticket 快照
   int posCount = PositionsTotal();
   ulong positionTickets[];
   ArrayResize(positionTickets, posCount);
   int posSnapshotSize = 0;
   for(int i = 0; i < posCount; i++) {
      ulong ticket = PositionGetTicket(i);
      if(ticket > 0) {
         positionTickets[posSnapshotSize] = ticket;
         posSnapshotSize++;
      }
   }
   ArrayResize(positionTickets, posSnapshotSize);

   // 3. 逐笔撤销挂单，防止平仓过程中挂单成交
   for(int i = 0; i < orderSnapshotSize; i++) {
      ulong ticket = orderTickets[i];
      if(!OrderSelect(ticket))
         continue;

      string symbol = OrderGetString(ORDER_SYMBOL);
      long magic = OrderGetInteger(ORDER_MAGIC);
      string denyReason = "";
      if(!CanExecuteCloseOrDelete(symbol, false, denyReason)) {
         report.failedOrders++;
         LogThrottledError(serverTime,
                           StringFormat("[每日最大亏损风控] 撤单跳过：原因=%s symbol=%s order=%I64u magic=%I64d",
                                        denyReason, symbol, ticket, magic));
         continue;
      }

      ResetLastError();
      bool sent = m_trade.OrderDelete(ticket);
      int lastErr = GetLastError();
      uint retcode = m_trade.ResultRetcode();
      if(sent && IsDeleteRetcodeSuccess(retcode)) {
         report.deletedOrders++;
         PrintFormat("[每日最大亏损风控] 撤单成功：symbol=%s order=%I64u magic=%I64d retcode=%u",
                     symbol, ticket, magic, retcode);
      } else {
         report.failedOrders++;
         PrintFormat("[每日最大亏损风控] 撤单失败：symbol=%s order=%I64u magic=%I64d sent=%s retcode=%u(%s) err=%d",
                     symbol, ticket, magic, sent ? "true" : "false",
                     retcode, m_trade.ResultRetcodeDescription(), lastErr);
      }
   }

   // 4. 逐笔平掉持仓
   for(int i = 0; i < posSnapshotSize; i++) {
      ulong ticket = positionTickets[i];
      if(!PositionSelectByTicket(ticket))
         continue;

      string symbol = PositionGetString(POSITION_SYMBOL);
      long magic = PositionGetInteger(POSITION_MAGIC);
      double volume = PositionGetDouble(POSITION_VOLUME);
      string denyReason = "";
      if(!CanExecuteCloseOrDelete(symbol, true, denyReason)) {
         report.failedPositions++;
         LogThrottledError(serverTime,
                           StringFormat("[每日最大亏损风控] 平仓跳过：原因=%s symbol=%s ticket=%I64u magic=%I64d lots=%.4f",
                                        denyReason, symbol, ticket, magic, volume));
         continue;
      }

      m_trade.SetTypeFillingBySymbol(symbol);
      m_trade.SetDeviationInPoints(m_deviationPoints);

      ResetLastError();
      bool sent = m_trade.PositionClose(ticket, m_deviationPoints);
      int lastErr = GetLastError();
      uint retcode = m_trade.ResultRetcode();
      if(sent && IsCloseRetcodeSuccess(retcode)) {
         report.closedPositions++;
         PrintFormat("[每日最大亏损风控] 平仓成功：symbol=%s ticket=%I64u magic=%I64d lots=%.4f retcode=%u deal=%I64u",
                     symbol, ticket, magic, volume, retcode, m_trade.ResultDeal());
      } else {
         report.failedPositions++;
         PrintFormat("[每日最大亏损风控] 平仓失败：symbol=%s ticket=%I64u magic=%I64d lots=%.4f sent=%s retcode=%u(%s) err=%d",
                     symbol, ticket, magic, volume, sent ? "true" : "false",
                     retcode, m_trade.ResultRetcodeDescription(), lastErr);
      }
   }
}

/// @brief 执行每日最大亏损风控判定与全平撤单，实现见类声明处说明。
bool DailyLossGuard::Enforce(string &noticeMessage) {
   noticeMessage = "";
   if(!IsEnabled())
      return false;
   if(m_isEnforcing)
      return (m_breachedDayStart > 0);

   datetime serverTime = TimeCurrent();
   datetime dayStart = CalcServerDayStart(serverTime);
   if(dayStart <= 0)
      return false;

   ResetIfNewDay(dayStart);

   m_isEnforcing = true;
   bool triggeredNow = false;
   DailyLossSnapshot snapshot;
   snapshot.Reset();

   if(m_breachedDayStart == dayStart) {
      int currentPositions = PositionsTotal();
      int currentOrders = OrdersTotal();
      if(currentPositions <= 0 && currentOrders <= 0) {
         m_isEnforcing = false;
         return true;
      }
      TryBuildSnapshot(serverTime, dayStart, snapshot);
   } else {
      if(!TryBuildSnapshot(serverTime, dayStart, snapshot)) {
         m_isEnforcing = false;
         return false;
      }
      if(!IsDailyLossThresholdReached(snapshot.totalPnl, m_maxLossAmount)) {
         m_isEnforcing = false;
         return false;
      }
      m_breachedDayStart = dayStart;
      triggeredNow = true;
      PrintFormat("[每日最大亏损风控] 触发熔断！服务器时间=%s 当日净盈亏=%.2f(已平仓=%.2f, 浮动=%.2f) 当日亏损=%.2f 上限=%.2f 持仓=%d 挂单=%d",
                  TimeToString(serverTime, TIME_DATE | TIME_SECONDS),
                  snapshot.totalPnl, snapshot.realizedPnl, snapshot.floatingPnl,
                  snapshot.dailyLoss, m_maxLossAmount,
                  snapshot.positionCount, snapshot.pendingOrderCount);
   }

   int posTotal = PositionsTotal();
   int ordTotal = OrdersTotal();
   if(posTotal <= 0 && ordTotal <= 0) {
      if(triggeredNow && m_lastNotifiedDayStart != dayStart) {
         m_lastNotifiedDayStart = dayStart;
         noticeMessage = StringFormat("[每日最大亏损风控] 已触发！当日净盈亏=%.2f（已平仓=%.2f，浮动=%.2f），当日亏损=%.2f，上限=%.2f；当前无持仓和挂单，当日后续出现订单将自动全平。",
                                      snapshot.totalPnl, snapshot.realizedPnl, snapshot.floatingPnl,
                                      snapshot.dailyLoss, m_maxLossAmount);
      }
      m_isEnforcing = false;
      return true;
   }

   if(m_lastFailureTime > 0 && (serverTime - m_lastFailureTime) < m_retryCooldownSec) {
      m_isEnforcing = false;
      return true;
   }

   DailyLossLiquidationReport report;
   report.Reset();
   LiquidateAllAccountOrders(serverTime, report);

   if(report.failedPositions > 0 || report.failedOrders > 0) {
      m_lastFailureTime = serverTime;
      if(m_lastFailureNotifyTime == 0 || (serverTime - m_lastFailureNotifyTime) >= m_failureNotifyCooldownSec) {
         m_lastFailureNotifyTime = serverTime;
         noticeMessage = StringFormat("[每日最大亏损风控] 触发全平但存在失败！当日亏损=%.2f，上限=%.2f；平仓成功=%d/失败=%d，撤单成功=%d/失败=%d，稍后自动重试。",
                                      snapshot.valid ? snapshot.dailyLoss : m_maxLossAmount,
                                      m_maxLossAmount,
                                      report.closedPositions, report.failedPositions,
                                      report.deletedOrders, report.failedOrders);
      }
   } else {
      m_lastFailureTime = 0;
      if((triggeredNow || report.closedPositions > 0 || report.deletedOrders > 0) &&
         (triggeredNow || m_lastActionNotifyTime == 0 || (serverTime - m_lastActionNotifyTime) >= m_actionNotifyCooldownSec)) {
         m_lastActionNotifyTime = serverTime;
         m_lastNotifiedDayStart = dayStart;
         if(snapshot.valid) {
            noticeMessage = StringFormat("[每日最大亏损风控] 已执行全平！当日净盈亏=%.2f（已平仓=%.2f，浮动=%.2f），当日亏损=%.2f，上限=%.2f；平仓成功=%d，撤单成功=%d。",
                                         snapshot.totalPnl, snapshot.realizedPnl, snapshot.floatingPnl,
                                         snapshot.dailyLoss, m_maxLossAmount,
                                         report.closedPositions, report.deletedOrders);
         } else {
            noticeMessage = StringFormat("[每日最大亏损风控] 当日已熔断，检测到新订单并已执行全平！上限=%.2f；平仓成功=%d，撤单成功=%d。",
                                         m_maxLossAmount,
                                         report.closedPositions, report.deletedOrders);
         }
      }
   }

   m_isEnforcing = false;
   return true;
}

#endif // SUPEREA_DAILY_LOSS_GUARD_MQH
