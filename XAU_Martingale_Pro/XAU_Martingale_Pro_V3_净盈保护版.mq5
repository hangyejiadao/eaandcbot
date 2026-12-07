//+------------------------------------------------------------------+
//| XAU_Martingale_Pro_V3_商业版.mq5                                  |
//| Commercial-grade MT5 grid/martingale framework                    |
//| Initial entry is ALWAYS market execution - no pending orders.      |
//+------------------------------------------------------------------+
#property strict
#property version   "3.03"
#property description "XAU Martingale Pro V3：原版最后一单动态TP + 整组净盈利底线保护；其他交易逻辑不变"

#include <Trade/Trade.mqh>

CTrade trade;

//====================================================================
// 用户参数
//====================================================================

enum ENUM_INITIAL_SIGNAL
  {
   SIGNAL_PREVIOUS_CANDLE = 0, // 上一根K线：阳线做多，阴线做空
   SIGNAL_EMA_TREND       = 1, // EMA趋势：快线上方做多，下方做空
   SIGNAL_BUY_ONLY        = 2, // 只做多
   SIGNAL_SELL_ONLY       = 3  // 只做空
  };

input group "01  基础交易参数"
input double              InpInitialLot              = 0.01;       // 初始手数
input ENUM_INITIAL_SIGNAL InpInitialSignal           = SIGNAL_PREVIOUS_CANDLE; // 首单开仓逻辑
input ulong               InpMagicNumber             = 26090401;   // EA魔术号
input int                 InpMaxSlippagePoints       = 30;         // 最大允许滑点（MT5点）
input double              InpPointFactor             = 1.0;        // 参数点数换算系数
input int                 InpMinSecondsBetweenCycles = 5;          // 两轮交易最短间隔（秒）

input group "02  原版保留参数"
input int                 InpInitialDistance         = 105;        // 初始距离（直接开仓模式暂不用于挂单）
input int                 InpInitialTP               = 70;         // 首单止盈点数

input group "03  马丁补仓参数"
input int                 InpMartingaleDistance      = 180;        // 马丁补仓距离
input double              InpMultiplier              = 1.67;       // 马丁手数倍数
input int                 InpMaxMartingales          = 30;         // 最大马丁层数
input bool                InpManageMartingaleOffTime = true;       // 暂停时段仍允许管理/补仓

input group "04  动态止盈参数"
input bool                InpUseDynamicTP            = true;       // 启用动态篮子止盈
input int                 InpMartingaleTPStart       = 80;         // 第1层马丁后的止盈点数
input int                 InpMartingaleTPIncrement   = 25;         // 每增加1层马丁，止盈增加点数
input int                 InpMaxTPPoints             = 600;        // 动态止盈最大点数
input bool                InpSyncBrokerTP            = true;       // 同步篮子TP到服务器
input bool                InpUseBasketProfitFloor    = true;       // 启用整组净盈利底线保护
input double              InpMinBasketNetProfit      = 0.50;       // 每轮至少保留的净利润（账户货币）
input double              InpMinNetProfitPerLot      = 5.00;       // 每1.00总手数最低净利润（账户货币）
input double              InpCloseCostFactor         = 1.00;       // 预计平仓费用=已发生开仓费用绝对值×此系数

input group "05  智能盈利退出"
input bool                InpUseSmartProfit          = true;       // 启用智能盈利退出
input double              InpSmartMinTotalLots       = 4.0;        // 启动智能止盈的最小总手数
input double              InpSmartMinProfitMoney     = 700.0;      // 最低净浮盈金额（账户货币）
input bool                InpIncludeOpenCommission   = true;       // 智能止盈计入本轮手续费/费用

input group "06  ADX过滤"
input bool                InpUseADXFilter            = false;      // 启用ADX过滤
input int                 InpADXPeriod               = 14;         // ADX周期
input double              InpADXMaximum              = 30.0;       // 允许开新轮的ADX最大值

input group "07  EMA首单趋势参数"
input int                 InpFastEMAPeriod           = 20;         // 快速EMA周期
input int                 InpSlowEMAPeriod           = 50;         // 慢速EMA周期

input group "08  交易时间过滤（服务器时间）"
input bool                InpUseTimeFilter           = true;       // 启用交易时间过滤
input int                 InpStartHour               = 23;          // 第一时段开始小时
input int                 InpPauseHour               = 11;         // 第一时段结束/暂停开始
input int                 InpResumeHour              = 14;         // 第二时段开始/恢复交易
input int                 InpEndHour                 = 21;         // 第二时段结束小时

input group "09  点差过滤"
input bool                InpUseSpreadFilter         = false;      // 启用点差过滤
input double              InpMaxSpreadRawPoints      = 80.0;       // 最大点差（MT5原始点）
input bool                InpSpreadFilterMartingale  = false;      // 马丁补仓也受点差限制

input group "10  账户与篮子风控"
input bool                InpUseDrawdownProtection   = false;      // 启用账户回撤保护
input double              InpMaxDrawdownPercent      = 25.0;       // 最大账户回撤百分比
input bool                InpUseMaxBasketLoss        = false;      // 启用单轮最大浮亏保护
input double              InpMaxBasketLossMoney      = 1000.0;     // 单轮最大亏损金额（账户货币）
input bool                InpUseMaxTotalLots         = false;      // 启用最大总手数限制
input double              InpMaxTotalLots            = 20.0;       // 单轮最大总手数

input group "11  日内风控"
input bool                InpUseDailyProfitStop      = false;      // 达到日盈利后停止当天新开仓
input double              InpDailyProfitTarget       = 1000.0;     // 日盈利目标（账户货币）
input bool                InpUseDailyLossStop        = false;      // 达到日亏损后停止当天新开仓
input double              InpDailyLossLimit          = 1000.0;     // 日亏损上限（正数填写）

input group "12  图表显示"
input bool                InpShowDashboard           = true;       // 显示EA状态面板
input bool                InpPanelAutoDPI             = true;       // 面板自动适配Windows DPI缩放
input double              InpPanelScale              = 1.00;       // 面板手动缩放系数（自动DPI基础上再乘）
input int                 InpPanelX                  = 24;         // 面板左边距
input int                 InpPanelY                  = 28;         // 面板上边距
input string              InpEAName                  = "XAU Martingale Pro V3"; // EA显示名称

//====================================================================
// 运行状态
//====================================================================

/// @brief 试用期总天数常量（单位：天），在源码中固定，防止通过输入参数篡改。
const int      TRIAL_PERIOD_DAYS     = 50;
/// @brief 每日秒数常量（单位：秒）。
const long     TRIAL_SECONDS_PER_DAY = 86400;
/// @brief 实盘/模拟盘试用期定时检查间隔（单位：秒）。
const int      TRIAL_TIMER_SECONDS   = 60;
/// @brief 试用期起始时间，固定为编译时刻（单位：秒级时间戳）。
const datetime TRIAL_START_TIME      = __DATETIME__;
/// @brief 试用期截止时间，由编译时刻顺延 50 天得到（单位：秒级时间戳）。
const datetime TRIAL_EXPIRE_TIME     = __DATETIME__ + (datetime)((long)TRIAL_PERIOD_DAYS * TRIAL_SECONDS_PER_DAY);

int      g_adxHandle       = INVALID_HANDLE;
int      g_fastEmaHandle   = INVALID_HANDLE;
int      g_slowEmaHandle   = INVALID_HANDLE;
bool     g_drawdownLocked  = false;
bool     g_dailyLocked     = false;
int      g_dailyLockKey    = -1;
datetime g_lastCycleClose  = 0;
datetime g_lastPanelUpdate = 0;
/// @brief 试用期到期停用标记（由 OnInit 重置、HandleTrialExpired 置为 true，防止卸载前重复弹窗与交易）。
bool     g_trialExpired     = true;
/// @brief 试用期检查定时器启用标记（由 OnInit 置位、OnDeinit 释放并清零）。
bool     g_trialTimerActive = true;

