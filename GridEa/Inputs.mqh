//+------------------------------------------------------------------+
//|                                                       Inputs.mqh |
//|  网格 EA 参数层：集中声明策略枚举与外部输入参数（保留原名与默认值） |
//+------------------------------------------------------------------+
#ifndef GRIDEA_INPUTS_MQH
#define GRIDEA_INPUTS_MQH

/// @brief 铺网方向模式，控制允许开仓的网格方向。
enum GridMode
{
   MODE_BOTH  = 0,  // 双向铺网（允许同时运行多头与空头篮子）
   MODE_LONG  = 1,  // 只做多（仅开启多头篮子）
   MODE_SHORT = 2   // 只做空（仅开启空头篮子）
};

/// @brief 篮子止盈触发口径，支持按浮盈金额或按现价偏离均价点数。
enum BasketTpMode
{
   TP_BY_MONEY  = 0, // 按单侧篮子总浮盈金额止盈（单位：账户货币）
   TP_BY_POINTS = 1  // 按现价离开单侧均价的点数距离止盈（单位：点）
};

//============================= 基础设置 =============================//
input group "=== 基础 ==="
input long        InpMagic            = 20261120;   // 魔术号，用于与其它 EA 持仓隔离
input GridMode    InpMode             = MODE_BOTH;  // 铺网方向模式（双向/只多/只空）
input string      InpOrderComment     = "GridEa";   // 下单注释文本

//============================= 网格间距 =============================//
input group "=== 网格间距 ==="
input bool        InpUseAtrStep       = true;       // 是否启用 ATR 动态间距（false 时使用固定点数）
input double      InpAtrCoef          = 0.5;        // ATR 间距系数（动态间距 = H1 ATR × 系数，无量纲）
input int         InpAtrPeriod        = 14;         // H1 ATR 计算周期（单位：根 K 线）
input int         InpFixedStepPoints  = 500;        // 固定网格间距（单位：点，InpUseAtrStep=false 时生效）
input int         InpMinStepPoints    = 250;        // 网格最小保底间距（单位：点）

//============================= 层数与手数 ===========================//
input group "=== 层数与手数 ==="
input int         InpMaxLayers        = 15;         // 单侧最大允许层数（单位：层）
input double      InpLotPerLayer      = 0.01;       // 首层基础手数（单位：手）
input double      InpLotMultiplier    = 1.0;        // 逐层手数倍数（1.0=固定手数；硬上限 1.3，无量纲）
input double      InpMaxTotalLots     = 0.30;       // 双侧合计总手数上限（单位：手）

//=========================== 篮子止盈止损 ===========================//
input group "=== 篮子止盈止损 ==="
input BasketTpMode InpBasketTpMode    = TP_BY_MONEY; // 篮子止盈口径（按金额或按均价点数）
input double      InpBasketTpMoney    = 30.0;       // 篮子止盈金额阈值（单位：账户货币）
input int         InpBasketTpPoints   = 300;        // 篮子止盈距离阈值（单位：点，均价口径时生效）
input double      InpBasketStopMoney  = 800.0;      // 单篮最大浮亏阈值（单位：账户货币，触发整篮止损）
input int         InpStopCooldownHours = 4;         // 单篮止损后该侧停机冷却时长（单位：小时）

//============================= 全局风控 =============================//
input group "=== 全局风控 ==="
input double      InpEquityStopPercent = 15.0;      // 账户权益峰值回撤硬止损比例（单位：%，触发全平停机）

//============================= 过滤条件 =============================//
input group "=== 过滤 ==="
input bool        InpUseTrendFilter   = true;       // 是否启用趋势过滤（强趋势时停止逆势侧开新层）
input double      InpAdxThreshold     = 30.0;       // H1 ADX 强趋势判定阈值（无量纲）
input int         InpMaPeriod         = 200;        // H1 趋势均线 SMA 周期（单位：根 K 线）
input double      InpDeviationAtr     = 1.5;        // 现价偏离均线的 ATR 倍数阈值（超过即判强趋势，无量纲）
input bool        InpAvoidRollover    = true;       // 是否避开换日时段开新层（04:55-05:05 服务器时间）
input bool        InpFridayLateStop   = true;       // 是否在周五 23:00 后停止开新层（服务器时间）

#endif
