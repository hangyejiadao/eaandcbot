//+------------------------------------------------------------------+
//| Inputs.mqh                                                       |
//| 模块：EA 输入参数定义                                            |
//+------------------------------------------------------------------+
/// @file Inputs.mqh
/// @brief 定义策略枚举与全部外部输入参数（保留原始名称、类型与默认值）。
/// @note 点数类参数单位均为终端 point；时间保护字符串格式为 HH:MM；新闻过滤单位为分钟。
#ifndef SRP_CLEAN_INPUTS_MQH
#define SRP_CLEAN_INPUTS_MQH

/// @brief 自适应模式枚举（当前版本仅保留占位值 0）。
enum SrpAdaptiveMode
{
   SrpAdaptiveZero = 0 // 自适应模式
};

/// @brief 允许交易方向枚举。
enum SrpTradeDirection
{
   SrpBuyAndSell = 0, // 双向交易
   SrpOnlyBuy    = 1, // 仅做多
   SrpOnlySell   = 2  // 仅做空
};

/// @brief 初始手数计算模式枚举。
enum SrpLotMode
{
   SrpFixedLot    = 0, // 固定手数
   SrpRiskPercent = 1  // 按风险百分比计算
};

//--- 基础交易与资金管理参数
input int               Magic                  = 345277;         // 策略魔术号 (Strategy ID)
input string            tcomment               = "SRP";          // 订单注释 (Execution Label)
input SrpTradeDirection TradeDirection         = SrpBuyAndSell;  // 交易方向模式
input SrpLotMode        LotMode                = SrpFixedLot;    // 手数模式
input double            Lots                   = 0.01;           // 初始手数 (lots)
input double            Risk                   = 0.0;            // 风险比例 (%)
input bool              UseRecoveryMode        = false;          // 启用亏损恢复模式
input double            RecoveryMultiplier     = 1.89;           // 恢复模式手数倍数
input bool              UseAggresiveMode       = false;          // 启用激进模式
input double            AggresiveMultiplier    = 1.89;           // 激进模式手数倍数
input bool              DynamicLotIncrease     = false;          // 启用动态递增手数
input double            LotIncrease            = 0.01;           // 每次递增手数 (lots)
input int               StartIncreaseFromOrder = 5;              // 开始递增的订单序号

//--- 仓位数量、入场间距与信号开关
input int               maxOrders              = 5;              // 最大持仓单数
input int               EntryDistance          = 40;             // 入场间距 (points)
input bool              SAR                    = true;           // 启用抛物线 SAR 过滤

//--- 止盈、止损与移动止损参数（单位：points / 账户货币）
input bool              HiddenTakeProfit       = false;          // 隐藏止盈（本地监控平仓）
input SrpAdaptiveMode   TakeProfitA            = SrpAdaptiveZero;// 自适应止盈模式
input int               TakeProfit             = 0;              // 固定止盈 (points，0=不启用)
input bool              HiddenStopLoss         = false;          // 隐藏止损（本地监控平仓）
input SrpAdaptiveMode   StopLossA              = SrpAdaptiveZero;// 自适应止损模式
input int               StopLoss               = 0;              // 固定止损 (points，0=不启用)
input SrpAdaptiveMode   TrailingStopA          = SrpAdaptiveZero;// 自适应移动止损模式
input int               TrailingStopActivation = 0;              // 移动止损激活盈利 (points)
input int               TrailingStopDistance   = 50;             // 移动止损回撤距离 (points)
input int               TrailingStopStep       = 20;             // 移动止损步进 (points)
input int               totalSL                = 0;              // 篮子紧急总止损 (points，0=不启用)
input double            DailyProfit            = 0.0;            // 每日盈利目标 (账户货币，0=不启用)
input double            maxLoss                = 0.0;            // 净值保护最大亏损 (账户货币，0=不启用)
input int               MaxSlippage            = 10;             // 最大允许滑点 (points)

//--- 点差、K线与 ATR 波动过滤
input bool              EnableSpreadProtection = true;           // 启用点差保护
input int               MaxSpreadForTrading    = 50;             // 最大允许点差 (points)
input bool              EnableCandleSizeFilter = true;           // 启用 K 线波幅过滤
input int               CandleLookback         = 20;             // K 线波幅回看根数 (bars)
input double            MaxCandleSizeMultiplier= 2.5;            // 最大 K 线波幅倍数
input bool              UseCurrentCandle       = true;           // 是否使用当前未收盘 K 线 (shift=0)
input bool              EnableATRFilter        = true;           // 启用 ATR 波动过滤
input int               ATRPeriod              = 14;             // ATR 周期 (bars)
input double            MinATRMultiplier       = 0.5;            // 最小 ATR 倍数
input double            MaxATRMultiplier       = 2.5;            // 最大 ATR 倍数
input int               ATRLookback            = 50;             // ATR 均值回看根数 (bars)

