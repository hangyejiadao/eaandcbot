//+------------------------------------------------------------------+
//| TrendEa.mq5                                                      |
//| XAUUSDm 趋势 EA（设计稿 v2 / Exness Standard 实盘）               |
//| 方向: D1 SMA200(默认跳过周日短K) + H4 ROC168                      |
//| 入场: H4 收盘突破 Donchian55（多空双向，单仓不反手）              |
//| 出场: 2ATR 初始止损 + 3ATR 动态H4跟踪止损 + H4 MA50 趋势失效      |
//| 风控: 单笔风险 1.0% / 0.01防反噬2% / 日亏4% / 余额峰值回撤15%     |
//+------------------------------------------------------------------+
#property copyright "hangyejiadao"
#property version   "2.00"
#property strict

#include <Trade/Trade.mqh>

//--- 输入参数（与 DESIGN.md v2 §4 严格对齐）
input long   InpMagic              = 20261227;   // 魔术码
input string InpAllowedSymbol      = "XAUUSDm";  // 允许运行品种(空串不限制)
input bool   InpSkipSundayD1       = true;       // 跳过Exness周日短D1 K线(UTC+0)
input int    InpDonchianPeriod     = 55;         // Donchian 突破周期(H4)
input int    InpRocPeriod          = 168;        // ROC 动量周期(H4)
input int    InpMaDailyPeriod      = 200;        // 日线方向均线周期(D1 SMA)
input int    InpMaExitPeriod       = 50;         // 趋势失效均线周期(H4 SMA)
input int    InpAtrPeriod          = 14;         // ATR 周期(H4)
input double InpAtrStopMult        = 2.0;        // 初始止损 ATR 倍数
input double InpAtrTrailMult       = 3.0;        // 跟踪止损 ATR 倍数
input bool   InpDynamicTrailAtr    = true;       // true=每根H4动态ATR; false=开仓固定ATR
input bool   InpTrailOnBarClose    = true;       // true=仅H4收盘更新SL; false=盘中节流更新
input double InpTrailMinStepUsd    = 0.50;       // 跟踪止损最小移动幅度(美元)
input int    InpTrailCooldownSec   = 60;         // 盘中模式两次改单最小间隔(秒)
input double InpRiskPercent        = 1.0;        // 单笔风险(净值%)
input double InpMaxActualRiskPct   = 2.0;        // 0.01最小手数最大容忍实际风险(%)
input double InpMaxLots            = 5.00;       // 单笔最大手数上限
input double InpSlippageUsd        = 0.50;       // 最大滑点(美元,自动换算points)
input double InpDailyLossPct       = 4.0;        // 日亏损熔断停开新仓(%)
input double InpDailyHardClosePct  = 0.0;        // 日亏损强平线(%,0=不强平)
input double InpMaxDrawdownPct     = 15.0;       // 相对已实现余额峰值总回撤全停(%)
input bool   InpCloseOnMaxDD       = false;      // 触发总回撤全停时强平现有持仓
input bool   InpAllowLong          = true;       // 允许多头
input bool   InpAllowShort         = true;       // 允许空头
input bool   InpResetHalt          = false;      // 手动解除全停并重置余额峰值
input bool   InpNotifyPush         = true;       // 启用MT5手机推送告警
input string InpWebhookUrl         = "";         // 可选企微/自定义Webhook地址

//--- 常量
#define DIR_NOT_READY  -99
#define ENTRY_RETRY_MAX      3
#define ENTRY_RETRY_WINDOW   300   // 5 分钟有效窗口
#define RETRY_INTERVAL_SEC   5     // 重试最小间隔

//--- 持久化状态结构
struct EaState
{
   double   balanceHwm;
   bool     halted;
   int      dayKey;
   double   dayBase;
   datetime lastBarTime;
   ulong    posTicket;
   int      posDir;
   datetime posOpenTime;
   double   peak;
   double   entryAtr;
   double   initialSl;
   int      trailMovedCount;
   bool     pendingClose;
   string   pendingCloseReason;
   int      pendingCloseRetries;
};

//--- 盘中入场重试结构（不跨重启持久化）
struct PendingEntry
{
   bool     active;
   int      dir;
   datetime signalTime;
   double   signalClose;
   double   atrVal;
   int      retries;
   datetime lastTryTime;
};

//--- 面板观测快照
struct MarketSnapshot
{
   int      dir;
   double   d1Close;
   double   d1Ma;
   double   roc;
   double   close1;
   double   hh;
   double   ll;
   double   maExit;
   double   atr1;
   double   theoSl;
   datetime lastEvalTime;
};

//--- 全局对象与状态
CTrade         trade;
int            hAtr            = INVALID_HANDLE;
int            hMaExit         = INVALID_HANDLE;
bool           isTester        = false;
bool           isVisualTester  = false;
bool           symbolBlocked   = false;
bool           hasTradeSessions = false;
string         stateFileName   = "";
string         statusText      = "INIT";
string         lastCloseReason = "";
bool           dailyAlertSent  = false;
bool           permAlertSent   = false;
datetime       lastTrailModify = 0;
datetime       lastCloseTry    = 0;
datetime       lastHudUpdate   = 0;

EaState        st;
PendingEntry   pe;
MarketSnapshot snap;

//+------------------------------------------------------------------+
//| 工具函数                                                          |
//+------------------------------------------------------------------+
string FmtPrice(double price)
{
   return DoubleToString(price, _Digits);
}

int VolumeDigits(double step)
{
   int digits = 0;
   double v = step;
   while(digits < 8 && MathAbs(v - MathRound(v)) > 1e-8)
   {
      v *= 10.0;
      digits++;
   }
   return digits;
}

ulong SlippagePoints()
{
   if(_Point <= 0.0) return 50;
   return (ulong)MathMax(1, MathRound(InpSlippageUsd / _Point));
}

void ConfigureFillingMode()
{
   long filling = SymbolInfoInteger(_Symbol, SYMBOL_FILLING_MODE);
   if((filling & SYMBOL_FILLING_IOC) != 0)
      trade.SetTypeFilling(ORDER_FILLING_IOC);
   else if((filling & SYMBOL_FILLING_FOK) != 0)
      trade.SetTypeFilling(ORDER_FILLING_FOK);
   else
      trade.SetTypeFilling(ORDER_FILLING_RETURN);
}

int CurrentServerDayKey()
{
   MqlDateTime dt;
   TimeToStruct(TimeCurrent(), dt);
   return dt.year * 10000 + dt.mon * 100 + dt.day;
}

string JsonEscape(string s)
{
   StringReplace(s, "\\", "\\\\");
   StringReplace(s, "\"", "\\\"");
   StringReplace(s, "\r", "");
   StringReplace(s, "\n", "\\n");
   return s;
}

