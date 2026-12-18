//+------------------------------------------------------------------+
//|                                               FtsChartDrawer.mqh |
//|     FTS ICT 系列 EA 通用图表绘图与信息面板管理器（带前缀隔离）  |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_COMMON_CHART_DRAWER_MQH
#define FTS_ICT_COMMON_CHART_DRAWER_MQH

#property strict

/// @brief 面板四角锚点位置枚举，对应 TradingView 表格方位。
enum ENUM_FTS_PANEL_POS
{
   FTS_PANEL_TOP_RIGHT    = 0, // 右上角
   FTS_PANEL_BOTTOM_RIGHT = 1, // 右下角
   FTS_PANEL_TOP_LEFT     = 2, // 左上角
   FTS_PANEL_BOTTOM_LEFT  = 3  // 左下角
};

/// @brief 图表图形对象与监控面板统一绘制器，负责按前缀隔离创建、更新与销毁对象。
class CFtsChartDrawer
{
private:
   long   m_chartId;
   string m_prefix;
   bool   m_enabled;

   static ENUM_BASE_CORNER ToCorner(const ENUM_FTS_PANEL_POS pos)
   {
      switch(pos)
      {
         case FTS_PANEL_TOP_LEFT:     return(CORNER_LEFT_UPPER);
         case FTS_PANEL_BOTTOM_LEFT:  return(CORNER_LEFT_LOWER);
         case FTS_PANEL_BOTTOM_RIGHT: return(CORNER_RIGHT_LOWER);
         default:                     return(CORNER_RIGHT_UPPER);
      }
   }

public:
   CFtsChartDrawer()
   {
      m_chartId = 0;
      m_prefix  = "FTS_";
      m_enabled = true;
   }

   /// @brief 配置目标图表、对象名前缀及是否启用绘制（优化器模式下自动关闭绘图以提速）。
   void Configure(const string prefix, const bool drawEnabled, const long chartId = 0)
   {
      m_chartId = chartId;
      m_prefix  = prefix;
      m_enabled = (drawEnabled && !MQLInfoInteger(MQL_OPTIMIZATION));
   }

   bool IsEnabled() const { return(m_enabled); }
   string Prefix() const { return(m_prefix); }

   /// @brief 删除本实例管理的所有图表对象。
   void ClearAll()
   {
      ObjectsDeleteAll(m_chartId, m_prefix);
      if(m_enabled && !MQLInfoInteger(MQL_OPTIMIZATION))
         ChartRedraw(m_chartId);
   }

   /// @brief 仅删除以指定二级子前缀开头的图表对象，保留其他图层对象（如面板）。
   void ClearByTag(const string tag)
   {
      ObjectsDeleteAll(m_chartId, m_prefix + tag);
   }

   /// @brief 绘制或更新价格-时间矩形框（Killzone / FVG / IFVG / Breaker / Unicorn）。
   void UpsertRectangle(const string id,
                        const datetime t1,
                        const double p1,
                        const datetime t2,
                        const double p2,
                        const color col,
                        const bool fill,
                        const bool rayRight,
                        const ENUM_LINE_STYLE style = STYLE_SOLID,
                        const int width = 1,
                        const string tooltip = "",
                        const bool back = true)
   {
      if(!m_enabled)
         return;

      string name = m_prefix + id;
      if(ObjectFind(m_chartId, name) < 0)
      {
         if(!ObjectCreate(m_chartId, name, OBJ_RECTANGLE, 0, t1, p1, t2, p2))
            return;
      }
      else
      {
         ObjectMove(m_chartId, name, 0, t1, p1);
         ObjectMove(m_chartId, name, 1, t2, p2);
      }

      ObjectSetInteger(m_chartId, name, OBJPROP_COLOR, col);
      ObjectSetInteger(m_chartId, name, OBJPROP_FILL, fill);
      ObjectSetInteger(m_chartId, name, OBJPROP_STYLE, style);
      ObjectSetInteger(m_chartId, name, OBJPROP_WIDTH, width);
      ObjectSetInteger(m_chartId, name, OBJPROP_BACK, back);
      ObjectSetInteger(m_chartId, name, OBJPROP_SELECTABLE, false);
      ObjectSetInteger(m_chartId, name, OBJPROP_HIDDEN, true);
      ObjectSetInteger(m_chartId, name, OBJPROP_RAY_RIGHT, rayRight);
      if(tooltip != "")
         ObjectSetString(m_chartId, name, OBJPROP_TOOLTIP, tooltip);
   }

