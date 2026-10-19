//+------------------------------------------------------------------+
//|                                                BalanceGrid.mq5    |
//|                 多空平衡网格 EA — 以中心价为核心的震荡策略           |
//|                                                                   |
//|  策略原理：                                                        |
//|    1. 价格首次触及中心价时，同时开多空双向仓位（对等手数）           |
//|    2. 下跌到中心价-震荡区间 → 平一半空单（落袋）                    |
//|       反弹回中心价 → 补回空单（恢复对等）                           |
//|    3. 上涨到中心价+震荡区间 → 平一半多单（落袋）                    |
//|       回落回中心价 → 补回多单（恢复对等）                           |
//|    4. 突破中心价±止损区间 → 全部清仓离场                            |
//|                                                                   |
//|  三种仓位状态：                                                     |
//|    ① 空仓（全是 0）                                                |
//|    ② 多空对等满仓                                                  |
//|    ③ 一边半仓另一边满仓（暂时失衡等待回补）                         |
//+------------------------------------------------------------------+
#property copyright   "Copyright 2025"
#property version     "1.00"
#property description "多空平衡网格 EA"
#property description "中心价双向开仓→震荡半仓止盈→回补→突破全平"

#include "InputModel.mqh"
#include <Trade\Trade.mqh>

// ═══════════════════════════════════════════════════════════════════
// 输入参数
// ═══════════════════════════════════════════════════════════════════

sinput group               "══════ 开仓设置 ══════"
input double InpCenterPrice = 4000.0;       ///< 双向开仓中心价格
input double InpLotSize     = 0.02;         ///< 单边开仓手数（多空各此手数，总持仓为双倍）
input long   InpMagic       = 20250809;     ///< EA 魔术码

sinput group               "══════ 震荡与止损 ══════"
input int    InpRangePoints = 10;           ///< 震荡区间单边距离（点数），半仓止盈触发距离
input int    InpStopLossPts = 20;           ///< 紧急止损单边距离（点数），突破后全平离场

sinput group               "══════ 其他 ══════"
input int    InpSlippage    = 30;           ///< 滑点（点数）
input bool   InpShowInfo    = true;         ///< 是否在图表显示状态信息

// ═══════════════════════════════════════════════════════════════════
// 全局变量
// ═══════════════════════════════════════════════════════════════════

BalanceGridInput gInput;            ///< 输入参数模型
CTrade           gTrade;            ///< MQL5 原生交易对象
ENUM_GRID_STATE  gState;            ///< 当前仓位状态
double           gProfitLog[50];    ///< 每笔减仓已实现盈亏（账户货币），最多 50 笔
int              gProfitCount;      ///< 已记录盈利笔数
datetime         gLastBarTime;      ///< 上一根 K 线时间，用于新 Bar 检测
bool             gEmergencyClosed;  ///< 是否因紧急止损离场（离场后本轮不再入场）
bool             IsOver;            ///初始化看看是否是大于4000

// 图表信息显示
const string     OBJ_INFO_LABEL_PREFIX = "BalanceGrid_InfoLabel_"; ///< 图表信息标签对象名前缀（每行一个对象）
const int        INFO_FONT_SIZE      = 12;                       ///< 图表信息字号（磅）
#define          INFO_LINE_COUNT     4                            ///< 图表信息行数（编译期常量，用于数组大小）
const int        INFO_LINE_HEIGHT    = 16;                       ///< 图表信息行高（像素）

// ═══════════════════════════════════════════════════════════════════
// EA 初始化
// ═══════════════════════════════════════════════════════════════════

/// @brief EA 初始化：设置交易参数、推断状态、记录初始 Bar 时间。
/// @return INIT_SUCCEEDED 或 INIT_FAILED。
int OnInit()
  {
   gInput.Init(InpCenterPrice, InpLotSize, InpRangePoints, InpStopLossPts, InpMagic, InpSlippage);

   gTrade.SetExpertMagicNumber(InpMagic);
   gTrade.SetDeviationInPoints((ulong)InpSlippage);
   gTrade.SetMarginMode();
   gTrade.LogLevel(LOG_LEVEL_ERRORS);

   gState          = DetectState();
   gProfitCount    = 0;
   gLastBarTime    = 0;
   gEmergencyClosed = false;

   double CurrentPrice=0;
   SymbolInfoDouble(Symbol(),SYMBOL_ASK,CurrentPrice);
   if(CurrentPrice>InpCenterPrice)
     {
      IsOver=true;
     }
   else
     {
      IsOver=false;
     }

   ArrayInitialize(gProfitLog, 0.0);

   EnsureInfoLabel();

   Print("═══ BalanceGrid EA 初始化完成 ═══");
   Print("中心价: ", gInput.CenterPrice,
         "  手数/边: ", gInput.LotSize,
         "  震荡: ±", gInput.RangePoints, "点",
         "  止损: ±", gInput.StopLossPoints, "点");
   Print("当前状态: ", StateToString(gState));
   return INIT_SUCCEEDED;
  }

