//+------------------------------------------------------------------+
//|                                                      Visuals.mqh |
//|     FTS Breaker & Unicorn 图表渲染：Breaker/中线/金色 Unicorn   |
//+------------------------------------------------------------------+
#ifndef FTS_BU_VISUALS_MQH
#define FTS_BU_VISUALS_MQH

#property strict

#include "Engine.mqh"

/// @brief 负责将 Breaker 区域、50% 虚线中线、金色 Unicorn 重叠框与状态面板绘制到主图表。
class CFtsBreakerUnicornVisuals
{
private:
   CFtsChartDrawer m_drawer;

public:
   void Configure(const CFtsBreakerUnicornConfig &cfg)
   {
      m_drawer.Configure("FTS_BU_", cfg.drawOnChart, 0);
      m_drawer.ClearAll();
   }

   void Shutdown()
   {
      m_drawer.ClearAll();
   }

   void Render(const CFtsBreakerUnicornConfig &cfg, const CFtsBreakerUnicornEngine &engine)
   {
      if(!m_drawer.IsEnabled())
         return;

      FtsBuSnapshot snap = engine.Snapshot();
      int barSec = MathMax(PeriodSeconds(cfg.workTf), 60);
      datetime rightExt = snap.barTime + (datetime)(barSec * 3);

      m_drawer.ClearByTag("ZN_");

      int zCount = engine.ZoneCount();
      for(int i = 0; i < zCount; i++)
      {
         FtsBuZone z = engine.ZoneAt(i);
         color baseCol = z.bull ? cfg.bullColor : cfg.bearColor;
         color lblCol  = z.uni  ? cfg.unicornColor : baseCol;
         string id     = "ZN_" + IntegerToString(z.id);

         m_drawer.UpsertRectangle(id + "_BX", z.startTime, z.top, rightExt, z.bot,
                                  baseCol, true, false, STYLE_SOLID, 1, z.note, true);

         if(z.uni && z.uxTop > z.uxBot && z.uxStartTime > 0)
         {
            m_drawer.UpsertRectangle(id + "_UX", z.uxStartTime, z.uxTop, rightExt, z.uxBot,
                                     cfg.unicornColor, true, false, STYLE_SOLID, 2, z.note, true);
         }

         m_drawer.UpsertTrendLine(id + "_MD", z.startTime, z.mid, rightExt, z.mid,
                                  baseCol, STYLE_DASH, 1, false);

         string text = (z.uni ? "Unicorn" : "Breaker") +
                       (z.bull ? " ▲" : " ▼") +
                       (z.tested ? " · tested" : "");
         m_drawer.UpsertText(id + "_LB", rightExt, z.mid, text, lblCol, 8, ANCHOR_LEFT, z.note);
      }

      if(cfg.showStatusPanel)
      {
         color cWhite = clrWhite;
         color cGrey  = C'149,152,161';
         color cBull  = cfg.bullColor;
         color cBear  = cfg.bearColor;
         color cUni   = cfg.unicornColor;

         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 0, "FTS · Breaker & Unicorn",
                                 EnumToString(cfg.entryMode), cWhite, cGrey, 8, 320);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 1, "Bullish zones",
                                 IntegerToString(snap.activeBullCount), cGrey, cBull, 8, 320);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 2, "Bearish zones",
                                 IntegerToString(snap.activeBearCount), cGrey, cBear, 8, 320);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 3, "Active Unicorns",
                                 IntegerToString(snap.activeUniCount), cGrey, cUni, 8, 320);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 4, "Last signal",
                                 (snap.signalDir != 0 ? snap.signalReason : "Waiting"),
                                 cGrey, (snap.signalDir != 0 ? cWhite : cGrey), 8, 320);
      }

      m_drawer.Redraw();
   }
};

#endif // FTS_BU_VISUALS_MQH
//+------------------------------------------------------------------+
