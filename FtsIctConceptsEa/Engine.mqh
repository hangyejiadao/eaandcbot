//+------------------------------------------------------------------+
//|                                                       Engine.mqh |
//|     FTS ICT Concepts 引擎：完整复刻 Pine v6 指标状态机与信号   |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_CONCEPTS_ENGINE_MQH
#define FTS_ICT_CONCEPTS_ENGINE_MQH

#property strict

#include "Config.mqh"
#include "../FtsIctTradingView/Common/FtsMarketUtil.mqh"

/// @brief FTS ICT Concepts 核心分析与信号引擎（零前视、逐根已收盘 K 线状态推进）。
class CFtsIctConceptsEngine
{
private:
   CFtsIctConceptsConfig m_cfg;
   CFtsNyTime            m_nyTime;

   // 日线 / 周线零前视上下文缓存
   FtsIctDailyContext    m_dailyCtx[];
   MqlRates              m_weeklyRates[];
   datetime              m_lastD1SyncTime;
   datetime              m_lastW1SyncTime;

   // 滚动已收盘 K 线窗口与 ATR
   MqlRates              m_rates[];
   double                m_atr[];
   int                   m_barIdx;
   datetime              m_lastProcessedBarTime;

   // 运行时状态（对应 Pine var 状态）
   FtsIctKillzoneState   m_kz[6];
   FtsIctKzBox           m_kzBoxes[];
   FtsIctLiquidity       m_liqs[];
   FtsIctOpenLevel       m_openLevels[];
   FtsIctFvg             m_fvgs[];
   FtsIctMsBreak         m_msBreaks[];
   FtsIctSwingLabel      m_swLabels[];

   int                   m_nextId;
   int                   m_prevNyDate;
   int                   m_prevNyMins;
   int                   m_prevDailyIdx;
   int                   m_prevWeeklyIdx;

   double                m_moP;
   bool                  m_got830;
   bool                  m_got930;
   int                   m_moActiveIdx;
   int                   m_o830ActiveIdx;
   int                   m_o930ActiveIdx;

   // 市场结构状态
   double                m_lastSh;
   int                   m_lastShBarIdx;
   datetime              m_lastShTime;
   bool                  m_shOpen;
   double                m_lastSl;
   int                   m_lastSlBarIdx;
   datetime              m_lastSlTime;
   bool                  m_slOpen;
   int                   m_trend;

   double                m_legHi;
   double                m_legLo;
   int                   m_legBarIdx;
   datetime              m_legStartTime;
   int                   m_legDir;

   double                m_runLo;
   int                   m_runLoBarIdx;
   datetime              m_runLoTime;
   double                m_runHi;
   int                   m_runHiBarIdx;
   datetime              m_runHiTime;

   int                   m_lastHighSweepBarIdx;
   int                   m_lastLowSweepBarIdx;
   int                   m_lastBullBreakBarIdx;
   int                   m_lastBearBreakBarIdx;
   int                   m_lastSignalBarIdx;

   FtsIctSnapshot        m_snapshot;

   int AllocId()
   {
      m_nextId++;
      return(m_nextId);
   }

   int TimeframeSeconds(const ENUM_TIMEFRAMES tf) const
   {
      return(PeriodSeconds(tf));
   }

   /// @brief 重建日线零前视偏向序列（每根 D1 均只读取截至昨日收盘的数据）。
   bool BuildDailyHistory()
   {
      MqlRates d1[];
      int copied = CFtsMarketUtil::CopyClosedRatesChrono(m_cfg.symbol, PERIOD_D1, 500, d1);
      if(copied <= 0)
      {
         ArrayResize(m_dailyCtx, 0);
         return(false);
      }

      double dAtr[];
      CFtsMarketUtil::BuildAtrSeries(d1, copied, 14, dAtr);

      ArrayResize(m_dailyCtx, copied);
      int    tr = 0;
      double sh = 0.0;
      bool   hasSh = false;
      double sl = 0.0;
      bool   hasSl = false;
      int    dLen = m_cfg.dailySwingLength;

      for(int i = 0; i < copied; i++)
      {
         // 当前交易日能看到的只是“截至昨日收盘”的日线状态（等价 Pine dStructPrev + high[1], low[1]...）
         m_dailyCtx[i].dayTime = d1[i].time;
         m_dailyCtx[i].dTrPrev = tr;
         m_dailyCtx[i].yH      = (i >= 1) ? d1[i - 1].high  : 0.0;
         m_dailyCtx[i].yL      = (i >= 1) ? d1[i - 1].low   : 0.0;
         m_dailyCtx[i].yC      = (i >= 1) ? d1[i - 1].close : 0.0;
         m_dailyCtx[i].ppH     = (i >= 2) ? d1[i - 2].high  : 0.0;
         m_dailyCtx[i].ppL     = (i >= 2) ? d1[i - 2].low   : 0.0;
         m_dailyCtx[i].dAtr    = (i >= 1) ? dAtr[i - 1]     : 0.0;

         // 用第 i 根已收盘日线推进 dStruct 状态供明天 i+1 读取
         int cIdx = -1;
         double pv = 0.0;
         if(CFtsMarketUtil::ConfirmPivotHigh(d1, i, dLen, cIdx, pv))
         {
            sh = pv;
            hasSh = true;
         }
         if(CFtsMarketUtil::ConfirmPivotLow(d1, i, dLen, cIdx, pv))
         {
            sl = pv;
            hasSl = true;
         }
         if(hasSh && d1[i].close > sh)
         {
            tr = 1;
            hasSh = false;
         }
         if(hasSl && d1[i].close < sl)
         {
            tr = -1;
            hasSl = false;
         }
      }

      // 追加正在进行的当日日线槽位（若服务器今日已开出 D1 阳/阴线）
      MqlRates curD1[1];
      if(CopyRates(m_cfg.symbol, PERIOD_D1, 0, 1, curD1) == 1 && curD1[0].time > d1[copied - 1].time)
      {
         int n = copied;
         ArrayResize(m_dailyCtx, n + 1);
         m_dailyCtx[n].dayTime = curD1[0].time;
         m_dailyCtx[n].dTrPrev = tr;
         m_dailyCtx[n].yH      = d1[copied - 1].high;
         m_dailyCtx[n].yL      = d1[copied - 1].low;
         m_dailyCtx[n].yC      = d1[copied - 1].close;
         m_dailyCtx[n].ppH     = (copied >= 2) ? d1[copied - 2].high : 0.0;
         m_dailyCtx[n].ppL     = (copied >= 2) ? d1[copied - 2].low  : 0.0;
         m_dailyCtx[n].dAtr    = dAtr[copied - 1];
      }

      m_lastD1SyncTime = TimeCurrent();
      return(true);
   }

