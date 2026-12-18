//+------------------------------------------------------------------+
//|                                                       Engine.mqh |
//|     FTS Breaker & Unicorn 引擎：严格复刻 Pine v6 检测逻辑与信号  |
//+------------------------------------------------------------------+
#ifndef FTS_BU_ENGINE_MQH
#define FTS_BU_ENGINE_MQH

#property strict

#include "Config.mqh"
#include "../FtsIctTradingView/Common/FtsMarketUtil.mqh"

/// @brief FTS Breaker & Unicorn 核心检测与信号引擎（按收盘 K 线严格推进，无重绘）。
class CFtsBreakerUnicornEngine
{
private:
   CFtsBreakerUnicornConfig m_cfg;
   CFtsNyTime               m_nyTime;
   int                      m_sessStartMin;
   int                      m_sessEndMin;

   MqlRates                 m_rates[];
   double                   m_atr[];
   int                      m_barIdx;
   datetime                 m_lastProcessedBarTime;
   int                      m_nextId;
   int                      m_lastSignalBarIdx;

   FtsBuSwing               m_highs[];
   FtsBuSwing               m_lows[];
   FtsBuSwing               m_openH[];
   FtsBuSwing               m_openL[];
   FtsBuGap                 m_gaps[];
   FtsBuZone                m_zones[];

   FtsBuSnapshot            m_snapshot;

   int AllocId()
   {
      m_nextId++;
      return(m_nextId);
   }

   static double GapOverlap(const FtsBuZone &z, const FtsBuGap &g)
   {
      return(MathMin(z.top, g.top) - MathMax(z.bot, g.bot));
   }

   static bool LastBefore(const FtsBuSwing &sw[], const int b, FtsBuSwing &out)
   {
      int n = ArraySize(sw);
      for(int q = n - 1; q >= 0; q--)
      {
         if(sw[q].b < b)
         {
            out = sw[q];
            return(true);
         }
      }
      return(false);
   }

   static void PushSwing(FtsBuSwing &arr[], const double p, const int b, const datetime t)
   {
      int n = ArraySize(arr);
      ArrayResize(arr, n + 1);
      arr[n].p = p;
      arr[n].b = b;
      arr[n].t = t;
   }

   static void TrimSwingsByMaxCount(FtsBuSwing &arr[], const int maxKeep)
   {
      int n = ArraySize(arr);
      if(n <= maxKeep)
         return;
      int drop = n - maxKeep;
      for(int i = drop; i < n; i++)
         arr[i - drop] = arr[i];
      ArrayResize(arr, maxKeep);
   }

   static void TrimSwingsByAge(FtsBuSwing &arr[], const int minBarIdx)
   {
      int n = ArraySize(arr);
      int drop = 0;
      while(drop < n && arr[drop].b < minBarIdx)
         drop++;
      if(drop <= 0)
         return;
      for(int i = drop; i < n; i++)
         arr[i - drop] = arr[i];
      ArrayResize(arr, n - drop);
   }

   static void RemoveZoneAt(FtsBuZone &arr[], const int idx)
   {
      int n = ArraySize(arr);
      if(idx < 0 || idx >= n)
         return;
      for(int i = idx + 1; i < n; i++)
         arr[i - 1] = arr[i];
      ArrayResize(arr, n - 1);
   }

   void AttachUnicorn(FtsBuZone &z, const FtsBuGap &g)
   {
      double lo = MathMax(z.bot, g.bot);
      double hi = MathMin(z.top, g.top);
      if(hi <= lo)
         return;
      z.uni         = true;
      z.uxBot       = lo;
      z.uxTop       = hi;
      z.uxStartTime = g.midTime;
      z.uniBarIdx   = m_barIdx;
      z.note       += StringFormat(" | Unicorn overlap [%.5f - %.5f]", lo, hi);
   }

