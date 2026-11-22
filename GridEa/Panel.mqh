//+------------------------------------------------------------------+
//|                                                        Panel.mqh |
//|  网格 EA 面板层：使用 OBJ_LABEL 渲染大号图表状态面板并负责清理    |
//+------------------------------------------------------------------+
#ifndef GRIDEA_PANEL_MQH
#define GRIDEA_PANEL_MQH

#include "State.mqh"

/// @brief 状态面板标签总行数（单位：行）。
#define GRID_PANEL_LINE_COUNT 6

/// @brief 状态面板字体大小，约为系统默认 Comment 字体（约 8pt）的两倍（单位：pt）。
#define GRID_PANEL_FONT_SIZE 16

/// @brief 状态面板默认字体名称。
#define GRID_PANEL_FONT_NAME "Microsoft YaHei"

/// @brief 网格 EA 图表状态面板类，替代系统固定小字号 Comment，按终端 DPI 自适应排版渲染大号状态文本。
class CGridPanel
{
private:
   /// @brief 当前面板所有图表对象的统一名称前缀（含魔术号隔离）。
   string m_prefix;

   /// @brief 当前面板使用的字体名称。
   string m_fontName;

   /// @brief 当前面板使用的字号（单位：pt）。
   int    m_fontSize;

   /// @brief 上一次已渲染的各行文本缓存，用于跳过无变化行以降低逐 Tick 刷新开销。
   string m_lastText[GRID_PANEL_LINE_COUNT];

   /// @brief 上一次已渲染的各行颜色缓存，用于在颜色变化时及时刷新对象属性。
   color  m_lastColor[GRID_PANEL_LINE_COUNT];

   /// @brief 判断当前运行环境是否需要渲染图表可见对象（非可视化回测/优化模式下跳过绘制）。
   /// @return 实盘图表或可视化回测模式返回 true，非可视化回测/优化模式返回 false。
   bool ShouldRender() const
   {
      if(MQLInfoInteger(MQL_OPTIMIZATION))
         return false;
      if(MQLInfoInteger(MQL_TESTER) && !MQLInfoInteger(MQL_VISUAL_MODE))
         return false;
      return true;
   }

   /// @brief 获取终端屏幕 DPI，读取异常时回退为标准 96 DPI。
   /// @return 屏幕每英寸像素数（单位：DPI）。
   int GetScreenDpi() const
   {
      int dpi = (int)TerminalInfoInteger(TERMINAL_SCREEN_DPI);
      return (dpi > 0) ? dpi : 96;
   }

   /// @brief 生成指定行对应的图表标签对象名称。
   /// @param index 行索引（从 0 起算，范围 0 ~ GRID_PANEL_LINE_COUNT-1）。
   /// @return 唯一的图表对象名称字符串。
   string BuildLineName(const int index) const
   {
      return StringFormat("%sLine_%d", m_prefix, index);
   }

   /// @brief 创建或更新单行 OBJ_LABEL 标签的文本、字号、坐标与颜色。
   /// @param index 行索引（从 0 起算）。
   /// @param text 待显示的文本内容（单行长度不超过 MQL5 标签上限 63 字符）。
   /// @param textColor 标签字体颜色。
   /// @param x 标签距图表左边缘像素距离（单位：像素）。
   /// @param y 标签距图表顶边缘像素距离（单位：像素）。
   void SetLine(const int index, const string text, const color textColor, const int x, const int y)
   {
      if(index < 0 || index >= GRID_PANEL_LINE_COUNT)
         return;

      string name = BuildLineName(index);
      bool created = false;
      if(ObjectFind(0, name) < 0)
      {
         if(!ObjectCreate(0, name, OBJ_LABEL, 0, 0, 0))
            return;
         ObjectSetInteger(0, name, OBJPROP_CORNER, CORNER_LEFT_UPPER);
         ObjectSetInteger(0, name, OBJPROP_ANCHOR, ANCHOR_LEFT_UPPER);
         ObjectSetInteger(0, name, OBJPROP_XDISTANCE, x);
         ObjectSetInteger(0, name, OBJPROP_YDISTANCE, y);
         ObjectSetString(0, name, OBJPROP_FONT, m_fontName);
         ObjectSetInteger(0, name, OBJPROP_FONTSIZE, m_fontSize);
         ObjectSetInteger(0, name, OBJPROP_SELECTABLE, false);
         ObjectSetInteger(0, name, OBJPROP_SELECTED, false);
         ObjectSetInteger(0, name, OBJPROP_HIDDEN, true);
         ObjectSetInteger(0, name, OBJPROP_BACK, false);
         created = true;
      }

      if(created || m_lastText[index] != text)
      {
         ObjectSetString(0, name, OBJPROP_TEXT, text);
         m_lastText[index] = text;
      }
      if(created || m_lastColor[index] != textColor)
      {
         ObjectSetInteger(0, name, OBJPROP_COLOR, textColor);
         m_lastColor[index] = textColor;
      }
   }

