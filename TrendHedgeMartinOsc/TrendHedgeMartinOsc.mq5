//+------------------------------------------------------------------+
//|                                         TrendHedgeMartinOsc.mq5  |
//|             趋势对冲马丁 EA：趋势层(EMA/ADX/MACD) + 震荡层(RSI/Stoch) |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"
#property version   "1.00"
#property description "趋势对冲马丁 EA（趋势 + 震荡指标）"
#property description "H1 定趋势，M15 定进场；顺势首单 + 马丁加仓 + 三种可选对冲"

#include <Trade/Trade.mqh>
#include "Include/PositionHelper.mqh"
#include "Include/RiskManager.mqh"
#include "Include/MartingaleManager.mqh"
#include "Include/TrendSignal.mqh"
#include "Include/HedgeManager.mqh"

// ═══════════════════════════════════════════════════════════════════
// 输入参数
// ═══════════════════════════════════════════════════════════════════

sinput group "---------- 基础参数 ----------"
input long            InpMagic            = 20260101;  ///< 本 EA 魔术码（对冲组自动使用 +1）
input string          InpSymbol           = "";        ///< 交易品种（空 = 当前图表品种）
input ENUM_TIMEFRAMES InpTimeframeTrend   = PERIOD_H1; ///< 趋势判定周期
input ENUM_TIMEFRAMES InpTimeframeEntry   = PERIOD_M15;///< 进场判定周期
input bool            InpUseClosedBar     = true;      ///< 使用已收盘 K 线（shift=1）

sinput group "---------- 趋势层（EMA/ADX/MACD） ----------"
input int             InpEmaFast          = 50;        ///< 趋势 EMA 快线周期
input int             InpEmaSlow          = 200;       ///< 趋势 EMA 慢线周期
input int             InpAdxPeriod        = 14;        ///< ADX 周期
input int             InpAdxMin           = 20;        ///< ADX 趋势强度阈值（0..100）
input bool            InpUseMacdFilter    = false;     ///< 启用 MACD 共振过滤
input int             InpMacdFast         = 12;        ///< MACD 快线周期
input int             InpMacdSlow         = 26;        ///< MACD 慢线周期
input int             InpMacdSignal       = 9;         ///< MACD 信号线周期

sinput group "---------- 震荡层（RSI/Stochastic） ----------"
input int             InpRsiPeriod        = 14;        ///< RSI 周期
input double          InpRsiMaxLong       = 70.0;      ///< 多头进场 RSI 上限（高于等于视为超买不追多）
input double          InpRsiMinShort      = 30.0;      ///< 空头进场 RSI 下限（低于等于视为超卖不追空）
input int             InpStochK           = 5;         ///< Stochastic %K 周期
input int             InpStochD           = 3;         ///< Stochastic %D 周期
input int             InpStochSlowing     = 3;         ///< Stochastic 平滑周期
input bool            InpUsePullback      = true;      ///< true=金叉/死叉回调；false=K/D 排列
input bool            InpUseBreakout       = false;    ///< 启用突破过滤
input int             InpBreakoutBars     = 20;        ///< 突破窗口 K 线数

sinput group "---------- 马丁加仓 ----------"
input double          InpBaseLot          = 0.01;      ///< 首单手数
input double          InpLotMultiplier    = 1.50;      ///< 加仓倍数
input string          InpGridStepList     = "300 450 600 800"; ///< 加仓间距（点）列表
input int             InpMaxOrders        = 6;         ///< 同向最大单数
input double          InpMaxLotPerOrder   = 0.50;      ///< 单笔最大手数
input double          InpMaxTotalLots     = 2.00;      ///< 同向总手数上限

sinput group "---------- 对冲（默认全部关闭） ----------"
input bool            InpHedgeHeadToTail   = false;    ///< 启用同向首尾对冲
input bool            InpHedgeTrendReverse = false;    ///< 启用趋势反转锁仓
input bool            InpHedgeEquityLock   = false;    ///< 启用权益锁仓
input int             InpHedgeStartOrder   = 8;        ///< 首尾对冲起始单数
input double          InpEquityLockPercent = 10.0;     ///< 权益锁仓触发浮亏比例（%）

