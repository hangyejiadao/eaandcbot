//+------------------------------------------------------------------+
//|          Gold_Trend_Breakout_EA_MT5.mq5                          |
//|          黄金趋势突破策略（MT5复现思路版）                       |
//|                                                                  |
//| 核心逻辑：                                                       |
//| 1. 突破前N根K线阻力位做多，跌破支撑位做空                       |
//| 2. 高周期EMA方向过滤                                             |
//| 3. 固定手数，不使用马丁、不补仓                                  |
//| 4. ATR止损限制在10~15美元，止盈限制在30~50美元                  |
//| 5. 保本、追踪止盈和单日回撤控制                                  |
//+------------------------------------------------------------------+
#property strict
#property version   "QQ群666367818"
#property description ""

#include <Trade/Trade.mqh>

CTrade trade;

//============================= 交易参数 =============================//
input group "=== 基础交易设置 ==="
input string           InpTradeSymbol              = "";          // 留空=当前图表品种
input ulong            InpMagicNumber              = 7182026;
input double           InpFixedLot                 = 0.05;        // 固定手数
input bool             InpAllowBuy                 = true;
input bool             InpAllowSell                = true;
input ENUM_TIMEFRAMES  InpEntryTimeframe           = PERIOD_M15;
input int              InpMaxTradesPerDay          = 3;
input int              InpMinBarsBetweenTrades     = 8;
input int              InpSlippagePoints           = 30;
input double           InpMaxSpreadPrice           = 1.00;        // 黄金价差上限，例如1.00美元

//============================= 突破逻辑 =============================//
input group "=== 阻力/支撑突破设置 ==="
input int              InpBreakoutLookback         = 20;          // 前N根K线高低点
input double           InpBreakoutBufferPrice      = 0.30;        // 突破缓冲，黄金价格差
input bool             InpRequireCandleDirection   = true;        // 多头阳线，空头阴线
input bool             InpUseBodyFilter            = true;
input double           InpMinBodyATRRatio          = 0.25;        // 实体至少为ATR的比例

//============================= 趋势过滤 =============================//
input group "=== 高周期趋势过滤 ==="
input bool             InpUseTrendFilter           = true;
input ENUM_TIMEFRAMES  InpTrendTimeframe           = PERIOD_H1;
input int              InpTrendEMAPeriod           = 50;
input bool             InpRequireEMASlope          = true;

//============================= 止损止盈 =============================//
input group "=== 止损止盈设置 ==="
input int              InpATRPeriod                = 14;
input double           InpStopATRMultiplier        = 1.50;
input double           InpMinStopPrice             = 10.0;        // 最小止损约10美元
input double           InpMaxStopPrice             = 15.0;        // 最大止损约15美元
input double           InpRiskReward               = 3.00;
input double           InpMinTakeProfitPrice       = 30.0;        // 最小止盈约30美元
input double           InpMaxTakeProfitPrice       = 50.0;        // 最大止盈约50美元

//============================= 利润保护 =============================//
input group "=== 保本与追踪止盈 ==="
input bool             InpUseBreakEven             = true;
input double           InpBreakEvenTriggerPrice    = 10.0;        // 盈利10美元启动保本
input double           InpBreakEvenLockPrice       = 1.0;         // 锁定1美元利润
input bool             InpUseTrailingStop          = true;
input double           InpTrailingStartPrice       = 18.0;        // 盈利18美元启动追踪
input double           InpTrailingDistancePrice    = 8.0;         // 距当前价格8美元
input double           InpTrailingStepPrice        = 1.0;         // 至少改善1美元才修改

//============================= 单日风控 =============================//
input group "=== 单日风险控制 ==="
input double           InpDailyLossLimitPercent    = 20.0;        // 单日最大回撤20%
input bool             InpCloseAtDailyLossLimit    = true;        // 达到后平掉本EA持仓
input double           InpDailyProfitLimitPercent  = 0.0;         // 0=不限制

//============================= 交易时段 =============================//
input group "=== 交易时段（服务器时间）==="
input bool             InpUseTradingSession        = false;
input int              InpSessionStartHour         = 7;
input int              InpSessionEndHour           = 23;

