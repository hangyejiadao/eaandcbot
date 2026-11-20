//+------------------------------------------------------------------+
//|                                                       GridEa.mq5 |
//|                                       网格 EA 第一版（无马丁）   |
//|  设计方案见同目录《GridEa-设计方案.md》                          |
//|  机制：锚点等距铺层 + 篮子止盈；风控：趋势过滤、单篮止损、       |
//|        层数/总手数上限、权益回撤硬止损。按用户要求：不做点差过滤。|
//+------------------------------------------------------------------+
#property copyright "hangyejiadao"
#property version   "1.00"
#property description "网格EA：ATR动态间距、篮子止盈、趋势过滤、权益硬止损；固定手数默认，无点差过滤"

#include <Trade\Trade.mqh>

//--- 铺网方向模式
enum GridMode
{
   MODE_BOTH = 0,   // 双向
   MODE_LONG = 1,   // 只多
   MODE_SHORT = 2   // 只空
};

//--- 篮子止盈口径
enum BasketTpMode
{
   TP_BY_MONEY = 0,  // 按篮子总浮盈金额
   TP_BY_POINTS = 1  // 按现价离开均价的点数距离
};

input group "=== 基础 ==="
input long        InpMagic            = 20261120;   // 魔术号（与其它EA隔离）
input GridMode    InpMode             = MODE_BOTH;  // 铺网模式
input string      InpOrderComment     = "GridEa";   // 订单注释

input group "=== 网格间距 ==="
input bool        InpUseAtrStep       = true;       // 使用ATR动态间距（关=固定点数）
input double      InpAtrCoef          = 0.5;        // ATR系数（间距=ATR(H1)×系数）
input int         InpAtrPeriod        = 14;         // ATR周期
input int         InpFixedStepPoints  = 500;        // 固定间距（点，UseAtrStep关时生效）
input int         InpMinStepPoints    = 250;        // 最小间距保底（点）

input group "=== 层数与手数 ==="
input int         InpMaxLayers        = 15;         // 单侧最大层数
input double      InpLotPerLayer      = 0.01;       // 每层手数
input double      InpLotMultiplier    = 1.0;        // 手数倍数（1.0=固定手数；硬上限1.3）
input double      InpMaxTotalLots     = 0.30;       // 总手数上限（双侧合计）

input group "=== 篮子止盈止损 ==="
input BasketTpMode InpBasketTpMode    = TP_BY_MONEY; // 篮子止盈口径
input double      InpBasketTpMoney    = 30.0;       // 篮子止盈金额（账户货币）
input int         InpBasketTpPoints   = 300;        // 篮子止盈距离（点，均价口径时生效）
input double      InpBasketStopMoney  = 800.0;      // 单篮最大浮亏（账户货币，整篮止损）
input int         InpStopCooldownHours = 4;         // 篮子止损后该侧停机小时数

input group "=== 全局风控 ==="
input double      InpEquityStopPercent = 15.0;      // 权益回撤硬止损%（全平停机，人工重启）

input group "=== 过滤 ==="
input bool        InpUseTrendFilter   = true;       // 趋势过滤（强趋势时停逆势侧加仓）
input double      InpAdxThreshold     = 30.0;       // ADX(H1)强趋势阈值
input int         InpMaPeriod         = 200;        // 趋势均线周期(H1)
input double      InpDeviationAtr     = 1.5;        // 偏离MA达N×ATR也算强趋势
input bool        InpAvoidRollover    = true;       // 避开换日时段不开新层(04:55-05:05服务器时间)
input bool        InpFridayLateStop   = true;       // 周五23:00后不开新网（服务器时间）

