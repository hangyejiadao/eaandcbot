//+------------------------------------------------------------------+
//|                                              SingleLossGuard.mqh |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#ifndef SUPEREA_SINGLE_LOSS_GUARD_MQH
#define SUPEREA_SINGLE_LOSS_GUARD_MQH

#include "./DailyLossGuard.mqh"

/// @brief 触发单笔最大止损金额保护的持仓快照结构体。
struct SingleLossBreachItem {
   /// @brief 持仓订单票号（POSITION_TICKET）。
   ulong  ticket;
   /// @brief 持仓交易品种名称。
   string symbol;
   /// @brief 持仓关联魔术码。
   long   magic;
   /// @brief 持仓手数（单位：手）。
   double volume;
   /// @brief 持仓当前浮动净盈亏（利润与隔夜息之和，单位：账户货币）。
   double floatingPnl;
   /// @brief 持仓当前亏损金额（非负值，单位：账户货币）。
   double lossAmount;

   /// @brief 重置全部字段为初始默认值。
   void Reset() {
      ticket = 0;
      symbol = "";
      magic = 0;
      volume = 0.0;
      floatingPnl = 0.0;
      lossAmount = 0.0;
   }
};

/// @brief 单笔最大止损金额风控执行结果统计结构体。
struct SingleLossExecutionReport {
   /// @brief 本次扫描中触发单笔止损上限的持仓笔数。
   int breachedCount;
   /// @brief 本次成功平仓的持仓笔数。
   int closedPositions;
   /// @brief 本次平仓失败或暂不可平仓的持仓笔数。
   int failedPositions;
   /// @brief 因处于单笔失败冷却期内而跳过重试的持仓笔数。
   int skippedCooldown;

   /// @brief 重置全部统计计数为 0。
   void Reset() {
      breachedCount = 0;
      closedPositions = 0;
      failedPositions = 0;
      skippedCooldown = 0;
   }
};

/// @brief 将单笔持仓浮动净盈亏换算为非负的亏损金额。
/// @param posPnl 单笔持仓浮动盈亏与隔夜息之和，单位为账户货币，负值表示浮亏。
/// @return 当 posPnl 为有限负数时返回 -posPnl，否则返回 0.0。
double CalcSinglePositionLossAmount(const double posPnl) {
   if(!MathIsValidNumber(posPnl) || posPnl >= 0.0)
      return 0.0;
   return -posPnl;
}

/// @brief 判断单笔持仓浮动净盈亏是否已达到或超过单笔最大止损金额上限。
/// @param posPnl 单笔持仓浮动盈亏与隔夜息之和，单位为账户货币，负值表示浮亏。
/// @param maxLossAmount 单笔最大止损金额上限，单位为账户货币，必须为大于 0 的有限数值。
/// @return 单笔亏损金额大于或等于上限（即 posPnl <= -maxLossAmount）时返回 true；否则返回 false。
/// @note 相等边界视为已触发止损，避免点差或滑点扩大单笔损失。
bool IsSingleLossThresholdReached(const double posPnl, const double maxLossAmount) {
   if(!MathIsValidNumber(posPnl) || !MathIsValidNumber(maxLossAmount) || maxLossAmount <= 0.0)
      return false;
   return CalcSinglePositionLossAmount(posPnl) >= maxLossAmount;
}

/// @brief 校验单笔最大止损金额配置参数是否合法。
/// @param enabled 是否启用单笔最大止损金额控制。
/// @param maxLossAmount 单笔最大止损金额上限，单位为账户货币。
/// @return 未启用，或已启用且上限为大于 0 的有限数值时返回 true；否则返回 false。
bool ValidateSingleMaxLossConfig(const bool enabled, const double maxLossAmount) {
   return ValidatePositiveLimitConfig(enabled, maxLossAmount);
}

