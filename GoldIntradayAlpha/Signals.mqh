// 信号层：计算各因子信号与入场过滤条件，严禁在本层直接调用交易接口。
#ifndef GIA_SIGNALS_MQH
#define GIA_SIGNALS_MQH

#include "MarketData.mqh"

/// @brief 黄金日内多因子策略信号判定类，封装亚盘箱体突破、动量对齐、CLV 过滤及固定时段漂移计算，不发送交易请求。
class CGiaSignals
{
private:
   /// @brief 只读策略配置对象指针，由 Configure 方法注入。
   const CGiaConfig *m_config;

public:
   /// @brief 构造信号判定对象并将配置指针初始化为空。
   CGiaSignals()
      : m_config(NULL)
   {
   }

   /// @brief 绑定策略配置对象。
   /// @param config 已初始化的只读策略配置对象引用。
   void Configure(const CGiaConfig &config)
   {
      m_config = GetPointer(config);
   }

   /// @brief 计算单根已收盘 K 线的收盘位置值 CLV = ((close - low) - (high - close)) / (high - low)。
   /// @param bar 待计算的已收盘 K 线结构。
   /// @return 区间 [-1.0, +1.0] 内的 CLV；振幅为零或数据异常时返回中性 0.0。
   static double CalcBarCLV(const MqlRates &bar)
   {
      if(!CGiaMarketData::IsValidBar(bar))
         return(0.0);
      double rng = bar.high - bar.low;
      if(rng <= 0.0)
         return(0.0);
      double clv = ((bar.close - bar.low) - (bar.high - bar.close)) / rng;
      if(!MathIsValidNumber(clv))
         return(0.0);
      return(clv);
   }

   /// @brief 判断已收盘工作周期 K 线（shift=1）是否触发亚盘箱体突破信号。
   /// @param closed_bar 最近已收盘的工作周期 K 线（shift=1）。
   /// @param asia 当日亚盘箱体区间快照。
   /// @param signal_dir 输出方向：1=做多突破，-1=做空突破，0=无信号/中性。
   /// @return 触发有效多空突破且通过动量与 CLV 过滤时返回 true，否则返回 false。
   bool EvalAsiaBreakoutSignal(const MqlRates &closed_bar, const SGiaAsiaRange &asia, int &signal_dir) const
   {
      signal_dir = 0;
      if(CheckPointer(m_config) == POINTER_INVALID)
         return(false);
      if(!m_config.EnableAsiaBreakout() || !asia.valid || !CGiaMarketData::IsValidBar(closed_bar))
         return(false);

      MqlDateTime bar_st;
      TimeToStruct(closed_bar.time, bar_st);
      // 仅允许在欧盘及美盘活跃入场窗口内触发，且须与亚盘同日。
      int bar_dkey = bar_st.year * 10000 + bar_st.mon * 100 + bar_st.day;
      if(bar_dkey != asia.date_key)
         return(false);
      if(bar_st.hour < m_config.AsiaEndHour() || bar_st.hour >= m_config.ActiveEndHour())
         return(false);

      int candidate = 0;
      if(closed_bar.close > asia.high_price)
         candidate = 1;
      else if(closed_bar.close < asia.low_price)
         candidate = -1;
      else
         return(false);

      if(candidate == 1 && !m_config.AllowBuy())
         return(false);
      if(candidate == -1 && !m_config.AllowSell())
         return(false);

      // 可选因子二：亚盘净动量方向对齐过滤
      if(m_config.UseAsiaMomAlign() && asia.open_price > 0.0)
      {
         double asia_ret = (asia.close_price - asia.open_price) / asia.open_price;
         if(!MathIsValidNumber(asia_ret))
            return(false);
         if(candidate == 1 && asia_ret < m_config.MinAsiaMomRatio())
            return(false);
         if(candidate == -1 && asia_ret > -m_config.MinAsiaMomRatio())
            return(false);
      }

      // 可选因子五：欧美盘 M15 CLV 防过度追高/杀跌微观过滤
      if(m_config.UseClvFilter())
      {
         double clv = CalcBarCLV(closed_bar);
         if(candidate == 1 && clv > m_config.MaxBreakoutClv())
            return(false);
         if(candidate == -1 && clv < -m_config.MaxBreakoutClv())
            return(false);
      }

      signal_dir = candidate;
      return(true);
   }

   /// @brief 判断当前服务器小时是否命中经过 2 年验证的固定时段微结构漂移窗口。
   /// @param server_st 当前服务器时间结构（UTC+0）。
   /// @return 1=做多窗口（06/11/23 UTC），-1=做空窗口（15 UTC），0=无信号。
   int EvalTodDriftSignal(const MqlDateTime &server_st) const
   {
      if(CheckPointer(m_config) == POINTER_INVALID || !m_config.EnableTodDrift())
         return(0);
      if(server_st.hour == 15)
         return(m_config.AllowSell() ? -1 : 0);
      if(server_st.hour == 6 || server_st.hour == 11 || server_st.hour == 23)
         return(m_config.AllowBuy() ? 1 : 0);
      return(0);
   }
};

#endif
