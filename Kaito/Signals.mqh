//+------------------------------------------------------------------+
//|                                                      Signals.mqh |
//|           Kaito EA 信号层：随机偏移生成与日内开平仓时间窗口判定  |
//+------------------------------------------------------------------+
#ifndef KAITO_SIGNALS_MQH
#define KAITO_SIGNALS_MQH

#property strict

#include "Inputs.mqh"
#include "State.mqh"
#include "MarketData.mqh"

/// @brief 日内时间策略信号引擎，仅负责时间窗口、偏移随机化与止损距离计算，不发送任何交易请求。
class CKaitoSignalEngine
{
public:
   /// @brief 构造函数。
   CKaitoSignalEngine()
   {
   }

   /// @brief 生成当日 3 个开仓腿与 1 个平仓时点的随机分钟偏移（范围 -3~+3 分钟）。
   /// @param state 运行状态对象，函数将更新其 offsetMinutes 数组。
   /// @note 消费 4 次 MathRand() 调用，与原策略随机数序列严格一致。
   void RandomizeDailyOffsets(SKaitoRuntimeState &state) const
   {
      for(int i = 0; i < KAITO_OFFSET_COUNT; i++)
         state.offsetMinutes[i] = MathRand() % 7 - 3;
      Print("Randomization  entry1 ", state.offsetMinutes[0], "min  entry2 ", state.offsetMinutes[1],
            "min  entry3 ", state.offsetMinutes[2], "min  close ", state.offsetMinutes[3], "min");
   }

   /// @brief 计算当日策略基准时钟下的有效日终平仓分钟数。
   /// @param market 行情层对象，用于查询品种实际交易时段。
   /// @param state 运行状态对象，读取当日平仓随机偏移 offsetMinutes[3]。
   /// @param strategyMidnight 当日策略基准零点时间戳（单位：秒）。
   /// @param shiftSeconds 策略基准时间相对经纪商服务器时间的偏移量（单位：秒）。
   /// @return 有效日终平仓时间（单位：距策略基准零点的分钟数）。
   int GetClosingMinute(const CKaitoMarketData &market,
                        const SKaitoRuntimeState &state,
                        const datetime strategyMidnight,
                        const int shiftSeconds) const
   {
      int target = KAITO_BASE_CLOSE_MINUTE + state.offsetMinutes[3];
      return(market.ClampClosingMinuteToSession(strategyMidnight, target, shiftSeconds));
   }

   /// @brief 判断当前服务器分钟数是否需要触发平仓检查（日终全平或隔日遗留单清理）。
   /// @param currentMinute 当前服务器时间距当日 00:00 的分钟数（单位：分钟）。
   /// @param closingMinute 当日有效日终平仓分钟数（单位：分钟）。
   /// @param state 运行状态对象，读取平仓偏移 offsetMinutes[3]。
   /// @param closeAll 输出标志：true 表示到达日终全平窗口，false 表示仅清理隔日遗留仓位。
   /// @return 需要调用执行层检查平仓时返回 true，否则返回 false。
   bool ShouldTriggerCloseCheck(const int currentMinute,
                                const int closingMinute,
                                const SKaitoRuntimeState &state,
                                bool &closeAll) const
   {
      closeAll = (currentMinute >= closingMinute);
      return(closeAll || currentMinute >= KAITO_STALE_CHECK_MINUTE + state.offsetMinutes[3]);
   }

   /// @brief 基于最近已收盘 D1 ATR(25) 计算叠加 ±5% 随机扰动后的原始止损价格距离。
   /// @param closedDailyAtr 已收盘 D1 ATR(25) 价格距离（单位：报价价格）。
   /// @return 叠加随机扰动后的原始止损距离（单位：报价价格）。
   /// @note 消费 1 次 MathRand() 调用，与原策略随机数序列严格一致。
   double ComputeRandomizedStopDistance(const double closedDailyAtr) const
   {
      return(closedDailyAtr * (1.0 + (MathRand() % 11 - 5) / 100.0));
   }

   /// @brief 判断当前是否处于允许开仓的交易日（周一至周四）且未触发日回撤熔断。
   /// @param state 运行状态对象，检查 lossHit 标志。
   /// @param weekday 当前星期几（0=周日 .. 6=周六）。
   /// @return 允许检查入场信号时返回 true，否则返回 false。
   bool IsEntryAllowedToday(const SKaitoRuntimeState &state, const int weekday) const
   {
      return(!state.lossHit && weekday >= 1 && weekday <= 4);
   }

   /// @brief 判断指定腿在当前分钟是否满足开多单时间窗口与未重复入场条件。
   /// @param leg 腿编号（0~2）。
   /// @param isOccupied 该腿当前是否已有在持仓位。
   /// @param currentMinute 当前服务器时间距当日 00:00 的分钟数（单位：分钟）。
   /// @param closingMinute 当日有效日终平仓分钟数（单位：分钟）。
   /// @param state 运行状态对象，读取 didEnter 与 offsetMinutes。
   /// @return 满足全部入场条件时返回 true，否则返回 false。
   bool ShouldEnterLeg(const int leg,
                       const bool isOccupied,
                       const int currentMinute,
                       const int closingMinute,
                       const SKaitoRuntimeState &state) const
   {
      if(leg < 0 || leg >= KAITO_LEG_COUNT)
         return(false);
      return(!isOccupied &&
             !state.didEnter[leg] &&
             currentMinute == KAITO_ENTRY_MINUTES[leg] + state.offsetMinutes[leg] &&
             currentMinute < closingMinute);
   }
};

#endif // KAITO_SIGNALS_MQH
//+------------------------------------------------------------------+