//============================= 显示设置 =============================//
input group "=== 图表显示 ==="
input bool             InpShowStatusPanel          = true;

//============================= 全局变量 =============================//
string   g_symbol                  = "";
int      g_atr_handle              = INVALID_HANDLE;
int      g_trend_ema_handle        = INVALID_HANDLE;
datetime g_last_entry_bar_time     = 0;
datetime g_last_trade_time         = 0;
datetime g_day_start_time          = 0;
double   g_day_start_balance       = 0.0;
bool     g_daily_limit_triggered   = false;

//+------------------------------------------------------------------+
//| 工具：限制数值范围                                               |
//+------------------------------------------------------------------+
double ClampValue(const double value,
                  const double minimum,
                  const double maximum)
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
//| 工具：手数精度                                                   |
//+------------------------------------------------------------------+
int VolumeDigits(const double step)
{
   int digits = 0;
   double value = step;

   while(digits < 8 && MathAbs(value - MathRound(value)) > 1e-8)
   {
      value *= 10.0;
      digits++;
   }

   return(digits);
}

//+------------------------------------------------------------------+
//| 工具：手数标准化                                                 |
//+------------------------------------------------------------------+
double NormalizeVolume(const double requested_volume)
{
   double min_volume = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_MIN);
   double max_volume = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_MAX);
   double step       = SymbolInfoDouble(g_symbol, SYMBOL_VOLUME_STEP);

   if(step <= 0.0)
      step = min_volume;

   double volume = ClampValue(requested_volume, min_volume, max_volume);
   volume = MathFloor(volume / step + 1e-8) * step;

   return(NormalizeDouble(volume, VolumeDigits(step)));
}

//+------------------------------------------------------------------+
//| 获取当天零点                                                     |
//+------------------------------------------------------------------+
datetime GetDayStart(const datetime current_time)
{
   MqlDateTime dt;
   TimeToStruct(current_time, dt);

   dt.hour = 0;
   dt.min  = 0;
   dt.sec  = 0;

   return(StructToTime(dt));
}

//+------------------------------------------------------------------+
//| 计算本EA当天已实现净利润                                         |
//+------------------------------------------------------------------+
double GetTodayClosedProfit()
{
   datetime now       = TimeCurrent();
   datetime day_start = GetDayStart(now);

   if(!HistorySelect(day_start, now))
      return(0.0);

   double total_profit = 0.0;
   int total_deals = HistoryDealsTotal();

   for(int i = 0; i < total_deals; i++)
   {
      ulong ticket = HistoryDealGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = HistoryDealGetString(ticket, DEAL_SYMBOL);
      long magic    = HistoryDealGetInteger(ticket, DEAL_MAGIC);

      if(symbol != g_symbol || (ulong)magic != InpMagicNumber)
         continue;

      long deal_type = HistoryDealGetInteger(ticket, DEAL_TYPE);

      if(deal_type != DEAL_TYPE_BUY && deal_type != DEAL_TYPE_SELL)
         continue;

      total_profit += HistoryDealGetDouble(ticket, DEAL_PROFIT);
      total_profit += HistoryDealGetDouble(ticket, DEAL_SWAP);
      total_profit += HistoryDealGetDouble(ticket, DEAL_COMMISSION);
   }

   return(total_profit);
}

//+------------------------------------------------------------------+
//| 统计本EA当天开仓次数                                             |
//+------------------------------------------------------------------+
int GetTodayEntryCount()
{
   datetime now       = TimeCurrent();
   datetime day_start = GetDayStart(now);

   if(!HistorySelect(day_start, now))
      return(0);

   int count = 0;
   int total_deals = HistoryDealsTotal();

   for(int i = 0; i < total_deals; i++)
   {
      ulong ticket = HistoryDealGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = HistoryDealGetString(ticket, DEAL_SYMBOL);
      long magic    = HistoryDealGetInteger(ticket, DEAL_MAGIC);

      if(symbol != g_symbol || (ulong)magic != InpMagicNumber)
         continue;

      long deal_type  = HistoryDealGetInteger(ticket, DEAL_TYPE);
      long deal_entry = HistoryDealGetInteger(ticket, DEAL_ENTRY);

      if((deal_type == DEAL_TYPE_BUY || deal_type == DEAL_TYPE_SELL) &&
         (deal_entry == DEAL_ENTRY_IN || deal_entry == DEAL_ENTRY_INOUT))
      {
         count++;
      }
   }

   return(count);
}