void Notify(string title, string body, bool pushExternal = true)
{
   string msg = StringFormat("TrendEa [%s] %s", title, body);
   Print(msg);
   if(isTester || !pushExternal)
      return;

   if(InpNotifyPush)
   {
      string pushMsg = StringFormat("TrendEa(%s) %s: %s", _Symbol, title, body);
      if(StringLen(pushMsg) > 240)
         pushMsg = StringSubstr(pushMsg, 0, 240);
      SendNotification(pushMsg);
   }

   if(InpWebhookUrl != "")
   {
      string content = StringFormat("TrendEa | %s | #%I64d\n%s: %s",
                                    _Symbol, AccountInfoInteger(ACCOUNT_LOGIN), title, body);
      string payload = "{\"msgtype\":\"text\",\"text\":{\"content\":\"" + JsonEscape(content) + "\"}}";
      uchar post[], result[];
      string resHeaders;
      int len = StringToCharArray(payload, post, 0, WHOLE_ARRAY, CP_UTF8);
      if(len > 0) ArrayResize(post, len - 1);
      ResetLastError();
      int code = WebRequest("POST", InpWebhookUrl, "Content-Type: application/json\r\n",
                            5000, post, result, resHeaders);
      if(code < 200 || code >= 300)
         PrintFormat("TrendEa: Webhook发送失败 http=%d err=%d(若4014请将URL加入MT5允许列表)",
                     code, GetLastError());
   }
}

//+------------------------------------------------------------------+
//| 状态初始化与本地文件持久化                                         |
//+------------------------------------------------------------------+
void ResetStateDefaults()
{
   double bal = AccountInfoDouble(ACCOUNT_BALANCE);
   double eq  = AccountInfoDouble(ACCOUNT_EQUITY);
   st.balanceHwm          = bal;
   st.halted              = false;
   st.dayKey              = CurrentServerDayKey();
   st.dayBase             = MathMax(bal, eq);
   st.lastBarTime         = 0;
   st.posTicket           = 0;
   st.posDir              = 0;
   st.posOpenTime         = 0;
   st.peak                = 0.0;
   st.entryAtr            = 0.0;
   st.initialSl           = 0.0;
   st.trailMovedCount     = 0;
   st.pendingClose        = false;
   st.pendingCloseReason  = "";
   st.pendingCloseRetries = 0;
}

void ClearPositionState()
{
   st.posTicket           = 0;
   st.posDir              = 0;
   st.posOpenTime         = 0;
   st.peak                = 0.0;
   st.entryAtr            = 0.0;
   st.initialSl           = 0.0;
   st.trailMovedCount     = 0;
   st.pendingClose        = false;
   st.pendingCloseReason  = "";
   st.pendingCloseRetries = 0;
}

void ClearPendingEntry()
{
   pe.active      = false;
   pe.dir         = 0;
   pe.signalTime  = 0;
   pe.signalClose = 0.0;
   pe.atrVal      = 0.0;
   pe.retries     = 0;
   pe.lastTryTime = 0;
}

void SaveState()
{
   if(isTester || stateFileName == "")
      return;
   int fh = FileOpen(stateFileName, FILE_WRITE | FILE_TXT | FILE_ANSI);
   if(fh == INVALID_HANDLE)
   {
      PrintFormat("TrendEa: 状态文件写入失败 %s err=%d", stateFileName, GetLastError());
      return;
   }
   FileWriteString(fh, "balanceHwm="          + DoubleToString(st.balanceHwm, 2) + "\n");
   FileWriteString(fh, "halted="              + (st.halted ? "1" : "0") + "\n");
   FileWriteString(fh, "dayKey="              + IntegerToString(st.dayKey) + "\n");
   FileWriteString(fh, "dayBase="             + DoubleToString(st.dayBase, 2) + "\n");
   FileWriteString(fh, "lastBarTime="         + IntegerToString((long)st.lastBarTime) + "\n");
   FileWriteString(fh, "posTicket="           + IntegerToString((long)st.posTicket) + "\n");
   FileWriteString(fh, "posDir="              + IntegerToString(st.posDir) + "\n");
   FileWriteString(fh, "posOpenTime="         + IntegerToString((long)st.posOpenTime) + "\n");
   FileWriteString(fh, "peak="                + DoubleToString(st.peak, _Digits) + "\n");
   FileWriteString(fh, "entryAtr="            + DoubleToString(st.entryAtr, _Digits + 2) + "\n");
   FileWriteString(fh, "initialSl="           + DoubleToString(st.initialSl, _Digits) + "\n");
   FileWriteString(fh, "trailMovedCount="     + IntegerToString(st.trailMovedCount) + "\n");
   FileWriteString(fh, "pendingClose="        + (st.pendingClose ? "1" : "0") + "\n");
   FileWriteString(fh, "pendingCloseReason="  + st.pendingCloseReason + "\n");
   FileWriteString(fh, "pendingCloseRetries=" + IntegerToString(st.pendingCloseRetries) + "\n");
   FileFlush(fh);
   FileClose(fh);
}

bool LoadState()
{
   if(isTester || stateFileName == "" || !FileIsExist(stateFileName))
      return false;
   int fh = FileOpen(stateFileName, FILE_READ | FILE_TXT | FILE_ANSI);
   if(fh == INVALID_HANDLE)
      return false;
   while(!FileIsEnding(fh))
   {
      string line = FileReadString(fh);
      int sep = StringFind(line, "=");
      if(sep <= 0) continue;
      string k = StringSubstr(line, 0, sep);
      string v = StringSubstr(line, sep + 1);
      if(k == "balanceHwm")               st.balanceHwm          = StringToDouble(v);
      else if(k == "halted")              st.halted              = (StringToInteger(v) != 0);
      else if(k == "dayKey")              st.dayKey              = (int)StringToInteger(v);
      else if(k == "dayBase")             st.dayBase             = StringToDouble(v);
      else if(k == "lastBarTime")         st.lastBarTime         = (datetime)StringToInteger(v);
      else if(k == "posTicket")           st.posTicket           = (ulong)StringToInteger(v);
      else if(k == "posDir")              st.posDir              = (int)StringToInteger(v);
      else if(k == "posOpenTime")         st.posOpenTime         = (datetime)StringToInteger(v);
      else if(k == "peak")                st.peak                = StringToDouble(v);
      else if(k == "entryAtr")            st.entryAtr            = StringToDouble(v);
      else if(k == "initialSl")           st.initialSl           = StringToDouble(v);
      else if(k == "trailMovedCount")     st.trailMovedCount     = (int)StringToInteger(v);
      else if(k == "pendingClose")        st.pendingClose        = (StringToInteger(v) != 0);
      else if(k == "pendingCloseReason")  st.pendingCloseReason  = v;
      else if(k == "pendingCloseRetries") st.pendingCloseRetries = (int)StringToInteger(v);
   }
   FileClose(fh);
   return true;
}

//+------------------------------------------------------------------+
//| 持仓查找与指标读取                                                |
//+------------------------------------------------------------------+
ulong MyPosition()
{
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0) continue;
      if(PositionGetString(POSITION_SYMBOL) == _Symbol &&
         PositionGetInteger(POSITION_MAGIC) == InpMagic)
         return ticket;
   }
   return 0;
}

double BufVal(int handle, int shift)
{
   double buf[];
   if(CopyBuffer(handle, 0, shift, 1, buf) < 1)
      return EMPTY_VALUE;
   return buf[0];
}

void DetectTradeSessions()
{
   hasTradeSessions = false;
   datetime from = 0, to = 0;
   for(int dow = 0; dow <= 6; dow++)
   {
      if(SymbolInfoSessionTrade(_Symbol, (ENUM_DAY_OF_WEEK)dow, 0, from, to))
      {
         hasTradeSessions = true;
         return;
      }
   }
}

