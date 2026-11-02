#ifndef QP_GOLD_BREAKOUT_INPUTS_MQH
#define QP_GOLD_BREAKOUT_INPUTS_MQH

//+------------------------------------------------------------------+
//|                         参数配置                                 |
//+------------------------------------------------------------------+
//============================= 交易参数 =============================//
input group "=== 基础交易设置 ==="
/// @brief 交易品种；留空时使用当前图表品种。
input string           InpTradeSymbol              = "";          // 留空=当前图表品种
/// @brief 本策略订单的唯一魔术号。
input ulong            InpMagicNumber              = 7182026;
/// @brief 每笔交易的固定手数，单位为手。
input double           InpFixedLot                 = 0.05;        // 固定手数
/// @brief 是否允许建立多单。
input bool             InpAllowBuy                 = true;
/// @brief 是否允许建立空单。
input bool             InpAllowSell                = true;
/// @brief 突破信号使用的入场周期。
input ENUM_TIMEFRAMES  InpEntryTimeframe           = PERIOD_M15;
/// @brief 每个服务器自然日允许的最大开仓次数。
input int              InpMaxTradesPerDay          = 3;
/// @brief 两次开仓之间至少间隔的入场周期 K 线数量。
input int              InpMinBarsBetweenTrades     = 8;
/// @brief 下单允许的最大滑点，单位为点数。
input int              InpSlippagePoints           = 30;
/// @brief 允许开仓的最大点差，单位为报价货币价格。
input double           InpMaxSpreadPrice           = 1.00;        // 黄金价差上限，例如1.00美元

//============================= 突破逻辑 =============================//
input group "=== 阻力/支撑突破设置 ==="
/// @brief 构建阻力位和支撑位所用的历史已收盘 K 线数量。
input int              InpBreakoutLookback         = 20;          // 前N根K线高低点
/// @brief 突破阻力位或支撑位所需的价格缓冲，单位为报价货币价格。
input double           InpBreakoutBufferPrice      = 0.30;        // 突破缓冲，黄金价格差
/// @brief 是否要求多单为阳线、空单为阴线。
input bool             InpRequireCandleDirection   = true;        // 多头阳线，空头阴线
/// @brief 是否启用信号 K 线实体大小过滤。
input bool             InpUseBodyFilter            = true;
/// @brief 信号 K 线实体相对 ATR 的最小比例。
input double           InpMinBodyATRRatio          = 0.25;        // 实体至少为ATR的比例

//============================= 趋势过滤 =============================//
input group "=== 高周期趋势过滤 ==="
/// @brief 是否启用高周期 EMA 趋势过滤。
input bool             InpUseTrendFilter           = true;
/// @brief 计算趋势 EMA 的周期。
input ENUM_TIMEFRAMES  InpTrendTimeframe           = PERIOD_H1;
/// @brief 趋势 EMA 的周期根数。
input int              InpTrendEMAPeriod           = 50;
/// @brief 是否要求 EMA 当前值相对前一值具有方向斜率。
input bool             InpRequireEMASlope          = true;

//============================= 止损止盈 =============================//
input group "=== 止损止盈设置 ==="
/// @brief ATR 指标周期，单位为 K 线根数。
input int              InpATRPeriod                = 14;
/// @brief 止损距离的 ATR 倍数，单位为倍数。
input double           InpStopATRMultiplier        = 1.50;
/// @brief 止损距离下限，单位为报价货币价格。
input double           InpMinStopPrice             = 10.0;        // 最小止损约10美元
/// @brief 止损距离上限，单位为报价货币价格。
input double           InpMaxStopPrice             = 15.0;        // 最大止损约15美元
/// @brief 止盈距离相对止损距离的风险回报倍数。
input double           InpRiskReward               = 3.00;
/// @brief 止盈距离下限，单位为报价货币价格。
input double           InpMinTakeProfitPrice       = 30.0;        // 最小止盈约30美元
/// @brief 止盈距离上限，单位为报价货币价格。
input double           InpMaxTakeProfitPrice       = 50.0;        // 最大止盈约50美元

//============================= 利润保护 =============================//
input group "=== 保本与追踪止盈 ==="
/// @brief 是否启用保本止损。
input bool             InpUseBreakEven             = true;
/// @brief 启动保本所需的最小盈利距离，单位为报价货币价格。
input double           InpBreakEvenTriggerPrice    = 10.0;        // 盈利10美元启动保本
/// @brief 保本后锁定的盈利距离，单位为报价货币价格。
input double           InpBreakEvenLockPrice       = 1.0;         // 锁定1美元利润
/// @brief 是否启用追踪止损。
input bool             InpUseTrailingStop          = true;
/// @brief 启动追踪止损所需的最小盈利距离，单位为报价货币价格。
input double           InpTrailingStartPrice       = 18.0;        // 盈利18美元启动追踪
/// @brief 追踪止损与当前市价的距离，单位为报价货币价格。
input double           InpTrailingDistancePrice    = 8.0;         // 距当前价格8美元
/// @brief 每次修改追踪止损所需的最小改善距离，单位为报价货币价格。
input double           InpTrailingStepPrice        = 1.0;         // 至少改善1美元才修改

//============================= 单日风控 =============================//
input group "=== 单日风险控制 ==="
/// @brief 单日权益回撤上限，单位为账户基准余额的百分比。
input double           InpDailyLossLimitPercent    = 20.0;        // 单日最大回撤20%
/// @brief 达到单日亏损上限后是否平掉本策略持仓。
input bool             InpCloseAtDailyLossLimit    = true;        // 达到后平掉本EA持仓
/// @brief 单日盈利上限百分比；0 表示不启用盈利限制。
input double           InpDailyProfitLimitPercent  = 0.0;         // 0=不限制

//============================= 交易时段 =============================//
input group "=== 交易时段（服务器时间）==="
/// @brief 是否启用服务器时间交易时段限制。
input bool             InpUseTradingSession        = false;
/// @brief 允许开仓的起始小时，使用服务器时间 0~23。
input int              InpSessionStartHour         = 7;
/// @brief 允许开仓的结束小时，使用服务器时间 0~23，不包含该整点。
input int              InpSessionEndHour           = 23;

//============================= 显示设置 =============================//
input group "=== 图表显示 ==="
/// @brief 是否在图表左上角显示运行状态面板。
input bool             InpShowStatusPanel          = true;
//+------------------------------------------------------------------+
#endif