   /// @brief 重建周线历史缓存，获取无前视的上周高低点 (PWH / PWL)。
   bool BuildWeeklyHistory()
   {
      MqlRates w1[];
      int copied = CFtsMarketUtil::CopyClosedRatesChrono(m_cfg.symbol, PERIOD_W1, 150, w1);
      if(copied <= 0)
      {
         ArrayResize(m_weeklyRates, 0);
         return(false);
      }

      ArrayResize(m_weeklyRates, copied);
      for(int i = 0; i < copied; i++)
         m_weeklyRates[i] = w1[i];

      MqlRates curW1[1];
      if(CopyRates(m_cfg.symbol, PERIOD_W1, 0, 1, curW1) == 1 && curW1[0].time > w1[copied - 1].time)
      {
         ArrayResize(m_weeklyRates, copied + 1);
         m_weeklyRates[copied] = curW1[0];
      }

      m_lastW1SyncTime = TimeCurrent();
      return(true);
   }

   int LookupDailyIdx(const datetime t) const
   {
      int n = ArraySize(m_dailyCtx);
      if(n == 0)
         return(-1);
      int lo = 0, hi = n - 1, ans = -1;
      while(lo <= hi)
      {
         int mid = (lo + hi) / 2;
         if(m_dailyCtx[mid].dayTime <= t)
         {
            ans = mid;
            lo = mid + 1;
         }
         else
         {
            hi = mid - 1;
         }
      }
      return(ans);
   }

   int LookupWeeklyIdx(const datetime t) const
   {
      int n = ArraySize(m_weeklyRates);
      if(n == 0)
         return(-1);
      int lo = 0, hi = n - 1, ans = -1;
      while(lo <= hi)
      {
         int mid = (lo + hi) / 2;
         if(m_weeklyRates[mid].time <= t)
         {
            ans = mid;
            lo = mid + 1;
         }
         else
         {
            hi = mid - 1;
         }
      }
      return(ans);
   }

   void AddLiquidity(const double price, const bool isHigh, const string name, const datetime barTime)
   {
      if(price <= 0.0 || !MathIsValidNumber(price))
         return;

      int n = ArraySize(m_liqs);
      ArrayResize(m_liqs, n + 1);
      m_liqs[n].id          = AllocId();
      m_liqs[n].price       = price;
      m_liqs[n].isHigh      = isHigh;
      m_liqs[n].name        = name;
      m_liqs[n].startTime   = barTime;
      m_liqs[n].startBarIdx = m_barIdx;
      m_liqs[n].taken       = false;
      m_liqs[n].takenTime   = 0;
      m_liqs[n].takenBarIdx = -1;

      while(ArraySize(m_liqs) > m_cfg.maxLiqLevels)
      {
         int total = ArraySize(m_liqs);
         for(int i = 1; i < total; i++)
            m_liqs[i - 1] = m_liqs[i];
         ArrayResize(m_liqs, total - 1);
      }
   }

   void AddOpenLine(const double price, const string name, const datetime barTime, int &activeIdxOut)
   {
      int n = ArraySize(m_openLevels);
      ArrayResize(m_openLevels, n + 1);
      m_openLevels[n].id        = AllocId();
      m_openLevels[n].name      = name;
      m_openLevels[n].startTime = barTime;
      m_openLevels[n].endTime   = barTime;
      m_openLevels[n].price     = price;
      m_openLevels[n].extending = true;
      activeIdxOut = n;

      int maxOpens = m_cfg.openDaysKept * 3;
      while(ArraySize(m_openLevels) > maxOpens)
      {
         int total = ArraySize(m_openLevels);
         for(int i = 1; i < total; i++)
            m_openLevels[i - 1] = m_openLevels[i];
         ArrayResize(m_openLevels, total - 1);
         if(m_moActiveIdx > 0) m_moActiveIdx--; else if(m_moActiveIdx == 0) m_moActiveIdx = -1;
         if(m_o830ActiveIdx > 0) m_o830ActiveIdx--; else if(m_o830ActiveIdx == 0) m_o830ActiveIdx = -1;
         if(m_o930ActiveIdx > 0) m_o930ActiveIdx--; else if(m_o930ActiveIdx == 0) m_o930ActiveIdx = -1;
         activeIdxOut = ArraySize(m_openLevels) - 1;
      }
   }

   void AddFvg(const datetime startTime, const datetime endTime, const double top, const double bot, const bool isBull)
   {
      if(top <= bot)
         return;

      int n = ArraySize(m_fvgs);
      ArrayResize(m_fvgs, n + 1);
      m_fvgs[n].id         = AllocId();
      m_fvgs[n].startTime  = startTime;
      m_fvgs[n].endTime    = endTime;
      m_fvgs[n].top        = top;
      m_fvgs[n].bot        = bot;
      m_fvgs[n].isBull     = isBull;
      m_fvgs[n].state      = 0;
      m_fvgs[n].createdBar = m_barIdx;
      m_fvgs[n].invBar     = -1;
      m_fvgs[n].traded     = false;

      int sideCount = 0;
      for(int i = 0; i < ArraySize(m_fvgs); i++)
      {
         if(m_fvgs[i].isBull == isBull)
            sideCount++;
      }
      if(sideCount > m_cfg.fvgMaxPerSide)
      {
         int total = ArraySize(m_fvgs);
         for(int i = 0; i < total; i++)
         {
            if(m_fvgs[i].isBull == isBull)
            {
               for(int j = i + 1; j < total; j++)
                  m_fvgs[j - 1] = m_fvgs[j];
               ArrayResize(m_fvgs, total - 1);
               break;
            }
         }
      }
   }

