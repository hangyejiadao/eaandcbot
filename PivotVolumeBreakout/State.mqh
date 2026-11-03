// 状态层：集中声明策略运行状态，应用层负责生命周期。
#ifndef PVB_STATE_MQH
#define PVB_STATE_MQH

#include "Inputs.mqh"

#include <Trade/Trade.mqh>

/// @brief 本策略的交易执行对象，仅由执行层发送交易请求，应用层配置。
CTrade trade;

/// @brief 当前交易品种，初始化时由输入或图表确定。
string   g_symbol            = "";
/// @brief 工作周期的 ATR 指标句柄，由应用层创建并释放。
int      g_atr_handle        = INVALID_HANDLE;
datetime g_last_bar_time     = 0;      // 上一根已处理K线时间
double   g_swing_high        = 0.0;    // 最近确认的拐点高点价格
datetime g_swing_high_time   = 0;      // 拐点高点所在K线时间
double   g_swing_low         = 0.0;    // 最近确认的拐点低点价格
datetime g_swing_low_time    = 0;      // 拐点低点所在K线时间
datetime g_traded_high_time  = 0;      // 已交易过的拐点高点时间（同拐点只交易一次）
datetime g_traded_low_time   = 0;      // 已交易过的拐点低点时间
datetime g_last_entry_time   = 0;      // 上次入场K线时间（冷却用）


#endif