   /// @brief 绘制或更新线段（BOS / CHoCH / SMT / 流动性 / 开盘价 / 50% 中线）。
   void UpsertTrendLine(const string id,
                        const datetime t1,
                        const double p1,
                        const datetime t2,
                        const double p2,
                        const color col,
                        const ENUM_LINE_STYLE style = STYLE_SOLID,
                        const int width = 1,
                        const bool rayRight = false,
                        const string tooltip = "")
   {
      if(!m_enabled)
         return;

      string name = m_prefix + id;
      if(ObjectFind(m_chartId, name) < 0)
      {
         if(!ObjectCreate(m_chartId, name, OBJ_TREND, 0, t1, p1, t2, p2))
            return;
      }
      else
      {
         ObjectMove(m_chartId, name, 0, t1, p1);
         ObjectMove(m_chartId, name, 1, t2, p2);
      }

      ObjectSetInteger(m_chartId, name, OBJPROP_COLOR, col);
      ObjectSetInteger(m_chartId, name, OBJPROP_STYLE, style);
      ObjectSetInteger(m_chartId, name, OBJPROP_WIDTH, width);
      ObjectSetInteger(m_chartId, name, OBJPROP_RAY_LEFT, false);
      ObjectSetInteger(m_chartId, name, OBJPROP_RAY_RIGHT, rayRight);
      ObjectSetInteger(m_chartId, name, OBJPROP_BACK, true);
      ObjectSetInteger(m_chartId, name, OBJPROP_SELECTABLE, false);
      ObjectSetInteger(m_chartId, name, OBJPROP_HIDDEN, true);
      if(tooltip != "")
         ObjectSetString(m_chartId, name, OBJPROP_TOOLTIP, tooltip);
   }

   /// @brief 绘制或更新价格坐标文本标签（OBJ_TEXT）。
   void UpsertText(const string id,
                   const datetime t,
                   const double price,
                   const string text,
                   const color col,
                   const int fontSize = 8,
                   const ENUM_ANCHOR_POINT anchor = ANCHOR_LEFT,
                   const string tooltip = "")
   {
      if(!m_enabled)
         return;

      string name = m_prefix + id;
      if(ObjectFind(m_chartId, name) < 0)
      {
         if(!ObjectCreate(m_chartId, name, OBJ_TEXT, 0, t, price))
            return;
      }
      else
      {
         ObjectMove(m_chartId, name, 0, t, price);
      }

      ObjectSetString(m_chartId, name, OBJPROP_TEXT, text);
      ObjectSetString(m_chartId, name, OBJPROP_FONT, "Segoe UI");
      ObjectSetInteger(m_chartId, name, OBJPROP_FONTSIZE, fontSize);
      ObjectSetInteger(m_chartId, name, OBJPROP_COLOR, col);
      ObjectSetInteger(m_chartId, name, OBJPROP_ANCHOR, anchor);
      ObjectSetInteger(m_chartId, name, OBJPROP_SELECTABLE, false);
      ObjectSetInteger(m_chartId, name, OBJPROP_HIDDEN, true);
      if(tooltip != "")
         ObjectSetString(m_chartId, name, OBJPROP_TOOLTIP, tooltip);
   }