struct BasketInfo
  {
   int                positionCount;
   int                entryCount;
   int                martingaleLevel;
   ENUM_POSITION_TYPE type;
   bool               mixed;
   double             lots;
   double             weightedPrice;
   double             floatingProfit;
   double             lastEntryPrice;
   long               firstTimeMsc;
   long               lastTimeMsc;
  };

//====================================================================
// 基础函数
//====================================================================

double StrategyPoint()
  {
   return _Point * MathMax(InpPointFactor, 0.0000001);
  }

double NormalizePrice(const double price)
  {
   return NormalizeDouble(price, (int)SymbolInfoInteger(_Symbol, SYMBOL_DIGITS));
  }

double NormalizeVolume(double lots)
  {
   double vmin  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   double vmax  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX);
   double vstep = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);

   if(vstep <= 0.0)
      return lots;

   lots = MathMax(vmin, MathMin(vmax, lots));
   lots = MathRound(lots / vstep) * vstep;

   int digits = 0;
   double s = vstep;
   while(digits < 8 && MathAbs(s - MathRound(s)) > 1e-10)
     {
      s *= 10.0;
      digits++;
     }

   return NormalizeDouble(lots, digits);
  }

bool IsOurPosition(const ulong ticket)
  {
   if(ticket == 0 || !PositionSelectByTicket(ticket))
      return false;

   if(PositionGetString(POSITION_SYMBOL) != _Symbol)
      return false;

   if((ulong)PositionGetInteger(POSITION_MAGIC) != InpMagicNumber)
      return false;

   return true;
  }

bool IsHedgingAccount()
  {
   long mode = AccountInfoInteger(ACCOUNT_MARGIN_MODE);
   return(mode == ACCOUNT_MARGIN_MODE_RETAIL_HEDGING);
  }

int CurrentDateKey()
  {
   MqlDateTime dt;
   TimeToStruct(TimeCurrent(), dt);
   return dt.year * 10000 + dt.mon * 100 + dt.day;
  }

double CurrentSpreadRawPoints()
  {
   MqlTick tick;
   if(!SymbolInfoTick(_Symbol, tick) || _Point <= 0.0)
      return 0.0;

   return (tick.ask - tick.bid) / _Point;
  }

bool SpreadAllowsTrading()
  {
   if(!InpUseSpreadFilter)
      return true;

   return CurrentSpreadRawPoints() <= InpMaxSpreadRawPoints;
  }

datetime TradingFilterClock()
  {
   // 只用于交易时间过滤：
   // 优先采用当前交易品种最新报价的服务器时间，
   // 与MT5“市场报价”窗口显示的品种时间保持同一基准。
   MqlTick tick;
   if(SymbolInfoTick(_Symbol, tick) && tick.time > 0)
      return (datetime)tick.time;

   // 无最新tick时退回交易服务器时间
   datetime ts = TimeTradeServer();
   if(ts > 0)
      return ts;

   return TimeCurrent();
  }

bool HourInTradingSession(const int hourNow,
                          const int startHour,
                          const int endHour)
  {
   // 普通时段，例如 14 -> 21
   if(startHour < endHour)
      return (hourNow >= startHour && hourNow < endHour);

   // 跨午夜时段，例如 23 -> 次日11
   if(startHour > endHour)
      return (hourNow >= startHour || hourNow < endHour);

   // 起止小时相同，按全天开放处理
   return true;
  }

bool TimeAllowsNewCycle()
  {
   if(!InpUseTimeFilter)
      return true;

   MqlDateTime dt;
   TimeToStruct(TradingFilterClock(), dt);
   int h = dt.hour;

   bool session1 = HourInTradingSession(h, InpStartHour,  InpPauseHour);
   bool session2 = HourInTradingSession(h, InpResumeHour, InpEndHour);

   return(session1 || session2);
  }

double CurrentAccountDrawdown()
  {
   double bal = AccountInfoDouble(ACCOUNT_BALANCE);
   double eq  = AccountInfoDouble(ACCOUNT_EQUITY);

   if(bal <= 0.0)
      return 0.0;

   return MathMax(0.0, (bal - eq) / bal * 100.0);
  }

//====================================================================
// 试用期控制（编译时间起算 50 天，到期强制立即停用并自动卸载）
//====================================================================

/// @brief 获取试用期校验基准时间，综合经纪商服务器时间与本地时间防止回拨本机时钟绕过。
/// @return 校验用当前时间戳（单位：秒级时间戳）；若所有时钟均不可用则返回 0。
/// @note 实盘/模拟盘取 TimeCurrent、TimeTradeServer 与 TimeLocal 中的最大值；
///       策略测试器中三者均为模拟行情时间，历史日期回测不受本地时间干扰。
datetime TrialCheckClock()
  {
   datetime now = TimeCurrent();

   datetime serverNow = TimeTradeServer();
   if(serverNow > now)
      now = serverNow;

   datetime localNow = TimeLocal();
   if(localNow > now)
      now = localNow;

   return now;
  }

/// @brief 判断当前是否已超过 50 天试用期截止时间。
/// @return 基准时钟无效或已达到/超过 TRIAL_EXPIRE_TIME 时返回 true，否则返回 false。
bool IsTrialExpired()
  {
   datetime now = TrialCheckClock();
   if(now <= 0)
      return true;

   return (now >= TRIAL_EXPIRE_TIME);
  }

/// @brief 计算当前距离试用期截止的剩余天数（向上取整）。
/// @return 剩余试用天数（单位：天）；已到期或时钟无效时返回 0。
int TrialRemainingDays()
  {
   datetime now = TrialCheckClock();
   if(now <= 0 || now >= TRIAL_EXPIRE_TIME)
      return 0;

   long remainSec = (long)(TRIAL_EXPIRE_TIME - now);
   return (int)((remainSec + TRIAL_SECONDS_PER_DAY - 1) / TRIAL_SECONDS_PER_DAY);
  }

/// @brief 格式化试用期截止日期文本，供面板和日志展示。
/// @return 形如 YYYY.MM.DD 的截止日期字符串。
string TrialExpireDateText()
  {
   return TimeToString(TRIAL_EXPIRE_TIME, TIME_DATE);
  }

/// @brief 生成试用期剩余时间状态文本，供面板展示。
/// @return 已到期返回“已到期”，未到期返回“剩余天数 + 天”。
string TrialRemainingText()
  {
   if(g_trialExpired || IsTrialExpired())
      return "已到期";

   return IntegerToString(TrialRemainingDays()) + " 天";
  }

/// @brief 根据试用期剩余天数返回面板高亮颜色。
/// @return 已到期返回红色，剩余不足等于 7 天返回琥珀色，其余返回绿色。
color TrialRemainingColor()
  {
   if(g_trialExpired || IsTrialExpired())
      return C'239,68,68';

   if(TrialRemainingDays() <= 7)
      return C'245,158,11';

   return C'34,197,94';
  }

/// @brief 统计当前品种与魔术号下未平仓持仓数量。
/// @return 属于本 EA 的当前持仓笔数（单位：笔）。
int CountOurOpenPositions()
  {
   int count = 0;

   for(int i = PositionsTotal() - 1; i >= 0; --i)
     {
      ulong ticket = PositionGetTicket(i);
      if(IsOurPosition(ticket))
         count++;
     }

   return count;
  }