sinput group "---------- 止盈止损 ----------"
input string          InpTakeProfitList   = "300 200 120"; ///< 按单数分档均价止盈（点）列表
input double          InpEquityStopPercent = 15.0;     ///< 净值回撤熔断比例（%）
input double          InpDailyLossLimit   = 500.0;     ///< 当日亏损熔断（账户货币）

sinput group "---------- 执行 ----------"
input int             InpSlippage         = 30;        ///< 最大滑点（点）
input int             InpMaxSpreadPoints  = 50;        ///< 最大点差（点）
input int             InpMaxDailyOrders   = 10;        ///< 每日最大开仓次数
input int             InpMaxHoldMinutes   = 0;         ///< 单仓最长持仓分钟（0=不限）

// ═══════════════════════════════════════════════════════════════════
// 全局变量
// ═══════════════════════════════════════════════════════════════════

CTrade             g_trade;              ///< 主趋势组交易对象
CTrendSignal       g_signal;             ///< 趋势+震荡信号计算器
CMartingaleManager g_martingale;         ///< 马丁加仓管理器
CHedgeManager      g_hedge;              ///< 对冲管理器

string             g_symbol;             ///< 实际交易品种
long               g_magicTrend;         ///< 主趋势组魔术码
long               g_magicHedge;         ///< 对冲组魔术码
double             g_tpPoints[];         ///< 均价止盈分档点数列表（单位：点）

ENUM_TREND_SIGNAL  g_prevTrend;          ///< 上一次趋势信号，用于检测趋势反转
double             g_peakEquity;         ///< 本次运行净值峰值（用于回撤计算）
datetime           g_lastDay;            ///< 最近一次服务器自然日零点，用于日重置
datetime           g_lastEntryBarTime;   ///< 最近一次首单开仓对应的已收盘 K 线时间
int                g_dailyOrders;        ///< 当日已开仓次数（趋势组开仓）
bool               g_tradingHalted;      ///< 当日是否已触发风控停止开新仓

// 前向声明
bool               ValidateInputs();
void               UpdateDailyState();
bool               RiskStopTriggered();
void               LiquidateAll(const string reason);
void               CloseExpiredGroups();
void               ManagePositions(const ENUM_TREND_SIGNAL trend);
void               TryOpenInitial(const ENUM_TREND_SIGNAL trend);
void               TryAddPosition(const ENUM_POSITION_TYPE dir);
void               TryTakeProfit(const ENUM_POSITION_TYPE dir);
bool               OpenTrendPosition(const ENUM_POSITION_TYPE type, const double volume, const string comment);
double             GetTakeProfitPoints(const int count);
ENUM_POSITION_TYPE TrendToPositionType(const ENUM_TREND_SIGNAL trend);

