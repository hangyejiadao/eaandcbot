//+------------------------------------------------------------------+
//|                                                       Engine.mqh |
//|   FTS SMT Divergence 引擎：严格复刻 Pine v6 时间对齐与 SMT 状态  |
//+------------------------------------------------------------------+
#ifndef FTS_SMT_ENGINE_MQH
#define FTS_SMT_ENGINE_MQH

#property strict

#include "Config.mqh"
#include "../FtsIctTradingView/Common/FtsMarketUtil.mqh"

/// @brief FTS SMT Divergence 核心分析与信号引擎（零前视、按时间戳精确对齐对比品种）。
class CFtsSmtEngine
{
private:
   CFtsSmtConfig     m_cfg;
   CFtsNyTime        m_nyTime;
   int               m_sessStartMin;
   int               m_sessEndMin;

   MqlRates          m_rates[];
   FtsSmtPeerBar     m_peer[];
   double            m_atr[];
   int               m_barIdx;
   datetime          m_lastProcessedBarTime;
   int               m_nextId;
   int               m_lastSignalBarIdx;

   FtsSmtLevel       m_hiL[];
   FtsSmtLevel       m_loL[];
   FtsSmtDrawing     m_allS[];

   int               m_sessN;
   datetime          m_prevDayBucket;

   double            m_shP;
   int               m_shB;
   datetime          m_shT;
   bool              m_shBroken;
   double            m_slP;
   int               m_slB;
   datetime          m_slT;
   bool              m_slBroken;

   // MSS 确认模式的二次确认状态（最新未关闭 SMT）
   int               m_pendingBullSmtBarIdx;
   int               m_pendingBullSmtId;
   double            m_pendingBullSwPrice;
   int               m_pendingBearSmtBarIdx;
   int               m_pendingBearSmtId;
   double            m_pendingBearSwPrice;

   FtsSmtSnapshot    m_snapshot;

   int AllocId()
   {
      m_nextId++;
      return(m_nextId);
   }

   static datetime GetDayBucket(const datetime t)
   {
      return((datetime)((long)t - ((long)t % 86400)));
   }

   static bool TakesLevel(const bool bull, const double x, const double lvl)
   {
      return(bull ? (x < lvl) : (x > lvl));
   }

   static bool IsOutermost(const bool bull, const double a, const double b)
   {
      return(bull ? (a < b) : (a > b));
   }

   /// @brief 判断候选 SMT 是否优于当前最佳候选（结构腿 > 仅本图表扫 > 更外侧价格）。
   static bool IsBetterCandidate(const FtsSmtLevel &cand,
                                 const int kind,
                                 const FtsSmtLevel &best,
                                 const int bestK,
                                 const bool bull)
   {
      if(bestK == 0)
         return(true);
      if(cand.leg != best.leg)
         return(cand.leg);
      if(kind != bestK)
         return(kind == 1);
      return(IsOutermost(bull, cand.p, best.p));
   }

   int FindDrawingIndexById(const int id) const
   {
      if(id <= 0)
         return(-1);
      int n = ArraySize(m_allS);
      for(int i = 0; i < n; i++)
      {
         if(m_allS[i].id == id)
            return(i);
      }
      return(-1);
   }

   void PurgeGoneDrawings()
   {
      for(int i = ArraySize(m_allS) - 1; i >= 0; i--)
      {
         if(m_allS[i].gone)
         {
            int n = ArraySize(m_allS);
            for(int j = i + 1; j < n; j++) m_allS[j - 1] = m_allS[j];
            ArrayResize(m_allS, n - 1);
         }
      }
   }

   void CloseDrawing(const int smtId, const string why)
   {
      int idx = FindDrawingIndexById(smtId);
      if(idx < 0)
         return;
      if(m_allS[idx].active && !m_allS[idx].gone)
      {
         m_allS[idx].active = false;
         if(m_cfg.hideClosedSmts)
            m_allS[idx].gone = true;
         else
            m_allS[idx].tip += "\n" + why;

         if(smtId == m_pendingBullSmtId) m_pendingBullSmtId = -1;
         if(smtId == m_pendingBearSmtId) m_pendingBearSmtId = -1;
      }
   }

