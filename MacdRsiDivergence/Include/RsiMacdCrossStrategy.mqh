//+------------------------------------------------------------------+
//|                                          RsiMacdCrossStrategy.mqh |
//|                                              Hang                 |
//| RSI + MACD 交叉交易策略类（带 ATR 止盈止损）                     |
//|                                                                  |
//| 做多：RSI 先出现超卖，之后出现 MACD 金叉。                        |
//| 做空：RSI 先出现超买，之后出现 MACD 死叉。                        |
//| 所有判断均基于已收盘 K 线；默认同一时间只持有一个本 EA 持仓。     |
//+------------------------------------------------------------------+
#ifndef __RSI_MACD_CROSS_STRATEGY_MQH__
#define __RSI_MACD_CROSS_STRATEGY_MQH__

#include "RsiZoneJudge.mqh"
#include "TieredTrailingStop.mqh"
#include <Trade/Trade.mqh>

//--- 等待中的交叉方向
enum ENUM_PENDING_SIGNAL
{
  PENDING_SIGNAL_NONE = 0,  // 无等待信号
  PENDING_SIGNAL_LONG = 1,  // 已超卖，等待 MACD 金叉
  PENDING_SIGNAL_SHORT = 2  // 已超买，等待 MACD 死叉
};

//+------------------------------------------------------------------+
//| RSI + MACD 交叉交易策略类                                        |
//+------------------------------------------------------------------+
class CRsiMacdCrossStrategy
{
private:
  CRsiZoneJudge m_rsiJudge;              // RSI 区域判断对象（基于当前图表周期）
  int m_macdHandle;                      // MACD 指标句柄（基于 m_macdTimeframe）
  ENUM_TIMEFRAMES m_macdTimeframe;       // MACD 应用时间周期（PERIOD_CURRENT 表示当前图表周期）
  int m_macdFastPeriod;                  // MACD 快线周期（单位：根）
  int m_macdSlowPeriod;                  // MACD 慢线周期（单位：根）
  int m_macdSignalPeriod;                // MACD 信号线周期（单位：根）
  ENUM_APPLIED_PRICE m_macdAppliedPrice; // MACD 计算价格类型
  datetime m_lastProcessedMacdBar;       // 最近一次已处理的 MACD 已收盘 K 线开盘时间（单位：秒）
  ENUM_PENDING_SIGNAL m_pendingSignal;   // 当前等待确认的方向
  datetime m_signalArmedBar;             // RSI 条件首次满足的图表 K 线开盘时间（单位：秒）
  datetime m_signalArmedTime;            // RSI 条件确认生效的收盘时间（单位：秒，用于跨周期顺序比较）
  double m_lotSize;                      // 每次交易手数（单位：手）
  int m_deviationPoints;                 // 允许的最大滑点（单位：点）
  ulong m_magicNumber;                   // EA 持仓识别魔术号
  bool m_enableTrading;                  // 是否允许实际下单
  int m_atrHandle;                       // ATR 指标句柄
  int m_atrPeriod;                       // ATR 周期（单位：根）
  bool m_useAtrStopLoss;                 // 是否启用 ATR 止损
  bool m_useAtrTakeProfit;               // 是否启用 ATR 止盈
  double m_atrStopMultiplier;            // 止损距离（单位：ATR 倍数）
  double m_atrTakeProfitMultiplier;      // 止盈距离（单位：ATR 倍数）
  CTrade m_trade;                        // MQL5 标准交易对象
  CTieredTrailingStop m_trailingStop;    // 分档移动止损管理对象

  /// @brief 返回解析后的 MACD 实际应用周期（将 PERIOD_CURRENT 映射为当前图表周期 _Period）。
  /// @return 具体的 ENUM_TIMEFRAMES 枚举值。
  ENUM_TIMEFRAMES ResolvedMacdTimeframe();

  /// @brief 计算指定周期某根 K 线的理论收盘时间，用于跨周期比较事件先后顺序。
  /// @param barOpenTime K 线开盘时间（单位：服务器时间秒）。
  /// @param timeframe K 线所属时间周期。
  /// @return 对应 K 线的收盘时间（单位：服务器时间秒）；开盘时间无效时返回 0。
  datetime CalculateBarCloseTime(const datetime barOpenTime,
                                 const ENUM_TIMEFRAMES timeframe);

  /// @brief 读取 MACD 应用周期最近一根已收盘 K 线（shift=1）的开盘时间。
  /// @param barTime 输出已收盘 MACD K 线的开盘时间（单位：服务器时间秒）。
  /// @return 读取成功且时间戳大于 0 时返回 true，否则返回 false。
  bool GetLatestClosedMacdBarTime(datetime &barTime);

  /// @brief 清除当前等待中的 RSI 信号状态与起始时间戳。
  void ResetSignalState();