/// @brief 单笔最大止损金额风控守护类：逐笔监控账户全部持仓浮亏，触及或超过上限时仅强平对应超限持仓，不锁死当日其余交易。
class SingleLossGuard {
private:
   /// @brief 标准交易执行器，用于按稳定 ticket 快照强平单笔超限持仓。
   CTrade   m_trade;
   /// @brief 是否启用单笔最大止损金额控制开关。
   bool     m_enabled;
   /// @brief 单笔最大止损金额上限，单位为账户货币，启用时必须大于 0。
   double   m_maxLossAmount;
   /// @brief 平仓允许的最大滑点偏差，单位为点（points）。
   ulong    m_deviationPoints;
   /// @brief 单笔平仓失败后的重试冷却时长，单位为秒。
   int      m_retryCooldownSec;
   /// @brief 权限或数据异常日志限流间隔，单位为秒。
   int      m_errorLogCooldownSec;
   /// @brief 失败通知限流间隔，单位为秒。
   int      m_failureNotifyCooldownSec;
   /// @brief 最近一次输出限流错误日志的时间戳（单位为秒）。
   datetime m_lastErrorLogTime;
   /// @brief 最近一次发送平仓失败通知的时间戳（单位为秒）。
   datetime m_lastFailureNotifyTime;
   /// @brief 防重入标记，避免同一执行链路递归强平。
   bool     m_isEnforcing;
   /// @brief 处于重试冷却期的持仓票号缓存。
   ulong    m_failedTickets[];
   /// @brief 与 m_failedTickets 一一对应的最近失败时间戳缓存（单位为秒）。
   datetime m_failedTimes[];

   /// @brief 按限流间隔输出错误日志，防止休市或异常数据刷屏。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @param message 待打印日志文本。
   void     LogThrottledError(const datetime serverTime, const string message);

   /// @brief 清理已不在当前持仓列表中的历史失败票号冷却缓存，防止缓存无限增长。
   /// @param openTickets 当前仍处于持仓状态的全部票号快照数组。
   void     PruneCooldownCache(const ulong &openTickets[]);

   /// @brief 查询指定持仓票号当前是否仍处于失败重试冷却期内。
   /// @param ticket 持仓订单票号。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @return 在冷却期内返回 true，否则返回 false。
   bool     IsTicketInCooldown(const ulong ticket, const datetime serverTime) const;

   /// @brief 记录或刷新指定持仓票号的最近平仓失败时间戳。
   /// @param ticket 持仓订单票号。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   void     RecordTicketFailure(const ulong ticket, const datetime serverTime);

   /// @brief 从冷却缓存中移除指定持仓票号。
   /// @param ticket 持仓订单票号。
   void     ClearTicketFailure(const ulong ticket);

   /// @brief 扫描当前全部持仓，收集活跃票号列表与触发单笔最大止损上限的超限持仓快照。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @param targets 输出已达到或超过单笔最大止损金额的持仓快照数组。
   /// @param openTickets 输出当前全部有效持仓票号数组。
   void     CollectBreachedTargets(const datetime serverTime, SingleLossBreachItem &targets[], ulong &openTickets[]);

public:
   /// @brief 构造单笔最大止损风控守护对象并初始化默认参数与状态。
   SingleLossGuard();

   /// @brief 配置单笔最大止损金额开关与金额上限，并清空历史失败冷却缓存。
   /// @param enabled 是否启用单笔最大止损金额控制。
   /// @param maxLossAmount 单笔最大止损金额上限，单位为账户货币，启用时必须大于 0。
   /// @return 参数合法时返回 true；已启用但上限无效时禁用风控并返回 false。
   bool     Configure(const bool enabled, const double maxLossAmount);

   /// @brief 查询单笔最大止损金额控制当前是否处于启用状态。
   /// @return 已启用且上限有效时返回 true，否则返回 false。
   bool     IsEnabled() const;

   /// @brief 执行一次单笔最大止损金额检查，对超限持仓逐笔强平并返回详细执行统计。
   /// @param noticeMessage 输出需要推送给外部通知通道的中文提示文本；无需通知时为空字符串。
   /// @param report 输出本次扫描和强平的执行统计结果。
   /// @return 检测到至少 1 笔单笔超限持仓时返回 true；未启用或无超限持仓时返回 false。
   bool     EnforceWithReport(string &noticeMessage, SingleLossExecutionReport &report);

