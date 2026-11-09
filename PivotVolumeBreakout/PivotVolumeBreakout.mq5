//+------------------------------------------------------------------+
//| PivotVolumeBreakout.mq5                                          |
//| 拐点突破 + 成交量放量 EA（按用户 M30 黄金截图思路落实）          |
//|                                                                  |
//| 核心逻辑：                                                       |
//| 1. 拐点 = 分形摆动高/低点（左右各 N 根 K 线确认）                |
//| 2. 收盘价突破最近拐点高点做多、跌破拐点低点做空（须新鲜穿越）    |
//| 3. 突破当根 K 线成交量须放量：>= 均量 × 倍数                     |
//| 4. 同一时间只持一单，同一拐点只交易一次                          |
//| 5. ATR 止损（带上下限钳制）+ 盈亏比止盈，不马丁、不补仓          |
//| 6. v1.10：EMA 趋势过滤 + MACD 动量过滤，只做顺势突破（可关）     |
//+------------------------------------------------------------------+
#property strict
#property version   "1.11"
#property description "拐点突破+放量确认 EA：分形拐点突破，突破K线放量才入场；v1.10 新增 EMA/MACD 过滤，v1.11 据四方对照回测将过滤默认关闭"

#include <Trade/Trade.mqh>

CTrade trade;

//============================= 基础设置 =============================//
input group "=== 基础交易设置 ==="
input string           InpTradeSymbol        = "";            // 留空=当前图表品种
input ulong            InpMagicNumber        = 20261103;      // 魔术码
input double           InpFixedLot           = 0.05;          // 固定手数
input bool             InpAllowBuy           = true;          // 允许多单
input bool             InpAllowSell          = true;          // 允许空单
input ENUM_TIMEFRAMES  InpWorkTimeframe      = PERIOD_M15;    // 工作周期（用户指定 15 分钟）
input int              InpSlippagePoints     = 30;            // 滑点（点）
input double           InpMaxSpreadPrice     = 1.00;          // 黄金价差上限（美元）

//============================= 拐点与突破 ===========================//
input group "=== 拐点（分形摆动点）设置 ==="
input int              InpPivotStrength      = 3;             // 拐点左右各几根K线确认
input double           InpBreakoutBufferPrice = 0.50;         // 突破缓冲（美元）
input bool             InpRequireCandleDir   = true;          // 突破K线须同向（阳线/阴线）

//============================= 放量确认 =============================//
input group "=== 成交量放量设置 ==="
input bool             InpUseVolumeFilter    = true;          // 启用放量过滤
input int              InpVolumeAvgPeriod    = 20;            // 均量回看根数
input double           InpVolumeMultiplier   = 1.50;          // 放量倍数（突破K线量>=均量×倍数）

//===================== 趋势与动量过滤（v1.10 新增） =================//
input group "=== 趋势与动量过滤 ==="
input bool             InpUseEmaFilter       = false;         // 启用 EMA 趋势过滤（顺势才入场；四方对照回测显示开启变差，默认关）
input int              InpEmaPeriod          = 100;           // EMA 周期（工作周期上计算）
input bool             InpUseMacdFilter      = false;         // 启用 MACD 动量过滤（主线须在信号线顺方向一侧；四方对照回测显示开启变差，默认关）
input int              InpMacdFast           = 12;            // MACD 快线周期
input int              InpMacdSlow           = 26;            // MACD 慢线周期
input int              InpMacdSignal         = 9;             // MACD 信号线周期

//============================= 止损止盈 =============================//
input group "=== 止损止盈设置 ==="
input int              InpATRPeriod          = 14;            // ATR周期
input double           InpStopATRMultiplier  = 1.50;          // 止损距离=ATR×倍数
input double           InpTakeATRMultiplier  = 3.00;          // 止盈距离=ATR×倍数
input double           InpMinStopPrice       = 5.0;           // 止损护栏下限（美元）
input double           InpMaxStopPrice       = 30.0;          // 止损护栏上限（美元）
input int              InpCooldownBars       = 4;             // 两次入场最小间隔K线数