   void ComputeSlTp(const FtsBuZone &z, const double closePrice, const double atr, double &slOut, double &tpOut) const
   {
      double point   = SymbolInfoDouble(m_cfg.symbol, SYMBOL_POINT);
      double safeAtr = (atr > point * 5.0) ? atr : (point * 50.0);
      double buf     = m_cfg.slBufferAtrMult * safeAtr;
      double slDist  = 0.0;

      if(m_cfg.slMode == BU_SL_ATR_MULT)
      {
         slDist = m_cfg.slAtrMult * safeAtr;
         slOut  = z.bull ? (closePrice - slDist) : (closePrice + slDist);
      }
      else if(m_cfg.slMode == BU_SL_SWEEP_EXTREME && z.sweepExtreme > 0.0)
      {
         slOut  = z.bull ? (MathMin(z.bot, z.sweepExtreme) - buf) : (MathMax(z.top, z.sweepExtreme) + buf);
         slDist = MathAbs(closePrice - slOut);
      }
      else
      {
         slOut  = z.bull ? (z.bot - buf) : (z.top + buf);
         slDist = MathAbs(closePrice - slOut);
      }

      double minDist = MathMax(0.35 * safeAtr, point * 20.0);
      if((z.bull && slOut >= closePrice) || (!z.bull && slOut <= closePrice) || slDist < minDist)
      {
         slDist = m_cfg.slAtrMult * safeAtr;
         slOut  = z.bull ? (closePrice - slDist) : (closePrice + slDist);
      }

      if(m_cfg.tpMode == BU_TP_ATR_MULT)
         tpOut = z.bull ? (closePrice + m_cfg.tpAtrMult * safeAtr) : (closePrice - m_cfg.tpAtrMult * safeAtr);
      else
         tpOut = z.bull ? (closePrice + m_cfg.tpRiskReward * slDist) : (closePrice - m_cfg.tpRiskReward * slDist);
   }

   bool AllowZoneForEntry(const FtsBuZone &z) const
   {
      if(z.traded)
         return(false);
      if(z.bull && !m_cfg.allowBuy)
         return(false);
      if(!z.bull && !m_cfg.allowSell)
         return(false);
      if(m_cfg.zoneFilter == BU_FILTER_UNICORN_ONLY && !z.uni)
         return(false);
      return(true);
   }

   void EvaluateLiveSignal(const MqlRates &bar, const double atr, FtsBuSnapshot &snap)
   {
      if(!snap.inSession)
         return;
      if(m_lastSignalBarIdx > 0 && (m_barIdx - m_lastSignalBarIdx) < m_cfg.cooldownBars)
         return;

      int nz = ArraySize(m_zones);
      if(nz <= 0)
         return;

      // 模式 1：形态刚确认即刻顺势入场
      if(m_cfg.entryMode == BU_ENTRY_BREAKOUT)
      {
         for(int i = nz - 1; i >= 0; i--)
         {
            if(!AllowZoneForEntry(m_zones[i]))
               continue;

            bool triggerNow = (m_cfg.zoneFilter == BU_FILTER_UNICORN_ONLY)
                              ? (m_zones[i].uniBarIdx == m_barIdx)
                              : (m_zones[i].fb == m_barIdx);
            if(!triggerNow)
               continue;

            m_zones[i].traded  = true;
            m_lastSignalBarIdx = m_barIdx;
            snap.signalDir     = m_zones[i].bull ? 1 : -1;
            snap.signalReason  = StringFormat("BU_%s_%s_Breakout",
                                              m_zones[i].bull ? "Buy" : "Sell",
                                              m_zones[i].uni ? "Unicorn" : "Breaker");
            ComputeSlTp(m_zones[i], bar.close, atr, snap.slHint, snap.tpHint);
            return;
         }
         return;
      }

      // 模式 0：价格首次或后续回踩至有效 Breaker / Unicorn 区域并获收盘确认
      for(int i = nz - 1; i >= 0; i--)
      {
         if(!AllowZoneForEntry(m_zones[i]))
            continue;
         if(m_barIdx <= m_zones[i].fb)
            continue;

         double bullTouchLvl = m_cfg.touchMidline ? m_zones[i].mid : (m_zones[i].uni ? m_zones[i].uxTop : m_zones[i].top);
         double bearTouchLvl = m_cfg.touchMidline ? m_zones[i].mid : (m_zones[i].uni ? m_zones[i].uxBot : m_zones[i].bot);

         bool touched = m_zones[i].bull
                        ? (bar.low <= bullTouchLvl && bar.high >= m_zones[i].bot)
                        : (bar.high >= bearTouchLvl && bar.low <= m_zones[i].top);
         if(!touched)
            continue;

         if(m_cfg.requireRejectCandle)
         {
            bool rejected = m_zones[i].bull
                            ? (bar.close > bar.open && bar.close > m_zones[i].bot)
                            : (bar.close < bar.open && bar.close < m_zones[i].top);
            if(!rejected)
               continue;
         }

         m_zones[i].traded  = true;
         m_lastSignalBarIdx = m_barIdx;
         snap.signalDir     = m_zones[i].bull ? 1 : -1;
         snap.signalReason  = StringFormat("BU_%s_%s_Retest",
                                           m_zones[i].bull ? "Buy" : "Sell",
                                           m_zones[i].uni ? "Unicorn" : "Breaker");
         ComputeSlTp(m_zones[i], bar.close, atr, snap.slHint, snap.tpHint);
         return;
      }
   }