/// @brief 执行试用期到期强制停用流程：记录日志、弹出提示并在需要时自动卸载 EA。
/// @param removeExpert 为 true 时调用 ExpertRemove 自动卸载 EA；在 OnInit 阶段传 false 由 INIT_FAILED 退载。
/// @note 本方法会置位 g_trialExpired，确保卸载生效前不会继续开仓、补仓、改止盈或重复弹窗。
void HandleTrialExpired(const bool removeExpert)
  {
   g_trialExpired = true;

   int openCount = CountOurOpenPositions();
   string msg = InpEAName + " " + IntegerToString(TRIAL_PERIOD_DAYS) +
                "天试用期已到期（截止：" +
                TimeToString(TRIAL_EXPIRE_TIME, TIME_DATE | TIME_MINUTES) +
                "），EA已强制停止交易与管理并自动卸载。";

   if(openCount > 0)
      msg += " 当前品种尚有 " + IntegerToString(openCount) + " 笔未平持仓，请立即人工接管处理。";

   Print("试用期到期强制停用 | symbol=", _Symbol,
         " | magic=", (long)InpMagicNumber,
         " | start=", TimeToString(TRIAL_START_TIME, TIME_DATE | TIME_MINUTES),
         " | expire=", TimeToString(TRIAL_EXPIRE_TIME, TIME_DATE | TIME_MINUTES),
         " | clock=", TimeToString(TrialCheckClock(), TIME_DATE | TIME_MINUTES),
         " | open_positions=", openCount);
   Alert(msg);

   if(removeExpert)
      ExpertRemove();
  }

//====================================================================
// 历史/篮子信息
//====================================================================

int CountEntryDealsSince(const long fromMsc, const ENUM_POSITION_TYPE basketType, double &latestPrice, long &latestMsc)
  {
   latestPrice = 0.0;
   latestMsc   = 0;

   datetime fromTime = (datetime)MathMax(0, (long)(fromMsc / 1000) - 120);
   if(!HistorySelect(fromTime, TimeCurrent()))
      return 0;

   int count = 0;

   for(int i = 0; i < HistoryDealsTotal(); ++i)
     {
      ulong ticket = HistoryDealGetTicket(i);
      if(ticket == 0)
         continue;

      if(HistoryDealGetString(ticket, DEAL_SYMBOL) != _Symbol)
         continue;

      if((ulong)HistoryDealGetInteger(ticket, DEAL_MAGIC) != InpMagicNumber)
         continue;

      ENUM_DEAL_ENTRY entry = (ENUM_DEAL_ENTRY)HistoryDealGetInteger(ticket, DEAL_ENTRY);
      if(entry != DEAL_ENTRY_IN && entry != DEAL_ENTRY_INOUT)
         continue;

      ENUM_DEAL_TYPE dt = (ENUM_DEAL_TYPE)HistoryDealGetInteger(ticket, DEAL_TYPE);

      bool directionMatch =
         (basketType == POSITION_TYPE_BUY  && dt == DEAL_TYPE_BUY) ||
         (basketType == POSITION_TYPE_SELL && dt == DEAL_TYPE_SELL);

      if(!directionMatch)
         continue;

      long dealMsc = (long)HistoryDealGetInteger(ticket, DEAL_TIME_MSC);
      if(dealMsc + 1000 < fromMsc)
         continue;

      count++;

      if(dealMsc >= latestMsc)
        {
         latestMsc   = dealMsc;
         latestPrice = HistoryDealGetDouble(ticket, DEAL_PRICE);
        }
     }

   return count;
  }

BasketInfo GetBasket()
  {
   BasketInfo b;
   b.positionCount = 0;
   b.entryCount = 0;
   b.martingaleLevel = 0;
   b.type = POSITION_TYPE_BUY;
   b.mixed = false;
   b.lots = 0.0;
   b.weightedPrice = 0.0;
   b.floatingProfit = 0.0;
   b.lastEntryPrice = 0.0;
   b.firstTimeMsc = 0;
   b.lastTimeMsc = 0;

   bool first = true;
   double weightedSum = 0.0;

   for(int i = PositionsTotal() - 1; i >= 0; --i)
     {
      ulong ticket = PositionGetTicket(i);
      if(!IsOurPosition(ticket))
         continue;

      ENUM_POSITION_TYPE type = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      double volume = PositionGetDouble(POSITION_VOLUME);
      double open   = PositionGetDouble(POSITION_PRICE_OPEN);
      double profit = PositionGetDouble(POSITION_PROFIT) + PositionGetDouble(POSITION_SWAP);
      long tmsc     = (long)PositionGetInteger(POSITION_TIME_MSC);

      if(first)
        {
         b.type = type;
         first = false;
        }
      else if(type != b.type)
         b.mixed = true;

      b.positionCount++;
      b.lots += volume;
      weightedSum += open * volume;
      b.floatingProfit += profit;

      if(b.firstTimeMsc == 0 || tmsc < b.firstTimeMsc)
         b.firstTimeMsc = tmsc;

      if(tmsc >= b.lastTimeMsc)
        {
         b.lastTimeMsc = tmsc;
         b.lastEntryPrice = open;
        }
     }

   if(b.lots > 0.0)
      b.weightedPrice = weightedSum / b.lots;

   if(b.positionCount > 0 && !b.mixed)
     {
      double latestDealPrice = 0.0;
      long latestDealMsc = 0;
      int entries = CountEntryDealsSince(b.firstTimeMsc, b.type, latestDealPrice, latestDealMsc);

      if(entries > 0)
        {
         b.entryCount = entries;
         b.martingaleLevel = MathMax(0, entries - 1);

         if(latestDealPrice > 0.0)
           {
            b.lastEntryPrice = latestDealPrice;
            b.lastTimeMsc = latestDealMsc;
           }
        }
      else
        {
         b.entryCount = b.positionCount;
         b.martingaleLevel = MathMax(0, b.positionCount - 1);
        }
     }

   return b;
  }

double BasketActualOpenCosts(const BasketInfo &b)
  {
   if(b.positionCount <= 0 || b.firstTimeMsc <= 0)
      return 0.0;

   datetime fromTime = (datetime)MathMax(0, (long)(b.firstTimeMsc / 1000) - 120);

   if(!HistorySelect(fromTime, TimeCurrent()))
      return 0.0;

   double costs = 0.0;

   for(int i = 0; i < HistoryDealsTotal(); ++i)
     {
      ulong ticket = HistoryDealGetTicket(i);
      if(ticket == 0)
         continue;

      if(HistoryDealGetString(ticket, DEAL_SYMBOL) != _Symbol)
         continue;

      if((ulong)HistoryDealGetInteger(ticket, DEAL_MAGIC) != InpMagicNumber)
         continue;

      long dealMsc = (long)HistoryDealGetInteger(ticket, DEAL_TIME_MSC);
      if(dealMsc + 1000 < b.firstTimeMsc)
         continue;

      ENUM_DEAL_ENTRY entry = (ENUM_DEAL_ENTRY)HistoryDealGetInteger(ticket, DEAL_ENTRY);
      if(entry != DEAL_ENTRY_IN && entry != DEAL_ENTRY_INOUT)
         continue;

      costs += HistoryDealGetDouble(ticket, DEAL_COMMISSION);
      costs += HistoryDealGetDouble(ticket, DEAL_FEE);
     }

   return costs; // 通常为负数
  }