//--- 全局对象与状态
CTrade   g_trade;              // 交易对象
int      g_hAtr   = INVALID_HANDLE;  // ATR(H1)句柄
int      g_hAdx   = INVALID_HANDLE;  // ADX(H1)句柄
int      g_hMa    = INVALID_HANDLE;  // MA(H1)句柄
double   g_anchor = 0.0;       // 网格锚点价
double   g_stepPrice = 0.0;    // 当前间距（价格单位）
bool     g_halted = false;     // 硬止损停机标志（持久化）
double   g_peakEquity = 0.0;   // 权益峰值（持久化）
datetime g_buyCooldownUntil  = 0;  // 多头侧冷却截止（篮子止损后）
datetime g_sellCooldownUntil = 0;  // 空头侧冷却截止（篮子止损后）
int      g_failCount = 0;      // 连续下单失败计数
datetime g_lastBarTime = 0;    // 上一根H1的开盘时间（用于刷新间距）

//--- 单侧篮子统计
struct SideStats
{
   int    count;      // 持仓笔数
   double lots;       // 总手数
   double avgPrice;   // 加权平均开仓价
   double profit;     // 浮动盈亏（含库存费）
   double minOpen;    // 多头：最低开仓价；空头不用
   double maxOpen;    // 空头：最高开仓价；多头不用
};

//+------------------------------------------------------------------+
//| 全局变量键名（按品种+魔术号隔离）                                |
//+------------------------------------------------------------------+
string GvKey(const string name)
{
   return StringFormat("GridEa.%s.%I64d.%s", _Symbol, InpMagic, name);
}

//+------------------------------------------------------------------+
//| 保存运行状态到终端全局变量（重启可恢复）                         |
//+------------------------------------------------------------------+
void SaveState()
{
   GlobalVariableSet(GvKey("anchor"), g_anchor);
   GlobalVariableSet(GvKey("halted"), g_halted ? 1.0 : 0.0);
   GlobalVariableSet(GvKey("peak"), g_peakEquity);
   GlobalVariableSet(GvKey("buyCd"), (double)g_buyCooldownUntil);
   GlobalVariableSet(GvKey("sellCd"), (double)g_sellCooldownUntil);
}

//+------------------------------------------------------------------+
//| 读取运行状态；无记录时用当前行情初始化锚点与权益峰值             |
//+------------------------------------------------------------------+
void LoadState()
{
   if(GlobalVariableCheck(GvKey("anchor")))
      g_anchor = GlobalVariableGet(GvKey("anchor"));
   if(GlobalVariableCheck(GvKey("halted")))
      g_halted = (GlobalVariableGet(GvKey("halted")) > 0.5);
   if(GlobalVariableCheck(GvKey("peak")))
      g_peakEquity = GlobalVariableGet(GvKey("peak"));
   if(GlobalVariableCheck(GvKey("buyCd")))
      g_buyCooldownUntil = (datetime)GlobalVariableGet(GvKey("buyCd"));
   if(GlobalVariableCheck(GvKey("sellCd")))
      g_sellCooldownUntil = (datetime)GlobalVariableGet(GvKey("sellCd"));

   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   if(g_peakEquity <= 0.0)
      g_peakEquity = equity;
   if(g_anchor <= 0.0)
   {
      MqlTick tick;
      if(SymbolInfoTick(_Symbol, tick))
         g_anchor = (tick.bid + tick.ask) * 0.5;
   }
   SaveState();
}