/// @brief EA 卸载时清理。
void OnDeinit(const int reason)
  {
   Comment(""); // 清除图表注释
// 删除全部信息行标签，并清理旧版单标签对象
   for(int i = 0; i < INFO_LINE_COUNT; i++)
      ObjectDelete(0, OBJ_INFO_LABEL_PREFIX + IntegerToString(i + 1));
   ObjectDelete(0, "BalanceGrid_InfoLabel");
   Print("BalanceGrid EA 已卸载, reason=", reason);
  }

// ═══════════════════════════════════════════════════════════════════
// OnTick 主逻辑
// ═══════════════════════════════════════════════════════════════════

/// @brief 每 Tick 执行：检测新 Bar → 状态机分发 → 更新图表显示。
void OnTick()
  {
// 仅在新 Bar 时执行交易逻辑，避免同一 K 线重复触发
   datetime currentBar = iTime(_Symbol, PERIOD_CURRENT, 0);
   bool isNewBar = (currentBar != gLastBarTime);
   gLastBarTime = currentBar;

// ── 1. 紧急止损检查（每 Tick 都查） ────────────────────────
   CheckEmergencyStop();

// ── 2. 状态机（仅新 Bar 触发） ────────────────────────────

     {
      gState = DetectState();
      RunStateMachine();
     }

// ── 3. 刷新图表信息 ──────────────────────────────────────
   if(InpShowInfo)
      UpdateChartInfo();
  }

/// @brief 确保图表信息标签已创建：每行一个独立 OBJ_LABEL，并重新应用全部显示属性。
/// @note 面板锚定在图表左上角（与旧版 Comment 显示位置一致）；每行独立标签可避免
///       策略测试器对单个多行标签渲染高度不足导致的内容裁剪。不显式设置字体，
///       使用 MT5 默认字体（中文由系统字体链接渲染）；OBJ_LABEL 不支持
///       OBJPROP_BGCOLOR，故不设置背景色；文本以白字前景显示，避免被 K 线遮挡。
///       对象创建失败时跳过该行，不重试。
void EnsureInfoLabel()
  {
   for(int i = 0; i < INFO_LINE_COUNT; i++)
     {
      string name = OBJ_INFO_LABEL_PREFIX + IntegerToString(i + 1);
      if(ObjectFind(0, name) < 0)
        {
         if(!ObjectCreate(0, name, OBJ_LABEL, 0, 0, 0))
            continue;
        }
      ObjectSetInteger(0, name, OBJPROP_CORNER, CORNER_LEFT_UPPER);
      ObjectSetInteger(0, name, OBJPROP_XDISTANCE, 10);
      ObjectSetInteger(0, name, OBJPROP_YDISTANCE, 12 + i * INFO_LINE_HEIGHT);
      ObjectSetInteger(0, name, OBJPROP_FONTSIZE, INFO_FONT_SIZE);
      ObjectSetInteger(0, name, OBJPROP_COLOR, clrWhite);
      ObjectSetInteger(0, name, OBJPROP_BACK, false);
      ObjectSetInteger(0, name, OBJPROP_SELECTABLE, false);
      ObjectSetInteger(0, name, OBJPROP_HIDDEN, true);
     }
  }

// ═══════════════════════════════════════════════════════════
// 状态检测
// ═══════════════════════════════════════════

