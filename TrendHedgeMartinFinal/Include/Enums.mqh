//+------------------------------------------------------------------+
//|                                                         Enums.mqh |
//|    趋势对冲马丁最终版：共享枚举、订单注释常量与输入参数结构           |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __FINAL_ENUMS_MQH__
#define __FINAL_ENUMS_MQH__

/// @brief EA 状态机状态。
enum EA_State {
   STATE_IDLE = 0,           ///< 无持仓，等待入场
   STATE_MARTIN_LONG = 1,    ///< 单向多头马丁持仓
   STATE_MARTIN_SHORT = -1,  ///< 单向空头马丁持仓
   STATE_HEDGED_NORMAL = 2,  ///< 普通浮亏对冲锁仓（非反转场景）
   STATE_HEDGED_REVERSAL = 3,///< 反转对冲减仓模式
   STATE_COOLDOWN = 4        ///< 风控止损后休眠
};

/// @brief ADX 市场状态分段。
enum ENUM_ADX_REGIME {
   REGIME_RANGING = 0,   ///< ADX < 25 震荡市场
   REGIME_MODERATE = 1,  ///< 25 <= ADX < 35 中等趋势
   REGIME_STRONG = 2     ///< ADX >= 35 强趋势
};

/// @brief 反转减仓步长模式。
enum ENUM_REDUCE_STEP_MODE {
   REDUCE_STEP_POINTS = 0, ///< 固定点数步长
   REDUCE_STEP_ATR = 1     ///< ATR 倍数步长
};

/// @brief 距离类参数模式（加仓间距等）。
/// @note POINTS 模式按品种 point 计算：3 位小数品种（如 XAUUSDm）1 point = 0.001 报价单位；
///       ATR 模式按趋势周期最近已收盘 ATR × 倍率计算，ATR 数据不足时本次动作跳过。
enum ENUM_DISTANCE_MODE {
   DISTANCE_MODE_POINTS = 0, ///< 固定点数距离
   DISTANCE_MODE_ATR = 1     ///< ATR 倍数距离
};

/// @brief 交易方向。
enum ENUM_SIDE {
   SIDE_NONE = 0,   ///< 中性
   SIDE_LONG = 1,   ///< 多头
   SIDE_SHORT = -1  ///< 空头
};

/// @brief 反转信号类型。
enum ENUM_REVERSAL_SIGNAL {
   REVERSAL_NONE = 0,       ///< 无反转信号
   REVERSAL_TO_SHORT = -1,  ///< 多头趋势转向空头
   REVERSAL_TO_LONG = 1     ///< 空头趋势转向多头
};

#define COMMENT_INIT_LONG       "INIT_LONG"        ///< 顺势首多单注释
#define COMMENT_INIT_SHORT      "INIT_SHORT"       ///< 顺势首空单注释
#define COMMENT_MARTIN_LONG     "MARTIN_LONG"      ///< 多头马丁加仓单注释
#define COMMENT_MARTIN_SHORT    "MARTIN_SHORT"     ///< 空头马丁加仓单注释
#define COMMENT_HEDGE_NORMAL    "HEDGE_NORMAL"     ///< 普通浮亏对冲单注释
#define COMMENT_HEDGE_REVERSAL  "HEDGE_REVERSAL"   ///< 反转拆解对冲单注释

/// @brief 输入参数集合：由主 EA 的 input 变量汇总后传入状态机。
struct SInputs {
   long                    magic;                ///< 统一魔术码
   int                     adxPeriod;            ///< ADX 周期
   double                  firstOrderTpAtrMult;  ///< 首单止盈 ATR 倍率（无量纲；趋势周期已收盘 ATR，周期复用 reduceAtrPeriod；0 = 不设止盈）
   double                  lotInitial;           ///< 初始手数
   double                  martinMultiplier;     ///< 马丁倍率（必须 < 2）
   int                     martinDistancePips;   ///< 马丁加仓间距（point 数，仅 DISTANCE_MODE_POINTS 模式生效）
   ENUM_DISTANCE_MODE      martinDistanceMode;   ///< 马丁加仓间距模式
   double                  martinDistanceAtrMult; ///< ATR 模式下加仓间距 = 趋势周期已收盘 ATR × 该倍率（无量纲）
   int                     maxMartinLayer;       ///< 最大马丁层数
   double                  basketTakeProfit;     ///< 篮子整体止盈金额（账户货币；旧方向首单+全部马丁单浮盈合计；0 = 禁用）
   int                     basketBreakEvenLayers; ///< 保本退出触发层数（篮子层数达到该值且浮盈不低于保本线即整篮平仓；0 = 禁用）
   double                  basketBreakEvenProfit; ///< 保本退出浮盈下限（账户货币）
   int                     basketMaxHoldHours;   ///< 篮子最长持有小时数（按篮子最老一单开仓时间计；0 = 禁用）
   double                  hedgeTriggerLoss;     ///< 普通对冲触发浮亏（账户货币）
   double                  hedgeReduceRatio;     ///< 反转对冲手数比例（0.4~0.6）
   int                     reversalConfirmBars;  ///< 反转确认 K 线数（H1）
   int                     stateSwitchCoolBars;  ///< 状态切换冷却 K 线数（H1）
   double                  maxGlobalLoss;        ///< 账户总浮亏上限（账户货币）
   double                  hedgeNormalLot;        ///< 普通对冲固定手数
   bool                    allowMartinInNormalHedge; ///< 普通对冲期间是否允许旧方向马丁
   ENUM_REDUCE_STEP_MODE   reduceStepMode;       ///< 反转减仓步长模式
   int                     reduceStepPoints;     ///< 固定点数步长（点）
   int                     reduceAtrPeriod;      ///< ATR 周期
   double                  reduceAtrMultiplier;  ///< ATR 倍率
   int                     cooldownBars;         ///< 风控冷却 K 线数（H1）
   int                     slippage;             ///< 最大滑点（点）
};

#endif
//+------------------------------------------------------------------+