double BasketOpenCosts(const BasketInfo &b)
  {
   if(!InpIncludeOpenCommission || b.positionCount <= 0 || b.firstTimeMsc <= 0)
      return 0.0;

   datetime fromTime = (datetime)MathMax(0, (long)(b.firstTimeMsc / 1000) - 120);

   if(!HistorySelect(fromTime, TimeCurrent()))
      return 0.0;

   double costs = 0.0;

   for(int i = 0; i < HistoryDealsTotal(); ++i)
     {
      ulong ticket = HistoryDealGetTicket(i);
      if(ticket == 0)
         continue;

      if(HistoryDealGetString(ticket, DEAL_SYMBOL) != _Symbol)
         continue;

      if((ulong)HistoryDealGetInteger(ticket, DEAL_MAGIC) != InpMagicNumber)
         continue;

      long dealMsc = (long)HistoryDealGetInteger(ticket, DEAL_TIME_MSC);
      if(dealMsc + 1000 < b.firstTimeMsc)
         continue;

      ENUM_DEAL_ENTRY entry = (ENUM_DEAL_ENTRY)HistoryDealGetInteger(ticket, DEAL_ENTRY);
      if(entry != DEAL_ENTRY_IN && entry != DEAL_ENTRY_INOUT)
         continue;

      costs += HistoryDealGetDouble(ticket, DEAL_COMMISSION);
      costs += HistoryDealGetDouble(ticket, DEAL_FEE);
     }

   return costs; // normally negative
  }

double DailyNetResult()
  {
   MqlDateTime dt;
   TimeToStruct(TimeCurrent(), dt);
   dt.hour = 0;
   dt.min = 0;
   dt.sec = 0;

   datetime dayStart = StructToTime(dt);

   if(!HistorySelect(dayStart, TimeCurrent()))
      return 0.0;

   double result = 0.0;

   for(int i = 0; i < HistoryDealsTotal(); ++i)
     {
      ulong ticket = HistoryDealGetTicket(i);
      if(ticket == 0)
         continue;

      if(HistoryDealGetString(ticket, DEAL_SYMBOL) != _Symbol)
         continue;

      if((ulong)HistoryDealGetInteger(ticket, DEAL_MAGIC) != InpMagicNumber)
         continue;

      result += HistoryDealGetDouble(ticket, DEAL_PROFIT);
      result += HistoryDealGetDouble(ticket, DEAL_SWAP);
      result += HistoryDealGetDouble(ticket, DEAL_COMMISSION);
      result += HistoryDealGetDouble(ticket, DEAL_FEE);
     }

   return result;
  }

//====================================================================
// 指标过滤与首单方向
//====================================================================

bool ADXAllowsNewCycle()
  {
   if(!InpUseADXFilter)
      return true;

   if(g_adxHandle == INVALID_HANDLE)
      return false;

   double buf[1];
   if(CopyBuffer(g_adxHandle, 0, 1, 1, buf) != 1)
      return false;

   return buf[0] <= InpADXMaximum;
  }

ENUM_POSITION_TYPE DetermineInitialDirection()
  {
   if(InpInitialSignal == SIGNAL_BUY_ONLY)
      return POSITION_TYPE_BUY;

   if(InpInitialSignal == SIGNAL_SELL_ONLY)
      return POSITION_TYPE_SELL;

   if(InpInitialSignal == SIGNAL_EMA_TREND)
     {
      if(g_fastEmaHandle != INVALID_HANDLE && g_slowEmaHandle != INVALID_HANDLE)
        {
         double fast[1], slow[1];

         if(CopyBuffer(g_fastEmaHandle, 0, 1, 1, fast) == 1 &&
            CopyBuffer(g_slowEmaHandle, 0, 1, 1, slow) == 1)
           {
            if(fast[0] < slow[0])
               return POSITION_TYPE_SELL;

            return POSITION_TYPE_BUY;
           }
        }
     }

   // 默认：上一根已经收盘的K线决定方向
   double o1 = iOpen(_Symbol, PERIOD_CURRENT, 1);
   double c1 = iClose(_Symbol, PERIOD_CURRENT, 1);

   if(o1 > 0.0 && c1 > 0.0)
     {
      if(c1 > o1)
         return POSITION_TYPE_BUY;

      if(c1 < o1)
         return POSITION_TYPE_SELL;
     }

   // 十字星时使用最近两根收盘价
   double c2 = iClose(_Symbol, PERIOD_CURRENT, 2);
   if(c1 > 0.0 && c2 > 0.0 && c1 < c2)
      return POSITION_TYPE_SELL;

   return POSITION_TYPE_BUY;
  }

//====================================================================
// 交易执行
//====================================================================

bool OpenMarket(const ENUM_POSITION_TYPE type, double lots, const string comment)
  {
   lots = NormalizeVolume(lots);

   if(lots <= 0.0)
      return false;

   trade.SetExpertMagicNumber(InpMagicNumber);
   trade.SetDeviationInPoints(InpMaxSlippagePoints);
   trade.SetTypeFillingBySymbol(_Symbol);

   bool ok = false;

   if(type == POSITION_TYPE_BUY)
      ok = trade.Buy(lots, _Symbol, 0.0, 0.0, 0.0, comment);
   else
      ok = trade.Sell(lots, _Symbol, 0.0, 0.0, 0.0, comment);

   if(!ok)
     {
      Print("开仓失败: ", comment,
            " | ret=", trade.ResultRetcode(),
            " | ", trade.ResultRetcodeDescription());
      return false;
     }

   Print("开仓成功: ", comment,
         " | lots=", DoubleToString(lots, 2),
         " | price=", DoubleToString(trade.ResultPrice(), _Digits));

   return true;
  }

bool CloseAllPositions(const string reason)
  {
   bool ok = true;

   Print("准备平掉整组持仓，原因: ", reason);

   for(int pass = 0; pass < 4; ++pass)
     {
      bool found = false;

      for(int i = PositionsTotal() - 1; i >= 0; --i)
        {
         ulong ticket = PositionGetTicket(i);
         if(!IsOurPosition(ticket))
            continue;

         found = true;

         if(!trade.PositionClose(ticket, InpMaxSlippagePoints))
           {
            ok = false;
            Print("平仓失败 #", ticket,
                  " | ret=", trade.ResultRetcode(),
                  " | ", trade.ResultRetcodeDescription());
           }
        }

      if(!found)
         break;
     }

   if(ok)
      g_lastCycleClose = TimeCurrent();

   return ok;
  }

//====================================================================
// 止盈逻辑：原版最后一单动态TP + 整组净盈利底线
//====================================================================

double BasketTPPoints(const BasketInfo &b)
  {
   if(b.martingaleLevel <= 0)
      return (double)InpInitialTP;

   double tp = (double)InpMartingaleTPStart;

   if(InpUseDynamicTP)
     {
      // 已确认的原版层数规则：
      // 第1层马丁（总2单）=80+25=105
      // 第2层马丁（总3单）=130
      // 第3层马丁（总4单）=155 ...
      tp += b.martingaleLevel * InpMartingaleTPIncrement;
     }

   return MathMin(tp, (double)InpMaxTPPoints);
  }

// 原版TP：永远以最后一张实际成交订单为锚点
double OriginalLastOrderTargetPrice(const BasketInfo &b)
  {
   double distance = BasketTPPoints(b) * StrategyPoint();

   double anchor = b.lastEntryPrice;
   if(anchor <= 0.0)
      anchor = b.weightedPrice;

   if(b.type == POSITION_TYPE_BUY)
      return NormalizePrice(anchor + distance);

   return NormalizePrice(anchor - distance);
  }

