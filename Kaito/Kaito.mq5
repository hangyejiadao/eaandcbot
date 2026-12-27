//+------------------------------------------------------------------+
//|                                                        Kaito.mq5 |
//|                     Kaito 日内时间窗口多头 EA（分层封装入口）    |
//|   顶层仅保留编译属性、应用层入口实例与 MQL5 生命周期事件转发     |
//+------------------------------------------------------------------+
#property strict
#property copyright "Copyright 2025, MetaQuotes Ltd."
#property link      "https://www.mql5.com"
#property version   "1.10"

#include "Application.mqh"

/// @brief Kaito EA 全局应用控制器实例。
CKaitoApplication g_kaitoApp;

/// @brief EA 初始化回调入口，委托应用层完成参数校验、句柄创建、定时器与面板初始化。
/// @return 返回 INIT_SUCCEEDED、INIT_PARAMETERS_INCORRECT 或 INIT_FAILED。
int OnInit()
{
   return(g_kaitoApp.Initialize());
}

/// @brief EA 报价到达回调入口，委托应用层驱动日内风控、时间信号及三腿交易执行。
void OnTick()
{
   g_kaitoApp.ProcessTick();
}

/// @brief EA 1 秒定时回调入口，委托应用层持续巡检日内回撤保护与面板状态。
void OnTimer()
{
   g_kaitoApp.ProcessTimer();
}

/// @brief EA 卸载清理回调入口，委托应用层释放定时器、ATR 句柄与画布面板资源。
/// @param reason 终端传入的卸载原因代码。
void OnDeinit(const int reason)
{
   g_kaitoApp.Shutdown(reason);
}
//+------------------------------------------------------------------+