//+------------------------------------------------------------------+
//| 重置/恢复当天风控基准                                            |
//+------------------------------------------------------------------+
void RefreshDailyState()
{
   datetime current_day_start = GetDayStart(TimeCurrent());

   if(current_day_start == g_day_start_time && g_day_start_balance > 0.0)
      return;

   g_day_start_time = current_day_start;

   double closed_profit = GetTodayClosedProfit();
   double balance       = AccountInfoDouble(ACCOUNT_BALANCE);

   g_day_start_balance     = balance - closed_profit;
   g_daily_limit_triggered = false;

   if(g_day_start_balance <= 0.0)
      g_day_start_balance = balance;
}

//+------------------------------------------------------------------+
//| 当前单日收益率                                                   |
//+------------------------------------------------------------------+
double GetDailyReturnPercent()
{
   RefreshDailyState();

   if(g_day_start_balance <= 0.0)
      return(0.0);

   double equity = AccountInfoDouble(ACCOUNT_EQUITY);

   return(
      (equity - g_day_start_balance) /
      g_day_start_balance * 100.0
   );
}

//+------------------------------------------------------------------+
//| 是否存在本EA持仓                                                 |
//+------------------------------------------------------------------+
bool HasStrategyPosition()
{
   int total = PositionsTotal();

   for(int i = 0; i < total; i++)
   {
      ulong ticket = PositionGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = PositionGetString(POSITION_SYMBOL);
      long magic    = PositionGetInteger(POSITION_MAGIC);

      if(symbol == g_symbol && (ulong)magic == InpMagicNumber)
         return(true);
   }

   return(false);
}

//+------------------------------------------------------------------+
//| 平掉本EA全部持仓                                                 |
//+------------------------------------------------------------------+
void CloseAllStrategyPositions()
{
   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = PositionGetString(POSITION_SYMBOL);
      long magic    = PositionGetInteger(POSITION_MAGIC);

      if(symbol != g_symbol || (ulong)magic != InpMagicNumber)
         continue;

      if(!trade.PositionClose(ticket))
      {
         Print(
            "风控平仓失败，ticket=", ticket,
            "，retcode=", trade.ResultRetcode(),
            "，", trade.ResultRetcodeDescription()
         );
      }
   }
}

//+------------------------------------------------------------------+
//| 单日风险限制                                                     |
//+------------------------------------------------------------------+
bool DailyRiskAllowsTrading()
{
   double daily_return = GetDailyReturnPercent();

   bool loss_limit_reached =
      InpDailyLossLimitPercent > 0.0 &&
      daily_return <= -InpDailyLossLimitPercent;

   bool profit_limit_reached =
      InpDailyProfitLimitPercent > 0.0 &&
      daily_return >= InpDailyProfitLimitPercent;

   if(loss_limit_reached || profit_limit_reached)
   {
      g_daily_limit_triggered = true;

      if(loss_limit_reached &&
         InpCloseAtDailyLossLimit &&
         HasStrategyPosition())
      {
         CloseAllStrategyPositions();
      }

      return(false);
   }

   return(!g_daily_limit_triggered);
}

//+------------------------------------------------------------------+
//| 判断交易时段                                                     |
//+------------------------------------------------------------------+
bool IsWithinTradingSession()
{
   if(!InpUseTradingSession)
      return(true);

   MqlDateTime dt;
   TimeToStruct(TimeCurrent(), dt);

   int start_hour = MathMax(0, MathMin(23, InpSessionStartHour));
   int end_hour   = MathMax(0, MathMin(23, InpSessionEndHour));

   if(start_hour == end_hour)
      return(true);

   if(start_hour < end_hour)
      return(dt.hour >= start_hour && dt.hour < end_hour);

   return(dt.hour >= start_hour || dt.hour < end_hour);
}

//+------------------------------------------------------------------+
//| 当前点差（价格差）                                               |
//+------------------------------------------------------------------+
double GetCurrentSpreadPrice()
{
   MqlTick tick;

   if(!SymbolInfoTick(g_symbol, tick))
      return(DBL_MAX);

   return(tick.ask - tick.bid);
}

