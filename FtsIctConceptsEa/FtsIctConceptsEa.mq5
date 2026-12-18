//+------------------------------------------------------------------+
//|                                             FtsIctConceptsEa.mq5 |
//|   对应 fts-ict-concepts.pine 的智能交易系统 EA                   |
//|   完整复刻：Killzones / 流动性(PDH,PDL,PWH,PWL) / 纽约关键开盘  |
//|   FVG与IFVG / 市场结构(BOS,CHoCH) / 溢价折价区 / Daily Bias 面板 |
//+------------------------------------------------------------------+
#property strict
#property version   "1.00"
#property description "对应 FTS ICT Concepts (fts-ict-concepts.pine) 的自动化 ICT 交易 EA"
#property description "内置 Killzones、流动性扫损、BOS/CHoCH、FVG/IFVG、Premium/Discount 与 Daily Bias"

#include "Application.mqh"

/// @brief EA 全局应用控制器实例。
CFtsIctConceptsApplication g_app;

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

/// @brief 报价到达事件入口：维护保本/移动止损并在工作周期新柱收盘时推进策略。
void OnTick()
{
   g_app.ProcessTick();
}
//+------------------------------------------------------------------+