bool IsWithinTradeSession(datetime now)
{
   if(!hasTradeSessions)
      return true;
   MqlDateTime dt;
   TimeToStruct(now, dt);
   int secOfDay = dt.hour * 3600 + dt.min * 60 + dt.sec;
   datetime from = 0, to = 0;
   for(uint idx = 0; idx < 16; idx++)
   {
      if(!SymbolInfoSessionTrade(_Symbol, (ENUM_DAY_OF_WEEK)dt.day_of_week, idx, from, to))
         break;
      int fromSec = (int)(from % 86400);
      int toSec   = (int)to;
      if(toSec == 0) toSec = 86400;
      else if(toSec > 86400) toSec = (int)(toSec % 86400);
      if(toSec == 0) toSec = 86400;
      if(secOfDay >= fromSec && secOfDay < toSec)
         return true;
   }
   return false;
}

//+------------------------------------------------------------------+
//| 交易权限与市场状态检查                                            |
//+------------------------------------------------------------------+
bool CheckTradingPermissions(string &reason)
{
   if(symbolBlocked)
   {
      reason = StringFormat("BLOCKED 品种不匹配(%s != %s)", _Symbol, InpAllowedSymbol);
      return false;
   }
   if(!TerminalInfoInteger(TERMINAL_TRADE_ALLOWED))
   {
      reason = "BLOCKED 终端未开启算法交易(Algo Trading)";
      return false;
   }
   if(!MQLInfoInteger(MQL_TRADE_ALLOWED))
   {
      reason = "BLOCKED EA属性未勾选允许算法交易";
      return false;
   }
   if(!AccountInfoInteger(ACCOUNT_TRADE_ALLOWED))
   {
      reason = "BLOCKED 账户禁止交易";
      return false;
   }
   if(SymbolInfoInteger(_Symbol, SYMBOL_TRADE_MODE) != SYMBOL_TRADE_MODE_FULL)
   {
      reason = "BLOCKED 当前品种非完整交易模式";
      return false;
   }
   reason = "";
   return true;
}

//+------------------------------------------------------------------+
//| 冷启动持仓接管与历史极值重建                                      |
//+------------------------------------------------------------------+
void RecoverPositionStateIfNeeded()
{
   ulong ticket = MyPosition();
   if(ticket == 0)
   {
      if(st.posTicket != 0 || st.pendingClose)
      {
         ClearPositionState();
         SaveState();
      }
      return;
   }
   if(st.posTicket == ticket && st.peak > 0.0 && st.entryAtr > 0.0)
      return;

   if(!PositionSelectByTicket(ticket))
      return;

   long type = PositionGetInteger(POSITION_TYPE);
   int dir = (type == POSITION_TYPE_BUY) ? 1 : -1;
   double openPrice = PositionGetDouble(POSITION_PRICE_OPEN);
   datetime openTime = (datetime)PositionGetInteger(POSITION_TIME);
   double curSl = PositionGetDouble(POSITION_SL);

   // 从开仓时间至今的 H4 K 线重建极值
   double peak = openPrice;
   MqlRates rates[];
   int copied = CopyRates(_Symbol, PERIOD_H4, openTime, TimeCurrent(), rates);
   if(copied > 0)
   {
      for(int i = 0; i < copied; i++)
      {
         if(dir > 0) peak = MathMax(peak, rates[i].high);
         else        peak = MathMin(peak, rates[i].low);
      }
   }
   double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
   if(dir > 0 && bid > 0) peak = MathMax(peak, bid);
   if(dir < 0 && ask > 0) peak = MathMin(peak, ask);

   // 回查开仓时点 H4 ATR
   int openShift = iBarShift(_Symbol, PERIOD_H4, openTime, false);
   double atr = (openShift >= 0) ? BufVal(hAtr, openShift + 1) : EMPTY_VALUE;
   if(atr == EMPTY_VALUE || atr <= 0.0)
      atr = BufVal(hAtr, 1);
   if(atr == EMPTY_VALUE || atr <= 0.0)
      atr = 0.0;

   st.posTicket       = ticket;
   st.posDir          = dir;
   st.posOpenTime     = openTime;
   st.peak            = peak;
   st.entryAtr        = atr;
   st.initialSl       = curSl;
   st.trailMovedCount = 0;
   SaveState();

   Notify("冷启动接管持仓",
          StringFormat("ticket=%I64u dir=%d open=%s peak=%s sl=%s atr=%s",
                       ticket, dir, FmtPrice(openPrice), FmtPrice(peak),
                       FmtPrice(curSl), FmtPrice(atr)));
}

//+------------------------------------------------------------------+
//| D1 方向均线（支持跳过 Exness UTC+0 周日短 K 线）                  |
//+------------------------------------------------------------------+
bool CalcDailyFilterValues(double &d1Close, double &d1Ma)
{
   int need = InpMaDailyPeriod;
   int fetch = need + (InpSkipSundayD1 ? 90 : 5);
   MqlRates d1[];
   ArraySetAsSeries(d1, true);
   int copied = CopyRates(_Symbol, PERIOD_D1, 1, fetch, d1);
   if(copied < need)
      return false;

   double sum = 0.0;
   int count = 0;
   d1Close = 0.0;
   MqlDateTime dt;
   for(int i = 0; i < copied && count < need; i++)
   {
      if(InpSkipSundayD1)
      {
         TimeToStruct(d1[i].time, dt);
         if(dt.day_of_week == 0)
            continue;
      }
      if(count == 0)
         d1Close = d1[i].close;
      sum += d1[i].close;
      count++;
   }
   if(count < need || d1Close <= 0.0)
      return false;
   d1Ma = sum / need;
   return true;
}

//+------------------------------------------------------------------+
//| 方向过滤: +1只多 -1只空 0等待 DIR_NOT_READY数据未就绪             |
//+------------------------------------------------------------------+
int CalcDirection(double &d1Close, double &d1Ma, double &rocOut)
{
   d1Close = 0.0;
   d1Ma    = 0.0;
   rocOut  = 0.0;

   int minH4 = MathMax(InpRocPeriod, InpDonchianPeriod) + 10;
   if(Bars(_Symbol, PERIOD_H4) < minH4)
      return DIR_NOT_READY;
   if(!CalcDailyFilterValues(d1Close, d1Ma))
      return DIR_NOT_READY;

   double c1   = iClose(_Symbol, PERIOD_H4, 1);
   double cOld = iClose(_Symbol, PERIOD_H4, 1 + InpRocPeriod);
   if(c1 <= 0.0 || cOld <= 0.0)
      return DIR_NOT_READY;

   rocOut = c1 / cOld - 1.0;
   if(d1Close > d1Ma && rocOut > 0.0) return 1;
   if(d1Close < d1Ma && rocOut < 0.0) return -1;
   return 0;
}