//+------------------------------------------------------------------+
//| 初始化：校验参数、建指标句柄、恢复状态                           |
//+------------------------------------------------------------------+
int OnInit()
{
   if(InpMaxLayers < 1 || InpLotPerLayer <= 0.0 || InpMaxTotalLots <= 0.0)
   {
      Print("GridEa参数错误：层数/手数必须为正");
      return INIT_PARAMETERS_INCORRECT;
   }
   if(InpLotMultiplier < 1.0 || InpLotMultiplier > 1.3)
   {
      PrintFormat("GridEa参数错误：手数倍数只允许1.0~1.3，当前%.2f", InpLotMultiplier);
      return INIT_PARAMETERS_INCORRECT;
   }
   if(InpEquityStopPercent <= 0.0 || InpEquityStopPercent >= 100.0)
   {
      Print("GridEa参数错误：权益回撤硬止损%应在(0,100)之间");
      return INIT_PARAMETERS_INCORRECT;
   }

   g_trade.SetExpertMagicNumber(InpMagic);
   g_trade.SetDeviationInPoints(30);

   g_hAtr = iATR(_Symbol, PERIOD_H1, InpAtrPeriod);
   g_hAdx = iADX(_Symbol, PERIOD_H1, 14);
   g_hMa  = iMA(_Symbol, PERIOD_H1, InpMaPeriod, 0, MODE_SMA, PRICE_CLOSE);
   if(g_hAtr == INVALID_HANDLE || g_hAdx == INVALID_HANDLE || g_hMa == INVALID_HANDLE)
   {
      Print("GridEa指标句柄创建失败");
      return INIT_FAILED;
   }

   LoadState();
   RefreshStep();
   PrintFormat("GridEa启动：锚点=%.5f 间距=%.5f 峰值权益=%.2f 停机=%s",
               g_anchor, g_stepPrice, g_peakEquity, g_halted ? "是" : "否");
   return INIT_SUCCEEDED;
}

//+------------------------------------------------------------------+
//| 反初始化：释放指标句柄                                           |
//+------------------------------------------------------------------+
void OnDeinit(const int reason)
{
   if(g_hAtr != INVALID_HANDLE) IndicatorRelease(g_hAtr);
   if(g_hAdx != INVALID_HANDLE) IndicatorRelease(g_hAdx);
   if(g_hMa  != INVALID_HANDLE) IndicatorRelease(g_hMa);
   Comment("");
}

//+------------------------------------------------------------------+
//| 读取一根已收盘K线的指标值；失败返回0                              |
//+------------------------------------------------------------------+
double ReadIndicator(const int handle, const int buffer)
{
   double buf[];
   if(CopyBuffer(handle, buffer, 1, 1, buf) != 1)
      return 0.0;
   return buf[0];
}

//+------------------------------------------------------------------+
//| 刷新网格间距：ATR口径取H1的ATR×系数，并受最小间距保底             |
//+------------------------------------------------------------------+
void RefreshStep()
{
   double step = InpFixedStepPoints * _Point;
   if(InpUseAtrStep)
   {
      double atr = ReadIndicator(g_hAtr, 0);
      if(atr > 0.0)
         step = atr * InpAtrCoef;
   }
   double minStep = InpMinStepPoints * _Point;
   if(step < minStep)
      step = minStep;
   g_stepPrice = step;
}

//+------------------------------------------------------------------+
//| 统计某一侧（多/空）本EA的持仓篮子                                 |
//+------------------------------------------------------------------+
SideStats CollectStats(const ENUM_POSITION_TYPE type)
{
   SideStats s;
   s.count = 0;
   s.lots = 0.0;
   s.avgPrice = 0.0;
   s.profit = 0.0;
   s.minOpen = 0.0;
   s.maxOpen = 0.0;

   double weighted = 0.0;
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != InpMagic)
         continue;
      if((ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE) != type)
         continue;

      double vol = PositionGetDouble(POSITION_VOLUME);
      double open = PositionGetDouble(POSITION_PRICE_OPEN);
      s.count++;
      s.lots += vol;
      weighted += open * vol;
      s.profit += PositionGetDouble(POSITION_PROFIT) + PositionGetDouble(POSITION_SWAP);
      if(s.minOpen == 0.0 || open < s.minOpen)
         s.minOpen = open;
      if(open > s.maxOpen)
         s.maxOpen = open;
   }
   if(s.lots > 0.0)
      s.avgPrice = weighted / s.lots;
   return s;
}

//+------------------------------------------------------------------+
//| 规范化手数：按品种步长向下取整并夹在最小/最大之间                 |
//+------------------------------------------------------------------+
double NormalizeVolume(double vol)
{
   double minVol = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
   double maxVol = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX);
   double stepVol = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);
   if(stepVol > 0.0)
      vol = MathFloor(vol / stepVol) * stepVol;
   vol = MathMax(minVol, MathMin(maxVol, vol));
   return NormalizeDouble(vol, 2);
}