/// @brief 根据当前多空持仓数量推断仓位状态。
/// @return 当前 ENUM_GRID_STATE。
ENUM_GRID_STATE DetectState()
  {
   int longCnt  = CountPositions(POSITION_TYPE_BUY);
   int shortCnt = CountPositions(POSITION_TYPE_SELL);

   if(longCnt == 0 && shortCnt == 0)
     {

      double CurrentPrice=0;
      SymbolInfoDouble(Symbol(),SYMBOL_ASK,CurrentPrice);
      if(CurrentPrice>InpCenterPrice)
        {
         IsOver=true;
        }
      else
        {
         IsOver=false;
        }
      return EMPTY;

     }

// 多空都有持仓 → 可能是 BALANCED 或 一边半仓
   if(longCnt > 0 && shortCnt > 0)
     {
      double longVol  = TotalVolume(POSITION_TYPE_BUY);
      double shortVol = TotalVolume(POSITION_TYPE_SELL);

      double diff = MathAbs(longVol - shortVol);
      // 允许 10% 手数误差
      if(diff < gInput.LotSize * 0.15)
         return BALANCED;

      if(longVol < shortVol)
         return LONG_PARTIAL;   // 多单少了（多单被减仓）
      else
         return SHORT_PARTIAL;  // 空单少了（空单被减仓）
     }

// 只剩单边仓位（极端情况，应紧急处理）
   if(longCnt > 0 && shortCnt == 0)
      return LONG_PARTIAL;
   if(shortCnt > 0 && longCnt == 0)
      return SHORT_PARTIAL;

   return EMPTY;
  }

// ═══════════════════════════════════════════════════════════════════
// 状态机核心
// ═══════════════════════════════════════════════════════════════════

/// @brief 根据当前状态执行对应的交易操作。
void RunStateMachine()
  {
   double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK);

   switch(gState)
     {
      case EMPTY:
         TryInitialEntry(bid, ask);
         break;

      case BALANCED:
         ProcessBalanced(bid, ask);
         break;

      case SHORT_PARTIAL:
         ProcessShortPartial(bid, ask);
         break;

      case LONG_PARTIAL:
         ProcessLongPartial(bid, ask);
         break;
     }
  }

// ═══════════════════════════════════════════════════════════════════
// EMPTY → 首次入场
// ═══════════════════════════════════════════════════════════════════

/// @brief 空仓时检测价格是否触及中心价，触及则双向开仓。
/// @param bid 当前卖价
/// @param ask 当前买价
void TryInitialEntry(double bid, double ask)
  {
   double center = gInput.CenterPrice;

// 只有当价格在中心价附近一个小范围内才触发（避免远离时盲目开仓）
   if((IsOver&&bid<4000)||(!IsOver&&bid>4000))
     {
      // 双向同时开仓
      bool longOk  = OpenMarketOrder(ORDER_TYPE_BUY,  gInput.LotSize, gInput.ShortStopPrice(), 0);
      bool shortOk = OpenMarketOrder(ORDER_TYPE_SELL, gInput.LotSize, gInput.LongStopPrice(),  0);

      if(longOk && shortOk)
        {
         gState = BALANCED;
         Print("═══ 首次入场：多空双向开仓成功 ═══");
         Print("  多单手数: ", gInput.LotSize, "  止损: ", gInput.ShortStopPrice());
         Print("  空单手数: ", gInput.LotSize, "  止损: ", gInput.LongStopPrice());
        }
      else
        {
         // 部分成交 → 立即平掉已成交的，回到空仓
         Print("⚠ 双向开仓未完全成交，回滚已开仓位");
         if(longOk)
            CloseAllPositions(POSITION_TYPE_BUY);
         if(shortOk)
            CloseAllPositions(POSITION_TYPE_SELL);
         gState = EMPTY;
        }
     }


  }

// ═══════════════════════════════════════════════════════════════════
// BALANCED → 检测减仓触发
// ═══════════════════════════════════════════════════════════════════

/// @brief 多空对等满仓时检测是否需要半仓止盈。
/// @param bid 当前卖价
/// @param ask 当前买价
void ProcessBalanced(double bid, double ask)
  {
// 空头减仓触发：价格跌到中心价 - 震荡区间
   double  _a_price=gInput.ShortReducePrice();
   if(bid <=_a_price)
     {
      double profit = ReduceHalf(POSITION_TYPE_SELL);
      if(profit != 0)
        {
         LogProfit(profit);
         gState = SHORT_PARTIAL;
         Print("═══ 空单减半止盈 @ ", bid, "  盈利: ", profit, " ═══");
        }
      return;
     }
   double  _b_price=gInput.LongReducePrice();
// 多头减仓触发：价格涨到中心价 + 震荡区间
   if(ask >= _b_price)
     {
      double profit = ReduceHalf(POSITION_TYPE_BUY);
      if(profit != 0)
        {
         LogProfit(profit);
         gState = LONG_PARTIAL;
         Print("═══ 多单减半止盈 @ ", ask, "  盈利: ", profit, " ═══");
        }
     }
  }

