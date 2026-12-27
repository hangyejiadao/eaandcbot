//+------------------------------------------------------------------+
//|                                                      Visuals.mqh |
//|           Kaito EA 面板层：CCanvas 图表信息面板与盈亏统计渲染    |
//+------------------------------------------------------------------+
#ifndef KAITO_VISUALS_MQH
#define KAITO_VISUALS_MQH

#property strict

#include <Canvas\Canvas.mqh>
#include "Inputs.mqh"
#include "State.mqh"

/// @brief 面板位图对象名称常量。
#define KAITO_PANEL_NAME "Kaito_Panel"

/// @brief Kaito 图表信息面板渲染器，封装 CCanvas 绘制、账户/策略盈亏汇总及资源释放。
class CKaitoPanel
{
private:
   /// @brief MQL5 标准画布对象，由本类独占生命周期。
   CCanvas  m_canvas;
   /// @brief 目标交易品种名称。
   string   m_symbol;
   /// @brief 画布位图对象是否已创建标志。
   bool     m_created;
   /// @brief 上一次刷新面板对应的 M1 K 线时间戳（单位：秒），用于按分钟节流重绘。
   datetime m_lastMinute;
   /// @brief 上一次刷新面板时的全账户持仓数量（单位：笔），持仓变化时触发重绘。
   int      m_lastPosCount;
   /// @brief 综合用户输入与屏幕 DPI 计算后的像素缩放系数（单位：倍率）。
   double   m_scale;

   color    m_clrPaper;     ///< 主文本与中性数值浅白配色
   color    m_clrMuted;     ///< 常规标签灰白配色
   color    m_clrDim;       ///< 次级辅助标签暗灰配色
   color    m_clrAccent;    ///< 品牌红强调色（顶条、徽标与分隔线）
   color    m_clrGain;      ///< 盈利与正常运行绿色
   color    m_clrLoss;      ///< 亏损与熔断告警红色
   string   m_fontUi;       ///< 常规界面字体名称
   string   m_fontBold;     ///< 加粗标题与数值字体名称
   string   m_fontDisplay;  ///< 主标题与当日盈亏大号展示字体名称

   /// @brief 将逻辑设计像素按当前缩放系数换算为屏幕整数像素。
   /// @param value 逻辑像素值（单位：px）。
   /// @return 缩放并四舍五入后的实际像素值（单位：px）。
   int ScalePx(const double value) const
   {
      return((int)MathRound(value * m_scale));
   }

   /// @brief 在画布上填充指定 ARGB 颜色的实心矩形。
   /// @param x 左上角 X 坐标（单位：px）。
   /// @param y 左上角 Y 坐标（单位：px）。
   /// @param w 矩形宽度（单位：px）。
   /// @param h 矩形高度（单位：px）。
   /// @param argb 32 位 ARGB 颜色值。
   void DrawRect(const int x, const int y, const int w, const int h, const uint argb)
   {
      m_canvas.FillRectangle(x, y, x + MathMax(1, w) - 1, y + MathMax(1, h) - 1, argb);
   }

   /// @brief 设置画布当前绘制字体与缩放后的字号。
   /// @param face 字体名称。
   /// @param size 逻辑字号（单位：pt）。
   void SetFontFace(const string face, const double size)
   {
      m_canvas.FontSet(face, MathMax(1, ScalePx(1.45 * size)));
   }

   /// @brief 在画布指定位置输出单行文字。
   /// @param x 锚点 X 坐标（单位：px）。
   /// @param y 锚点 Y 坐标（单位：px）。
   /// @param text 待输出字符串。
   /// @param face 字体名称。
   /// @param size 逻辑字号（单位：pt）。
   /// @param ink 文本 RGB 颜色。
   /// @param align 文本对齐方式标志（同 CCanvas::TextOut）。
   /// @param alpha 文本不透明度（0~255）。
   void DrawLabel(const int x, const int y, const string text, const string face,
                  const double size, const color ink, const uint align = 0, const uchar alpha = 255)
   {
      SetFontFace(face, size);
      m_canvas.TextOut(x, y, text, ColorToARGB(ink, alpha), align);
   }