   void AddMsBreak(const datetime t1, const datetime t2, const double price, const bool isBull, const string tag)
   {
      int n = ArraySize(m_msBreaks);
      ArrayResize(m_msBreaks, n + 1);
      m_msBreaks[n].id        = AllocId();
      m_msBreaks[n].startTime = t1;
      m_msBreaks[n].endTime   = t2;
      m_msBreaks[n].price     = price;
      m_msBreaks[n].isBull    = isBull;
      m_msBreaks[n].tag       = tag;

      while(ArraySize(m_msBreaks) > m_cfg.msKeepCount)
      {
         int total = ArraySize(m_msBreaks);
         for(int i = 1; i < total; i++)
            m_msBreaks[i - 1] = m_msBreaks[i];
         ArrayResize(m_msBreaks, total - 1);
      }
   }

   void AddSwingLabel(const datetime t, const double price, const bool isHigh, const string tag)
   {
      int n = ArraySize(m_swLabels);
      ArrayResize(m_swLabels, n + 1);
      m_swLabels[n].id     = AllocId();
      m_swLabels[n].time   = t;
      m_swLabels[n].price  = price;
      m_swLabels[n].isHigh = isHigh;
      m_swLabels[n].tag    = tag;

      int maxSw = m_cfg.msKeepCount * 2;
      while(ArraySize(m_swLabels) > maxSw)
      {
         int total = ArraySize(m_swLabels);
         for(int i = 1; i < total; i++)
            m_swLabels[i - 1] = m_swLabels[i];
         ArrayResize(m_swLabels, total - 1);
      }
   }

   void InitKillzones()
   {
      int sMin = 0, eMin = 0;

      m_kz[0].on = m_cfg.kzAsiaOn; m_kz[0].name = "Asia"; m_kz[0].col = m_cfg.kzAsiaColor;
      CFtsNyTime::ParseSessionRange(m_cfg.kzAsiaSession, sMin, eMin);
      m_kz[0].startMin = sMin; m_kz[0].endMin = eMin;

      m_kz[1].on = m_cfg.kzLondonOn; m_kz[1].name = "London"; m_kz[1].col = m_cfg.kzLondonColor;
      CFtsNyTime::ParseSessionRange(m_cfg.kzLondonSession, sMin, eMin);
      m_kz[1].startMin = sMin; m_kz[1].endMin = eMin;

      m_kz[2].on = m_cfg.kzNyOn; m_kz[2].name = "New York"; m_kz[2].col = m_cfg.kzNyColor;
      CFtsNyTime::ParseSessionRange(m_cfg.kzNySession, sMin, eMin);
      m_kz[2].startMin = sMin; m_kz[2].endMin = eMin;

      m_kz[3].on = m_cfg.kzLcOn; m_kz[3].name = "London close"; m_kz[3].col = m_cfg.kzLcColor;
      CFtsNyTime::ParseSessionRange(m_cfg.kzLcSession, sMin, eMin);
      m_kz[3].startMin = sMin; m_kz[3].endMin = eMin;

      m_kz[4].on = m_cfg.silverBulletOn; m_kz[4].name = "Silver Bullet"; m_kz[4].col = C'120,123,134';
      m_kz[4].startMin = 600; m_kz[4].endMin = 660;

      m_kz[5].on = m_cfg.silverBulletOn; m_kz[5].name = "Silver Bullet"; m_kz[5].col = C'120,123,134';
      m_kz[5].startMin = 840; m_kz[5].endMin = 900;

      for(int i = 0; i < 6; i++)
      {
         m_kz[i].inSess       = false;
         m_kz[i].curHi        = 0.0;
         m_kz[i].curLo        = 0.0;
         m_kz[i].activeBoxIdx = -1;
      }
   }

   /// @brief 计算最近未取上方与下方流动性水平，填入快照。
   void UpdateNearestLiquidity(const double closePrice, FtsIctSnapshot &snap) const
   {
      snap.hasAboveLiq = false;
      snap.aboveLiqPrice = 0.0;
      snap.aboveLiqName = "";
      snap.hasBelowLiq = false;
      snap.belowLiqPrice = 0.0;
      snap.belowLiqName = "";

      int total = ArraySize(m_liqs);
      for(int i = 0; i < total; i++)
      {
         if(m_liqs[i].taken)
            continue;
         double p = m_liqs[i].price;
         if(p > closePrice && (!snap.hasAboveLiq || p < snap.aboveLiqPrice))
         {
            snap.hasAboveLiq   = true;
            snap.aboveLiqPrice = p;
            snap.aboveLiqName  = m_liqs[i].name;
         }
         if(p < closePrice && (!snap.hasBelowLiq || p > snap.belowLiqPrice))
         {
            snap.hasBelowLiq   = true;
            snap.belowLiqPrice = p;
            snap.belowLiqName  = m_liqs[i].name;
         }
      }
   }

