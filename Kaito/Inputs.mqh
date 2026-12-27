//+------------------------------------------------------------------+
//|                                                       Inputs.mqh |
//|                    Kaito EA 参数层：枚举定义、外部输入与基础常量 |
//+------------------------------------------------------------------+
#ifndef KAITO_INPUTS_MQH
#define KAITO_INPUTS_MQH

#property strict

/// @brief 风险计算基准模式枚举。
enum MoneyBase
{
   StartingBalance = 0, /* Use Starting Balance */   ///< 按 EA 启动时的初始余额计算手数（无复利）
   CurrentEquity   = 1, /* Use Current Equity */     ///< 按当前实时账户净值计算手数（复利模式）
   CustomBalance   = 2  /* Use Custom Account Balance */ ///< 按自定义资金基数计算手数
};

/// @brief 仓位风险计算方式枚举。
enum RiskMethod
{
   Automatic = 0, /* Automatic Risk */   ///< 使用内置预设风险档位（Low/Medium/High）
   Manual    = 1, /* Manual Risk */      ///< 使用手动指定的单笔风险百分比
   FixedLots = 2  /* Fixed Lot Size */   ///< 使用固定交易手数
};

/// @brief 内置自动风险档位枚举。
enum RiskPreset
{
   Low    = 0, /* Low (0.75%) */     ///< 低风险档位：单笔止损风险 0.75%
   Medium = 1, /* Medium (1.50%) */  ///< 中风险档位：单笔止损风险 1.50%
   High   = 2  /* High (3.00%) */    ///< 高风险档位：单笔止损风险 3.00%
};

/// @brief 经纪商服务器时区适配模式枚举。
enum BrokerTzMode
{
   BrokerTzAuto   = 0, /* Automatic */ ///< 自动检测：实盘按 TimeTradeServer-TimeGMT 实时换算，回测按品种交易时段自动识别
   BrokerTzManual = 1  /* Manual */    ///< 手动指定：按输入的冬令时/夏令时 GMT 偏移换算至策略基准时钟（GMT+2/+3）
};

/// @brief 每日开仓腿数量（单位：腿）。
#define KAITO_LEG_COUNT 3

/// @brief 每日随机分钟偏移槽位数量（前 3 槽对应开仓腿，第 4 槽对应平仓时间）。
#define KAITO_OFFSET_COUNT 4

/// @brief 日线 ATR 止损计算周期（单位：根 D1 K 线）。
#define KAITO_ATR_PERIOD 25

/// @brief 基准日终平仓时间：23:45（单位：距当日 00:00 的分钟数）。
#define KAITO_BASE_CLOSE_MINUTE 1425

/// @brief 隔日残余持仓清理起始时间：01:15（单位：距当日 00:00 的分钟数）。
#define KAITO_STALE_CHECK_MINUTE 75

/// @brief 策略测试器固定随机数种子，用于保证历史回测结果可复现。
#define KAITO_TESTER_RAND_SEED 20261121

/// @brief 每日三笔多单的基准服务器开仓时间（06:40、11:40、18:20，单位：分钟）。
const int KAITO_ENTRY_MINUTES[KAITO_LEG_COUNT] = {400, 700, 1100};

//============================= 通用输入参数 =============================//
/// @brief 通用参数分组标题。
input string     generalinputs      = "------------------------General Inputs------------------------"; // ---
/// @brief 订单注释前缀（实际下单会拼接腿编号 1~3）。
input string     InpTradeComment    = "Kaito";  // Trade Comment
/// @brief EA 专属魔术码，用于识别自身持仓与历史成交。
input int        InpMagicNumber     = 486213;   // Magic Number
/// @brief 是否在图表绘制信息面板。
input bool       InpChartComments   = true;     // Show Info Panel
/// @brief 信息面板缩放倍率（范围 0.5~2.0，单位：倍率）。
input double     InpPanelSize       = 1.0;      // Info Panel Size (0.5 smaller, 1.5 bigger)

//============================= 风险管理参数 =============================//
/// @brief 风险管理分组标题。
input string     riskmanagement     = "------------------------Risk Management------------------------"; // ---
/// @brief 仓位风险资金基数模式。
input MoneyBase  InpBaseMoneyMode   = StartingBalance; // Risk Calculation Base
/// @brief 自定义资金基数（仅 CustomBalance 模式有效，单位：账户货币）。
input int        InpCustomBalance   = 0;        // Custom Account Balance
/// @brief 风险计算方式（自动档位 / 手动百分比 / 固定手数）。
input RiskMethod InpRiskType        = Automatic; // Risk Type
/// @brief 自动模式下的风险预设档位。
input RiskPreset InpRiskLevel       = Medium;   // Automatic Risk Level
/// @brief 手动模式下的单笔风险百分比（单位：%）。
input double     InpRiskPercent     = 1.0;      // Risk % (Manual)
/// @brief 固定手数模式下的每笔下单量（单位：手）。
input double     InpLots            = 0.01;     // Fixed Lot Size

//============================= 自营机构风控参数 =============================//
/// @brief 自营机构日回撤保护分组标题。
input string       propfirmsettings   = "------------------------Prop Firm Settings------------------------"; // ---
/// @brief 是否启用单日最大回撤保护。
input bool         InpUseDailyDD      = false;    // Enable Daily Drawdown Protector
/// @brief 触发日内全平并当日停盘的净值回撤阈值（单位：%）。
input double       InpMaxDailyLossPct = 4.0;      // Close All Trades At This Drawdown %

//============================= 经纪商时区参数 =============================//
/// @brief 经纪商时区设置分组标题。
input string       brokertimezone     = "------------------------Broker Time Zone------------------------"; // ---
/// @brief 经纪商时区模式（实盘推荐 Automatic，回测支持 Automatic 自动识别或 Manual 手动指定）。
input BrokerTzMode InpBrokerTzMode    = BrokerTzAuto; // Broker Time Zone
/// @brief 手动模式下的经纪商冬令时 GMT 偏移（单位：小时，标准 GMT+2/+3 经纪商填 2，Exness 填 0）。
input int          InpWinterGmtOffset = 2;        // Broker Winter GMT Offset (Hours)
/// @brief 手动模式下的经纪商夏令时 GMT 偏移（单位：小时，标准 GMT+2/+3 经纪商填 3，Exness 填 0）。
input int          InpSummerGmtOffset = 3;        // Broker Summer GMT Offset (Hours)

/// @brief 根据当前输入参数解析生效的单笔风险百分比。
/// @return 生效风险百分比（单位：%）；固定手数模式下返回 InpRiskPercent 原值。
double KaitoGetRiskPercent()
{
   if(InpRiskType != Automatic)
      return(InpRiskPercent);
   if(InpRiskLevel == Low)
      return(0.75);
   return(InpRiskLevel == High ? 3.0 : 1.5);
}

#endif // KAITO_INPUTS_MQH
//+------------------------------------------------------------------+