// 计算“整组至少真正盈利”的价格底线。
// 目标毛利润需要覆盖：
// 1. 已发生的开仓佣金/费用
// 2. 预计平仓佣金/费用
// 3. 最低净利润
double BasketProfitFloorTargetPrice(const BasketInfo &b)
  {
   if(b.positionCount <= 0 || b.lots <= 0.0 || b.weightedPrice <= 0.0)
      return b.weightedPrice;

   double openCosts = BasketActualOpenCosts(b); // 通常为负
   double openCostAbs = MathAbs(openCosts);

   // 平仓费用无法从未发生的成交中直接读取，因此按已发生开仓费用估算。
   // 对称收取佣金的账户默认系数=1；若经纪商开仓已一次性收完双边佣金，可设为0。
   double estimatedCloseCosts = openCostAbs * MathMax(0.0, InpCloseCostFactor);

   // 最低净利润采用“固定金额”和“按总手数比例”两者中的较大值。
   double desiredNetProfit = MathMax(MathMax(0.0, InpMinBasketNetProfit),
                                     MathMax(0.0, InpMinNetProfitPerLot) * b.lots);

   double requiredGrossProfit = openCostAbs + estimatedCloseCosts + desiredNetProfit;

   // 计算整个篮子每移动1个“策略点”大约产生多少毛利润。
   double onePointClose = b.weightedPrice;

   if(b.type == POSITION_TYPE_BUY)
      onePointClose += StrategyPoint();
   else
      onePointClose -= StrategyPoint();

   double onePointProfit = 0.0;
   ENUM_ORDER_TYPE orderType =
      (b.type == POSITION_TYPE_BUY ? ORDER_TYPE_BUY : ORDER_TYPE_SELL);

   if(!OrderCalcProfit(orderType,
                       _Symbol,
                       b.lots,
                       b.weightedPrice,
                       onePointClose,
                       onePointProfit))
     {
      // 极端情况下计算失败：至少越过加权均价1个策略点。
      if(b.type == POSITION_TYPE_BUY)
         return NormalizePrice(b.weightedPrice + StrategyPoint());

      return NormalizePrice(b.weightedPrice - StrategyPoint());
     }

   onePointProfit = MathAbs(onePointProfit);

   if(onePointProfit <= 0.0000001)
     {
      if(b.type == POSITION_TYPE_BUY)
         return NormalizePrice(b.weightedPrice + StrategyPoint());

      return NormalizePrice(b.weightedPrice - StrategyPoint());
     }

   double pointsNeeded = MathCeil(requiredGrossProfit / onePointProfit);
   pointsNeeded = MathMax(1.0, pointsNeeded);

   if(b.type == POSITION_TYPE_BUY)
      return NormalizePrice(b.weightedPrice + pointsNeeded * StrategyPoint());

   return NormalizePrice(b.weightedPrice - pointsNeeded * StrategyPoint());
  }

// 最终TP：
// 原版TP如果已经足够盈利 -> 完全沿用原版TP。
// 原版TP如果低于整组盈利底线 -> 只把TP推到“费用+最低利润”位置。
double BasketTargetPrice(const BasketInfo &b)
  {
   double originalTarget = OriginalLastOrderTargetPrice(b);

   if(!InpUseBasketProfitFloor)
      return originalTarget;

   double floorTarget = BasketProfitFloorTargetPrice(b);

   if(b.type == POSITION_TYPE_BUY)
      return NormalizePrice(MathMax(originalTarget, floorTarget));

   return NormalizePrice(MathMin(originalTarget, floorTarget));
  }

bool BasketTargetReached(const BasketInfo &b)
  {
   if(b.positionCount <= 0 || b.mixed)
      return false;

   MqlTick tick;
   if(!SymbolInfoTick(_Symbol, tick))
      return false;

   double target = BasketTargetPrice(b);

   if(b.type == POSITION_TYPE_BUY)
      return tick.bid >= target;

   return tick.ask <= target;
  }

void SyncBasketTP(const BasketInfo &b)
  {
   if(!InpSyncBrokerTP || b.positionCount <= 0 || b.mixed)
      return;

   MqlTick tick;
   if(!SymbolInfoTick(_Symbol, tick))
      return;

   double target = BasketTargetPrice(b);
   int stopsLevel = (int)SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL);
   double minDistance = stopsLevel * _Point;

   if(b.type == POSITION_TYPE_BUY && target <= tick.bid + minDistance)
      return;

   if(b.type == POSITION_TYPE_SELL && target >= tick.ask - minDistance)
      return;

   for(int i = PositionsTotal() - 1; i >= 0; --i)
     {
      ulong ticket = PositionGetTicket(i);
      if(!IsOurPosition(ticket))
         continue;

      ENUM_POSITION_TYPE type = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      if(type != b.type)
         continue;

      double oldTP = PositionGetDouble(POSITION_TP);
      if(MathAbs(oldTP - target) <= _Point * 0.5)
         continue;

      double sl = PositionGetDouble(POSITION_SL);

      if(!trade.PositionModify(ticket, sl, target))
        {
         Print("同步TP失败 #", ticket,
               " | ret=", trade.ResultRetcode(),
               " | ", trade.ResultRetcodeDescription());
        }
     }
  }

//====================================================================
// 马丁逻辑
//====================================================================

double NextMartingaleLot(const BasketInfo &b)
  {
   // 原版手数算法：
   // 每一层都从初始手数重新计算，不使用“上一层四舍五入后的手数”继续递推。
   //
   // 下一层手数 = 初始手数 × (倍数 ^ 下一层马丁层数)
   // 最后只做一次经纪商手数步进归一化。
   //
   // 0.01手、1.67倍示例：
   // MARTI_1  ≈ 0.02
   // MARTI_2  ≈ 0.03
   // MARTI_3  ≈ 0.05
   // MARTI_4  ≈ 0.08
   // MARTI_5  ≈ 0.13
   // MARTI_6  ≈ 0.22
   // MARTI_7  ≈ 0.36
   // MARTI_8  ≈ 0.60
   // MARTI_9  ≈ 1.01
   // MARTI_10 ≈ 1.69
   // MARTI_11 ≈ 2.82
   int nextLevel = b.martingaleLevel + 1;
   double rawLot = InpInitialLot * MathPow(InpMultiplier, nextLevel);

   return NormalizeVolume(rawLot);
  }

void TryMartingale(const BasketInfo &b)
  {
   if(b.positionCount <= 0 || b.mixed)
      return;

   if(b.martingaleLevel >= InpMaxMartingales)
      return;

   if(!InpManageMartingaleOffTime && !TimeAllowsNewCycle())
      return;

   if(InpUseSpreadFilter && InpSpreadFilterMartingale && !SpreadAllowsTrading())
      return;

   if(InpUseMaxTotalLots && b.lots >= InpMaxTotalLots)
      return;

   if(b.lastEntryPrice <= 0.0)
      return;

   MqlTick tick;
   if(!SymbolInfoTick(_Symbol, tick))
      return;

   double step = InpMartingaleDistance * StrategyPoint();
   bool adverse = false;

   if(b.type == POSITION_TYPE_BUY)
      adverse = (tick.bid <= b.lastEntryPrice - step);
   else
      adverse = (tick.ask >= b.lastEntryPrice + step);

   if(!adverse)
      return;

   double nextLot = NextMartingaleLot(b);

   if(InpUseMaxTotalLots)
     {
      double remain = InpMaxTotalLots - b.lots;
      if(remain <= 0.0)
         return;

      nextLot = NormalizeVolume(MathMin(nextLot, remain));
     }

   string comment = "MARTI_" + IntegerToString(b.martingaleLevel + 1);
   OpenMarket(b.type, nextLot, comment);
  }

//====================================================================
// 风控
//====================================================================

void RefreshDailyLock()
  {
   int key = CurrentDateKey();

   if(g_dailyLockKey != key)
     {
      g_dailyLocked = false;
      g_dailyLockKey = key;
     }

   double dayResult = DailyNetResult();

   if(InpUseDailyProfitStop && dayResult >= InpDailyProfitTarget)
      g_dailyLocked = true;

   if(InpUseDailyLossStop && dayResult <= -MathAbs(InpDailyLossLimit))
      g_dailyLocked = true;
  }

bool CheckEmergencyRisk(const BasketInfo &b)
  {
   if(InpUseDrawdownProtection &&
      CurrentAccountDrawdown() >= InpMaxDrawdownPercent)
     {
      CloseAllPositions("账户回撤达到保护值");
      g_drawdownLocked = true;
      return true;
     }

   if(InpUseMaxBasketLoss &&
      b.positionCount > 0 &&
      b.floatingProfit <= -MathAbs(InpMaxBasketLossMoney))
     {
      CloseAllPositions("单轮最大浮亏保护");
      return true;
     }

   return false;
  }

