//+------------------------------------------------------------------+
//|                                                      SuperEa.mq5 |
//|                                  Copyright 2022, MetaQuotes Ltd. |
//|              ---------                               https://www.mql5.com |
//+---------------------------------------------------------+
//+------------------------------------------------------------------+
//| EA 初始化函数                                                     |
//+------------------------------------------------------------------+

#include "../Include/ImportDll.mqh"
#include  "./HandleEvent.mqh"
#include  "./Strategy.mqh"
#include  "./UI.mqh"
#include  "./ApiHelper.mqh"
#include  "./WsServer.mqh"
#include  "../Include/OrderHelper.mqh"
#include  "../Include/JAson.mqh"
#include  "../Include/InputModel.mqh"
#include  "../Include/IndicatorInput.mqh"
#include  "../Include/Shuju.mqh"
#include  "../Include/CCandlePattern.mqh"
#include  "../Include/IndicatorRecommend.mqh"
#include "../Include/Jiaoyi.mqh"
#include  "./StopMoveLoss.mqh"
#include  "./DailyLossGuard.mqh"
#include  "./SingleLossGuard.mqh"
#include  "./FollowServer.mqh"
#include  "./SingleInstanceGuard.mqh"
input int Magic = 10; //魔术码
input bool WsEnabled = true; //启用 WebSocket 通信（EA 做服务端监听，网站主动连入）
input string WsHost = "127.0.0.1"; //监听地址（与网站同机时填 127.0.0.1，只接受本机连入）
input int WsPort = 5556; //EA WebSocket 服务监听端口
input string WsToken = ""; //WebSocket 令牌（须与网站 EA 通信设置中的令牌一致，由预设或实盘参数注入）
input string CanOpenOrderMinutes = "0,1,2,3,4,5,6,7,8,9,10"; //可以开仓的分钟数
input bool IsCheckOrder = true; //检查订单是否重仓
input bool isLimitPositionSum=true;//是否限制总仓位之和
input int PositionSum=20;//总仓位最大百分比

input bool IsCheckPrice = true; //每隔多长时间报价
input string Minutes = "0"; //每小时多少分钟开始通知价格 逗号隔开
input string hookUrl = ""; //通知api Url地址
input string WxPushUrl = ""; //微信推送地址（OpenOrders 微信推送接口完整地址，留空不推送）

input string OtherRate="BTCJPYm:100";//其他品种波动一个点换算率
input bool IsNotifyProfitAndLoss = true; //是否通知盈利或者亏损
input int profitPoints=800;  //盈利超过多少点开始通知
input int stoplossPoints=800;//浮亏超过多少点开始通知

input bool IsAutoAddSl = true; //如果没有止损止盈自动加上止损止盈
input long AutoSlPoint = 1200; //自动设置止损点数（单位：点）
input bool IsAutoSetTp = true; //没有设置止盈是否自动设置止盈
input long AutoTpPoint = 1800; //止盈点数（单位：点）
input int   Distance=800; //距离点数（单位：点）
input int   DriftPoint=400;//漂移点数（单位：点）
input int   StopLossPoint=1500;//止损点数（单位：点）
input string Remind="不要手工加仓,不要扩大止损参数,不要害怕止损,买定离手,富贵在天"; //交易纪律提醒文本

input string label="********移动止损*****************";
input bool MoveStopOpen=true;//开关
input int  PriceStartPoint=1000;//开始移动止损点数
input int  PriceProfitAddPoint=300;//价格波动多少
input int  PositionMoveStep=300;//移动止损步长
input int  PositionMovePoint=100;//开始移动止损位置


input int MaxCount=10;//每日最大交易次数（单位：笔）
input bool IsEnableSingleMaxLoss = false; //是否启用单笔最大止损金额控制
input double SingleMaxLossAmount = 50.0; //单笔最大止损金额（账户货币，必须大于 0）
input bool IsEnableDailyMaxLoss = true; //是否启用每日最大亏损控制
input double DailyMaxLossAmount = 450.0; //每日最大亏损金额（账户货币，必须大于 0）
input bool IsEnableDailyMaxProfit = false; //是否启用当日最大盈利控制
input double DailyMaxProfitAmount = 100.0; //当日最大盈利金额（账户货币，必须大于 0）

