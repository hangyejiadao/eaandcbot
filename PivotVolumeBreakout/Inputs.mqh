// 参数层：保留外部参数名称、分组和默认值。
#ifndef PVB_INPUTS_MQH
#define PVB_INPUTS_MQH


//============================= 基础设置 =============================//
input group "=== 基础交易设置 ==="
input string           InpTradeSymbol        = "";            // 留空=当前图表品种
input ulong            InpMagicNumber        = 20261103;      // 魔术码
input double           InpFixedLot           = 0.05;          // 固定手数
input bool             InpAllowBuy           = true;          // 允许多单
input bool             InpAllowSell          = true;          // 允许空单
input ENUM_TIMEFRAMES  InpWorkTimeframe      = PERIOD_M15;    // 工作周期（用户指定 15 分钟）
input int              InpSlippagePoints     = 30;            // 滑点（点）
input double           InpMaxSpreadPrice     = 1.00;          // 黄金价差上限（美元）

//============================= 拐点与突破 ===========================//
input group "=== 拐点（分形摆动点）设置 ==="
input int              InpPivotStrength      = 3;             // 拐点左右各几根K线确认
input double           InpBreakoutBufferPrice = 0.50;         // 突破缓冲（美元）
input bool             InpRequireCandleDir   = true;          // 突破K线须同向（阳线/阴线）

//============================= 放量确认 =============================//
input group "=== 成交量放量设置 ==="
input bool             InpUseVolumeFilter    = true;          // 启用放量过滤
input int              InpVolumeAvgPeriod    = 20;            // 均量回看根数
input double           InpVolumeMultiplier   = 1.50;          // 放量倍数（突破K线量>=均量×倍数）

//============================= 止损止盈 =============================//
input group "=== 止损止盈设置 ==="
input int              InpATRPeriod          = 14;            // ATR周期
input double           InpStopATRMultiplier  = 1.50;          // 止损距离=ATR×倍数
input double           InpTakeATRMultiplier  = 3.00;          // 止盈距离=ATR×倍数
input double           InpMinStopPrice       = 5.0;           // 止损护栏下限（美元）
input double           InpMaxStopPrice       = 30.0;          // 止损护栏上限（美元）
input int              InpCooldownBars       = 4;             // 两次入场最小间隔K线数


#endif
