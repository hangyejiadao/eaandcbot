#ifndef QP_GOLD_BREAKOUT_GLOBALS_MQH
#define QP_GOLD_BREAKOUT_GLOBALS_MQH

#include "../Config/Inputs.mqh"

//+------------------------------------------------------------------+
//|                         全局状态                                 |
//+------------------------------------------------------------------+
#include <Trade/Trade.mqh>

/// @brief 本 EA 共用的交易执行对象，负责下单、平仓和修改持仓。
CTrade trade;

/// @brief 当前实际交易的品种名称。
string   g_symbol                  = "";
/// @brief 入场周期 ATR 指标句柄；INVALID_HANDLE 表示尚未创建或已释放。
int      g_atr_handle              = INVALID_HANDLE;
/// @brief 趋势周期 EMA 指标句柄；INVALID_HANDLE 表示尚未创建或已释放。
int      g_trend_ema_handle        = INVALID_HANDLE;
/// @brief 最近一次处理过的入场周期 K 线开盘时间，避免同一根 K 线重复执行。
datetime g_last_entry_bar_time     = 0;
/// @brief 最近一次成功开仓的服务器时间。
datetime g_last_trade_time         = 0;
/// @brief 当前风控统计自然日的零点服务器时间。
datetime g_day_start_time          = 0;
/// @brief 当前自然日开始时的账户余额基准，单位为账户货币。
double   g_day_start_balance       = 0.0;
/// @brief 当前自然日是否已经触发盈利或亏损限制。
bool     g_daily_limit_triggered   = false;
//+------------------------------------------------------------------+
#endif