   /// @brief 将数值格式化为带千分位逗号的字符串。
   /// @param value 待格式化数值。
   /// @param decimals 小数位数（单位：位）。
   /// @return 带符号和千分位分隔符的数值文本。
   string FormatNumber(const double value, const int decimals = 2) const
   {
      string s = DoubleToString(MathAbs(value), decimals);
      int pos = StringFind(s, ".");
      if(pos < 0)
         pos = StringLen(s);
      for(int i = pos - 3; i > 0; i -= 3)
         s = StringSubstr(s, 0, i) + "," + StringSubstr(s, i);
      return((value < 0.0 ? "-" : "") + s);
   }

   /// @brief 将数值格式化为去除末尾无效零的紧凑小数文本。
   /// @param value 待格式化数值。
   /// @return 紧凑格式文本。
   string FormatCompact(const double value) const
   {
      string s = DoubleToString(value, 2);
      while(StringLen(s) > 0 && StringSubstr(s, StringLen(s) - 1) == "0")
         s = StringSubstr(s, 0, StringLen(s) - 1);
      if(StringLen(s) > 0 && StringSubstr(s, StringLen(s) - 1) == ".")
         s = StringSubstr(s, 0, StringLen(s) - 1);
      return(s);
   }

   /// @brief 将金额格式化为带账户货币后缀的字符串。
   /// @param value 金额数值（单位：账户货币）。
   /// @param signedValue true 时正数前自动补 "+" 号。
   /// @return 金额与货币组合文本。
   string FormatCash(const double value, const bool signedValue = false) const
   {
      return((signedValue && value > 0.0 ? "+" : "") + FormatNumber(value) + " " + AccountInfoString(ACCOUNT_CURRENCY));
   }

   /// @brief 将百分比格式化为带正负号的两位小数文本。
   /// @param value 百分比数值（单位：%）。
   /// @return 百分比文本。
   string FormatPercent(const double value) const
   {
      return((value > 0.0 ? "+" : "") + DoubleToString(value, 2) + "%");
   }

   /// @brief 根据盈亏数值选择对应的正/负/中性显示颜色。
   /// @param value 盈亏金额（单位：账户货币）。
   /// @return 盈利返回绿色、亏损返回红色、近零返回浅灰白色。
   color GetProfitColor(const double value) const
   {
      return(value > 0.005 ? m_clrGain : (value < -0.005 ? m_clrLoss : m_clrPaper));
   }

   /// @brief 将单笔历史成交累加到盈亏汇总结构体中。
   /// @param summary 目标盈亏汇总结构体。
   /// @param net 单笔净盈亏（含手续费与隔夜息，单位：账户货币）。
   /// @param fees 单笔手续费与佣金（单位：账户货币）。
   /// @param swap 单笔隔夜息（单位：账户货币）。
   /// @param isToday 是否属于当日成交。
   void AccumulateDeal(SKaitoProfitSummary &summary, const double net,
                       const double fees, const double swap, const bool isToday) const
   {
      summary.closed += net;
      summary.fees   += fees;
      summary.swap   += swap;
      if(isToday)
         summary.today += net;
   }