//--- Tick 活跃度与价格剧烈波动过滤
input bool              EnableTickActivityFilter      = true;    // 启用 Tick 活跃度过滤
input int               MinTicksPerTimePeriod         = 5;       // 统计周期内最小 Tick 数
input int               TickActivityPeriod            = 60;      // Tick 活跃度统计周期 (秒)
input bool              EnableVolatilityFilter        = true;    // 启用短期价格偏离过滤
input int               VolatilityCheckSeconds        = 10;      // 波动检测窗口 (秒)
input int               MaxPriceDeviationPoints       = 150;     // 最大价格偏离 (points)
input bool              EnableVolatilitySpikeDetector = false;   // 启用波动尖峰检测器
input int               SpikeWindow1                  = 1;       // 尖峰检测窗口 1 (秒)
input int               SpikeThreshold1               = 250;     // 尖峰阈值 1 (points)
input int               SpikeWindow2                  = 3;       // 尖峰检测窗口 2 (秒)
input int               SpikeThreshold2               = 500;     // 尖峰阈值 2 (points)
input int               SpikeWindow3                  = 5;       // 尖峰检测窗口 3 (秒)
input int               SpikeThreshold3               = 800;     // 尖峰阈值 3 (points)
input int               SpikeCooldownMinutes          = 5;       // 尖峰触发后冷却时间 (分钟)
input bool              AIFilterInit                  = true;    // 启用 AI 外部过滤

//--- 交易时段与日历过滤
input string            TimeProtection         = "--- Time Settings ---------------------"; // 时间过滤分组标题
input bool              AllSessions            = true;           // 允许全部交易时段
input bool              SydneySession          = false;          // 允许悉尼时段
input bool              TokyoSession           = false;          // 允许东京时段
input bool              LondonSession          = false;          // 允许伦敦时段
input bool              NewYorkSession         = false;          // 允许纽约时段
input bool              Trading24h             = false;          // 24 小时交易
input bool              Monday                 = true;           // 允许周一交易
input string            MondayStartTime        = "08:00";        // 周一开始时间 (HH:MM)
input string            MondayEndTime          = "18:00";        // 周一结束时间 (HH:MM)
input bool              Tuesday                = true;           // 允许周二交易
input string            TuesdayStartTime       = "08:00";        // 周二开始时间 (HH:MM)
input string            TuesdayEndTime         = "18:00";        // 周二结束时间 (HH:MM)
input bool              Wednesday              = true;           // 允许周三交易
input string            WednesdayStartTime     = "08:00";        // 周三开始时间 (HH:MM)
input string            WednesdayEndTime       = "18:00";        // 周三结束时间 (HH:MM)
input bool              Thursday               = true;           // 允许周四交易
input string            ThursdayStartTime      = "08:00";        // 周四开始时间 (HH:MM)
input string            ThursdayEndTime        = "18:00";        // 周四结束时间 (HH:MM)
input bool              Friday                 = true;           // 允许周五交易
input string            FridayStartTime        = "08:00";        // 周五开始时间 (HH:MM)
input string            FridayEndTime          = "18:00";        // 周五结束时间 (HH:MM)
input bool              TradingNonFarmFriday   = false;          // 允许非农周五交易
input bool              TradingDuringHolidays  = false;          // 允许节假日交易 (12月12日-1月12日)

//--- 财经新闻避险过滤
input string            NewsProtection         = "--- News Protection Settings ---------------------"; // 新闻过滤分组标题
input bool              CheckNewsFilterInit    = true;           // 启用新闻避险过滤
input int               doNotTradeBeforeInMinutes = 90;          // 新闻前暂停交易时间 (分钟)
input int               doNotTradeAfterInMinutes  = 90;          // 新闻后暂停交易时间 (分钟)
input bool              ReportForUSD           = true;           // 过滤 USD 重要事件
input bool              ReportForEUR           = true;           // 过滤 EUR 重要事件

#endif // SRP_CLEAN_INPUTS_MQH