  /// @brief 读取当前品种、MACD 应用周期最后两根已收盘 K 线（shift=1 与 shift=2）的主线和信号线数值。
  /// @param mainCurrent 输出最近已收盘 K 线（shift=1）的 MACD 主线（缓冲区 0=MAIN_LINE）。
  /// @param mainPrevious 输出前一根已收盘 K 线（shift=2）的 MACD 主线（缓冲区 0=MAIN_LINE）。
  /// @param signalCurrent 输出最近已收盘 K 线（shift=1）的 MACD 信号线（缓冲区 1=SIGNAL_LINE）。
  /// @param signalPrevious 输出前一根已收盘 K 线（shift=2）的 MACD 信号线（缓冲区 1=SIGNAL_LINE）。
  /// @return 句柄有效、已计算柱数充足、全部缓冲区读取成功且均为有效数值时返回 true，否则返回 false。
  bool GetMacdValues(double &mainCurrent,
                     double &mainPrevious,
                     double &signalCurrent,
                     double &signalPrevious);

  bool GetAtrValue(double &atrValue);                        // 读取上一根已收盘 K 线的 ATR
  double NormalizePrice(const double price);                 // 按品种最小跳动规范化价格
  bool CalculateProtection(const bool isBuy,                 // isBuy：是否为多单
                           const double entryPrice,          // entryPrice：预计开仓价
                           double &stopLoss,                 // 输出：止损价（0 表示不设置）
                           double &takeProfit);              // 输出：止盈价（0 表示不设置）
  bool HasOpenPosition();                                   // 检查本 EA 是否已有持仓

  /// @brief 尝试按市价开多单，并按配置附加 ATR 止损止盈。
  /// @param signalBar 触发 MACD 金叉的已收盘 K 线开盘时间（单位：服务器时间秒）。
  /// @param rsiValue 触发时最新已收盘图表 K 线的 RSI 数值。
  void TryOpenLong(const datetime signalBar,
                   const double rsiValue);

  /// @brief 尝试按市价开空单，并按配置附加 ATR 止损止盈。
  /// @param signalBar 触发 MACD 死叉的已收盘 K 线开盘时间（单位：服务器时间秒）。
  /// @param rsiValue 触发时最新已收盘图表 K 线的 RSI 数值。
  void TryOpenShort(const datetime signalBar,
                    const double rsiValue);

public:
  /// @brief 构造函数，将所有策略参数、指标句柄和运行状态初始化为安全默认值。
  CRsiMacdCrossStrategy();

  /// @brief 校验参数并初始化 RSI、指定周期 MACD、ATR 指标句柄及交易与移动止损配置。
  /// @param rsiPeriod RSI 计算周期（单位：根）。
  /// @param rsiAppliedPrice RSI 计算价格类型。
  /// @param oversoldLevel RSI 超卖阈值。
  /// @param overboughtLevel RSI 超买阈值。
  /// @param macdTimeframe MACD 应用时间周期（PERIOD_CURRENT 表示当前图表周期）。
  /// @param macdFastPeriod MACD 快线周期（单位：根）。
  /// @param macdSlowPeriod MACD 慢线周期（单位：根）。
  /// @param macdSignalPeriod MACD 信号线周期（单位：根）。
  /// @param macdAppliedPrice MACD 计算价格类型。
  /// @param lotSize 每次下单手数（单位：手）。
  /// @param deviationPoints 最大允许滑点（单位：点）。
  /// @param magicNumber EA 持仓识别魔术号。
  /// @param enableTrading 是否允许发送实际交易请求。
  /// @param useAtrStopLoss 是否启用 ATR 止损。
  /// @param atrStopMultiplier ATR 止损距离倍数。
  /// @param useAtrTakeProfit 是否启用 ATR 止盈。
  /// @param atrTakeProfitMultiplier ATR 止盈距离倍数。
  /// @param atrPeriod ATR 计算周期（单位：根）。
  /// @param useTrailingStop 是否启用分档移动止损。
  /// @param trailingTrigger1 第一档触发金额（单位：账户货币/手）。
  /// @param trailingLock1 第一档锁利金额（单位：账户货币/手）。
  /// @param trailingTrigger2 第二档触发金额（单位：账户货币/手）。
  /// @param trailingLock2 第二档锁利金额（单位：账户货币/手）。
  /// @param trailingTrigger3 第三档触发金额（单位：账户货币/手）。
  /// @param trailingLock3 第三档锁利金额（单位：账户货币/手）。
  /// @return 初始化成功返回 INIT_SUCCEEDED；参数非法返回 INIT_PARAMETERS_INCORRECT；任一句柄创建失败时释放已建句柄并返回 INIT_FAILED。
  int Init(const int rsiPeriod,
           const ENUM_APPLIED_PRICE rsiAppliedPrice,
           const double oversoldLevel,
           const double overboughtLevel,
           const ENUM_TIMEFRAMES macdTimeframe,
           const int macdFastPeriod,
           const int macdSlowPeriod,
           const int macdSignalPeriod,
           const ENUM_APPLIED_PRICE macdAppliedPrice,
           const double lotSize,
           const int deviationPoints,
           const ulong magicNumber,
           const bool enableTrading,
           const bool useAtrStopLoss,
           const double atrStopMultiplier,
           const bool useAtrTakeProfit,
           const double atrTakeProfitMultiplier,
           const int atrPeriod,
           const bool useTrailingStop,
           const double trailingTrigger1,
           const double trailingLock1,
           const double trailingTrigger2,
           const double trailingLock2,
           const double trailingTrigger3,
           const double trailingLock3);

