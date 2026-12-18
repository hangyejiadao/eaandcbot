//+------------------------------------------------------------------+
//|                                                      Visuals.mqh |
//|     FTS ICT Concepts 图表渲染与 Daily Bias 上下文信息面板        |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_CONCEPTS_VISUALS_MQH
#define FTS_ICT_CONCEPTS_VISUALS_MQH

#property strict

#include "Engine.mqh"

/// @brief 负责将引擎中的 Killzones、流动性、开盘价、FVG/IFVG、结构与 Daily Bias 面板绘制到主图表。
class CFtsIctConceptsVisuals
{
private:
   CFtsChartDrawer m_drawer;

   string FormatPrice(const string symbol, const double price) const
   {
      if(price <= 0.0)
         return("—");
      int digits = (int)SymbolInfoInteger(symbol, SYMBOL_DIGITS);
      return(DoubleToString(price, digits));
   }

public:
   void Configure(const CFtsIctConceptsConfig &cfg)
   {
      m_drawer.Configure("FTS_ICT_", cfg.drawOnChart, 0);
      m_drawer.ClearAll();
   }

   void Shutdown()
   {
      m_drawer.ClearAll();
   }

   /// @brief 根据引擎最新快照刷新全部图标对象与面板。
   void Render(const CFtsIctConceptsConfig &cfg, const CFtsIctConceptsEngine &engine)
   {
      if(!m_drawer.IsEnabled())
         return;

      FtsIctSnapshot snap = engine.Snapshot();
      int barSec = MathMax(PeriodSeconds(cfg.workTf), 60);
      datetime rightEdge = snap.barTime + (datetime)(barSec * 8);
      int digits = (int)SymbolInfoInteger(cfg.symbol, SYMBOL_DIGITS);

      // 重绘动态图形层（已收盘 K 线周期性触发，保证无遗留失效对象）
      m_drawer.ClearByTag("KZ_");
      m_drawer.ClearByTag("LIQ_");
      m_drawer.ClearByTag("OP_");
      m_drawer.ClearByTag("FVG_");
      m_drawer.ClearByTag("MS_");
      m_drawer.ClearByTag("SW_");
      m_drawer.ClearByTag("PD_");

      // 1. Killzones
      if(cfg.showKillzones)
      {
         int kzCount = engine.KzBoxCount();
         for(int i = 0; i < kzCount; i++)
         {
            FtsIctKzBox kb = engine.KzBoxAt(i);
            string id = "KZ_" + IntegerToString(kb.id);
            m_drawer.UpsertRectangle(id, kb.startTime, kb.high, kb.endTime + barSec, kb.low,
                                     kb.col, true, false, STYLE_SOLID, 1, kb.name, true);
            m_drawer.UpsertText(id + "_T", kb.startTime, kb.high, kb.name, kb.col, 8, ANCHOR_LEFT_UPPER);
         }
      }

      // 2. 流动性水平
      int liqCount = engine.LiqCount();
      for(int i = 0; i < liqCount; i++)
      {
         FtsIctLiquidity l = engine.LiqAt(i);
         if(l.taken && cfg.takenStyle == ICT_TAKEN_HIDE)
            continue;

         string id = "LIQ_" + IntegerToString(l.id);
         if(!l.taken)
         {
            bool far = (cfg.liqHideFarAtr > 0.0 && snap.dAtr > 0.0 &&
                        MathAbs(l.price - snap.closePrice) > cfg.liqHideFarAtr * snap.dAtr);
            if(far)
               continue;

            m_drawer.UpsertTrendLine(id, l.startTime, l.price, rightEdge, l.price,
                                     cfg.liqColor, STYLE_SOLID, 1, true);
            m_drawer.UpsertText(id + "_T", snap.barTime + barSec * 3, l.price,
                                l.name + " " + DoubleToString(l.price, digits),
                                cfg.liqColor, 8, ANCHOR_LEFT);
         }
         else
         {
            m_drawer.UpsertTrendLine(id, l.startTime, l.price, l.takenTime, l.price,
                                     cfg.liqColor, STYLE_DOT, 1, false);
         }
      }

      // 3. 纽约开盘价线
      int opCount = engine.OpenCount();
      for(int i = 0; i < opCount; i++)
      {
         FtsIctOpenLevel ol = engine.OpenAt(i);
         string id = "OP_" + IntegerToString(ol.id);
         datetime endT = (ol.endTime > ol.startTime) ? ol.endTime : (ol.startTime + barSec);
         m_drawer.UpsertTrendLine(id, ol.startTime, ol.price, endT, ol.price,
                                  cfg.openColor, STYLE_DASH, 1, false);
         m_drawer.UpsertText(id + "_T", ol.startTime, ol.price, ol.name, cfg.openColor, 8, ANCHOR_LEFT_LOWER);
      }

      // 4. FVG / IFVG
      int fvgCount = engine.FvgCount();
      for(int i = 0; i < fvgCount; i++)
      {
         FtsIctFvg f = engine.FvgAt(i);
         if(f.state == 0 && !cfg.showFvgs) continue;
         if(f.state == 1 && (!cfg.showFvgs || !cfg.showIfvgs)) continue;
         if(f.state == 2 && !cfg.showFvgs) continue;

         bool rayR = (f.state != 2);
         color c = (f.state == 1) ? cfg.fvgInvColor : (f.isBull ? cfg.fvgBullColor : cfg.fvgBearColor);
         string tagText = (f.state == 1) ? "IFVG" : "FVG";
         datetime t2 = rayR ? rightEdge : MathMax(f.endTime, f.startTime + barSec);

         string id = "FVG_" + IntegerToString(f.id);
         m_drawer.UpsertRectangle(id, f.startTime, f.top, t2, f.bot, c, true, rayR, STYLE_SOLID, 1, tagText, true);
         m_drawer.UpsertText(id + "_T", rayR ? snap.barTime : f.endTime, 0.5 * (f.top + f.bot),
                             tagText, c, 7, ANCHOR_LEFT);
      }

      // 5. BOS / CHoCH 结构突破与摆动标签
      if(cfg.showStructure)
      {
         int msCount = engine.MsBreakCount();
         for(int i = 0; i < msCount; i++)
         {
            FtsIctMsBreak mb = engine.MsBreakAt(i);
            color c = mb.isBull ? cfg.msBullColor : cfg.msBearColor;
            string id = "MS_" + IntegerToString(mb.id);
            m_drawer.UpsertTrendLine(id, mb.startTime, mb.price, mb.endTime, mb.price, c, STYLE_DASH, 1, false);
            datetime midT = (datetime)(((long)mb.startTime + (long)mb.endTime) / 2);
            m_drawer.UpsertText(id + "_T", midT, mb.price, mb.tag, c, 8,
                                mb.isBull ? ANCHOR_LOWER : ANCHOR_UPPER);
         }

         if(cfg.labelSwings)
         {
            int swCount = engine.SwingLabelCount();
            for(int i = 0; i < swCount; i++)
            {
               FtsIctSwingLabel sw = engine.SwingLabelAt(i);
               string id = "SW_" + IntegerToString(sw.id);
               m_drawer.UpsertText(id, sw.time, sw.price, sw.tag, clrSilver, 7,
                                   sw.isHigh ? ANCHOR_LOWER : ANCHOR_UPPER);
            }
         }
      }

      // 6. Premium / Discount 区间与 50% 均衡线
      if(cfg.showPremDisc && snap.legDir != 0 && snap.legHi > snap.legLo)
      {
         double eq = 0.5 * (snap.legHi + snap.legLo);
         datetime gaL = snap.barTime + (datetime)(barSec * 2);
         datetime gaR = snap.barTime + (datetime)(barSec * 8);
         m_drawer.UpsertRectangle("PD_PREM", gaL, snap.legHi, gaR, eq, C'242,54,69', true, false, STYLE_SOLID, 1, "Premium", true);
         m_drawer.UpsertRectangle("PD_DISC", gaL, eq, gaR, snap.legLo, C'8,153,129', true, false, STYLE_SOLID, 1, "Discount", true);
         m_drawer.UpsertTrendLine("PD_EQ", snap.legStartTime, eq, gaR, eq, clrGray, STYLE_DOT, 1, false);
         m_drawer.UpsertText("PD_EQ_T", gaR, eq, "EQ " + DoubleToString(eq, digits), clrGray, 7, ANCHOR_LEFT);
      }

      // 7. Daily Bias 面板
      if(cfg.showPanel)
      {
         color cWhite = clrWhite;
         color cGrey  = C'149,152,161';
         color cUp    = C'34,171,148';
         color cDn    = C'247,82,95';

         string biasText = (snap.dTr == 1) ? "Bullish" : (snap.dTr == -1) ? "Bearish" : "Not set";
         color  biasCol  = (snap.dTr == 1) ? cUp : (snap.dTr == -1) ? cDn : cGrey;
         string dStText  = (snap.dTr == 1) ? "Last break: up" : (snap.dTr == -1) ? "Last break: down" : "No break yet";

         string yday = "—";
         if(snap.ppH > 0.0 && snap.yH > 0.0)
         {
            if(snap.yH > snap.ppH && snap.yL < snap.ppL) yday = "Took both (outside)";
            else if(snap.yH > snap.ppH)                   yday = "Took prior high";
            else if(snap.yL < snap.ppL)                   yday = "Took prior low";
            else                                          yday = "Inside prior day";
         }

         double yMid = 0.5 * (snap.yH + snap.yL);
         string yClose = (snap.yC <= 0.0) ? "—" : (snap.yC > yMid ? "Upper half (prem)" : "Lower half (disc)");
         color  yCloseCol = (snap.yC <= 0.0) ? cGrey : (snap.yC > yMid ? cDn : cUp);

         string vsMo = "—";
         color  vsMoCol = cGrey;
         if(snap.moP > 0.0)
         {
            vsMo    = (snap.closePrice > snap.moP) ? "Above" : (snap.closePrice < snap.moP) ? "Below" : "At";
            vsMoCol = (snap.closePrice > snap.moP) ? cUp : cDn;
         }

         string pNow = "—";
         if(snap.yH > 0.0)
         {
            if(snap.closePrice > snap.yH)      pNow = "Above yday high";
            else if(snap.closePrice < snap.yL) pNow = "Below yday low";
            else if(snap.closePrice > yMid)    pNow = "Premium of yday";
            else                               pNow = "Discount of yday";
         }

         string abvStr = snap.hasAboveLiq ? (snap.aboveLiqName + " " + FormatPrice(cfg.symbol, snap.aboveLiqPrice)) : "—";
         string blwStr = snap.hasBelowLiq ? (snap.belowLiqName + " " + FormatPrice(cfg.symbol, snap.belowLiqPrice)) : "—";
         string ctxStr = StringFormat("KZ:%s | Trend:%s",
                                      snap.inKillzone ? snap.activeKzName : "Off",
                                      (snap.trend == 1) ? "Bull" : (snap.trend == -1) ? "Bear" : "Flat");

         int fz = cfg.panelFontSize;
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 0, "FTS · Daily bias", biasText, cWhite, biasCol, fz);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 1, "Daily structure", dStText, cGrey, cGrey, fz);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 2, "Yesterday", yday, cGrey, cGrey, fz);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 3, "Yesterday's close", yClose, cGrey, yCloseCol, fz);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 4, "Price vs midnight", vsMo, cGrey, vsMoCol, fz);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 5, "Price now", pNow, cGrey, cGrey, fz);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 6, "Nearest liq above", abvStr, cGrey, cUp, fz);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 7, "Nearest liq below", blwStr, cGrey, cDn, fz);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 9, 8, ctxStr, (snap.signalDir != 0 ? snap.signalReason : "Ready"), cGrey, cWhite, fz);
      }

      m_drawer.Redraw();
   }
};

#endif // FTS_ICT_CONCEPTS_VISUALS_MQH
//+------------------------------------------------------------------+