   /// @brief 计算入场时的止损与止盈建议价格。
   void ComputeSlTpHints(const bool isBuy,
                         const double closePrice,
                         const double zoneBot,
                         const double zoneTop,
                         const double atr,
                         const FtsIctSnapshot &snap,
                         double &slOut,
                         double &tpOut) const
   {
      double point = SymbolInfoDouble(m_cfg.symbol, SYMBOL_POINT);
      double safeAtr = (atr > point * 5.0) ? atr : (point * 50.0);
      double slDist = 0.0;

      if(m_cfg.slMode == ICT_SL_FIXED_POINTS)
      {
         slDist = m_cfg.slFixedPoints * point;
         slOut  = isBuy ? (closePrice - slDist) : (closePrice + slDist);
      }
      else if(m_cfg.slMode == ICT_SL_ATR_MULT)
      {
         slDist = m_cfg.slAtrMult * safeAtr;
         slOut  = isBuy ? (closePrice - slDist) : (closePrice + slDist);
      }
      else
      {
         double buf = m_cfg.slBufferAtrMult * safeAtr;
         if(isBuy)
         {
            double structRef = (zoneBot > 0.0 && zoneBot < closePrice) ? zoneBot : (closePrice - m_cfg.slAtrMult * safeAtr);
            if(m_lastSl > 0.0 && m_lastSl < closePrice && (closePrice - m_lastSl) <= 3.0 * m_cfg.slAtrMult * safeAtr)
               structRef = MathMin(structRef, m_lastSl);
            slOut  = structRef - buf;
            slDist = closePrice - slOut;
         }
         else
         {
            double structRef = (zoneTop > closePrice) ? zoneTop : (closePrice + m_cfg.slAtrMult * safeAtr);
            if(m_lastSh > closePrice && (m_lastSh - closePrice) <= 3.0 * m_cfg.slAtrMult * safeAtr)
               structRef = MathMax(structRef, m_lastSh);
            slOut  = structRef + buf;
            slDist = slOut - closePrice;
         }
         double minSl = MathMax(0.35 * safeAtr, point * 20.0);
         if(slDist < minSl)
         {
            slDist = m_cfg.slAtrMult * safeAtr;
            slOut  = isBuy ? (closePrice - slDist) : (closePrice + slDist);
         }
      }

      if(m_cfg.tpMode == ICT_TP_ATR_MULT)
      {
         tpOut = isBuy ? (closePrice + m_cfg.tpAtrMult * safeAtr) : (closePrice - m_cfg.tpAtrMult * safeAtr);
      }
      else if(m_cfg.tpMode == ICT_TP_NEAREST_LIQ)
      {
         double rrFallback = isBuy ? (closePrice + m_cfg.tpRiskReward * slDist) : (closePrice - m_cfg.tpRiskReward * slDist);
         if(isBuy && snap.hasAboveLiq && (snap.aboveLiqPrice - closePrice) >= m_cfg.minTargetRR * slDist)
            tpOut = snap.aboveLiqPrice;
         else if(!isBuy && snap.hasBelowLiq && (closePrice - snap.belowLiqPrice) >= m_cfg.minTargetRR * slDist)
            tpOut = snap.belowLiqPrice;
         else
            tpOut = rrFallback;
      }
      else
      {
         tpOut = isBuy ? (closePrice + m_cfg.tpRiskReward * slDist) : (closePrice - m_cfg.tpRiskReward * slDist);
      }
   }

   /// @brief 检查方向公共过滤条件（Killzone、日线偏向、午夜开盘价、溢价折价区、流动扫损、结构对齐）。
   bool PassesDirectionFilters(const bool isBuy, const double closePrice, const FtsIctSnapshot &snap) const
   {
      if(isBuy && !m_cfg.allowBuy)   return(false);
      if(!isBuy && !m_cfg.allowSell) return(false);

      if(m_cfg.tradeOnlyInKillzones && !snap.inKillzone)
         return(false);

      if(m_cfg.useDailyBiasFilter && snap.dTr != 0)
      {
         if(isBuy && snap.dTr != 1)   return(false);
         if(!isBuy && snap.dTr != -1) return(false);
      }

      if(m_cfg.useMidnightFilter && snap.moP > 0.0)
      {
         if(isBuy && closePrice >= snap.moP)  return(false);
         if(!isBuy && closePrice <= snap.moP) return(false);
      }

      // 突破入场模式天然收盘于新腿极值附近，仅在回踩/反转模式检查当前腿折价/溢价区过滤。
      if(m_cfg.usePremDiscFilter && m_cfg.entryMode != ICT_MODE_MSS_BREAKOUT &&
         snap.legDir != 0 && snap.legHi > snap.legLo)
      {
         double eq = 0.5 * (snap.legHi + snap.legLo);
         if(isBuy && closePrice > eq)  return(false);
         if(!isBuy && closePrice < eq) return(false);
      }

      if(m_cfg.requireLiqSweep)
      {
         if(isBuy)
         {
            if(m_lastLowSweepBarIdx <= 0 || (m_barIdx - m_lastLowSweepBarIdx) > m_cfg.sweepLookbackBars)
               return(false);
         }
         else
         {
            if(m_lastHighSweepBarIdx <= 0 || (m_barIdx - m_lastHighSweepBarIdx) > m_cfg.sweepLookbackBars)
               return(false);
         }
      }

      if(m_cfg.requireMssAligned)
      {
         if(isBuy)
         {
            if(m_trend != 1) return(false);
            if(m_cfg.mssLookbackBars > 0 && (m_lastBullBreakBarIdx <= 0 || (m_barIdx - m_lastBullBreakBarIdx) > m_cfg.mssLookbackBars))
               return(false);
         }
         else
         {
            if(m_trend != -1) return(false);
            if(m_cfg.mssLookbackBars > 0 && (m_lastBearBreakBarIdx <= 0 || (m_barIdx - m_lastBearBreakBarIdx) > m_cfg.mssLookbackBars))
               return(false);
         }
      }

      return(true);
   }