//+------------------------------------------------------------------+
//| 计算第layerIndex层（0起）的手数：基础手数×倍数^层序，受总手数约束 |
//+------------------------------------------------------------------+
double LotForLayer(const int layerIndex, const double currentTotalLots)
{
   double vol = InpLotPerLayer * MathPow(InpLotMultiplier, layerIndex);
   vol = NormalizeVolume(vol);
   if(currentTotalLots + vol > InpMaxTotalLots + 1e-9)
      return 0.0;   // 总手数上限已满，不再开
   return vol;
}

//+------------------------------------------------------------------+
//| 登记一次交易结果：成功清零失败计数；连续失败3次停机               |
//+------------------------------------------------------------------+
bool RegisterResult(const bool ok, const string action)
{
   if(ok)
   {
      g_failCount = 0;
      return true;
   }
   g_failCount++;
   PrintFormat("GridEa交易失败：%s retcode=%d %s（连续失败%d次）",
               action, (int)g_trade.ResultRetcode(), g_trade.ResultRetcodeDescription(), g_failCount);
   if(g_failCount >= 3)
   {
      g_halted = true;
      SaveState();
      Print("GridEa连续3次交易失败，已停机，请人工检查后重启");
   }
   return false;
}

//+------------------------------------------------------------------+
//| 开一层仓位；返回是否成功                                          |
//+------------------------------------------------------------------+
bool OpenLayer(const ENUM_POSITION_TYPE type, const double volume)
{
   bool ok = false;
   if(type == POSITION_TYPE_BUY)
      ok = g_trade.Buy(volume, _Symbol, 0.0, 0.0, 0.0, InpOrderComment);
   else
      ok = g_trade.Sell(volume, _Symbol, 0.0, 0.0, 0.0, InpOrderComment);
   uint ret = g_trade.ResultRetcode();
   bool success = ok && (ret == TRADE_RETCODE_DONE || ret == TRADE_RETCODE_DONE_PARTIAL || ret == TRADE_RETCODE_PLACED);
   return RegisterResult(success, type == POSITION_TYPE_BUY ? "开多" : "开空");
}

//+------------------------------------------------------------------+
//| 平掉某一侧全部持仓；返回是否全部平完                              |
//+------------------------------------------------------------------+
bool CloseSide(const ENUM_POSITION_TYPE type)
{
   bool allOk = true;
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != _Symbol)
         continue;
      if(PositionGetInteger(POSITION_MAGIC) != InpMagic)
         continue;
      if((ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE) != type)
         continue;
      bool ok = g_trade.PositionClose(ticket);
      uint ret = g_trade.ResultRetcode();
      bool success = ok && (ret == TRADE_RETCODE_DONE || ret == TRADE_RETCODE_DONE_PARTIAL);
      if(!RegisterResult(success, "平仓"))
         allOk = false;
   }
   return allOk;
}

//+------------------------------------------------------------------+
//| 判断该侧是否被趋势过滤拦截（强趋势时停逆势侧）                    |
//| 返回true=拦截开仓                                                 |
//+------------------------------------------------------------------+
bool TrendBlocked(const ENUM_POSITION_TYPE type)
{
   if(!InpUseTrendFilter)
      return false;
   double ma = ReadIndicator(g_hMa, 0);
   double adx = ReadIndicator(g_hAdx, 0);
   double atr = ReadIndicator(g_hAtr, 0);
   if(ma <= 0.0 || atr <= 0.0)
      return false;   // 数据未就绪不拦截

   MqlTick tick;
   if(!SymbolInfoTick(_Symbol, tick))
      return false;
   double price = (tick.bid + tick.ask) * 0.5;
   bool strongTrend = (adx > InpAdxThreshold) || (MathAbs(price - ma) > InpDeviationAtr * atr);
   if(!strongTrend)
      return false;

   if(price > ma && type == POSITION_TYPE_SELL)
      return true;    // 上行强趋势：停逆势做空
   if(price < ma && type == POSITION_TYPE_BUY)
      return true;    // 下行强趋势：停逆势做多
   return false;
}

