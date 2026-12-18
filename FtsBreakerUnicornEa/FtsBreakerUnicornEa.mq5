//+------------------------------------------------------------------+
//|                                          FtsBreakerUnicornEa.mq5 |
//|   对应 fts-breaker-unicorn.pine 的智能交易系统 EA                |
//|   完整复刻：流动性扫损前序确认 / Breaker Block / Unicorn 金色重叠|
//|   延迟 1 根 K 线缺口升级识别 / 50% 中线与失效退出机制            |
//+------------------------------------------------------------------+
#property strict
#property version   "1.00"
#property description "对应 FTS Breaker & Unicorn (fts-breaker-unicorn.pine) 的自动化 ICT 交易 EA"
#property description "支持 Breaker 与 Unicorn 独角兽区域自动识别、回踩/突破入场、结构边缘止损与失效平仓"

#include "Application.mqh"

/// @brief EA 全局应用控制器实例。
CFtsBreakerUnicornApplication g_app;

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

/// @brief 报价到达事件入口：维护持仓止损并按工作周期新闭盘 K 线推进 Breaker/Unicorn 状态。
void OnTick()
{
   g_app.ProcessTick();
}
//+------------------------------------------------------------------+
