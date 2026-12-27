//+------------------------------------------------------------------+
//| TrendEa.mq5                                                      |
//| XAUUSD 趋势 EA（设计稿 v1 / 方案B 多空双向）                      |
//| 方向: D1 MA200 + H4 ROC168 | 入场: H4 收盘突破 Donchian55        |
//| 出场: 2ATR 初始止损 + 3ATR 跟踪 + H4 MA50 趋势失效               |
//| 风控: 单笔风险 0.5% / 单仓 / 日亏2%熔断 / 总回撤4%全停           |
//| 回测: 2011-2019 +16.1% PF1.67 | 2020-2026 +26.6% PF1.96 回撤-4%  |
//| 注意: 先挂模拟盘前向验证至少4周并逐笔对账，勿直接上实盘          |
//+------------------------------------------------------------------+
#property copyright "hangyejiadao"
#property version   "1.00"
#property strict

#include <Trade/Trade.mqh>

//--- 输入参数（全部可配）
input long   InpMagic            = 20261226;   // 魔术码
input int    InpDonchianPeriod   = 55;         // Donchian 突破周期(H4)
input int    InpRocPeriod        = 168;        // ROC 动量周期(H4)
input int    InpMaDailyPeriod    = 200;        // 日线均线周期(D1)
input int    InpMaExitPeriod     = 50;         // 趋势失效均线(H4)
input int    InpAtrPeriod        = 14;         // ATR 周期(H4)
input double InpAtrStopMult      = 2.0;        // 初始止损 ATR 倍数
input double InpAtrTrailMult     = 3.0;        // 跟踪止损 ATR 倍数
input double InpRiskPercent      = 0.5;        // 单笔风险(净值%)
input double InpMaxLots          = 0.30;       // 最大手数
input double InpDailyLossPct     = 2.0;        // 日亏损熔断(净值%)
input double InpMaxDrawdownPct   = 4.0;        // 总回撤全停(%)
input bool   InpAllowLong        = true;       // 允许多头
input bool   InpAllowShort       = true;       // 允许空头
input bool   InpResetHalt        = false;      // 手动解除全停(改true挂载一次)

CTrade   trade;
int      hAtr = INVALID_HANDLE;
int      hMaExit = INVALID_HANDLE;
int      hMaDaily = INVALID_HANDLE;
datetime lastBarTime = 0;
string   gPrefix;
string   statusText = "INIT";

//+------------------------------------------------------------------+
int OnInit()
{
   gPrefix = "TrendEa_" + IntegerToString(InpMagic) + "_";
   trade.SetExpertMagicNumber(InpMagic);
   trade.SetDeviationInPoints(30);

   hAtr     = iATR(_Symbol, PERIOD_H4, InpAtrPeriod);
   hMaExit  = iMA(_Symbol, PERIOD_H4, InpMaExitPeriod, 0, MODE_SMA, PRICE_CLOSE);
   hMaDaily = iMA(_Symbol, PERIOD_D1, InpMaDailyPeriod, 0, MODE_SMA, PRICE_CLOSE);
   if(hAtr == INVALID_HANDLE || hMaExit == INVALID_HANDLE || hMaDaily == INVALID_HANDLE)
   {
      Print("TrendEa: 指标句柄创建失败");
      return INIT_FAILED;
   }
   if(InpResetHalt)
      GlobalVariableSet(gPrefix + "halted", 0);
   if(!GlobalVariableCheck(gPrefix + "hwm"))
      GlobalVariableSet(gPrefix + "hwm", AccountInfoDouble(ACCOUNT_EQUITY));
   Print("TrendEa 初始化完成 symbol=", _Symbol, " magic=", InpMagic);
   return INIT_SUCCEEDED;
}

void OnDeinit(const int reason)
{
   Comment("");
   if(hAtr != INVALID_HANDLE)     IndicatorRelease(hAtr);
   if(hMaExit != INVALID_HANDLE)  IndicatorRelease(hMaExit);
   if(hMaDaily != INVALID_HANDLE) IndicatorRelease(hMaDaily);
}

//+------------------------------------------------------------------+
//| 本 EA 的持仓票号（0=无持仓）                                      |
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

//+------------------------------------------------------------------+
//| 方向过滤: +1只多 -1只空 0等待 -99数据未就绪                        |
//+------------------------------------------------------------------+
int Direction()
{
   if(Bars(_Symbol, PERIOD_H4) < InpRocPeriod + InpDonchianPeriod + 5 ||
      Bars(_Symbol, PERIOD_D1) < InpMaDailyPeriod + 5)
      return -99;
   double maD = BufVal(hMaDaily, 1);
   double closeD = iClose(_Symbol, PERIOD_D1, 1);
   double c1 = iClose(_Symbol, PERIOD_H4, 1);
   double cOld = iClose(_Symbol, PERIOD_H4, 1 + InpRocPeriod);
   if(maD == EMPTY_VALUE || closeD == 0 || c1 == 0 || cOld == 0)
      return -99;
   double roc = c1 / cOld - 1.0;
   if(closeD > maD && roc > 0)  return 1;
   if(closeD < maD && roc < 0)  return -1;
   return 0;
}