//+------------------------------------------------------------------+
//| 实时风控熔断检查（每 tick 调用）                                  |
//| 返回 true 表示当前禁止开新仓                                      |
//+------------------------------------------------------------------+
bool CheckCircuitBreakers(string &why)
{
   double bal = AccountInfoDouble(ACCOUNT_BALANCE);
   double eq  = AccountInfoDouble(ACCOUNT_EQUITY);

   // 更新已实现余额峰值
   if(st.balanceHwm <= 0.0)
   {
      st.balanceHwm = bal;
      SaveState();
   }
   else if(bal > st.balanceHwm)
   {
      st.balanceHwm = bal;
      SaveState();
   }

   // 服务器切日更新日初基准 max(Balance, Equity)
   int today = CurrentServerDayKey();
   if(st.dayKey != today || st.dayBase <= 0.0)
   {
      st.dayKey      = today;
      st.dayBase     = MathMax(bal, eq);
      dailyAlertSent = false;
      SaveState();
   }

   // 1. 总回撤熔断（基于 Balance HWM）
   double totalDDPct = (st.balanceHwm > 0.0)
                       ? (st.balanceHwm - eq) / st.balanceHwm * 100.0
                       : 0.0;
   if(!st.halted && InpMaxDrawdownPct > 0.0 && totalDDPct >= InpMaxDrawdownPct)
   {
      st.halted = true;
      SaveState();
      string msg = StringFormat("触发总回撤全停 eq=%.2f balHwm=%.2f dd=%.2f%%",
                                eq, st.balanceHwm, totalDDPct);
      Notify("总回撤全停", msg);
      if(InpCloseOnMaxDD && MyPosition() != 0 && !st.pendingClose)
         RequestClosePosition("总回撤熔断强平");
   }
   if(st.halted)
   {
      why = StringFormat("总回撤全停(dd=%.2f%% 需InpResetHalt=true解除)", totalDDPct);
      return true;
   }

   // 2. 日亏损熔断
   double dailyDDPct = (st.dayBase > 0.0)
                       ? (st.dayBase - eq) / st.dayBase * 100.0
                       : 0.0;
   if(InpDailyHardClosePct > 0.0 && dailyDDPct >= InpDailyHardClosePct)
   {
      if(MyPosition() != 0 && !st.pendingClose)
      {
         Notify("日亏硬线强平",
                StringFormat("eq=%.2f dayBase=%.2f dailyDD=%.2f%%",
                             eq, st.dayBase, dailyDDPct));
         RequestClosePosition("日亏损硬线强平");
      }
   }
   if(InpDailyLossPct > 0.0 && dailyDDPct >= InpDailyLossPct)
   {
      why = StringFormat("日亏熔断(%.2f%% >= %.1f%%)", dailyDDPct, InpDailyLossPct);
      if(!dailyAlertSent)
      {
         dailyAlertSent = true;
         Notify("日亏熔断停开新仓",
                StringFormat("eq=%.2f dayBase=%.2f dailyDD=%.2f%%",
                             eq, st.dayBase, dailyDDPct));
      }
      return true;
   }

   why = "";
   return false;
}

//+------------------------------------------------------------------+
//| 精确手数反推（含 0.01 风险上限与 HMR 保证金安全垫检查）           |
//+------------------------------------------------------------------+
double CalcLots(int dir, double entryPrice, double stopDist, double &actualRiskPct, string &rejectWhy)
{
   actualRiskPct = 0.0;
   rejectWhy = "";

   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   if(equity <= 0.0 || stopDist <= 0.0 || entryPrice <= 0.0)
   {
      rejectWhy = "净值或止损距离无效";
      return 0.0;
   }

   ENUM_ORDER_TYPE orderType = (dir > 0) ? ORDER_TYPE_BUY : ORDER_TYPE_SELL;
   double slPrice = entryPrice - dir * stopDist;
   double lossPerLot = 0.0;
   double calcProfit = 0.0;
   if(OrderCalcProfit(orderType, _Symbol, 1.0, entryPrice, slPrice, calcProfit) && calcProfit < 0.0)
   {
      lossPerLot = MathAbs(calcProfit);
   }
   else
   {
      double tv = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE_LOSS);
      if(tv <= 0.0) tv = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE);
      double ts = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
      if(tv > 0.0 && ts > 0.0)
         lossPerLot = (stopDist / ts) * tv;
   }

   if(lossPerLot <= 0.0)
   {
      rejectWhy = "单手止损金额计算失败";
      return 0.0;
   }

   double minLot = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   double maxLot = MathMin(InpMaxLots, SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX));
   double step   = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);
   if(minLot <= 0.0 || step <= 0.0 || maxLot < minLot)
   {
      rejectWhy = "品种手数规格异常";
      return 0.0;
   }

   double riskMoney = equity * InpRiskPercent / 100.0;
   double rawLots = riskMoney / lossPerLot;
   double lots = MathFloor(rawLots / step) * step;

   if(lots < minLot)
   {
      double minRiskPct = (minLot * lossPerLot) / equity * 100.0;
      if(minRiskPct > InpMaxActualRiskPct)
      {
         actualRiskPct = minRiskPct;
         rejectWhy = StringFormat("最小手数%.2f实际风险%.2f%%超过上限%.2f%%(2ATR=%.2f)",
                                  minLot, minRiskPct, InpMaxActualRiskPct, stopDist);
         return 0.0;
      }
      lots = minLot;
   }

   lots = MathMin(maxLot, lots);
   int volDigits = VolumeDigits(step);
   lots = NormalizeDouble(lots, volDigits);

   // 保证金与 HMR(高保证金时段)安全垫检查（要求可用保证金 >= 200% 所需保证金）
   double marginReq = 0.0;
   if(!OrderCalcMargin(orderType, _Symbol, lots, entryPrice, marginReq))
   {
      rejectWhy = "OrderCalcMargin计算失败";
      return 0.0;
   }
   double freeMargin = AccountInfoDouble(ACCOUNT_MARGIN_FREE);
   if(marginReq > 0.0 && freeMargin < marginReq * 2.0)
   {
      double scale = freeMargin / (marginReq * 2.0);
      double adjLots = MathFloor((lots * scale) / step) * step;
      if(adjLots < minLot)
      {
         rejectWhy = StringFormat("可用保证金不足(可能HMR时段) free=%.2f req=%.2f lots=%.2f",
                                  freeMargin, marginReq, lots);
         return 0.0;
      }
      PrintFormat("TrendEa: 保证金安全垫缩仓 %.2f -> %.2f (free=%.2f req=%.2f)",
                  lots, adjLots, freeMargin, marginReq);
      lots = NormalizeDouble(adjLots, volDigits);
   }

   actualRiskPct = (lots * lossPerLot) / equity * 100.0;
   return lots;
}

//+------------------------------------------------------------------+
//| 平仓请求与秒级重试队列                                            |
//+------------------------------------------------------------------+
void RequestClosePosition(string reason)
{
   st.pendingClose        = true;
   st.pendingCloseReason  = reason;
   st.pendingCloseRetries = 0;
   lastCloseTry           = 0;
   SaveState();
   ProcessPendingClose();
}

