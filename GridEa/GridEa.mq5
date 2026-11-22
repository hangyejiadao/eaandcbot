//+------------------------------------------------------------------+
//|                                                       GridEa.mq5 |
//|                                       网格 EA 第一版（无马丁）   |
//|  设计方案见同目录《GridEa-设计方案.md》                          |
//|  机制：锚点等距铺层 + 篮子止盈；风控：趋势过滤、单篮止损、       |
//|        层数/总手数上限、权益回撤硬止损。按用户要求：不做点差过滤。|
//+------------------------------------------------------------------+
#property copyright "hangyejiadao"
#property version   "1.00"
#property description "网格EA：ATR动态间距、篮子止盈、趋势过滤、权益硬止损；固定手数默认，无点差过滤"

#include "Application.mqh"

/// @brief 网格 EA 全局应用控制器实例，统一管理配置、状态、行情、信号与执行各层对象。
CGridApplication g_app; 

/// @brief 响应终端初始化事件，委托应用控制器完成参数校验、句柄创建与状态恢复。
/// @return 应用控制器初始化结果（INIT_SUCCEEDED、INIT_PARAMETERS_INCORRECT 或 INIT_FAILED）。
int OnInit()
{
   return g_app.Initialize();
}

/// @brief 响应终端反初始化事件，委托应用控制器成对释放指标句柄并清理图表注释。
/// @param reason 终端传入的卸载原因代码。
void OnDeinit(const int reason)
{
   g_app.Shutdown(reason);
}

/// @brief 响应图表新报价事件，委托应用控制器执行权益风控、篮子平仓及网格开层编排。
void OnTick()
{
   
   g_app.ProcessTick();
}
//+------------------------------------------------------------------+
