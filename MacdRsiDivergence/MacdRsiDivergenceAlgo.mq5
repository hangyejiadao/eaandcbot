//+------------------------------------------------------------------+
//|                                      MacdRsiDivergenceAlgo.mq5   |
//|                                              Hang                 |
//| RSI 超卖/超买 + MACD 交叉交易机器人                               |
//|                                                                  |
//| 做多：RSI 先出现超卖，之后出现 MACD 金叉。                        |
//| 做空：RSI 先出现超买，之后出现 MACD 死叉。                        |
//| 判断和交易逻辑封装在 CRsiMacdCrossStrategy 类中。                 |
//+------------------------------------------------------------------+
#property copyright "Hang"
#property version   "1.31"
#property description "RSI 超卖/超买后等待 MACD 金叉/死叉交易，带 ATR 止盈止损和分档移动止损"

#include "Include/RsiMacdCrossStrategy.mqh"

//--- RSI 参数
input group "RSI 参数"
input int                InpRsiPeriod       = 14;            // RSI 周期（根）
input ENUM_APPLIED_PRICE InpRsiAppliedPrice = PRICE_CLOSE;   // RSI 计算价格
input double             InpOversoldLevel   = 30.0;          // 超卖阈值
input double             InpOverboughtLevel = 70.0;          // 超买阈值

//--- MACD 参数
input group "MACD 参数"
input int                InpMacdFastPeriod   = 12;           // MACD 快线周期（根）
input int                InpMacdSlowPeriod   = 26;           // MACD 慢线周期（根）
input int                InpMacdSignalPeriod = 9;            // MACD 信号线周期（根）
input ENUM_APPLIED_PRICE InpMacdAppliedPrice = PRICE_CLOSE;  // MACD 计算价格

//--- 交易参数
input group "交易参数"
input double InpLotSize         = 0.10;       // 每次交易手数
input int    InpDeviationPoints = 20;         // 允许的最大滑点（点）
input long   InpMagicNumber     = 20261114;   // EA 持仓识别魔术号
input bool   InpEnableTrading   = true;       // 是否启用实际下单

//--- ATR 止盈止损参数（当前周期上一根收盘 K 线；自动适配 2/3/5 位报价）
input group "ATR 止盈止损"
input bool   InpUseAtrStopLoss          = true; // 是否启用 ATR 止损
input double InpAtrStopMultiplier       = 1.5;  // 止损距离（ATR 倍数）
input bool   InpUseAtrTakeProfit        = true; // 是否启用 ATR 止盈
input double InpAtrTakeProfitMultiplier = 3.0;  // 止盈距离（ATR 倍数）
input int    InpAtrPeriod               = 14;   // ATR 周期（根）

//--- 分档移动止损参数（按每手账户货币金额计算）
input group "移动止损"
input bool   InpUseTrailingStop  = false;      // 是否启用移动止损
input double InpTrailTrigger1    = 100.0;     // 第一档触发金额（每手）
input double InpTrailLock1       = 10.0;      // 第一档锁利金额（每手）
input double InpTrailTrigger2    = 150.0;     // 第二档触发金额（每手）
input double InpTrailLock2       = 50.0;      // 第二档锁利金额（每手）
input double InpTrailTrigger3    = 200.0;     // 第三档触发金额（每手）
input double InpTrailLock3       = 60.0;      // 第三档锁利金额（每手）

CRsiMacdCrossStrategy g_strategy; // RSI+MACD 交叉交易策略对象

//+------------------------------------------------------------------+
//| EA 初始化：委托给策略类                                          |
//+------------------------------------------------------------------+
int OnInit()
{
  return g_strategy.Init(InpRsiPeriod,
                         InpRsiAppliedPrice,
                         InpOversoldLevel,
                         InpOverboughtLevel,
                         InpMacdFastPeriod,
                         InpMacdSlowPeriod,
                         InpMacdSignalPeriod,
                         InpMacdAppliedPrice,
                         InpLotSize,
                         InpDeviationPoints,
                         (ulong)InpMagicNumber,
                         InpEnableTrading,
                         InpUseAtrStopLoss,
                         InpAtrStopMultiplier,
                         InpUseAtrTakeProfit,
                         InpAtrTakeProfitMultiplier,
                         InpAtrPeriod,
                         InpUseTrailingStop,
                         InpTrailTrigger1,
                         InpTrailLock1,
                         InpTrailTrigger2,
                         InpTrailLock2,
                         InpTrailTrigger3,
                         InpTrailLock3);
}

//+------------------------------------------------------------------+
//| EA 卸载：委托给策略类释放指标资源                                |
//+------------------------------------------------------------------+
void OnDeinit(const int reason) // reason：EA 卸载原因代码
{
  g_strategy.Deinit();
}

//+------------------------------------------------------------------+
//| 每个 tick：处理交易信号并持续管理移动止损                        |
//+------------------------------------------------------------------+
void OnTick()
{
  g_strategy.ProcessTick();
}
//+------------------------------------------------------------------+