void ProcessPendingClose()
{
   if(!st.pendingClose)
      return;

   ulong ticket = MyPosition();
   if(ticket == 0)
   {
      st.pendingClose        = false;
      st.pendingCloseReason  = "";
      st.pendingCloseRetries = 0;
      SaveState();
      return;
   }

   datetime now = TimeCurrent();
   if(!IsWithinTradeSession(now))
      return;
   if(lastCloseTry != 0 && now - lastCloseTry < RETRY_INTERVAL_SEC)
      return;
   lastCloseTry = now;

   string permWhy;
   if(!CheckTradingPermissions(permWhy))
   {
      st.pendingCloseRetries++;
      if(st.pendingCloseRetries == 1 || st.pendingCloseRetries % 10 == 0)
         Notify("平仓受阻", StringFormat("reason=%s %s retries=%d",
                                       st.pendingCloseReason, permWhy, st.pendingCloseRetries));
      SaveState();
      return;
   }

   trade.SetDeviationInPoints(SlippagePoints());
   ConfigureFillingMode();
   lastCloseReason = st.pendingCloseReason;

   if(trade.PositionClose(ticket, SlippagePoints()))
   {
      uint rc = trade.ResultRetcode();
      if(rc == TRADE_RETCODE_DONE || rc == TRADE_RETCODE_PLACED || rc == TRADE_RETCODE_DONE_PARTIAL)
      {
         PrintFormat("TrendEa 平仓提交成功 ticket=%I64u reason=%s retcode=%u price=%s",
                     ticket, st.pendingCloseReason, rc, FmtPrice(trade.ResultPrice()));
         st.pendingClose        = false;
         st.pendingCloseReason  = "";
         st.pendingCloseRetries = 0;
         SaveState();
         return;
      }
   }

   st.pendingCloseRetries++;
   uint rc = trade.ResultRetcode();
   string errMsg = StringFormat("ticket=%I64u reason=%s retries=%d retcode=%u(%s)",
                                ticket, st.pendingCloseReason, st.pendingCloseRetries,
                                rc, trade.ResultRetcodeDescription());
   if(st.pendingCloseRetries == 1 || st.pendingCloseRetries % 10 == 0)
      Notify("平仓失败重试中", errMsg);
   else
      Print("TrendEa 平仓失败重试: ", errMsg);
   SaveState();
}

//+------------------------------------------------------------------+
//| 开仓与成交后精确校准初始止损                                      |
//+------------------------------------------------------------------+
bool TryOpenPosition(int dir, double atrVal, double signalClose, bool isRetry)
{
   string permWhy;
   if(!CheckTradingPermissions(permWhy))
   {
      Print("TrendEa 跳过开仓: ", permWhy);
      return true; // 权限问题不走短重试
   }
   string haltWhy;
   if(CheckCircuitBreakers(haltWhy))
   {
      Print("TrendEa 跳过开仓: ", haltWhy);
      return true;
   }
   if(MyPosition() != 0)
      return true;

   double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
   double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
   double price = (dir > 0) ? ask : bid;
   if(price <= 0.0)
      return false;

   // 重试时检查是否追价过远
   if(isRetry && signalClose > 0.0 && MathAbs(price - signalClose) > 0.5 * atrVal)
   {
      Notify("放弃追单",
             StringFormat("dir=%d price=%s signalClose=%s diff=%.2f > 0.5*ATR(%.2f)",
                          dir, FmtPrice(price), FmtPrice(signalClose),
                          MathAbs(price - signalClose), atrVal));
      return true;
   }

   double stopDist = InpAtrStopMult * atrVal;
   double actualRiskPct = 0.0;
   string rejectWhy = "";
   double lots = CalcLots(dir, price, stopDist, actualRiskPct, rejectWhy);
   if(lots <= 0.0)
   {
      Notify("跳过开仓(仓位风控)", rejectWhy);
      return true; // 风控跳过不重试
   }

   double stopsLevel = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL) * _Point;
   double effStopDist = MathMax(stopDist, stopsLevel + _Point);
   double estSl = NormalizeDouble(price - dir * effStopDist, _Digits);

   trade.SetDeviationInPoints(SlippagePoints());
   ConfigureFillingMode();

   string comment = (dir > 0) ? "TrendEa v2 Long" : "TrendEa v2 Short";
   bool ok = (dir > 0) ? trade.Buy(lots, _Symbol, 0.0, estSl, 0.0, comment)
                       : trade.Sell(lots, _Symbol, 0.0, estSl, 0.0, comment);

   uint rc = trade.ResultRetcode();
   if(!ok || (rc != TRADE_RETCODE_DONE && rc != TRADE_RETCODE_PLACED && rc != TRADE_RETCODE_DONE_PARTIAL))
   {
      PrintFormat("TrendEa 开仓失败 dir=%d lots=%.2f retcode=%u(%s)",
                  dir, lots, rc, trade.ResultRetcodeDescription());
      return false; // 触发有限重试
   }

   // 按实际成交价校准初始止损与初始 peak
   ulong ticket = MyPosition();
   double fillPrice = trade.ResultPrice();
   double finalSl   = estSl;
   datetime openTime = TimeCurrent();

   if(ticket != 0 && PositionSelectByTicket(ticket))
   {
      fillPrice = PositionGetDouble(POSITION_PRICE_OPEN);
      openTime  = (datetime)PositionGetInteger(POSITION_TIME);
      double curSl = PositionGetDouble(POSITION_SL);
      double exactSl = NormalizeDouble(fillPrice - dir * effStopDist, _Digits);
      if(MathAbs(exactSl - curSl) >= _Point)
      {
         double curBid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
         double curAsk = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
         bool validSl = (dir > 0) ? (curBid - exactSl > stopsLevel)
                                  : (exactSl - curAsk > stopsLevel);
         if(validSl && trade.PositionModify(ticket, exactSl, 0.0))
            finalSl = exactSl;
         else
            finalSl = curSl;
      }
      else
         finalSl = curSl;
   }

   st.posTicket           = ticket;
   st.posDir              = dir;
   st.posOpenTime         = openTime;
   st.peak                = fillPrice;
   st.entryAtr            = atrVal;
   st.initialSl           = finalSl;
   st.trailMovedCount     = 0;
   st.pendingClose        = false;
   st.pendingCloseReason  = "";
   st.pendingCloseRetries = 0;
   lastTrailModify        = 0;
   SaveState();

   double slippage = (dir > 0) ? (fillPrice - price) : (price - fillPrice);
   Notify("开仓成交",
          StringFormat("dir=%s lots=%.2f risk=%.2f%% fill=%s slip=%+.3f sl=%s atr=%s hh=%s ll=%s",
                       (dir > 0 ? "多" : "空"), lots, actualRiskPct,
                       FmtPrice(fillPrice), slippage, FmtPrice(finalSl),
                       FmtPrice(atrVal), FmtPrice(snap.hh), FmtPrice(snap.ll)));
   return true;
}

void ProcessPendingEntry()
{
   if(!pe.active)
      return;

   datetime now = TimeCurrent();
   if(!IsWithinTradeSession(now))
      return;
   if(now - pe.signalTime > ENTRY_RETRY_WINDOW)
   {
      PrintFormat("TrendEa: 入场重试超过%d秒窗口，放弃信号 dir=%d", ENTRY_RETRY_WINDOW, pe.dir);
      ClearPendingEntry();
      return;
   }
   if(pe.retries >= ENTRY_RETRY_MAX)
   {
      Notify("入场重试耗尽", StringFormat("dir=%d 已重试%d次均失败，放弃本次信号", pe.dir, pe.retries));
      ClearPendingEntry();
      return;
   }
   if(pe.lastTryTime != 0 && now - pe.lastTryTime < RETRY_INTERVAL_SEC)
      return;

   pe.lastTryTime = now;
   pe.retries++;
   if(TryOpenPosition(pe.dir, pe.atrVal, pe.signalClose, true))
      ClearPendingEntry();
}

