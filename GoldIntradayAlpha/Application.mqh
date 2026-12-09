// 应用层：负责 EA 生命周期编排、新 K 线检测、日内平仓与状态维护。
#ifndef GIA_APPLICATION_MQH
#define GIA_APPLICATION_MQH

#include "Signals.mqh"
#include "Execution.mqh"

/// @brief 黄金日内多因子 EA 应用控制器类，组合配置、状态、行情、信号与执行组件并负责全生命周期编排。
class CGiaApplication
{
private:
   /// @brief 策略参数配置组件。
   CGiaConfig     m_config;

   /// @brief 策略运行期状态管理组件。
   CGiaState      m_state;

   /// @brief 历史行情与亚盘区间重建组件。
   CGiaMarketData m_market;

   /// @brief 因子信号计算与入场过滤组件。
   CGiaSignals    m_signals;

   /// @brief 持仓查询与交易请求执行组件。
   CGiaExecution  m_execution;

   /// @brief 在新 K 线生成时管理可选时段微结构模块（因子四）的到期平仓与整点入场。
   /// @param now_t 当前服务器时间戳（单位：秒）。
   void ProcessTodModule(const datetime now_t)
   {
      if(!m_config.EnableTodDrift())
         return;

      // 先检查到期持仓平仓（达到设定分钟数则平掉）
      m_execution.CloseTodPositions(m_config.TodHoldMinutes() * 60, "TOD到期");

      MqlDateTime st;
      TimeToStruct(now_t, st);
      // 仅在整点前 5 分钟窗口内尝试开仓，防止偏离固定时段效应
      if(st.min >= 5)
         return;

      long hour_key = (long)st.year * 1000000L + (long)st.mon * 10000L + (long)st.day * 100L + (long)st.hour;
      if(hour_key == m_state.LastTodHourKey())
         return;

      int tod_dir = m_signals.EvalTodDriftSignal(st);
      if(tod_dir == 0)
         return;

      if(m_execution.HasTodPosition())
      {
         m_state.SetLastTodHourKey(hour_key);
         return;
      }

      bool ok = m_execution.ExecuteTodOrder((tod_dir == 1), m_config.TodFixedLot(), 0.0, 0.0,
                                            (tod_dir == 1 ? "GIA_TOD_多" : "GIA_TOD_空"));
      if(ok)
         m_state.SetLastTodHourKey(hour_key);
   }

public:
   /// @brief 构造应用控制器实例。
   CGiaApplication()
   {
   }

   /// @brief 初始化交易配置、校验输入参数、装配各层依赖并重置运行状态。
   /// @return 参数校验通过且品种可用时返回 INIT_SUCCEEDED，失败返回 INIT_FAILED。
   int Initialize()
   {
      m_config.LoadFromInputs();
      int valid = m_config.Validate();
      if(valid != INIT_SUCCEEDED)
         return(valid);

      m_market.Configure(m_config);
      m_signals.Configure(m_config);
      m_execution.Configure(m_config);
      m_state.Reset();

      PrintFormat("GoldIntradayAlpha 初始化完成：symbol=%s tf=%s asia=[%02d,%02d) activeEnd=%02d flatHour=%02d SL=%.2fx TP=%.2fx Tod=%s",
                  m_config.Symbol(), EnumToString(m_config.WorkTimeframe()), m_config.AsiaStartHour(), m_config.AsiaEndHour(),
                  m_config.ActiveEndHour(), m_config.FlatCloseHour(), m_config.StopRangeMult(), m_config.TakeRangeMult(),
                  (m_config.EnableTodDrift() ? "ON" : "OFF"));
      return(INIT_SUCCEEDED);
   }

   /// @brief 响应 EA 卸载事件并清理运行状态缓存。
   /// @param reason 终端传入的卸载原因代码。
   void Shutdown(const int reason)
   {
      m_state.ResetAsiaRange();
      if(m_config.EnableVerboseLog())
         PrintFormat("GoldIntradayAlpha 已停止：symbol=%s reason=%d", m_config.Symbol(), reason);
   }

