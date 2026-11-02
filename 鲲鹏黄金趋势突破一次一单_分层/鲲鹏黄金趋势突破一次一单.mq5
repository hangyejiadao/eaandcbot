//+------------------------------------------------------------------+
//|          鲲鹏黄金趋势突破一次一单（分层版）.mq5                  |
//|          主文件只声明 EA 生命周期入口                            |
//+------------------------------------------------------------------+
#property strict
#property version   "1.00"
#property description "QQ群666367818"

#include "Include/鲲鹏黄金趋势突破一次一单.mqh"

/// @brief 响应 EA 初始化事件，创建指标句柄并校验输入参数。
/// @return INIT_SUCCEEDED 表示初始化成功；失败时返回对应的 INIT_* 错误码。
int OnInit()
{
   return(InitializeExpert());
}

/// @brief 响应 EA 卸载事件，释放指标句柄并清除图表状态面板。
/// @param reason 终端传入的卸载原因。
void OnDeinit(const int reason)
{
   DeinitializeExpert(reason);
}

/// @brief 响应新报价事件，执行风控、持仓保护和新 K 线突破检测。
void OnTick()
{
   ProcessTick();
}
//+------------------------------------------------------------------+