//+------------------------------------------------------------------+
//| 动态 H4 ATR 跟踪止损（Chandelier Exit）                           |
//| onBarClose=true 在新H4收盘调用；onBarClose=false 在OnTick调用     |
//+------------------------------------------------------------------+
void UpdateTrailingStop(ulong ticket, bool onBarClose)
{
   if(ticket == 0 || st.pendingClose)
      return;
   if(!PositionSelectByTicket(ticket))
      return;

   RecoverPositionStateIfNeeded();

   int dir = (PositionGetInteger(POSITION_TYPE) == POSITION_TYPE_BUY) ? 1 : -1;
   double curSl = PositionGetDouble(POSITION_SL);
   double curTp = PositionGetDouble(POSITION_TP);
   double bid   = SymbolInfoDouble(_Symbol, SYMBOL_BID);
   double ask   = SymbolInfoDouble(_Symbol, SYMBOL_ASK);

   // 决定使用动态 H4 ATR 还是开仓固定 ATR
   double atrNow = BufVal(hAtr, 1);
   double atrUse = InpDynamicTrailAtr ? atrNow : st.entryAtr;
   if(atrUse == EMPTY_VALUE || atrUse <= 0.0)
      return;

   // 更新极值 peak
   double oldPeak = st.peak;
   if(onBarClose)
   {
      datetime bar1Time = iTime(_Symbol, PERIOD_H4, 1);
      // 仅使用覆盖持仓时段的已完成 H4 K 线更新极值
      if(bar1Time + PeriodSeconds(PERIOD_H4) > st.posOpenTime)
      {
         if(dir > 0) st.peak = MathMax(st.peak, iHigh(_Symbol, PERIOD_H4, 1));
         else        st.peak = MathMin(st.peak, iLow(_Symbol, PERIOD_H4, 1));
      }
   }
   else
   {
      if(dir > 0 && bid > 0.0) st.peak = MathMax(st.peak, bid);
      if(dir < 0 && ask > 0.0) st.peak = MathMin(st.peak, ask);
   }
   if(MathAbs(st.peak - oldPeak) >= _Point)
      SaveState();

   double newSl = NormalizeDouble(st.peak - dir * InpAtrTrailMult * atrUse, _Digits);
   snap.theoSl = newSl;

   // 节流步长与冷却检查
   double minStep = onBarClose
                    ? MathMax(_Point, InpTrailMinStepUsd)
                    : MathMax(InpTrailMinStepUsd, 0.1 * atrUse);

   bool improvesAtAll = (dir > 0) ? (curSl == 0.0 || newSl > curSl + _Point)
                                  : (curSl == 0.0 || newSl < curSl - _Point);
   bool improvesStep  = (dir > 0) ? (curSl == 0.0 || newSl >= curSl + minStep)
                                  : (curSl == 0.0 || newSl <= curSl - minStep);

   if(!improvesAtAll)
      return;

   // 若收盘/波动导致新理论跟踪止损已被现价击穿，立即市价平仓
   double stopsLevel  = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL) * _Point;
   double freezeLevel = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_FREEZE_LEVEL) * _Point;
   double guardDist   = MathMax(stopsLevel, freezeLevel);

   if((dir > 0 && newSl >= bid) || (dir < 0 && newSl <= ask))
   {
      Notify("动态跟踪止损触发平仓",
             StringFormat("dir=%s peak=%s atr=%s newSl=%s market=%s",
                          (dir > 0 ? "多" : "空"), FmtPrice(st.peak),
                          FmtPrice(atrUse), FmtPrice(newSl),
                          FmtPrice(dir > 0 ? bid : ask)));
      RequestClosePosition("动态跟踪止损(现价已越过新止损)");
      return;
   }

   if(!improvesStep)
      return;

   if(!onBarClose && lastTrailModify != 0 && TimeCurrent() - lastTrailModify < InpTrailCooldownSec)
      return;

   // 距离不足 stops/freeze 保护距离时钳制到最近合法价
   if(dir > 0 && bid - newSl <= guardDist)
      newSl = NormalizeDouble(bid - guardDist - _Point, _Digits);
   if(dir < 0 && newSl - ask <= guardDist)
      newSl = NormalizeDouble(ask + guardDist + _Point, _Digits);

   bool stillBetter = (dir > 0) ? (curSl == 0.0 || newSl >= curSl + minStep)
                                : (curSl == 0.0 || newSl <= curSl - minStep);
   if(!stillBetter)
      return;

   // 冻结距离检查（现有 SL 离市价太近不可修改）
   if(freezeLevel > 0.0 && curSl > 0.0)
   {
      if(dir > 0 && bid - curSl <= freezeLevel) return;
      if(dir < 0 && curSl - ask <= freezeLevel) return;
   }

   if(trade.PositionModify(ticket, newSl, curTp))
   {
      lastTrailModify = TimeCurrent();
      st.trailMovedCount++;
      SaveState();
      PrintFormat("TrendEa 跟踪止损上移 dir=%s peak=%s atr=%s sl: %s -> %s (mode=%s)",
                  (dir > 0 ? "多" : "空"), FmtPrice(st.peak), FmtPrice(atrUse),
                  FmtPrice(curSl), FmtPrice(newSl),
                  (InpDynamicTrailAtr ? "动态H4" : "固定开仓"));
   }
   else
   {
      PrintFormat("TrendEa 跟踪止损修改失败 retcode=%u(%s) newSl=%s",
                  trade.ResultRetcode(), trade.ResultRetcodeDescription(), FmtPrice(newSl));
   }
}