//+------------------------------------------------------------------+
//| EA 初始化                                                          |
//+------------------------------------------------------------------+
/// @brief 初始化：校验参数、选择品种、创建信号句柄并初始化各管理器。
/// @return INIT_SUCCEEDED；参数错误或句柄创建失败返回 INIT_FAILED / INIT_PARAMETERS_INCORRECT。
int OnInit()
  {
   if(!ValidateInputs())
      return INIT_PARAMETERS_INCORRECT;

   g_symbol = (InpSymbol == "") ? _Symbol : InpSymbol;
   if(!SymbolSelect(g_symbol, true))
     {
      PrintFormat("无法选择交易品种：%s", g_symbol);
      return INIT_FAILED;
     }

   g_magicTrend = InpMagic;
   g_magicHedge = InpMagic + 1;

   g_trade.SetExpertMagicNumber(g_magicTrend);
   g_trade.SetDeviationInPoints((ulong)InpSlippage);
   g_trade.LogLevel(LOG_LEVEL_ERRORS);

   STrendSignalParams signalParams;
   signalParams.emaFast        = InpEmaFast;
   signalParams.emaSlow        = InpEmaSlow;
   signalParams.adxPeriod      = InpAdxPeriod;
   signalParams.adxMin         = InpAdxMin;
   signalParams.useMacd        = InpUseMacdFilter;
   signalParams.macdFast       = InpMacdFast;
   signalParams.macdSlow       = InpMacdSlow;
   signalParams.macdSignal     = InpMacdSignal;
   signalParams.rsiPeriod      = InpRsiPeriod;
   signalParams.rsiMaxLong     = InpRsiMaxLong;
   signalParams.rsiMinShort    = InpRsiMinShort;
   signalParams.stochK         = InpStochK;
   signalParams.stochD         = InpStochD;
   signalParams.stochSlowing   = InpStochSlowing;
   signalParams.usePullback    = InpUsePullback;
   signalParams.useBreakout    = InpUseBreakout;
   signalParams.breakoutBars   = InpBreakoutBars;
   signalParams.useClosedBar   = InpUseClosedBar;

   if(!g_signal.Init(g_symbol, InpTimeframeTrend, InpTimeframeEntry, signalParams))
      return INIT_FAILED;

   if(!g_martingale.Init(g_symbol, InpBaseLot, InpLotMultiplier, InpGridStepList,
                         InpMaxOrders, InpMaxLotPerOrder, InpMaxTotalLots))
     {
      Print("马丁参数或间距列表无效。");
      g_signal.Deinit();
      return INIT_FAILED;
     }

   // 止盈列表解析失败则本次运行禁用均价止盈
   if(!ParsePointList(InpTakeProfitList, g_tpPoints))
     {
      ArrayResize(g_tpPoints, 0);
      Print("止盈列表解析失败，本次运行禁用均价止盈。");
     }

   g_hedge.Init(g_symbol, g_magicTrend, InpBaseLot, InpHedgeStartOrder,
                InpHedgeHeadToTail, InpHedgeTrendReverse, InpHedgeEquityLock,
                InpEquityLockPercent, InpSlippage);

   if(AccountInfoInteger(ACCOUNT_MARGIN_MODE) != ACCOUNT_MARGIN_MODE_RETAIL_HEDGING)
      Print("警告：当前账户非零售对冲模式，反向持仓可能无法共存。");

   g_prevTrend         = TREND_NONE;
   g_peakEquity        = AccountInfoDouble(ACCOUNT_EQUITY);
   g_lastDay           = (datetime)(TimeCurrent() - (TimeCurrent() % 86400));
   g_lastEntryBarTime  = 0;
   g_dailyOrders       = 0;
   g_tradingHalted     = false;

   return INIT_SUCCEEDED;
  }

//+------------------------------------------------------------------+
//| EA 反初始化                                                         |
//+------------------------------------------------------------------+
/// @brief 反初始化：释放全部指标句柄。指标在 OnInit 创建，无计时器/文件/套接字需额外关闭。
/// @param reason 反初始化原因（UNINIT_REASON_*）。
void OnDeinit(const int reason)
  {
   g_signal.Deinit();
  }

//+------------------------------------------------------------------+
//| Tick 主流程                                                         |
//+------------------------------------------------------------------+
/// @brief 每 tick 主流程：日重置 → 风控 → 过期持仓 → 信号 → 进场/加仓/止盈 → 对冲。
void OnTick()
  {
   UpdateDailyState();

   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   if(equity > g_peakEquity)
      g_peakEquity = equity;

   if(RiskStopTriggered())
      return;

   CloseExpiredGroups();

   ENUM_TREND_SIGNAL trend = g_signal.GetTrendSignal();

   // 趋势反转时触发锁仓（仅当两次都是有效趋势且方向不同）
   if(trend != TREND_NONE && g_prevTrend != TREND_NONE && trend != g_prevTrend)
      g_hedge.OnTrendChanged(g_prevTrend, trend);
   g_prevTrend = trend;

   ManagePositions(trend);

   g_hedge.ManageHeadToTailPairs();
   g_hedge.ManageTrendReverseLock();
   g_hedge.ManageEquityLock(GetFloatingDrawdownPercent());
  }