//============================= 全局变量 =============================//
string   g_symbol            = "";
int      g_atr_handle        = INVALID_HANDLE;
int      g_ema_handle        = INVALID_HANDLE;   // EMA 趋势过滤句柄
int      g_macd_handle       = INVALID_HANDLE;   // MACD 动量过滤句柄
datetime g_last_bar_time     = 0;      // 上一根已处理K线时间
double   g_swing_high        = 0.0;    // 最近确认的拐点高点价格
datetime g_swing_high_time   = 0;      // 拐点高点所在K线时间
double   g_swing_low         = 0.0;    // 最近确认的拐点低点价格
datetime g_swing_low_time    = 0;      // 拐点低点所在K线时间
datetime g_traded_high_time  = 0;      // 已交易过的拐点高点时间（同拐点只交易一次）
datetime g_traded_low_time   = 0;      // 已交易过的拐点低点时间
datetime g_last_entry_time   = 0;      // 上次入场K线时间（冷却用）

//+------------------------------------------------------------------+
//| 工具：限制数值范围                                               |
//+------------------------------------------------------------------+
double ClampValue(const double value, const double minimum, const double maximum)
{
   return(MathMax(minimum, MathMin(maximum, value)));
}

//+------------------------------------------------------------------+
//| 工具：价格标准化                                                 |
//+------------------------------------------------------------------+
double NormalizePrice(const double price)
{
   int digits = (int)SymbolInfoInteger(g_symbol, SYMBOL_DIGITS);
   return(NormalizeDouble(price, digits));
}

//+------------------------------------------------------------------+
//| 工具：手数标准化                                                 |
//+------------------------------------------------------------------+
double NormalizeVolume(const double requested)
{
   double min_volume = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_MIN);
   double max_volume = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_MAX);
   double step       = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_STEP);
   if(step <= 0.0)
      step = min_volume;
   double volume = MathFloor(requested / step) * step;
   volume = MathMax(min_volume, MathMin(max_volume, volume));
   int digits = 0;
   double probe = step;
   while(digits < 8 && MathAbs(probe - MathRound(probe)) > 1e-8)
   {
      probe *= 10.0;
      digits++;
   }
   return(NormalizeDouble(volume, digits));
}

//+------------------------------------------------------------------+
//| 是否已有本 EA 持仓（同品种+魔术码）                              |
//+------------------------------------------------------------------+
bool HasOwnPosition()
{
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) == g_symbol &&
         PositionGetInteger(POSITION_MAGIC) == (long)InpMagicNumber)
         return(true);
   }
   return(false);
}

//+------------------------------------------------------------------+
//| 初始化                                                           |
//+------------------------------------------------------------------+
int OnInit()
{
   g_symbol = (InpTradeSymbol == "" ? _Symbol : InpTradeSymbol);
   trade.SetExpertMagicNumber(InpMagicNumber);
   trade.SetDeviationInPoints(InpSlippagePoints);

   g_atr_handle = iATR(g_symbol, InpWorkTimeframe, InpATRPeriod);
   if(g_atr_handle == INVALID_HANDLE)
   {
      Print("创建 ATR 指标句柄失败");
      return(INIT_FAILED);
   }
   if(InpUseEmaFilter)
   {
      g_ema_handle = iMA(g_symbol, InpWorkTimeframe, InpEmaPeriod, 0, MODE_EMA, PRICE_CLOSE);
      if(g_ema_handle == INVALID_HANDLE)
      {
         Print("创建 EMA 指标句柄失败");
         return(INIT_FAILED);
      }
   }
   if(InpUseMacdFilter)
   {
      g_macd_handle = iMACD(g_symbol, InpWorkTimeframe, InpMacdFast, InpMacdSlow, InpMacdSignal, PRICE_CLOSE);
      if(g_macd_handle == INVALID_HANDLE)
      {
         Print("创建 MACD 指标句柄失败");
         return(INIT_FAILED);
      }
   }
   PrintFormat("拐点突破放量 EA 启动：品种=%s 周期=%s 拐点强度=%d 放量=%.2f倍 EMA过滤=%s MACD过滤=%s",
               g_symbol, EnumToString(InpWorkTimeframe), InpPivotStrength, InpVolumeMultiplier,
               (InpUseEmaFilter ? "开" : "关"), (InpUseMacdFilter ? "开" : "关"));
   return(INIT_SUCCEEDED);
}