   /// @brief 绘制或更新面板背景框与双列表格标签（行号 0..rows-1）。
   void UpsertPanelRow(const string panelId,
                       const ENUM_FTS_PANEL_POS pos,
                       const int totalRows,
                       const int rowIdx,
                       const string leftText,
                       const string rightText,
                       const color leftColor,
                       const color rightColor,
                       const int fontSize = 8,
                       const int panelWidth = 340)
   {
      if(!m_enabled)
         return;

      ENUM_BASE_CORNER corner = ToCorner(pos);
      bool isRight = (pos == FTS_PANEL_TOP_RIGHT || pos == FTS_PANEL_BOTTOM_RIGHT);
      bool isBottom = (pos == FTS_PANEL_BOTTOM_RIGHT || pos == FTS_PANEL_BOTTOM_LEFT);
      int rowHeight = fontSize + 9;
      int boxHeight = totalRows * rowHeight + 14;
      int marginX = 12;
      int marginY = 20;

      // 确保背景板先绘制
      string bgName = m_prefix + panelId + "_BG";
      if(ObjectFind(m_chartId, bgName) < 0)
         ObjectCreate(m_chartId, bgName, OBJ_RECTANGLE_LABEL, 0, 0, 0);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_CORNER, corner);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_XDISTANCE, isRight ? (marginX + panelWidth) : marginX);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_YDISTANCE, isBottom ? (marginY + boxHeight) : marginY);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_XSIZE, panelWidth);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_YSIZE, boxHeight);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_BGCOLOR, C'19,23,34');
      ObjectSetInteger(m_chartId, bgName, OBJPROP_BORDER_TYPE, BORDER_FLAT);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_COLOR, C'68,74,90');
      ObjectSetInteger(m_chartId, bgName, OBJPROP_BACK, false);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_SELECTABLE, false);
      ObjectSetInteger(m_chartId, bgName, OBJPROP_HIDDEN, true);

      int yOffsetFromTop = 7 + rowIdx * rowHeight;
      int yDist = isBottom ? (marginY + boxHeight - yOffsetFromTop) : (marginY + yOffsetFromTop);
      int xLeft = isRight ? (marginX + panelWidth - 10) : (marginX + 10);
      int xVal  = isRight ? (marginX + panelWidth - 165) : (marginX + 165);

      string lblKey = m_prefix + panelId + "_K_" + IntegerToString(rowIdx);
      if(ObjectFind(m_chartId, lblKey) < 0)
         ObjectCreate(m_chartId, lblKey, OBJ_LABEL, 0, 0, 0);
      ObjectSetInteger(m_chartId, lblKey, OBJPROP_CORNER, corner);
      ObjectSetInteger(m_chartId, lblKey, OBJPROP_ANCHOR, ANCHOR_LEFT_UPPER);
      ObjectSetInteger(m_chartId, lblKey, OBJPROP_XDISTANCE, xLeft);
      ObjectSetInteger(m_chartId, lblKey, OBJPROP_YDISTANCE, yDist);
      ObjectSetString(m_chartId, lblKey, OBJPROP_FONT, "Segoe UI");
      ObjectSetInteger(m_chartId, lblKey, OBJPROP_FONTSIZE, fontSize);
      ObjectSetString(m_chartId, lblKey, OBJPROP_TEXT, leftText);
      ObjectSetInteger(m_chartId, lblKey, OBJPROP_COLOR, leftColor);
      ObjectSetInteger(m_chartId, lblKey, OBJPROP_SELECTABLE, false);
      ObjectSetInteger(m_chartId, lblKey, OBJPROP_HIDDEN, true);

      if(rightText != "")
      {
         string lblVal = m_prefix + panelId + "_V_" + IntegerToString(rowIdx);
         if(ObjectFind(m_chartId, lblVal) < 0)
            ObjectCreate(m_chartId, lblVal, OBJ_LABEL, 0, 0, 0);
         ObjectSetInteger(m_chartId, lblVal, OBJPROP_CORNER, corner);
         ObjectSetInteger(m_chartId, lblVal, OBJPROP_ANCHOR, ANCHOR_LEFT_UPPER);
         ObjectSetInteger(m_chartId, lblVal, OBJPROP_XDISTANCE, xVal);
         ObjectSetInteger(m_chartId, lblVal, OBJPROP_YDISTANCE, yDist);
         ObjectSetString(m_chartId, lblVal, OBJPROP_FONT, "Segoe UI");
         ObjectSetInteger(m_chartId, lblVal, OBJPROP_FONTSIZE, fontSize);
         ObjectSetString(m_chartId, lblVal, OBJPROP_TEXT, rightText);
         ObjectSetInteger(m_chartId, lblVal, OBJPROP_COLOR, rightColor);
         ObjectSetInteger(m_chartId, lblVal, OBJPROP_SELECTABLE, false);
         ObjectSetInteger(m_chartId, lblVal, OBJPROP_HIDDEN, true);
      }
      else
      {
         ObjectDelete(m_chartId, m_prefix + panelId + "_V_" + IntegerToString(rowIdx));
      }
   }

   /// @brief 删除指定前缀的对象并触发重绘。
   void Redraw() const
   {
      if(m_enabled && !MQLInfoInteger(MQL_OPTIMIZATION))
         ChartRedraw(m_chartId);
   }
};

#endif // FTS_ICT_COMMON_CHART_DRAWER_MQH
//+------------------------------------------------------------------+