//+------------------------------------------------------------------+
//| 参数校验                                                           |
//+------------------------------------------------------------------+
/// @brief 校验输入参数的基础范围。
/// @return 参数合法返回 true。
bool ValidateInputs()
  {
   if(InpEmaFast <= 0 || InpEmaSlow <= 0 || InpEmaFast >= InpEmaSlow)
     {
      Print("EMA 周期必须大于 0 且快线小于慢线。");
      return false;
     }
   if(InpAdxPeriod <= 0 || InpAdxMin < 0 || InpAdxMin > 100)
     {
      Print("ADX 参数非法：周期需大于 0，阈值需在 0..100。");
      return false;
     }
   if(InpRsiPeriod <= 0 || InpRsiMaxLong <= 0.0 || InpRsiMinShort <= 0.0)
     {
      Print("RSI 参数非法。");
      return false;
     }
   if(InpStochK <= 0 || InpStochD <= 0 || InpStochSlowing <= 0)
     {
      Print("Stochastic 参数非法。");
      return false;
     }
   if(InpBaseLot <= 0.0 || InpLotMultiplier <= 0.0 || InpMaxOrders <= 0 ||
      InpMaxLotPerOrder <= 0.0 || InpMaxTotalLots <= 0.0)
     {
      Print("马丁参数非法。");
      return false;
     }
   if(InpEquityStopPercent < 0.0 || InpEquityLockPercent < 0.0 || InpDailyLossLimit < 0.0)
     {
      Print("风控参数非法。");
      return false;
     }
   if(InpSlippage < 0 || InpMaxSpreadPoints < 0 || InpMaxDailyOrders < 0 || InpMaxHoldMinutes < 0)
     {
      Print("执行参数非法：滑点、点差上限、每日开仓次数与最长持仓分钟不能为负。");
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 每日状态重置                                                        |
//+------------------------------------------------------------------+
/// @brief 检测服务器自然日变化，重置当日开仓计数、风控熔断与静态锁仓状态。
void UpdateDailyState()
  {
   datetime today = (datetime)(TimeCurrent() - (TimeCurrent() % 86400));
   if(today != g_lastDay)
     {
      g_lastDay       = today;
      g_dailyOrders   = 0;
      g_tradingHalted = false;
      g_hedge.ResetEquityLock();
     }
  }

//+------------------------------------------------------------------+
//| 风控熔断检查                                                        |
//+------------------------------------------------------------------+
/// @brief 检查净值回撤与当日亏损是否触发熔断；触发则全平并当日停止开新仓。
/// @return 已触发熔断返回 true。
bool RiskStopTriggered()
  {
   double equity = AccountInfoDouble(ACCOUNT_EQUITY);

   double drawdownPercent = 0.0;
   if(g_peakEquity > 0.0)
      drawdownPercent = (g_peakEquity - equity) / g_peakEquity * 100.0;

   if(InpEquityStopPercent > 0.0 && drawdownPercent >= InpEquityStopPercent)
     {
      LiquidateAll(StringFormat("净值回撤熔断（%.2f%% >= %.2f%%）", drawdownPercent, InpEquityStopPercent));
      return true;
     }

   if(InpDailyLossLimit > 0.0)
     {
      double pnl = GetTodayRealizedPnl(g_symbol, g_magicTrend);
      if(pnl <= -InpDailyLossLimit)
        {
         LiquidateAll(StringFormat("当日亏损熔断（%.2f <= -%.2f）", pnl, InpDailyLossLimit));
         return true;
        }
     }
   return false;
  }

//+------------------------------------------------------------------+
//| 全平并停止当日开新仓                                                  |
//+------------------------------------------------------------------+
/// @brief 全平本 EA 全部持仓并设置当日停止开新仓标志。
/// @param reason 触发原因说明（用于日志）。
void LiquidateAll(const string reason)
  {
   CloseAllEaPositions(g_symbol, g_magicTrend, g_trade);
   g_tradingHalted = true;
   g_hedge.ResetEquityLock();
   PrintFormat("风控触发：%s，已全平并当日停止开新仓。", reason);
  }

//+------------------------------------------------------------------+
//| 过期持仓组平仓                                                       |
//+------------------------------------------------------------------+
/// @brief 对超过最长持仓时间的主趋势组整组平仓（按最老持仓判断）。
void CloseExpiredGroups()
  {
   if(InpMaxHoldMinutes <= 0)
      return;

   datetime limit = TimeCurrent() - (datetime)(InpMaxHoldMinutes * 60);

   SPositionSnapshot list[];
   int count = CollectPositionsByMagicDirection(g_symbol, g_magicTrend, POSITION_TYPE_BUY, list);
   int oldest = GetOldestIndex(list);
   if(count > 0 && oldest >= 0 && list[oldest].open_time <= limit)
      ClosePositionTickets(list, g_trade);

   count = CollectPositionsByMagicDirection(g_symbol, g_magicTrend, POSITION_TYPE_SELL, list);
   oldest = GetOldestIndex(list);
   if(count > 0 && oldest >= 0 && list[oldest].open_time <= limit)
      ClosePositionTickets(list, g_trade);
  }

//+------------------------------------------------------------------+
//| 持仓管理：止盈双向 + 当前趋势同向进场/加仓                              |
//+------------------------------------------------------------------+
/// @brief 管理持仓：先检查双向均价止盈，再按当前趋势执行首单或马丁加仓。
/// @param trend 当前趋势信号。
void ManagePositions(const ENUM_TREND_SIGNAL trend)
  {
   TryTakeProfit(POSITION_TYPE_BUY);
   TryTakeProfit(POSITION_TYPE_SELL);

   if(trend == TREND_NONE)
      return;

   ENUM_POSITION_TYPE dir = TrendToPositionType(trend);
   int count = CountPositions(g_symbol, g_magicTrend, dir);
   if(count == 0)
     {
      TryOpenInitial(trend);
      return;
     }

   TryAddPosition(dir);
  }

//+------------------------------------------------------------------+
//| 首单进场                                                           |
//+------------------------------------------------------------------+
/// @brief 在无同向持仓时按震荡层进场信号开首单，并做同 bar 防重复。
/// @param trend 当前趋势信号。
void TryOpenInitial(const ENUM_TREND_SIGNAL trend)
  {
   if(g_tradingHalted)
      return;
   if(g_dailyOrders >= InpMaxDailyOrders)
      return;

   ENUM_ENTRY_SIGNAL entry = g_signal.GetEntrySignal(trend);
   if(entry == ENTRY_NONE)
      return;

   datetime barTime = iTime(g_symbol, InpTimeframeEntry, 1);
   if(barTime != 0 && barTime == g_lastEntryBarTime)
      return;

   ENUM_POSITION_TYPE dir = TrendToPositionType(trend);
   double lot = NormalizeVolume(g_symbol, InpBaseLot);
   if(!OpenTrendPosition(dir, lot, "TrendEntry"))
      return;

   g_lastEntryBarTime = barTime;
   g_dailyOrders++;
   g_hedge.OnHeadToTailAfterAdd(dir);
  }

//+------------------------------------------------------------------+
//| 马丁加仓                                                           |
//+------------------------------------------------------------------+
/// @brief 当前趋势同向组逆势走满间距后加仓，并做单笔/总量上限截断。
/// @param dir 当前趋势同向持仓方向。
void TryAddPosition(const ENUM_POSITION_TYPE dir)
  {
   if(g_tradingHalted)
      return;
   if(g_dailyOrders >= InpMaxDailyOrders)
      return;

   int count = CountPositions(g_symbol, g_magicTrend, dir);
   if(!g_martingale.IsBelowMaxOrders(count))
      return;

   double farthestPrice = 0.0;
   if(!GetGroupFarthestOpenPrice(g_symbol, g_magicTrend, dir, farthestPrice))
      return;

   double currentPrice = (dir == POSITION_TYPE_BUY)
                         ? SymbolInfoDouble(g_symbol, SYMBOL_ASK)
                         : SymbolInfoDouble(g_symbol, SYMBOL_BID);

   if(!g_martingale.ShouldAdd(dir, count, farthestPrice, currentPrice))
      return;

   double totalLots = 0.0;
   if(!GetGroupTotalVolume(g_symbol, g_magicTrend, dir, totalLots))
      return;

   double nextLot = g_martingale.GetNextLot(count);
   if(!g_martingale.IsVolumeAllowed(nextLot, totalLots))
      return;

   if(!OpenTrendPosition(dir, nextLot, "MartingaleAdd"))
      return;

   g_dailyOrders++;
   g_hedge.OnHeadToTailAfterAdd(dir);
  }

//+------------------------------------------------------------------+
//| 均价止盈                                                           |
//+------------------------------------------------------------------+
/// @brief 对指定方向主趋势组按分档点数做均价止盈整组平仓。
/// @param dir 持仓方向。
void TryTakeProfit(const ENUM_POSITION_TYPE dir)
  {
   int count = CountPositions(g_symbol, g_magicTrend, dir);
   if(count == 0)
      return;

   double avgPrice = 0.0;
   if(!GetGroupAverageOpenPrice(g_symbol, g_magicTrend, dir, avgPrice))
      return;

   double tpPoints = GetTakeProfitPoints(count);
   if(tpPoints <= 0.0)
      return;

   double point = GetPoint(g_symbol);
   double currentPrice = (dir == POSITION_TYPE_BUY)
                         ? SymbolInfoDouble(g_symbol, SYMBOL_BID)
                         : SymbolInfoDouble(g_symbol, SYMBOL_ASK);

   bool hit = false;
   if(dir == POSITION_TYPE_BUY)
      hit = (currentPrice - avgPrice) >= tpPoints * point;
   else
      hit = (avgPrice - currentPrice) >= tpPoints * point;

   if(!hit)
      return;

   SPositionSnapshot list[];
   CollectPositionsByMagicDirection(g_symbol, g_magicTrend, dir, list);
   ClosePositionTickets(list, g_trade);
  }

//+------------------------------------------------------------------+
//| 开主趋势组市价单                                                     |
//+------------------------------------------------------------------+
/// @brief 开一笔主趋势组市价单，并做权限、点差、方向与保证金校验。
/// @param type 开仓方向。
/// @param volume 请求手数（会归一化）。
/// @param comment 订单注释。
/// @return 开仓成功返回 true。
bool OpenTrendPosition(const ENUM_POSITION_TYPE type, const double volume, const string comment)
  {
   string reason = "";
   if(!CheckMarketAccess(g_symbol, reason))
     {
      PrintFormat("开仓前置校验失败：%s", reason);
      return false;
     }
   if(!CheckDirectionAccess(g_symbol, type, reason))
     {
      PrintFormat("开仓前置校验失败：%s", reason);
      return false;
     }
   if(!CheckSpreadLimit(g_symbol, InpMaxSpreadPoints, reason))
     {
      PrintFormat("开仓前置校验失败：%s", reason);
      return false;
     }

   double lot = NormalizeVolume(g_symbol, volume);
   if(lot <= 0.0)
      return false;

   double ask = SymbolInfoDouble(g_symbol, SYMBOL_ASK);
   double bid = SymbolInfoDouble(g_symbol, SYMBOL_BID);
   double price = (type == POSITION_TYPE_BUY) ? ask : bid;

   ENUM_ORDER_TYPE orderType = (type == POSITION_TYPE_BUY) ? ORDER_TYPE_BUY : ORDER_TYPE_SELL;
   if(!HasFreeMargin(g_symbol, orderType, lot, price))
     {
      Print("开仓保证金不足。");
      return false;
     }

   g_trade.SetExpertMagicNumber(g_magicTrend);
   ResetLastError();

   bool ok = false;
   if(type == POSITION_TYPE_BUY)
      ok = g_trade.Buy(lot, g_symbol, price, 0.0, 0.0, comment);
   else
      ok = g_trade.Sell(lot, g_symbol, price, 0.0, 0.0, comment);

   if(!ok)
     {
      PrintFormat("主趋势组开仓失败 type=%s volume=%.2f retcode=%u desc=%s",
                  (type == POSITION_TYPE_BUY) ? "BUY" : "SELL",
                  lot,
                  g_trade.ResultRetcode(),
                  g_trade.ResultRetcodeDescription());
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 分档止盈点数                                                        |
//+------------------------------------------------------------------+
/// @brief 按同向持仓单数从止盈列表中取分档点数。
/// @param count 同向持仓单数。
/// @return 对应止盈点数；列表为空返回 0。
double GetTakeProfitPoints(const int count)
  {
   int n = ArraySize(g_tpPoints);
   if(n == 0)
      return 0.0;

   int index = 0;
   if(count >= 4)
      index = 1;
   if(count >= 7)
      index = 2;
   if(index >= n)
      index = n - 1;
   return g_tpPoints[index];
  }

//+------------------------------------------------------------------+
//| 趋势信号转持仓方向                                                   |
//+------------------------------------------------------------------+
/// @brief 把趋势信号转换为对应持仓方向。
/// @param trend 趋势信号。
/// @return 多头返回 POSITION_TYPE_BUY，空头返回 POSITION_TYPE_SELL，中性返回 POSITION_TYPE_BUY（调用方应避免传入中性）。
ENUM_POSITION_TYPE TrendToPositionType(const ENUM_TREND_SIGNAL trend)
  {
   return (trend == TREND_BEARISH) ? POSITION_TYPE_SELL : POSITION_TYPE_BUY;
  }