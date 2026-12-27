//+------------------------------------------------------------------+
//|                                                        State.mqh |
//|              Kaito EA 状态层：运行状态结构体与盈亏统计数据结构   |
//+------------------------------------------------------------------+
#ifndef KAITO_STATE_MQH
#define KAITO_STATE_MQH

#property strict

#include "Inputs.mqh"

/// @brief 策略运行期集中状态，由应用层统一持有并按职责传递更新。
struct SKaitoRuntimeState
{
   /// @brief 当前交易品种名称，由应用层在初始化时写入。
   string   symbol;
   /// @brief 当日随机时间偏移（单位：分钟，范围 -3~+3）；[0..2] 对应 3 笔开仓，[3] 对应平仓；由信号层在初始化及跨日时写入。
   int      offsetMinutes[KAITO_OFFSET_COUNT];
   /// @brief 已处理的最近 M1 K 线总数（单位：根），由应用层在 OnTick 新分钟柱推进时写入。
   int      minuteBars;
   /// @brief 已处理的最近策略基准交易日序号（strategyTime / 86400，单位：天），由应用层在跨日重置时写入。
   int      strategyDay;
   /// @brief 当日各腿是否已成功开仓标志（索引 0~2 对应腿 1~3），由应用层在跨日重置及开仓成功后写入。
   bool     didEnter[KAITO_LEG_COUNT];
   /// @brief 当日是否已触发日内最大回撤熔断标志，由执行层在日内回撤检查时写入。
   bool     lossHit;
   /// @brief 各腿订单注释文本（例如 Kaito1~Kaito3），由应用层在初始化时写入。
   string   legComment[KAITO_LEG_COUNT];
   /// @brief 日内回撤统计对应的策略基准日零点时间戳（单位：秒），由执行层写入。
   datetime drawdownDay;
   /// @brief EA 启动时记录的初始账户余额（单位：账户货币），由应用层在初始化时写入。
   double   initialBalance;
   /// @brief 当前交易日开始时的基准账户余额（单位：账户货币），由执行层在跨日时写入。
   double   dayBalance;
   /// @brief 最近一次输出 ATR 历史等待告警的服务器时间戳（单位：秒），用于限流日志输出，由应用层写入。
   datetime lastAtrWarnTime;
   /// @brief 解析后生效的经纪商冬令时 GMT 偏移（单位：小时），由应用层在初始化时写入。
   int      brokerWinterOffset;
   /// @brief 解析后生效的经纪商夏令时 GMT 偏移（单位：小时），由应用层在初始化时写入。
   int      brokerSummerOffset;
   /// @brief 策略测试器自动模式下是否成功根据品种交易时段推断出经纪商偏移标志，由应用层写入。
   bool     testerTzAutoDetected;

   /// @brief 将全部运行状态重置为安全的初始默认值。
   void Reset()
   {
      symbol = "";
      ArrayInitialize(offsetMinutes, 0);
      minuteBars = 0;
      strategyDay = -1;
      ArrayInitialize(didEnter, false);
      lossHit = false;
      for(int i = 0; i < KAITO_LEG_COUNT; i++)
         legComment[i] = "";
      drawdownDay = 0;
      initialBalance = 0.0;
      dayBalance = 0.0;
      lastAtrWarnTime = 0;
      brokerWinterOffset = InpWinterGmtOffset;
      brokerSummerOffset = InpSummerGmtOffset;
      testerTzAutoDetected = false;
   }
};

/// @brief 面板展示用的盈亏汇总结构体（单位均为账户货币）。
struct SKaitoProfitSummary
{
   double closed;    ///< 历史已平仓净盈亏（含手续费与隔夜息，单位：账户货币）
   double today;     ///< 当日已平仓净盈亏（含手续费与隔夜息，单位：账户货币）
   double fees;      ///< 累计手续费与佣金（单位：账户货币）
   double swap;      ///< 已平仓累计隔夜息（单位：账户货币）
   double floating;  ///< 当前在持仓位浮动净盈亏（含浮动隔夜息，单位：账户货币）
   double openSwap;  ///< 当前在持仓位累计隔夜息（单位：账户货币）

   /// @brief 清零所有盈亏汇总字段。
   void Reset()
   {
      closed   = 0.0;
      today    = 0.0;
      fees     = 0.0;
      swap     = 0.0;
      floating = 0.0;
      openSwap = 0.0;
   }
};

#endif // KAITO_STATE_MQH
//+------------------------------------------------------------------+