//+------------------------------------------------------------------+
//| 获取ATR                                                          |
//+------------------------------------------------------------------+
bool GetATRValue(const int shift, double &atr_value)
{
   double buffer[1];

   if(CopyBuffer(g_atr_handle, 0, shift, 1, buffer) != 1)
      return(false);

   atr_value = buffer[0];

   return(atr_value > 0.0);
}

//+------------------------------------------------------------------+
//| 获取趋势方向：1=多，-1=空，0=不明确                             |
//+------------------------------------------------------------------+
int GetTrendDirection()
{
   if(!InpUseTrendFilter)
      return(0);

   double ema_current[1];
   double ema_previous[1];

   if(CopyBuffer(g_trend_ema_handle, 0, 1, 1, ema_current) != 1)
      return(0);

   if(CopyBuffer(g_trend_ema_handle, 0, 2, 1, ema_previous) != 1)
      return(0);

   double close_value = iClose(g_symbol, InpTrendTimeframe, 1);

   if(close_value <= 0.0)
      return(0);

   bool uptrend = close_value > ema_current[0];
   bool downtrend = close_value < ema_current[0];

   if(InpRequireEMASlope)
   {
      uptrend   = uptrend   && ema_current[0] > ema_previous[0];
      downtrend = downtrend && ema_current[0] < ema_previous[0];
   }

   if(uptrend)
      return(1);

   if(downtrend)
      return(-1);

   return(0);
}

//+------------------------------------------------------------------+
//| 检查距离上次开仓是否达到最少K线数                                |
//+------------------------------------------------------------------+
bool CooldownAllowsEntry()
{
   if(InpMinBarsBetweenTrades <= 0 || g_last_trade_time <= 0)
      return(true);

   int shift = iBarShift(
      g_symbol,
      InpEntryTimeframe,
      g_last_trade_time,
      false
   );

   if(shift < 0)
      return(true);

   return(shift >= InpMinBarsBetweenTrades);
}

//+------------------------------------------------------------------+
//| 开仓前通用检查                                                   |
//+------------------------------------------------------------------+
bool CanOpenNewTrade()
{
   if(!TerminalInfoInteger(TERMINAL_TRADE_ALLOWED))
      return(false);

   if(!MQLInfoInteger(MQL_TRADE_ALLOWED))
      return(false);

   long trade_mode = SymbolInfoInteger(g_symbol, SYMBOL_TRADE_MODE);

   if(trade_mode == SYMBOL_TRADE_MODE_DISABLED ||
      trade_mode == SYMBOL_TRADE_MODE_CLOSEONLY)
   {
      return(false);
   }

   if(!IsWithinTradingSession())
      return(false);

   if(!DailyRiskAllowsTrading())
      return(false);

   if(GetTodayEntryCount() >= InpMaxTradesPerDay)
      return(false);

   if(HasStrategyPosition())
      return(false);

   if(!CooldownAllowsEntry())
      return(false);

   if(InpMaxSpreadPrice > 0.0 &&
      GetCurrentSpreadPrice() > InpMaxSpreadPrice)
   {
      return(false);
   }

   return(true);
}

//+------------------------------------------------------------------+
//| 根据经纪商最小止损距离修正SL/TP                                  |
//+------------------------------------------------------------------+
void AdjustStopsForBroker(const bool is_buy,
                          const double entry_price,
                          double &stop_loss,
                          double &take_profit)
{
   double point = SymbolInfoDouble(g_symbol, SYMBOL_POINT);

   long stops_level_points =
      SymbolInfoInteger(g_symbol, SYMBOL_TRADE_STOPS_LEVEL);

   double minimum_distance =
      MathMax(stops_level_points * point, point);

   if(is_buy)
   {
      stop_loss   = MathMin(stop_loss, entry_price - minimum_distance);
      take_profit = MathMax(take_profit, entry_price + minimum_distance);
   }
   else
   {
      stop_loss   = MathMax(stop_loss, entry_price + minimum_distance);
      take_profit = MathMin(take_profit, entry_price - minimum_distance);
   }

   stop_loss   = NormalizePrice(stop_loss);
   take_profit = NormalizePrice(take_profit);
}