//====================================================================
// 篮子管理
//====================================================================

void ManageBasket(BasketInfo &b)
  {
   if(b.mixed)
     {
      CloseAllPositions("检测到同魔术号多空混合持仓，安全退出");
      return;
     }

   if(CheckEmergencyRisk(b))
      return;

   double openCosts = BasketOpenCosts(b);
   double smartNetProfit = b.floatingProfit + openCosts;

   if(InpUseSmartProfit &&
      b.lots >= InpSmartMinTotalLots &&
      smartNetProfit >= InpSmartMinProfitMoney)
     {
      CloseAllPositions("智能盈利退出");
      return;
     }

   if(BasketTargetReached(b))
     {
      CloseAllPositions("篮子动态止盈");
      return;
     }

   SyncBasketTP(b);
   TryMartingale(b);
  }

//====================================================================
// 新一轮开仓
//====================================================================

/// @brief 检查当前是否满足开启新一轮交易周期的全部前置条件。
/// @return 试用期有效、未触发风控锁定且满足时间、ADX、点差与冷却间隔（单位：秒）时返回 true，否则返回 false。
bool CanStartNewCycle()
  {
   if(g_trialExpired || IsTrialExpired())
      return false;

   if(g_drawdownLocked || g_dailyLocked)
      return false;

   if(!TimeAllowsNewCycle())
      return false;

   if(!ADXAllowsNewCycle())
      return false;

   if(!SpreadAllowsTrading())
      return false;

   if(g_lastCycleClose > 0 &&
      (TimeCurrent() - g_lastCycleClose) < InpMinSecondsBetweenCycles)
      return false;

   return true;
  }

void StartNewCycle()
  {
   ENUM_POSITION_TYPE direction = DetermineInitialDirection();

   if(direction == POSITION_TYPE_BUY)
      OpenMarket(POSITION_TYPE_BUY, InpInitialLot, "INIT_BUY");
   else
      OpenMarket(POSITION_TYPE_SELL, InpInitialLot, "INIT_SELL");
  }

//====================================================================
// 图表面板：高DPI稳定布局版
// 目标：优先保证“不重叠、不乱位”，适配240 DPI / 250% Windows缩放。
// 仅修改显示，不触碰任何交易逻辑。
//====================================================================

string DirectionText(const BasketInfo &b)
  {
   if(b.positionCount <= 0)
      return "无持仓";
   if(b.mixed)
      return "多空混合";
   return (b.type == POSITION_TYPE_BUY ? "BUY 多单" : "SELL 空单");
  }

/// @brief 生成面板顶部状态徽章文案。
/// @return 反映当前试用期、风控锁定与过滤状态的简短中文描述。
string LockText()
  {
   if(g_trialExpired || IsTrialExpired())
      return "试用已到期";
   if(g_drawdownLocked)
      return "回撤锁定";
   if(g_dailyLocked)
      return "日内锁定";
   if(!TimeAllowsNewCycle())
      return "时间暂停";
   if(!ADXAllowsNewCycle())
      return "ADX暂停";
   if(!SpreadAllowsTrading())
      return "点差过大";
   return "正常运行";
  }

string const PANEL_PREFIX = "V3P4_";

bool IsDashboardObjectName(const string name)
  {
   // 清理本版与历史面板对象。
   // 前几版主要使用 V3PRO_；本版使用 V3P4_，避免再次和旧控件ID冲突。
   if(StringFind(name,"V3P4_")==0)
      return true;

   if(StringFind(name,"V3PRO_")==0)
      return true;

   if(StringFind(name,"V3UI_")==0)
      return true;

   if(StringFind(name,"V3PANEL_")==0)
      return true;

   return false;
  }

void DeleteProPanel()
  {
   for(int i=ObjectsTotal(0)-1; i>=0; --i)
     {
      string name=ObjectName(0,i);

      if(IsDashboardObjectName(name))
         ObjectDelete(0,name);
     }

   Comment("");
  }

int PanelFont(const int base)
  {
   double factor=1.0;

   if(InpPanelAutoDPI)
     {
      long dpi=TerminalInfoInteger(TERMINAL_SCREEN_DPI);
      if(dpi>96)
         factor=96.0/(double)dpi;
     }

   int result=(int)MathRound((double)base*factor);
   return MathMax(5,MathMin(result,base));
  }

void PanelRect(const string id,
               const int x,
               const int y,
               const int w,
               const int h,
               const color bg,
               const color border,
               const int z=0)
  {
   string name=PANEL_PREFIX+id;

   if(ObjectFind(0,name)<0)
      ObjectCreate(0,name,OBJ_RECTANGLE_LABEL,0,0,0);

   ObjectSetInteger(0,name,OBJPROP_CORNER,CORNER_LEFT_UPPER);
   ObjectSetInteger(0,name,OBJPROP_XDISTANCE,x);
   ObjectSetInteger(0,name,OBJPROP_YDISTANCE,y);
   ObjectSetInteger(0,name,OBJPROP_XSIZE,w);
   ObjectSetInteger(0,name,OBJPROP_YSIZE,h);
   ObjectSetInteger(0,name,OBJPROP_BGCOLOR,bg);
   ObjectSetInteger(0,name,OBJPROP_COLOR,border);
   ObjectSetInteger(0,name,OBJPROP_BORDER_TYPE,BORDER_FLAT);
   ObjectSetInteger(0,name,OBJPROP_STYLE,STYLE_SOLID);
   ObjectSetInteger(0,name,OBJPROP_WIDTH,1);
   ObjectSetInteger(0,name,OBJPROP_BACK,false);
   ObjectSetInteger(0,name,OBJPROP_SELECTABLE,false);
   ObjectSetInteger(0,name,OBJPROP_SELECTED,false);
   ObjectSetInteger(0,name,OBJPROP_HIDDEN,true);
   ObjectSetInteger(0,name,OBJPROP_ZORDER,z);
  }

void PanelLabel(const string id,
                const string value,
                const int x,
                const int y,
                const int fontSize,
                const color clr,
                const string font="Microsoft YaHei UI",
                const int z=2)
  {
   string name=PANEL_PREFIX+id;

   if(ObjectFind(0,name)<0)
      ObjectCreate(0,name,OBJ_LABEL,0,0,0);

   ObjectSetInteger(0,name,OBJPROP_CORNER,CORNER_LEFT_UPPER);
   ObjectSetInteger(0,name,OBJPROP_ANCHOR,ANCHOR_LEFT_UPPER);
   ObjectSetInteger(0,name,OBJPROP_XDISTANCE,x);
   ObjectSetInteger(0,name,OBJPROP_YDISTANCE,y);
   ObjectSetInteger(0,name,OBJPROP_COLOR,clr);
   ObjectSetInteger(0,name,OBJPROP_FONTSIZE,fontSize);
   ObjectSetInteger(0,name,OBJPROP_BACK,false);
   ObjectSetInteger(0,name,OBJPROP_SELECTABLE,false);
   ObjectSetInteger(0,name,OBJPROP_SELECTED,false);
   ObjectSetInteger(0,name,OBJPROP_HIDDEN,true);
   ObjectSetInteger(0,name,OBJPROP_ZORDER,z);
   ObjectSetString(0,name,OBJPROP_FONT,font);
   ObjectSetString(0,name,OBJPROP_TEXT,value);
  }

/// @brief 返回面板顶部状态徽章背景颜色。
/// @return 试用到期或风控锁定返回红色，交易过滤暂停返回琥珀色，正常运行返回绿色。
color DashboardStatusColor()
  {
   if(g_trialExpired || IsTrialExpired() || g_drawdownLocked || g_dailyLocked)
      return C'239,68,68';
   if(!TimeAllowsNewCycle() || !ADXAllowsNewCycle() || !SpreadAllowsTrading())
      return C'245,158,11';
   return C'34,197,94';
  }