//+------------------------------------------------------------------+
//| 释放                                                             |
//+------------------------------------------------------------------+
void OnDeinit(const int reason)
{
   if(g_atr_handle != INVALID_HANDLE)
      IndicatorRelease(g_atr_handle);
   if(g_ema_handle != INVALID_HANDLE)
      IndicatorRelease(g_ema_handle);
   if(g_macd_handle != INVALID_HANDLE)
      IndicatorRelease(g_macd_handle);
}

//+------------------------------------------------------------------+
//| 读取一根已收盘 K 线的 ATR                                        |
//+------------------------------------------------------------------+
bool GetATR(const int shift, double &atr)
{
   double buffer[];
   if(CopyBuffer(g_atr_handle, 0, shift, 1, buffer) != 1)
      return(false);
   atr = buffer[0];
   return(atr > 0.0);
}

//+------------------------------------------------------------------+
//| 检测 shift 处是否为拐点高点/低点（左右各 InpPivotStrength 根）   |
//| rates 按 as_series 索引：shift 越大越旧                          |
//+------------------------------------------------------------------+
void DetectSwing(const MqlRates &rates[], const int shift)
{
   int total = ArraySize(rates);
   int s = InpPivotStrength;
   if(shift + s >= total || shift - s < 1)
      return;

   bool is_high = true;
   bool is_low  = true;
   for(int k = 1; k <= s; k++)
   {
      if(rates[shift].high <= rates[shift - k].high || rates[shift].high <= rates[shift + k].high)
         is_high = false;
      if(rates[shift].low >= rates[shift - k].low || rates[shift].low >= rates[shift + k].low)
         is_low = false;
   }
   if(is_high)
   {
      g_swing_high = rates[shift].high;
      g_swing_high_time = rates[shift].time;
   }
   if(is_low)
   {
      g_swing_low = rates[shift].low;
      g_swing_low_time = rates[shift].time;
   }
}

//+------------------------------------------------------------------+
//| 突破 K 线是否放量：tick 量 >= 均量 × 倍数                        |
//| rates[1] 为突破 K 线，均量取 rates[2..2+period-1]                |
//+------------------------------------------------------------------+
bool VolumeSurge(const MqlRates &rates[])
{
   if(!InpUseVolumeFilter)
      return(true);
   int need = InpVolumeAvgPeriod + 2;
   if(ArraySize(rates) < need)
      return(false);
   double sum = 0.0;
   for(int i = 2; i < 2 + InpVolumeAvgPeriod; i++)
      sum += (double)rates[i].tick_volume;
   double avg = sum / InpVolumeAvgPeriod;
   if(avg <= 0.0)
      return(false);
   return((double)rates[1].tick_volume >= avg * InpVolumeMultiplier);
}

//+------------------------------------------------------------------+
//| 趋势与动量过滤（v1.10 新增）：用已收盘 K 线（shift=1）判断       |
//| EMA 过滤：多头要求收盘价在 EMA 之上，空头要求在 EMA 之下         |
//| MACD 过滤：多头要求主线在信号线之上，空头要求主线在信号线之下    |
//| 任一开启的过滤不满足即拦截；指标读取失败按拦截处理（失败关闭）   |
//+------------------------------------------------------------------+
bool FilterPass(const bool is_buy, const MqlRates &rates[])
{
   if(InpUseEmaFilter)
   {
      double ema_buffer[];
      if(CopyBuffer(g_ema_handle, 0, 1, 1, ema_buffer) != 1)
         return(false);
      if(is_buy && rates[1].close <= ema_buffer[0])
         return(false);
      if(!is_buy && rates[1].close >= ema_buffer[0])
         return(false);
   }
   if(InpUseMacdFilter)
   {
      double main_buffer[];
      double signal_buffer[];
      if(CopyBuffer(g_macd_handle, 0, 1, 1, main_buffer) != 1)
         return(false);
      if(CopyBuffer(g_macd_handle, 1, 1, 1, signal_buffer) != 1)
         return(false);
      if(is_buy && main_buffer[0] <= signal_buffer[0])
         return(false);
      if(!is_buy && main_buffer[0] >= signal_buffer[0])
         return(false);
   }
   return(true);
}