//+------------------------------------------------------------------+
//| 执行开仓                                                         |
//+------------------------------------------------------------------+
bool OpenPosition(const bool is_buy,
                  const double atr_value)
{
   MqlTick tick;

   if(!SymbolInfoTick(g_symbol, tick))
      return(false);

   double volume = NormalizeVolume(InpFixedLot);

   double stop_distance = ClampValue(
      atr_value * InpStopATRMultiplier,
      InpMinStopPrice,
      InpMaxStopPrice
   );

   double take_profit_distance = ClampValue(
      stop_distance * InpRiskReward,
      InpMinTakeProfitPrice,
      InpMaxTakeProfitPrice
   );

   double entry_price = is_buy ? tick.ask : tick.bid;

   double stop_loss;
   double take_profit;

   if(is_buy)
   {
      stop_loss   = entry_price - stop_distance;
      take_profit = entry_price + take_profit_distance;
   }
   else
   {
      stop_loss   = entry_price + stop_distance;
      take_profit = entry_price - take_profit_distance;
   }

   AdjustStopsForBroker(
      is_buy,
      entry_price,
      stop_loss,
      take_profit
   );

   string comment = is_buy ?
      "Gold Breakout BUY" :
      "Gold Breakout SELL";

   bool result;

   if(is_buy)
   {
      result = trade.Buy(
         volume,
         g_symbol,
         0.0,
         stop_loss,
         take_profit,
         comment
      );
   }
   else
   {
      result = trade.Sell(
         volume,
         g_symbol,
         0.0,
         stop_loss,
         take_profit,
         comment
      );
   }

   if(result)
   {
      g_last_trade_time = TimeCurrent();

      Print(
         comment,
         " 成功，手数=", DoubleToString(volume, 2),
         "，SL=", DoubleToString(stop_loss, 2),
         "，TP=", DoubleToString(take_profit, 2)
      );

      return(true);
   }

   Print(
      comment,
      " 失败，retcode=", trade.ResultRetcode(),
      "，", trade.ResultRetcodeDescription()
   );

   return(false);
}

//+------------------------------------------------------------------+
//| 检测阻力/支撑突破                                                |
//+------------------------------------------------------------------+
void CheckBreakoutSignal()
{
   if(!CanOpenNewTrade())
      return;

   int required = InpBreakoutLookback + 3;

   MqlRates rates[];
   ArraySetAsSeries(rates, true);

   if(CopyRates(
         g_symbol,
         InpEntryTimeframe,
         0,
         required,
         rates
      ) < required)
   {
      return;
   }

   double atr_value;

   if(!GetATRValue(1, atr_value))
      return;

   double resistance = -DBL_MAX;
   double support    = DBL_MAX;

   // 排除信号K线[1]，使用更早的N根K线构建阻力/支撑
   for(int i = 2; i < 2 + InpBreakoutLookback; i++)
   {
      resistance = MathMax(resistance, rates[i].high);
      support    = MathMin(support, rates[i].low);
   }

   MqlRates signal_bar   = rates[1];
   MqlRates previous_bar = rates[2];

   bool buy_signal =
      signal_bar.close > resistance + InpBreakoutBufferPrice &&
      previous_bar.close <= resistance;

   bool sell_signal =
      signal_bar.close < support - InpBreakoutBufferPrice &&
      previous_bar.close >= support;

   if(InpRequireCandleDirection)
   {
      buy_signal =
         buy_signal &&
         signal_bar.close > signal_bar.open;

      sell_signal =
         sell_signal &&
         signal_bar.close < signal_bar.open;
   }

   if(InpUseBodyFilter)
   {
      double candle_body =
         MathAbs(signal_bar.close - signal_bar.open);

      bool body_valid =
         candle_body >= atr_value * InpMinBodyATRRatio;

      buy_signal  = buy_signal  && body_valid;
      sell_signal = sell_signal && body_valid;
   }

   if(InpUseTrendFilter)
   {
      int trend_direction = GetTrendDirection();

      buy_signal  = buy_signal  && trend_direction == 1;
      sell_signal = sell_signal && trend_direction == -1;
   }

   if(InpAllowBuy && buy_signal)
   {
      OpenPosition(true, atr_value);
      return;
   }

   if(InpAllowSell && sell_signal)
      OpenPosition(false, atr_value);
}