   static void RemoveLevelAt(FtsSmtLevel &lv[], const int idx)
   {
      int n = ArraySize(lv);
      if(idx < 0 || idx >= n)
         return;
      for(int i = idx + 1; i < n; i++)
         lv[i - 1] = lv[i];
      ArrayResize(lv, n - 1);
   }

   /// @brief 等价 Pine f_addLvl：添加待监控高/低点，超过 MAXLV 优先淘汰非结构摆动点。
   void AddLevel(FtsSmtLevel &lv[],
                 const double p,
                 const int b,
                 const datetime t,
                 const double o,
                 const datetime breakTime,
                 const bool leg)
   {
      int n = ArraySize(lv);
      for(int i = 0; i < n; i++)
      {
         if(lv[i].b == b && lv[i].leg == leg)
            return;
      }

      ArrayResize(lv, n + 1);
      lv[n].p       = p;
      lv[n].b       = b;
      lv[n].t       = t;
      lv[n].o       = o;
      lv[n].bt      = breakTime;
      lv[n].cExt    = 0.0;
      lv[n].hasCExt = false;
      lv[n].oExt    = 0.0;
      lv[n].hasOExt = false;
      lv[n].cTook   = false;
      lv[n].oTook   = false;
      lv[n].smtId   = -1;
      lv[n].sn      = m_sessN;
      lv[n].bb      = m_barIdx;
      lv[n].leg     = leg;

      if(ArraySize(lv) > FTS_SMT_MAXLV)
      {
         int dropIdx = 0;
         for(int j = 0; j < ArraySize(lv); j++)
         {
            if(!lv[j].leg)
            {
               dropIdx = j;
               break;
            }
         }
         int smtId = lv[dropIdx].smtId;
         RemoveLevelAt(lv, dropIdx);
         CloseDrawing(smtId, "Expired (overflow)");
      }
   }

   /// @brief 等价 Pine f_side：更新单侧监控点并筛选新产生与刚关闭的 SMT。
   void ProcessSide(FtsSmtLevel &lv[],
                    const bool bull,
                    const datetime barTime,
                    const double cX,
                    const double oX,
                    bool &foundNewOut,
                    FtsSmtLevel &bestOut,
                    int &bestKindOut,
                    int &bestLvlArrayIdxOut,
                    bool &closedAnyOut)
   {
      foundNewOut        = false;
      bestKindOut        = 0;
      bestLvlArrayIdxOut = -1;
      closedAnyOut       = false;

      // 因为循环中可能会删元素，先用持久化 id 或在末尾用 b+leg 重定位
      int bestBar = -1;
      bool bestLeg = false;

      int i = ArraySize(lv) - 1;
      while(i >= 0)
      {
         bool drop = false;
         if((m_sessN - lv[i].sn) > FTS_SMT_SESS && (m_barIdx - lv[i].bb) > FTS_SMT_MINB)
         {
            if(lv[i].smtId > 0)
            {
               CloseDrawing(lv[i].smtId, "Expired (2 sessions passed)");
               closedAnyOut = true;
            }
            drop = true;
         }
         else
         {
            lv[i].cExt    = (!lv[i].hasCExt) ? cX : (bull ? MathMin(lv[i].cExt, cX) : MathMax(lv[i].cExt, cX));
            lv[i].hasCExt = true;
            lv[i].oExt    = (!lv[i].hasOExt) ? oX : (bull ? MathMin(lv[i].oExt, oX) : MathMax(lv[i].oExt, oX));
            lv[i].hasOExt = true;

            bool nC = (!lv[i].cTook && TakesLevel(bull, cX, lv[i].p));
            bool nO = (!lv[i].oTook && TakesLevel(bull, oX, lv[i].o));

            if(nC && nO)
            {
               drop = true; // 两市场同 K 线同时突破，不构成背离
            }
            else if(nC)
            {
               lv[i].cTook = true;
               if(lv[i].oTook)
               {
                  if(lv[i].smtId > 0)
                  {
                     CloseDrawing(lv[i].smtId, m_cfg.symbol + " caught up at " + TimeToString(barTime, TIME_DATE | TIME_MINUTES));
                     closedAnyOut = true;
                  }
                  drop = true;
               }
               else if(IsBetterCandidate(lv[i], 1, bestOut, bestKindOut, bull))
               {
                  bestOut     = lv[i];
                  bestKindOut = 1;
                  bestBar     = lv[i].b;
                  bestLeg     = lv[i].leg;
                  foundNewOut = true;
               }
            }
            else if(nO)
            {
               lv[i].oTook = true;
               if(lv[i].cTook)
               {
                  if(lv[i].smtId > 0)
                  {
                     CloseDrawing(lv[i].smtId, m_cfg.compareSymbol + " caught up at " + TimeToString(barTime, TIME_DATE | TIME_MINUTES));
                     closedAnyOut = true;
                  }
                  drop = true;
               }
               else if(IsBetterCandidate(lv[i], 2, bestOut, bestKindOut, bull))
               {
                  bestOut     = lv[i];
                  bestKindOut = 2;
                  bestBar     = lv[i].b;
                  bestLeg     = lv[i].leg;
                  foundNewOut = true;
               }
            }
         }

         if(drop)
            RemoveLevelAt(lv, i);
         i--;
      }

      if(foundNewOut)
      {
         for(int k = 0; k < ArraySize(lv); k++)
         {
            if(lv[k].b == bestBar && lv[k].leg == bestLeg)
            {
               bestLvlArrayIdxOut = k;
               break;
            }
         }
         if(bestLvlArrayIdxOut < 0)
            foundNewOut = false;
      }
   }

