//+------------------------------------------------------------------+
//|                                               DailyLossGuard.mqh |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#ifndef SUPEREA_DAILY_LOSS_GUARD_MQH
#define SUPEREA_DAILY_LOSS_GUARD_MQH

#include <Trade/Trade.mqh>

/// @brief 每日盈亏风控触发原因枚举，用于区分当日是亏损熔断还是盈利止盈锁定。
enum ENUM_DAILY_GUARD_BREACH_REASON {
   DAILY_GUARD_BREACH_NONE   = 0,  // 未触发每日风控熔断
   DAILY_GUARD_BREACH_LOSS   = 1,  // 已达到每日最大亏损上限并触发熔断
   DAILY_GUARD_BREACH_PROFIT = 2   // 已达到当日最大盈利上限并触发止盈锁定
};

/// @brief 单笔持仓平仓请求的执行结果状态枚举，供风控守护类统一区分处理。
enum ENUM_GUARD_CLOSE_STATUS {
   GUARD_CLOSE_OK      = 0,  // 平仓请求已成功成交或被交易服务器受理
   GUARD_CLOSE_MISSING = 1,  // 目标持仓已不存在（可能已被手动或止损/止盈平仓）
   GUARD_CLOSE_DENIED  = 2,  // 终端连接、交易权限、品种模式或报价条件不满足，暂不可平仓
   GUARD_CLOSE_FAILED  = 3   // 已发起平仓但请求失败或服务器返回失败状态码
};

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
   /// @brief 当日盈利金额（totalPnl > 0 时为 totalPnl，否则为 0.0，单位为账户货币）。
   double   dailyProfit;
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
      dailyProfit = 0.0;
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