//+------------------------------------------------------------------+
//| 时段过滤：换日与周五晚间不开新层（只拦开仓，不拦平仓）            |
//+------------------------------------------------------------------+
bool SessionBlocked()
{
   MqlDateTime dt;
   TimeToStruct(TimeCurrent(), dt);
   if(InpAvoidRollover)
   {
      int minutes = dt.hour * 60 + dt.min;
      if(minutes >= 4 * 60 + 55 && minutes <= 5 * 60 + 5)
         return true;
   }
   if(InpFridayLateStop && dt.day_of_week == 5 && dt.hour >= 23)
      return true;
   return false;
}

//+------------------------------------------------------------------+
//| 篮子管理：止盈整篮平仓、浮亏整篮止损并进入冷却                    |
//| 返回该侧平仓后是否为空（供锚点重置判断在主流程处理）              |
//+------------------------------------------------------------------+
void ManageBasket(const ENUM_POSITION_TYPE type, const SideStats &s, const MqlTick &tick)
{
   if(s.count == 0)
      return;

   //--- 篮子止盈
   bool takeProfit = false;
   if(InpBasketTpMode == TP_BY_MONEY)
      takeProfit = (s.profit >= InpBasketTpMoney);
   else if(type == POSITION_TYPE_BUY)
      takeProfit = (tick.bid >= s.avgPrice + InpBasketTpPoints * _Point);
   else
      takeProfit = (tick.ask <= s.avgPrice - InpBasketTpPoints * _Point);

   if(takeProfit)
   {
      PrintFormat("GridEa篮子止盈：%s %d笔 浮盈=%.2f 均价=%.5f",
                  type == POSITION_TYPE_BUY ? "多头" : "空头", s.count, s.profit, s.avgPrice);
      CloseSide(type);
      return;
   }

   //--- 篮子止损
   if(s.profit <= -InpBasketStopMoney)
   {
      PrintFormat("GridEa篮子止损：%s %d笔 浮亏=%.2f，整篮平仓并冷却%d小时",
                  type == POSITION_TYPE_BUY ? "多头" : "空头", s.count, s.profit, InpStopCooldownHours);
      if(CloseSide(type))
      {
         datetime until = TimeCurrent() + InpStopCooldownHours * 3600;
         if(type == POSITION_TYPE_BUY)
            g_buyCooldownUntil = until;
         else
            g_sellCooldownUntil = until;
         SaveState();
      }
   }
}

//+------------------------------------------------------------------+
//| 尝试为某一侧开新的一层：逐层穿越才开，每tick每侧最多一层          |
//+------------------------------------------------------------------+
void TryOpenLayer(const ENUM_POSITION_TYPE type, const SideStats &s,
                  const double totalLots, const MqlTick &tick)
{
   if(s.count >= InpMaxLayers)
      return;
   if(type == POSITION_TYPE_BUY && InpMode == MODE_SHORT)
      return;
   if(type == POSITION_TYPE_SELL && InpMode == MODE_LONG)
      return;
   if(type == POSITION_TYPE_BUY && TimeCurrent() < g_buyCooldownUntil)
      return;
   if(type == POSITION_TYPE_SELL && TimeCurrent() < g_sellCooldownUntil)
      return;
   if(TrendBlocked(type))
      return;

   double volume = LotForLayer(s.count, totalLots);
   if(volume <= 0.0)
      return;

   if(type == POSITION_TYPE_BUY)
   {
      double level = (s.count == 0) ? (g_anchor - g_stepPrice) : (s.minOpen - g_stepPrice);
      if(tick.bid <= level)
         OpenLayer(type, volume);
   }
   else
   {
      double level = (s.count == 0) ? (g_anchor + g_stepPrice) : (s.maxOpen + g_stepPrice);
      if(tick.ask >= level)
         OpenLayer(type, volume);
   }
}

