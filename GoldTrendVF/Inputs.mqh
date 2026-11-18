//+------------------------------------------------------------------+
//|                                                      Inputs.mqh  |
//|  黄金中长线因子 EA —— 参数层（保留原输入名称并扩展第二轮因子参数） |
//+------------------------------------------------------------------+
#ifndef GTV_INPUTS_MQH
#define GTV_INPUTS_MQH

input group "=== 周期与信号组合模式 ==="
/// @brief 策略工作周期，默认 PERIOD_H4（4小时线最高收益配置），也可设为 PERIOD_D1（日线）。
input ENUM_TIMEFRAMES InpWorkTimeframe     = PERIOD_H4;     // 工作周期 (默认 H4, 可选 D1)
/// @brief 方向信号模式：0=仅双均线，1=仅风险调整动量(IR_Mom)，2=IR_Mom与双均线双确认共振。
input int             InpSignalMode        = 1;             // 信号模式: 0=仅均线 1=仅IR动量 2=IR动量+均线共振

input group "=== 趋势与风险调整动量因子 (Round 2) ==="
/// @brief 快速均线周期，单位为 K 线根数，默认 50 根。
input int             InpFastMA            = 50;            // 快速均线周期 (根)
/// @brief 慢速均线周期，单位为 K 线根数，默认 200 根。
input int             InpSlowMA            = 200;           // 慢速均线周期 (根)
/// @brief 均线平滑方法，默认简单移动平均 MODE_SMA。
input ENUM_MA_METHOD  InpMAMethod          = MODE_SMA;      // 均线类型
/// @brief 风险调整动量 (IR_Mom) 回看窗口长度，单位为 K 线根数（H4 默认 168，D1 推荐 60 或 120）。
input int             InpIRPeriod          = 168;           // IR_Mom 动量周期 (根, H4:168 D1:60/120)
/// @brief 风险调整动量 (IR_Mom) 入场阈值，无量纲（默认 0.25，过滤横盘微弱噪音）。
input double          InpIRThreshold       = 0.25;          // IR_Mom 触发阈值 (默认 0.25)

input group "=== 波动率门控因子 (VolGate) ==="
/// @brief 是否启用 ATR/Close 绝对百分比上限过滤。
input bool            InpUseVolFilter      = true;          // 启用 ATR/Close 百分比过滤
/// @brief 允许持仓的 ATR(14)/Close 上限百分比，单位为 %（H4 默认 0.75，D1 推荐 2.0）。
input double          InpVolFilterMax      = 0.75;          // ATR/Close 上限 (%, H4:0.75 D1:2.0)
/// @brief ATR 指标计算周期，单位为 K 线根数，默认 14 根。
input int             InpATRPeriod         = 14;            // ATR 周期 (根)
/// @brief 是否启用 ATR/Close 滚动历史分位数门控（零绝对阈值参数，跨价格年代自适应）。
input bool            InpUseVolRankGate    = false;         // 启用 ATR% 滚动分位数门控
/// @brief 计算 ATR% 历史分位数的滚动窗口长度，单位为 K 线根数，默认 500 根。
input int             InpVolRankWindow     = 500;           // ATR% 分位数回看窗口 (根)
/// @brief 允许持仓的 ATR% 历史分位数上限，单位为 %（默认 85.0，剔除最极端 15% 恐慌高波期）。
input double          InpVolRankMax        = 85.0;          // ATR% 分位数上限 (%, 默认 85.0)

input group "=== 宏观因子 (美元指数可选过滤) ==="
/// @brief 是否启用美元指数 (DXY) 宏观趋势过滤。
input bool            InpUseDxyFilter      = false;         // 启用 DXY 过滤
/// @brief 美元指数品种名称，需存在于终端 Market Watch 中。
input string          InpDxySymbol         = "DXYm";        // 美元指数品种名称
/// @brief 美元指数均线周期，单位为 K 线根数，默认 200 根。
input int             InpDxyMAPeriod       = 200;           // DXY 均线周期 (根)

input group "=== 交易与风控参数 ==="
/// @brief 策略魔术号，用于识别本 EA 管理的仓位。
input long            InpMagic             = 20261117;      // 魔术号
/// @brief 按风险定仓时每笔交易承担的账户净值百分比，单位为 %。
input double          InpRiskPercent       = 1.0;           // 每笔风险 (% 净值)
/// @brief 用于折算仓位风险距离及保护性止损的 ATR 倍数。
input double          InpAtrStopMult       = 3.0;           // 止损距离 (ATR 倍数)
/// @brief 下单时是否挂载硬保护止损单。
input bool            InpUseProtectiveStop = false;         // 是否挂硬保护止损
/// @brief 允许开仓的最大实时点差，单位为 point（0 表示不限制）。
input int             InpMaxSpreadPoints   = 500;           // 最大点差 (point, 0=不限制)
/// @brief 策略允许的最小下单手数，单位为手。
input double          InpMinLot            = 0.01;          // 最小手数 (手)
/// @brief 策略允许的最大下单手数，单位为手。
input double          InpMaxLot            = 200.0;         // 最大手数 (手)
/// @brief 仓位计算模式：0=按净值风险百分比与 ATR 距离计算，1=固定手数。
input int             InpSizeMode          = 0;             // 仓位模式: 0=风险百分比 1=固定手数
/// @brief 当 InpSizeMode=1 时使用的固定下单手数，单位为手。
input double          InpFixedLot          = 0.10;          // 固定手数 (手)
/// @brief 最大允许成交滑点，单位为 point。
input int             InpSlippagePoints    = 20;            // 允许滑点 (point)
/// @brief 交易方向模式：0=仅做多（第二轮研究证实黄金空头腿为负Alpha，推荐 0），1=做多+做空。
input int             InpTradeDirection    = 0;             // 交易方向: 0=仅做多 1=做多+做空

input group "=== 日志 ==="
/// @brief 是否在终端日志输出详细的因子快照与平开仓原因。
input bool            InpVerbose           = true;          // 输出详细日志

#endif