//+------------------------------------------------------------------+
//| 熔断检查: 返回 true 表示禁止开新仓                                 |
//+------------------------------------------------------------------+
bool Halted(string &why)
{
   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   double hwm = GlobalVariableGet(gPrefix + "hwm");
   if(equity > hwm)
   {
      hwm = equity;
      GlobalVariableSet(gPrefix + "hwm", hwm);
   }
   if(GlobalVariableCheck(gPrefix + "halted") &&
      GlobalVariableGet(gPrefix + "halted") > 0)
   {
      why = "总回撤全停中(人工确认后以 InpResetHalt=true 重新挂载解除)";
      return true;
   }
   if(hwm > 0 && equity < hwm * (1.0 - InpMaxDrawdownPct / 100.0))
   {
      GlobalVariableSet(gPrefix + "halted", 1);
      why = StringFormat("触发总回撤全停 equity=%.2f hwm=%.2f", equity, hwm);
      Print("TrendEa: ", why);
      Alert("TrendEa 总回撤全停: ", why);
      return true;
   }
   // 日亏损熔断: 以服务器日期切日
   MqlDateTime dt;
   TimeToStruct(TimeCurrent(), dt);
   double dayKey = dt.year * 10000 + dt.mon * 100 + dt.day;
   if(!GlobalVariableCheck(gPrefix + "day") ||
      GlobalVariableGet(gPrefix + "day") != dayKey)
   {
      GlobalVariableSet(gPrefix + "day", dayKey);
      GlobalVariableSet(gPrefix + "dayEquity", equity);
   }
   double dayEq = GlobalVariableGet(gPrefix + "dayEquity");
   if(dayEq > 0 && equity < dayEq * (1.0 - InpDailyLossPct / 100.0))
   {
      why = StringFormat("日亏损熔断 equity=%.2f dayStart=%.2f", equity, dayEq);
      return true;
   }
   why = "";
   return false;
}

//+------------------------------------------------------------------+
//| 按风险反推手数                                                    |
//+------------------------------------------------------------------+
double CalcLots(double stopDist)
{
   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   double riskMoney = equity * InpRiskPercent / 100.0;
   double tickValue = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE);
   double tickSize  = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
   if(tickValue <= 0 || tickSize <= 0 || stopDist <= 0)
      return 0;
   double lossPerLot = stopDist / tickSize * tickValue;
   double lots = riskMoney / lossPerLot;
   double minLot = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   double maxLot = MathMin(InpMaxLots, SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX));
   double step   = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);
   lots = MathFloor(lots / step) * step;
   lots = MathMax(minLot, MathMin(maxLot, lots));
   return NormalizeDouble(lots, 2);
}

//+------------------------------------------------------------------+
//| 开仓                                                              |
//+------------------------------------------------------------------+
void OpenPosition(int dir, double atrVal)
{
   double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
   double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
   double price = (dir > 0) ? ask : bid;
   double stopDist = InpAtrStopMult * atrVal;
   double sl = price - dir * stopDist;
   double lots = CalcLots(stopDist);
   if(lots <= 0)
   {
      Print("TrendEa: 手数计算失败，跳过开仓");
      return;
   }
   sl = NormalizeDouble(sl, _Digits);
   bool ok = (dir > 0) ? trade.Buy(lots, _Symbol, 0, sl, 0, "TrendEa long")
                       : trade.Sell(lots, _Symbol, 0, sl, 0, "TrendEa short");
   if(ok)
   {
      GlobalVariableSet(gPrefix + "peak", price);
      GlobalVariableSet(gPrefix + "atrEntry", atrVal);
      PrintFormat("TrendEa 开仓 dir=%d lots=%.2f price=%.2f sl=%.2f atr=%.2f",
                  dir, lots, price, sl, atrVal);
   }
   else
      PrintFormat("TrendEa 开仓失败 retcode=%d %s",
                  trade.ResultRetcode(), trade.ResultRetcodeDescription());
}