   /// @brief 在当前最新已收盘 K 线上评估交易信号（仅在非预热阶段调用）。
   void EvaluateLiveSignal(const MqlRates &bar, const double atr, FtsIctSnapshot &snap)
   {
      if(m_lastSignalBarIdx > 0 && (m_barIdx - m_lastSignalBarIdx) < m_cfg.cooldownBars)
         return;

      int nFvgs = ArraySize(m_fvgs);

      // 模式 1：BOS / CHoCH 结构突破收盘当根直接入场
      if(m_cfg.entryMode == ICT_MODE_MSS_BREAKOUT)
      {
         bool brokeBull = (m_lastBullBreakBarIdx == m_barIdx);
         bool brokeBear = (m_lastBearBreakBarIdx == m_barIdx);
         if(brokeBull && PassesDirectionFilters(true, bar.close, snap))
         {
            m_lastSignalBarIdx = m_barIdx;
            snap.signalDir     = 1;
            snap.signalReason  = "ICT_Bull_MSS_Breakout";
            ComputeSlTpHints(true, bar.close, m_legLo, m_legHi, atr, snap, snap.slHint, snap.tpHint);
            return;
         }
         if(brokeBear && PassesDirectionFilters(false, bar.close, snap))
         {
            m_lastSignalBarIdx = m_barIdx;
            snap.signalDir     = -1;
            snap.signalReason  = "ICT_Bear_MSS_Breakout";
            ComputeSlTpHints(false, bar.close, m_legLo, m_legHi, atr, snap, snap.slHint, snap.tpHint);
            return;
         }
         return;
      }

      // 模式 2：IFVG 反转突破信号（当前 K 线刚确认反转）
      if(m_cfg.entryMode == ICT_MODE_IFVG_BREAKOUT)
      {
         for(int i = nFvgs - 1; i >= 0; i--)
         {
            if(m_fvgs[i].state != 1 || m_fvgs[i].invBar != m_barIdx || m_fvgs[i].traded)
               continue;

            // 原始看跌 FVG 向上突破 -> 看涨 IFVG；原始看涨 FVG 向下跌破 -> 看跌 IFVG
            bool bullSetup = (!m_fvgs[i].isBull);
            if(!PassesDirectionFilters(bullSetup, bar.close, snap))
               continue;

            m_fvgs[i].traded = true;
            m_lastSignalBarIdx = m_barIdx;
            snap.signalDir = bullSetup ? 1 : -1;
            snap.signalReason = bullSetup ? "ICT_Bull_IFVG_Breakout" : "ICT_Bear_IFVG_Breakout";
            ComputeSlTpHints(bullSetup, bar.close, m_fvgs[i].bot, m_fvgs[i].top, atr, snap, snap.slHint, snap.tpHint);
            return;
         }
         return;
      }

      // 模式 0 与 模式 1：FVG / IFVG 回踩拒绝入场
      for(int sidePass = 0; sidePass < 2; sidePass++)
      {
         bool tryBuy = (sidePass == 0);
         if(!PassesDirectionFilters(tryBuy, bar.close, snap))
            continue;

         for(int i = nFvgs - 1; i >= 0; i--)
         {
            if(m_fvgs[i].traded || m_fvgs[i].state == 2)
               continue;

            bool isEffectiveBull = ((m_fvgs[i].isBull && m_fvgs[i].state == 0) ||
                                    (!m_fvgs[i].isBull && m_fvgs[i].state == 1));
            if(isEffectiveBull != tryBuy)
               continue;

            int readyBar = (m_fvgs[i].state == 1) ? m_fvgs[i].invBar : m_fvgs[i].createdBar;
            if(readyBar < 0 || readyBar >= m_barIdx)
               continue;

            bool touched = (bar.low <= m_fvgs[i].top && bar.high >= m_fvgs[i].bot);
            if(!touched)
               continue;

            bool rejected = tryBuy
                            ? (bar.close > bar.open && bar.close > m_fvgs[i].bot)
                            : (bar.close < bar.open && bar.close < m_fvgs[i].top);
            if(!rejected)
               continue;

            m_fvgs[i].traded = true;
            m_lastSignalBarIdx = m_barIdx;
            snap.signalDir = tryBuy ? 1 : -1;
            snap.signalReason = StringFormat("ICT_%s_%s",
                                             tryBuy ? "Buy" : "Sell",
                                             (m_fvgs[i].state == 1) ? "IFVG" : "FVG");
            ComputeSlTpHints(tryBuy, bar.close, m_fvgs[i].bot, m_fvgs[i].top, atr, snap, snap.slHint, snap.tpHint);
            return;
         }
      }
   }