   /// @brief 创建 SMT 绘图记录并绑定回对应的 Level。
   int MakeDrawing(FtsSmtLevel &lv[],
                   const int lvlIdx,
                   const int kind,
                   const bool bull,
                   const datetime barTime,
                   const double cX,
                   const double oX)
   {
      int id = AllocId();
      color col = bull ? m_cfg.bullColor : m_cfg.bearColor;
      string side = bull ? "low" : "high";
      string tip = StringFormat("%s SMT (k=%d) | %s %.5f vs %s %.5f",
                                bull ? "Bullish" : "Bearish", kind,
                                m_cfg.symbol, (kind == 1 ? cX : lv[lvlIdx].p),
                                m_cfg.compareSymbol, (kind == 2 ? oX : lv[lvlIdx].o));

      int n = ArraySize(m_allS);
      ArrayResize(m_allS, n + 1);
      m_allS[n].id         = id;
      m_allS[n].startTime  = lv[lvlIdx].t;
      m_allS[n].startPrice = lv[lvlIdx].p;
      m_allS[n].endTime    = barTime;
      m_allS[n].endPrice   = cX;
      m_allS[n].bull       = bull;
      m_allS[n].col        = col;
      m_allS[n].active     = true;
      m_allS[n].gone       = false;
      m_allS[n].tip        = tip;

      lv[lvlIdx].smtId = id;
      PurgeGoneDrawings();

      while(ArraySize(m_allS) > m_cfg.showSmtKeepN)
      {
         int total = ArraySize(m_allS);
         for(int i = 1; i < total; i++) m_allS[i - 1] = m_allS[i];
         ArrayResize(m_allS, total - 1);
      }
      return(id);
   }

   static bool KindAllowed(const int kind, const ENUM_SMT_KIND_FILTER filter)
   {
      if(filter == SMT_KIND_CHART_SWEPT) return(kind == 1);
      if(filter == SMT_KIND_PEER_SWEPT)  return(kind == 2);
      return(true);
   }