input string IndicatorSettings="********指标统计********";
input int IndicatorRsiPeriod=14;//RSI周期
input ENUM_APPLIED_PRICE IndicatorRsiAppliedPrice=PRICE_CLOSE;//RSI应用价格
input int IndicatorMacdFast=12;//MACD快线周期
input int IndicatorMacdSlow=26;//MACD慢线周期
input int IndicatorMacdSignal=9;//MACD信号线周期
input ENUM_APPLIED_PRICE IndicatorMacdAppliedPrice=PRICE_CLOSE;//MACD应用价格
input int IndicatorShortMaArrange=20;//均线排列短周期
input int IndicatorMiddleMaArrange=40;//均线排列中周期
input int IndicatorLongMaArrange=60;//均线排列长周期
input int IndicatorMaArrangeShift=0;//均线排列偏移
input ENUM_MA_METHOD IndicatorMaArrangeMethod=MODE_SMA;//均线排列算法
input ENUM_APPLIED_PRICE IndicatorMaArrangeAppliedPrice=PRICE_CLOSE;//均线排列应用价格
input int IndicatorShortMaCross=20;//均线交叉短周期
input int IndicatorLongMaCross=40;//均线交叉长周期
input int IndicatorMaCrossShift=0;//均线交叉偏移
input ENUM_MA_METHOD IndicatorMaCrossMethod=MODE_SMA;//均线交叉算法
input ENUM_APPLIED_PRICE IndicatorMaCrossAppliedPrice=PRICE_CLOSE;//均线交叉应用价格

input string FollowSettings="********跟单服务端********"; //跟单服务端参数分组标题
input bool   FollowEnabled=false; //是否启用 ZeroMQ 单向跟单服务端（兼容 FollowEaClient）
input int    FollowPort=9977; //跟单服务端 ZeroMQ 监听端口（有效范围 1~65535）
input string FollowRelations=""; //允许跟单的主端品种列表（留空转发全部品种；支持“主:从”或逗号分隔主品种）
input bool   FollowShowPanel=true; //启用跟单时是否在图表显示跟单面板（订单数、一键平仓、测试通信、主从盈亏）
input int    FollowProfitPollMs=1000; //向从端轮询浮动盈亏的间隔（单位：毫秒，必须大于 0）
input int    FollowReplyTimeoutMs=5000; //等待从端响应的超时时长（单位：毫秒，必须大于 0）


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
InputModel mInputModel;
IndicatorInput mIndicatorInput;
CCandlePattern mCCandlePattern;
//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
ApiHelper mApiHelper(Magic);
WsServer mWsServer;
UI mUi(WsPort);
Strategy mStrategy(Magic);
HandleEvent mEvent(Magic);
OrderHelper mOrderHelper;
StopMoveLoss mStopMoveLoss;
/// @brief 每日盈亏风控守护实例，负责监控账户当日亏损与当日盈利并在触达上限后全平全部持仓与挂单。
DailyLossGuard mDailyLossGuard;
/// @brief 单笔最大止损金额风控守护实例，负责监控单笔持仓浮亏并在触达上限后强平超限持仓。
SingleLossGuard mSingleLossGuard;
/// @brief ZeroMQ 单向跟单服务端实例，负责将主端交易推送给 FollowEaClient 并提供主从盈亏展示与图表控制按钮。
FollowServer mFollowServer;
Notify  mNotify;
bool isListenOrder = true;

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+



//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 当前 EA 实例认领到的单调递增序号（实时模式 >= 1，回测模式为 0）。
ulong g_superEaInstanceSeq = 0;
/// @brief 标记当前实例是否已被更新实例接管并触发退出，防止重复执行释放与卸载调用。
bool g_superEaSuperseded = false;

/// @brief 判断当前运行环境是否处于策略回测或优化测试器中。
/// @return 处于回测器中时返回 true，否则返回 false。
bool IsBacktest() {
   return (bool)MQLInfoInteger(MQL_TESTER);
}