//+------------------------------------------------------------------+
//| 执行市价入场（含止损止盈）                                       |
//+------------------------------------------------------------------+
bool OpenTrade(const bool is_buy, const double atr)
{
   MqlTick tick;
   if(!SymbolInfoTick(g_symbol, tick))
      return(false);
   double spread = tick.ask - tick.bid;
   if(spread > InpMaxSpreadPrice)
   {
      PrintFormat("价差过大跳过：%.2f > %.2f", spread, InpMaxSpreadPrice);
      return(false);
   }

   double stop_distance = ClampValue(atr * InpStopATRMultiplier, InpMinStopPrice, InpMaxStopPrice);
   double take_distance = atr * InpTakeATRMultiplier;
   double volume = NormalizeVolume(InpFixedLot);
   bool ok = false;

   if(is_buy)
   {
      double sl = NormalizePrice(tick.ask - stop_distance);
      double tp = NormalizePrice(tick.ask + take_distance);
      ok = trade.Buy(volume, g_symbol, tick.ask, sl, tp, "拐点突破放量-多");
   }
   else
   {
      double sl = NormalizePrice(tick.bid + stop_distance);
      double tp = NormalizePrice(tick.bid - take_distance);
      ok = trade.Sell(volume, g_symbol, tick.bid, sl, tp, "拐点突破放量-空");
   }

   if(!ok)
      PrintFormat("下单失败：retcode=%d %s", trade.ResultRetcode(), trade.ResultRetcodeDescription());
   return(ok);
}

//+------------------------------------------------------------------+
//| 主循环：仅在新 K 线时判断（用已收盘 K 线做信号）                 |
//+------------------------------------------------------------------+
void OnTick()
{
   //--- 新 K 线检测
   MqlRates latest[];
   if(CopyRates(g_symbol, InpWorkTimeframe, 0, 1, latest) != 1)
      return;
   if(latest[0].time == g_last_bar_time)
      return;
   g_last_bar_time = latest[0].time;

   //--- 取历史 K 线（as_series：[0]为当前未收盘，[1]为刚收盘）
   MqlRates rates[];
   ArraySetAsSeries(rates, true);
   int copied = CopyRates(g_symbol, InpWorkTimeframe, 0, 300, rates);
   if(copied < 100)
      return;

   //--- 更新拐点：检查最新可确认的摆动点
   DetectSwing(rates, 1 + InpPivotStrength);

   //--- 一次一单：已有持仓直接返回
   if(HasOwnPosition())
      return;

   //--- 冷却：距上次入场不足 N 根 K 线不入场
   if(g_last_entry_time > 0)
   {
      int since = iBarShift(g_symbol, InpWorkTimeframe, g_last_entry_time);
      if(since >= 0 && since < InpCooldownBars)
         return;
   }

   double buffer = InpBreakoutBufferPrice;

   //--- 多头：收盘新鲜上穿拐点高点 + 放量
   if(InpAllowBuy && g_swing_high > 0.0 && g_traded_high_time != g_swing_high_time)
   {
      bool crossed = (rates[1].close > g_swing_high + buffer) &&
                     (rates[2].close <= g_swing_high + buffer);
      bool candle_ok = (!InpRequireCandleDir || rates[1].close > rates[1].open);
      if(crossed && candle_ok && VolumeSurge(rates) && FilterPass(true, rates))
      {
         double atr;
         if(GetATR(1, atr) && OpenTrade(true, atr))
         {
            g_traded_high_time = g_swing_high_time;
            g_last_entry_time = rates[0].time;
            PrintFormat("多头突破入场：拐点高点=%.2f 收盘=%.2f 量比达标 ATR=%.2f",
                        g_swing_high, rates[1].close, atr);
            return;
         }
      }
   }

   //--- 空头：收盘新鲜下破拐点低点 + 放量
   if(InpAllowSell && g_swing_low > 0.0 && g_traded_low_time != g_swing_low_time)
   {
      bool crossed = (rates[1].close < g_swing_low - buffer) &&
                     (rates[2].close >= g_swing_low - buffer);
      bool candle_ok = (!InpRequireCandleDir || rates[1].close < rates[1].open);
      if(crossed && candle_ok && VolumeSurge(rates) && FilterPass(false, rates))
      {
         double atr;
         if(GetATR(1, atr) && OpenTrade(false, atr))
         {
            g_traded_low_time = g_swing_low_time;
            g_last_entry_time = rates[0].time;
            PrintFormat("空头突破入场：拐点低点=%.2f 收盘=%.2f 量比达标 ATR=%.2f",
                        g_swing_low, rates[1].close, atr);
            return;
         }
      }
   }
}
//+------------------------------------------------------------------+