//+------------------------------------------------------------------+
//| 新 H4 K 线判定（全部使用已收盘 shift >= 1）                       |
//+------------------------------------------------------------------+
void OnNewBar(datetime barTime)
{
   snap.lastEvalTime = TimeCurrent();
   RecoverPositionStateIfNeeded();

   ulong ticket = MyPosition();
   double atr1   = BufVal(hAtr, 1);
   double maExit = BufVal(hMaExit, 1);
   double close1 = iClose(_Symbol, PERIOD_H4, 1);

   double d1Close = 0.0, d1Ma = 0.0, roc = 0.0;
   int dir = CalcDirection(d1Close, d1Ma, roc);

   int hhIdx = iHighest(_Symbol, PERIOD_H4, MODE_HIGH, InpDonchianPeriod, 2);
   int llIdx = iLowest(_Symbol, PERIOD_H4, MODE_LOW, InpDonchianPeriod, 2);
   double hh = (hhIdx >= 0) ? iHigh(_Symbol, PERIOD_H4, hhIdx) : 0.0;
   double ll = (llIdx >= 0) ? iLow(_Symbol, PERIOD_H4, llIdx) : 0.0;

   snap.dir     = dir;
   snap.d1Close = d1Close;
   snap.d1Ma    = d1Ma;
   snap.roc     = roc;
   snap.close1  = close1;
   snap.hh      = hh;
   snap.ll      = ll;
   snap.maExit  = maExit;
   snap.atr1    = atr1;

   if(dir == DIR_NOT_READY || atr1 == EMPTY_VALUE || maExit == EMPTY_VALUE ||
      close1 <= 0.0 || hh <= 0.0 || ll <= 0.0)
   {
      statusText = "NOT_READY 历史数据或指标未就绪";
      Print("TrendEa: ", statusText,
            StringFormat(" H4=%d D1=%d", Bars(_Symbol, PERIOD_H4), Bars(_Symbol, PERIOD_D1)));
      return;
   }

   // 记录已处理的新 H4 K 线，持久化防重启同根重复开仓
   st.lastBarTime = barTime;
   SaveState();

   // 1. 持仓出场检查：先趋势失效离场，再动态跟踪止损
   bool closedThisBar = false;
   if(ticket != 0 && !st.pendingClose && PositionSelectByTicket(ticket))
   {
      long type = PositionGetInteger(POSITION_TYPE);
      bool invalid = (type == POSITION_TYPE_BUY  && close1 < maExit) ||
                     (type == POSITION_TYPE_SELL && close1 > maExit);
      if(invalid)
      {
         Notify("趋势失效平仓",
                StringFormat("dir=%s close1=%s ma50=%s",
                             (type == POSITION_TYPE_BUY ? "多" : "空"),
                             FmtPrice(close1), FmtPrice(maExit)));
         RequestClosePosition("趋势失效(H4 MA50)");
         closedThisBar = true;
      }
      else if(InpTrailOnBarClose)
      {
         UpdateTrailingStop(ticket, true);
         if(st.pendingClose)
            closedThisBar = true;
      }
   }

   // 2. 熔断与权限状态汇总
   string permWhy = "", haltWhy = "";
   bool permOk = CheckTradingPermissions(permWhy);
   bool halted = CheckCircuitBreakers(haltWhy);
   string dirText = (dir > 0) ? "只多" : (dir < 0) ? "只空" : "等待(方向不一致)";

   statusText = StringFormat("方向=%s | 持仓=%s | 熔断=%s%s%s",
                             dirText,
                             (ticket != 0 && !closedThisBar ? "有" : "无"),
                             (halted ? "是(" + haltWhy + ")" : "否"),
                             (permOk ? "" : " | " + permWhy),
                             (st.pendingClose ? " | 待平仓重试中" : ""));

   if(!isTester)
   {
      PrintFormat("TrendEa H4判定 %s | D1=%.2f/%.2f ROC=%.2f%% C1=%s HH=%s LL=%s MA50=%s ATR=%s",
                  statusText, d1Close, d1Ma, roc * 100.0,
                  FmtPrice(close1), FmtPrice(hh), FmtPrice(ll),
                  FmtPrice(maExit), FmtPrice(atr1));
   }

   // 同根 K 线平仓后严格不反手；已有持仓/待平仓/熔断/无权限/无方向均不开仓
   if(closedThisBar || ticket != 0 || st.pendingClose || halted || !permOk || dir == 0)
      return;

   // 3. 突破入场判定
   int entryDir = 0;
   if(dir > 0 && InpAllowLong && close1 > hh)
      entryDir = 1;
   else if(dir < 0 && InpAllowShort && close1 < ll)
      entryDir = -1;

   if(entryDir == 0)
      return;

   if(!TryOpenPosition(entryDir, atr1, close1, false))
   {
      pe.active      = true;
      pe.dir         = entryDir;
      pe.signalTime  = TimeCurrent();
      pe.signalClose = close1;
      pe.atrVal      = atr1;
      pe.retries     = 0;
      pe.lastTryTime = TimeCurrent();
      PrintFormat("TrendEa: 入场转入重试队列 dir=%d 窗口=%ds 最多%d次",
                  entryDir, ENTRY_RETRY_WINDOW, ENTRY_RETRY_MAX);
   }
}

//+------------------------------------------------------------------+
//| 图表 HUD 面板                                                     |
//+------------------------------------------------------------------+
void UpdateHud(bool force = false)
{
   if(isTester && !isVisualTester)
      return;
   datetime now = TimeCurrent();
   if(!force && now - lastHudUpdate < 1)
      return;
   lastHudUpdate = now;

   double bal = AccountInfoDouble(ACCOUNT_BALANCE);
   double eq  = AccountInfoDouble(ACCOUNT_EQUITY);
   double dailyDD = (st.dayBase > 0.0) ? (st.dayBase - eq) / st.dayBase * 100.0 : 0.0;
   double totalDD = (st.balanceHwm > 0.0) ? (st.balanceHwm - eq) / st.balanceHwm * 100.0 : 0.0;

   string posLine = "无持仓";
   ulong ticket = MyPosition();
   if(ticket != 0 && PositionSelectByTicket(ticket))
   {
      long type = PositionGetInteger(POSITION_TYPE);
      posLine = StringFormat("%s %.2f手 开仓=%s 现SL=%s 峰值=%s 理论SL=%s 浮盈=%.2f",
                             (type == POSITION_TYPE_BUY ? "多" : "空"),
                             PositionGetDouble(POSITION_VOLUME),
                             FmtPrice(PositionGetDouble(POSITION_PRICE_OPEN)),
                             FmtPrice(PositionGetDouble(POSITION_SL)),
                             FmtPrice(st.peak),
                             FmtPrice(snap.theoSl),
                             PositionGetDouble(POSITION_PROFIT));
   }

   string txt = StringFormat(
      "TrendEa v2 | %s (Magic %I64d) | 风险 %.1f%% | %s\n"
      "余额 %.2f | 净值 %.2f | 日亏 %.2f%%/%.1f%% | 总回撤 %.2f%%/%.1f%% (BalHWM %.2f)\n"
      "状态: %s\n"
      "D1: %.2f / MA200 %.2f (跳过周日:%s) | H4 ROC168: %+.2f%%\n"
      "H4: C1=%s | HH%d=%s | LL%d=%s | MA%d=%s | ATR%d=%s\n"
      "持仓: %s\n"
      "上次判定: %s | 服务器时间: %s",
      _Symbol, InpMagic, InpRiskPercent,
      (InpDynamicTrailAtr ? "动态H4 ATR" : "固定开仓ATR"),
      bal, eq, dailyDD, InpDailyLossPct, totalDD, InpMaxDrawdownPct, st.balanceHwm,
      statusText,
      snap.d1Close, snap.d1Ma, (InpSkipSundayD1 ? "是" : "否"), snap.roc * 100.0,
      FmtPrice(snap.close1), InpDonchianPeriod, FmtPrice(snap.hh),
      InpDonchianPeriod, FmtPrice(snap.ll),
      InpMaExitPeriod, FmtPrice(snap.maExit),
      InpAtrPeriod, FmtPrice(snap.atr1),
      posLine,
      (snap.lastEvalTime > 0 ? TimeToString(snap.lastEvalTime, TIME_DATE | TIME_MINUTES) : "待首次判定"),
      TimeToString(now, TIME_DATE | TIME_MINUTES));
   Comment(txt);
}