/// @brief 检查当前实例是否已被更新的 SuperEa 实例取代；若已被取代则立即释放资源并从当前图表停止卸载。
/// @return 当前实例已被更新实例取代（含此前已触发退出）时返回 true，否则返回 false。
/// @note 仅释放本实例持有的通信服务、定时器和指标句柄，并调用 ExpertRemove 与 ChartClose 主动停机。
bool StopIfSupersededSuperEa() {
   if(g_superEaSuperseded)
      return true;
   if(!IsSuperEaInstanceSuperseded(g_superEaInstanceSeq))
      return false;

   g_superEaSuperseded = true;
   PrintFormat("检测到更新的 SuperEa 实例已接管（本实例序号=%I64u），立即停止并卸载旧实例：chartId=%I64d symbol=%s",
               g_superEaInstanceSeq, ChartID(), Symbol());
   mFollowServer.Stop();
   mWsServer.Close();
   EventKillTimer();
   mApiHelper.ReleaseMaHandles();
   ExpertRemove();
   ChartClose(ChartID());
   return true;
}


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+


/// @brief 执行风控、通信服务、四周期均线句柄与 250 毫秒轮询定时器的核心初始化流程。
/// @return 全部组件与定时器均初始化成功时返回 true，否则释放已建资源并返回 false。
bool InitializeSuperEaRuntime() {
   Init();
   if(!mDailyLossGuard.Configure(IsEnableDailyMaxLoss, DailyMaxLossAmount,
                                 IsEnableDailyMaxProfit, DailyMaxProfitAmount)) {
      PrintFormat("初始化每日盈亏风控失败，IsEnableDailyMaxLoss=%s DailyMaxLossAmount=%.4f IsEnableDailyMaxProfit=%s DailyMaxProfitAmount=%.4f",
                  IsEnableDailyMaxLoss ? "true" : "false", DailyMaxLossAmount,
                  IsEnableDailyMaxProfit ? "true" : "false", DailyMaxProfitAmount);
      return false;
   }
   if(!mSingleLossGuard.Configure(IsEnableSingleMaxLoss, SingleMaxLossAmount)) {
      PrintFormat("初始化单笔最大止损风控失败，IsEnableSingleMaxLoss=%s SingleMaxLossAmount=%.4f",
                  IsEnableSingleMaxLoss ? "true" : "false", SingleMaxLossAmount);
      return false;
   }
   mWsServer.Configure(WsEnabled, WsHost, WsPort, "/ws/ea", WsToken);
   if(!mApiHelper.InitializeMaHandles(Symbol())) {
      PrintFormat("初始化均线句柄失败，品种=%s", Symbol());
      mWsServer.Close();
      return false;
   }
   FollowServerConfig followConfig;
   followConfig.Reset();
   followConfig.enabled = FollowEnabled;
   followConfig.port = FollowPort;
   followConfig.relations = FollowRelations;
   followConfig.showPanel = FollowShowPanel;
   followConfig.profitPollMs = FollowProfitPollMs;
   followConfig.replyTimeoutMs = FollowReplyTimeoutMs;
   if(!mFollowServer.Start(followConfig)) {
      PrintFormat("初始化跟单服务端失败，FollowEnabled=%s FollowPort=%d FollowProfitPollMs=%d FollowReplyTimeoutMs=%d",
                  FollowEnabled ? "true" : "false", FollowPort, FollowProfitPollMs, FollowReplyTimeoutMs);
      mApiHelper.ReleaseMaHandles();
      mWsServer.Close();
      return false;
   }
   bool isBack = IsBacktest();
   InteractionHelper::SetIsBackTest(isBack);
   ResetLastError();
   if(!EventSetMillisecondTimer(250)) {
      PrintFormat("启动 250 毫秒 API 轮询定时器失败，错误码: %d", GetLastError());
      mFollowServer.Stop();
      mApiHelper.ReleaseMaHandles();
      mWsServer.Close();
      return false;
   }
   return true;
}

/// @brief 初始化 EA：先认领最新实例序号并停掉终端内已运行的旧 SuperEa 实例以保证单实例运行，再完成风控、通信、均线与定时器初始化。
/// @return 单实例接管与全部组件初始化均成功时返回 INIT_SUCCEEDED，否则释放锁与已建资源并返回 INIT_FAILED。
int OnInit() {
   g_superEaSuperseded = false;
   g_superEaInstanceSeq = 0;

   double takeoverLockToken = 0.0;
   if(!AcquireAndStopOtherSuperEaInstances(takeoverLockToken, g_superEaInstanceSeq))
      return INIT_FAILED;

   bool initialized = InitializeSuperEaRuntime();
   if(initialized && (IsStopped() || IsSuperEaInstanceSuperseded(g_superEaInstanceSeq))) {
      mFollowServer.Stop();
      mWsServer.Close();
      EventKillTimer();
      mApiHelper.ReleaseMaHandles();
      initialized = false;
   }
   ReleaseSuperEaTakeoverLock(takeoverLockToken);
   return initialized ? INIT_SUCCEEDED : INIT_FAILED;
}