   /// @brief 执行一次单笔最大止损金额检查，并在触发强平或存在失败时生成通知文本。
   /// @param noticeMessage 输出需要推送给外部通知通道的中文提示文本；无需通知时为空字符串。
   /// @return 检测到至少 1 笔单笔超限持仓时返回 true；未启用或无超限持仓时返回 false。
   bool     Enforce(string &noticeMessage);
};

/// @brief 构造单笔最大止损风控守护对象并初始化默认参数与状态。
SingleLossGuard::SingleLossGuard() {
   m_enabled = false;
   m_maxLossAmount = 0.0;
   m_deviationPoints = 100;
   m_retryCooldownSec = 3;
   m_errorLogCooldownSec = 30;
   m_failureNotifyCooldownSec = 60;
   m_lastErrorLogTime = 0;
   m_lastFailureNotifyTime = 0;
   m_isEnforcing = false;
   ArrayResize(m_failedTickets, 0);
   ArrayResize(m_failedTimes, 0);
   m_trade.SetAsyncMode(false);
}

/// @brief 配置单笔最大止损金额开关与金额上限，并清空冷却缓存。
bool SingleLossGuard::Configure(const bool enabled, const double maxLossAmount) {
   m_lastErrorLogTime = 0;
   m_lastFailureNotifyTime = 0;
   m_isEnforcing = false;
   ArrayResize(m_failedTickets, 0);
   ArrayResize(m_failedTimes, 0);

   if(!ValidateSingleMaxLossConfig(enabled, maxLossAmount)) {
      m_enabled = false;
      m_maxLossAmount = 0.0;
      PrintFormat("[单笔最大止损风控] 配置无效：已启用但单笔最大止损金额=%.4f 必须大于 0", maxLossAmount);
      return false;
   }

   m_enabled = enabled;
   m_maxLossAmount = enabled ? maxLossAmount : 0.0;
   m_trade.SetDeviationInPoints(m_deviationPoints);
   return true;
}

/// @brief 查询单笔最大止损金额控制当前是否处于启用状态。
bool SingleLossGuard::IsEnabled() const {
   return m_enabled && MathIsValidNumber(m_maxLossAmount) && m_maxLossAmount > 0.0;
}

/// @brief 按限流间隔输出错误日志，防止重复错误刷屏。
void SingleLossGuard::LogThrottledError(const datetime serverTime, const string message) {
   if(m_lastErrorLogTime == 0 || serverTime <= 0 || (serverTime - m_lastErrorLogTime) >= m_errorLogCooldownSec) {
      m_lastErrorLogTime = serverTime;
      Print(message);
   }
}

/// @brief 清理已平仓票号的冷却记录，仅保留仍在持仓中的记录。
void SingleLossGuard::PruneCooldownCache(const ulong &openTickets[]) {
   int cached = ArraySize(m_failedTickets);
   if(cached == 0)
      return;

   int openCount = ArraySize(openTickets);
   int writeIdx = 0;
   for(int i = 0; i < cached; i++) {
      ulong ticket = m_failedTickets[i];
      bool stillOpen = false;
      for(int j = 0; j < openCount; j++) {
         if(openTickets[j] == ticket) {
            stillOpen = true;
            break;
         }
      }
      if(stillOpen) {
         m_failedTickets[writeIdx] = ticket;
         m_failedTimes[writeIdx] = m_failedTimes[i];
         writeIdx++;
      }
   }
   ArrayResize(m_failedTickets, writeIdx);
   ArrayResize(m_failedTimes, writeIdx);
}

/// @brief 查询指定持仓票号是否处于重试冷却期内。
bool SingleLossGuard::IsTicketInCooldown(const ulong ticket, const datetime serverTime) const {
   if(serverTime <= 0)
      return false;
   int cached = ArraySize(m_failedTickets);
   for(int i = 0; i < cached; i++) {
      if(m_failedTickets[i] == ticket)
         return (m_failedTimes[i] > 0 && (serverTime - m_failedTimes[i]) < m_retryCooldownSec);
   }
   return false;
}

