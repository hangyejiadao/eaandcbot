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
#property version   "1.20"
#property description "RSI 超卖/超买后等待 MACD 金叉/死叉交易"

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
                         InpEnableTrading);
}

//+------------------------------------------------------------------+
//| EA 卸载：委托给策略类释放指标资源                                |
//+------------------------------------------------------------------+
void OnDeinit(const int reason) // reason：EA 卸载原因代码
{
  g_strategy.Deinit();
}

//+------------------------------------------------------------------+
//| 每个 tick：委托给策略类处理最新已收盘 K 线                       |
//+------------------------------------------------------------------+
void OnTick()
{
  g_strategy.ProcessNewClosedBar();
}
//+------------------------------------------------------------------+