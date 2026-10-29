//+------------------------------------------------------------------+
//|                                         TrendHedgeMartinFinal.mq5 |
//|             趋势对冲马丁最终版：ADX + 状态机 + 反转对冲减仓   |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"
#property version   "1.13"
#property description "趋势对冲马丁最终版（ADX + 状态机）"
#property description "反转预警后不硬扛不一次全平，用反向对冲单逐步拆解旧马丁"
#property description "无持仓时按 H1 ADX +DI/-DI 方向开首单，首单带 ATR 倍数止盈"

#include <Trade/Trade.mqh>
#include "Include/StateMachine.mqh"

// ═══════════════════════════════════════════════════════════════════
// 输入参数
// ═══════════════════════════════════════════════════════════════════

sinput group "---------- 基础 ----------"
input long            InpMagic             = 20260201;  ///< 统一魔术码（所有订单共用）
input string          InpSymbol            = "";        ///< 交易品种（空 = 当前图表品种）
input ENUM_TIMEFRAMES InpTimeframeTrend    = PERIOD_H1; ///< 趋势判定周期（ADX/状态机）
input ENUM_TIMEFRAMES InpTimeframeEntry    = PERIOD_M15;///< 进场执行周期（新 bar 防重复）

sinput group "---------- ADX ----------"
input int             InpADXPeriod         = 14;        ///< ADX 周期

sinput group "---------- 首单止盈 ----------"
input double          InpFirstOrderTpAtrMult = 1.0;     ///< 首单止盈 ATR 倍率（无量纲；趋势周期已收盘 ATR，周期复用 InpReduceAtrPeriod；0 = 不设止盈）

sinput group "---------- 马丁 ----------"
input double          InpLotInitial        = 0.01;       ///< 初始手数
input double          InpMartinMultiplier  = 1.4;       ///< 马丁倍率（必须 < 2）
input int             InpMartinDistancePips= 2500;      ///< 马丁加仓间距（point 数，仅 POINTS 模式生效；3 位小数黄金品种 2500 点 = $2.50）
input ENUM_DISTANCE_MODE InpMartinDistanceMode = DISTANCE_MODE_POINTS; ///< 马丁加仓间距模式（固定点数 / ATR 倍数）
input double          InpMartinDistanceAtrMult = 0.5;   ///< ATR 模式下加仓间距 = 趋势周期已收盘 ATR × 该倍率
input int             InpMaxMartinLayer    = 8;         ///< 最大马丁层数

sinput group "---------- 马丁篮子退出 ----------"
input double          InpBasketTakeProfit    = 20.0;    ///< 篮子整体止盈金额（账户货币；旧方向首单+全部马丁单浮盈合计达到即整篮平仓；0 = 禁用）
input int             InpBasketBreakEvenLayers = 5;     ///< 保本退出触发层数（篮子层数达到该值且浮盈不低于保本线即整篮平仓；0 = 禁用）
input double          InpBasketBreakEvenProfit = 0.0;   ///< 保本退出浮盈下限（账户货币；默认 0 = 篮子回到不亏即平仓离场）
input int             InpBasketMaxHoldHours  = 0;       ///< 篮子最长持有小时数（按篮子最老一单开仓时间计，超时整篮平仓；0 = 禁用）

sinput group "---------- 普通对冲 ----------"
input double          InpHedgeTriggerLoss  = 50.0;      ///< 普通对冲触发浮亏（账户货币）
input double          InpHedgeNormalLot    = 0.01;       ///< 普通对冲固定手数
input bool            InpAllowMartinInNormalHedge = false; ///< 普通对冲期间是否允许旧方向马丁

