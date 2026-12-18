//+------------------------------------------------------------------+
//|                                                      Visuals.mqh |
//|     FTS SMT Divergence 图表渲染：SMT 连线、标签与对比监控面板    |
//+------------------------------------------------------------------+
#ifndef FTS_SMT_VISUALS_MQH
#define FTS_SMT_VISUALS_MQH

#property strict

#include "Engine.mqh"

/// @brief 负责将有效/已关闭 SMT 背离连线、标签及主从对比状态绘制在图表上。
class CFtsSmtVisuals
{
private:
   CFtsChartDrawer m_drawer;

public:
   void Configure(const CFtsSmtConfig &cfg)
   {
      m_drawer.Configure("FTS_SMT_", cfg.drawOnChart, 0);
      m_drawer.ClearAll();
   }

   void Shutdown()
   {
      m_drawer.ClearAll();
   }

   void Render(const CFtsSmtConfig &cfg, const CFtsSmtEngine &engine)
   {
      if(!m_drawer.IsEnabled())
         return;

      FtsSmtSnapshot snap = engine.Snapshot();
      m_drawer.ClearByTag("SM_");

      int dCount = engine.DrawingCount();
      for(int i = 0; i < dCount; i++)
      {
         FtsSmtDrawing d = engine.DrawingAt(i);
         if(d.gone)
            continue;

         string id = "SM_" + IntegerToString(d.id);
         ENUM_LINE_STYLE st = d.active ? STYLE_SOLID : STYLE_DOT;
         int width = d.active ? 2 : 1;

         m_drawer.UpsertTrendLine(id + "_LN", d.startTime, d.startPrice, d.endTime, d.endPrice,
                                  d.col, st, width, false, d.tip);
         string lblText = d.bull ? "SMT ▲" : "SMT ▼";
         m_drawer.UpsertText(id + "_LB", d.endTime, d.endPrice, lblText, d.col, 8,
                             d.bull ? ANCHOR_UPPER : ANCHOR_LOWER, d.tip);
      }

      if(cfg.showStatusPanel)
      {
         color cWhite = clrWhite;
         color cGrey  = C'149,152,161';
         color cUp    = cfg.bullColor;
         color cDn    = cfg.bearColor;

         string pairText = cfg.symbol + " vs " + cfg.compareSymbol;
         string syncText = snap.peerAligned ? "Aligned (OK)" : "No Bar Match";
         color  syncCol  = snap.peerAligned ? cUp : cDn;
         string watchTxt = StringFormat("H:%d / L:%d", snap.watchedHighs, snap.watchedLows);

         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 0, "FTS · SMT Divergence",
                                 EnumToString(cfg.swingMode), cWhite, cGrey, 8, 330);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 1, "Market pair",
                                 pairText, cGrey, cWhite, 8, 330);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 2, "Bar sync",
                                 syncText, cGrey, syncCol, 8, 330);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 3, "Watched / Active",
                                 StringFormat("%s | SMT:%d", watchTxt, snap.activeSmtCount),
                                 cGrey, cGrey, 8, 330);
         m_drawer.UpsertPanelRow("PNL", cfg.panelPos, 5, 4, "Last signal",
                                 (snap.signalDir != 0 ? snap.signalReason : "Waiting"),
                                 cGrey, (snap.signalDir > 0 ? cUp : snap.signalDir < 0 ? cDn : cGrey), 8, 330);
      }

      m_drawer.Redraw();
   }
};

#endif // FTS_SMT_VISUALS_MQH
//+------------------------------------------------------------------+