  /// @brief 在每个 tick 中检查最新已收盘信号并持续管理分档移动止损。
  void ProcessTick();

  /// @brief 协调图表周期 RSI 与指定周期 MACD 的已收盘 K 线，触发金叉/死叉开仓或更新等待信号。
  void ProcessNewClosedBar();

  /// @brief 成对释放 ATR、MACD、RSI 指标句柄并重置状态。
  void Deinit();
};

/// @brief 构造函数：初始化全部指标句柄、配置字段与运行状态。
CRsiMacdCrossStrategy::CRsiMacdCrossStrategy()
{
  m_macdHandle = INVALID_HANDLE;          // 初始 MACD 句柄无效
  m_macdTimeframe = PERIOD_CURRENT;       // 初始 MACD 应用周期为当前图表周期
  m_macdFastPeriod = 0;                   // 初始 MACD 快线周期为 0
  m_macdSlowPeriod = 0;                   // 初始 MACD 慢线周期为 0
  m_macdSignalPeriod = 0;                 // 初始 MACD 信号线周期为 0
  m_macdAppliedPrice = PRICE_CLOSE;       // 初始 MACD 计算价格为收盘价
  m_lastProcessedMacdBar = 0;             // 初始尚未处理过 MACD 已收盘 K 线
  m_pendingSignal = PENDING_SIGNAL_NONE;  // 初始没有等待信号
  m_signalArmedBar = 0;                   // 初始没有信号起始 K 线
  m_signalArmedTime = 0;                  // 初始没有信号生效收盘时间
  m_lotSize = 0.0;                        // 初始交易手数为 0
  m_deviationPoints = 0;                  // 初始允许滑点为 0
  m_magicNumber = 0;                      // 初始魔术号为 0
  m_enableTrading = false;                // 初始不允许实际下单
  m_atrHandle = INVALID_HANDLE;           // 初始 ATR 句柄无效
  m_atrPeriod = 0;                        // 初始 ATR 周期为 0
  m_useAtrStopLoss = false;               // 初始不启用 ATR 止损
  m_useAtrTakeProfit = false;             // 初始不启用 ATR 止盈
  m_atrStopMultiplier = 0.0;              // 初始止损倍数为 0
  m_atrTakeProfitMultiplier = 0.0;        // 初始止盈倍数为 0
}