/// @brief 记录或更新指定持仓票号的失败时间戳。
void SingleLossGuard::RecordTicketFailure(const ulong ticket, const datetime serverTime) {
   if(ticket == 0 || serverTime <= 0)
      return;
   int cached = ArraySize(m_failedTickets);
   for(int i = 0; i < cached; i++) {
      if(m_failedTickets[i] == ticket) {
         m_failedTimes[i] = serverTime;
         return;
      }
   }
   ArrayResize(m_failedTickets, cached + 1);
   ArrayResize(m_failedTimes, cached + 1);
   m_failedTickets[cached] = ticket;
   m_failedTimes[cached] = serverTime;
}

/// @brief 移除指定持仓票号的失败冷却记录。
void SingleLossGuard::ClearTicketFailure(const ulong ticket) {
   int cached = ArraySize(m_failedTickets);
   for(int i = 0; i < cached; i++) {
      if(m_failedTickets[i] == ticket) {
         for(int j = i + 1; j < cached; j++) {
            m_failedTickets[j - 1] = m_failedTickets[j];
            m_failedTimes[j - 1] = m_failedTimes[j];
         }
         ArrayResize(m_failedTickets, cached - 1);
         ArrayResize(m_failedTimes, cached - 1);
         return;
      }
   }
}

/// @brief 扫描当前账户全部持仓，收集稳定票号快照与超限待平仓列表。
void SingleLossGuard::CollectBreachedTargets(const datetime serverTime,
                                             SingleLossBreachItem &targets[],
                                             ulong &openTickets[]) {
   ArrayResize(targets, 0);
   ArrayResize(openTickets, 0);

   int posTotal = PositionsTotal();
   if(posTotal <= 0)
      return;

   ArrayResize(openTickets, posTotal);
   int openSize = 0;
   int targetSize = 0;

   for(int i = 0; i < posTotal; i++) {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;

      openTickets[openSize] = ticket;
      openSize++;

      double posProfit = PositionGetDouble(POSITION_PROFIT);
      double posSwap = PositionGetDouble(POSITION_SWAP);
      if(!MathIsValidNumber(posProfit) || !MathIsValidNumber(posSwap)) {
         LogThrottledError(serverTime,
                           StringFormat("[单笔最大止损风控] 持仓包含非法盈亏数值，ticket=%I64u", ticket));
         continue;
      }

      double posPnl = posProfit + posSwap;
      if(!IsSingleLossThresholdReached(posPnl, m_maxLossAmount))
         continue;

      ArrayResize(targets, targetSize + 1);
      targets[targetSize].ticket = ticket;
      targets[targetSize].symbol = PositionGetString(POSITION_SYMBOL);
      targets[targetSize].magic = PositionGetInteger(POSITION_MAGIC);
      targets[targetSize].volume = PositionGetDouble(POSITION_VOLUME);
      targets[targetSize].floatingPnl = posPnl;
      targets[targetSize].lossAmount = CalcSinglePositionLossAmount(posPnl);
      targetSize++;
   }

   ArrayResize(openTickets, openSize);
}