//+------------------------------------------------------------------+
//| 保本和追踪止盈                                                   |
//+------------------------------------------------------------------+
void ManageOpenPositions()
{
   MqlTick tick;

   if(!SymbolInfoTick(g_symbol, tick))
      return;

   double point = SymbolInfoDouble(g_symbol, SYMBOL_POINT);
   double minimum_stop_distance =
      MathMax(
         SymbolInfoInteger(g_symbol, SYMBOL_TRADE_STOPS_LEVEL) * point,
         point
      );

   for(int i = PositionsTotal() - 1; i >= 0; i--)
   {
      ulong ticket = PositionGetTicket(i);

      if(ticket == 0)
         continue;

      string symbol = PositionGetString(POSITION_SYMBOL);
      long magic    = PositionGetInteger(POSITION_MAGIC);

      if(symbol != g_symbol || (ulong)magic != InpMagicNumber)
         continue;

      long position_type =
         PositionGetInteger(POSITION_TYPE);

      double open_price =
         PositionGetDouble(POSITION_PRICE_OPEN);

      double current_sl =
         PositionGetDouble(POSITION_SL);

      double current_tp =
         PositionGetDouble(POSITION_TP);

      double new_sl = current_sl;
      bool need_modify = false;

      if(position_type == POSITION_TYPE_BUY)
      {
         double profit_distance = tick.bid - open_price;

         if(InpUseBreakEven &&
            profit_distance >= InpBreakEvenTriggerPrice)
         {
            double break_even_sl =
               open_price + InpBreakEvenLockPrice;

            if(current_sl == 0.0 ||
               break_even_sl > new_sl)
            {
               new_sl = break_even_sl;
               need_modify = true;
            }
         }

         if(InpUseTrailingStop &&
            profit_distance >= InpTrailingStartPrice)
         {
            double trailing_sl =
               tick.bid - InpTrailingDistancePrice;

            if((current_sl == 0.0 ||
                trailing_sl >= current_sl + InpTrailingStepPrice) &&
               trailing_sl > new_sl)
            {
               new_sl = trailing_sl;
               need_modify = true;
            }
         }

         new_sl = MathMin(
            new_sl,
            tick.bid - minimum_stop_distance
         );
      }
      else if(position_type == POSITION_TYPE_SELL)
      {
         double profit_distance = open_price - tick.ask;

         if(InpUseBreakEven &&
            profit_distance >= InpBreakEvenTriggerPrice)
         {
            double break_even_sl =
               open_price - InpBreakEvenLockPrice;

            if(current_sl == 0.0 ||
               break_even_sl < new_sl)
            {
               new_sl = break_even_sl;
               need_modify = true;
            }
         }

         if(InpUseTrailingStop &&
            profit_distance >= InpTrailingStartPrice)
         {
            double trailing_sl =
               tick.ask + InpTrailingDistancePrice;

            if((current_sl == 0.0 ||
                trailing_sl <= current_sl - InpTrailingStepPrice) &&
               (new_sl == 0.0 || trailing_sl < new_sl))
            {
               new_sl = trailing_sl;
               need_modify = true;
            }
         }

         new_sl = MathMax(
            new_sl,
            tick.ask + minimum_stop_distance
         );
      }

      if(!need_modify)
         continue;

      new_sl = NormalizePrice(new_sl);

      if(MathAbs(new_sl - current_sl) < point)
         continue;

      if(!trade.PositionModify(ticket, new_sl, current_tp))
      {
         Print(
            "修改保护止损失败，ticket=", ticket,
            "，retcode=", trade.ResultRetcode(),
            "，", trade.ResultRetcodeDescription()
         );
      }
   }
}