   void ComputeSlTp(const bool isBuy,
                    const double closePrice,
                    const double extremeRef,
                    const double atr,
                    double &slOut,
                    double &tpOut) const
   {
      double point   = SymbolInfoDouble(m_cfg.symbol, SYMBOL_POINT);
      double safeAtr = (atr > point * 5.0) ? atr : (point * 50.0);
      double slDist  = 0.0;

      if(m_cfg.slMode == SMT_SL_FIXED_POINTS)
      {
         slDist = m_cfg.slFixedPoints * point;
         slOut  = isBuy ? (closePrice - slDist) : (closePrice + slDist);
      }
      else if(m_cfg.slMode == SMT_SL_ATR_MULT)
      {
         slDist = m_cfg.slAtrMult * safeAtr;
         slOut  = isBuy ? (closePrice - slDist) : (closePrice + slDist);
      }
      else
      {
         double buf = m_cfg.slBufferAtrMult * safeAtr;
         slOut  = isBuy ? (extremeRef - buf) : (extremeRef + buf);
         slDist = MathAbs(closePrice - slOut);
      }

      double minDist = MathMax(0.35 * safeAtr, point * 20.0);
      if((isBuy && slOut >= closePrice) || (!isBuy && slOut <= closePrice) || slDist < minDist)
      {
         slDist = m_cfg.slAtrMult * safeAtr;
         slOut  = isBuy ? (closePrice - slDist) : (closePrice + slDist);
      }

      if(m_cfg.tpMode == SMT_TP_FIXED_PTS)
         tpOut = isBuy ? (closePrice + m_cfg.tpFixedPoints * point) : (closePrice - m_cfg.tpFixedPoints * point);
      else if(m_cfg.tpMode == SMT_TP_ATR_MULT)
         tpOut = isBuy ? (closePrice + m_cfg.tpAtrMult * safeAtr) : (closePrice - m_cfg.tpAtrMult * safeAtr);
      else
         tpOut = isBuy ? (closePrice + m_cfg.tpRiskReward * slDist) : (closePrice - m_cfg.tpRiskReward * slDist);
   }

   void EvaluateLiveSignal(const MqlRates &bar,
                           const double atr,
                           const bool brokeBullStruct,
                           const bool brokeBearStruct,
                           FtsSmtSnapshot &snap)
   {
      if(!snap.inSession)
         return;
      if(m_lastSignalBarIdx > 0 && (m_barIdx - m_lastSignalBarIdx) < m_cfg.cooldownBars)
         return;

      if(m_cfg.entryMode == SMT_ENTRY_DIRECT_CONFIRM)
      {
         if(snap.hasNewBullSmt && m_cfg.allowBuy && KindAllowed(snap.newBullKind, m_cfg.kindFilter))
         {
            bool okCandle = (!m_cfg.requireRejectCandle || bar.close > bar.open);
            if(okCandle)
            {
               m_lastSignalBarIdx = m_barIdx;
               snap.signalDir     = 1;
               snap.signalReason  = StringFormat("SMT_Buy_Direct_k%d", snap.newBullKind);
               ComputeSlTp(true, bar.close, bar.low, atr, snap.slHint, snap.tpHint);
               return;
            }
         }
         if(snap.hasNewBearSmt && m_cfg.allowSell && KindAllowed(snap.newBearKind, m_cfg.kindFilter))
         {
            bool okCandle = (!m_cfg.requireRejectCandle || bar.close < bar.open);
            if(okCandle)
            {
               m_lastSignalBarIdx = m_barIdx;
               snap.signalDir     = -1;
               snap.signalReason  = StringFormat("SMT_Sell_Direct_k%d", snap.newBearKind);
               ComputeSlTp(false, bar.close, bar.high, atr, snap.slHint, snap.tpHint);
               return;
            }
         }
         return;
      }

      // 模式 1：SMT 打开窗口内，主品种随后出现收盘突破前摆动点的 MSS 确认入场
      if(brokeBullStruct && m_cfg.allowBuy && m_pendingBullSmtId > 0 &&
         (m_barIdx - m_pendingBullSmtBarIdx) <= m_cfg.mssConfirmWindowBars)
      {
         int drawIdx = FindDrawingIndexById(m_pendingBullSmtId);
         if(drawIdx >= 0 && m_allS[drawIdx].active)
         {
            m_pendingBullSmtId = -1;
            m_lastSignalBarIdx = m_barIdx;
            snap.signalDir     = 1;
            snap.signalReason  = "SMT_Buy_MSS";
            ComputeSlTp(true, bar.close, MathMin(m_pendingBullSwPrice, bar.low), atr, snap.slHint, snap.tpHint);
            return;
         }
      }

      if(brokeBearStruct && m_cfg.allowSell && m_pendingBearSmtId > 0 &&
         (m_barIdx - m_pendingBearSmtBarIdx) <= m_cfg.mssConfirmWindowBars)
      {
         int drawIdx = FindDrawingIndexById(m_pendingBearSmtId);
         if(drawIdx >= 0 && m_allS[drawIdx].active)
         {
            m_pendingBearSmtId = -1;
            m_lastSignalBarIdx = m_barIdx;
            snap.signalDir     = -1;
            snap.signalReason  = "SMT_Sell_MSS";
            ComputeSlTp(false, bar.close, MathMax(m_pendingBearSwPrice, bar.high), atr, snap.slHint, snap.tpHint);
            return;
         }
      }
   }

