//+------------------------------------------------------------------+
//|                                                      Signals.mqh |
//|  网格 EA 信号层：封装风控、过滤、篮子平仓及开层条件判定类         |
//+------------------------------------------------------------------+
#ifndef GRIDEA_SIGNALS_MQH
#define GRIDEA_SIGNALS_MQH

#include "State.mqh"
#include "MarketData.mqh"

/// @brief 网格 EA 信号与风控判定类，负责计算权益硬止损、时段/趋势过滤、篮子止盈止损及开层触发条件，不发送交易请求。
class CGridSignals
{
private:
   /// @brief 只读策略配置对象指针，由 Bind 方法注入。
   const CGridConfig     *m_config;

   /// @brief 只读运行状态对象指针，由 Bind 方法注入。
   const CGridState      *m_state;

   /// @brief 只读行情与指标对象指针，由 Bind 方法注入。
   const CGridMarketData *m_market;

public:
   /// @brief 构造信号判定对象并将依赖指针初始化为空。
   CGridSignals()
      : m_config(NULL),
        m_state(NULL),
        m_market(NULL)
   {
   }

   /// @brief 绑定配置、状态与行情依赖对象。
   /// @param config 策略配置对象引用。
   /// @param state 运行状态对象引用。
   /// @param market 行情与指标对象引用。
   void Bind(const CGridConfig &config, const CGridState &state, const CGridMarketData &market)
   {
      m_config = GetPointer(config);
      m_state  = GetPointer(state);
      m_market = GetPointer(market);
   }

