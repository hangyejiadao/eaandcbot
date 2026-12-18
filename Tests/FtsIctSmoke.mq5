//+------------------------------------------------------------------+
//|                                                  FtsIctSmoke.mq5 |
//|     FTS ICT 系列公共组件与 ICT Concepts 引擎烟测                 |
//+------------------------------------------------------------------+
#property strict

#include "../FtsIctConceptsEa/Engine.mqh"

int g_failures = 0;

void CheckFts(const bool cond, const string msg)
{
   if(!cond)
   {
      g_failures++;
      Print("[FtsIctSmoke FAIL] ", msg);
   }
}

void MakeBar(MqlRates &r, const datetime t, const double o, const double h, const double l, const double c)
{
   r.time        = t;
   r.open        = o;
   r.high        = h;
   r.low         = l;
   r.close       = c;
   r.tick_volume = 100;
   r.spread      = 10;
   r.real_volume = 100;
}

int OnInit()
{
   // 1. 美东夏令时规则校验（2026年：3月8日第2个周日 07:00 UTC 起，11月1日第1个周日 06:00 UTC 止）
   CheckFts(!CFtsNyTime::IsUsDstUtc(D'2026.03.08 06:59:00'), "2026-03-08 06:59 UTC 为 EST (非夏令时)");
   CheckFts(CFtsNyTime::IsUsDstUtc(D'2026.03.08 07:00:00'),  "2026-03-08 07:00 UTC 进入 EDT (夏令时)");
   CheckFts(CFtsNyTime::IsUsDstUtc(D'2026.11.01 05:59:00'),  "2026-11-01 05:59 UTC 仍为 EDT (夏令时)");
   CheckFts(!CFtsNyTime::IsUsDstUtc(D'2026.11.01 06:00:00'), "2026-11-01 06:00 UTC 退出 EDT 回到 EST");

   CFtsNyTime ny;
   ny.Configure(FTS_TZ_FIXED_UTC_OFFSET, 0.0, false);
   MqlDateTime st;
   int nyDate = 0, nyMin = 0;
   ny.GetNyInfo(D'2026.07.15 13:30:00', st, nyDate, nyMin);
   CheckFts(nyDate == 20260715 && st.hour == 9 && st.min == 30 && nyMin == 570,
            "夏令时 UTC 13:30 准确映射为纽约 09:30 (570 分钟)");

   // 2. Killzone 会话解析与跨午夜窗口测试
   int sMin = 0, eMin = 0;
   CheckFts(CFtsNyTime::ParseSessionRange("2000-0000", sMin, eMin) && sMin == 1200 && eMin == 0, "亚盘 2000-0000 解析");
   CheckFts(CFtsNyTime::IsInSessionMinutes(1200, sMin, eMin), "20:00 在亚盘窗口内");
   CheckFts(CFtsNyTime::IsInSessionMinutes(1435, sMin, eMin), "23:55 在亚盘窗口内");
   CheckFts(!CFtsNyTime::IsInSessionMinutes(0, sMin, eMin),   "00:00 不在 2000-0000 左闭右开窗口");
   CheckFts(CFtsNyTime::ParseSessionRange("0000-2400", sMin, eMin) && CFtsNyTime::IsInSessionMinutes(720, sMin, eMin),
            "全天 0000-2400 解析正常");

   // 3. Wilder ATR 与分形枢轴点（含等顶唯一确认，零前视）测试
   MqlRates bars[10];
   datetime baseT = D'2026.06.01 00:00:00';
   MakeBar(bars[0], baseT + 0*900, 100, 102,  99, 101);
   MakeBar(bars[1], baseT + 1*900, 101, 105, 100, 104);
   MakeBar(bars[2], baseT + 2*900, 104, 110, 103, 108);
   MakeBar(bars[3], baseT + 3*900, 108, 110, 105, 107); // 与 index 2 等顶 110
   MakeBar(bars[4], baseT + 4*900, 107, 108, 102, 103);
   MakeBar(bars[5], baseT + 5*900, 103, 106, 101, 104);
   MakeBar(bars[6], baseT + 6*900, 104, 105,  96,  97);
   MakeBar(bars[7], baseT + 7*900,  97,  99,  95,  98);
   MakeBar(bars[8], baseT + 8*900,  98, 101,  96, 100);
   MakeBar(bars[9], baseT + 9*900, 100, 103,  98, 102);

   int cIdx = -1;
   double pv = 0.0;
   CheckFts(!CFtsMarketUtil::ConfirmPivotHigh(bars, 4, 2, cIdx, pv), "等顶左侧在未过平顶时不提前确认");
   CheckFts(CFtsMarketUtil::ConfirmPivotHigh(bars, 5, 2, cIdx, pv) && cIdx == 3 && MathAbs(pv - 110.0) < 1e-9,
            "等顶右侧最后一峰在 barPos=5 正确唯一确认于 center=3");
   CheckFts(CFtsMarketUtil::ConfirmPivotLow(bars, 9, 2, cIdx, pv) && cIdx == 7 && MathAbs(pv - 95.0) < 1e-9,
            "枢轴低点在 barPos=9 正确确认于 center=7 (95.0)");

   double atr[];
   CheckFts(CFtsMarketUtil::BuildAtrSeries(bars, 10, 3, atr) && atr[9] > 0.0, "Wilder ATR(3) 计算正常");

   // 4. 配置校验与引擎历史预热测试
   string err = "";
   CFtsIctConceptsConfig ictCfg;
   ictCfg.LoadFromInputs();
   CheckFts(ictCfg.Validate(err), "FtsIctConceptsConfig 默认配置校验通过: " + err);

   MqlRates copied[];
   int cnt = CFtsMarketUtil::CopyClosedRatesChrono(Symbol(), PERIOD_M15, 30, copied);
   if(cnt >= 2)
      CheckFts(copied[0].time < copied[cnt - 1].time, "CopyClosedRatesChrono 返回升序时间数组");

   MqlRates copied0[];
   int cnt0 = CFtsMarketUtil::CopyClosedRatesChrono(Symbol(), PERIOD_M15, 10, copied0, 0);
   if(cnt0 >= 2 && cnt >= 2)
      CheckFts(copied0[cnt0 - 1].time >= copied[cnt - 1].time, "startShift=0 返回至最新K线时间不早于已收盘K线");

   // 5. 交易执行器与品种交易时段校验（测试 XAUUSDm 休市维护时段过滤）
   CFtsTradeExecutor exec;
   FtsTradeConfig tCfg;
   tCfg.Reset();
   tCfg.symbol = Symbol();
   tCfg.magic  = 202612189;
   CheckFts(exec.Configure(tCfg, err), "CFtsTradeExecutor 配置校验通过: " + err);
   CheckFts(MathAbs(exec.NormalizeLot(0.014) - 0.01) < 1e-9, "NormalizeLot 按最小步长规范化");

   datetime probeFrom = 0, probeTo = 0;
   if(Symbol() == "XAUUSDm" && SymbolInfoSessionTrade("XAUUSDm", MONDAY, 0, probeFrom, probeTo))
   {
      // 2026-06-01 为周一，2026-05-31 为周日，2026-05-30 为周六
      CheckFts(exec.IsTradeSessionOpen(D'2026.06.01 12:00:00'),  "XAUUSDm 周一 12:00 交易开放");
      CheckFts(exec.IsTradeSessionOpen(D'2026.06.01 21:57:59'),  "XAUUSDm 周一 21:57:59 休市前一秒仍开放");
      CheckFts(!exec.IsTradeSessionOpen(D'2026.06.01 22:15:00'), "XAUUSDm 周一 22:15:00 处于每日维护休市窗口");
      CheckFts(!exec.IsTradeSessionOpen(D'2026.05.31 23:00:00'), "XAUUSDm 周日 23:00:00 开盘前一分钟休市");
      CheckFts(exec.IsTradeSessionOpen(D'2026.05.31 23:01:00'),  "XAUUSDm 周日 23:01:00 开盘");
      CheckFts(!exec.IsTradeSessionOpen(D'2026.05.30 12:00:00'), "XAUUSDm 周六休市");
   }

   CFtsIctConceptsEngine eng;
   if(Bars(Symbol(), PERIOD_M15) >= 200)
   {
      CheckFts(eng.Initialize(ictCfg), "FtsIctConceptsEngine 在历史行情上预热初始化成功");
      CheckFts(eng.BarIndex() >= 100, "FtsIctConceptsEngine 已按时间升序推进至少 100 根历史 K 线");
   }

   PrintFormat("FtsIctSmoke completed: failures=%d", g_failures);
   return(g_failures == 0 ? INIT_SUCCEEDED : INIT_FAILED);
}

void OnTick()
{
   ExpertRemove();
}

double OnTester()
{
   return(g_failures == 0 ? 1.0 : 0.0);
}
//+------------------------------------------------------------------+