/// @brief 将当日总净盈亏换算为非负的当日盈利金额。
/// @param totalPnl 当日总净盈亏（已平仓净盈亏与浮动盈亏之和），单位为账户货币，正值表示盈利。
/// @return 当 totalPnl 为有限正数时返回 totalPnl，否则返回 0.0。
double CalcDailyProfitAmount(const double totalPnl) {
   if(!MathIsValidNumber(totalPnl) || totalPnl <= 0.0)
      return 0.0;
   return totalPnl;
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

/// @brief 判断当日总净盈亏是否已达到或超过当日最大盈利上限。
/// @param totalPnl 当日总净盈亏（已平仓净盈亏与浮动盈亏之和），单位为账户货币，正值表示盈利。
/// @param maxProfitAmount 当日最大盈利金额上限，单位为账户货币，必须为大于 0 的有限数值。
/// @return 当日盈利金额大于或等于上限（即 totalPnl >= maxProfitAmount）时返回 true；未达到上限或参数无效时返回 false。
/// @note 相等边界视为已触发止盈锁定，避免后续回撤吞噬已达标利润。
bool IsDailyProfitThresholdReached(const double totalPnl, const double maxProfitAmount) {
   if(!MathIsValidNumber(totalPnl) || !MathIsValidNumber(maxProfitAmount) || maxProfitAmount <= 0.0)
      return false;
   return CalcDailyProfitAmount(totalPnl) >= maxProfitAmount;
}

/// @brief 校验启用开关与正金额风控上限参数是否合法。
/// @param enabled 是否启用该项风控控制。
/// @param limitAmount 风控金额上限，单位为账户货币。
/// @return 未启用，或已启用且上限为大于 0 的有限数值时返回 true；否则返回 false。
bool ValidatePositiveLimitConfig(const bool enabled, const double limitAmount) {
   if(!enabled)
      return true;
   return MathIsValidNumber(limitAmount) && limitAmount > 0.0;
}

/// @brief 校验每日最大亏损配置参数是否合法。
/// @param enabled 是否启用每日最大亏损控制。
/// @param maxLossAmount 每日最大亏损金额上限，单位为账户货币。
/// @return 未启用，或已启用且上限为大于 0 的有限数值时返回 true；否则返回 false。
bool ValidateDailyMaxLossConfig(const bool enabled, const double maxLossAmount) {
   return ValidatePositiveLimitConfig(enabled, maxLossAmount);
}

/// @brief 校验当日最大盈利配置参数是否合法。
/// @param enabled 是否启用当日最大盈利控制。
/// @param maxProfitAmount 当日最大盈利金额上限，单位为账户货币。
/// @return 未启用，或已启用且上限为大于 0 的有限数值时返回 true；否则返回 false。
bool ValidateDailyMaxProfitConfig(const bool enabled, const double maxProfitAmount) {
   return ValidatePositiveLimitConfig(enabled, maxProfitAmount);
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

/// @brief 检查终端连接、账户权限、品种交易模式及有效报价是否允许执行平仓或撤单操作。
/// @param symbol 待检查的交易品种名称。
/// @param requireValidQuote 是否要求品种具备有效买卖报价（平仓为 true，撤单为 false）。
/// @param reason 输出不允许交易时的中文原因说明；允许时为空字符串。
/// @return 允许发送平仓或撤单请求时返回 true，否则返回 false。
/// @note 允许在 SYMBOL_TRADE_MODE_CLOSEONLY 模式下平仓与撤单；回测环境下不强制校验终端联机状态。
bool CanExecuteAccountCloseOrDelete(const string symbol, const bool requireValidQuote, string &reason) {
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

/// @brief 按持仓票号执行校验与平仓，并返回完整成交诊断信息。
/// @param trade 用于提交平仓请求的 CTrade 实例引用。
/// @param ticket 待平仓的持仓票号。
/// @param deviationPoints 平仓允许的最大滑点（单位：点）。
/// @param symbolOut 输出该持仓的交易品种。
/// @param magicOut 输出该持仓的魔术码。
/// @param volumeOut 输出该持仓手数（单位：手）。
/// @param retcodeOut 输出交易服务器返回码（MqlTradeResult.retcode）。
/// @param retDescOut 输出返回码说明文本。
/// @param dealOut 输出成交票号。
/// @param lastErrOut 输出最近一次错误码（GetLastError）。
/// @param denyReasonOut 输出不可交易或权限校验失败原因。
/// @param sentOut 输出 PositionClose 调用返回值。
/// @return 对应 ENUM_GUARD_CLOSE_STATUS 执行结果枚举。
ENUM_GUARD_CLOSE_STATUS TryClosePositionTicket(CTrade &trade,
                                               const ulong ticket,
                                               const ulong deviationPoints,
                                               string &symbolOut,
                                               long &magicOut,
                                               double &volumeOut,
                                               uint &retcodeOut,
                                               string &retDescOut,
                                               ulong &dealOut,
                                               int &lastErrOut,
                                               string &denyReasonOut,
                                               bool &sentOut) {
   symbolOut = "";
   magicOut = 0;
   volumeOut = 0.0;
   retcodeOut = 0;
   retDescOut = "";
   dealOut = 0;
   lastErrOut = 0;
   denyReasonOut = "";
   sentOut = false;

   if(!PositionSelectByTicket(ticket))
      return GUARD_CLOSE_MISSING;

   symbolOut = PositionGetString(POSITION_SYMBOL);
   magicOut = PositionGetInteger(POSITION_MAGIC);
   volumeOut = PositionGetDouble(POSITION_VOLUME);

   if(!CanExecuteAccountCloseOrDelete(symbolOut, true, denyReasonOut))
      return GUARD_CLOSE_DENIED;

   trade.SetTypeFillingBySymbol(symbolOut);
   trade.SetDeviationInPoints(deviationPoints);

   ResetLastError();
   sentOut = trade.PositionClose(ticket, deviationPoints);
   lastErrOut = GetLastError();
   retcodeOut = trade.ResultRetcode();
   retDescOut = trade.ResultRetcodeDescription();
   dealOut = trade.ResultDeal();

   if(sentOut && IsCloseRetcodeSuccess(retcodeOut))
      return GUARD_CLOSE_OK;

   return GUARD_CLOSE_FAILED;
}

/// @brief 每日盈亏风控守护类：统计账户当日已平仓与浮动盈亏，触发每日最大亏损或当日最大盈利上限后当日锁定并自动全平全部持仓与挂单。
class DailyLossGuard {
private:
   /// @brief 标准交易执行器，用于按稳定 ticket 快照执行撤单与平仓。
   CTrade                         m_trade;
   /// @brief 是否启用每日最大亏损控制开关。
   bool                           m_lossEnabled;
   /// @brief 每日最大亏损金额上限，单位为账户货币，启用时必须大于 0。
   double                         m_maxLossAmount;
   /// @brief 是否启用当日最大盈利控制开关。
   bool                           m_profitEnabled;
   /// @brief 当日最大盈利金额上限，单位为账户货币，启用时必须大于 0。
   double                         m_maxProfitAmount;
   /// @brief 平仓允许的最大滑点偏差，单位为点（points）。
   ulong                          m_deviationPoints;
   /// @brief 平仓或撤单失败后的重试冷却时长，单位为秒。
   int                            m_retryCooldownSec;
   /// @brief 历史读取或权限异常日志的限流间隔，单位为秒。
   int                            m_errorLogCooldownSec;
   /// @brief 重复全平成功通知的限流间隔，单位为秒。
   int                            m_actionNotifyCooldownSec;
   /// @brief 全平失败通知的限流间隔，单位为秒。
   int                            m_failureNotifyCooldownSec;
   /// @brief 已触发每日风控熔断的交易服务器当日零点时间戳（单位为秒）；0 表示当日未触发。
   datetime                       m_breachedDayStart;
   /// @brief 当前交易日触发每日风控熔断的具体原因（亏损熔断或盈利止盈锁定）。
   ENUM_DAILY_GUARD_BREACH_REASON m_breachReason;
   /// @brief 最近一次已发送首次熔断通知的交易服务器当日零点时间戳（单位为秒）。
   datetime                       m_lastNotifiedDayStart;
   /// @brief 最近一次全平或撤单出现失败时的交易服务器时间（单位为秒）；全部成功时归零。
   datetime                       m_lastFailureTime;
   /// @brief 最近一次输出错误日志时的交易服务器时间（单位为秒）。
   datetime                       m_lastErrorLogTime;
   /// @brief 最近一次生成全平成功通知时的交易服务器时间（单位为秒）。
   datetime                       m_lastActionNotifyTime;
   /// @brief 最近一次生成全平失败通知时的交易服务器时间（单位为秒）。
   datetime                       m_lastFailureNotifyTime;
   /// @brief 防重入标记，避免同一执行链路内递归触发全平。
   bool                           m_isEnforcing;

   /// @brief 获取当前熔断原因对应的中文日志前缀标签。
   /// @return “每日最大盈利风控”或“每日最大亏损风控”标签文本。
   string                         GuardTitle() const;

   /// @brief 获取当前生效的熔断上限金额（按熔断原因选择亏损上限或盈利上限）。
   /// @return 对应规则的上限金额，单位为账户货币。
   double                         ActiveBreachLimit() const;

   /// @brief 格式化当前熔断原因对应的当日盈亏与上限摘要文本。
   /// @param snapshot 当日盈亏统计快照。
   /// @return 格式化的中文指标描述字符串。
   string                         FormatBreachSummary(const DailyLossSnapshot &snapshot) const;

   /// @brief 检测是否进入新的交易服务器自然日，若是则重置当日熔断与节流状态。
   /// @param dayStart 当前交易服务器当日 00:00:00 时间戳，单位为秒。
   void                           ResetIfNewDay(const datetime dayStart);

   /// @brief 按限流间隔打印错误日志，避免休市或历史异常时刷屏。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @param message 日志正文。
   void                           LogThrottledError(const datetime serverTime, const string message);

   /// @brief 读取账户交易服务器当日已平仓净盈亏与当前全部持仓浮动盈亏。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @param dayStart 当前交易服务器当日 00:00:00 时间戳，单位为秒。
   /// @param snapshot 输出当日盈亏快照；任一历史或浮点校验失败时 valid 为 false。
   /// @return 历史与持仓数据均完整有效时返回 true，否则返回 false。
   /// @note 仅统计 DEAL_TYPE_BUY 与 DEAL_TYPE_SELL 成交，排除出入金与信用调整；包含利润、隔夜息、手续费与费用。
   bool                           TryBuildSnapshot(const datetime serverTime, const datetime dayStart, DailyLossSnapshot &snapshot);

   /// @brief 基于稳定的 ticket 快照撤销全部挂单并平掉全部持仓。
   /// @param serverTime 当前交易服务器时间，单位为秒。
   /// @param report 输出本次批量撤单与平仓的成功和失败笔数。
   /// @note 先撤全部挂单再平全部持仓，逐笔检查返回值与 ResultRetcode，记录部分成功状态且不阻塞重试。
   void                           LiquidateAllAccountOrders(const datetime serverTime, DailyLossLiquidationReport &report);

public:
   /// @brief 构造每日盈亏风控守护对象并初始化默认参数与状态。
   DailyLossGuard();

   /// @brief 配置每日最大亏损与当日最大盈利开关及金额上限，并重置当日熔断缓存以便按新配置重新评估。
   /// @param lossEnabled 是否启用每日最大亏损控制。
   /// @param maxLossAmount 每日最大亏损金额上限，单位为账户货币，启用时必须大于 0。
   /// @param profitEnabled 是否启用当日最大盈利控制（默认 false）。
   /// @param maxProfitAmount 当日最大盈利金额上限，单位为账户货币，启用时必须大于 0（默认 0.0）。
   /// @return 参数全部合法时返回 true；任一已启用规则的上限无效时禁用风控并返回 false。
   bool                           Configure(const bool lossEnabled,
                                            const double maxLossAmount,
                                            const bool profitEnabled = false,
                                            const double maxProfitAmount = 0.0);

   /// @brief 查询每日最大亏损控制当前是否处于启用状态。
   /// @return 已启用且亏损上限有效时返回 true，否则返回 false。
   bool                           IsLossLimitEnabled() const;

   /// @brief 查询当日最大盈利控制当前是否处于启用状态。
   /// @return 已启用且盈利上限有效时返回 true，否则返回 false。
   bool                           IsProfitLimitEnabled() const;

   /// @brief 查询每日盈亏风控（最大亏损或最大盈利任一项）当前是否处于启用状态。
   /// @return 任一项风控已启用且上限有效时返回 true，否则返回 false。
   bool                           IsEnabled() const;

   /// @brief 查询当前已触发的每日风控熔断原因。
   /// @return ENUM_DAILY_GUARD_BREACH_REASON 枚举值。
   ENUM_DAILY_GUARD_BREACH_REASON BreachReason() const;

   /// @brief 查询当前交易日是否已处于每日风控熔断状态（亏损熔断或盈利锁定）。
   /// @param serverTime 待查询的交易服务器时间，单位为秒。
   /// @return 已启用且在 serverTime 所在交易日已触发熔断时返回 true。
   bool                           IsBreachedOnDay(const datetime serverTime) const;

   /// @brief 执行一次每日盈亏风控检查；若当日亏损或盈利达到各自上限，则触发当日熔断锁定并在存在任何持仓或挂单时全平撤单。
   /// @param noticeMessage 输出需要推送给外部通知通道的中文提示文本；无需发送通知时为空字符串。
   /// @return 当日已触发每日风控熔断时返回 true；未启用、数据不可用或均未达上限时返回 false。
   /// @note 本方法非阻塞，不调用 Sleep；存在平仓失败时会按冷却间隔退避，等待后续报价或定时器重试。
   bool                           Enforce(string &noticeMessage);
};

/// @brief 构造每日盈亏风控守护对象并初始化默认参数与状态。
DailyLossGuard::DailyLossGuard() {
   m_lossEnabled = false;
   m_maxLossAmount = 0.0;
   m_profitEnabled = false;
   m_maxProfitAmount = 0.0;
   m_deviationPoints = 100;
   m_retryCooldownSec = 3;
   m_errorLogCooldownSec = 30;
   m_actionNotifyCooldownSec = 10;
   m_failureNotifyCooldownSec = 60;
   m_breachedDayStart = 0;
   m_breachReason = DAILY_GUARD_BREACH_NONE;
   m_lastNotifiedDayStart = 0;
   m_lastFailureTime = 0;
   m_lastErrorLogTime = 0;
   m_lastActionNotifyTime = 0;
   m_lastFailureNotifyTime = 0;
   m_isEnforcing = false;
   m_trade.SetAsyncMode(false);
}

/// @brief 获取当前熔断原因对应的中文日志前缀标签。
string DailyLossGuard::GuardTitle() const {
   if(m_breachReason == DAILY_GUARD_BREACH_PROFIT)
      return "当日最大盈利风控";
   return "每日最大亏损风控";
}

/// @brief 获取当前生效的熔断上限金额。
double DailyLossGuard::ActiveBreachLimit() const {
   if(m_breachReason == DAILY_GUARD_BREACH_PROFIT)
      return m_maxProfitAmount;
   return m_maxLossAmount;
}

/// @brief 格式化当前熔断原因对应的当日盈亏与上限摘要文本。
string DailyLossGuard::FormatBreachSummary(const DailyLossSnapshot &snapshot) const {
   if(!snapshot.valid)
      return StringFormat("上限=%.2f", ActiveBreachLimit());

   if(m_breachReason == DAILY_GUARD_BREACH_PROFIT) {
      return StringFormat("当日净盈亏=%.2f（已平仓=%.2f，浮动=%.2f），当日盈利=%.2f，上限=%.2f",
                          snapshot.totalPnl, snapshot.realizedPnl, snapshot.floatingPnl,
                          snapshot.dailyProfit, m_maxProfitAmount);
   }
   return StringFormat("当日净盈亏=%.2f（已平仓=%.2f，浮动=%.2f），当日亏损=%.2f，上限=%.2f",
                       snapshot.totalPnl, snapshot.realizedPnl, snapshot.floatingPnl,
                       snapshot.dailyLoss, m_maxLossAmount);
}

/// @brief 配置每日最大亏损与当日最大盈利开关及金额上限，并重置当日熔断缓存。
/// @note 配置变更后由下一次 Enforce 按最新上限重新判定是否触发熔断。
bool DailyLossGuard::Configure(const bool lossEnabled,
                               const double maxLossAmount,
                               const bool profitEnabled,
                               const double maxProfitAmount) {
   m_breachedDayStart = 0;
   m_breachReason = DAILY_GUARD_BREACH_NONE;
   m_lastNotifiedDayStart = 0;
   m_lastFailureTime = 0;
   m_lastErrorLogTime = 0;
   m_lastActionNotifyTime = 0;
   m_lastFailureNotifyTime = 0;
   m_isEnforcing = false;

   if(!ValidateDailyMaxLossConfig(lossEnabled, maxLossAmount)) {
      m_lossEnabled = false;
      m_maxLossAmount = 0.0;
      m_profitEnabled = false;
      m_maxProfitAmount = 0.0;
      PrintFormat("[每日最大亏损风控] 配置无效：已启用但每日最大亏损金额=%.4f 必须大于 0", maxLossAmount);
      return false;
   }

   if(!ValidateDailyMaxProfitConfig(profitEnabled, maxProfitAmount)) {
      m_lossEnabled = false;
      m_maxLossAmount = 0.0;
      m_profitEnabled = false;
      m_maxProfitAmount = 0.0;
      PrintFormat("[当日最大盈利风控] 配置无效：已启用但当日最大盈利金额=%.4f 必须大于 0", maxProfitAmount);
      return false;
   }

   m_lossEnabled = lossEnabled;
   m_maxLossAmount = lossEnabled ? maxLossAmount : 0.0;
   m_profitEnabled = profitEnabled;
   m_maxProfitAmount = profitEnabled ? maxProfitAmount : 0.0;
   m_trade.SetDeviationInPoints(m_deviationPoints);
   return true;
}

/// @brief 查询每日最大亏损控制当前是否处于启用状态。
bool DailyLossGuard::IsLossLimitEnabled() const {
   return m_lossEnabled && MathIsValidNumber(m_maxLossAmount) && m_maxLossAmount > 0.0;
}

/// @brief 查询当日最大盈利控制当前是否处于启用状态。
bool DailyLossGuard::IsProfitLimitEnabled() const {
   return m_profitEnabled && MathIsValidNumber(m_maxProfitAmount) && m_maxProfitAmount > 0.0;
}

/// @brief 查询每日盈亏风控当前是否处于启用状态。
bool DailyLossGuard::IsEnabled() const {
   return IsLossLimitEnabled() || IsProfitLimitEnabled();
}

/// @brief 查询当前已触发的每日风控熔断原因。
ENUM_DAILY_GUARD_BREACH_REASON DailyLossGuard::BreachReason() const {
   return m_breachReason;
}

/// @brief 查询指定交易服务器时间所在自然日是否已触发每日风控熔断。
bool DailyLossGuard::IsBreachedOnDay(const datetime serverTime) const {
   if(!IsEnabled())
      return false;
   datetime dayStart = CalcServerDayStart(serverTime);
   return (dayStart > 0 && m_breachedDayStart == dayStart);
}

/// @brief 跨入新交易服务器自然日时重置熔断标记与限流时间戳。
void DailyLossGuard::ResetIfNewDay(const datetime dayStart) {
   if(m_breachedDayStart > 0 && m_breachedDayStart != dayStart) {
      PrintFormat("[%s] 跨入新交易日(%s)，自动解除上一交易日(%s)的熔断状态",
                  GuardTitle(),
                  TimeToString(dayStart, TIME_DATE),
                  TimeToString(m_breachedDayStart, TIME_DATE));
      m_breachedDayStart = 0;
      m_breachReason = DAILY_GUARD_BREACH_NONE;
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
                        StringFormat("[%s] 读取当日成交历史失败，dayStart=%s serverTime=%s err=%d",
                                     GuardTitle(),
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
                           StringFormat("[%s] 当日成交包含非法数值，dealTicket=%I64u", GuardTitle(), dealTicket));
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
                           StringFormat("[%s] 当前持仓包含非法盈亏数值，posTicket=%I64u", GuardTitle(), posTicket));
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
   snapshot.dailyProfit = CalcDailyProfitAmount(totalPnl);
   snapshot.positionCount = posTotal;
   snapshot.pendingOrderCount = OrdersTotal();
   return true;
}

/// @brief 先生成全部挂单与持仓的稳定 ticket 快照，再逐笔撤单与平仓，实现见类声明处说明。
/// @note 每笔交易都会调用 ResetLastError 并同时检查函数返回值与 ResultRetcode。
void DailyLossGuard::LiquidateAllAccountOrders(const datetime serverTime, DailyLossLiquidationReport &report) {
   report.Reset();
   string title = GuardTitle();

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
      if(!CanExecuteAccountCloseOrDelete(symbol, false, denyReason)) {
         report.failedOrders++;
         LogThrottledError(serverTime,
                           StringFormat("[%s] 撤单跳过：原因=%s symbol=%s order=%I64u magic=%I64d",
                                        title, denyReason, symbol, ticket, magic));
         continue;
      }

      ResetLastError();
      bool sent = m_trade.OrderDelete(ticket);
      int lastErr = GetLastError();
      uint retcode = m_trade.ResultRetcode();
      if(sent && IsDeleteRetcodeSuccess(retcode)) {
         report.deletedOrders++;
         PrintFormat("[%s] 撤单成功：symbol=%s order=%I64u magic=%I64d retcode=%u",
                     title, symbol, ticket, magic, retcode);
      } else {
         report.failedOrders++;
         PrintFormat("[%s] 撤单失败：symbol=%s order=%I64u magic=%I64d sent=%s retcode=%u(%s) err=%d",
                     title, symbol, ticket, magic, sent ? "true" : "false",
                     retcode, m_trade.ResultRetcodeDescription(), lastErr);
      }
   }

   // 4. 逐笔平掉持仓
   for(int i = 0; i < posSnapshotSize; i++) {
      ulong ticket = positionTickets[i];
      string symbol = "";
      long magic = 0;
      double volume = 0.0;
      uint retcode = 0;
      string retDesc = "";
      ulong dealTicket = 0;
      int lastErr = 0;
      string denyReason = "";
      bool sent = false;

      ENUM_GUARD_CLOSE_STATUS status = TryClosePositionTicket(m_trade, ticket, m_deviationPoints,
                                                              symbol, magic, volume,
                                                              retcode, retDesc, dealTicket,
                                                              lastErr, denyReason, sent);
      if(status == GUARD_CLOSE_MISSING)
         continue;
      if(status == GUARD_CLOSE_DENIED) {
         report.failedPositions++;
         LogThrottledError(serverTime,
                           StringFormat("[%s] 平仓跳过：原因=%s symbol=%s ticket=%I64u magic=%I64d lots=%.4f",
                                        title, denyReason, symbol, ticket, magic, volume));
         continue;
      }
      if(status == GUARD_CLOSE_OK) {
         report.closedPositions++;
         PrintFormat("[%s] 平仓成功：symbol=%s ticket=%I64u magic=%I64d lots=%.4f retcode=%u deal=%I64u",
                     title, symbol, ticket, magic, volume, retcode, dealTicket);
      } else {
         report.failedPositions++;
         PrintFormat("[%s] 平仓失败：symbol=%s ticket=%I64u magic=%I64d lots=%.4f sent=%s retcode=%u(%s) err=%d",
                     title, symbol, ticket, magic, volume, sent ? "true" : "false",
                     retcode, retDesc, lastErr);
      }
   }
}

/// @brief 执行每日盈亏风控判定与全平撤单，实现见类声明处说明。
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

      ENUM_DAILY_GUARD_BREACH_REASON reason = DAILY_GUARD_BREACH_NONE;
      if(IsLossLimitEnabled() && IsDailyLossThresholdReached(snapshot.totalPnl, m_maxLossAmount))
         reason = DAILY_GUARD_BREACH_LOSS;
      else if(IsProfitLimitEnabled() && IsDailyProfitThresholdReached(snapshot.totalPnl, m_maxProfitAmount))
         reason = DAILY_GUARD_BREACH_PROFIT;

      if(reason == DAILY_GUARD_BREACH_NONE) {
         m_isEnforcing = false;
         return false;
      }

      m_breachReason = reason;
      m_breachedDayStart = dayStart;
      triggeredNow = true;
      PrintFormat("[%s] 触发熔断！服务器时间=%s %s 持仓=%d 挂单=%d",
                  GuardTitle(),
                  TimeToString(serverTime, TIME_DATE | TIME_SECONDS),
                  FormatBreachSummary(snapshot),
                  snapshot.positionCount, snapshot.pendingOrderCount);
   }

   string title = GuardTitle();
   int posTotal = PositionsTotal();
   int ordTotal = OrdersTotal();
   if(posTotal <= 0 && ordTotal <= 0) {
      if(triggeredNow && m_lastNotifiedDayStart != dayStart) {
         m_lastNotifiedDayStart = dayStart;
         noticeMessage = StringFormat("[%s] 已触发！%s；当前无持仓和挂单，当日后续出现订单将自动全平。",
                                      title, FormatBreachSummary(snapshot));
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
         noticeMessage = StringFormat("[%s] 触发全平但存在失败！%s；平仓成功=%d/失败=%d，撤单成功=%d/失败=%d，稍后自动重试。",
                                      title, FormatBreachSummary(snapshot),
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
            noticeMessage = StringFormat("[%s] 已执行全平！%s；平仓成功=%d，撤单成功=%d。",
                                         title, FormatBreachSummary(snapshot),
                                         report.closedPositions, report.deletedOrders);
         } else {
            noticeMessage = StringFormat("[%s] 当日已熔断，检测到新订单并已执行全平！上限=%.2f；平仓成功=%d，撤单成功=%d。",
                                         title, ActiveBreachLimit(),
                                         report.closedPositions, report.deletedOrders);
         }
      }
   }

   m_isEnforcing = false;
   return true;
}

#endif // SUPEREA_DAILY_LOSS_GUARD_MQH