color ProfitColor(const double value)
  {
   if(value>0.0)
      return C'34,197,94';
   if(value<0.0)
      return C'248,113,113';
   return C'203,213,225';
  }

void DashboardRow(const string id,
                  const string label,
                  const string value,
                  const int x,
                  const int y,
                  const int valueX,
                  const color labelColor,
                  const color valueColor,
                  const int fLabel,
                  const int fValue)
  {
   PanelLabel(id+"_L",label,x,y,fLabel,labelColor);
   PanelLabel(id+"_V",value,valueX,y,fValue,valueColor,"Arial");
  }

/// @brief 刷新图表状态面板，展示市场时间、试用期截止与剩余天数、持仓及止盈信息。
/// @param b 当前持仓篮子快照，用于渲染持仓手数、层数、浮盈与动态止盈价格。
/// @note 同秒内仅重绘一次，仅更新图表对象，不触发任何交易行为。
void UpdateDashboard(const BasketInfo &b)
  {
   if(!InpShowDashboard)
     {
      DeleteProPanel();
      Comment("");
      return;
     }

   if(TimeCurrent()==g_lastPanelUpdate)
      return;

   g_lastPanelUpdate=TimeCurrent();

   // 240 DPI下不再缩放对象几何；只对字体做反向DPI补偿。
   // 这样坐标和行高始终稳定，不会发生“字体和卡片分别被不同方式缩放”的错位。
   int X=InpPanelX;
   int Y=InpPanelY;
   int W=(int)MathRound(560.0*MathMax(0.85,InpPanelScale));
   int H=(int)MathRound(500.0*MathMax(0.85,InpPanelScale));

   color bg       = C'9,16,28';
   color header   = C'15,24,40';
   color card     = C'22,33,51';
   color card2    = C'18,28,44';
   color border   = C'52,70,94';
   color white    = C'241,245,249';
   color muted    = C'148,163,184';
   color accent   = C'56,189,248';
   color status   = DashboardStatusColor();

   int fTitle=PanelFont(15);
   int fSub  =PanelFont(10);
   int fSect =PanelFont(11);
   int fText =PanelFont(10);
   int fBig  =PanelFont(14);
   int fFoot =PanelFont(9);

   double dayResult = DailyNetResult();
   double dd        = CurrentAccountDrawdown();
   double spread    = CurrentSpreadRawPoints();

   string serverTime = TimeToString(TradingFilterClock(),TIME_SECONDS);
   string timeState  = TimeAllowsNewCycle() ? "允许新开交易" : "暂停新开交易";
   color  timeColor  = TimeAllowsNewCycle() ? C'34,197,94' : C'245,158,11';

   string weighted="-";
   string lastEntry="-";
   string originalTP="-";
   string floorTP="-";
   string finalTP="-";

   if(b.positionCount>0 && !b.mixed)
     {
      weighted   = DoubleToString(b.weightedPrice,_Digits);
      lastEntry  = DoubleToString(b.lastEntryPrice,_Digits);
      originalTP = DoubleToString(OriginalLastOrderTargetPrice(b),_Digits);
      floorTP    = DoubleToString(BasketProfitFloorTargetPrice(b),_Digits);
      finalTP    = DoubleToString(BasketTargetPrice(b),_Digits);
     }

   string layerText=IntegerToString(b.martingaleLevel)+"/"+IntegerToString(InpMaxMartingales);

   // 主框
   PanelRect("BG",X,Y,W,H,bg,border,0);
   PanelRect("HEADER",X+1,Y+1,W-2,58,header,header,1);

   PanelLabel("TITLE","XAU MARTINGALE PRO V3",X+16,Y+8,fTitle,white,"Arial",3);
   PanelLabel("SUBTITLE","COMMERCIAL LIVE ENGINE",X+16,Y+32,fSub,muted,"Arial",3);

   PanelRect("STATUS_BG",X+W-128,Y+14,108,30,status,status,2);
   PanelLabel("STATUS",LockText(),X+W-116,Y+20,fText,C'255,255,255',"Microsoft YaHei UI",4);

   int cardX=X+14;
   int cardW=W-28;
   int labelX=cardX+18;
   int valueX=cardX+170;

   // 市场 / 时间
   int marketY=Y+70;
   PanelRect("CARD_MARKET",cardX,marketY,cardW,118,card,border,1);
   PanelLabel("MKT_TITLE","市场 / 时间",labelX,marketY+10,fSect,accent);

   DashboardRow("MKT_SYMBOL","品种 / 周期",_Symbol+" / "+EnumToString((ENUM_TIMEFRAMES)_Period),
                labelX,marketY+38,valueX,muted,white,fText,fText);
   DashboardRow("MKT_TIME","服务器时间",serverTime,
                labelX,marketY+64,valueX,muted,white,fText,fText);
   DashboardRow("MKT_STATE","交易状态",timeState,
                labelX,marketY+90,valueX,muted,timeColor,fText,fText);

   PanelLabel("MKT_TRIAL_EXP_L","试用截止",cardX+300,marketY+64,fText,muted);
   PanelLabel("MKT_TRIAL_EXP_V",TrialExpireDateText(),cardX+410,marketY+64,fText,white,"Arial");

   PanelLabel("MKT_TRIAL_REM_L","试用剩余",cardX+300,marketY+90,fText,muted);
   PanelLabel("MKT_TRIAL_REM_V",TrialRemainingText(),cardX+410,marketY+90,fText,TrialRemainingColor(),"Microsoft YaHei UI");

   // 持仓状态
   int posY=Y+200;
   PanelRect("CARD_POS",cardX,posY,cardW,132,card2,border,1);
   PanelLabel("POS_TITLE","持仓状态",labelX,posY+10,fSect,accent);

   DashboardRow("POS_DIR","方向",DirectionText(b),
                labelX,posY+38,valueX,muted,white,fText,fText);
   DashboardRow("POS_COUNT","持仓 / 总手数",
                IntegerToString(b.positionCount)+" / "+DoubleToString(b.lots,2),
                labelX,posY+64,valueX,muted,white,fText,fText);
   DashboardRow("POS_LAYER","马丁层数",layerText,
                labelX,posY+90,valueX,muted,white,fText,fText);

   PanelLabel("POS_FLOAT_L","当前浮盈",cardX+300,posY+38,fText,muted);
   PanelLabel("POS_FLOAT_V",DoubleToString(b.floatingProfit,2),cardX+410,posY+38,fText,ProfitColor(b.floatingProfit),"Arial");

   PanelLabel("POS_DAY_L","今日净收益",cardX+300,posY+72,fText,muted);
   PanelLabel("POS_DAY_V",DoubleToString(dayResult,2),cardX+410,posY+72,fText,ProfitColor(dayResult),"Arial");

   // 平仓引擎
   int exitY=Y+344;
   PanelRect("CARD_EXIT",cardX,exitY,cardW,128,card,border,1);
   PanelLabel("EXIT_TITLE","平仓引擎",labelX,exitY+10,fSect,accent);

   DashboardRow("EXIT_LAST","最后一单",lastEntry,
                labelX,exitY+38,valueX,muted,white,fText,fText);
   DashboardRow("EXIT_AVG","加权均价",weighted,
                labelX,exitY+64,valueX,muted,white,fText,fText);
   DashboardRow("EXIT_ORIG","原版TP",originalTP,
                labelX,exitY+90,valueX,muted,white,fText,fText);

   PanelLabel("EXIT_FLOOR_L","盈利底线",cardX+300,exitY+38,fText,muted);
   PanelLabel("EXIT_FLOOR_V",floorTP,cardX+410,exitY+38,fText,white,"Arial");

   PanelLabel("EXIT_FINAL_L","最终整体TP",cardX+300,exitY+74,fText,muted);
   PanelLabel("EXIT_FINAL_V",finalTP,cardX+410,exitY+70,fBig,C'125,211,252',"Arial");

   // 底栏
   long dpi=TerminalInfoInteger(TERMINAL_SCREEN_DPI);
   string footer=
      "点差 "+DoubleToString(spread,1)+
      "   回撤 "+DoubleToString(dd,2)+"%"+
      "   策略1点 "+DoubleToString(StrategyPoint(),_Digits)+
      "   |   Magic "+IntegerToString((int)InpMagicNumber)+
      "   |   "+IntegerToString(InpStartHour)+"-"+IntegerToString(InpPauseHour)+
      " / "+IntegerToString(InpResumeHour)+"-"+IntegerToString(InpEndHour)+
      "   |   DPI "+IntegerToString((int)dpi);

   PanelLabel("FOOT",footer,X+18,Y+482,fFoot,muted,"Arial");

   Comment("");
   ChartRedraw(0);
  }