// ═══════════════════════════════════════════════════════════════════
// SHORT_PARTIAL → 空单已减半，等待价格回到中心价补回空单
// ═══════════════════════════════════════════════════════════════════

/// @brief 空单半仓状态：若价格反弹回中心价则补回空单，恢复对等。
/// @param bid 当前卖价
/// @param ask 当前买价
void ProcessShortPartial(double bid, double ask)
  {
// 价格回到中心价上方 → 补回空单
   if(bid >= gInput.CenterPrice)
     {
      double longVol  = TotalVolume(POSITION_TYPE_BUY);
      double shortVol = TotalVolume(POSITION_TYPE_SELL);
      double needLots = longVol - shortVol;
      needLots = NormalizeDouble(needLots, 2);

      if(needLots >= SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN))
        {
         bool ok = OpenMarketOrder(ORDER_TYPE_SELL, needLots, gInput.LongStopPrice(), 0);
         if(ok)
           {
            gState = BALANCED;
            Print("═══ 补回空单: ", needLots, " 手 @ ", bid, " ═══");
           }
        }
     }
  }

// ═══════════════════════════════════════════════════════════════════
// LONG_PARTIAL → 多单已减半，等待价格回到中心价补回多单
// ═══════════════════════════════════════════════════════════════════

/// @brief 多单半仓状态：若价格回落回中心价则补回多单，恢复对等。
/// @param bid 当前卖价
/// @param ask 当前买价
void ProcessLongPartial(double bid, double ask)
  {
// 价格回到中心价下方 → 补回多单
   if(ask <= gInput.CenterPrice)
     {
      double longVol  = TotalVolume(POSITION_TYPE_BUY);
      double shortVol = TotalVolume(POSITION_TYPE_SELL);
      double needLots = shortVol - longVol;
      needLots = NormalizeDouble(needLots, 2);

      if(needLots >= SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN))
        {
         bool ok = OpenMarketOrder(ORDER_TYPE_BUY, needLots, gInput.ShortStopPrice(), 0);
         if(ok)
           {
            gState = BALANCED;
            Print("═══ 补回多单: ", needLots, " 手 @ ", ask, " ═══");
           }
        }
     }
  }

// ═══════════════════════════════════════════════════════════════════
// 紧急止损
// ═══════════════════════════════════════════════════════════════════

/// @brief 每 Tick 检查：若价格突破止损边界，全平离场。
void CheckEmergencyStop()
  {
   if(gState == EMPTY)
      return;

   double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
   double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK);

// 跌破下限（空头止损边界） 或 突破上限（多头止损边界）
   if(bid <= gInput.ShortStopPrice() || ask >= gInput.LongStopPrice())
     {
      double finalProfit = TotalProfit();
      CloseAllPositions(POSITION_TYPE_BUY);
      CloseAllPositions(POSITION_TYPE_SELL);

      gState           = EMPTY;
      gEmergencyClosed = true;

      Print("════════════════════════════════════");
      Print("⚠ 紧急止损触发！全部清仓离场。");
      Print("  当前 Bid: ", bid, "  Ask: ", ask);
      Print("  止损下限: ", gInput.ShortStopPrice(),
            "  止损上限: ", gInput.LongStopPrice());
      Print("  最终离场盈亏: ", finalProfit);
      Print("════════════════════════════════════");

      double CurrentPrice=0;
      SymbolInfoDouble(Symbol(),SYMBOL_ASK,CurrentPrice);
      if(CurrentPrice>InpCenterPrice)
        {
         IsOver=true;
        }
      else
        {
         IsOver=false;
        }
     }
  }

// ═══════════════════════════════════════════════════════════════════
// 交易操作封装
// ═══════════════════════════════════════════════════════════════════

