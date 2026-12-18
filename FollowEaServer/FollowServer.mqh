//+------------------------------------------------------------------+
//|                                                 FollowServer.mqh |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#ifndef FOLLOW_EA_SERVER_MQH
#define FOLLOW_EA_SERVER_MQH

#include <Trade\Trade.mqh>
#include "./FollowProtocol.mqh"

/// @brief 单笔持仓平仓执行结果状态枚举。
enum ENUM_FOLLOW_CLOSE_STATUS {
   FOLLOW_CLOSE_OK      = 0,  // 平仓请求已成功成交或被交易服务器受理
   FOLLOW_CLOSE_MISSING = 1,  // 目标持仓已不存在
   FOLLOW_CLOSE_DENIED  = 2,  // 终端连接或交易权限/报价条件不满足
   FOLLOW_CLOSE_FAILED  = 3   // 已发起平仓但请求失败或服务器返回失败
};

/// @brief 检查当前终端与品种是否满足执行市价平仓的条件。
bool CanExecuteFollowClose(const string symbol, string &reason) {
   reason = "";
   if(!(bool)MQLInfoInteger(MQL_TESTER) && !TerminalInfoInteger(TERMINAL_CONNECTED)) {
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
   double bid = SymbolInfoDouble(symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(symbol, SYMBOL_ASK);
   if(!MathIsValidNumber(bid) || !MathIsValidNumber(ask) || bid <= 0.0 || ask <= 0.0) {
      reason = "品种当前无有效买卖报价";
      return false;
   }
   return true;
}

/// @brief 按持仓票号安全执行单笔平仓并返回诊断信息。
ENUM_FOLLOW_CLOSE_STATUS TryCloseFollowPositionTicket(CTrade &trade,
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
      return FOLLOW_CLOSE_MISSING;

   symbolOut = PositionGetString(POSITION_SYMBOL);
   magicOut = PositionGetInteger(POSITION_MAGIC);
   volumeOut = PositionGetDouble(POSITION_VOLUME);

   if(!CanExecuteFollowClose(symbolOut, denyReasonOut))
      return FOLLOW_CLOSE_DENIED;

   trade.SetTypeFillingBySymbol(symbolOut);
   trade.SetDeviationInPoints(deviationPoints);

   ResetLastError();
   sentOut = trade.PositionClose(ticket, deviationPoints);
   lastErrOut = GetLastError();
   retcodeOut = trade.ResultRetcode();
   retDescOut = trade.ResultRetcodeDescription();
   dealOut = trade.ResultDeal();

   if(sentOut && (retcodeOut == TRADE_RETCODE_DONE ||
                  retcodeOut == TRADE_RETCODE_DONE_PARTIAL ||
                  retcodeOut == TRADE_RETCODE_PLACED)) {
      return FOLLOW_CLOSE_OK;
   }
   return FOLLOW_CLOSE_FAILED;
}
#include "../Include/Hua.mqh"
#include "../zmq/Include/Zmq/Zmq.mqh"
#include "../zmq/Include/Zmq/Errno.mqh"

/// @brief 跟单图表面板连接状态标签对象名称。
#define FOLLOW_UI_STATUS       "FollowEa_Status"
/// @brief 跟单图表面板订单数标题标签对象名称。
#define FOLLOW_UI_POS_TITLE    "FollowEa_PosTitle"
/// @brief 跟单图表面板订单数数值标签对象名称。
#define FOLLOW_UI_POS_COUNT    "FollowEa_PosCount"
/// @brief 跟单图表面板主从盈亏标题标签对象名称。
#define FOLLOW_UI_PROFIT_TITLE "FollowEa_ProfitTitle"
/// @brief 跟单图表面板主从盈亏数值标签对象名称。
#define FOLLOW_UI_PROFIT_VAL   "FollowEa_ProfitVal"
/// @brief 跟单图表面板一键平仓按钮对象名称。
#define FOLLOW_UI_CLOSE_ALL    "FollowEa_CloseAll"
/// @brief 跟单图表面板测试通信按钮对象名称。
#define FOLLOW_UI_TEST         "FollowEa_Test"

/// @brief 单次轮询中状态机最大推进步数，防止热路径出现无上限循环。
#define FOLLOW_MAX_PUMP_STEPS         8
/// @brief 重复错误与超时日志的限流间隔，单位为毫秒。
#define FOLLOW_LOG_COOLDOWN_MS        10000
/// @brief 一键全平抑制重复广播票号缓存的最大保留时长，单位为毫秒。
#define FOLLOW_SUPPRESS_TICKET_TTL_MS 10000

/// @brief 独立部署的 ZeroMQ 单向跟单服务端，完全兼容 FollowEaClient 协议与消息格式。
/// @note 采用非阻塞 ZMQ_REP 状态机（握手 -> 就绪可发 -> 等待回复）及按需动态创建 Context/Socket：
///       未启用时不调用 libzmq.dll，不绘制面板；启用后在未连接或断线状态下绝不阻塞 OnInit/OnTimer/OnTick；
///       仅执行主端到从端的单向交易同步、主从盈亏汇总展示、通信测试和一键主从平仓，不包含反向平主单逻辑。
class FollowServer {
private:
   /// @brief 当前生效的跟单服务端配置。
   FollowServerConfig       m_config;
   /// @brief 已解析的允许跟单主端品种白名单数组（空数组表示允许全部品种）。
   string                   m_allowedSymbols[];
   /// @brief ZeroMQ 上下文动态指针，仅在启用启动时创建，停用或卸载时释放。
   Context                 *m_context;
   /// @brief ZeroMQ REP 套接字动态指针，仅在启用启动时创建，停用或卸载时释放。
   Socket                  *m_socket;
   /// @brief 当前绑定的 ZeroMQ 监听端点文本（例如 "tcp://*:9977"）。
   string                   m_endpoint;
   /// @brief 当前 ZeroMQ REP 套接字的非阻塞状态机状态。
   ENUM_FOLLOW_SOCKET_STATE m_socketState;
   /// @brief 跟单服务端是否已成功启动并绑定监听端口。
   bool                     m_started;
   /// @brief 是否已收到从端握手且尚未发生响应超时。
   bool                     m_clientConnected;
   /// @brief 是否曾经出现过响应超时（用于在界面区分“等待连接”与“响应超时”）。
   bool                     m_clientTimedOut;
   /// @brief 当前在途等待从端回复的命令类型。
   ENUM_FOLLOW_COMMAND_KIND m_inFlightKind;
   /// @brief 当前在途命令发出时刻的毫秒计时（GetTickCount64，单位：毫秒）。
   ulong                    m_inFlightSentMs;
   /// @brief 上一次发起 SlaveClientProfit 轮询的毫秒计时（单位：毫秒）。
   ulong                    m_lastProfitPollMs;
   /// @brief 上一次输出限流错误日志的毫秒计时（单位：毫秒）。
   ulong                    m_lastErrorLogMs;
   /// @brief 上一次输出超时或离线提示日志的毫秒计时（单位：毫秒）。
   ulong                    m_lastTimeoutLogMs;
   /// @brief 是否持有未过期的有效从端账户浮动盈亏。
   bool                     m_hasSlaveProfit;
   /// @brief 最近一次从端返回的有效账户浮动盈亏（单位：账户货币）。
   double                   m_slaveProfit;
   /// @brief 待发送给从端的有界 FIFO 命令队列。
   FollowCommandQueue       m_queue;
   /// @brief 主端一键平仓使用的标准交易执行器。
   CTrade                   m_trade;
   /// @brief 主端一键平仓允许的最大滑点偏差，单位为点（points）。
   ulong                    m_closeDeviationPoints;
   /// @brief 本端“一键平仓”已发出但尚待过滤 OnTradeTransaction 重复广播的持仓票号列表。
   ulong                    m_suppressedCloseTickets[];
   /// @brief 与 m_suppressedCloseTickets 一一对应的登记毫秒时间戳（单位：毫秒）。
   ulong                    m_suppressedCloseTimesMs[];
   /// @brief 图表控件绘制工具对象。
   huaduixiang              m_hua;
   /// @brief 跟单图表控件是否已绘制在主图表上。
   bool                     m_panelCreated;
   /// @brief 主端全平防重入标记，防止按钮逻辑递归执行。
   bool                     m_isClosingMaster;

   /// @brief 按限流间隔输出错误日志，防止端口异常或通信故障刷屏。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @param message 日志正文。
   void                     LogThrottledError(const ulong nowMs, const string message);

   /// @brief 按限流间隔输出超时或从端离线日志。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @param message 日志正文。
   void                     LogThrottledTimeout(const ulong nowMs, const string message);

   /// @brief 在图表左上角创建跟单状态标签、持仓数、主从总盈亏及控制按钮。
   /// @note 仅在启用跟单且 FollowShowPanel 为 true 时调用，对象统一以 FollowEa_ 为前缀避免冲突。
   void                     CreatePanel();

   /// @brief 删除本模块在图表上创建的全部 FollowEa_ 图形对象并刷新图表。
   void                     DestroyPanel();

   /// @brief 刷新图表上的连接状态、主端持仓数和主从合并浮动盈亏显示。
   /// @note 从端未连接或盈亏已超时时明确标示离线状态，不沿用过期从端盈亏。
   void                     UpdatePanel();

   /// @brief 轮询检测“一键平仓”和“测试通信”图表按钮点击事件并分发执行。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   void                     HandlePanelButtons(const ulong nowMs);

   /// @brief 登记指定主端持仓票号，用于在已下发 CloseAll 后抑制重复广播该单笔平仓事务。
   /// @param ticket 待抑制重复广播的主端持仓票号。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   void                     AddSuppressedCloseTicket(const ulong ticket, const ulong nowMs);

   /// @brief 从抑制列表中移除指定持仓票号（例如平仓失败回滚或成功消费后清理）。
   /// @param ticket 主端持仓票号。
   /// @return 原本存在并已移除时返回 true，否则返回 false。
   bool                     ConsumeSuppressedCloseTicket(const ulong ticket);

   /// @brief 清理抑制列表中超过保留时长的历史票号记录，防止缓存滞留。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   void                     PruneSuppressedTickets(const ulong nowMs);

   /// @brief 推进非阻塞 ZeroMQ REP 状态机：接收握手/回复、检测超时、发送队列与定时盈亏查询。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @note 单次调用最多推进 FOLLOW_MAX_PUMP_STEPS 步，绝不阻塞主线程。
   void                     PumpTransport(const ulong nowMs);

   /// @brief 执行一次非阻塞 ZMQ 接收并按当前状态机处理握手或指令回复。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @return 成功收到并处理一条消息时返回 true；当前无消息或发生错误时返回 false。
   bool                     TryReceiveNonBlocking(const ulong nowMs);

   /// @brief 通过非阻塞 ZMQ 发送一条指令，并在成功后将状态机切换到等待回复状态。
   /// @param kind 命令类型枚举。
   /// @param payload 待发送的协议正文文本。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @return 发送成功时返回 true，失败时记录限流错误并返回 false。
   bool                     TrySendCommand(const ENUM_FOLLOW_COMMAND_KIND kind,
                                           const string payload,
                                           const ulong nowMs);

   /// @brief 响应图表“测试通信”按钮，向从端排队并发送 Test 探测指令。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   void                     TriggerTest(const ulong nowMs);

   /// @brief 响应图表“一键平仓”按钮，先向从端发送 CloseAll 再基于稳定票号快照全平主端持仓。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @note 仅平仓主端持仓，不触发反向对账；每笔主端平仓均记录成功、缺失或失败上下文。
   void                     TriggerCloseAll(const ulong nowMs);

   /// @brief 生成主端全部持仓稳定票号快照并逐笔执行平仓。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @param suppressBroadcast 是否将已尝试平仓的票号加入重复广播抑制列表（当已向从端发 CloseAll 时为 true）。
   /// @param report 输出本次主端批量平仓的成功、失败与已不存在统计。
   void                     CloseAllMasterPositions(const ulong nowMs,
                                                    const bool suppressBroadcast,
                                                    FollowCloseAllReport &report);

public:
   /// @brief 构造跟单服务端对象并初始化所有指针和运行状态为安全停用态。
   FollowServer();

   /// @brief 析构跟单服务端对象并确保释放 ZeroMQ 资源与图表控件。
   ~FollowServer();

   /// @brief 校验配置并按需启动 ZeroMQ 跟单服务端监听与图表面板。
   /// @param cfg 跟单服务端配置结构体。
   /// @return 未启用、回测模式安全跳过，或启动绑定全部成功时返回 true；配置无效、无 DLL 权限或绑定失败时释放资源并返回 false。
   /// @note 本方法完全非阻塞，不会在 OnInit 阶段死等从端连接。
   bool                     Start(const FollowServerConfig &cfg);

   /// @brief 停止跟单服务端、解绑并释放 ZeroMQ 套接字与上下文，同时清理图表控件与队列状态。
   void                     Stop();

   /// @brief 查询跟单服务端当前是否处于已启动监听状态。
   /// @return 已成功绑定端口并处于监听状态时返回 true，否则返回 false。
   bool                     IsRunning() const;

   /// @brief 查询当前是否已连接有效从端且未发生响应超时。
   /// @return 已完成握手且响应正常时返回 true，否则返回 false。
   bool                     IsClientConnected() const;

   /// @brief 在定时器或报价事件中执行一次非阻塞轮询：处理面板按钮、推进通信状态机并刷新界面显示。
   /// @note 非阻塞执行，不调用 Sleep；可安全在 OnTimer（250ms）与 OnTick 中高频调用。
   void                     Poll();

   /// @brief 处理主端交易事务回调：将符合条件的已受理交易单向序列化并推送给从端。
   /// @param trans 终端回调的交易事务结构。
   /// @param request 关联的交易请求结构。
   /// @param result 关联的交易结果结构。
   /// @note 仅同步 TRADE_TRANSACTION_REQUEST 且成功/已受理的订单；未启用或从端未连接时不堆积过期单。
   void                     OnTradeTransaction(const MqlTradeTransaction &trans,
                                               const MqlTradeRequest &request,
                                               const MqlTradeResult &result);
};

/// @brief 构造跟单服务端对象并初始化默认运行状态。
FollowServer::FollowServer() {
   m_config.Reset();
   ArrayResize(m_allowedSymbols, 0);
   m_context = NULL;
   m_socket = NULL;
   m_endpoint = "";
   m_socketState = FOLLOW_SOCK_STOPPED;
   m_started = false;
   m_clientConnected = false;
   m_clientTimedOut = false;
   m_inFlightKind = FOLLOW_CMD_NONE;
   m_inFlightSentMs = 0;
   m_lastProfitPollMs = 0;
   m_lastErrorLogMs = 0;
   m_lastTimeoutLogMs = 0;
   m_hasSlaveProfit = false;
   m_slaveProfit = 0.0;
   m_closeDeviationPoints = 100;
   ArrayResize(m_suppressedCloseTickets, 0);
   ArrayResize(m_suppressedCloseTimesMs, 0);
   m_panelCreated = false;
   m_isClosingMaster = false;
   m_trade.SetAsyncMode(false);
}

/// @brief 析构跟单服务端对象并确保资源成对释放。
FollowServer::~FollowServer() {
   Stop();
}

/// @brief 按限流间隔输出错误日志。
void FollowServer::LogThrottledError(const ulong nowMs, const string message) {
   if(m_lastErrorLogMs == 0 || nowMs < m_lastErrorLogMs || (nowMs - m_lastErrorLogMs) >= FOLLOW_LOG_COOLDOWN_MS) {
      m_lastErrorLogMs = nowMs;
      Print(message);
   }
}

/// @brief 按限流间隔输出超时或离线提示日志。
void FollowServer::LogThrottledTimeout(const ulong nowMs, const string message) {
   if(m_lastTimeoutLogMs == 0 || nowMs < m_lastTimeoutLogMs || (nowMs - m_lastTimeoutLogMs) >= FOLLOW_LOG_COOLDOWN_MS) {
      m_lastTimeoutLogMs = nowMs;
      Print(message);
   }
}

/// @brief 在主图表左上角绘制跟单状态、订单数、主从总盈亏与控制按钮。
void FollowServer::CreatePanel() {
   if(m_panelCreated)
      return;

   m_hua.lable(FOLLOW_UI_STATUS, "跟单: 等待连接", 20, 50, 0, clrGold, 10);
   m_hua.lable(FOLLOW_UI_POS_TITLE, "订单数:", 20, 72, 0, clrWhite, 10);
   m_hua.lable(FOLLOW_UI_POS_COUNT, IntegerToString(PositionsTotal()), 85, 72, 0, clrLime, 10);
   m_hua.lable(FOLLOW_UI_PROFIT_TITLE, "主从盈亏:", 20, 94, 0, clrWhite, 10);
   m_hua.lable(FOLLOW_UI_PROFIT_VAL, "--", 95, 94, 0, clrSilver, 10);
   m_hua.button(FOLLOW_UI_CLOSE_ALL, "一键平仓", 20, 120, 110, 28, 0, clrRed, 10);
   m_hua.button(FOLLOW_UI_TEST, "测试通信", 20, 154, 110, 28, 0, clrDodgerBlue, 10);
   m_hua.SetObjectState(FOLLOW_UI_CLOSE_ALL, false);
   m_hua.SetObjectState(FOLLOW_UI_TEST, false);
   m_panelCreated = true;
   ChartRedraw(0);
}

/// @brief 清理本模块创建的全部图表对象。
void FollowServer::DestroyPanel() {
   if(!m_panelCreated)
      return;

   m_hua.DeleteObj(FOLLOW_UI_STATUS);
   m_hua.DeleteObj(FOLLOW_UI_POS_TITLE);
   m_hua.DeleteObj(FOLLOW_UI_POS_COUNT);
   m_hua.DeleteObj(FOLLOW_UI_PROFIT_TITLE);
   m_hua.DeleteObj(FOLLOW_UI_PROFIT_VAL);
   m_hua.DeleteObj(FOLLOW_UI_CLOSE_ALL);
   m_hua.DeleteObj(FOLLOW_UI_TEST);
   m_panelCreated = false;
   ChartRedraw(0);
}

/// @brief 刷新图表上的连接状态、主端持仓笔数与主从合并盈亏。
void FollowServer::UpdatePanel() {
   if(!m_panelCreated)
      return;

   if(m_clientConnected) {
      m_hua.SetColorText(FOLLOW_UI_STATUS, StringFormat("跟单: 已连接(:%d)", m_config.port), (int)clrLime);
   } else if(m_clientTimedOut) {
      m_hua.SetColorText(FOLLOW_UI_STATUS, StringFormat("跟单: 响应超时(:%d)", m_config.port), (int)clrOrangeRed);
   } else {
      m_hua.SetColorText(FOLLOW_UI_STATUS, StringFormat("跟单: 等待连接(:%d)", m_config.port), (int)clrGold);
   }

   m_hua.SetText(FOLLOW_UI_POS_COUNT, IntegerToString(PositionsTotal()));

   double masterProfit = AccountInfoDouble(ACCOUNT_PROFIT);
   if(m_clientConnected && m_hasSlaveProfit) {
      double combined = 0.0;
      if(CalcFollowCombinedProfit(masterProfit, m_slaveProfit, combined)) {
         color profitColor = combined >= 0.0 ? clrLime : clrOrangeRed;
         m_hua.SetColorText(FOLLOW_UI_PROFIT_VAL, DoubleToString(combined, 2), (int)profitColor);
      } else {
         m_hua.SetColorText(FOLLOW_UI_PROFIT_VAL, "数据异常", (int)clrOrangeRed);
      }
   } else if(MathIsValidNumber(masterProfit)) {
      m_hua.SetColorText(FOLLOW_UI_PROFIT_VAL, StringFormat("主:%s(从离线)", DoubleToString(masterProfit, 2)), (int)clrSilver);
   } else {
      m_hua.SetColorText(FOLLOW_UI_PROFIT_VAL, "--", (int)clrSilver);
   }
}

/// @brief 检查并响应图表面板上的“一键平仓”与“测试通信”按钮点击。
void FollowServer::HandlePanelButtons(const ulong nowMs) {
   if(!m_panelCreated)
      return;

   if(m_hua.GetButtonState(FOLLOW_UI_CLOSE_ALL)) {
      m_hua.SetObjectState(FOLLOW_UI_CLOSE_ALL, false);
      TriggerCloseAll(nowMs);
   }
   if(m_hua.GetButtonState(FOLLOW_UI_TEST)) {
      m_hua.SetObjectState(FOLLOW_UI_TEST, false);
      TriggerTest(nowMs);
   }
}

/// @brief 登记已由“一键平仓”处理的主端持仓票号，避免后续 OnTradeTransaction 重复广播单笔平仓。
void FollowServer::AddSuppressedCloseTicket(const ulong ticket, const ulong nowMs) {
   if(ticket == 0)
      return;
   int size = ArraySize(m_suppressedCloseTickets);
   for(int i = 0; i < size; i++) {
      if(m_suppressedCloseTickets[i] == ticket) {
         m_suppressedCloseTimesMs[i] = nowMs;
         return;
      }
   }
   ArrayResize(m_suppressedCloseTickets, size + 1);
   ArrayResize(m_suppressedCloseTimesMs, size + 1);
   m_suppressedCloseTickets[size] = ticket;
   m_suppressedCloseTimesMs[size] = nowMs;
}

/// @brief 消费并移除指定票号的重复广播抑制记录。
bool FollowServer::ConsumeSuppressedCloseTicket(const ulong ticket) {
   if(ticket == 0)
      return false;
   int size = ArraySize(m_suppressedCloseTickets);
   for(int i = 0; i < size; i++) {
      if(m_suppressedCloseTickets[i] == ticket) {
         for(int j = i + 1; j < size; j++) {
            m_suppressedCloseTickets[j - 1] = m_suppressedCloseTickets[j];
            m_suppressedCloseTimesMs[j - 1] = m_suppressedCloseTimesMs[j];
         }
         ArrayResize(m_suppressedCloseTickets, size - 1);
         ArrayResize(m_suppressedCloseTimesMs, size - 1);
         return true;
      }
   }
   return false;
}

/// @brief 清理过期的重复广播抑制票号记录。
void FollowServer::PruneSuppressedTickets(const ulong nowMs) {
   int size = ArraySize(m_suppressedCloseTickets);
   if(size <= 0)
      return;
   int writeIdx = 0;
   for(int i = 0; i < size; i++) {
      bool expired = (nowMs >= m_suppressedCloseTimesMs[i] &&
                      (nowMs - m_suppressedCloseTimesMs[i]) > FOLLOW_SUPPRESS_TICKET_TTL_MS);
      if(expired)
         continue;
      if(writeIdx != i) {
         m_suppressedCloseTickets[writeIdx] = m_suppressedCloseTickets[i];
         m_suppressedCloseTimesMs[writeIdx] = m_suppressedCloseTimesMs[i];
      }
      writeIdx++;
   }
   if(writeIdx != size) {
      ArrayResize(m_suppressedCloseTickets, writeIdx);
      ArrayResize(m_suppressedCloseTimesMs, writeIdx);
   }
}

/// @brief 非阻塞尝试接收一条从端消息并更新状态机与业务状态。
bool FollowServer::TryReceiveNonBlocking(const ulong nowMs) {
   if(m_socket == NULL)
      return false;

   ZmqMsg msg;
   if(!m_socket.recv(msg, true)) {
      int err = Zmq::errorNumber();
      if(err != EAGAIN && err != EWOULDBLOCK && err != 0) {
         LogThrottledError(nowMs,
                           StringFormat("[跟单服务端] ZeroMQ 接收异常：errno=%d(%s) state=%d",
                                        err, Zmq::errorMessage(err), (int)m_socketState));
      }
      return false;
   }

   string data = msg.getData();
   bool wasConnected = m_clientConnected;
   m_clientConnected = true;
   m_clientTimedOut = false;

   if(m_socketState == FOLLOW_SOCK_WAIT_HANDSHAKE || data == FOLLOW_CMD_TOKEN_HANDSHAKE) {
      if(!wasConnected || m_socketState == FOLLOW_SOCK_WAIT_HANDSHAKE) {
         PrintFormat("[跟单服务端] 已收到从端连接握手：%s（端口=%d）", data, m_config.port);
      } else {
         PrintFormat("[跟单服务端] 检测到从端重新连接握手：%s（端口=%d）", data, m_config.port);
      }
      m_inFlightKind = FOLLOW_CMD_NONE;
      m_inFlightSentMs = 0;
      m_socketState = FOLLOW_SOCK_READY_TO_SEND;
      return true;
   }

   ENUM_FOLLOW_COMMAND_KIND finishedKind = m_inFlightKind;
   m_inFlightKind = FOLLOW_CMD_NONE;
   m_inFlightSentMs = 0;
   m_socketState = FOLLOW_SOCK_READY_TO_SEND;

   if(finishedKind == FOLLOW_CMD_TEST) {
      PrintFormat("[跟单服务端] 通信测试成功，从端返回：%s", data);
   } else if(finishedKind == FOLLOW_CMD_CLOSE_ALL) {
      PrintFormat("[跟单服务端] 从端一键平仓已回复：%s", data);
   } else if(finishedKind == FOLLOW_CMD_TRADE) {
      PrintFormat("[跟单服务端] 从端交易同步已回复：%s", data);
   } else if(finishedKind == FOLLOW_CMD_PROFIT) {
      double parsedProfit = 0.0;
      if(TryParseFollowSlaveProfit(data, parsedProfit)) {
         m_slaveProfit = parsedProfit;
         m_hasSlaveProfit = true;
      } else {
         m_hasSlaveProfit = false;
         LogThrottledError(nowMs, StringFormat("[跟单服务端] 解析从端浮动盈亏失败，原始回包：%s", data));
      }
   }
   return true;
}

/// @brief 非阻塞发送单条指令并在成功后进入等待回复状态。
bool FollowServer::TrySendCommand(const ENUM_FOLLOW_COMMAND_KIND kind,
                                  const string payload,
                                  const ulong nowMs) {
   if(m_socket == NULL || m_socketState != FOLLOW_SOCK_READY_TO_SEND)
      return false;

   ZmqMsg req(payload);
   if(!m_socket.send(req, true)) {
      int err = Zmq::errorNumber();
      if(err != EAGAIN && err != EWOULDBLOCK) {
         LogThrottledError(nowMs,
                           StringFormat("[跟单服务端] ZeroMQ 发送失败：cmdKind=%d errno=%d(%s)",
                                        (int)kind, err, Zmq::errorMessage(err)));
      }
      return false;
   }

   m_inFlightKind = kind;
   m_inFlightSentMs = nowMs;
   m_socketState = FOLLOW_SOCK_WAIT_REPLY;
   return true;
}

/// @brief 有上限推进 ZeroMQ 非阻塞状态机，实现见类声明处说明。
void FollowServer::PumpTransport(const ulong nowMs) {
   if(!m_started || m_socket == NULL)
      return;

   for(int step = 0; step < FOLLOW_MAX_PUMP_STEPS; step++) {
      if(m_socketState == FOLLOW_SOCK_WAIT_HANDSHAKE || m_socketState == FOLLOW_SOCK_WAIT_REPLY) {
         if(TryReceiveNonBlocking(nowMs))
            continue;

         if(m_socketState == FOLLOW_SOCK_WAIT_REPLY &&
            m_inFlightSentMs > 0 &&
            nowMs >= m_inFlightSentMs &&
            (nowMs - m_inFlightSentMs) >= (ulong)m_config.replyTimeoutMs) {
            m_clientConnected = false;
            m_clientTimedOut = true;
            m_hasSlaveProfit = false;
            LogThrottledTimeout(nowMs,
                                StringFormat("[跟单服务端] 等待从端回复超时（已超过 %d ms，cmdKind=%d），继续非阻塞等待从端恢复或重连",
                                             m_config.replyTimeoutMs, (int)m_inFlightKind));
         }
         break;
      }

      if(m_socketState == FOLLOW_SOCK_READY_TO_SEND) {
         FollowCommandItem nextItem;
         if(m_queue.Peek(nextItem)) {
            if(!TrySendCommand(nextItem.kind, nextItem.payload, nowMs))
               break;
            m_queue.Pop();
            if(nextItem.kind == FOLLOW_CMD_TRADE) {
               PrintFormat("[跟单服务端] 已推送主端交易到从端：%s", nextItem.payload);
            }
            continue;
         }

         if(m_clientConnected &&
            (m_lastProfitPollMs == 0 ||
             nowMs < m_lastProfitPollMs ||
             (nowMs - m_lastProfitPollMs) >= (ulong)m_config.profitPollMs)) {
            m_lastProfitPollMs = nowMs;
            if(!TrySendCommand(FOLLOW_CMD_PROFIT, FOLLOW_CMD_TOKEN_PROFIT, nowMs))
               break;
            continue;
         }
         break;
      }

      break;
   }
}

/// @brief 触发通信测试指令。
void FollowServer::TriggerTest(const ulong nowMs) {
   if(!m_started)
      return;

   PumpTransport(nowMs);
   if(!m_clientConnected) {
      PrintFormat("[跟单服务端] 通信测试跳过：尚未连接从端（监听端口=%d）", m_config.port);
      return;
   }

   if(!m_queue.Enqueue(FOLLOW_CMD_TEST, FOLLOW_CMD_TOKEN_TEST, nowMs, false)) {
      Print("[跟单服务端] 通信测试入队失败：发送队列已满");
      return;
   }
   Print("[跟单服务端] 已发起通信测试指令，等待从端响应");
   PumpTransport(nowMs);
}

/// @brief 生成稳定主端持仓票号快照并逐笔平仓，实现见类声明处说明。
void FollowServer::CloseAllMasterPositions(const ulong nowMs,
                                           const bool suppressBroadcast,
                                           FollowCloseAllReport &report) {
   report.Reset();
   if(m_isClosingMaster)
      return;
   m_isClosingMaster = true;

   int posCount = PositionsTotal();
   ulong positionTickets[];
   ArrayResize(positionTickets, posCount);
   int snapshotSize = 0;
   for(int i = 0; i < posCount; i++) {
      ulong ticket = PositionGetTicket(i);
      if(ticket > 0) {
         positionTickets[snapshotSize] = ticket;
         snapshotSize++;
      }
   }
   ArrayResize(positionTickets, snapshotSize);
   report.totalPositions = snapshotSize;

   for(int i = 0; i < snapshotSize; i++) {
      ulong ticket = positionTickets[i];
      if(suppressBroadcast)
         AddSuppressedCloseTicket(ticket, nowMs);

      string symbol = "";
      long magic = 0;
      double volume = 0.0;
      uint retcode = 0;
      string retDesc = "";
      ulong dealTicket = 0;
      int lastErr = 0;
      string denyReason = "";
      bool sent = false;

      ENUM_FOLLOW_CLOSE_STATUS status = TryCloseFollowPositionTicket(m_trade, ticket, m_closeDeviationPoints,
                                                              symbol, magic, volume,
                                                              retcode, retDesc, dealTicket,
                                                              lastErr, denyReason, sent);
      if(status == FOLLOW_CLOSE_MISSING) {
         if(suppressBroadcast)
            ConsumeSuppressedCloseTicket(ticket);
         report.missingPositions++;
         continue;
      }
      if(status == FOLLOW_CLOSE_DENIED) {
         if(suppressBroadcast)
            ConsumeSuppressedCloseTicket(ticket);
         report.failedPositions++;
         PrintFormat("[跟单服务端] 主端一键平仓跳过：原因=%s symbol=%s ticket=%I64u magic=%I64d lots=%.4f",
                     denyReason, symbol, ticket, magic, volume);
         continue;
      }
      if(status == FOLLOW_CLOSE_OK) {
         report.closedPositions++;
         PrintFormat("[跟单服务端] 主端一键平仓成功：symbol=%s ticket=%I64u magic=%I64d lots=%.4f retcode=%u deal=%I64u",
                     symbol, ticket, magic, volume, retcode, dealTicket);
      } else {
         if(suppressBroadcast)
            ConsumeSuppressedCloseTicket(ticket);
         report.failedPositions++;
         PrintFormat("[跟单服务端] 主端一键平仓失败：symbol=%s ticket=%I64u magic=%I64d lots=%.4f sent=%s retcode=%u(%s) err=%d",
                     symbol, ticket, magic, volume, sent ? "true" : "false", retcode, retDesc, lastErr);
      }
   }

   m_isClosingMaster = false;
}

/// @brief 执行主从一键全平操作：向已连接从端优先下发 CloseAll，并逐笔平掉主端持仓。
void FollowServer::TriggerCloseAll(const ulong nowMs) {
   if(!m_started)
      return;

   PumpTransport(nowMs);
   bool queuedForSlave = false;
   if(m_clientConnected) {
      queuedForSlave = m_queue.Enqueue(FOLLOW_CMD_CLOSE_ALL, FOLLOW_CMD_TOKEN_CLOSE_ALL, nowMs, true);
      if(queuedForSlave) {
         Print("[跟单服务端] 已向从端下发 CloseAll 全平指令");
         PumpTransport(nowMs);
      } else {
         Print("[跟单服务端] 向从端入队 CloseAll 失败：发送队列已满，仍继续执行主端全平");
      }
   } else {
      Print("[跟单服务端] 从端未连接，无法向从端发送 CloseAll，仅执行主端一键平仓");
   }

   FollowCloseAllReport report;
   CloseAllMasterPositions(nowMs, queuedForSlave, report);
   PrintFormat("[跟单服务端] 一键平仓完成：主端持仓=%d 成功=%d 失败=%d 已平/不存在=%d 从端指令已发=%s",
               report.totalPositions, report.closedPositions, report.failedPositions,
               report.missingPositions, queuedForSlave ? "true" : "false");
}

/// @brief 校验配置并按需启动 ZeroMQ 跟单服务端，实现见类声明处说明。
bool FollowServer::Start(const FollowServerConfig &cfg) {
   Stop();

   string errorReason = "";
   if(!ValidateFollowServerConfig(cfg, errorReason)) {
      PrintFormat("[跟单服务端] 配置无效：%s", errorReason);
      return false;
   }

   m_config = cfg;
   if(!m_config.enabled)
      return true;

   if((bool)MQLInfoInteger(MQL_TESTER)) {
      Print("[跟单服务端] 回测模式下自动跳过 ZeroMQ 跟单服务端启动");
      return true;
   }

   if(!MQLInfoInteger(MQL_DLLS_ALLOWED)) {
      Print("[跟单服务端] 启动失败：当前 EA 未开启“允许 DLL 导入”，无法加载 libzmq.dll");
      return false;
   }

   int filterCount = ParseFollowMasterSymbols(m_config.relations, m_allowedSymbols);

   m_context = new Context(NULL);
   if(CheckPointer(m_context) != POINTER_DYNAMIC || m_context.ref() == 0) {
      Print("[跟单服务端] 启动失败：创建 ZeroMQ Context 失败，请确认 MQL5\\Libraries 下存在 libzmq.dll 与 libsodium.dll");
      Stop();
      return false;
   }

   m_socket = new Socket(*m_context, ZMQ_REP);
   if(CheckPointer(m_socket) != POINTER_DYNAMIC || !m_socket.valid()) {
      PrintFormat("[跟单服务端] 启动失败：创建 ZeroMQ REP 套接字失败，errno=%d(%s)",
                  Zmq::errorNumber(), Zmq::errorMessage());
      Stop();
      return false;
   }

   // 卸载时立刻关闭套接字，避免未发消息导致 MT5 线程挂起
   m_socket.setLinger(0);
   m_socket.setReceiveTimeout(0);
   m_socket.setSendTimeout(0);

   m_endpoint = "tcp://*:" + IntegerToString(m_config.port);
   if(!m_socket.bind(m_endpoint)) {
      PrintFormat("[跟单服务端] 绑定监听地址 %s 失败：errno=%d(%s)",
                  m_endpoint, Zmq::errorNumber(), Zmq::errorMessage());
      Stop();
      return false;
   }

   m_started = true;
   m_socketState = FOLLOW_SOCK_WAIT_HANDSHAKE;
   m_clientConnected = false;
   m_clientTimedOut = false;
   m_hasSlaveProfit = false;
   m_slaveProfit = 0.0;
   m_trade.SetDeviationInPoints(m_closeDeviationPoints);

   if(m_config.showPanel) {
      CreatePanel();
      UpdatePanel();
   }

   PrintFormat("[跟单服务端] 已启动（单向模式，非阻塞 REP）：endpoint=%s 品种过滤数=%d(0=全部) 盈亏轮询=%dms 响应超时=%dms 面板=%s",
               m_endpoint, filterCount, m_config.profitPollMs, m_config.replyTimeoutMs,
               m_config.showPanel ? "开启" : "关闭");
   return true;
}

/// @brief 停止跟单服务端并成对释放 ZeroMQ 资源与图表对象。
void FollowServer::Stop() {
   DestroyPanel();

   if(CheckPointer(m_socket) == POINTER_DYNAMIC) {
      m_socket.setLinger(0);
      if(m_started && m_endpoint != "")
         m_socket.unbind(m_endpoint);
      delete m_socket;
   }
   m_socket = NULL;

   if(CheckPointer(m_context) == POINTER_DYNAMIC) {
      delete m_context;
   }
   m_context = NULL;

   m_endpoint = "";
   m_socketState = FOLLOW_SOCK_STOPPED;
   m_started = false;
   m_clientConnected = false;
   m_clientTimedOut = false;
   m_inFlightKind = FOLLOW_CMD_NONE;
   m_inFlightSentMs = 0;
   m_lastProfitPollMs = 0;
   m_lastErrorLogMs = 0;
   m_lastTimeoutLogMs = 0;
   m_hasSlaveProfit = false;
   m_slaveProfit = 0.0;
   m_isClosingMaster = false;
   m_queue.Clear();
   ArrayResize(m_allowedSymbols, 0);
   ArrayResize(m_suppressedCloseTickets, 0);
   ArrayResize(m_suppressedCloseTimesMs, 0);
}

/// @brief 查询跟单服务端是否正在运行。
bool FollowServer::IsRunning() const {
   return m_started;
}

/// @brief 查询从端当前是否已连接且响应正常。
bool FollowServer::IsClientConnected() const {
   return m_started && m_clientConnected;
}

/// @brief 非阻塞轮询按钮事件、通信状态机与面板显示，实现见类声明处说明。
void FollowServer::Poll() {
   if(!m_started || m_socket == NULL)
      return;

   ulong nowMs = GetTickCount64();
   PruneSuppressedTickets(nowMs);

   int expiredTrades = m_queue.PruneExpiredTrades(nowMs, FOLLOW_TRADE_QUEUE_TTL_MS);
   if(expiredTrades > 0) {
      LogThrottledTimeout(nowMs,
                          StringFormat("[跟单服务端] 已丢弃 %d 条超时未发出的主端交易消息（TTL=%d ms），避免从端执行过期行情单",
                                       expiredTrades, FOLLOW_TRADE_QUEUE_TTL_MS));
   }

   HandlePanelButtons(nowMs);
   PumpTransport(nowMs);
   UpdatePanel();
}

/// @brief 处理主端交易事务回调并单向推送给从端，实现见类声明处说明。
void FollowServer::OnTradeTransaction(const MqlTradeTransaction &trans,
                                      const MqlTradeRequest &request,
                                      const MqlTradeResult &result) {
   if(!m_started || m_socket == NULL)
      return;
   if(!ShouldBroadcastFollowTransaction(trans, request, result))
      return;
   if(!IsFollowSymbolAllowed(request.symbol, m_allowedSymbols))
      return;

   if(request.position != 0 && ConsumeSuppressedCloseTicket(request.position))
      return;

   ulong nowMs = GetTickCount64();
   PumpTransport(nowMs);

   if(!m_clientConnected) {
      LogThrottledTimeout(nowMs,
                          StringFormat("[跟单服务端] 从端未连接，跳过同步主端交易：symbol=%s action=%d order=%I64u position=%I64u lots=%.4f",
                                       request.symbol, (int)request.action, result.order, request.position, request.volume));
      return;
   }

   int symbolDigits = (int)SymbolInfoInteger(request.symbol, SYMBOL_DIGITS);
   if(symbolDigits < 0 || symbolDigits > 8)
      symbolDigits = -1;

   string payload = SerializeFollowTradeTransaction(request, result, symbolDigits);
   if(!m_queue.Enqueue(FOLLOW_CMD_TRADE, payload, nowMs, false)) {
      LogThrottledError(nowMs,
                        StringFormat("[跟单服务端] 发送队列已满（上限=%d），丢弃交易同步：symbol=%s order=%I64u",
                                     FOLLOW_QUEUE_MAX_CAPACITY, request.symbol, result.order));
      return;
   }

   PumpTransport(nowMs);
}

#endif // FOLLOW_EA_SERVER_MQH