   /// @brief 汇总历史成交与当前持仓，分别统计本策略与全账户的盈亏及多空持仓笔数。
   /// @param own 输出本策略（按魔术码与品种过滤）盈亏汇总。
   /// @param account 输出全账户盈亏汇总。
   /// @param buys 输出本策略当前多单持仓笔数（单位：笔）。
   /// @param sells 输出本策略当前空单持仓笔数（单位：笔）。
   void ReadProfitStats(SKaitoProfitSummary &own, SKaitoProfitSummary &account,
                        int &buys, int &sells) const
   {
      own.Reset();
      account.Reset();
      buys  = 0;
      sells = 0;

      datetime now   = TimeCurrent();
      datetime today = (datetime)((long)now / 86400 * 86400);
      if(HistorySelect(0, now + 86400))
      {
         int totalDeals = HistoryDealsTotal();
         for(int i = 0; i < totalDeals; i++)
         {
            ulong tk = HistoryDealGetTicket(i);
            if(!tk)
               continue;
            long kind = HistoryDealGetInteger(tk, DEAL_TYPE);
            if(kind > 11 || ((0xf83 >> kind) & 1) == 0)
               continue;

            double fees   = HistoryDealGetDouble(tk, DEAL_COMMISSION) + HistoryDealGetDouble(tk, DEAL_FEE);
            double swap   = HistoryDealGetDouble(tk, DEAL_SWAP);
            double profit = HistoryDealGetDouble(tk, DEAL_PROFIT);
            double net    = profit + fees + swap;
            if(kind >= 7)
               fees += profit;
            bool isToday = (HistoryDealGetInteger(tk, DEAL_TIME) >= today);

            AccumulateDeal(account, net, fees, swap, isToday);
            if(kind <= 1 &&
               HistoryDealGetInteger(tk, DEAL_MAGIC) == InpMagicNumber &&
               HistoryDealGetString(tk, DEAL_SYMBOL) == m_symbol)
               AccumulateDeal(own, net, fees, swap, isToday);
         }
      }

      int totalPos = PositionsTotal();
      for(int i = 0; i < totalPos; i++)
      {
         if(!PositionGetTicket(i))
            continue;
         double swap = PositionGetDouble(POSITION_SWAP);
         double net  = swap + PositionGetDouble(POSITION_PROFIT);
         account.floating += net;
         account.openSwap += swap;
         if(PositionGetInteger(POSITION_MAGIC) != InpMagicNumber ||
            PositionGetString(POSITION_SYMBOL) != m_symbol)
            continue;
         own.floating += net;
         own.openSwap += swap;
         if(PositionGetInteger(POSITION_TYPE) == POSITION_TYPE_BUY)
            buys++;
         else
            sells++;
      }
   }

   /// @brief 生成“净盈亏金额 + 收益率百分比”组合展示字符串。
   /// @param summary 盈亏汇总对象。
   /// @param balance 当前账户余额（单位：账户货币）。
   /// @return 拼接后的净盈利展示文本。
   string FormatProfitLine(const SKaitoProfitSummary &summary, const double balance) const
   {
      double net  = summary.closed + summary.floating;
      double base = balance - summary.closed;
      return(FormatCash(net, true) + "   " + FormatPercent(base > 0.0 ? 100.0 * net / base : 0.0));
   }

   /// @brief 在面板中绘制一行左标签、右数值的对齐信息行（数值超宽时自动缩小字号）。
   /// @param y 逻辑纵坐标（单位：px）。
   /// @param label 左侧说明文字。
   /// @param value 右侧数值文字。
   /// @param ink 右侧数值颜色。
   /// @param small 是否使用次级小号缩进行样式。
   void DrawRow(const int y, const string label, const string value, const color ink, const bool small = false)
   {
      int right = m_canvas.Width() - ScalePx(36);
      int left  = ScalePx(36) + (small ? ScalePx(18) : 0);
      double size = (small ? 14.0 : 17.0);
      string face = (small ? m_fontUi : m_fontBold);

      SetFontFace(m_fontUi, size);
      int space = right - left - m_canvas.TextWidth(label) - ScalePx(12);
      SetFontFace(face, size);
      while(size > (small ? 8.0 : 9.0) && m_canvas.TextWidth(value) > space)
      {
         size -= 0.5;
         SetFontFace(face, size);
      }
      DrawLabel(left, ScalePx(y), label, m_fontUi, small ? 14.0 : 17.0, small ? m_clrDim : m_clrMuted, 4);
      DrawLabel(right, ScalePx(y), value, face, size, ink, 6);
   }

   /// @brief 在指定逻辑纵坐标绘制水平分割线。
   /// @param y 逻辑纵坐标（单位：px）。
   /// @param strong true 绘制主分割线，false 绘制次级细分割线。
   void DrawRule(const int y, const bool strong)
   {
      int x = ScalePx(36);
      DrawRect(x, ScalePx(y), m_canvas.Width() - 2 * x, MathMax(1, ScalePx(1)), strong ? 0xff19191a : 0xff121213);
   }