//+------------------------------------------------------------------+
//| 图表信息面板                                                      |
//+------------------------------------------------------------------+
void UpdateComment(const SideStats &buy, const SideStats &sell, const MqlTick &tick)
{
   string text = StringFormat(
      "GridEa v1.00  %s\n锚点: %.5f  间距: %.5f (%.0f点)\n多头: %d层 %.2f手 均价 %.5f 浮盈 %.2f\n空头: %d层 %.2f手 均价 %.5f 浮盈 %.2f\n权益: %.2f  峰值: %.2f  回撤: %.2f%%\n状态: %s",
      _Symbol, g_anchor, g_stepPrice, g_stepPrice / _Point,
      buy.count, buy.lots, buy.avgPrice, buy.profit,
      sell.count, sell.lots, sell.avgPrice, sell.profit,
      AccountInfoDouble(ACCOUNT_EQUITY), g_peakEquity,
      g_peakEquity > 0.0 ? (g_peakEquity - AccountInfoDouble(ACCOUNT_EQUITY)) / g_peakEquity * 100.0 : 0.0,
      g_halted ? "已停机（需人工处理）" : "运行中");
   Comment(text);
}

//+------------------------------------------------------------------+
//| 主循环                                                            |
//+------------------------------------------------------------------+
void OnTick()
{
   MqlTick tick;
   if(!SymbolInfoTick(_Symbol, tick))
      return;

   SideStats buy = CollectStats(POSITION_TYPE_BUY);
   SideStats sell = CollectStats(POSITION_TYPE_SELL);

   if(g_halted)
   {
      UpdateComment(buy, sell, tick);
      return;
   }

   //--- 权益峰值与硬止损
   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   if(equity > g_peakEquity)
   {
      g_peakEquity = equity;
      SaveState();
   }
   if(g_peakEquity > 0.0 && equity <= g_peakEquity * (1.0 - InpEquityStopPercent / 100.0))
   {
      PrintFormat("GridEa权益硬止损触发：峰值=%.2f 当前=%.2f 回撤=%.2f%%，全平停机",
                  g_peakEquity, equity, (g_peakEquity - equity) / g_peakEquity * 100.0);
      CloseSide(POSITION_TYPE_BUY);
      CloseSide(POSITION_TYPE_SELL);
      g_halted = true;
      SaveState();
      return;
   }

   //--- 新H1出现时刷新动态间距
   datetime barTime = iTime(_Symbol, PERIOD_H1, 0);
   if(barTime > 0 && barTime != g_lastBarTime)
   {
      g_lastBarTime = barTime;
      RefreshStep();
   }

   //--- 篮子止盈/止损（先管平仓）
   ManageBasket(POSITION_TYPE_BUY, buy, tick);
   ManageBasket(POSITION_TYPE_SELL, sell, tick);

   //--- 平仓后重新统计，再决定开仓与锚点
   buy = CollectStats(POSITION_TYPE_BUY);
   sell = CollectStats(POSITION_TYPE_SELL);
   if(buy.count == 0 && sell.count == 0)
   {
      double newAnchor = (tick.bid + tick.ask) * 0.5;
      if(MathAbs(newAnchor - g_anchor) > _Point)
      {
         g_anchor = newAnchor;
         SaveState();
      }
   }

   //--- 开新层（时段过滤只拦开仓）
   if(!SessionBlocked())
   {
      double totalLots = buy.lots + sell.lots;
      TryOpenLayer(POSITION_TYPE_BUY, buy, totalLots, tick);
      //--- 多头刚开一层时总手数已变化，空头侧用最新合计再判断
      SideStats buyAfter = CollectStats(POSITION_TYPE_BUY);
      TryOpenLayer(POSITION_TYPE_SELL, sell, buyAfter.lots + sell.lots, tick);
   }

   UpdateComment(buy, sell, tick);
}
//+------------------------------------------------------------------+