   /// @brief 判断账户权益是否达到权益峰值回撤硬止损条件。
   /// @param equity 当前账户权益（单位：账户货币）。
   /// @param peakEquity 历史账户权益峰值（单位：账户货币）。
   /// @return 当权益峰值大于 0 且当前权益小于等于硬止损阈值时返回 true，否则返回 false。
   bool IsEquityStopTriggered(const double equity, const double peakEquity) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return false;
      return (peakEquity > 0.0 && equity <= peakEquity * (1.0 - m_config.EquityStopPercent() / 100.0));
   }

   /// @brief 判断当前服务器时间是否位于禁止开新层的时段（换日时段与周五晚间）。
   /// @param serverTime 当前交易服务器时间（单位：秒）。
   /// @return 命中换日时段（04:55~05:05）或周五 23:00 及以后时返回 true，否则返回 false。
   /// @note 时段过滤仅拦截新开层，不拦截篮子止盈、篮子止损或权益硬止损平仓。
   bool IsSessionBlocked(const datetime serverTime) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return false;

      MqlDateTime dt;
      TimeToStruct(serverTime, dt);
      if(m_config.AvoidRollover())
      {
         int minutes = dt.hour * 60 + dt.min;
         if(minutes >= 4 * 60 + 55 && minutes <= 5 * 60 + 5)
            return true;
      }
      if(m_config.FridayLateStop() && dt.day_of_week == 5 && dt.hour >= 23)
         return true;
      return false;
   }

   /// @brief 判断指定方向是否被 H1 趋势过滤拦截（强趋势时停止逆势侧开仓）。
   /// @param type 计划开仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @return 处于强趋势且目标方向为逆势侧时返回 true；关闭过滤、数据未就绪或顺势/震荡时返回 false。
   /// @note 使用当前品种 PERIOD_H1 最近已收盘 K 线（shift=1）的 MA、ADX、ATR 与实时报价中间价判定。
   bool IsTrendBlocked(const ENUM_POSITION_TYPE type) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID || CheckPointer(m_market) == POINTER_INVALID)
         return false;
      if(!m_config.UseTrendFilter())
         return false;

      double ma  = 0.0;
      double adx = 0.0;
      double atr = 0.0;
      if(!m_market.ReadTrendIndicators(ma, adx, atr))
         return false;

      MqlTick tick;
      if(!m_market.ReadTick(tick))
         return false;

      double price = (tick.bid + tick.ask) * 0.5;
      bool strongTrend = (adx > m_config.AdxThreshold()) || (MathAbs(price - ma) > m_config.DeviationAtr() * atr);
      if(!strongTrend)
         return false;

      if(price > ma && type == POSITION_TYPE_SELL)
         return true;    // 上行强趋势：停止逆势做空
      if(price < ma && type == POSITION_TYPE_BUY)
         return true;    // 下行强趋势：停止逆势做多
      return false;
   }

   /// @brief 判断指定方向的持仓篮子是否满足整篮止盈条件。
   /// @param type 持仓篮子方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param s 该方向的持仓统计快照。
   /// @param tick 当前品种最新报价（用于均价点数口径的 bid/ask 比较）。
   /// @return 有持仓且达到金额口径或均价点数口径止盈阈值时返回 true，否则返回 false。
   bool IsBasketTakeProfit(const ENUM_POSITION_TYPE type, const SideStats &s, const MqlTick &tick) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID || s.count == 0)
         return false;

      if(m_config.TpMode() == TP_BY_MONEY)
         return (s.profit >= m_config.BasketTpMoney());

      double point = SymbolInfoDouble(m_config.Symbol(), SYMBOL_POINT);
      if(point <= 0.0)
         point = _Point;

      if(type == POSITION_TYPE_BUY)
         return (tick.bid >= s.avgPrice + m_config.BasketTpPoints() * point);
      return (tick.ask <= s.avgPrice - m_config.BasketTpPoints() * point);
   }

   /// @brief 判断单侧持仓篮子是否触发最大浮亏整篮止损条件。
   /// @param s 该方向的持仓统计快照。
   /// @return 有持仓且浮动盈亏小于等于负的单篮止损金额阈值时返回 true，否则返回 false。
   bool IsBasketStopLoss(const SideStats &s) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID || s.count == 0)
         return false;
      return (s.profit <= -m_config.BasketStopMoney());
   }

   /// @brief 判断当前铺网模式参数是否允许指定方向开仓。
   /// @param type 目标方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @return 允许该方向开仓返回 true，否则返回 false。
   bool IsSideModeAllowed(const ENUM_POSITION_TYPE type) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return false;
      if(type == POSITION_TYPE_BUY && m_config.Mode() == MODE_SHORT)
         return false;
      if(type == POSITION_TYPE_SELL && m_config.Mode() == MODE_LONG)
         return false;
      return true;
   }

   /// @brief 判断指定方向是否正处于篮子止损后的冷却期内。
   /// @param type 目标方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param now 当前交易服务器时间（单位：秒）。
   /// @return 当前时间早于该方向冷却截止时间时返回 true，否则返回 false。
   bool IsSideCoolingDown(const ENUM_POSITION_TYPE type, const datetime now) const
   {
      if(CheckPointer(m_state) == POINTER_INVALID)
         return false;
      return (now < m_state.CooldownUntil(type));
   }

   /// @brief 计算指定方向下一层网格开仓的触发价格。
   /// @param type 目标方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param s 该方向的持仓统计快照。
   /// @return 下一层触发价格（单位：报价价格）。
   /// @note 空仓时相对锚点偏移一个间距；已有持仓时多头相对最低开仓价向下、空头相对最高开仓价向上偏移一个间距。
   double CalcNextLayerPrice(const ENUM_POSITION_TYPE type, const SideStats &s) const
   {
      double anchor    = (CheckPointer(m_state) != POINTER_INVALID) ? m_state.Anchor() : 0.0;
      double stepPrice = (CheckPointer(m_state) != POINTER_INVALID) ? m_state.StepPrice() : 0.0;
      if(type == POSITION_TYPE_BUY)
         return (s.count == 0) ? (anchor - stepPrice) : (s.minOpen - stepPrice);
      return (s.count == 0) ? (anchor + stepPrice) : (s.maxOpen + stepPrice);
   }

   /// @brief 判断当前报价是否已穿越指定方向下一层的触发价格。
   /// @param type 目标方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param s 该方向的持仓统计快照。
   /// @param tick 当前品种最新报价。
   /// @return 多头 bid 小于等于触发价、或空头 ask 大于等于触发价时返回 true，否则返回 false。
   bool IsLayerPriceTriggered(const ENUM_POSITION_TYPE type, const SideStats &s, const MqlTick &tick) const
   {
      double level = CalcNextLayerPrice(type, s);
      if(type == POSITION_TYPE_BUY)
         return (tick.bid <= level);
      return (tick.ask >= level);
   }

   /// @brief 校验指定方向开新层的前置过滤条件（层数上限、方向模式、冷却期与趋势过滤）。
   /// @param type 目标方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param s 该方向的持仓统计快照。
   /// @param now 当前交易服务器时间（单位：秒）。
   /// @return 全部前置条件通过时返回 true，任一条件拦截时返回 false。
   bool CanAttemptOpenLayer(const ENUM_POSITION_TYPE type, const SideStats &s, const datetime now) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID)
         return false;
      if(s.count >= m_config.MaxLayers())
         return false;
      if(!IsSideModeAllowed(type))
         return false;
      if(IsSideCoolingDown(type, now))
         return false;
      if(IsTrendBlocked(type))
         return false;
      return true;
   }
};

#endif