   /// @brief 按顺序在已收盘 K 线 pos 上执行完全与 Pine 同步的检测逻辑。
   void StepBar(const int pos, const bool emitSignal)
   {
      const MqlRates bar = m_rates[pos];
      double atr14 = m_atr[pos];
      m_barIdx++;

      // 1) 摆动点收集与寿命维护
      int pivC = -1;
      double pv = 0.0;
      if(CFtsMarketUtil::ConfirmPivotHigh(m_rates, pos, m_cfg.swingLength, pivC, pv))
      {
         int sb = m_barIdx - m_cfg.swingLength;
         datetime st = m_rates[pivC].time;
         PushSwing(m_highs, pv, sb, st);
         PushSwing(m_openH, pv, sb, st);
      }
      if(CFtsMarketUtil::ConfirmPivotLow(m_rates, pos, m_cfg.swingLength, pivC, pv))
      {
         int sb = m_barIdx - m_cfg.swingLength;
         datetime st = m_rates[pivC].time;
         PushSwing(m_lows, pv, sb, st);
         PushSwing(m_openL, pv, sb, st);
      }
      TrimSwingsByMaxCount(m_highs, FTS_BU_LIFE + 10);
      TrimSwingsByMaxCount(m_lows, FTS_BU_LIFE + 10);
      TrimSwingsByAge(m_openH, m_barIdx - FTS_BU_LIFE);
      TrimSwingsByAge(m_openL, m_barIdx - FTS_BU_LIFE);

      // 2) Fair Value Gaps 收集及回补状态推进
      if(pos >= 2 && atr14 > 0.0)
      {
         double h2 = m_rates[pos - 2].high;
         double l2 = m_rates[pos - 2].low;
         datetime midT = m_rates[pos - 1].time;

         if(bar.low > h2 && (bar.low - h2) >= FTS_BU_FVG_MIN * atr14)
         {
            int gn = ArraySize(m_gaps);
            ArrayResize(m_gaps, gn + 1);
            m_gaps[gn].b       = m_barIdx;
            m_gaps[gn].midTime = midT;
            m_gaps[gn].bot     = h2;
            m_gaps[gn].top     = bar.low;
            m_gaps[gn].bull    = true;
            m_gaps[gn].filled  = false;
         }
         if(bar.high < l2 && (l2 - bar.high) >= FTS_BU_FVG_MIN * atr14)
         {
            int gn = ArraySize(m_gaps);
            ArrayResize(m_gaps, gn + 1);
            m_gaps[gn].b       = m_barIdx;
            m_gaps[gn].midTime = midT;
            m_gaps[gn].bot     = bar.high;
            m_gaps[gn].top     = l2;
            m_gaps[gn].bull    = false;
            m_gaps[gn].filled  = false;
         }
      }

      int gTotal = ArraySize(m_gaps);
      int gDrop = 0;
      while(gDrop < gTotal && m_gaps[gDrop].b < m_barIdx - FTS_BU_LIFE - 5)
         gDrop++;
      if(gDrop > 0)
      {
         for(int i = gDrop; i < gTotal; i++)
            m_gaps[i - gDrop] = m_gaps[i];
         ArrayResize(m_gaps, gTotal - gDrop);
      }

      gTotal = ArraySize(m_gaps);
      for(int i = 0; i < gTotal; i++)
      {
         if(!m_gaps[i].filled && (m_gaps[i].bull ? (bar.close < m_gaps[i].bot) : (bar.close > m_gaps[i].top)))
            m_gaps[i].filled = true;
      }

      // 3) 延迟 1 根 K 线完成的破位缺口与前一根 Breaker 重叠升级为 Unicorn
      if(gTotal > 0)
      {
         FtsBuGap lastG = m_gaps[gTotal - 1];
         if(lastG.b == m_barIdx)
         {
            int zTotal = ArraySize(m_zones);
            for(int i = 0; i < zTotal; i++)
            {
               if(m_zones[i].fb == m_barIdx - 1 && m_zones[i].bull == lastG.bull && !m_zones[i].uni &&
                  GapOverlap(m_zones[i], lastG) > 0.0)
               {
                  AttachUnicorn(m_zones[i], lastG);
               }
            }
         }
      }

      // 4) 多空两侧检测实体收盘破位与 Order Block / Breaker 构成
      for(int side = 0; side < 2; side++)
      {
         bool bull = (side == 0);
         FtsBuSwing broken[];
         int brokenCount = 0;

         if(bull)
         {
            for(int q = ArraySize(m_openH) - 1; q >= 0; q--)
            {
               if(bar.close > m_openH[q].p)
               {
                  ArrayResize(broken, brokenCount + 1);
                  broken[brokenCount++] = m_openH[q];
                  int n = ArraySize(m_openH);
                  for(int m = q + 1; m < n; m++) m_openH[m - 1] = m_openH[m];
                  ArrayResize(m_openH, n - 1);
               }
            }
         }
         else
         {
            for(int q = ArraySize(m_openL) - 1; q >= 0; q--)
            {
               if(bar.close < m_openL[q].p)
               {
                  ArrayResize(broken, brokenCount + 1);
                  broken[brokenCount++] = m_openL[q];
                  int n = ArraySize(m_openL);
                  for(int m = q + 1; m < n; m++) m_openL[m - 1] = m_openL[m];
                  ArrayResize(m_openL, n - 1);
               }
            }
         }

         bool hasPick = false;
         FtsBuSwing pick, pickO;
         ZeroMemory(pick);
         ZeroMemory(pickO);
         double pickE = 0.0;
         int pickB = 0;
         bool took = false;

         for(int idxB = 0; idxB < brokenCount; idxB++)
         {
            FtsBuSwing s = broken[idxB];
            int span = m_barIdx - s.b;
            if(span <= 0 || span > pos)
               continue;

            bool hasE1 = false;
            double e1 = 0.0;
            int b1 = 0;
            for(int k = span - 1; k >= 0; k--)
            {
               int rk = pos - k;
               if(rk < 0) continue;
               double v = bull ? m_rates[rk].low : m_rates[rk].high;
               if(!hasE1 || (bull ? (v < e1) : (v > e1)))
               {
                  hasE1 = true;
                  e1 = v;
                  b1 = m_barIdx - k;
               }
            }
            if(!hasE1)
               continue;

            FtsBuSwing o0, lastS;
            ZeroMemory(o0);
            ZeroMemory(lastS);
            bool okO0   = bull ? LastBefore(m_lows, s.b, o0)    : LastBefore(m_highs, s.b, o0);
            bool okLast = bull ? LastBefore(m_highs, b1, lastS) : LastBefore(m_lows, b1, lastS);

            if(okO0 && okLast && lastS.b == s.b)
            {
               bool didSweep = bull ? (e1 < o0.p) : (e1 > o0.p);
               if(didSweep)
               {
                  pick    = s;
                  pickO   = o0;
                  pickE   = e1;
                  pickB   = b1;
                  took    = true;
                  hasPick = true;
                  break;
               }
               else if(!hasPick && !m_cfg.requireSweep)
               {
                  pick    = s;
                  pickO   = o0;
                  pickE   = e1;
                  pickB   = b1;
                  took    = false;
                  hasPick = true;
               }
            }
         }

         if(hasPick)
         {
            int span = m_barIdx - pick.b;
            int lim  = MathMin(span + FTS_BU_SCAN_OB, m_barIdx - pickO.b - 1);
            int jo   = -1;
            for(int k = span; k <= lim; k++)
            {
               int rk = pos - k;
               if(rk < 0) break;
               if(bull ? (m_rates[rk].close > m_rates[rk].open) : (m_rates[rk].close < m_rates[rk].open))
               {
                  jo = k;
                  break;
               }
            }

            if(jo >= 0 && pos - jo >= 0 && atr14 > 0.0)
            {
               MqlRates obBar = m_rates[pos - jo];
               double zLo = bull ? obBar.low : MathMax(obBar.low, pick.p);
               double zHi = bull ? MathMin(obBar.high, pick.p) : obBar.high;

               if(zHi > zLo)
               {
                  int zn = ArraySize(m_zones);
                  ArrayResize(m_zones, zn + 1);
                  m_zones[zn].id               = AllocId();
                  m_zones[zn].startTime        = obBar.time;
                  m_zones[zn].endTime          = bar.time;
                  m_zones[zn].uxStartTime      = 0;
                  m_zones[zn].top              = zHi;
                  m_zones[zn].bot              = zLo;
                  m_zones[zn].mid              = 0.5 * (zHi + zLo);
                  m_zones[zn].uxTop            = 0.0;
                  m_zones[zn].uxBot            = 0.0;
                  m_zones[zn].bull             = bull;
                  m_zones[zn].uni              = false;
                  m_zones[zn].tookSweep        = took;
                  m_zones[zn].sweepExtreme     = pickE;
                  m_zones[zn].brokenSwingPrice = pick.p;
                  m_zones[zn].fb               = m_barIdx;
                  m_zones[zn].uniBarIdx        = -1;
                  m_zones[zn].tested           = false;
                  m_zones[zn].testedTime       = 0;
                  m_zones[zn].traded           = false;
                  m_zones[zn].note             = StringFormat("%s Breaker | %s %.5f -> Closed %s %.5f",
                                                              bull ? "Bullish" : "Bearish",
                                                              took ? "Swept" : "OB",
                                                              took ? pickO.p : pick.p,
                                                              bull ? "above" : "below",
                                                              pick.p);

                  // 寻找同一推进波中最契合的同向未回补 FVG 升级为 Unicorn
                  int bestG = -1;
                  double bestOv = 0.0;
                  int minGapBar = MathMax(pickB + 1, 2);
                  int gs = ArraySize(m_gaps);
                  for(int gIdx = 0; gIdx < gs; gIdx++)
                  {
                     if(m_gaps[gIdx].bull == bull && m_gaps[gIdx].b >= minGapBar && !m_gaps[gIdx].filled)
                     {
                        double ov = GapOverlap(m_zones[zn], m_gaps[gIdx]);
                        if(ov > bestOv)
                        {
                           bestOv = ov;
                           bestG  = gIdx;
                        }
                     }
                  }
                  if(bestG >= 0)
                     AttachUnicorn(m_zones[zn], m_gaps[bestG]);

                  // 仅保留最近 keepZonesPerDir 个同向区域
                  int sideCount = 0;
                  for(int zi = 0; zi < ArraySize(m_zones); zi++)
                     if(m_zones[zi].bull == bull) sideCount++;
                  if(sideCount > m_cfg.keepZonesPerDir)
                  {
                     for(int zi = 0; zi < ArraySize(m_zones); zi++)
                     {
                        if(m_zones[zi].bull == bull)
                        {
                           RemoveZoneAt(m_zones, zi);
                           break;
                        }
                     }
                  }
               }
            }
         }
      }

      // 5) 区域回测测试标记与失效/超龄清理
      bool invBull = false;
      bool invBear = false;
      for(int i = ArraySize(m_zones) - 1; i >= 0; i--)
      {
         bool closedBeyond = (m_barIdx > m_zones[i].fb &&
                              (m_zones[i].bull ? (bar.close < m_zones[i].bot) : (bar.close > m_zones[i].top)));
         bool agedOut      = ((m_barIdx - m_zones[i].fb) >= FTS_BU_LIFE);

         if(closedBeyond || agedOut)
         {
            if(closedBeyond)
            {
               if(m_zones[i].bull) invBull = true;
               else                invBear = true;
            }
            RemoveZoneAt(m_zones, i);
         }
         else
         {
            m_zones[i].endTime = bar.time;
            if(m_barIdx > m_zones[i].fb && !m_zones[i].tested &&
               (m_zones[i].bull ? (bar.low <= m_zones[i].top) : (bar.high >= m_zones[i].bot)))
            {
               m_zones[i].tested     = true;
               m_zones[i].testedTime = bar.time;
            }
         }
      }

      // 6) 生成快照与信号判定
      int bullCnt = 0, bearCnt = 0, uniCnt = 0;
      for(int i = 0; i < ArraySize(m_zones); i++)
      {
         if(m_zones[i].bull) bullCnt++; else bearCnt++;
         if(m_zones[i].uni)  uniCnt++;
      }

      bool inSess = true;
      if(m_cfg.useNySessionFilter)
      {
         MqlDateTime nySt;
         int nyD = 0, nyM = 0;
         m_nyTime.GetNyInfo(bar.time, nySt, nyD, nyM);
         inSess = CFtsNyTime::IsInSessionMinutes(nyM, m_sessStartMin, m_sessEndMin);
      }

      m_snapshot.Reset();
      m_snapshot.barTime         = bar.time;
      m_snapshot.closePrice      = bar.close;
      m_snapshot.atr14           = atr14;
      m_snapshot.invalidatedBull = invBull;
      m_snapshot.invalidatedBear = invBear;
      m_snapshot.activeBullCount = bullCnt;
      m_snapshot.activeBearCount = bearCnt;
      m_snapshot.activeUniCount  = uniCnt;
      m_snapshot.inSession       = inSess;

      if(emitSignal)
         EvaluateLiveSignal(bar, atr14, m_snapshot);

      m_lastProcessedBarTime = bar.time;
   }