   /// @brief 绘制面板顶部的鸟居徽标、KAITO 标题、副标题与右侧状态指示牌。
   /// @param status 状态文字（例如 ACTIVE / N IN TRADE / LOSS LIMIT HIT）。
   /// @param lamp 状态指示灯颜色。
   void DrawHeader(const string status, const color lamp)
   {
      int x = ScalePx(36), y = ScalePx(30), w = ScalePx(54), gateH = ScalePx(48);
      int top = MathMax(2, (int)MathRound(0.17 * gateH));
      int pillar = MathMax(1, (int)MathRound(0.115 * w));
      uint red = ColorToARGB(m_clrAccent);
      for(int i = 0; i < top; i++)
      {
         int inset = (int)MathRound((double)i / MathMax(1, top - 1) * (0.05 * w));
         DrawRect(x + inset, y + i, w - 2 * inset, 1, red);
      }

      int barY = y + (int)MathRound(0.36 * gateH);
      int barH = y + (int)MathRound(0.48 * gateH) - barY;
      int edge = (int)MathRound(0.20 * w);
      int inset = (int)MathRound(0.08 * w);
      int beam = (int)MathRound(0.09 * w);
      int xl = x + edge;
      int xr = x + w - edge - pillar;
      DrawRect(x + (w - beam) / 2, y + top, beam, barY - y - top, red);
      DrawRect(x + inset, barY, w - 2 * inset, barH, red);
      DrawRect(xl, y + top, pillar, gateH - top, red);
      DrawRect(xr, y + top, pillar, gateH - top, red);

      int nameX = x + w + ScalePx(18);
      int textX = nameX;
      int space = ScalePx(18);
      int cap   = ScalePx(27.0 * 1.45);
      int separatorY = ScalePx(22) + (int)MathRound(cap * 0.13);
      int separatorH = (int)MathRound(cap * 0.74);
      for(int i = 0; i < 5; i++)
      {
         string ch = StringSubstr("KAITO", i, 1);
         DrawLabel(textX, ScalePx(22), ch, m_fontDisplay, 27.0, m_clrPaper);
         textX += m_canvas.TextWidth(ch);
         if(i < 4)
         {
            DrawRect(textX + space / 2, separatorY, MathMax(1, ScalePx(1)), separatorH, red);
            textX += space;
         }
      }

      SetFontFace(m_fontBold, 12.5);
      int right  = m_canvas.Width() - x;
      int bw     = m_canvas.TextWidth(status) + ScalePx(40);
      int bx     = right - bw;
      int h      = ScalePx(32);
      int border = MathMax(1, ScalePx(1));
      int mark   = ScalePx(8);

      string subtitle = m_symbol + "   ·   DAY TRADING";
      double subtitleSize = 12.0;
      SetFontFace(m_fontBold, subtitleSize);
      while(subtitleSize > 8.5 && m_canvas.TextWidth(subtitle) > bx - nameX - ScalePx(12))
      {
         subtitleSize -= 0.5;
         SetFontFace(m_fontBold, subtitleSize);
      }
      DrawLabel(nameX, ScalePx(64), subtitle, m_fontBold, subtitleSize, m_clrAccent);

      DrawRect(bx, y, bw, border, 0xff49494a);
      DrawRect(bx, y + h - border, bw, border, 0xff49494a);
      DrawRect(bx, y + border, border, h - 2 * border, 0xff49494a);
      DrawRect(right - border, y + border, border, h - 2 * border, 0xff49494a);
      DrawRect(bx + ScalePx(12), y + (h - mark) / 2, mark, mark, ColorToARGB(lamp));
      DrawLabel(bx + ScalePx(28), y + h / 2, status, m_fontBold, 12.5, (lamp == m_clrLoss ? m_clrLoss : m_clrPaper), 4);
   }

public:
   /// @brief 构造函数，初始化面板默认状态与视觉主题配色。
   CKaitoPanel()
      : m_symbol(""),
        m_created(false),
        m_lastMinute(-1),
        m_lastPosCount(-1),
        m_scale(1.0),
        m_clrPaper(C'245,245,247'),
        m_clrMuted(C'148,148,156'),
        m_clrDim(C'106,106,114'),
        m_clrAccent(C'221,13,20'),
        m_clrGain(C'52,211,120'),
        m_clrLoss(C'255,92,92'),
        m_fontUi("Segoe UI"),
        m_fontBold("Segoe UI Semibold"),
        m_fontDisplay("Impact")
   {
   }

   /// @brief 析构函数，确保画布位图资源被安全销毁。
   ~CKaitoPanel()
   {
      Destroy();
   }