//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 将 EA 输入参数写入模型，并初始化 API、策略、订单与移动止损组件。
/// @note 此方法会更新多个全局组件的配置状态。
void Init() {

   mInputModel.IsCheckOrder = IsCheckOrder;
   mInputModel.IsCheckOrderSource = true;
   mInputModel.IsCheckPrice = IsCheckPrice;
   mInputModel.isLimitPositionSum=isLimitPositionSum;
   mInputModel.PositionSum=PositionSum;
   mInputModel.CanOpenOrderMinutes = CanOpenOrderMinutes; //
   mInputModel.Minutes = Minutes;
   mInputModel.hookUrl = hookUrl;
   mInputModel.WxPushUrl = WxPushUrl;
   mInputModel.IsNotifyProfitAndLoss = IsNotifyProfitAndLoss;
   mInputModel.stoplossPoints=stoplossPoints;
   mInputModel.profitPoints=profitPoints;

   mInputModel.OtherRate=OtherRate;
//提示
   mInputModel.Remind=Remind;
   string symbol=Symbol();
   mInputModel.Magic = Magic;
   mInputModel.IsAutoAddSl = IsAutoAddSl;
   mInputModel.AutoSlPoint = AutoSlPoint;
   mInputModel.IsAutoSetTp = IsAutoSetTp;
   mInputModel.AutoTpPoint = AutoTpPoint;

//移动止损
   mInputModel.Distance=Distance;
   mInputModel.DriftPoint=DriftPoint;
   mInputModel.StopLossPoint=StopLossPoint;
   mInputModel.MoveStopOpen=MoveStopOpen;
   mInputModel.PriceProfitAddPoint=PriceProfitAddPoint;
   mInputModel.PriceStartPoint=PriceStartPoint;
   mInputModel.PositionMovePoint=PositionMovePoint;
   mInputModel.PositionMoveStep=PositionMoveStep;
   mInputModel.MaxCount=MaxCount;

   mInputModel.SetOtherInfo();
   PrintFormat("SuperEa 点值换算初始化：symbol=%s point=%.5f profitPerPoint=%.6f rate=%.6f MoveStopOpen=%s PriceStartPoint=%d PositionMovePoint=%d PriceProfitAddPoint=%d PositionMoveStep=%d AutoSlPoint=%I64d AutoTpPoint=%I64d",
               symbol,
               SymbolInfoDouble(symbol, SYMBOL_POINT),
               CalculateProfitPerPoint(symbol),
               mInputModel.Rate,
               MoveStopOpen ? "true" : "false",
               PriceStartPoint,
               PositionMovePoint,
               PriceProfitAddPoint,
               PositionMoveStep,
               AutoSlPoint,
               AutoTpPoint);


   mIndicatorInput.rsiPeriod = IndicatorRsiPeriod;
   mIndicatorInput.rsiAppliedPrice = IndicatorRsiAppliedPrice;
   mIndicatorInput.MacdFast = IndicatorMacdFast;
   mIndicatorInput.MacdSlow = IndicatorMacdSlow;
   mIndicatorInput.MacdSignal = IndicatorMacdSignal;
   mIndicatorInput.macdApplyPrice = IndicatorMacdAppliedPrice;
   mIndicatorInput.ShortMaArrage = IndicatorShortMaArrange;
   mIndicatorInput.MiddleMaArrage = IndicatorMiddleMaArrange;
   mIndicatorInput.LongMaArrage = IndicatorLongMaArrange;
   mIndicatorInput.maArrageShift = IndicatorMaArrangeShift;
   mIndicatorInput.maArrageMethod = IndicatorMaArrangeMethod;
   mIndicatorInput.maArrageApplyPrice = IndicatorMaArrangeAppliedPrice;
   mIndicatorInput.ShortMaCross = IndicatorShortMaCross;
   mIndicatorInput.LongMaCross = IndicatorLongMaCross;
   mIndicatorInput.maCrossShift = IndicatorMaCrossShift;
   mIndicatorInput.maCrossMethod = IndicatorMaCrossMethod;
   mIndicatorInput.maCrossApply = IndicatorMaCrossAppliedPrice;



   mOrderHelper.SetInputModel(mInputModel);
   mApiHelper.setIndicatorInput(mIndicatorInput);
   mNotify.setHookUrl(hookUrl);
   mNotify.setWxPushUrl(WxPushUrl);
   mEvent.SetInputModel(mInputModel);
   mApiHelper.setInputModel(mInputModel);
   InteractionHelper::SetSymbol(Symbol());
   mStrategy.SetInputModel(mInputModel);
   mStrategy.SetNotify(mNotify);

   mStopMoveLoss.SetInput(mInputModel);
}
bool isStartTimer=false;

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 非阻塞轮询 WebSocket 通道：收到网站请求时交给命令分发逻辑处理，并把响应按原请求编号回帧。
/// @note 消息格式为「请求编号 + 换行 + 原请求文本」，与网站的会话中枢约定一致；未启用或暂无消息时立即返回。
void ListenWs() {
   string message;
   if(!mWsServer.PollMessage(message))
      return;

   int separator = StringFind(message, "\n");
   string requestId = separator >= 0 ? StringSubstr(message, 0, separator) : "";
   string request = separator >= 0 ? StringSubstr(message, separator + 1) : message;
   Print("WsServer 接收到的信息:"+request);
   string response = mApiHelper.Execute(request);
   mWsServer.SendMessage(requestId + "\n" + response);
}