//+------------------------------------------------------------------+
//| 生命周期与事件回调                                                |
//+------------------------------------------------------------------+
int OnInit()
{
   isTester       = (bool)MQLInfoInteger(MQL_TESTER);
   isVisualTester = (bool)MQLInfoInteger(MQL_VISUAL_MODE);
   symbolBlocked  = false;
   dailyAlertSent = false;
   permAlertSent  = false;
   ZeroMemory(snap);
   ClearPendingEntry();

   stateFileName = StringFormat("TrendEa_%I64d_%s_%I64d.ini",
                                AccountInfoInteger(ACCOUNT_LOGIN), _Symbol, InpMagic);

   trade.SetExpertMagicNumber(InpMagic);
   trade.SetDeviationInPoints(SlippagePoints());
   ConfigureFillingMode();
   DetectTradeSessions();

   if(InpAllowedSymbol != "" && _Symbol != InpAllowedSymbol)
   {
      symbolBlocked = true;
      statusText = StringFormat("BLOCKED 品种不匹配(%s != %s)", _Symbol, InpAllowedSymbol);
      Notify("品种校验拦截", statusText);
      UpdateHud(true);
      return INIT_SUCCEEDED; // 保持挂载显示红灯告警，但严格禁止任何交易
   }

   hAtr    = iATR(_Symbol, PERIOD_H4, InpAtrPeriod);
   hMaExit = iMA(_Symbol, PERIOD_H4, InpMaExitPeriod, 0, MODE_SMA, PRICE_CLOSE);
   if(hAtr == INVALID_HANDLE || hMaExit == INVALID_HANDLE)
   {
      Print("TrendEa: 指标句柄创建失败");
      return INIT_FAILED;
   }

   ResetStateDefaults();
   bool loaded = LoadState();

   if(InpResetHalt)
   {
      double bal = AccountInfoDouble(ACCOUNT_BALANCE);
      double eq  = AccountInfoDouble(ACCOUNT_EQUITY);
      st.halted     = false;
      st.balanceHwm = bal;
      st.dayBase    = MathMax(bal, eq);
      SaveState();
      Notify("人工重置熔断", StringFormat("已解除全停并重置 BalanceHWM=%.2f", st.balanceHwm));
   }
   else if(!loaded)
   {
      SaveState();
   }

   RecoverPositionStateIfNeeded();

   if(!isTester)
      EventSetTimer(RETRY_INTERVAL_SEC);

   PrintFormat("TrendEa v2 初始化完成 symbol=%s digits=%d point=%.*f magic=%I64d slipPts=%I64u risk=%.2f%% loaded=%s",
               _Symbol, _Digits, _Digits, _Point, InpMagic, SlippagePoints(),
               InpRiskPercent, (loaded ? "true" : "false"));
   UpdateHud(true);
   return INIT_SUCCEEDED;
}

void OnDeinit(const int reason)
{
   if(!isTester)
      EventKillTimer();
   SaveState();
   Comment("");
   if(hAtr != INVALID_HANDLE)    IndicatorRelease(hAtr);
   if(hMaExit != INVALID_HANDLE) IndicatorRelease(hMaExit);
}

void OnTimer()
{
   if(symbolBlocked)
      return;
   string why;
   CheckCircuitBreakers(why);
   ProcessPendingClose();
   ProcessPendingEntry();
   UpdateHud();
}

void OnTick()
{
   if(symbolBlocked)
   {
      UpdateHud();
      return;
   }

   // 权限监控（防静默）
   string permWhy;
   if(!CheckTradingPermissions(permWhy))
   {
      statusText = permWhy;
      if(!permAlertSent)
      {
         permAlertSent = true;
         Notify("交易权限受阻", permWhy);
      }
   }
   else
   {
      permAlertSent = false;
   }

   // 实时熔断与待执行队列处理
   string haltWhy;
   CheckCircuitBreakers(haltWhy);
   ProcessPendingClose();
   ProcessPendingEntry();

   // 仅在交易时段内执行盘中跟踪与新 H4 判定，避免周日/日切盘前仅报价时段触发 10018 market closed
   if(IsWithinTradeSession(TimeCurrent()))
   {
      // 盘中节流跟踪止损（若关闭了仅收盘更新）
      ulong ticket = MyPosition();
      if(ticket != 0 && !InpTrailOnBarClose)
         UpdateTrailingStop(ticket, false);

      // 检测新 H4 K 线
      datetime barTime = iTime(_Symbol, PERIOD_H4, 0);
      if(barTime != 0 && barTime != st.lastBarTime)
         OnNewBar(barTime);
   }

   UpdateHud();
}

//+------------------------------------------------------------------+
//| 交易成交回报闭环（SL/跟踪/手动平仓日志 + Swap 监控 + 出入金校准） |
//+------------------------------------------------------------------+
void OnTradeTransaction(const MqlTradeTransaction &trans,
                        const MqlTradeRequest     &request,
                        const MqlTradeResult      &result)
{
   if(trans.type != TRADE_TRANSACTION_DEAL_ADD || trans.deal == 0)
      return;
   if(!HistoryDealSelect(trans.deal))
      return;

   long dealType = HistoryDealGetInteger(trans.deal, DEAL_TYPE);
   double dealProfit = HistoryDealGetDouble(trans.deal, DEAL_PROFIT);

   // 出入金/信用调整时同步平移 HWM 与日初基准，避免出金误触发回撤熔断
   if(dealType == DEAL_TYPE_BALANCE || dealType == DEAL_TYPE_CREDIT)
   {
      if(MathAbs(dealProfit) > 0.0001)
      {
         st.balanceHwm = MathMax(0.0, st.balanceHwm + dealProfit);
         st.dayBase    = MathMax(0.0, st.dayBase + dealProfit);
         SaveState();
         PrintFormat("TrendEa: 检测到出入金 %.2f，已同步校准 BalHWM=%.2f DayBase=%.2f",
                     dealProfit, st.balanceHwm, st.dayBase);
      }
      return;
   }

   string dealSymbol = HistoryDealGetString(trans.deal, DEAL_SYMBOL);
   long   dealMagic  = HistoryDealGetInteger(trans.deal, DEAL_MAGIC);
   if(dealSymbol != _Symbol || dealMagic != InpMagic)
      return;

   long dealEntry = HistoryDealGetInteger(trans.deal, DEAL_ENTRY);
   if(dealEntry != DEAL_ENTRY_OUT && dealEntry != DEAL_ENTRY_OUT_BY)
      return;

   double dealPrice  = HistoryDealGetDouble(trans.deal, DEAL_PRICE);
   double dealVol    = HistoryDealGetDouble(trans.deal, DEAL_VOLUME);
   double dealSwap   = HistoryDealGetDouble(trans.deal, DEAL_SWAP);
   double dealComm   = HistoryDealGetDouble(trans.deal, DEAL_COMMISSION);
   long   dealReason = HistoryDealGetInteger(trans.deal, DEAL_REASON);
   double netPnl     = dealProfit + dealSwap + dealComm;

   string trigger = "未知";
   if(dealReason == DEAL_REASON_SL)
      trigger = (st.trailMovedCount > 0) ? "动态跟踪止损(3ATR)" : "初始止损(2ATR)";
   else if(dealReason == DEAL_REASON_EXPERT)
      trigger = (lastCloseReason != "") ? lastCloseReason : "EA主动平仓";
   else if(dealReason == DEAL_REASON_SO)
      trigger = "强平(StopOut)";
   else
      trigger = StringFormat("人工/外部平仓(reason=%d)", (int)dealReason);

   double holdHours = (st.posOpenTime > 0)
                      ? (double)(TimeCurrent() - st.posOpenTime) / 3600.0
                      : 0.0;

   Notify("平仓完成",
          StringFormat("原因=%s 价=%s 手数=%.2f 持仓=%.1fh 盈亏=%+.2f 佣金=%.2f 隔夜费=%.2f 净额=%+.2f",
                       trigger, FmtPrice(dealPrice), dealVol, holdHours,
                       dealProfit, dealComm, dealSwap, netPnl));

   // 监控 Exness Swap-Free 状态变化
   if(MathAbs(dealSwap) > 0.0001)
   {
      Notify("隔夜费异常告警",
             StringFormat("检测到非零Swap=%.2f(原免息账号，请核查Exness Swap-Free等级)", dealSwap));
   }

   // 若本 EA 已无残余持仓，清理持仓状态
   if(MyPosition() == 0)
   {
      ClearPositionState();
      lastCloseReason = "";
      SaveState();
   }
}
//+------------------------------------------------------------------+