   /// @brief 按顺序推进单根主品种已收盘 K 线（与 Pine barstate.isconfirmed 对齐）。
   void StepBar(const int pos, const bool emitSignal)
   {
      const MqlRates bar      = m_rates[pos];
      const FtsSmtPeerBar peer = m_peer[pos];
      double atr14 = m_atr[pos];
      m_barIdx++;

      datetime dayBucket = GetDayBucket(bar.time);
      if(m_prevDayBucket == 0 || dayBucket != m_prevDayBucket)
      {
         if(m_prevDayBucket != 0)
            m_sessN++;
         m_prevDayBucket = dayBucket;
      }

      int pivC = -1;
      double pv = 0.0;
      bool hasPh = CFtsMarketUtil::ConfirmPivotHigh(m_rates, pos, m_cfg.swingLength, pivC, pv);
      double phVal = hasPh ? pv : 0.0;
      datetime phTime = hasPh ? m_rates[pivC].time : 0;

      bool hasPl = CFtsMarketUtil::ConfirmPivotLow(m_rates, pos, m_cfg.swingLength, pivC, pv);
      double plVal = hasPl ? pv : 0.0;
      datetime plTime = hasPl ? m_rates[pivC].time : 0;

      // 对比品种在 2*swLen + 1 窗口上的高/低极值
      bool hasOWinH = false, hasOWinL = false;
      double oWinH = 0.0, oWinL = 0.0;
      int winStart = MathMax(0, pos - 2 * m_cfg.swingLength);
      for(int w = winStart; w <= pos; w++)
      {
         if(!m_peer[w].valid) continue;
         if(!hasOWinH || m_peer[w].high > oWinH) { oWinH = m_peer[w].high; hasOWinH = true; }
         if(!hasOWinL || m_peer[w].low  < oWinL) { oWinL = m_peer[w].low;  hasOWinL = true; }
      }

      bool newBullSmt = false, newBearSmt = false;
      int newBullK = 0, newBearK = 0;
      bool closedBull = false, closedBear = false;
      bool brokeBullStruct = false, brokeBearStruct = false;

      if(peer.valid)
      {
         FtsSmtLevel bestH, bestL;
         ZeroMemory(bestH);
         ZeroMemory(bestL);
         int kH = 0, kL = 0, idxH = -1, idxL = -1;

         ProcessSide(m_hiL, false, bar.time, bar.high, peer.high,
                     newBearSmt, bestH, kH, idxH, closedBear);
         if(newBearSmt && idxH >= 0)
         {
            int id = MakeDrawing(m_hiL, idxH, kH, false, bar.time, bar.high, peer.high);
            newBearK = kH;
            if(KindAllowed(kH, m_cfg.kindFilter))
            {
               m_pendingBearSmtBarIdx = m_barIdx;
               m_pendingBearSmtId     = id;
               m_pendingBearSwPrice   = MathMax(bestH.p, bar.high);
            }
         }

         ProcessSide(m_loL, true, bar.time, bar.low, peer.low,
                     newBullSmt, bestL, kL, idxL, closedBull);
         if(newBullSmt && idxL >= 0)
         {
            int id = MakeDrawing(m_loL, idxL, kL, true, bar.time, bar.low, peer.low);
            newBullK = kL;
            if(KindAllowed(kL, m_cfg.kindFilter))
            {
               m_pendingBullSmtBarIdx = m_barIdx;
               m_pendingBullSmtId     = id;
               m_pendingBullSwPrice   = MathMin(bestL.p, bar.low);
            }
         }

         PurgeGoneDrawings();

         // 结构低点被实体收破 -> 产生结构高点 (leg high)
         if(!m_slBroken && m_slB > 0 && bar.close < m_slP)
         {
            m_slBroken = true;
            brokeBearStruct = true;
            int n = m_barIdx - m_slB;
            if(n >= 1 && n <= FTS_SMT_MAXLEG && n <= pos)
            {
               bool hasBest = false, hasO = false;
               double best = 0.0, oVal = 0.0;
               int kb = 0;
               for(int k = 0; k < n; k++)
               {
                  int rk = pos - k;
                  if(rk < 0) break;
                  if(!hasBest || m_rates[rk].high > best)
                  {
                     best = m_rates[rk].high;
                     kb = k;
                     hasBest = true;
                  }
                  if(m_peer[rk].valid)
                  {
                     oVal = (!hasO) ? m_peer[rk].high : MathMax(oVal, m_peer[rk].high);
                     hasO = true;
                  }
               }
               if(hasBest && hasO && (pos - kb) >= 0)
                  AddLevel(m_hiL, best, m_barIdx - kb, m_rates[pos - kb].time, oVal, bar.time, true);
            }
         }

         // 结构高点被实体突破 -> 产生结构低点 (leg low)
         if(!m_shBroken && m_shB > 0 && bar.close > m_shP)
         {
            m_shBroken = true;
            brokeBullStruct = true;
            int n = m_barIdx - m_shB;
            if(n >= 1 && n <= FTS_SMT_MAXLEG && n <= pos)
            {
               bool hasBest = false, hasO = false;
               double best = 0.0, oVal = 0.0;
               int kb = 0;
               for(int k = 0; k < n; k++)
               {
                  int rk = pos - k;
                  if(rk < 0) break;
                  if(!hasBest || m_rates[rk].low < best)
                  {
                     best = m_rates[rk].low;
                     kb = k;
                     hasBest = true;
                  }
                  if(m_peer[rk].valid)
                  {
                     oVal = (!hasO) ? m_peer[rk].low : MathMin(oVal, m_peer[rk].low);
                     hasO = true;
                  }
               }
               if(hasBest && hasO && (pos - kb) >= 0)
                  AddLevel(m_loL, best, m_barIdx - kb, m_rates[pos - kb].time, oVal, bar.time, true);
            }
         }
      }

      if(hasPh)
      {
         if(m_cfg.swingMode == SMT_SWINGS_ALL && hasOWinH)
            AddLevel(m_hiL, phVal, m_barIdx - m_cfg.swingLength, phTime, oWinH, bar.time, false);
         m_shP      = phVal;
         m_shB      = m_barIdx - m_cfg.swingLength;
         m_shT      = phTime;
         m_shBroken = false;
      }
      if(hasPl)
      {
         if(m_cfg.swingMode == SMT_SWINGS_ALL && hasOWinL)
            AddLevel(m_loL, plVal, m_barIdx - m_cfg.swingLength, plTime, oWinL, bar.time, false);
         m_slP      = plVal;
         m_slB      = m_barIdx - m_cfg.swingLength;
         m_slT      = plTime;
         m_slBroken = false;
      }

      int actCnt = 0;
      for(int i = 0; i < ArraySize(m_allS); i++)
         if(m_allS[i].active && !m_allS[i].gone) actCnt++;

      bool inSess = true;
      if(m_cfg.useNySessionFilter)
      {
         MqlDateTime nySt;
         int nyD = 0, nyM = 0;
         m_nyTime.GetNyInfo(bar.time, nySt, nyD, nyM);
         inSess = CFtsNyTime::IsInSessionMinutes(nyM, m_sessStartMin, m_sessEndMin);
      }

      m_snapshot.Reset();
      m_snapshot.hasNewBullSmt  = newBullSmt;
      m_snapshot.hasNewBearSmt  = newBearSmt;
      m_snapshot.newBullKind    = newBullK;
      m_snapshot.newBearKind    = newBearK;
      m_snapshot.closedBullSmt  = closedBull;
      m_snapshot.closedBearSmt  = closedBear;
      m_snapshot.barTime        = bar.time;
      m_snapshot.closePrice     = bar.close;
      m_snapshot.atr14          = atr14;
      m_snapshot.peerAligned    = peer.valid;
      m_snapshot.peerHigh       = peer.valid ? peer.high : 0.0;
      m_snapshot.peerLow        = peer.valid ? peer.low  : 0.0;
      m_snapshot.watchedHighs   = ArraySize(m_hiL);
      m_snapshot.watchedLows    = ArraySize(m_loL);
      m_snapshot.activeSmtCount = actCnt;
      m_snapshot.inSession      = inSess;

      if(emitSignal)
         EvaluateLiveSignal(bar, atr14, brokeBullStruct, brokeBearStruct, m_snapshot);

      m_lastProcessedBarTime = bar.time;
   }