/// @brief 非阻塞轮询 DLL 面板命令队列：画线下单等面板命令经此交给同一分发逻辑处理，并把响应按原序号回填给面板。
/// @note 消息格式为「序号 + 换行 + 命令文本」，与 DLL 的 InteractionHelper 面板队列约定一致；队列为空时立即返回。
void ListenPanel() {
   string framed;
   while(InteractionHelper::TryTakePanelRequest(framed)) {
      int separator = StringFind(framed, "\n");
      string requestId = separator >= 0 ? StringSubstr(framed, 0, separator) : "";
      string request = separator >= 0 ? StringSubstr(framed, separator + 1) : framed;
      Print("面板命令:" + request);
      string response = mApiHelper.Execute(request);
      InteractionHelper::CompletePanelRequest(requestId + "\n" + response);
   }
}

/// @brief 执行每日盈亏风控检查（每日最大亏损与当日最大盈利），并在触发熔断或全平事件时转发外部通知。
/// @return 当日已触发每日风控熔断时返回 true，否则返回 false。
/// @note 可能产生撤单、平仓及外部通知副作用；未启用时直接返回 false。
bool EnforceDailyMaxLoss() {
   string noticeMessage = "";
   bool breached = mDailyLossGuard.Enforce(noticeMessage);
   if(noticeMessage != "")
      mNotify.Info(noticeMessage);
   return breached;
}

/// @brief 执行单笔最大止损金额检查，并在触发单笔强平或平仓失败时转发外部通知。
/// @return 检测到至少 1 笔持仓单笔亏损达到或超过上限时返回 true，否则返回 false。
/// @note 可能产生单笔平仓与外部通知副作用；未启用时直接返回 false。
bool EnforceSingleMaxLoss() {
   string noticeMessage = "";
   bool breached = mSingleLossGuard.Enforce(noticeMessage);
   if(noticeMessage != "")
      mNotify.Info(noticeMessage);
   return breached;
}

/// @brief 定时器事件处理器，每 250 毫秒先检查是否已被新实例接管，再执行每日盈亏、单笔最大止损兜底监控以及跟单服务端非阻塞轮询。
/// @note 即使当前图表品种暂无新报价，也能及时监测其他品种浮亏/浮盈、响应跟单面板按钮并处理从端通信。
void OnTimer() {
   if(StopIfSupersededSuperEa())
      return;
   bool dailyBreached = EnforceDailyMaxLoss();
   if(!dailyBreached)
      EnforceSingleMaxLoss();
   mFollowServer.Poll();
}


