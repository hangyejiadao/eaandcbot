//+------------------------------------------------------------------+
//|                                           FtsSmtDivergenceEa.mq5 |
//|   对应 fts-smt.pine 的多品种 SMT 背离智能交易系统 EA             |
//|   完整复刻：结构破位来源高低点 / 严格同时间戳对齐对比品种       |
//|   主次扫损分类 (k=1/k=2) / 滞后追平失效追踪 / 双品种状态面板    |
//+------------------------------------------------------------------+
#property strict
#property version   "1.00"
#property description "对应 FTS SMT Divergence (fts-smt.pine) 的跨市场 SMT 背离交易 EA"
#property description "支持 NQ/ES, NAS100/US500, XAU/XAG, EUR/GBP 自动配对及手动指定对比品种"

#include "Application.mqh"

/// @brief EA 全局应用控制器实例。
CFtsSmtApplication g_app;

/// @brief EA 初始化入口。
int OnInit()
{
   return(g_app.Initialize());
}

/// @brief EA 卸载清理入口。
void OnDeinit(const int reason)
{
   g_app.Shutdown(reason);
}

/// @brief 报价到达事件入口：维护持仓止损并按工作周期新闭盘 K 线推进 SMT 背离状态机。
void OnTick()
{
   g_app.ProcessTick();
}
//+------------------------------------------------------------------+