/// @brief 市价开仓。
/// @param type   订单类型（ORDER_TYPE_BUY 或 ORDER_TYPE_SELL）
/// @param lots   开仓手数
/// @param sl     止损价格（0 表示不设止损）
/// @param tp     止盈价格（0 表示不设止盈）
/// @return 成交成功返回 true
bool OpenMarketOrder(ENUM_ORDER_TYPE type, double lots, double sl, double tp)
  {
   double price = (type == ORDER_TYPE_BUY)
                  ? SymbolInfoDouble(_Symbol, SYMBOL_ASK)
                  : SymbolInfoDouble(_Symbol, SYMBOL_BID);

   sl = NormalizeDouble(sl, (int)SymbolInfoInteger(_Symbol, SYMBOL_DIGITS));
   tp = NormalizeDouble(tp, (int)SymbolInfoInteger(_Symbol, SYMBOL_DIGITS));

   bool ok = gTrade.PositionOpen(_Symbol, type, lots, price, sl, tp, "BalanceGrid");
   if(!ok)
      Print("开仓失败: ", type == ORDER_TYPE_BUY ? "BUY" : "SELL",
            "  手数=", lots, "  错误=", gTrade.ResultRetcodeDescription());
   return ok;
  }

/// @brief 对指定方向持仓平掉约一半手数，返回平仓实现的盈亏。
/// @param posType POSITION_TYPE_BUY 或 POSITION_TYPE_SELL
/// @return 平仓实现的盈亏（账户货币），若未平掉返回 0
double ReduceHalf(ENUM_POSITION_TYPE posType)
  {
   double totalVol = TotalVolume(posType);
   if(totalVol <= 0)
      return 0;

   double halfLot = NormalizeDouble(totalVol * 0.5, 2);
   double minLot  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   if(halfLot < minLot)
      return 0;

   double totalProfit = 0;
   double remaining   = halfLot;

   for(int i = PositionsTotal() - 1; i >= 0 && remaining >= minLot; i--)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC)  != InpMagic)
         continue;
      if(PositionGetInteger(POSITION_TYPE)   != posType)
         continue;

      double posVol = PositionGetDouble(POSITION_VOLUME);
      double closeVol = MathMin(remaining, posVol);
      closeVol = NormalizeDouble(closeVol, 2);

      if(closeVol >= minLot)
        {
         // 记录平仓前浮动盈亏作为这部分仓位的已实现盈亏估算
         double posProfit = PositionGetDouble(POSITION_PROFIT);
         double ratio = closeVol / posVol;
         totalProfit += posProfit * ratio;

         if(gTrade.PositionClosePartial(ticket, closeVol))
            remaining -= closeVol;
         else
            Print("减仓失败: ticket=", ticket, "  错误=", gTrade.ResultRetcodeDescription());
        }
     }

   return NormalizeDouble(totalProfit, 2);
  }

/// @brief 平掉指定方向的所有持仓。
/// @param posType POSITION_TYPE_BUY 或 POSITION_TYPE_SELL
void CloseAllPositions(ENUM_POSITION_TYPE posType)
  {
   for(int i = PositionsTotal() - 1; i >= 0; i--)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC)  != InpMagic)
         continue;
      if(PositionGetInteger(POSITION_TYPE)   != posType)
         continue;

      if(!gTrade.PositionClose(ticket))
         Print("平仓失败: ticket=", ticket, "  错误=", gTrade.ResultRetcodeDescription());
     }
  }

// ═══════════════════════════════════════════════════════════════════
// 查询统计
// ═══════════════════════════════════════════════════════════════════

/// @brief 统计指定方向持仓单数。
int CountPositions(ENUM_POSITION_TYPE posType)
  {
   int cnt = 0;
   for(int i = 0; i < PositionsTotal(); i++)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC)  != InpMagic)
         continue;
      if(PositionGetInteger(POSITION_TYPE)   == posType)
         cnt++;
     }
   return cnt;
  }

/// @brief 统计指定方向总持仓手数。
double TotalVolume(ENUM_POSITION_TYPE posType)
  {
   double vol = 0;
   for(int i = 0; i < PositionsTotal(); i++)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC)  != InpMagic)
         continue;
      if(PositionGetInteger(POSITION_TYPE)   == posType)
         vol += PositionGetDouble(POSITION_VOLUME);
     }
   return vol;
  }

/// @brief 统计全部持仓浮动盈亏（账户货币）。
double TotalProfit()
  {
   double p = 0;
   for(int i = 0; i < PositionsTotal(); i++)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC)  != InpMagic)
         continue;
      p += PositionGetDouble(POSITION_PROFIT);
     }
   return p;
  }

/// @brief 查询多单总浮动盈亏。
double LongProfit()
  {
   double p = 0;
   for(int i = 0; i < PositionsTotal(); i++)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC)  != InpMagic)
         continue;
      if(PositionGetInteger(POSITION_TYPE)   == POSITION_TYPE_BUY)
         p += PositionGetDouble(POSITION_PROFIT);
     }
   return p;
  }