   /// @brief 清空内部渲染缓存，确保下次渲染重新写入对象文本与颜色。
   void ResetCache()
   {
      for(int i = 0; i < GRID_PANEL_LINE_COUNT; i++)
      {
         m_lastText[i]  = "";
         m_lastColor[i] = clrNONE;
      }
   }

public:
   /// @brief 构造默认状态面板对象并初始化字体与缓存状态。
   CGridPanel()
      : m_prefix("GridEaPanel_"),
        m_fontName(GRID_PANEL_FONT_NAME),
        m_fontSize(GRID_PANEL_FONT_SIZE)
   {
      ResetCache();
   }

   /// @brief 析构状态面板对象，兜底清理残留的图表标签。
   ~CGridPanel()
   {
      Clear();
   }

   /// @brief 按策略配置初始化对象前缀与字号，并清理可能残留的旧标签与系统 Comment。
   /// @param config 已加载的策略配置对象（提供魔术号用于对象名隔离）。
   /// @param fontSize 面板字体大小（单位：pt，默认取 GRID_PANEL_FONT_SIZE）。
   void Configure(const CGridConfig &config, const int fontSize = GRID_PANEL_FONT_SIZE)
   {
      Clear();
      m_prefix   = StringFormat("GridEaPanel_%I64d_", config.Magic());
      m_fontName = GRID_PANEL_FONT_NAME;
      m_fontSize = (fontSize > 0) ? fontSize : GRID_PANEL_FONT_SIZE;
      ResetCache();
      Comment("");
   }

   /// @brief 按最新运行状态与双侧持仓统计刷新图表左上角大号状态面板。
   /// @param config 策略配置对象。
   /// @param state 当前运行状态对象。
   /// @param buy 多头持仓篮子统计快照。
   /// @param sell 空头持仓篮子统计快照。
   void Update(const CGridConfig &config, const CGridState &state,
               const SideStats &buy, const SideStats &sell)
   {
      if(!ShouldRender())
         return;

      double equity     = AccountInfoDouble(ACCOUNT_EQUITY);
      double point      = SymbolInfoDouble(config.Symbol(), SYMBOL_POINT);
      if(point <= 0.0)
         point = _Point;
      double stepPrice  = state.StepPrice();
      double stepPoints = (point > 0.0) ? (stepPrice / point) : 0.0;
      double peakEquity = state.PeakEquity();
      double drawdown   = (peakEquity > 0.0) ? ((peakEquity - equity) / peakEquity * 100.0) : 0.0;

      int dpi        = GetScreenDpi();
      int startX     = (int)MathRound(12.0 * dpi / 96.0);
      int startY     = (int)MathRound(24.0 * dpi / 96.0);
      int lineHeight = (int)MathRound(m_fontSize * dpi / 72.0 * 1.45);

      string lines[GRID_PANEL_LINE_COUNT];
      color  colors[GRID_PANEL_LINE_COUNT];

      lines[0]  = StringFormat("GridEa v1.00  %s", config.Symbol());
      colors[0] = clrWhite;

      lines[1]  = StringFormat("锚点: %.5f  间距: %.5f (%.0f点)", state.Anchor(), stepPrice, stepPoints);
      colors[1] = clrWhite;

      lines[2]  = StringFormat("多头: %d层 %.2f手 均价 %.5f 浮盈 %.2f",
                               buy.count, buy.lots, buy.avgPrice, buy.profit);
      colors[2] = (buy.profit > 0.0) ? clrLime : ((buy.profit < 0.0) ? clrTomato : clrWhite);

      lines[3]  = StringFormat("空头: %d层 %.2f手 均价 %.5f 浮盈 %.2f",
                               sell.count, sell.lots, sell.avgPrice, sell.profit);
      colors[3] = (sell.profit > 0.0) ? clrLime : ((sell.profit < 0.0) ? clrTomato : clrWhite);

      lines[4]  = StringFormat("权益: %.2f  峰值: %.2f  回撤: %.2f%%",
                               equity, peakEquity, drawdown);
      colors[4] = clrWhite;

      lines[5]  = StringFormat("状态: %s", state.IsHalted() ? "已停机（需人工处理）" : "运行中");
      colors[5] = state.IsHalted() ? clrOrangeRed : clrAqua;

      for(int i = 0; i < GRID_PANEL_LINE_COUNT; i++)
         SetLine(i, lines[i], colors[i], startX, startY + i * lineHeight);
   }

   /// @brief 删除本面板在图表上创建的全部 OBJ_LABEL 对象并清空系统 Comment。
   void Clear()
   {
      if(StringLen(m_prefix) > 0)
         ObjectsDeleteAll(0, m_prefix, 0, OBJ_LABEL);
      ResetCache();
      Comment("");
   }
};

#endif