   /// @brief 按顺序推进单根已收盘 K 线（预热与实时共用完全同一套状态机）。
   void StepBar(const int pos, const bool emitSignal)
   {
      const MqlRates bar = m_rates[pos];
      double atr14 = m_atr[pos];
      m_barIdx++;

      int tfSec = TimeframeSeconds(m_cfg.workTf);
      bool intra   = (tfSec > 0 && tfSec <= 3600);
      bool intra30 = (tfSec > 0 && tfSec <= 1800);

      MqlDateTime nySt;
      int nyDate = 0, nyMins = 0;
      m_nyTime.GetNyInfo(bar.time, nySt, nyDate, nyMins);
      bool newNyDay = (m_prevNyDate != 0 && nyDate != m_prevNyDate);

      // 1) 更新 Killzones 状态并在结束时记录高低点流动性
      bool anyKzActive = false;
      string activeKzNames = "";
      for(int k = 0; k < 6; k++)
      {
         bool inS = (m_kz[k].on && intra && CFtsNyTime::IsInSessionMinutes(nyMins, m_kz[k].startMin, m_kz[k].endMin));
         bool started = (inS && !m_kz[k].inSess);
         bool ended   = (!inS && m_kz[k].inSess);

         if(started)
         {
            m_kz[k].curHi = bar.high;
            m_kz[k].curLo = bar.low;
            int bn = ArraySize(m_kzBoxes);
            ArrayResize(m_kzBoxes, bn + 1);
            m_kzBoxes[bn].id        = AllocId();
            m_kzBoxes[bn].name      = m_kz[k].name;
            m_kzBoxes[bn].startTime = bar.time;
            m_kzBoxes[bn].endTime   = bar.time;
            m_kzBoxes[bn].high      = bar.high;
            m_kzBoxes[bn].low       = bar.low;
            m_kzBoxes[bn].col       = m_kz[k].col;
            m_kz[k].activeBoxIdx    = bn;

            while(ArraySize(m_kzBoxes) > m_cfg.kzDaysKept * 6)
            {
               int total = ArraySize(m_kzBoxes);
               for(int b = 1; b < total; b++)
                  m_kzBoxes[b - 1] = m_kzBoxes[b];
               ArrayResize(m_kzBoxes, total - 1);
               for(int m = 0; m < 6; m++)
               {
                  if(m_kz[m].activeBoxIdx > 0) m_kz[m].activeBoxIdx--;
                  else if(m_kz[m].activeBoxIdx == 0) m_kz[m].activeBoxIdx = -1;
               }
            }
         }
         else if(inS)
         {
            m_kz[k].curHi = MathMax(m_kz[k].curHi, bar.high);
            m_kz[k].curLo = MathMin(m_kz[k].curLo, bar.low);
            int idxBox = m_kz[k].activeBoxIdx;
            if(idxBox >= 0 && idxBox < ArraySize(m_kzBoxes))
            {
               m_kzBoxes[idxBox].endTime = bar.time;
               m_kzBoxes[idxBox].high    = m_kz[k].curHi;
               m_kzBoxes[idxBox].low     = m_kz[k].curLo;
            }
         }
         else if(ended)
         {
            if(m_cfg.kzKeepLiquidity && k < 4)
            {
               string hName = (k == 0) ? "Asia H" : (k == 1) ? "London H" : (k == 2) ? "NY H" : "LC H";
               string lName = (k == 0) ? "Asia L" : (k == 1) ? "London L" : (k == 2) ? "NY L" : "LC L";
               AddLiquidity(m_kz[k].curHi, true, hName, bar.time);
               AddLiquidity(m_kz[k].curLo, false, lName, bar.time);
            }
            m_kz[k].activeBoxIdx = -1;
         }

         m_kz[k].inSess = inS;
         if(inS)
         {
            anyKzActive = true;
            if(activeKzNames == "")
               activeKzNames = m_kz[k].name;
            else if(StringFind(activeKzNames, m_kz[k].name) < 0)
               activeKzNames += "/" + m_kz[k].name;
         }
      }

      // 2) 日线与周线流动性水平（PDH/PDL, PWH/PWL）
      int dIdx = LookupDailyIdx(bar.time);
      bool newD = (dIdx >= 0 && dIdx != m_prevDailyIdx);
      m_prevDailyIdx = dIdx;

      int wIdx = LookupWeeklyIdx(bar.time);
      bool newW = (wIdx >= 0 && wIdx != m_prevWeeklyIdx);
      m_prevWeeklyIdx = wIdx;

      double yH = 0.0, yL = 0.0, yC = 0.0, ppH = 0.0, ppL = 0.0, dAtr = 0.0;
      int dTr = 0;
      if(dIdx >= 0)
      {
         dTr  = m_dailyCtx[dIdx].dTrPrev;
         yH   = m_dailyCtx[dIdx].yH;
         yL   = m_dailyCtx[dIdx].yL;
         yC   = m_dailyCtx[dIdx].yC;
         ppH  = m_dailyCtx[dIdx].ppH;
         ppL  = m_dailyCtx[dIdx].ppL;
         dAtr = m_dailyCtx[dIdx].dAtr;
         if(m_cfg.pdhPdlOn && intra && newD && dIdx > 0 && yH > 0.0 && yL > 0.0)
         {
            AddLiquidity(yH, true, "PDH", bar.time);
            AddLiquidity(yL, false, "PDL", bar.time);
         }
      }

      double pwH = 0.0, pwL = 0.0;
      if(wIdx >= 1)
      {
         pwH = m_weeklyRates[wIdx - 1].high;
         pwL = m_weeklyRates[wIdx - 1].low;
         if(m_cfg.pwhPwlOn && tfSec > 0 && tfSec <= 14400 && newW && pwH > 0.0 && pwL > 0.0)
         {
            AddLiquidity(pwH, true, "PWH", bar.time);
            AddLiquidity(pwL, false, "PWL", bar.time);
         }
      }

      // 3) 检查本根 K 线影线是否扫过未触发流动性
      int liqTotal = ArraySize(m_liqs);
      for(int i = 0; i < liqTotal; i++)
      {
         if(!m_liqs[i].taken)
         {
            bool swept = m_liqs[i].isHigh ? (bar.high > m_liqs[i].price) : (bar.low < m_liqs[i].price);
            if(swept)
            {
               m_liqs[i].taken       = true;
               m_liqs[i].takenTime   = bar.time;
               m_liqs[i].takenBarIdx = m_barIdx;
               if(m_liqs[i].isHigh)
                  m_lastHighSweepBarIdx = m_barIdx;
               else
                  m_lastLowSweepBarIdx = m_barIdx;
            }
         }
      }

      // 4) 纽约关键开盘价 (Midnight 00:00, 08:30, 09:30)，延续至纽约 17:00
      if(newNyDay || m_prevNyDate == 0)
      {
         m_got830 = false;
         m_got930 = false;
         m_moP    = 0.0;
         m_moActiveIdx   = -1;
         m_o830ActiveIdx = -1;
         m_o930ActiveIdx = -1;
         if(m_cfg.midnightOpenOn && intra && nySt.hour == 0)
         {
            m_moP = bar.open;
            AddOpenLine(bar.open, "Midnight open", bar.time, m_moActiveIdx);
         }
      }

      bool crossed830 = (!m_got830 && intra30 && nyMins >= 510 && nyMins < 570 && (newNyDay || m_prevNyDate == 0 || m_prevNyMins < 510));
      if(m_cfg.open0830On && crossed830)
      {
         m_got830 = true;
         AddOpenLine(bar.open, "08:30", bar.time, m_o830ActiveIdx);
      }

      bool crossed930 = (!m_got930 && intra30 && nyMins >= 570 && nyMins < 1020 && (newNyDay || m_prevNyDate == 0 || m_prevNyMins < 570));
      if(m_cfg.open0930On && crossed930)
      {
         m_got930 = true;
         AddOpenLine(bar.open, "09:30", bar.time, m_o930ActiveIdx);
      }

      if(nyMins < 1020)
      {
         if(m_moActiveIdx >= 0 && m_moActiveIdx < ArraySize(m_openLevels))
            m_openLevels[m_moActiveIdx].endTime = bar.time;
         if(m_o830ActiveIdx >= 0 && m_o830ActiveIdx < ArraySize(m_openLevels))
            m_openLevels[m_o830ActiveIdx].endTime = bar.time;
         if(m_o930ActiveIdx >= 0 && m_o930ActiveIdx < ArraySize(m_openLevels))
            m_openLevels[m_o930ActiveIdx].endTime = bar.time;
      }
      else
      {
         if(m_moActiveIdx >= 0 && m_moActiveIdx < ArraySize(m_openLevels))
            m_openLevels[m_moActiveIdx].extending = false;
         if(m_o830ActiveIdx >= 0 && m_o830ActiveIdx < ArraySize(m_openLevels))
            m_openLevels[m_o830ActiveIdx].extending = false;
         if(m_o930ActiveIdx >= 0 && m_o930ActiveIdx < ArraySize(m_openLevels))
            m_openLevels[m_o930ActiveIdx].extending = false;
      }

      m_prevNyDate = nyDate;
      m_prevNyMins = nyMins;

      // 5) Fair Value Gaps (FVG) 与反转缺口 (IFVG)
      if(pos >= 2 && atr14 > 0.0)
      {
         double h2 = m_rates[pos - 2].high;
         double l2 = m_rates[pos - 2].low;
         datetime t2 = m_rates[pos - 2].time;

         if(bar.low > h2 && (bar.low - h2) >= m_cfg.fvgMinAtr * atr14)
            AddFvg(t2, bar.time, bar.low, h2, true);
         if(bar.high < l2 && (l2 - bar.high) >= m_cfg.fvgMinAtr * atr14)
            AddFvg(t2, bar.time, l2, bar.high, false);
      }

      bool trackIfvg = (m_cfg.showIfvgs || m_cfg.entryMode == ICT_MODE_IFVG_BREAKOUT || m_cfg.entryMode == ICT_MODE_FVG_IFVG_PULLBACK);
      int fvgTotal = ArraySize(m_fvgs);
      for(int i = 0; i < fvgTotal; i++)
      {
         if(m_fvgs[i].state == 0)
         {
            bool inv    = m_fvgs[i].isBull ? (bar.close < m_fvgs[i].bot) : (bar.close > m_fvgs[i].top);
            bool filled = m_fvgs[i].isBull ? (bar.low <= m_fvgs[i].bot) : (bar.high >= m_fvgs[i].top);
            if(inv && trackIfvg)
            {
               m_fvgs[i].state  = 1;
               m_fvgs[i].invBar = m_barIdx;
               m_fvgs[i].traded = false;
            }
            else if(filled || inv)
            {
               m_fvgs[i].state   = 2;
               m_fvgs[i].endTime = bar.time;
            }
            else
            {
               m_fvgs[i].endTime = bar.time;
            }
         }
         else if(m_fvgs[i].state == 1)
         {
            bool back = m_fvgs[i].isBull ? (bar.close > m_fvgs[i].top) : (bar.close < m_fvgs[i].bot);
            if(back)
            {
               m_fvgs[i].state   = 2;
               m_fvgs[i].endTime = bar.time;
            }
            else
            {
               m_fvgs[i].endTime = bar.time;
            }
         }
      }

      // 6) 市场结构 (BOS / CHoCH + 摆动高低点 + 腿部极值)
      if(m_runLoTime == 0 || bar.low < m_runLo)
      {
         m_runLo       = bar.low;
         m_runLoBarIdx = m_barIdx;
         m_runLoTime   = bar.time;
      }
      if(m_runHiTime == 0 || bar.high > m_runHi)
      {
         m_runHi       = bar.high;
         m_runHiBarIdx = m_barIdx;
         m_runHiTime   = bar.time;
      }

      int pivCenter = -1;
      double pivVal = 0.0;
      int swLen = m_cfg.swingLength;

      if(CFtsMarketUtil::ConfirmPivotHigh(m_rates, pos, swLen, pivCenter, pivVal))
      {
         datetime pivT = m_rates[pivCenter].time;
         if(m_cfg.showStructure && m_cfg.labelSwings && m_lastShTime > 0)
            AddSwingLabel(pivT, pivVal, true, (pivVal > m_lastSh) ? "HH" : "LH");
         m_lastSh       = pivVal;
         m_lastShBarIdx = m_barIdx - swLen;
         m_lastShTime   = pivT;
         m_shOpen       = true;
         m_runHi        = pivVal;
         m_runHiBarIdx  = m_barIdx - swLen;
         m_runHiTime    = pivT;
      }

      if(CFtsMarketUtil::ConfirmPivotLow(m_rates, pos, swLen, pivCenter, pivVal))
      {
         datetime pivT = m_rates[pivCenter].time;
         if(m_cfg.showStructure && m_cfg.labelSwings && m_lastSlTime > 0)
            AddSwingLabel(pivT, pivVal, false, (pivVal > m_lastSl) ? "HL" : "LL");
         m_lastSl       = pivVal;
         m_lastSlBarIdx = m_barIdx - swLen;
         m_lastSlTime   = pivT;
         m_slOpen       = true;
         m_runLo        = pivVal;
         m_runLoBarIdx  = m_barIdx - swLen;
         m_runLoTime    = pivT;
      }

      if(m_legDir == 1)
         m_legHi = MathMax(m_legHi, bar.high);
      if(m_legDir == -1)
         m_legLo = MathMin(m_legLo, bar.low);

      if(m_shOpen && bar.close > m_lastSh)
      {
         string tag = (m_trend == -1) ? "CHoCH" : "BOS";
         m_trend               = 1;
         m_shOpen              = false;
         m_legDir              = 1;
         m_legLo               = m_runLo;
         m_legHi               = bar.high;
         m_legBarIdx           = m_runLoBarIdx;
         m_legStartTime        = m_runLoTime;
         m_lastBullBreakBarIdx = m_barIdx;
         if(m_cfg.showStructure)
            AddMsBreak(m_lastShTime, bar.time, m_lastSh, true, tag);
      }
      if(m_slOpen && bar.close < m_lastSl)
      {
         string tag = (m_trend == 1) ? "CHoCH" : "BOS";
         m_trend               = -1;
         m_slOpen              = false;
         m_legDir              = -1;
         m_legHi               = m_runHi;
         m_legLo               = bar.low;
         m_legBarIdx           = m_runHiBarIdx;
         m_legStartTime        = m_runHiTime;
         m_lastBearBreakBarIdx = m_barIdx;
         if(m_cfg.showStructure)
            AddMsBreak(m_lastSlTime, bar.time, m_lastSl, false, tag);
      }

      // 7) 刷新对外快照并在实盘/回测新闭盘 K 线上评估交易信号
      m_snapshot.Reset();
      m_snapshot.barTime      = bar.time;
      m_snapshot.closePrice   = bar.close;
      m_snapshot.atr14        = atr14;
      m_snapshot.dAtr         = dAtr;
      m_snapshot.dTr          = dTr;
      m_snapshot.yH           = yH;
      m_snapshot.yL           = yL;
      m_snapshot.yC           = yC;
      m_snapshot.ppH          = ppH;
      m_snapshot.ppL          = ppL;
      m_snapshot.pwH          = pwH;
      m_snapshot.pwL          = pwL;
      m_snapshot.moP          = m_moP;
      m_snapshot.trend        = m_trend;
      m_snapshot.legDir       = m_legDir;
      m_snapshot.legHi        = m_legHi;
      m_snapshot.legLo        = m_legLo;
      m_snapshot.legStartTime = m_legStartTime;
      m_snapshot.inKillzone   = anyKzActive;
      m_snapshot.activeKzName = activeKzNames;

      UpdateNearestLiquidity(bar.close, m_snapshot);

      if(emitSignal)
         EvaluateLiveSignal(bar, atr14, m_snapshot);

      m_lastProcessedBarTime = bar.time;
   }

