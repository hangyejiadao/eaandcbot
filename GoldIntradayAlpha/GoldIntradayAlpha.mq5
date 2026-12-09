//+------------------------------------------------------------------+
//|                                          GoldIntradayAlpha.mq5   |
//|  黄金日内多因子 EA（基于 XAUUSDm 2 年 M15/H1 样本内外验证）       |
//|                                                                  |
//|  运行时间周期说明：                                              |
//|  - 策略工作周期默认并推荐 PERIOD_M15（由 InpWorkTimeframe 独立控制，|
//|    与 EA 所挂载的图表周期解耦；挂在 H1/M5 图表仍按 M15 新柱运行）。   |
//|  - 主策略（亚盘 00-07 UTC 箱体统计、07-16 UTC 突破、MinAsiaBars=16 |
//|    与 160 根历史回溯）及动量/CLV 过滤均严格基于 M15 已收盘 K 线。   |
//|  - 固定时段漂移（TOD_Drift）研究验证基于 H1 整点（06/11/15/23 UTC），|
//|    实盘中由 M15 整点前 5 分钟窗口开仓并持仓约 55 分钟近似复现。     |
//|                                                                  |
//|  核心因子与风控设计：                                             |
//|  1. 主策略：亚盘箱体突破（00-07 UTC 高低区间，07-16 UTC 顺势突破）  |
//|     固定风控：SL = 0.6 * AsiaRange，TP = 1.0 * AsiaRange，16 UTC 平|
//|  2. 可选增强：亚盘动量方向对齐、M15 CLV 微观防追高过滤            |
//|  3. 可选辅助：固定时段微结构漂移（15 UTC 空，06/11/23 UTC 多）      |
//+------------------------------------------------------------------+
#property strict
#property version   "1.00"
#property description "黄金日内多因子 EA：亚盘箱体突破 + 可选动量/CLV过滤 + 可选固定时段微结构"
#property description "运行周期：默认基于 M15（InpWorkTimeframe 独立控制，与挂载图表周期解耦）；TOD模块对应 H1 整点效应"
#property description "基于本地 Exness XAUUSDm 2 年 M15/H1 样本内外与 2 倍点差压测验证实现"

#include "Application.mqh"

/// @brief 黄金日内多因子 EA 全局应用控制器实例，统一管理配置、状态、行情、信号与执行各层对象。
CGiaApplication g_app;

/// @brief EA 初始化入口事件，由终端加载图表或更改参数时触发，委托应用控制器完成初始化。
/// @return 初始化成功返回 INIT_SUCCEEDED，失败返回 INIT_FAILED。
int OnInit()
{
   return(g_app.Initialize());
}

/// @brief EA 反初始化入口事件，由终端移除 EA、切换周期或关闭终端时触发，委托应用控制器清理状态。
/// @param reason 终端传入的卸载原因代码。
void OnDeinit(const int reason)
{
   g_app.Shutdown(reason);
}

/// @brief 报价到达入口事件，委托应用控制器按工作周期新 K 线与日内时间窗口推进策略。
void OnTick()
{
   g_app.ProcessTick();
}
//+------------------------------------------------------------------+
