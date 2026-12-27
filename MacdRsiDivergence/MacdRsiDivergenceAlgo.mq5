//+------------------------------------------------------------------+
//|                                      MacdRsiDivergenceAlgo.mq5   |
//|                                              Hang                 |
//| RSI 超卖/超买 + 自定义周期 MACD 交叉交易机器人                    |
//|                                                                  |
//| 做多：RSI 先出现超卖，之后出现 MACD 金叉。                        |
//| 做空：RSI 先出现超买，之后出现 MACD 死叉。                        |
//| 逻辑与风控已同步自 cBot MacdRsiCrossBot，封装在                   |
//| CRsiMacdCrossStrategy / CRsiMacdCrossEngine 等分层模块中。       |
//+------------------------------------------------------------------+
#property copyright "Hang"
#property version   "1.40"
#property description "RSI 超卖/超买后等待自定义周期 MACD 金叉/死叉交易，带跨周期补扫、执行保护、ATR 止盈止损和三档每手金额移动止损"

#include "Include/RsiMacdCrossStrategy.mqh"

//--- RSI 参数
input group "RSI 参数"
input int                InpRsiPeriod       = 14;          // RSI 周期（根）
input ENUM_APPLIED_PRICE InpRsiAppliedPrice = PRICE_CLOSE; // RSI 计算价格
input double             InpOversoldLevel   = 30.0;        // 超卖阈值
input double             InpOverboughtLevel = 70.0;        // 超买阈值

//--- MACD 参数
input group "MACD 参数"
input ENUM_TIMEFRAMES    InpMacdTimeframe    = PERIOD_M30;  // MACD 应用时间周期（PERIOD_CURRENT=当前图表周期）
input int                InpMacdFastPeriod   = 12;          // MACD 快线周期（根）
input int                InpMacdSlowPeriod   = 26;          // MACD 慢线周期（根）
input int                InpMacdSignalPeriod = 9;           // MACD 信号线周期（根）
input ENUM_APPLIED_PRICE InpMacdAppliedPrice = PRICE_CLOSE; // MACD 计算价格

//--- 交易与风控参数
input group "交易与风控"
input bool                 InpEnableTrading   = true;                    // 是否启用实际下单（关闭时仅输出日志）
input ENUM_LOT_SIZING_MODE InpLotSizingMode   = LOT_SIZING_RISK_PERCENT; // 仓位手数计算模式（固定手数 / 净值百分比风险 / 固定风险金额）
input double               InpLotSize         = 0.10;                    // 固定手数模式下单手数（手）
input double               InpRiskPercent     = 2.0;                     // 净值百分比风险（%，净值百分比风险模式生效）
input double               InpRiskMoney       = 200.0;                   // 单笔固定风险金额（账户货币，固定风险金额模式生效）
input double               InpMaxLotSize      = 1.00;                    // 动态定仓最大手数上限（手，0=仅按品种上限）
input int                  InpMaxPositions    = 1;                       // 同品种最大同时持仓数（笔）
input int                  InpDeviationPoints = 20;                      // 允许的最大滑点（点）
input long                 InpMagicNumber     = 20261114;                // EA 持仓识别魔术号
input bool                 InpEnableSlReentry = true;                    // 止损后同向 MACD 再次交叉重入（金叉止损等金叉做多，死叉止损等死叉做空）
input int                  InpMaxSlReentries  = 0;                       // 单轮止损后最大连续重入次数（次，0=不限制）

//--- ATR 止盈止损参数（当前周期上一根收盘 K 线；自动适配 2/3/5 位报价）
input group "ATR 止盈止损"
input bool   InpUseAtrStopLoss          = true;   // 是否启用 ATR 止损（开启实际下单时必须为 true）
input double InpAtrStopMultiplier       = 1.5;    // 止损距离（ATR 倍数）
input double InpMaxStopLossPerLot       = 3000.0; // 单笔最大止损上限（每手账户货币，0=不限制；黄金 3000≈30美元/0.1手亏300美元）
input bool   InpUseAtrTakeProfit        = true;   // 是否启用 ATR 止盈
input double InpAtrTakeProfitMultiplier = 3.0;    // 止盈距离（ATR 倍数）
input int    InpAtrPeriod               = 14;     // ATR 周期（根）