   void TrimHistoryWindow(const int keepMax = 600)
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
   CFtsIctConceptsEngine()
   {
      ResetState();
   }

   void ResetState()
   {
      ArrayResize(m_dailyCtx, 0);
      ArrayResize(m_weeklyRates, 0);
      ArrayResize(m_rates, 0);
      ArrayResize(m_atr, 0);
      ArrayResize(m_kzBoxes, 0);
      ArrayResize(m_liqs, 0);
      ArrayResize(m_openLevels, 0);
      ArrayResize(m_fvgs, 0);
      ArrayResize(m_msBreaks, 0);
      ArrayResize(m_swLabels, 0);

      m_lastD1SyncTime       = 0;
      m_lastW1SyncTime       = 0;
      m_barIdx               = 0;
      m_lastProcessedBarTime = 0;
      m_nextId               = 0;
      m_prevNyDate           = 0;
      m_prevNyMins           = 0;
      m_prevDailyIdx         = -1;
      m_prevWeeklyIdx        = -1;

      m_moP                  = 0.0;
      m_got830               = false;
      m_got930               = false;
      m_moActiveIdx          = -1;
      m_o830ActiveIdx        = -1;
      m_o930ActiveIdx        = -1;

      m_lastSh               = 0.0;
      m_lastShBarIdx         = -1;
      m_lastShTime           = 0;
      m_shOpen               = false;
      m_lastSl               = 0.0;
      m_lastSlBarIdx         = -1;
      m_lastSlTime           = 0;
      m_slOpen               = false;
      m_trend                = 0;
      m_legHi                = 0.0;
      m_legLo                = 0.0;
      m_legBarIdx            = -1;
      m_legStartTime         = 0;
      m_legDir               = 0;
      m_runLo                = 0.0;
      m_runLoBarIdx          = -1;
      m_runLoTime            = 0;
      m_runHi                = 0.0;
      m_runHiBarIdx          = -1;
      m_runHiTime            = 0;

      m_lastHighSweepBarIdx  = -1;
      m_lastLowSweepBarIdx   = -1;
      m_lastBullBreakBarIdx  = -1;
      m_lastBearBreakBarIdx  = -1;
      m_lastSignalBarIdx     = -1;
      m_snapshot.Reset();
   }