/// @brief 查询空单总浮动盈亏。
double ShortProfit()
  {
   double p = 0;
   for(int i = 0; i < PositionsTotal(); i++)
     {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC)  != InpMagic)
         continue;
      if(PositionGetInteger(POSITION_TYPE)   == POSITION_TYPE_SELL)
         p += PositionGetDouble(POSITION_PROFIT);
     }
   return p;
  }

// ═══════════════════════════════════════════════════════════════════
// 盈利日志与图表显示
// ═══════════════════════════════════════════════════════════════════

/// @brief 记录一笔减仓盈利到日志数组。
void LogProfit(double profit)
  {
   if(gProfitCount < 50)
     {
      gProfitLog[gProfitCount] = profit;
      gProfitCount++;
     }
   else
     {
      // 数组满时移除最早记录
      for(int i = 0; i < 49; i++)
         gProfitLog[i] = gProfitLog[i + 1];
      gProfitLog[49] = profit;
     }
  }

/// @brief 刷新图表信息标签文本：汇总状态、持仓、盈亏与止损边界，逐行写回独立标签。
/// @note 仅在 InpShowInfo 开启时由 OnTick 调用；内容固定 4 行、每行一个标签，
///       确保在较短的图表（含策略测试器可视化窗口）中完整显示、不被裁剪。
void UpdateChartInfo()
  {
   string currency = AccountInfoString(ACCOUNT_CURRENCY);

// 累计已实现盈亏（账户货币）
   double cumulative = 0;
   for(int i = 0; i < gProfitCount; i++)
      cumulative += gProfitLog[i];

   string lines[INFO_LINE_COUNT];

// 紧急止损离场时用状态行提示，避免增加行数超出短图表高度
   string state = gEmergencyClosed ? "!! 紧急止损离场（重载 EA 可重置）" : StateToString(gState);
   lines[0] = "═══ BalanceGrid 多空平衡网格 EA ═══";
   lines[1] = "状态: " + state
              + "  中心价: " + DoubleToString(gInput.CenterPrice, _Digits);
   lines[2] = "Bid: " + DoubleToString(SymbolInfoDouble(_Symbol, SYMBOL_BID), _Digits)
              + "  Ask: " + DoubleToString(SymbolInfoDouble(_Symbol, SYMBOL_ASK), _Digits)
              + "  多手: " + DoubleToString(TotalVolume(POSITION_TYPE_BUY), 2)
              + "  空手: " + DoubleToString(TotalVolume(POSITION_TYPE_SELL), 2);

// 减仓记录保留笔数和最近 3 笔数值，避免行过长
   lines[3] = "多盈: " + DoubleToString(LongProfit(), 2)
              + "  空盈: " + DoubleToString(ShortProfit(), 2)
              + "  浮动: " + DoubleToString(TotalProfit(), 2) + " " + currency
              + "  已实现: " + DoubleToString(cumulative, 2) + " " + currency
              + "  减仓(" + IntegerToString(gProfitCount) + "): ";
   if(gProfitCount == 0)
      lines[3] += "无";
   else
     {
      int start = MathMax(0, gProfitCount - 3);
      for(int i = start; i < gProfitCount; i++)
        {
         lines[3] += DoubleToString(gProfitLog[i], 2);
         if(i < gProfitCount - 1)
            lines[3] += ", ";
        }
      if(start > 0)
         lines[3] += ", ...";
     }
   lines[3] += "  止损: " + DoubleToString(gInput.ShortStopPrice(), _Digits)
               + "~" + DoubleToString(gInput.LongStopPrice(), _Digits);

   EnsureInfoLabel();
   for(int i = 0; i < INFO_LINE_COUNT; i++)
      ObjectSetString(0, OBJ_INFO_LABEL_PREFIX + IntegerToString(i + 1),
                      OBJPROP_TEXT, lines[i]);
  }

/// @brief 将 ENUM_GRID_STATE 转为中文描述。
string StateToString(ENUM_GRID_STATE s)
  {
   switch(s)
     {
      case EMPTY:
         return "空仓（等待入场）";
      case BALANCED:
         return "多空对等满仓";
      case SHORT_PARTIAL:
         return "空单已减半（等待回补）";
      case LONG_PARTIAL:
         return "多单已减半（等待回补）";
      default:
         return "未知";
     }
  }
//+------------------------------------------------------------------+
