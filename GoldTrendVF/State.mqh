//+------------------------------------------------------------------+
//|                                                       State.mqh  |
//|  黄金中长线因子 EA —— 状态层（集中声明句柄与运行期状态）           |
//+------------------------------------------------------------------+
#ifndef GTV_STATE_MQH
#define GTV_STATE_MQH

#include <Trade\Trade.mqh>
#include "Inputs.mqh"

/// @brief 交易执行器实例，由应用层初始化配置，仅由执行层调用下单与平仓。
CTrade   trade;

/// @brief 工作周期快速均线指标句柄，由应用层在 OnInit 创建并在 OnDeinit 释放。
int      g_maFast  = INVALID_HANDLE;

/// @brief 工作周期慢速均线指标句柄，由应用层在 OnInit 创建并在 OnDeinit 释放。
int      g_maSlow  = INVALID_HANDLE;

/// @brief 工作周期 ATR 指标句柄，由应用层在 OnInit 创建并在 OnDeinit 释放。
int      g_atr     = INVALID_HANDLE;

/// @brief 美元指数均线指标句柄，仅在启用 DXY 过滤时创建并在 OnDeinit 释放。
int      g_dxyMa   = INVALID_HANDLE;

/// @brief 标记 DXY 宏观过滤句柄是否有效可用。
bool     g_useDxy  = false;

/// @brief 最近一次已处理的工作周期 K 线开盘时间戳（秒），用于新柱检测防重复执行。
datetime g_lastBar = 0;

#endif