   void TrimHistoryWindow(const int keepMax = 450)
   {
      int total = ArraySize(m_rates);
      if(total <= keepMax)
         return;
      int drop = total - keepMax;
      for(int i = drop; i < total; i++)
      {
         m_rates[i - drop] = m_rates[i];
         m_atr[i - drop]   = m_atr[i];
      }
      ArrayResize(m_rates, keepMax);
      ArrayResize(m_atr, keepMax);
   }

public:
   CFtsBreakerUnicornEngine()
   {
      ResetState();
   }

   void ResetState()
   {
      ArrayResize(m_rates, 0);
      ArrayResize(m_atr, 0);
      ArrayResize(m_highs, 0);
      ArrayResize(m_lows, 0);
      ArrayResize(m_openH, 0);
      ArrayResize(m_openL, 0);
      ArrayResize(m_gaps, 0);
      ArrayResize(m_zones, 0);
      m_barIdx               = 0;
      m_lastProcessedBarTime = 0;
      m_nextId               = 0;
      m_lastSignalBarIdx     = -1;
      m_sessStartMin         = 0;
      m_sessEndMin           = 0;
      m_snapshot.Reset();
   }

   bool Initialize(const CFtsBreakerUnicornConfig &cfg)
   {
      ResetState();
      m_cfg = cfg;
      m_nyTime.Configure(m_cfg.tzMode, m_cfg.fallbackUtcOffsetHrs, m_cfg.fallbackUsDst);
      if(m_cfg.useNySessionFilter)
         CFtsNyTime::ParseSessionRange(m_cfg.tradeSessionNy, m_sessStartMin, m_sessEndMin);

      MqlRates hist[];
      int copied = CFtsMarketUtil::CopyClosedRatesChrono(m_cfg.symbol, m_cfg.workTf, m_cfg.warmupBars, hist);
      if(copied < MathMax(50, m_cfg.swingLength * 2 + 10))
         return(false);

      double histAtr[];
      CFtsMarketUtil::BuildAtrSeries(hist, copied, 14, histAtr);

      ArrayResize(m_rates, copied);
      ArrayResize(m_atr, copied);
      for(int i = 0; i < copied; i++)
      {
         m_rates[i] = hist[i];
         m_atr[i]   = histAtr[i];
         StepBar(i, false);
      }

      TrimHistoryWindow(450);
      return(true);
   }