   /// @brief 为已复制的主品种历史数组按时间戳严格精确对齐对比品种高/低值。
   static void AlignPeerBars(const MqlRates &mainRates[],
                             const int count,
                             const string peerSymbol,
                             const ENUM_TIMEFRAMES tf,
                             FtsSmtPeerBar &peerOut[])
   {
      ArrayResize(peerOut, count);
      for(int i = 0; i < count; i++)
      {
         peerOut[i].valid = false;
         peerOut[i].high  = 0.0;
         peerOut[i].low   = 0.0;
      }
      if(count <= 0)
         return;

      MqlRates peerHist[];
      // 从 shift=0 拷贝并按精确开盘时间戳匹配，避免对比品种尚未跳出新柱第一笔 Tick 时漏掉刚收盘K线。
      int pCount = CFtsMarketUtil::CopyClosedRatesChrono(peerSymbol, tf, count + 250, peerHist, 0);
      if(pCount <= 0)
         return;

      int pIdx = 0;
      for(int i = 0; i < count; i++)
      {
         datetime t = mainRates[i].time;
         while(pIdx < pCount && peerHist[pIdx].time < t)
            pIdx++;
         if(pIdx < pCount && peerHist[pIdx].time == t)
         {
            peerOut[i].valid = true;
            peerOut[i].high  = peerHist[pIdx].high;
            peerOut[i].low   = peerHist[pIdx].low;
         }
      }
   }