//--- 分档移动止损参数（按每手账户货币毛利计算）
input group "分档移动止损"
input bool   InpUseTrailingStop = false;  // 是否启用分档移动止损
input double InpTrailTrigger1   = 1000.0; // 第一档触发金额（每手账户货币）
input double InpTrailLock1      = 100.0;  // 第一档锁利金额（每手账户货币）
input double InpTrailTrigger2   = 1500.0; // 第二档触发金额（每手账户货币）
input double InpTrailLock2      = 500.0;  // 第二档锁利金额（每手账户货币）
input double InpTrailTrigger3   = 2000.0; // 第三档触发金额（每手账户货币）
input double InpTrailLock3      = 600.0;  // 第三档锁利金额（每手账户货币）

CRsiMacdCrossStrategy g_strategy; // RSI+MACD 交叉交易策略协调对象

/// @brief 将顶层输入参数组装为策略配置结构体。
/// @param settings 输出组装完成的策略配置快照。
void BuildStrategySettings(SRsiMacdCrossSettings &settings)
{
  settings.ResetDefaults();
  settings.rsiPeriod               = InpRsiPeriod;
  settings.rsiAppliedPrice         = InpRsiAppliedPrice;
  settings.oversoldLevel           = InpOversoldLevel;
  settings.overboughtLevel         = InpOverboughtLevel;
  settings.macdTimeframe           = InpMacdTimeframe;
  settings.macdFastPeriod          = InpMacdFastPeriod;
  settings.macdSlowPeriod          = InpMacdSlowPeriod;
  settings.macdSignalPeriod        = InpMacdSignalPeriod;
  settings.macdAppliedPrice        = InpMacdAppliedPrice;
  settings.enableTrading           = InpEnableTrading;
  settings.lotSizingMode           = InpLotSizingMode;
  settings.lotSize                 = InpLotSize;
  settings.riskPercent             = InpRiskPercent;
  settings.riskMoney               = InpRiskMoney;
  settings.maxLotSize              = InpMaxLotSize;
  settings.maxPositions            = InpMaxPositions;
  settings.deviationPoints         = InpDeviationPoints;
  settings.magicNumber             = (InpMagicNumber > 0 ? (ulong)InpMagicNumber : 0);
  settings.useAtrStopLoss          = InpUseAtrStopLoss;
  settings.atrStopMultiplier       = InpAtrStopMultiplier;
  settings.maxStopLossPerLot       = InpMaxStopLossPerLot;
  settings.useAtrTakeProfit        = InpUseAtrTakeProfit;
  settings.atrTakeProfitMultiplier = InpAtrTakeProfitMultiplier;
  settings.atrPeriod               = InpAtrPeriod;
  settings.useTrailingStop         = InpUseTrailingStop;
  settings.trailTrigger1           = InpTrailTrigger1;
  settings.trailLock1              = InpTrailLock1;
  settings.trailTrigger2           = InpTrailTrigger2;
  settings.trailLock2              = InpTrailLock2;
  settings.trailTrigger3           = InpTrailTrigger3;
  settings.trailLock3              = InpTrailLock3;
  settings.enableSlReentry         = InpEnableSlReentry;
  settings.maxSlReentries          = InpMaxSlReentries;
}

/// @brief 响应终端初始化事件，组装参数并委托策略协调类校验参数、创建 RSI/MACD/ATR 指标句柄。
/// @return 初始化成功返回 INIT_SUCCEEDED，参数非法返回 INIT_PARAMETERS_INCORRECT，句柄创建失败返回 INIT_FAILED。
int OnInit()
{
  SRsiMacdCrossSettings settings;
  BuildStrategySettings(settings);
  return g_strategy.Init(settings);
}

/// @brief 响应终端卸载事件，委托策略协调类输出停机摘要、成对释放指标句柄并清理图表显示。
/// @param reason 终端传入的 EA 卸载原因代码。
void OnDeinit(const int reason)
{
  g_strategy.Deinit();
}

/// @brief 响应图表新报价事件，委托策略协调类处理跨周期已收盘信号并持续管理分档移动止损。
void OnTick()
{
  g_strategy.ProcessTick();
}

/// @brief 响应终端交易事务事件，委托策略协调类识别止损出场并登记同向 MACD 再次交叉重入。
/// @param trans 终端传入的交易事务结构。
/// @param request 触发该事务的原始交易请求结构。
/// @param result 触发该事务的交易结果结构。
void OnTradeTransaction(const MqlTradeTransaction &trans,
                        const MqlTradeRequest &request,
                        const MqlTradeResult &result)
{
  g_strategy.HandleTradeTransaction(trans, request, result);
}
//+------------------------------------------------------------------+