   bool PollNewClosedBar(FtsBuSnapshot &snapshotOut)
   {
      datetime newestClosed = iTime(m_cfg.symbol, m_cfg.workTf, 1);
      if(newestClosed <= 0 || newestClosed <= m_lastProcessedBarTime)
         return(false);

      if(m_lastProcessedBarTime == 0)
      {
         if(!Initialize(m_cfg))
            return(false);
         snapshotOut = m_snapshot;
         return(true);
      }

      MqlRates missed[];
      int copied = CFtsMarketUtil::CopyClosedRatesChrono(m_cfg.symbol, m_cfg.workTf, 200, missed);
      if(copied <= 0)
         return(false);

      int firstNew = -1;
      for(int i = 0; i < copied; i++)
      {
         if(missed[i].time > m_lastProcessedBarTime)
         {
            firstNew = i;
            break;
         }
      }
      if(firstNew < 0)
         return(false);

      int newCount = copied - firstNew;
      for(int k = 0; k < newCount; k++)
      {
         int n = ArraySize(m_rates);
         if(n <= 0)
            return(false);
         MqlRates curBar = missed[firstNew + k];
         double nextAtr = CFtsMarketUtil::StepWilderAtr(m_rates[n - 1], curBar, m_atr[n - 1], 14);
         ArrayResize(m_rates, n + 1);
         ArrayResize(m_atr, n + 1);
         m_rates[n] = curBar;
         m_atr[n]   = nextAtr;

         StepBar(n, (k == newCount - 1));
      }

      TrimHistoryWindow(450);
      snapshotOut = m_snapshot;
      return(true);
   }

   FtsBuSnapshot Snapshot() const       { return(m_snapshot); }
   int ZoneCount() const                { return(ArraySize(m_zones)); }
   FtsBuZone ZoneAt(const int i) const  { return(m_zones[i]); }
   int BarIndex() const                 { return(m_barIdx); }
};

#endif // FTS_BU_ENGINE_MQH
//+------------------------------------------------------------------+