   void TrimHistoryWindow(const int keepMax = 650)
   {
      int total = ArraySize(m_rates);
      if(total <= keepMax)
         return;
      int drop = total - keepMax;
      for(int i = drop; i < total; i++)
      {
         m_rates[i - drop] = m_rates[i];
         m_peer[i - drop]  = m_peer[i];
         m_atr[i - drop]   = m_atr[i];
      }
      ArrayResize(m_rates, keepMax);
      ArrayResize(m_peer, keepMax);
      ArrayResize(m_atr, keepMax);
   }

public:
   CFtsSmtEngine()
   {
      ResetState();
   }

   void ResetState()
   {
      ArrayResize(m_rates, 0);
      ArrayResize(m_peer, 0);
      ArrayResize(m_atr, 0);
      ArrayResize(m_hiL, 0);
      ArrayResize(m_loL, 0);
      ArrayResize(m_allS, 0);

      m_barIdx               = 0;
      m_lastProcessedBarTime = 0;
      m_nextId               = 0;
      m_lastSignalBarIdx     = -1;
      m_sessStartMin         = 0;
      m_sessEndMin           = 0;
      m_sessN                = 0;
      m_prevDayBucket        = 0;
      m_shP                  = 0.0;
      m_shB                  = 0;
      m_shT                  = 0;
      m_shBroken             = true;
      m_slP                  = 0.0;
      m_slB                  = 0;
      m_slT                  = 0;
      m_slBroken             = true;
      m_pendingBullSmtBarIdx = -1;
      m_pendingBullSmtId     = -1;
      m_pendingBullSwPrice   = 0.0;
      m_pendingBearSmtBarIdx = -1;
      m_pendingBearSmtId     = -1;
      m_pendingBearSwPrice   = 0.0;
      m_snapshot.Reset();
   }