   /// @brief 配置引擎并执行历史预热（不产生交易，仅初始化状态）。
   bool Initialize(const CFtsIctConceptsConfig &cfg)
   {
      ResetState();
      m_cfg = cfg;
      m_nyTime.Configure(m_cfg.tzMode, m_cfg.fallbackUtcOffsetHrs, m_cfg.fallbackUsDst);
      InitKillzones();

      BuildDailyHistory();
      BuildWeeklyHistory();

      MqlRates hist[];
      int copied = CFtsMarketUtil::CopyClosedRatesChrono(m_cfg.symbol, m_cfg.workTf, m_cfg.warmupBars, hist);
      if(copied < MathMax(50, m_cfg.swingLength * 2 + 5))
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

      TrimHistoryWindow(600);
      return(true);
   }

   /// @brief 检查是否有新近已收盘的 K 线，有则补齐并逐根推进状态机，返回最新快照。
   bool PollNewClosedBar(FtsIctSnapshot &snapshotOut)
   {
      datetime newestClosedTime = iTime(m_cfg.symbol, m_cfg.workTf, 1);
      if(newestClosedTime <= 0 || newestClosedTime <= m_lastProcessedBarTime)
         return(false);

      // 若还未初始化成功，重新尝试预热
      if(m_lastProcessedBarTime == 0)
      {
         if(!Initialize(m_cfg))
            return(false);
         snapshotOut = m_snapshot;
         return(true);
      }

      // 如跨日/跨周，先刷新零前视日线与周线上下文
      datetime curD1 = iTime(m_cfg.symbol, PERIOD_D1, 0);
      if(curD1 > 0 && ArraySize(m_dailyCtx) > 0 && curD1 > m_dailyCtx[ArraySize(m_dailyCtx) - 1].dayTime)
         BuildDailyHistory();
      datetime curW1 = iTime(m_cfg.symbol, PERIOD_W1, 0);
      if(curW1 > 0 && ArraySize(m_weeklyRates) > 0 && curW1 > m_weeklyRates[ArraySize(m_weeklyRates) - 1].time)
         BuildWeeklyHistory();

      MqlRates missed[];
      int copied = CFtsMarketUtil::CopyClosedRatesChrono(m_cfg.symbol, m_cfg.workTf, 200, missed);
      if(copied <= 0)
         return(false);

      // 找出所有 > m_lastProcessedBarTime 的新近闭盘 K 线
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

         bool isLastClosed = (k == newCount - 1);
         StepBar(n, isLastClosed);
      }

      TrimHistoryWindow(600);
      snapshotOut = m_snapshot;
      return(true);
   }

   /// @brief 获取只读快照以及各绘图层数据（供 Visuals 与单元测试访问）。
   const FtsIctSnapshot Snapshot() const { return(m_snapshot); }
   int KzBoxCount() const       { return(ArraySize(m_kzBoxes)); }
   FtsIctKzBox KzBoxAt(const int i) const { return(m_kzBoxes[i]); }
   int LiqCount() const         { return(ArraySize(m_liqs)); }
   FtsIctLiquidity LiqAt(const int i) const { return(m_liqs[i]); }
   int OpenCount() const        { return(ArraySize(m_openLevels)); }
   FtsIctOpenLevel OpenAt(const int i) const { return(m_openLevels[i]); }
   int FvgCount() const         { return(ArraySize(m_fvgs)); }
   FtsIctFvg FvgAt(const int i) const { return(m_fvgs[i]); }
   int MsBreakCount() const     { return(ArraySize(m_msBreaks)); }
   FtsIctMsBreak MsBreakAt(const int i) const { return(m_msBreaks[i]); }
   int SwingLabelCount() const  { return(ArraySize(m_swLabels)); }
   FtsIctSwingLabel SwingLabelAt(const int i) const { return(m_swLabels[i]); }
   int BarIndex() const         { return(m_barIdx); }
};

#endif // FTS_ICT_CONCEPTS_ENGINE_MQH
//+------------------------------------------------------------------+