   /// @brief 配置面板绑定的目标品种并重置刷新缓存。
   /// @param symbol 目标交易品种名称。
   void Configure(const string symbol)
   {
      m_symbol       = symbol;
      m_lastMinute   = -1;
      m_lastPosCount = -1;
   }

   /// @brief 销毁图表上的画布位图对象并重置创建标志。
   void Destroy()
   {
      if(m_created)
         m_canvas.Destroy();
      m_created = false;
   }

   /// @brief 渲染或按分钟/持仓变化增量刷新图表信息面板。
   /// @param state 运行状态对象，读取日回撤熔断状态 lossHit。
   /// @param force true 时忽略节流条件强制重绘。
   /// @note 在参数关闭、优化模式或非可视化回测模式下自动跳过渲染，不影响运行性能。
   void Render(const SKaitoRuntimeState &state, const bool force)
   {
      if(!InpChartComments ||
         MQLInfoInteger(MQL_OPTIMIZATION) ||
         (MQLInfoInteger(MQL_TESTER) && !MQLInfoInteger(MQL_VISUAL_MODE)))
         return;

      int count    = PositionsTotal();
      datetime bar = iTime(m_symbol, PERIOD_M1, 0);
      if(!force && bar == m_lastMinute && count == m_lastPosCount)
         return;
      m_lastPosCount = count;
      m_lastMinute   = bar;

      //--- 将图表成交箭头的自动对象置于背景层，避免遮挡信息面板
      for(int i = ObjectsTotal(0) - 1; i >= 0; i--)
      {
         string name = ObjectName(0, i);
         if(StringFind(name, "#") == 0 && !ObjectGetInteger(0, name, OBJPROP_BACK))
            ObjectSetInteger(0, name, OBJPROP_BACK, true);
      }

      if(m_created && ObjectFind(0, KAITO_PANEL_NAME) < 0)
         Destroy();

      double dpi = (double)TerminalInfoInteger(TERMINAL_SCREEN_DPI);
      m_scale = 0.675 * MathMax(0.5, MathMin(2.0, InpPanelSize)) * MathMax(1.0, MathMin(4.0, dpi / 96.0));
      int w      = ScalePx(772.0 * 0.6647);
      int h      = ScalePx(772.0);
      int border = MathMax(1, ScalePx(1));

      if(!m_created)
      {
         m_created = m_canvas.CreateBitmapLabel(0, 0, KAITO_PANEL_NAME,
                                                ScalePx(16), ScalePx(30), w, h, COLOR_FORMAT_ARGB_NORMALIZE);
         if(!m_created)
            return;
         ObjectSetInteger(0, KAITO_PANEL_NAME, OBJPROP_SELECTABLE, false);
         ObjectSetInteger(0, KAITO_PANEL_NAME, OBJPROP_HIDDEN, true);
         ObjectSetInteger(0, KAITO_PANEL_NAME, OBJPROP_BACK, false);
         ObjectSetString(0, KAITO_PANEL_NAME, OBJPROP_TOOLTIP, "@REALSHARPCODE @OFFICIALSHARPCODE");
      }

      SKaitoProfitSummary own;
      SKaitoProfitSummary account;
      int buys = 0, sells = 0;
      ReadProfitStats(own, account, buys, sells);

      int n = buys + sells;
      double bal   = AccountInfoDouble(ACCOUNT_BALANCE);
      double eq    = AccountInfoDouble(ACCOUNT_EQUITY);
      double today = own.today + own.floating;
      double base  = bal - own.today;

      string status = (n > 0 ? IntegerToString(n) + " IN TRADE" : "ACTIVE");
      color  lamp   = m_clrGain;
      if(state.lossHit)
      {
         status = "LOSS LIMIT HIT";
         lamp   = m_clrLoss;
      }

      m_canvas.Erase(0xff080809);
      DrawRect(0, 0, w, border, 0xff2e2e32);
      DrawRect(0, h - border, w, border, 0xff2e2e32);
      DrawRect(0, 0, border, h, 0xff2e2e32);
      DrawRect(w - border, 0, border, h, 0xff2e2e32);
      DrawRect(0, 0, w, MathMax(2, ScalePx(7)), ColorToARGB(m_clrAccent));
      DrawHeader(status, lamp);
      DrawRule(100, true);

      int center = ScalePx(772.0 * 0.6647 / 2.0);
      DrawLabel(center, ScalePx(114), "TODAY", m_fontBold, 12.0, m_clrMuted, 1);

      string dailyCash    = FormatCash(today, true);
      double headlineSize = 40.0;
      SetFontFace(m_fontDisplay, headlineSize);
      while(headlineSize > 18.0 && m_canvas.TextWidth(dailyCash) > w - 2 * ScalePx(36))
      {
         headlineSize -= 0.5;
         SetFontFace(m_fontDisplay, headlineSize);
      }
      DrawLabel(center, ScalePx(134.0 + (40.0 - headlineSize) * 1.45 * 0.5),
                dailyCash, m_fontDisplay, headlineSize, GetProfitColor(today), 1);
      DrawLabel(center, ScalePx(196), FormatPercent(base > 0.0 ? today / base * 100.0 : 0.0),
                m_fontUi, 13.0, GetProfitColor(today), 1, 210);
      DrawRule(226, true);

      string positions = "None";
      if(n > 0)
      {
         positions = (buys == n ? IntegerToString(buys) + " Buy" :
                     (sells == n ? IntegerToString(sells) + " Sell" : IntegerToString(n) + " trades")) +
                     "   " + FormatCash(own.floating, true);
      }
      string risk = (InpRiskType == FixedLots ?
                     "Fixed   ·   " + FormatCompact(InpLots) + (InpLots == 1.0 ? " lot" : " lots") :
                     (InpRiskType == Manual ? "Manual" : EnumToString(InpRiskLevel)) + "   ·   " + FormatCompact(KaitoGetRiskPercent()) + "%");
      string dd   = (InpUseDailyDD ? (state.lossHit ? "Reached today" : DoubleToString(InpMaxDailyLossPct, 1) + "%") : "Off");

      double spreadPts = (_Point > 0.0 ? (SymbolInfoDouble(m_symbol, SYMBOL_ASK) - SymbolInfoDouble(m_symbol, SYMBOL_BID)) / _Point : 0.0);
      DrawRow(252, "Balance", FormatCash(bal), m_clrPaper);
      DrawRow(296, "Equity", FormatCash(eq), m_clrPaper);
      DrawRow(340, "Open trades", positions, n > 0 ? GetProfitColor(own.floating) : m_clrMuted);
      DrawRow(384, "Risk per trade", risk, m_clrPaper);
      DrawRow(428, "Daily loss limit", dd, InpUseDailyDD ? (state.lossHit ? m_clrLoss : m_clrPaper) : m_clrMuted);
      DrawRow(472, "Spread", DoubleToString(spreadPts, 0) + " pts", m_clrPaper);
      for(int i = 0; i < 5; i++)
         DrawRule(274 + 44 * i, false);

      DrawRule(498, true);
      DrawRect(ScalePx(36), ScalePx(512), ScalePx(4), ScalePx(12), ColorToARGB(m_clrAccent));
      DrawLabel(ScalePx(50), ScalePx(508), "NET PROFIT   ·   AFTER COMMISSION & SWAP", m_fontBold, 12.5, m_clrPaper, 0, 200);
      DrawRow(554, "Kaito profit", FormatProfitLine(own, bal), GetProfitColor(own.closed + own.floating));
      DrawRow(591, "incl. commissions", FormatCash(own.fees, true), m_clrMuted, true);
      DrawRow(625, "incl. swap", FormatCash(own.swap + own.openSwap, true), m_clrMuted, true);
      DrawRule(646, false);
      DrawRow(666, "Account profit", FormatProfitLine(account, bal), GetProfitColor(account.closed + account.floating));
      DrawRule(696, true);
      DrawLabel(center, ScalePx(712), "ERIKSSON SYSTEMS   ·   v1.10", m_fontBold, 12.0, m_clrAccent, 1);
      DrawLabel(center, ScalePx(736), "Developed by Jimmy Peter Eriksson", m_fontUi, 13.0, m_clrDim, 1);
      m_canvas.Update();
   }
};

#endif // KAITO_VISUALS_MQH
//+------------------------------------------------------------------+