sinput group "---------- 反转对冲减仓 ----------"
input double          InpHedgeReduceRatio  = 0.5;       ///< 反转对冲手数比例（旧总手数 × 比例）
input int             InpReversalConfirmBars = 3;       ///< 反转确认 K 线数（H1）
input int             InpStateSwitchCoolBars = 3;       ///< 状态切换冷却 K 线数（H1）
input ENUM_REDUCE_STEP_MODE InpReduceStepMode = REDUCE_STEP_POINTS; ///< 减仓步长模式
input int             InpReduceStepPoints  = 1500;      ///< 固定减仓步长（point 数；3 位小数黄金品种 1500 点 = $1.50）
input int             InpReduceAtrPeriod   = 14;        ///< ATR 周期
input double          InpReduceAtrMultiplier = 1.0;     ///< ATR 倍率

sinput group "---------- 风控 ----------"
input double          InpMaxGlobalLoss     = 200.0;     ///< 账户总浮亏上限（账户货币）
input int             InpCooldownBars      = 6;         ///< 风控冷却 K 线数（H1）

sinput group "---------- 执行 ----------"
input int             InpSlippage          = 500;       ///< 最大滑点（point 数；3 位小数黄金品种 500 点 = $0.50）

// ═══════════════════════════════════════════════════════════════════
// 全局变量
// ═══════════════════════════════════════════════════════════════════

CStateMachine      g_ea;              ///< 状态机
string             g_symbol;          ///< 实际交易品种