   /// @brief 报价到达主调度方法：先检查日内强平，再仅在工作周期新 K 线生成时推进策略信号与下单。
   void ProcessTick()
   {
      datetime now_t = TimeCurrent();
      MqlDateTime now_st;
      TimeToStruct(now_t, now_st);
      int today_key = CGiaMarketData::MakeDateKey(now_t);

      // 1) 若已到或超过日内强平小时，先执行核心策略强平。
      if(now_st.hour >= m_config.FlatCloseHour() && m_execution.HasCorePosition())
      {
         if(m_execution.CloseCorePositions(0, "日内定时强平"))
            m_state.SetLastFlatDateKey(today_key);
      }

      // 2) 新 K 线检测（基于工作周期最新柱时间）
      datetime work_bar_time = 0;
      if(!m_market.ReadLatestWorkBarTime(work_bar_time))
         return;
      if(work_bar_time == m_state.LastWorkBarTime())
         return;
      m_state.SetLastWorkBarTime(work_bar_time);

      // 3) 处理可选时段微结构模块（按新 K 线检查到期与整点信号）
      ProcessTodModule(now_t);

      // 4) 核心亚盘箱体突破逻辑：非入场窗口直接返回
      if(!m_config.EnableAsiaBreakout())
         return;
      if(now_st.hour < m_config.AsiaEndHour() || now_st.hour >= m_config.ActiveEndHour())
         return;

      // 5) 防同日重复入场（内存状态 + 历史成交双保险）
      if(m_state.AsiaTradedDateKey() == today_key)
         return;
      if(m_execution.HasCoreTradedToday(CGiaMarketData::DayStart(now_t)))
      {
         m_state.SetAsiaTradedDateKey(today_key);
         return;
      }

      // 6) 拉取足够长度的工作周期历史 K 线（M15 约 160 根覆盖 40 小时）
      MqlRates rates[];
      if(!m_market.CopyRatesSeries(m_config.WorkTimeframe(), 160, rates))
         return;

      // 7) 若日期切换或尚未建立当日有效亚盘快照，则基于已收盘 K 线重建亚盘箱体
      SGiaAsiaRange asia_range;
      if(!m_state.IsAsiaRangeReady(today_key))
      {
         if(!m_market.BuildAsiaRange(rates, today_key, asia_range))
            return;
         m_state.SetAsiaRange(asia_range);
         if(m_config.EnableVerboseLog())
         {
            PrintFormat("今日亚盘区间就绪：date=%d bars=%d H=%.3f L=%.3f R=%.3f",
                        asia_range.date_key, asia_range.bar_count,
                        asia_range.high_price, asia_range.low_price, asia_range.range_price);
         }
      }
      else
      {
         m_state.GetAsiaRange(asia_range);
      }

      // 8) 使用最近一根已收盘 K 线（shift=1）判定突破信号
      int signal_dir = 0;
      if(!m_signals.EvalAsiaBreakoutSignal(rates[1], asia_range, signal_dir))
         return;

      double stop_dist = CGiaExecution::Clamp(asia_range.range_price * m_config.StopRangeMult(),
                                              m_config.MinStopPrice(), m_config.MaxStopPrice());
      double take_dist = (m_config.TakeRangeMult() > 0.0) ? (asia_range.range_price * m_config.TakeRangeMult()) : 0.0;
      double lots      = m_execution.CalcOrderLots(stop_dist);

      bool entered = m_execution.ExecuteCoreOrder((signal_dir == 1), lots, stop_dist, take_dist,
                                                  (signal_dir == 1 ? "GIA_亚盘突破_多" : "GIA_亚盘突破_空"));
      if(entered)
      {
         m_state.SetAsiaTradedDateKey(today_key);
         if(m_config.EnableVerboseLog())
         {
            PrintFormat("触发亚盘箱体突破：dir=%s bar=%s close=%.3f asiaH=%.3f asiaL=%.3f",
                        (signal_dir == 1 ? "BUY" : "SELL"), TimeToString(rates[1].time),
                        rates[1].close, asia_range.high_price, asia_range.low_price);
         }
      }
   }
};

#endif