/// @brief 初始化 RSI、指定周期 MACD、ATR 指标与交易组件；若重入初始化先释放旧句柄，任一步失败则清理已建资源。
int CRsiMacdCrossStrategy::Init(const int rsiPeriod,
                                const ENUM_APPLIED_PRICE rsiAppliedPrice,
                                const double oversoldLevel,
                                const double overboughtLevel,
                                const ENUM_TIMEFRAMES macdTimeframe,
                                const int macdFastPeriod,
                                const int macdSlowPeriod,
                                const int macdSignalPeriod,
                                const ENUM_APPLIED_PRICE macdAppliedPrice,
                                const double lotSize,
                                const int deviationPoints,
                                const ulong magicNumber,
                                const bool enableTrading,
                                const bool useAtrStopLoss,
                                const double atrStopMultiplier,
                                const bool useAtrTakeProfit,
                                const double atrTakeProfitMultiplier,
                                const int atrPeriod,
                                const bool useTrailingStop,
                                const double trailingTrigger1,
                                const double trailingLock1,
                                const double trailingTrigger2,
                                const double trailingLock2,
                                const double trailingTrigger3,
                                const double trailingLock3)
{
  Deinit(); // 重建指标句柄前先释放已有句柄，避免句柄泄漏

  if (macdFastPeriod <= 0 || macdSlowPeriod <= 0 || macdSignalPeriod <= 0 ||
      macdFastPeriod >= macdSlowPeriod)
  {
    Print("参数错误：MACD 周期必须满足 0 < 快线周期 < 慢线周期，且信号线周期 > 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (lotSize <= 0.0)
  {
    Print("参数错误：交易手数必须大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (deviationPoints < 0)
  {
    Print("参数错误：最大滑点不能小于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (magicNumber == 0)
  {
    Print("参数错误：魔术号必须大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if ((useAtrStopLoss || useAtrTakeProfit) && atrPeriod <= 0)
  {
    Print("参数错误：ATR 周期必须大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (useAtrStopLoss && atrStopMultiplier <= 0.0)
  {
    Print("参数错误：ATR 止损倍数必须大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (useAtrTakeProfit && atrTakeProfitMultiplier <= 0.0)
  {
    Print("参数错误：ATR 止盈倍数必须大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }

  const int rsiInitResult = m_rsiJudge.Init(rsiPeriod,
                                            rsiAppliedPrice,
                                            oversoldLevel,
                                            overboughtLevel); // RSI 对象的初始化结果
  if (rsiInitResult != INIT_SUCCEEDED)
    return rsiInitResult;

  m_macdTimeframe = macdTimeframe;         // 保存 MACD 应用时间周期
  m_macdFastPeriod = macdFastPeriod;       // 保存 MACD 快线周期
  m_macdSlowPeriod = macdSlowPeriod;       // 保存 MACD 慢线周期
  m_macdSignalPeriod = macdSignalPeriod;   // 保存 MACD 信号线周期
  m_macdAppliedPrice = macdAppliedPrice;   // 保存 MACD 计算价格
  m_lastProcessedMacdBar = 0;              // 重置最近已处理的 MACD K 线时间
  m_lotSize = lotSize;                     // 保存交易手数
  m_deviationPoints = deviationPoints;     // 保存最大滑点
  m_magicNumber = magicNumber;             // 保存 EA 魔术号
  m_enableTrading = enableTrading;         // 保存是否允许下单
  m_atrPeriod = atrPeriod;                 // 保存 ATR 周期
  m_useAtrStopLoss = useAtrStopLoss;       // 保存 ATR 止损开关
  m_useAtrTakeProfit = useAtrTakeProfit;   // 保存 ATR 止盈开关
  m_atrStopMultiplier = atrStopMultiplier; // 保存 ATR 止损倍数
  m_atrTakeProfitMultiplier = atrTakeProfitMultiplier; // 保存 ATR 止盈倍数

  const ENUM_TIMEFRAMES resolvedMacdTf = ResolvedMacdTimeframe();
  ResetLastError();
  m_macdHandle = iMACD(_Symbol,
                       resolvedMacdTf,
                       m_macdFastPeriod,
                       m_macdSlowPeriod,
                       m_macdSignalPeriod,
                       m_macdAppliedPrice);
  if (m_macdHandle == INVALID_HANDLE)
  {
    const int err = GetLastError();
    PrintFormat("创建 MACD 句柄失败：symbol=%s，timeframe=%s，错误码=%d",
                _Symbol, EnumToString(resolvedMacdTf), err);
    m_rsiJudge.Deinit();
    return INIT_FAILED;
  }

  if (m_useAtrStopLoss || m_useAtrTakeProfit)
  {
    ResetLastError();
    m_atrHandle = iATR(_Symbol, PERIOD_CURRENT, m_atrPeriod);
    if (m_atrHandle == INVALID_HANDLE)
    {
      const int err = GetLastError();
      PrintFormat("创建 ATR 句柄失败：symbol=%s，timeframe=%s，错误码=%d",
                  _Symbol, EnumToString(_Period), err);
      IndicatorRelease(m_macdHandle);
      m_macdHandle = INVALID_HANDLE;
      m_rsiJudge.Deinit();
      return INIT_FAILED;
    }
  }

  m_trade.SetExpertMagicNumber(m_magicNumber);
  m_trade.SetDeviationInPoints((ulong)m_deviationPoints);
  m_trade.SetTypeFillingBySymbol(_Symbol);
  m_trade.SetAsyncMode(false);

  const int trailingInitResult = m_trailingStop.Init(useTrailingStop,
                                                      trailingTrigger1,
                                                      trailingLock1,
                                                      trailingTrigger2,
                                                      trailingLock2,
                                                      trailingTrigger3,
                                                      trailingLock3,
                                                      m_magicNumber,
                                                      m_deviationPoints); // 移动止损初始化结果
  if (trailingInitResult != INIT_SUCCEEDED)
  {
    if (m_atrHandle != INVALID_HANDLE)
    {
      IndicatorRelease(m_atrHandle);
      m_atrHandle = INVALID_HANDLE;
    }
    IndicatorRelease(m_macdHandle);
    m_macdHandle = INVALID_HANDLE; // 标记 MACD 句柄已释放
    m_rsiJudge.Deinit();
    return trailingInitResult;
  }

  ResetSignalState();

  PrintFormat("RSI+MACD 策略初始化完成：RSI(%s,%d)，MACD(%s,%d,%d,%d)，手数=%.2f，实际交易=%s，ATR止损=%s(%.2f ATR)，ATR止盈=%s(%.2f ATR)，移动止损=%s。",
              EnumToString(_Period),
              rsiPeriod,
              EnumToString(resolvedMacdTf),
              m_macdFastPeriod,
              m_macdSlowPeriod,
              m_macdSignalPeriod,
              m_lotSize,
              m_enableTrading ? "开启" : "关闭",
              m_useAtrStopLoss ? "开启" : "关闭",
              m_atrStopMultiplier,
              m_useAtrTakeProfit ? "开启" : "关闭",
              m_atrTakeProfitMultiplier,
              useTrailingStop ? "开启" : "关闭");
  return INIT_SUCCEEDED;
}

/// @brief 将配置的 MACD 周期解析为明确的时间周期（PERIOD_CURRENT 映射为当前图表周期）。
ENUM_TIMEFRAMES CRsiMacdCrossStrategy::ResolvedMacdTimeframe()
{
  return (m_macdTimeframe == PERIOD_CURRENT ? _Period : m_macdTimeframe);
}

/// @brief 计算指定周期 K 线的理论收盘时间，按月线自然月边界或 PeriodSeconds 换算。
datetime CRsiMacdCrossStrategy::CalculateBarCloseTime(const datetime barOpenTime,
                                                      const ENUM_TIMEFRAMES timeframe)
{
  if (barOpenTime <= 0)
    return 0;

  const ENUM_TIMEFRAMES resolvedTf = (timeframe == PERIOD_CURRENT ? _Period : timeframe);
  if (resolvedTf == PERIOD_MN1)
  {
    MqlDateTime dt;
    TimeToStruct(barOpenTime, dt);
    dt.day = 1;
    dt.hour = 0;
    dt.min = 0;
    dt.sec = 0;
    dt.mon++;
    if (dt.mon > 12)
    {
      dt.mon = 1;
      dt.year++;
    }
    return StructToTime(dt);
  }

  const int seconds = PeriodSeconds(resolvedTf);
  if (seconds <= 0)
    return barOpenTime;
  return barOpenTime + seconds;
}

/// @brief 读取 MACD 应用周期最近已收盘 K 线（shift=1）的开盘时间；数据未就绪时返回 false。
bool CRsiMacdCrossStrategy::GetLatestClosedMacdBarTime(datetime &barTime)
{
  barTime = 0;
  datetime times[];
  if (CopyTime(_Symbol, ResolvedMacdTimeframe(), 1, 1, times) != 1)
    return false;
  if (times[0] <= 0)
    return false;

  barTime = times[0];
  return true;
}

/// @brief 重置等待信号方向及对应起始时间，不清空 m_lastProcessedMacdBar 以防同一根 K 线重复触发。
void CRsiMacdCrossStrategy::ResetSignalState()
{
  m_pendingSignal = PENDING_SIGNAL_NONE; // 清除等待方向
  m_signalArmedBar = 0;                  // 清除信号起始 K 线开盘时间
  m_signalArmedTime = 0;                 // 清除信号确认生效的收盘时间
}

/// @brief 读取 MACD 应用周期最近两根已收盘 K 线（shift=1 与 shift=2）的主线（0）和信号线（1）；数据不足或无效时返回 false。
bool CRsiMacdCrossStrategy::GetMacdValues(double &mainCurrent,
                                          double &mainPrevious,
                                          double &signalCurrent,
                                          double &signalPrevious)
{
  mainCurrent = 0.0;
  mainPrevious = 0.0;
  signalCurrent = 0.0;
  signalPrevious = 0.0;

  if (m_macdHandle == INVALID_HANDLE)
    return false;
  if (BarsCalculated(m_macdHandle) < 3)
    return false;

  double mainNow[];          // 缓冲区 0=MAIN_LINE，shift=1 最近已收盘 MACD 主线
  double mainBefore[];       // 缓冲区 0=MAIN_LINE，shift=2 前一根已收盘 MACD 主线
  double signalNow[];        // 缓冲区 1=SIGNAL_LINE，shift=1 最近已收盘 MACD 信号线
  double signalBefore[];     // 缓冲区 1=SIGNAL_LINE，shift=2 前一根已收盘 MACD 信号线

  if (CopyBuffer(m_macdHandle, 0, 1, 1, mainNow) != 1)
    return false;
  if (CopyBuffer(m_macdHandle, 0, 2, 1, mainBefore) != 1)
    return false;
  if (CopyBuffer(m_macdHandle, 1, 1, 1, signalNow) != 1)
    return false;
  if (CopyBuffer(m_macdHandle, 1, 2, 1, signalBefore) != 1)
    return false;

  if (!MathIsValidNumber(mainNow[0]) || mainNow[0] == EMPTY_VALUE ||
      !MathIsValidNumber(mainBefore[0]) || mainBefore[0] == EMPTY_VALUE ||
      !MathIsValidNumber(signalNow[0]) || signalNow[0] == EMPTY_VALUE ||
      !MathIsValidNumber(signalBefore[0]) || signalBefore[0] == EMPTY_VALUE)
    return false;

  mainCurrent = mainNow[0];         // 输出当前 MACD 主线数值
  mainPrevious = mainBefore[0];     // 输出前一根 MACD 主线数值
  signalCurrent = signalNow[0];     // 输出当前 MACD 信号线数值
  signalPrevious = signalBefore[0]; // 输出前一根 MACD 信号线数值
  return true;
}

//+------------------------------------------------------------------+
//| 读取上一根已收盘 K 线的 ATR                                      |
//+------------------------------------------------------------------+
bool CRsiMacdCrossStrategy::GetAtrValue(double &atrValue)
{
  atrValue = 0.0;
  if (m_atrHandle == INVALID_HANDLE)
  {
    Print("读取 ATR 失败：ATR 指标句柄无效。");
    return false;
  }

  double atrBuffer[];
  if (CopyBuffer(m_atrHandle, 0, 1, 1, atrBuffer) != 1)
  {
    PrintFormat("读取 ATR 失败：错误码=%d。", GetLastError());
    return false;
  }

  if (!MathIsValidNumber(atrBuffer[0]) || atrBuffer[0] <= 0.0)
  {
    PrintFormat("读取 ATR 失败：ATR 数值无效（%.*f）。", _Digits, atrBuffer[0]);
    return false;
  }

  atrValue = atrBuffer[0];
  return true;
}

//+------------------------------------------------------------------+
//| 按品种最小价格跳动归整价格（适配 2/3/5 位等不同报价精度）        |
//+------------------------------------------------------------------+
double CRsiMacdCrossStrategy::NormalizePrice(const double price)
{
  const double tickSize = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
  if (tickSize <= 0.0)
    return NormalizeDouble(price, _Digits);

  return NormalizeDouble(MathRound(price / tickSize) * tickSize, _Digits);
}

//+------------------------------------------------------------------+
//| 根据 ATR 计算止损止盈价格                                        |
//+------------------------------------------------------------------+
bool CRsiMacdCrossStrategy::CalculateProtection(const bool isBuy, // isBuy：是否为多单
                                                const double entryPrice, // entryPrice：预计开仓价
                                                double &stopLoss, // 输出：止损价
                                                double &takeProfit) // 输出：止盈价
{
  stopLoss = 0.0;
  takeProfit = 0.0;

  if (!m_useAtrStopLoss && !m_useAtrTakeProfit)
    return true;
  if (entryPrice <= 0.0)
  {
    Print("计算 ATR 止盈止损失败：预计开仓价无效。");
    return false;
  }

  double atrValue = 0.0;
  if (!GetAtrValue(atrValue))
    return false;

  const double tickSize = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
  const double priceStep = (tickSize > 0.0 ? tickSize : _Point);
  const long stopLevelPoints = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL);
  const long freezeLevelPoints = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_FREEZE_LEVEL);
  const double minimumDistance =
      MathMax((double)stopLevelPoints, (double)freezeLevelPoints) * _Point + priceStep;
  const double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
  const double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
  const double spread = (ask > bid ? ask - bid : 0.0);
  const double stopDistance = MathMax(atrValue * m_atrStopMultiplier,
                                      minimumDistance + spread);
  const double takeProfitDistance = MathMax(atrValue * m_atrTakeProfitMultiplier, minimumDistance);

  if (isBuy)
  {
    if (m_useAtrStopLoss)
      stopLoss = NormalizePrice(entryPrice - stopDistance);
    if (m_useAtrTakeProfit)
      takeProfit = NormalizePrice(entryPrice + takeProfitDistance);
  }
  else
  {
    if (m_useAtrStopLoss)
      stopLoss = NormalizePrice(entryPrice + stopDistance);
    if (m_useAtrTakeProfit)
      takeProfit = NormalizePrice(entryPrice - takeProfitDistance);
  }

  return true;
}

//+------------------------------------------------------------------+
//| 检查本 EA 在当前品种上是否已有持仓                               |
//+------------------------------------------------------------------+
bool CRsiMacdCrossStrategy::HasOpenPosition()
{
  const int totalPositions = PositionsTotal(); // 当前账户持仓总数

  for (int index = totalPositions - 1; index >= 0; index--) // 遍历全部持仓
  {
    const ulong ticket = PositionGetTicket(index); // 当前遍历的持仓单号
    if (ticket == 0)
      continue;

    if (PositionGetString(POSITION_SYMBOL) == _Symbol && // 匹配当前品种
        PositionGetInteger(POSITION_MAGIC) == (long)m_magicNumber) // 匹配本 EA 魔术号
      return true;
  }

  return false;
}

/// @brief 尝试开多单；检查交易开关、单持仓限制和 ATR 保护后提交市价买单并记录结果。
void CRsiMacdCrossStrategy::TryOpenLong(const datetime signalBar,
                                        const double rsiValue)
{
  const string macdTfText = EnumToString(ResolvedMacdTimeframe());
  if (!m_enableTrading)
  {
    PrintFormat("出现做多信号，但实际交易已关闭。MACD周期=%s，K线=%s，RSI=%.2f。",
                macdTfText, TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }
  if (HasOpenPosition())
  {
    PrintFormat("出现做多信号，但本 EA 已有持仓，跳过下单。MACD周期=%s，K线=%s，RSI=%.2f。",
                macdTfText, TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }

  const double entryPrice = SymbolInfoDouble(_Symbol, SYMBOL_ASK); // 多单预计成交价
  double stopLoss = 0.0;
  double takeProfit = 0.0;
  if (!CalculateProtection(true, entryPrice, stopLoss, takeProfit))
  {
    PrintFormat("MACD(%s) 金叉做多已取消：无法计算 ATR 止盈止损。K线=%s，RSI=%.2f。",
                macdTfText, TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }

  ResetLastError();
  const bool opened = m_trade.Buy(m_lotSize,
                                  _Symbol,
                                  entryPrice,
                                  stopLoss,
                                  takeProfit); // 带 ATR 止盈止损的市价多单执行结果
  const uint retcode = m_trade.ResultRetcode();
  const bool accepted = opened && (retcode == TRADE_RETCODE_DONE ||
                                   retcode == TRADE_RETCODE_DONE_PARTIAL ||
                                   retcode == TRADE_RETCODE_PLACED);
  if (accepted)
  {
    PrintFormat("MACD(%s) 金叉做多成功：手数=%.2f，K线=%s，RSI=%.2f，止损=%.*f，止盈=%.*f。",
                macdTfText,
                m_lotSize,
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES),
                rsiValue,
                _Digits,
                stopLoss,
                _Digits,
                takeProfit);
  }
  else
  {
    PrintFormat("MACD(%s) 金叉做多失败：retcode=%u %s，K线=%s，RSI=%.2f。",
                macdTfText,
                retcode,
                m_trade.ResultRetcodeDescription(),
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES),
                rsiValue);
  }
}

/// @brief 尝试开空单；检查交易开关、单持仓限制和 ATR 保护后提交市价卖单并记录结果。
void CRsiMacdCrossStrategy::TryOpenShort(const datetime signalBar,
                                         const double rsiValue)
{
  const string macdTfText = EnumToString(ResolvedMacdTimeframe());
  if (!m_enableTrading)
  {
    PrintFormat("出现做空信号，但实际交易已关闭。MACD周期=%s，K线=%s，RSI=%.2f。",
                macdTfText, TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }
  if (HasOpenPosition())
  {
    PrintFormat("出现做空信号，但本 EA 已有持仓，跳过下单。MACD周期=%s，K线=%s，RSI=%.2f。",
                macdTfText, TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }

  const double entryPrice = SymbolInfoDouble(_Symbol, SYMBOL_BID); // 空单预计成交价
  double stopLoss = 0.0;
  double takeProfit = 0.0;
  if (!CalculateProtection(false, entryPrice, stopLoss, takeProfit))
  {
    PrintFormat("MACD(%s) 死叉做空已取消：无法计算 ATR 止盈止损。K线=%s，RSI=%.2f。",
                macdTfText, TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }

  ResetLastError();
  const bool opened = m_trade.Sell(m_lotSize,
                                   _Symbol,
                                   entryPrice,
                                   stopLoss,
                                   takeProfit); // 带 ATR 止盈止损的市价空单执行结果
  const uint retcode = m_trade.ResultRetcode();
  const bool accepted = opened && (retcode == TRADE_RETCODE_DONE ||
                                   retcode == TRADE_RETCODE_DONE_PARTIAL ||
                                   retcode == TRADE_RETCODE_PLACED);
  if (accepted)
  {
    PrintFormat("MACD(%s) 死叉做空成功：手数=%.2f，K线=%s，RSI=%.2f，止损=%.*f，止盈=%.*f。",
                macdTfText,
                m_lotSize,
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES),
                rsiValue,
                _Digits,
                stopLoss,
                _Digits,
                takeProfit);
  }
  else
  {
    PrintFormat("MACD(%s) 死叉做空失败：retcode=%u %s，K线=%s，RSI=%.2f。",
                macdTfText,
                retcode,
                m_trade.ResultRetcodeDescription(),
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES),
                rsiValue);
  }
}

/// @brief 协调图表周期 RSI 与指定周期 MACD 的已收盘 K 线，触发交叉开仓或登记等待信号。
/// @note 支持 MACD 周期小于、等于或大于图表周期；按收盘时间戳严格保证 RSI 超卖/超买早于后续 MACD 交叉确认。
void CRsiMacdCrossStrategy::ProcessNewClosedBar()
{
  const bool hasNewRsiBar = m_rsiJudge.ProcessNewClosedBar();

  datetime macdClosedBarTime = 0;
  const bool hasMacdBarTime = GetLatestClosedMacdBarTime(macdClosedBarTime);
  const bool hasNewMacdBar = (hasMacdBarTime && macdClosedBarTime != m_lastProcessedMacdBar);

  if (!hasNewRsiBar && !hasNewMacdBar)
    return;

  const datetime rsiBarTime = m_rsiJudge.CurrentBarTime(); // 最新已处理图表 K 线开盘时间
  const double rsiValue = m_rsiJudge.CurrentRsiValue();    // 最新已处理图表 K 线 RSI 数值
  const ENUM_RSI_ZONE rsiZone = m_rsiJudge.CurrentZone();  // 最新已处理图表 K 线 RSI 区域

  if (hasNewMacdBar)
  {
    double macdMainCurrent = 0.0;    // 当前已收盘 MACD 主线数值
    double macdMainPrevious = 0.0;   // 前一根已收盘 MACD 主线数值
    double macdSignalCurrent = 0.0;  // 当前已收盘 MACD 信号线数值
    double macdSignalPrevious = 0.0; // 前一根已收盘 MACD 信号线数值

    if (GetMacdValues(macdMainCurrent,
                      macdMainPrevious,
                      macdSignalCurrent,
                      macdSignalPrevious))
    {
      m_lastProcessedMacdBar = macdClosedBarTime;

      const ENUM_TIMEFRAMES macdTf = ResolvedMacdTimeframe();
      const datetime macdCloseTime = CalculateBarCloseTime(macdClosedBarTime, macdTf);
      const bool goldenCross = (macdMainPrevious <= macdSignalPrevious &&
                                macdMainCurrent > macdSignalCurrent); // MACD 金叉
      const bool deathCross = (macdMainPrevious >= macdSignalPrevious &&
                               macdMainCurrent < macdSignalCurrent); // MACD 死叉
      const bool armedBeforeCurrentBar = (m_signalArmedTime > 0 &&
                                          m_signalArmedTime < macdCloseTime); // RSI 条件收盘时间早于本根 MACD K 线收盘时间

      const bool longSignal = (armedBeforeCurrentBar &&
                               m_pendingSignal == PENDING_SIGNAL_LONG &&
                               rsiZone != RSI_ZONE_OVERBOUGHT &&
                               goldenCross); // 超卖后再次出现的金叉信号
      const bool shortSignal = (armedBeforeCurrentBar &&
                                m_pendingSignal == PENDING_SIGNAL_SHORT &&
                                rsiZone != RSI_ZONE_OVERSOLD &&
                                deathCross); // 超买后再次出现的死叉信号

      if (longSignal)
      {
        TryOpenLong(macdClosedBarTime, rsiValue);
        ResetSignalState();
        return;
      }

      if (shortSignal)
      {
        TryOpenShort(macdClosedBarTime, rsiValue);
        ResetSignalState();
        return;
      }
    }
    else if (!hasNewRsiBar)
    {
      return;
    }
  }

  if (!hasNewRsiBar)
    return;

  const datetime rsiCloseTime = CalculateBarCloseTime(rsiBarTime, _Period);
  if (rsiZone == RSI_ZONE_OVERSOLD && m_pendingSignal != PENDING_SIGNAL_LONG)
  {
    m_pendingSignal = PENDING_SIGNAL_LONG; // 记录已出现超卖，等待后续金叉
    m_signalArmedBar = rsiBarTime;         // 记录超卖条件出现的图表 K 线开盘时间
    m_signalArmedTime = rsiCloseTime;      // 记录超卖条件确认的收盘时间
    PrintFormat("RSI 出现超卖，等待后续 MACD(%s) 金叉。K线=%s，RSI=%.2f。",
                EnumToString(ResolvedMacdTimeframe()),
                TimeToString(rsiBarTime, TIME_DATE | TIME_MINUTES),
                rsiValue);
  }
  else if (rsiZone == RSI_ZONE_OVERBOUGHT && m_pendingSignal != PENDING_SIGNAL_SHORT)
  {
    m_pendingSignal = PENDING_SIGNAL_SHORT; // 记录已出现超买，等待后续死叉
    m_signalArmedBar = rsiBarTime;          // 记录超买条件出现的图表 K 线开盘时间
    m_signalArmedTime = rsiCloseTime;       // 记录超买条件确认的收盘时间
    PrintFormat("RSI 出现超买，等待后续 MACD(%s) 死叉。K线=%s，RSI=%.2f。",
                EnumToString(ResolvedMacdTimeframe()),
                TimeToString(rsiBarTime, TIME_DATE | TIME_MINUTES),
                rsiValue);
  }
}

/// @brief 在每个 tick 中顺序执行已收盘信号处理与分档移动止损管理。
void CRsiMacdCrossStrategy::ProcessTick()
{
  ProcessNewClosedBar();              // 处理新的已收盘 K 线交易信号
  m_trailingStop.ManagePositions();   // 每个 tick 检查并推进移动止损
}

/// @brief 释放全部有效指标句柄并重置为 INVALID_HANDLE，同时重置 MACD 已处理柱记录。
void CRsiMacdCrossStrategy::Deinit()
{
  if (m_atrHandle != INVALID_HANDLE)
  {
    IndicatorRelease(m_atrHandle);
    m_atrHandle = INVALID_HANDLE; // 标记 ATR 句柄已释放
  }
  if (m_macdHandle != INVALID_HANDLE)
  {
    IndicatorRelease(m_macdHandle);
    m_macdHandle = INVALID_HANDLE; // 标记 MACD 句柄已释放
  }
  m_lastProcessedMacdBar = 0;
  ResetSignalState();
  m_rsiJudge.Deinit();
}

#endif // __RSI_MACD_CROSS_STRATEGY_MQH__
//+------------------------------------------------------------------+