//+------------------------------------------------------------------+
//| 参数校验                                                           |
//+------------------------------------------------------------------+
/// @brief 校验输入参数基础范围，并在非法时输出日志。
/// @return 参数合法返回 true。
bool ValidateInputs()
  {
   if(InpADXPeriod <= 0)
     {
      Print("ADX 参数非法。");
      return false;
     }
   if(!MathIsValidNumber(InpFirstOrderTpAtrMult) || InpFirstOrderTpAtrMult < 0.0)
     {
      Print("首单止盈参数非法：ATR 倍率必须为有限非负数。");
      return false;
     }
   if(InpLotInitial <= 0.0 || InpMartinMultiplier <= 0.0 || InpMartinMultiplier >= 2.0 || InpMaxMartinLayer <= 0)
     {
      Print("马丁参数非法：初始手数必须大于0、倍率必须大于0且小于2、最大层数必须大于0。");
      return false;
     }
   if(InpMartinDistanceMode == DISTANCE_MODE_POINTS && InpMartinDistancePips <= 0)
     {
      Print("马丁参数非法：POINTS 模式下加仓间距必须大于0。");
      return false;
     }
   if(InpMartinDistanceMode == DISTANCE_MODE_ATR && InpMartinDistanceAtrMult <= 0.0)
     {
      Print("马丁参数非法：ATR 模式下加仓间距倍率必须大于0。");
      return false;
     }
   if(InpBasketTakeProfit < 0.0 || InpBasketBreakEvenLayers < 0 || InpBasketBreakEvenProfit < 0.0 || InpBasketMaxHoldHours < 0)
     {
      Print("马丁篮子退出参数非法：止盈金额、保本层数、保本浮盈下限、最长持有小时数均不得为负。");
      return false;
     }
   if(InpHedgeReduceRatio < 0.0 || InpHedgeReduceRatio > 1.0)
     {
      Print("反转对冲手数比例必须在 0..1 之间。");
      return false;
     }
   if(InpReversalConfirmBars <= 0 || InpStateSwitchCoolBars < 0 || InpCooldownBars < 0)
     {
      Print("反转确认/冷却 K 线参数非法。");
      return false;
     }
   if(InpMaxGlobalLoss < 0.0 || InpHedgeTriggerLoss < 0.0 || InpHedgeNormalLot <= 0.0)
     {
      Print("风控/对冲参数非法。");
      return false;
     }
   if((InpReduceStepMode == REDUCE_STEP_POINTS && InpReduceStepPoints <= 0) || InpReduceAtrPeriod <= 0 || InpReduceAtrMultiplier <= 0.0)
     {
      Print("减仓步长参数非法。");
      return false;
     }
   if(InpSlippage < 0)
     {
      Print("执行参数非法。");
      return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| EA 初始化                                                          |
//+------------------------------------------------------------------+
/// @brief 初始化：校验参数、选择品种、汇总参数并初始化状态机。
/// @return INIT_SUCCEEDED；参数错误或句柄创建失败返回对应错误码。
int OnInit()
  {
   if(!ValidateInputs())
      return INIT_PARAMETERS_INCORRECT;

   g_symbol = (InpSymbol == "") ? _Symbol : InpSymbol;
   ResetLastError();
   if(!SymbolSelect(g_symbol, true))
     {
      int errorCode = GetLastError();
      PrintFormat("无法选择交易品种：%s，错误码=%d", g_symbol, errorCode);
      return INIT_FAILED;
     }

   SInputs inputs;
   inputs.magic                    = InpMagic;
   inputs.adxPeriod                = InpADXPeriod;
   inputs.firstOrderTpAtrMult      = InpFirstOrderTpAtrMult;
   inputs.lotInitial               = InpLotInitial;
   inputs.martinMultiplier         = InpMartinMultiplier;
   inputs.martinDistancePips       = InpMartinDistancePips;
   inputs.martinDistanceMode       = InpMartinDistanceMode;
   inputs.martinDistanceAtrMult    = InpMartinDistanceAtrMult;
   inputs.maxMartinLayer           = InpMaxMartinLayer;
   inputs.basketTakeProfit         = InpBasketTakeProfit;
   inputs.basketBreakEvenLayers    = InpBasketBreakEvenLayers;
   inputs.basketBreakEvenProfit    = InpBasketBreakEvenProfit;
   inputs.basketMaxHoldHours       = InpBasketMaxHoldHours;
   inputs.hedgeTriggerLoss         = InpHedgeTriggerLoss;
   inputs.hedgeReduceRatio         = InpHedgeReduceRatio;
   inputs.reversalConfirmBars      = InpReversalConfirmBars;
   inputs.stateSwitchCoolBars      = InpStateSwitchCoolBars;
   inputs.maxGlobalLoss            = InpMaxGlobalLoss;
   inputs.hedgeNormalLot           = InpHedgeNormalLot;
   inputs.allowMartinInNormalHedge = InpAllowMartinInNormalHedge;
   inputs.reduceStepMode           = InpReduceStepMode;
   inputs.reduceStepPoints         = InpReduceStepPoints;
   inputs.reduceAtrPeriod          = InpReduceAtrPeriod;
   inputs.reduceAtrMultiplier      = InpReduceAtrMultiplier;
   inputs.cooldownBars             = InpCooldownBars;
   inputs.slippage                 = InpSlippage;

   if(!g_ea.InitializeStateMachine(g_symbol, InpTimeframeTrend, InpTimeframeEntry, inputs))
     {
      Print("状态机初始化失败（指标句柄创建失败）。");
      g_ea.ReleaseStateMachine();
      return INIT_FAILED;
     }

   if(AccountInfoInteger(ACCOUNT_MARGIN_MODE) != ACCOUNT_MARGIN_MODE_RETAIL_HEDGING)
      Print("警告：当前账户非零售对冲模式，反向持仓可能无法共存。");

   return INIT_SUCCEEDED;
  }

//+------------------------------------------------------------------+
//| EA 反初始化                                                         |
//+------------------------------------------------------------------+
/// @brief 反初始化：释放状态机内指标句柄。
/// @param reason 反初始化原因（UNINIT_REASON_*）。
void OnDeinit(const int reason)
  {
   g_ea.ReleaseStateMachine();
  }

//+------------------------------------------------------------------+
//| Tick 主循环                                                         |
//+------------------------------------------------------------------+
/// @brief 每 tick 驱动状态机执行入场、马丁、对冲减仓与风控。
void OnTick()
  {
   g_ea.ProcessStateMachineTick();
  }