   bool Initialize(const CFtsSmtConfig &cfg)
   {
      ResetState();
      m_cfg = cfg;
      m_nyTime.Configure(m_cfg.tzMode, m_cfg.fallbackUtcOffsetHrs, m_cfg.fallbackUsDst);
      if(m_cfg.useNySessionFilter)
         CFtsNyTime::ParseSessionRange(m_cfg.tradeSessionNy, m_sessStartMin, m_sessEndMin);

      MqlRates hist[];
      int copied = CFtsMarketUtil::CopyClosedRatesChrono(m_cfg.symbol, m_cfg.workTf, m_cfg.warmupBars, hist);
      if(copied < MathMax(60, m_cfg.swingLength * 2 + 10))
         return(false);

      FtsSmtPeerBar peerAligned[];
      AlignPeerBars(hist, copied, m_cfg.compareSymbol, m_cfg.workTf, peerAligned);

      double histAtr[];
      CFtsMarketUtil::BuildAtrSeries(hist, copied, 14, histAtr);

      ArrayResize(m_rates, copied);
      ArrayResize(m_peer, copied);
      ArrayResize(m_atr, copied);
      for(int i = 0; i < copied; i++)
      {
         m_rates[i] = hist[i];
         m_peer[i]  = peerAligned[i];
         m_atr[i]   = histAtr[i];
         StepBar(i, false);
      }

      TrimHistoryWindow(650);
      return(true);
   }

   bool PollNewClosedBar(FtsSmtSnapshot &snapshotOut)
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
      FtsSmtPeerBar missedPeer[];
      AlignPeerBars(missed, copied, m_cfg.compareSymbol, m_cfg.workTf, missedPeer);

      for(int k = 0; k < newCount; k++)
      {
         int srcIdx = firstNew + k;
         int n = ArraySize(m_rates);
         if(n <= 0)
            return(false);
         MqlRates curBar = missed[srcIdx];
         double nextAtr = CFtsMarketUtil::StepWilderAtr(m_rates[n - 1], curBar, m_atr[n - 1], 14);
         ArrayResize(m_rates, n + 1);
         ArrayResize(m_peer, n + 1);
         ArrayResize(m_atr, n + 1);
         m_rates[n] = curBar;
         m_peer[n]  = missedPeer[srcIdx];
         m_atr[n]   = nextAtr;

         StepBar(n, (k == newCount - 1));
      }

      TrimHistoryWindow(650);
      snapshotOut = m_snapshot;
      return(true);
   }

   FtsSmtSnapshot Snapshot() const         { return(m_snapshot); }
   int DrawingCount() const                { return(ArraySize(m_allS)); }
   FtsSmtDrawing DrawingAt(const int i) const { return(m_allS[i]); }
   int BarIndex() const                    { return(m_barIdx); }
};

#endif // FTS_SMT_ENGINE_MQH
//+------------------------------------------------------------------+