//====================================================================
// 初始化
//====================================================================

/// @brief 释放所有已创建的指标句柄并将其重置为 INVALID_HANDLE。
/// @note 由 OnInit 失败路径与 OnDeinit 成对调用，避免句柄泄漏。
void ReleaseIndicatorHandles()
  {
   if(g_adxHandle != INVALID_HANDLE)
     {
      IndicatorRelease(g_adxHandle);
      g_adxHandle = INVALID_HANDLE;
     }

   if(g_fastEmaHandle != INVALID_HANDLE)
     {
      IndicatorRelease(g_fastEmaHandle);
      g_fastEmaHandle = INVALID_HANDLE;
     }

   if(g_slowEmaHandle != INVALID_HANDLE)
     {
      IndicatorRelease(g_slowEmaHandle);
      g_slowEmaHandle = INVALID_HANDLE;
     }
  }

/// @brief EA 初始化回调：校验 50 天试用期、输入参数，创建指标句柄并启动非回测定时器。
/// @return 试用期有效且初始化成功返回 INIT_SUCCEEDED；参数错误返回 INIT_PARAMETERS_INCORRECT；试用到期或指标初始化失败返回 INIT_FAILED。
/// @note 由 MT5 在加载 EA、切换周期或修改参数时触发；试用到期会立即弹窗并拒绝加载。
int OnInit()
  {
   // 先彻底清理旧版面板残留对象。
   // 这是解决“旧文字和新文字叠加”的关键，不影响任何交易逻辑。
   DeleteProPanel();
   ChartRedraw(0);

   g_trialExpired     = false;
   g_trialTimerActive = false;

   if(IsTrialExpired())
     {
      HandleTrialExpired(false);
      return INIT_FAILED;
     }

   if(InpInitialLot <= 0.0 ||
      InpMultiplier <= 0.0 ||
      InpMartingaleDistance <= 0 ||
      InpInitialTP <= 0 ||
      InpMaxMartingales < 0)
     {
      Print("参数错误：请检查初始手数、倍数、补仓距离、止盈和最大层数。");
      return INIT_PARAMETERS_INCORRECT;
     }

   if(InpADXPeriod <= 0 || InpFastEMAPeriod <= 0 || InpSlowEMAPeriod <= 0)
     {
      Print("参数错误：指标周期必须大于0。");
      return INIT_PARAMETERS_INCORRECT;
     }

   trade.SetExpertMagicNumber(InpMagicNumber);
   trade.SetDeviationInPoints(InpMaxSlippagePoints);
   trade.SetTypeFillingBySymbol(_Symbol);

   g_adxHandle = iADX(_Symbol, PERIOD_CURRENT, InpADXPeriod);
   g_fastEmaHandle = iMA(_Symbol, PERIOD_CURRENT, InpFastEMAPeriod, 0, MODE_EMA, PRICE_CLOSE);
   g_slowEmaHandle = iMA(_Symbol, PERIOD_CURRENT, InpSlowEMAPeriod, 0, MODE_EMA, PRICE_CLOSE);

   if(InpUseADXFilter && g_adxHandle == INVALID_HANDLE)
     {
      Print("ADX初始化失败。");
      ReleaseIndicatorHandles();
      return INIT_FAILED;
     }

   if(InpInitialSignal == SIGNAL_EMA_TREND &&
      (g_fastEmaHandle == INVALID_HANDLE || g_slowEmaHandle == INVALID_HANDLE))
     {
      Print("EMA初始化失败。");
      ReleaseIndicatorHandles();
      return INIT_FAILED;
     }

   if(!MQLInfoInteger(MQL_TESTER))
     {
      ResetLastError();
      g_trialTimerActive = EventSetTimer(TRIAL_TIMER_SECONDS);
      if(!g_trialTimerActive)
         Print("试用期定时检查启动失败，将仅依赖 OnTick 校验 | err=", GetLastError());
     }

   g_dailyLockKey = CurrentDateKey();
   RefreshDailyLock();

   Print(InpEAName, " 初始化完成");
   Print("试用期状态: 起算=", TimeToString(TRIAL_START_TIME, TIME_DATE | TIME_MINUTES),
         " | 截止=", TimeToString(TRIAL_EXPIRE_TIME, TIME_DATE | TIME_MINUTES),
         " | 剩余=", TrialRemainingDays(), "天");
   Print("账户模式: ", (IsHedgingAccount() ? "Hedging 对冲" : "Netting 净持仓"));
   Print("MT5 _Point=", DoubleToString(_Point, _Digits),
         " | 策略点=", DoubleToString(StrategyPoint(), _Digits));

   return INIT_SUCCEEDED;
  }

/// @brief EA 反初始化回调：关闭试用期定时器、释放指标句柄并清理图表面板对象。
/// @param reason MT5 传入的卸载原因代码（ENUM_DEINIT_REASON）。
/// @note 由 MT5 在卸载 EA、关闭图表、切换周期或参数变更时触发。
void OnDeinit(const int reason)
  {
   if(g_trialTimerActive)
     {
      EventKillTimer();
      g_trialTimerActive = false;
     }

   ReleaseIndicatorHandles();

   DeleteProPanel();
   Comment("");
  }

/// @brief 定时器回调：在无行情报价或休市期间定期复核 50 天试用期是否到期。
/// @note 仅在非策略测试器环境按 TRIAL_TIMER_SECONDS（单位：秒）周期触发；到期后立即弹窗并卸载 EA。
void OnTimer()
  {
   if(g_trialExpired || IsTrialExpired())
     {
      if(!g_trialExpired)
         HandleTrialExpired(true);
      return;
     }
  }

//====================================================================
// 主循环
//====================================================================

/// @brief 行情报价回调：优先校验 50 天试用期，随后执行日内风控、面板刷新、篮子管理与新一轮开仓。
/// @note 由当前品种每次新报价触发；若试用期已到期，将立即强制停止全部交易与管理并卸载 EA。
void OnTick()
  {
   if(g_trialExpired || IsTrialExpired())
     {
      if(!g_trialExpired)
         HandleTrialExpired(true);
      return;
     }

   RefreshDailyLock();

   BasketInfo b = GetBasket();

   UpdateDashboard(b);

   if(g_drawdownLocked)
      return;

   if(b.positionCount > 0)
     {
      ManageBasket(b);
      return;
     }

   // 无持仓时，如果账户回撤保护已达到，也不再开新轮
   if(InpUseDrawdownProtection &&
      CurrentAccountDrawdown() >= InpMaxDrawdownPercent)
     {
      g_drawdownLocked = true;
      return;
     }

   if(!CanStartNewCycle())
      return;

   StartNewCycle();
  }
//+------------------------------------------------------------------+