//+------------------------------------------------------------------+
//| 图表状态                                                         |
//+------------------------------------------------------------------+
void UpdateStatusPanel()
{
   if(!InpShowStatusPanel)
   {
      Comment("");
      return;
   }

   double daily_return = GetDailyReturnPercent();
   double spread       = GetCurrentSpreadPrice();
   int today_trades    = GetTodayEntryCount();

   string state = g_daily_limit_triggered ?
      "单日风控已触发" :
      "正常运行";

   Comment(
      "黄金趋势突破EA（MT5）\n",
      "品种：", g_symbol,
      "  固定手数：", DoubleToString(NormalizeVolume(InpFixedLot), 2), "\n",
      "状态：", state, "\n",
      "今日收益率：", DoubleToString(daily_return, 2), "%\n",
      "今日开仓：", today_trades, "/", InpMaxTradesPerDay, "\n",
      "当前点差：", DoubleToString(spread, 2), "\n",
      "持仓状态：", HasStrategyPosition() ? "持仓中" : "等待突破"
   );
}

//+------------------------------------------------------------------+
//| 初始化                                                           |
//+------------------------------------------------------------------+
int OnInit()
{
   g_symbol = InpTradeSymbol;

   if(StringLen(g_symbol) == 0)
      g_symbol = _Symbol;

   if(!SymbolSelect(g_symbol, true))
   {
      Print("无法选择交易品种：", g_symbol);
      return(INIT_FAILED);
   }

   if(InpFixedLot <= 0.0 ||
      InpBreakoutLookback < 3 ||
      InpATRPeriod <= 0 ||
      InpTrendEMAPeriod <= 0)
   {
      Print("参数错误，请检查手数、突破周期、ATR和EMA周期。");
      return(INIT_PARAMETERS_INCORRECT);
   }

   if(InpMinStopPrice <= 0.0 ||
      InpMaxStopPrice < InpMinStopPrice ||
      InpMinTakeProfitPrice <= 0.0 ||
      InpMaxTakeProfitPrice < InpMinTakeProfitPrice)
   {
      Print("止损止盈参数范围错误。");
      return(INIT_PARAMETERS_INCORRECT);
   }

   g_atr_handle = iATR(
      g_symbol,
      InpEntryTimeframe,
      InpATRPeriod
   );

   if(g_atr_handle == INVALID_HANDLE)
   {
      Print("ATR句柄创建失败。");
      return(INIT_FAILED);
   }

   g_trend_ema_handle = iMA(
      g_symbol,
      InpTrendTimeframe,
      InpTrendEMAPeriod,
      0,
      MODE_EMA,
      PRICE_CLOSE
   );

   if(g_trend_ema_handle == INVALID_HANDLE)
   {
      Print("EMA句柄创建失败。");
      return(INIT_FAILED);
   }

   trade.SetExpertMagicNumber(InpMagicNumber);
   trade.SetDeviationInPoints(InpSlippagePoints);
   trade.SetTypeFillingBySymbol(g_symbol);
   trade.SetAsyncMode(false);

   RefreshDailyState();

   g_last_entry_bar_time =
      iTime(g_symbol, InpEntryTimeframe, 0);

   Print(
      "黄金趋势突破EA初始化成功，品种=", g_symbol,
      "，入场周期=", EnumToString(InpEntryTimeframe),
      "，趋势周期=", EnumToString(InpTrendTimeframe)
   );

   return(INIT_SUCCEEDED);
}

//+------------------------------------------------------------------+
//| 卸载                                                             |
//+------------------------------------------------------------------+
void OnDeinit(const int reason)
{
   if(g_atr_handle != INVALID_HANDLE)
      IndicatorRelease(g_atr_handle);

   if(g_trend_ema_handle != INVALID_HANDLE)
      IndicatorRelease(g_trend_ema_handle);

   Comment("");
}

//+------------------------------------------------------------------+
//| 主函数                                                           |
//+------------------------------------------------------------------+
void OnTick()
{
   RefreshDailyState();
   DailyRiskAllowsTrading();
   ManageOpenPositions();
   UpdateStatusPanel();

   datetime current_bar_time =
      iTime(g_symbol, InpEntryTimeframe, 0);

   if(current_bar_time <= 0)
      return;

   if(current_bar_time == g_last_entry_bar_time)
      return;

   g_last_entry_bar_time = current_bar_time;

   CheckBreakoutSignal();
}
//+------------------------------------------------------------------+