//+------------------------------------------------------------------+
//| 跟踪止损（每个 tick）                                             |
//+------------------------------------------------------------------+
void TrailStop(ulong ticket)
{
   if(!PositionSelectByTicket(ticket))
      return;
   long type = PositionGetInteger(POSITION_TYPE);
   int dir = (type == POSITION_TYPE_BUY) ? 1 : -1;
   double curSl = PositionGetDouble(POSITION_SL);
   double atrEntry = GlobalVariableCheck(gPrefix + "atrEntry")
                     ? GlobalVariableGet(gPrefix + "atrEntry") : 0;
   if(atrEntry <= 0)
      return;
   double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
   double peak = GlobalVariableCheck(gPrefix + "peak")
                 ? GlobalVariableGet(gPrefix + "peak")
                 : PositionGetDouble(POSITION_PRICE_OPEN);
   if(dir > 0) peak = MathMax(peak, bid);
   else        peak = MathMin(peak, ask);
   GlobalVariableSet(gPrefix + "peak", peak);

   double newSl = peak - dir * InpAtrTrailMult * atrEntry;
   newSl = NormalizeDouble(newSl, _Digits);
   bool improve = (dir > 0) ? (newSl > curSl + _Point)
                            : (curSl == 0 || newSl < curSl - _Point);
   // 遵守经纪商最小止损距离
   double stopsLevel = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL) * _Point;
   if(dir > 0 && bid - newSl < stopsLevel) improve = false;
   if(dir < 0 && newSl - ask < stopsLevel) improve = false;
   if(improve)
   {
      if(!trade.PositionModify(ticket, newSl, PositionGetDouble(POSITION_TP)))
         PrintFormat("TrendEa 跟踪止损修改失败 retcode=%d %s",
                     trade.ResultRetcode(), trade.ResultRetcodeDescription());
   }
}

//+------------------------------------------------------------------+
//| 新 H4 K 线时判定（用刚收盘的 shift=1）                             |
//+------------------------------------------------------------------+
void OnNewBar()
{
   ulong ticket = MyPosition();
   double atrVal = BufVal(hAtr, 1);
   double maExit = BufVal(hMaExit, 1);
   double close1 = iClose(_Symbol, PERIOD_H4, 1);
   int dir = Direction();

   if(dir == -99 || atrVal == EMPTY_VALUE || maExit == EMPTY_VALUE)
   {
      statusText = "NOT_READY 历史数据/指标未就绪，等待同步";
      Print("TrendEa: ", statusText);
      return;
   }

   // 趋势失效离场
   if(ticket != 0 && PositionSelectByTicket(ticket))
   {
      long type = PositionGetInteger(POSITION_TYPE);
      bool invalid = (type == POSITION_TYPE_BUY  && close1 < maExit) ||
                     (type == POSITION_TYPE_SELL && close1 > maExit);
      if(invalid)
      {
         if(trade.PositionClose(ticket))
            PrintFormat("TrendEa 趋势失效平仓 close=%.2f ma50=%.2f", close1, maExit);
         else
            PrintFormat("TrendEa 平仓失败 retcode=%d %s",
                        trade.ResultRetcode(), trade.ResultRetcodeDescription());
         ticket = 0;
      }
   }

   string why;
   bool halted = Halted(why);
   string dirText = (dir > 0) ? "只多" : (dir < 0) ? "只空" : "等待(方向不一致)";
   statusText = StringFormat("方向=%s 持仓=%s 熔断=%s %s",
                             dirText, ticket ? "有" : "无",
                             halted ? "是" : "否", why);
   Print("TrendEa 判定 ", statusText,
         StringFormat(" close=%.2f atr=%.2f", close1, atrVal));

   if(ticket != 0 || halted || dir == 0)
      return;
   if(dir > 0 && !InpAllowLong)  return;
   if(dir < 0 && !InpAllowShort) return;

   // Donchian: 信号K线之前 InpDonchianPeriod 根的高/低
   int hhIdx = iHighest(_Symbol, PERIOD_H4, MODE_HIGH, InpDonchianPeriod, 2);
   int llIdx = iLowest(_Symbol, PERIOD_H4, MODE_LOW, InpDonchianPeriod, 2);
   if(hhIdx < 0 || llIdx < 0)
      return;
   double hh = iHigh(_Symbol, PERIOD_H4, hhIdx);
   double ll = iLow(_Symbol, PERIOD_H4, llIdx);
   if(dir > 0 && close1 > hh)
      OpenPosition(1, atrVal);
   else if(dir < 0 && close1 < ll)
      OpenPosition(-1, atrVal);
}

//+------------------------------------------------------------------+
void OnTick()
{
   ulong ticket = MyPosition();
   if(ticket != 0)
      TrailStop(ticket);

   datetime barTime = iTime(_Symbol, PERIOD_H4, 0);
   if(barTime != 0 && barTime != lastBarTime)
   {
      lastBarTime = barTime;
      OnNewBar();
   }

   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   Comment(StringFormat("TrendEa | %s | 净值 %.2f | %s\n判定时间 %s",
                        _Symbol, equity, statusText,
                        TimeToString(TimeCurrent(), TIME_DATE | TIME_MINUTES)));
}
//+------------------------------------------------------------------+