/// @brief 执行单笔最大止损金额检查与逐笔强平，实现见类声明处说明。
bool SingleLossGuard::EnforceWithReport(string &noticeMessage, SingleLossExecutionReport &report) {
   noticeMessage = "";
   report.Reset();
   if(!IsEnabled() || m_isEnforcing)
      return false;

   m_isEnforcing = true;
   datetime serverTime = TimeCurrent();

   SingleLossBreachItem targets[];
   ulong openTickets[];
   CollectBreachedTargets(serverTime, targets, openTickets);
   PruneCooldownCache(openTickets);

   report.breachedCount = ArraySize(targets);
   if(report.breachedCount == 0) {
      m_isEnforcing = false;
      return false;
   }

   string closedDetails = "";
   for(int i = 0; i < report.breachedCount; i++) {
      SingleLossBreachItem item = targets[i];
      if(IsTicketInCooldown(item.ticket, serverTime)) {
         report.skippedCooldown++;
         continue;
      }

      string symbol = item.symbol;
      long magic = item.magic;
      double volume = item.volume;
      uint retcode = 0;
      string retDesc = "";
      ulong dealTicket = 0;
      int lastErr = 0;
      string denyReason = "";
      bool sent = false;

      ENUM_GUARD_CLOSE_STATUS status = TryClosePositionTicket(m_trade, item.ticket, m_deviationPoints,
                                                              symbol, magic, volume,
                                                              retcode, retDesc, dealTicket,
                                                              lastErr, denyReason, sent);
      if(status == GUARD_CLOSE_MISSING) {
         ClearTicketFailure(item.ticket);
         continue;
      }
      if(status == GUARD_CLOSE_DENIED) {
         report.failedPositions++;
         RecordTicketFailure(item.ticket, serverTime);
         LogThrottledError(serverTime,
                           StringFormat("[单笔最大止损风控] 平仓跳过：原因=%s symbol=%s ticket=%I64u magic=%I64d lots=%.4f 浮亏=%.2f 上限=%.2f",
                                        denyReason, symbol, item.ticket, magic, volume,
                                        item.lossAmount, m_maxLossAmount));
         continue;
      }
      if(status == GUARD_CLOSE_OK) {
         report.closedPositions++;
         ClearTicketFailure(item.ticket);
         PrintFormat("[单笔最大止损风控] 平仓成功：symbol=%s ticket=%I64u magic=%I64d lots=%.4f 浮亏=%.2f 上限=%.2f retcode=%u deal=%I64u",
                     symbol, item.ticket, magic, volume, item.lossAmount, m_maxLossAmount, retcode, dealTicket);
         if(closedDetails != "")
            closedDetails += "；";
         closedDetails += StringFormat("%s#%I64u(手数=%.2f, 浮亏=%.2f)", symbol, item.ticket, volume, item.lossAmount);
      } else {
         report.failedPositions++;
         RecordTicketFailure(item.ticket, serverTime);
         PrintFormat("[单笔最大止损风控] 平仓失败：symbol=%s ticket=%I64u magic=%I64d lots=%.4f 浮亏=%.2f 上限=%.2f sent=%s retcode=%u(%s) err=%d",
                     symbol, item.ticket, magic, volume, item.lossAmount, m_maxLossAmount,
                     sent ? "true" : "false", retcode, retDesc, lastErr);
      }
   }

   if(report.closedPositions > 0 && report.failedPositions == 0) {
      noticeMessage = StringFormat("[单笔最大止损风控] 已强平超限持仓 %d 笔（上限=%.2f）：%s",
                                   report.closedPositions, m_maxLossAmount, closedDetails);
   } else if(report.failedPositions > 0) {
      if(report.closedPositions > 0 ||
         m_lastFailureNotifyTime == 0 ||
         serverTime <= 0 ||
         (serverTime - m_lastFailureNotifyTime) >= m_failureNotifyCooldownSec) {
         m_lastFailureNotifyTime = serverTime;
         noticeMessage = StringFormat("[单笔最大止损风控] 检测到 %d 笔单笔超限持仓（上限=%.2f），平仓成功=%d/失败=%d，失败持仓将自动重试。",
                                      report.breachedCount, m_maxLossAmount,
                                      report.closedPositions, report.failedPositions);
         if(closedDetails != "")
            noticeMessage += " 已平仓：" + closedDetails;
      }
   }

   m_isEnforcing = false;
   return true;
}

/// @brief 执行一次单笔最大止损金额检查，实现见类声明处说明。
bool SingleLossGuard::Enforce(string &noticeMessage) {
   SingleLossExecutionReport report;
   return EnforceWithReport(noticeMessage, report);
}

#endif // SUPEREA_SINGLE_LOSS_GUARD_MQH