/// @brief 处理一次报价事件中的 UI、API、跟单轮询、事件队列、报价和订单监听工作。
/// @note API 与跟单通信均为非阻塞操作；事件队列、跟单按钮和订单监听可能产生交易副作用。
void Listen() {
   int error= GetLastError();


   string Jdata = InteractionHelper::GetData();
   mUi.ClickEvent();
   ListenWs();
   ListenPanel();
   mFollowServer.Poll();
   mEvent.ExecuteEventQueue();
   double ask = SymbolInfoDouble(Symbol(), SYMBOL_ASK);
   double bid = SymbolInfoDouble(Symbol(), SYMBOL_BID);
   double profit = AccountInfoDouble(ACCOUNT_PROFIT);
   double balance = AccountInfoDouble(ACCOUNT_BALANCE);

   InteractionHelper::SetAskBidPrice(ask, bid, balance, profit);


   if(isListenOrder) {
      mOrderHelper.CheckOrders(Jdata);
      isListenOrder = false;
   }

   mOrderHelper.NotifyOrdersInfo();
   mOrderHelper.NotifyStopLoss();
   mOrderHelper.ExecuteOrderRiskListen();
   mOrderHelper.ListenOrder();

   mOrderHelper.ListenPendOrderFrom();
}


/// @brief EA 卸载事件处理器，停止跟单服务端、WebSocket 服务、轮询定时器并释放全部均线指标句柄。
/// @param reason 终端提供的卸载原因代码。
void OnDeinit(const int reason) {
   Init();
   mFollowServer.Stop();
   mWsServer.Close();
   EventKillTimer();
   mApiHelper.ReleaseMaHandles();
}
/// @brief EA 报价事件处理器：先检查是否已被新实例接管，再执行每日盈亏与单笔止损风控，并按需执行策略、交互监听、移动止损及复核。
/// @note 当日触发每日风控熔断后，跳过策略开仓与移动止损，但保留只读接口响应，并在末尾复核确保无漏网订单。
void OnTick() {
   if(StopIfSupersededSuperEa())
      return;
   bool dailyLossBreached = EnforceDailyMaxLoss();
   if(!dailyLossBreached)
      EnforceSingleMaxLoss();

   string Jdata = InteractionHelper::GetData();
   if(!dailyLossBreached)
      mStrategy.Execute(Jdata);
   isStartTimer=true;
   Listen();
   if(!dailyLossBreached)
      mStopMoveLoss.Execute();
   ListenWs();
   ListenPanel();

   if(mSingleLossGuard.IsEnabled() && !mDailyLossGuard.IsBreachedOnDay(TimeCurrent()))
      EnforceSingleMaxLoss();
   if(mDailyLossGuard.IsEnabled())
      EnforceDailyMaxLoss();
}


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+


//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
void OnTrade() {
}

//+------------------------------------------------------------------+
//|                                                                  |
//+------------------------------------------------------------------+
/// @brief 交易事务事件处理器：转发订单监听与单向跟单广播，并在新增成交、挂单或持仓变更时立即复核每日盈亏与单笔止损风控。
/// @param trans 终端回调的交易事务信息。
/// @param request 关联的交易请求结构。
/// @param result 关联的交易结果结构。
/// @note 跟单广播采用非阻塞 ZeroMQ 发送；触发每日盈亏熔断后立即全平撤单，未触发每日熔断时同步复核单笔最大止损上限。
void  OnTradeTransaction(
   const MqlTradeTransaction&    trans,        // 交易结构
   const MqlTradeRequest&        request,      // 请求结构
   const MqlTradeResult&         result        // 结果结构
) {

   mOrderHelper.ListenOrders(trans);
   isListenOrder = true;
   mFollowServer.OnTradeTransaction(trans, request, result);

   bool dailyBreached = false;
   if(mDailyLossGuard.IsEnabled() &&
      (trans.type == TRADE_TRANSACTION_DEAL_ADD || trans.type == TRADE_TRANSACTION_ORDER_ADD)) {
      dailyBreached = EnforceDailyMaxLoss();
   }
   if(!dailyBreached &&
      mSingleLossGuard.IsEnabled() &&
      !mDailyLossGuard.IsBreachedOnDay(TimeCurrent()) &&
      (trans.type == TRADE_TRANSACTION_DEAL_ADD || trans.type == TRADE_TRANSACTION_POSITION)) {
      EnforceSingleMaxLoss();
   }
}





//+------------------------------------------------------------------+
