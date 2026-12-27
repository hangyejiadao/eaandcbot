//+------------------------------------------------------------------+
//|                                          RsiMacdCrossStrategy.mqh |
//|                                              Hang                 |
//| RSI + 自定义周期 MACD 交叉交易策略协调类（同步自 MacdRsiCrossBot）|
//|                                                                  |
//| 做多：RSI 先出现超卖，之后出现 MACD 金叉。                        |
//| 做空：RSI 先出现超买，之后出现 MACD 死叉。                        |
//| 所有判断均基于已收盘 K 线；支持批量跨周期 MACD 补扫、按收盘时间  |
//| 合并评估、每柱 MACD 状态与交叉跳过诊断日志、最大持仓上限、手数   |
//| 规范化、强制 ATR 止损、连续失败/严重错误执行锁定与三档移动止损。 |
//+------------------------------------------------------------------+
#ifndef __RSI_MACD_CROSS_STRATEGY_MQH__
#define __RSI_MACD_CROSS_STRATEGY_MQH__

#include "RsiZoneJudge.mqh"
#include "RsiMacdCrossModels.mqh"
#include "RsiMacdCrossEngine.mqh"
#include "TieredTrailingStop.mqh"
#include <Trade/Trade.mqh>

#define MAX_BACKFILL_MACD_BARS 128 // 单次跨周期补扫允许读取的最大已收盘 MACD K 线根数

//+------------------------------------------------------------------+
//| RSI + 跨周期 MACD 交叉策略协调类                                 |
//+------------------------------------------------------------------+
class CRsiMacdCrossStrategy
{
private:
  SRsiMacdCrossSettings m_settings;       // 当前生效的策略与风控配置
  CRsiZoneJudge         m_rsiJudge;       // RSI 指标句柄与图表状态展示对象（当前图表周期）
  CRsiMacdCrossEngine   m_engine;         // 纯状态机引擎（RSI 区域 + 跨周期 MACD 交叉判定）
  CExecutionGuard       m_executionGuard; // 交易执行异常保护状态机（连续失败与严重错误锁定）
  CTieredTrailingStop   m_trailingStop;   // 分档移动止损管理对象
  CTrade                m_trade;          // MQL5 标准交易对象
  int                   m_macdHandle;          // MACD 指标句柄（基于解析后的 MACD 时间周期）
  int                   m_atrHandle;           // ATR 指标句柄（基于当前图表周期）
  bool                  m_initialized;         // 策略是否已完成初始化
  int                   m_slReentryCount;      // 当前轮次已连续触发的止损同向重入次数（单位：次）
  ulong                 m_lastHandledCloseDeal;// 最近一次已处理的平仓成交单号，防止重复响应

  /// @brief 判断某笔历史平仓成交是否属于本 EA（兼容服务器止损平仓 DEAL_MAGIC 为 0 的情况，回查持仓开仓成交魔术号）。
  /// @param dealTicket 历史成交单号。
  /// @param positionId 该笔成交所属持仓 ID。
  /// @return 确认为本 EA 在当前品种上的平仓成交时返回 true，否则返回 false。
  bool IsOwnClosedPositionDeal(const ulong dealTicket,
                               const long positionId) const;

  /// @brief 返回解析后的 MACD 实际应用周期（将 PERIOD_CURRENT 映射为当前图表周期 _Period）。
  /// @return 具体的 ENUM_TIMEFRAMES 枚举值。
  ENUM_TIMEFRAMES ResolvedMacdTimeframe() const;

  /// @brief 读取指定周期最近一根已收盘 K 线（shift=1）的开盘时间。
  /// @param timeframe 目标时间周期。
  /// @param barTime 输出已收盘 K 线的开盘时间（单位：服务器时间秒）。
  /// @return 读取成功且时间戳大于 0 时返回 true，否则返回 false。
  bool GetLatestClosedBarTime(const ENUM_TIMEFRAMES timeframe,
                              datetime &barTime) const;

  /// @brief 按开盘时间升序读取自上次已处理时间之后新收盘的全部 MACD K 线快照（最多 128 根）。
  /// @param lastProcessedMacdBar 状态机已处理的最近一根 MACD 已收盘 K 线开盘时间（单位：秒）。
  /// @param snapshots 输出按时间从旧到新排列的未处理 MACD 快照数组。
  /// @return 实际采集到的有效 MACD 快照数量。
  /// @note 首次运行时仅读取最近一根已收盘柱（shift=1），不回放启动前历史；后续回调可补扫开盘价回测或断线重连期间跳过的中间已收盘柱。
  int ReadPendingClosedMacdSnapshots(const datetime lastProcessedMacdBar,
                                     SClosedMacdBarSnapshot &snapshots[]) const;

  /// @brief 读取当前图表周期上一根已收盘 K 线（shift=1）的 ATR 数值（缓冲区 0）。
  /// @param atrValue 输出有效的 ATR 价格距离。
  /// @return 句柄有效、数据就绪且 ATR 大于 0 时返回 true，否则返回 false。
  bool GetAtrValue(double &atrValue) const;

  /// @brief 按品种最小跳动（TickSize）与报价小数位规范化价格。
  /// @param price 待规范化的价格。
  /// @return 规范化后的价格。
  double NormalizePrice(const double price) const;

  /// @brief 计算交易手数步进对应的小数位数。
  /// @param step 品种手数步进（SYMBOL_VOLUME_STEP）。
  /// @return 步进对应的小数位数（0~8）。
  int CalculateStepDigits(const double step) const;

  /// @brief 按品种最小/最大手数与步进规则向下规范化下单手数。
  /// @param requestedLots 配置请求的下单手数（单位：手）。
  /// @param normalizedLots 输出规范化后的合法手数（单位：手）。
  /// @return 规范化后的手数处于品种允许范围且大于 0 时返回 true，否则返回 false。
  bool TryNormalizeOrderVolume(const double requestedLots,
                               double &normalizedLots) const;

  /// @brief 根据手数模式（固定手数 / 净值百分比风险 / 固定风险金额）结合实际止损距离计算合规下单手数。
  /// @param isBuy 拟开仓方向（true=做多，false=做空）。
  /// @param entryPrice 预计开仓价格。
  /// @param stopLoss 已计算出的绝对止损价格。
  /// @param normalizedLots 输出标准化后的合法下单手数（单位：手）。
  /// @param errorReason 计算失败或超出允许手数范围时输出具体中文原因。
  /// @return 计算成功且手数合法时返回 true，否则返回 false。
  bool TryCalculateOrderVolume(const bool isBuy,
                               const double entryPrice,
                               const double stopLoss,
                               double &normalizedLots,
                               string &errorReason) const;

  /// @brief 根据图表周期上一根已收盘 ATR、点差与经纪商最小距离计算止损与止盈价格。
  /// @param isBuy 是否为多单（true=做多，false=做空）。
  /// @param entryPrice 预计开仓价格（多单 Ask / 空单 Bid）。
  /// @param stopLoss 输出计算得到的止损价（未启用止损时为 0.0）。
  /// @param takeProfit 输出计算得到的止盈价（未启用止盈时为 0.0）。
  /// @return 计算成功时返回 true，ATR 或报价无效时返回 false。
  bool CalculateProtection(const bool isBuy,
                           const double entryPrice,
                           double &stopLoss,
                           double &takeProfit) const;

  /// @brief 统计本 EA 在当前品种上匹配魔术号的当前持仓总笔数。
  /// @return 当前策略持仓笔数（单位：笔）。
  int CountOpenPositions() const;

  /// @brief 判断 MQL5 交易返回码是否属于必须立即锁定新开仓的严重错误（对齐 cBot FatalError）。
  /// @param retcode 交易执行返回码。
  /// @return 命中资金不足、非法交易量或通用技术错误时返回 true。
  bool IsFatalRetcode(const uint retcode) const;

  /// @brief 记录单轮评估结果中的 RSI 区域切换、每柱 MACD 状态、交叉跳过诊断与新等待方向日志。
  /// @param outcome 状态机输出的单轮评估结果。
  void LogEvaluationOutcome(const SEvaluationOutcome &outcome) const;

  /// @brief 将状态机产生的入场信号分派给订单风控门禁与执行方法。
  /// @param outcome 状态机输出的单轮评估结果。
  void DispatchEntrySignal(const SEvaluationOutcome &outcome);

  /// @brief 在完成全部前置风控校验后尝试提交市价单，并更新执行保护的连续失败与锁定状态。
  /// @param isBuy 开仓方向（true=做多，false=做空）。
  /// @param signalBar 触发 MACD 交叉的已收盘 K 线开盘时间（单位：服务器时间秒）。
  /// @param rsiValue 触发时最新已收盘图表 K 线的 RSI 数值。
  /// @param isSlReentry 本次开仓是否由“止损后同向 MACD 再次交叉重入”触发。
  void TryOpenPosition(const bool isBuy,
                       const datetime signalBar,
                       const double rsiValue,
                       const bool isSlReentry);

  /// @brief 使用最新 RSI、MACD 等待方向与执行锁定状态刷新图表左上角显示。
  void UpdateChartStatus();

public:
  /// @brief 构造函数，将全部策略配置、指标句柄和运行状态初始化为安全默认值。
  CRsiMacdCrossStrategy();

  /// @brief 使用配置对象校验参数并初始化 RSI、指定周期 MACD、ATR 指标句柄及风控/执行组件。
  /// @param settings 策略与风控配置快照。
  /// @return 初始化成功返回 INIT_SUCCEEDED；参数非法返回 INIT_PARAMETERS_INCORRECT；任一句柄创建失败时释放已建句柄并返回 INIT_FAILED。
  int Init(const SRsiMacdCrossSettings &settings);

  /// @brief 在每个 tick 中顺序执行已收盘跨周期信号评估与分档移动止损管理。
  void ProcessTick();

  /// @brief 读取最新已收盘图表 RSI 与全部未处理已收盘 MACD K 线，按收盘时间顺序推进状态机并执行开仓。
  void ProcessNewClosedBar();

  /// @brief 响应交易事务事件，检测本 EA 持仓止损出场并登记同向 MACD 再次交叉重入等待。
  /// @param trans 终端传入的交易事务结构。
  /// @param request 触发该事务的原始交易请求结构。
  /// @param result 触发该事务的交易结果结构。
  void HandleTradeTransaction(const MqlTradeTransaction &trans,
                              const MqlTradeRequest &request,
                              const MqlTradeResult &result);

  /// @brief 输出停机摘要并成对释放 ATR、MACD、RSI 指标句柄与运行状态。
  void Deinit();
};

/// @brief 构造函数：初始化配置、指标句柄与状态标志。
CRsiMacdCrossStrategy::CRsiMacdCrossStrategy()
{
  m_settings.ResetDefaults();
  m_macdHandle           = INVALID_HANDLE;
  m_atrHandle            = INVALID_HANDLE;
  m_initialized          = false;
  m_slReentryCount       = 0;
  m_lastHandledCloseDeal = 0;
}

/// @brief 校验配置并创建 RSI、MACD、ATR 指标句柄及风控/交易组件；失败时成对释放已建资源。
int CRsiMacdCrossStrategy::Init(const SRsiMacdCrossSettings &settings)
{
  Deinit(); // 重建句柄前先释放已有句柄，避免句柄泄漏

  string validationError = "";
  if (!settings.Validate(validationError))
  {
    PrintFormat("初始化中止：%s", validationError);
    return INIT_PARAMETERS_INCORRECT;
  }

  m_settings = settings;

  if (!m_engine.Init(m_settings.oversoldLevel, m_settings.overboughtLevel))
  {
    Print("初始化中止：无法初始化 RSI+MACD 信号状态机。");
    return INIT_PARAMETERS_INCORRECT;
  }
  m_executionGuard.Init(3);

  const int rsiInitResult = m_rsiJudge.Init(m_settings.rsiPeriod,
                                            m_settings.rsiAppliedPrice,
                                            m_settings.oversoldLevel,
                                            m_settings.overboughtLevel);
  if (rsiInitResult != INIT_SUCCEEDED)
    return rsiInitResult;

  const ENUM_TIMEFRAMES resolvedMacdTf = ResolvedMacdTimeframe();
  ResetLastError();
  m_macdHandle = iMACD(_Symbol,
                       resolvedMacdTf,
                       m_settings.macdFastPeriod,
                       m_settings.macdSlowPeriod,
                       m_settings.macdSignalPeriod,
                       m_settings.macdAppliedPrice);
  if (m_macdHandle == INVALID_HANDLE)
  {
    const int err = GetLastError();
    PrintFormat("初始化中止：创建 MACD 句柄失败，symbol=%s，timeframe=%s，错误码=%d。",
                _Symbol, EnumToString(resolvedMacdTf), err);
    m_rsiJudge.Deinit();
    return INIT_FAILED;
  }

  if (m_settings.useAtrStopLoss || m_settings.useAtrTakeProfit)
  {
    ResetLastError();
    m_atrHandle = iATR(_Symbol, PERIOD_CURRENT, m_settings.atrPeriod);
    if (m_atrHandle == INVALID_HANDLE)
    {
      const int err = GetLastError();
      PrintFormat("初始化中止：创建 ATR 句柄失败，symbol=%s，timeframe=%s，错误码=%d。",
                  _Symbol, EnumToString(_Period), err);
      IndicatorRelease(m_macdHandle);
      m_macdHandle = INVALID_HANDLE;
      m_rsiJudge.Deinit();
      return INIT_FAILED;
    }
  }

  m_trade.SetExpertMagicNumber(m_settings.magicNumber);
  m_trade.SetDeviationInPoints((ulong)m_settings.deviationPoints);
  m_trade.SetTypeFillingBySymbol(_Symbol);
  m_trade.SetAsyncMode(false);

  const int trailingInitResult = m_trailingStop.Init(m_settings.useTrailingStop,
                                                     m_settings.trailTrigger1,
                                                     m_settings.trailLock1,
                                                     m_settings.trailTrigger2,
                                                     m_settings.trailLock2,
                                                     m_settings.trailTrigger3,
                                                     m_settings.trailLock3,
                                                     m_settings.magicNumber,
                                                     m_settings.deviationPoints);
  if (trailingInitResult != INIT_SUCCEEDED)
  {
    if (m_atrHandle != INVALID_HANDLE)
    {
      IndicatorRelease(m_atrHandle);
      m_atrHandle = INVALID_HANDLE;
    }
    IndicatorRelease(m_macdHandle);
    m_macdHandle = INVALID_HANDLE;
    m_rsiJudge.Deinit();
    return trailingInitResult;
  }

  m_initialized          = true;
  m_slReentryCount       = 0;
  m_lastHandledCloseDeal = 0;

  PrintFormat("RSI+MACD EA 启动完成：Magic=%I64u，品种=%s，RSI(%s,%d,%s)，MACD(%s,%d,%d,%d,%s)，仓位=%s(固定=%.2f手，风险=%.2f%%/%.2f，上限=%.2f手)，最大持仓=%d，实际下单=%s，ATR止损=%s(%.2fx，上限=%.0f/手)，ATR止盈=%s(%.2fx)，移动止损=%s，止损重入=%s(上限=%d)。",
              m_settings.magicNumber,
              _Symbol,
              EnumToString(_Period),
              m_settings.rsiPeriod,
              EnumToString(m_settings.rsiAppliedPrice),
              EnumToString(resolvedMacdTf),
              m_settings.macdFastPeriod,
              m_settings.macdSlowPeriod,
              m_settings.macdSignalPeriod,
              EnumToString(m_settings.macdAppliedPrice),
              FormatLotSizingMode(m_settings.lotSizingMode),
              m_settings.lotSize,
              m_settings.riskPercent,
              m_settings.riskMoney,
              m_settings.maxLotSize,
              m_settings.maxPositions,
              m_settings.enableTrading ? "开启" : "关闭(仅日志)",
              m_settings.useAtrStopLoss ? "开启" : "关闭",
              m_settings.atrStopMultiplier,
              m_settings.maxStopLossPerLot,
              m_settings.useAtrTakeProfit ? "开启" : "关闭",
              m_settings.atrTakeProfitMultiplier,
              m_settings.useTrailingStop ? "开启" : "关闭",
              m_settings.enableSlReentry ? "开启" : "关闭",
              m_settings.maxSlReentries);
  return INIT_SUCCEEDED;
}

/// @brief 将 PERIOD_CURRENT 映射为当前图表周期 _Period，其余周期原样返回。
ENUM_TIMEFRAMES CRsiMacdCrossStrategy::ResolvedMacdTimeframe() const
{
  return (m_settings.macdTimeframe == PERIOD_CURRENT ? _Period : m_settings.macdTimeframe);
}

/// @brief 读取指定时间周期最近一根已收盘 K 线（shift=1）的开盘时间戳。
bool CRsiMacdCrossStrategy::GetLatestClosedBarTime(const ENUM_TIMEFRAMES timeframe,
                                                   datetime &barTime) const
{
  barTime = 0;
  datetime times[];
  if (CopyTime(_Symbol, timeframe, 1, 1, times) != 1 || times[0] <= 0)
    return false;

  barTime = times[0];
  return true;
}

/// @brief 批量读取自上次已处理时间之后新收盘的全部 MACD K 线（按时间升序，最多 128 根），首次仅读 shift=1。
int CRsiMacdCrossStrategy::ReadPendingClosedMacdSnapshots(const datetime lastProcessedMacdBar,
                                                          SClosedMacdBarSnapshot &snapshots[]) const
{
  ArrayResize(snapshots, 0);

  if (m_macdHandle == INVALID_HANDLE)
    return 0;

  const ENUM_TIMEFRAMES resolvedMacdTf = ResolvedMacdTimeframe();
  const int calculated = BarsCalculated(m_macdHandle);
  const int totalBars  = Bars(_Symbol, resolvedMacdTf);
  if (calculated < 3 || totalBars < 3)
    return 0;

  const int maxClosedToCheck = MathMin(MAX_BACKFILL_MACD_BARS, MathMin(calculated, totalBars) - 2);
  if (maxClosedToCheck <= 0)
    return 0;

  // 首次运行时仅读取最近一根已收盘柱（shift=1），不回放启动前历史
  const int timesToCopy = (lastProcessedMacdBar <= 0 ? 1 : maxClosedToCheck);

  datetime times[];
  ArraySetAsSeries(times, false); // 非序列模式：times[0] 最旧，times[copiedTimes-1] 为 shift=1 最新已收盘柱
  const int copiedTimes = CopyTime(_Symbol, resolvedMacdTf, 1, timesToCopy, times);
  if (copiedTimes <= 0)
    return 0;

  int firstNewIdx = copiedTimes;
  if (lastProcessedMacdBar <= 0)
  {
    firstNewIdx = copiedTimes - 1;
  }
  else
  {
    for (int idx = copiedTimes - 1; idx >= 0; idx--)
    {
      if (times[idx] <= lastProcessedMacdBar)
        break;
      firstNewIdx = idx;
    }
  }

  const int newCount = copiedTimes - firstNewIdx;
  if (newCount <= 0)
    return 0;

  // 缓冲区 0=MAIN_LINE，缓冲区 1=SIGNAL_LINE；非序列模式拷贝 shift=1..newCount+1（共 newCount+1 根）
  // mainBuf[0] 对应 times[firstNewIdx] 的前一根柱，mainBuf[k+1] 对应 times[firstNewIdx+k]
  double mainBuf[];
  double sigBuf[];
  ArraySetAsSeries(mainBuf, false);
  ArraySetAsSeries(sigBuf, false);

  const int requiredBuffers = newCount + 1;
  if (CopyBuffer(m_macdHandle, 0, 1, requiredBuffers, mainBuf) != requiredBuffers)
    return 0;
  if (CopyBuffer(m_macdHandle, 1, 1, requiredBuffers, sigBuf) != requiredBuffers)
    return 0;

  // 校验读取期间未跨柱切换，确保 times 与 MACD 缓冲区索引严格对应同一批已收盘 K 线
  datetime verifyLatest = 0;
  if (!GetLatestClosedBarTime(resolvedMacdTf, verifyLatest) || verifyLatest != times[copiedTimes - 1])
    return 0;

  for (int k = 0; k < newCount; k++)
  {
    const datetime barOpen  = times[firstNewIdx + k];
    const double   mainPrev = mainBuf[k];
    const double   mainCurr = mainBuf[k + 1];
    const double   sigPrev  = sigBuf[k];
    const double   sigCurr  = sigBuf[k + 1];

    if (barOpen <= 0 ||
        !MathIsValidNumber(mainCurr) || mainCurr == EMPTY_VALUE ||
        !MathIsValidNumber(mainPrev) || mainPrev == EMPTY_VALUE ||
        !MathIsValidNumber(sigCurr)  || sigCurr  == EMPTY_VALUE ||
        !MathIsValidNumber(sigPrev)  || sigPrev  == EMPTY_VALUE)
      continue;

    const int outIdx = ArraySize(snapshots);
    ArrayResize(snapshots, outIdx + 1);
    snapshots[outIdx].isAvailable    = true;
    snapshots[outIdx].barOpenTime    = barOpen;
    snapshots[outIdx].barCloseTime   = CalculateBarCloseTime(barOpen, resolvedMacdTf);
    snapshots[outIdx].mainCurrent    = mainCurr;
    snapshots[outIdx].mainPrevious   = mainPrev;
    snapshots[outIdx].signalCurrent  = sigCurr;
    snapshots[outIdx].signalPrevious = sigPrev;
  }

  return ArraySize(snapshots);
}

/// @brief 读取图表周期上一根已收盘 K 线（shift=1）的 ATR 数值，并校验句柄与已计算柱数。
bool CRsiMacdCrossStrategy::GetAtrValue(double &atrValue) const
{
  atrValue = 0.0;
  if (m_atrHandle == INVALID_HANDLE)
  {
    Print("读取 ATR 失败：ATR 指标句柄无效。");
    return false;
  }
  if (BarsCalculated(m_atrHandle) < 2)
  {
    Print("读取 ATR 失败：ATR 历史数据尚未计算完成。");
    return false;
  }

  double atrBuffer[];
  ResetLastError();
  if (CopyBuffer(m_atrHandle, 0, 1, 1, atrBuffer) != 1)
  {
    const int err = GetLastError();
    PrintFormat("读取 ATR 失败：symbol=%s，timeframe=%s，错误码=%d。",
                _Symbol, EnumToString(_Period), err);
    return false;
  }

  if (!MathIsValidNumber(atrBuffer[0]) || atrBuffer[0] == EMPTY_VALUE || atrBuffer[0] <= 0.0)
  {
    PrintFormat("读取 ATR 失败：ATR 数值无效（%.*f）。", _Digits, atrBuffer[0]);
    return false;
  }

  atrValue = atrBuffer[0];
  return true;
}

/// @brief 按品种最小跳动（TickSize）规范化报价价格。
double CRsiMacdCrossStrategy::NormalizePrice(const double price) const
{
  const double tickSize = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
  if (!MathIsValidNumber(tickSize) || tickSize <= 0.0)
    return NormalizeDouble(price, _Digits);

  return NormalizeDouble(MathRound(price / tickSize) * tickSize, _Digits);
}

/// @brief 根据品种手数步进推算格式化小数位数（0~8）。
int CRsiMacdCrossStrategy::CalculateStepDigits(const double step) const
{
  int digits = 0;
  if (!MathIsValidNumber(step) || step <= 0.0)
    return 2;

  double scaled = step;
  while (digits < 8 && MathAbs(scaled - MathRound(scaled)) > 1e-6)
  {
    scaled *= 10.0;
    digits++;
  }
  return digits;
}

/// @brief 按品种步进向下取整并校验是否位于 SYMBOL_VOLUME_MIN ~ SYMBOL_VOLUME_MAX 范围内。
bool CRsiMacdCrossStrategy::TryNormalizeOrderVolume(const double requestedLots,
                                                    double &normalizedLots) const
{
  normalizedLots = 0.0;
  if (!MathIsValidNumber(requestedLots) || requestedLots <= 0.0)
    return false;

  const double minVolume  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MIN);
  const double maxVolume  = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_MAX);
  const double stepVolume = SymbolInfoDouble(_Symbol, SYMBOL_VOLUME_STEP);
  if (!MathIsValidNumber(minVolume) || minVolume <= 0.0 ||
      !MathIsValidNumber(maxVolume) || maxVolume < minVolume)
    return false;

  double adjusted = requestedLots;
  if (MathIsValidNumber(stepVolume) && stepVolume > 0.0)
  {
    const double steps = MathFloor(requestedLots / stepVolume + 1e-8);
    adjusted = steps * stepVolume;
  }

  adjusted = NormalizeDouble(adjusted, CalculateStepDigits(stepVolume));
  if (adjusted < minVolume - 1e-8 || adjusted > maxVolume + 1e-8 || adjusted <= 0.0)
    return false;

  normalizedLots = adjusted;
  return true;
}

/// @brief 根据手数模式结合单笔风险预算与 1 手止损亏损额计算并规范化下单手数。
bool CRsiMacdCrossStrategy::TryCalculateOrderVolume(const bool isBuy,
                                                    const double entryPrice,
                                                    const double stopLoss,
                                                    double &normalizedLots,
                                                    string &errorReason) const
{
  normalizedLots = 0.0;
  errorReason    = "";

  if (m_settings.lotSizingMode == LOT_SIZING_FIXED)
  {
    if (!TryNormalizeOrderVolume(m_settings.lotSize, normalizedLots))
    {
      errorReason = StringFormat("固定手数 %.2f 标准化后超出该品种允许范围", m_settings.lotSize);
      return false;
    }
    return true;
  }

  if (!MathIsValidNumber(entryPrice) || entryPrice <= 0.0 ||
      !MathIsValidNumber(stopLoss) || stopLoss <= 0.0)
  {
    errorReason = "动态风险定仓缺少有效开仓价或止损价";
    return false;
  }

  const double stopDistance = MathAbs(entryPrice - stopLoss);
  if (stopDistance <= 0.0)
  {
    errorReason = "动态风险定仓止损距离为 0";
    return false;
  }

  double riskBudget = 0.0;
  if (m_settings.lotSizingMode == LOT_SIZING_RISK_PERCENT)
  {
    const double equity  = AccountInfoDouble(ACCOUNT_EQUITY);
    const double balance = AccountInfoDouble(ACCOUNT_BALANCE);
    const double capital = (MathIsValidNumber(equity) && equity > 0.0 ? equity : balance);
    if (!MathIsValidNumber(capital) || capital <= 0.0)
    {
      errorReason = "账户净值无效，无法计算风险预算";
      return false;
    }
    riskBudget = capital * (m_settings.riskPercent / 100.0);
  }
  else
  {
    riskBudget = m_settings.riskMoney;
  }

  if (!MathIsValidNumber(riskBudget) || riskBudget <= 0.0)
  {
    errorReason = "单笔风险预算无效";
    return false;
  }

  // 优先使用 OrderCalcProfit 精确折算 1 手触发止损时的账户货币亏损，失败时回退 TickSize/TickValueLoss
  double riskPerOneLot = 0.0;
  double calcProfit    = 0.0;
  const ENUM_ORDER_TYPE orderType = (isBuy ? ORDER_TYPE_BUY : ORDER_TYPE_SELL);
  if (OrderCalcProfit(orderType, _Symbol, 1.0, entryPrice, stopLoss, calcProfit) &&
      MathIsValidNumber(calcProfit) && calcProfit < 0.0)
  {
    riskPerOneLot = -calcProfit;
  }
  else
  {
    const double tickSize = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
    double tickValueLoss  = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE_LOSS);
    if (!MathIsValidNumber(tickValueLoss) || tickValueLoss <= 0.0)
      tickValueLoss = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE);
    if (MathIsValidNumber(tickSize) && tickSize > 0.0 &&
        MathIsValidNumber(tickValueLoss) && tickValueLoss > 0.0)
      riskPerOneLot = (stopDistance / tickSize) * tickValueLoss;
  }

  if (!MathIsValidNumber(riskPerOneLot) || riskPerOneLot <= 0.0)
  {
    errorReason = "无法计算 1 手止损风险金额";
    return false;
  }

  double rawLots = riskBudget / riskPerOneLot;
  if (m_settings.maxLotSize > 0.0 && rawLots > m_settings.maxLotSize)
    rawLots = m_settings.maxLotSize;

  if (!TryNormalizeOrderVolume(rawLots, normalizedLots))
  {
    errorReason = StringFormat("风险预算=%.2f，1手止损风险=%.2f，折算手数=%.4f 超出允许范围（可能因极端波动导致即使最小手数也超预算）",
                               riskBudget, riskPerOneLot, rawLots);
    return false;
  }

  return true;
}

/// @brief 根据图表周期上一根已收盘 ATR、当前点差与经纪商最小止损/冻结距离计算绝对止损止盈价格。
bool CRsiMacdCrossStrategy::CalculateProtection(const bool isBuy,
                                                const double entryPrice,
                                                double &stopLoss,
                                                double &takeProfit) const
{
  stopLoss   = 0.0;
  takeProfit = 0.0;

  if (!m_settings.useAtrStopLoss && !m_settings.useAtrTakeProfit)
    return true;
  if (!MathIsValidNumber(entryPrice) || entryPrice <= 0.0)
  {
    Print("计算 ATR 止盈止损失败：预计开仓价无效。");
    return false;
  }

  double atrValue = 0.0;
  if (!GetAtrValue(atrValue))
    return false;

  const double tickSize          = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
  const double priceStep         = (MathIsValidNumber(tickSize) && tickSize > 0.0 ? tickSize : _Point);
  const long   stopLevelPoints   = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL);
  const long   freezeLevelPoints = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_FREEZE_LEVEL);
  const double minimumDistance   = MathMax((double)stopLevelPoints, (double)freezeLevelPoints) * _Point + priceStep;
  const double bid               = SymbolInfoDouble(_Symbol, SYMBOL_BID);
  const double ask               = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
  const double spread            = (ask > bid ? ask - bid : 0.0);

  double rawStopDistance = atrValue * m_settings.atrStopMultiplier;
  if (m_settings.useAtrStopLoss && m_settings.maxStopLossPerLot > 0.0)
  {
    double tickValueLoss = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE_LOSS);
    if (!MathIsValidNumber(tickValueLoss) || tickValueLoss <= 0.0)
      tickValueLoss = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE);
    if (!MathIsValidNumber(tickSize) || tickSize <= 0.0 ||
        !MathIsValidNumber(tickValueLoss) || tickValueLoss <= 0.0)
    {
      Print("计算最大止损上限失败：品种 TickSize 或 TickValue 无效。");
      return false;
    }

    // 统一按 1 手账户货币亏损折算为价格距离（自动适配 2/3/5 位报价，与分档移动止损同口径）
    const double maxStopDistance = m_settings.maxStopLossPerLot * (tickSize / tickValueLoss);
    if (maxStopDistance > 0.0 && rawStopDistance > maxStopDistance)
      rawStopDistance = maxStopDistance;
  }

  const double stopDistance      = MathMax(rawStopDistance, minimumDistance + spread);
  const double tpDistance        = MathMax(atrValue * m_settings.atrTakeProfitMultiplier, minimumDistance);

  if (isBuy)
  {
    if (m_settings.useAtrStopLoss)
      stopLoss = NormalizePrice(entryPrice - stopDistance);
    if (m_settings.useAtrTakeProfit)
      takeProfit = NormalizePrice(entryPrice + tpDistance);
  }
  else
  {
    if (m_settings.useAtrStopLoss)
      stopLoss = NormalizePrice(entryPrice + stopDistance);
    if (m_settings.useAtrTakeProfit)
      takeProfit = NormalizePrice(entryPrice - tpDistance);
  }

  return true;
}

/// @brief 统计当前品种与本 EA 魔术号同时匹配的持仓笔数。
int CRsiMacdCrossStrategy::CountOpenPositions() const
{
  int count = 0;
  const int totalPositions = PositionsTotal();

  for (int index = totalPositions - 1; index >= 0; index--)
  {
    const ulong ticket = PositionGetTicket(index);
    if (ticket == 0)
      continue;

    if (PositionGetString(POSITION_SYMBOL) == _Symbol &&
        PositionGetInteger(POSITION_MAGIC) == (long)m_settings.magicNumber)
      count++;
  }

  return count;
}

/// @brief 判断交易返回码是否属于严重资金或技术错误（资金不足、非法交易量、通用错误）。
bool CRsiMacdCrossStrategy::IsFatalRetcode(const uint retcode) const
{
  return (retcode == TRADE_RETCODE_NO_MONEY ||
          retcode == TRADE_RETCODE_INVALID_VOLUME ||
          retcode == TRADE_RETCODE_ERROR);
}

/// @brief 输出 RSI 区域变化、每根已收盘 MACD 状态、交叉跳过诊断与新等待状态日志。
void CRsiMacdCrossStrategy::LogEvaluationOutcome(const SEvaluationOutcome &outcome) const
{
  const string macdTfText = EnumToString(ResolvedMacdTimeframe());

  if (outcome.rsiZoneChanged)
  {
    PrintFormat("RSI 区域变化：%s -> %s，RSI=%.2f，K线=%s。",
                FormatRsiZoneName(outcome.previousRsiZone),
                FormatRsiZoneName(outcome.currentRsiZone),
                outcome.rsiValue,
                FormatBarTimeText(outcome.rsiBarOpenTime));
  }

  if (outcome.hasMacdBarUpdate)
  {
    PrintFormat("MACD(%s) 状态：%s，前柱(Main=%.5f, Signal=%.5f) -> 当前柱(Main=%.5f, Signal=%.5f)，K线=%s，当前等待=%s。",
                macdTfText,
                FormatMacdRelationState(outcome.macdState),
                outcome.macdMainPrevious,
                outcome.macdSignalPrevious,
                outcome.macdMainCurrent,
                outcome.macdSignalCurrent,
                FormatBarTimeText(outcome.signalBarOpenTime),
                FormatPendingSignalName(outcome.pendingSignalAtCross));
  }

  if (outcome.signal == ENTRY_SIGNAL_NONE &&
      outcome.observedMacdCross != MACD_CROSS_NONE &&
      outcome.crossSkipReason != MACD_SKIP_NONE)
  {
    PrintFormat("检测到 MACD(%s) %s，未触发开仓：原因=%s，当前等待=%s，RSI=%.2f(%s)，MACD K线=%s。",
                macdTfText,
                FormatMacdCrossDirection(outcome.observedMacdCross),
                FormatMacdCrossSkipReason(outcome.crossSkipReason),
                FormatPendingSignalName(outcome.pendingSignalAtCross),
                outcome.rsiValue,
                FormatRsiZoneName(outcome.currentRsiZone),
                FormatBarTimeText(outcome.signalBarOpenTime));
  }

  if (outcome.newlyArmedDirection == PENDING_SIGNAL_LONG)
  {
    PrintFormat("RSI 出现超卖，等待后续 MACD(%s) 金叉。K线=%s，RSI=%.2f。",
                macdTfText,
                FormatBarTimeText(outcome.rsiBarOpenTime),
                outcome.rsiValue);
  }
  else if (outcome.newlyArmedDirection == PENDING_SIGNAL_SHORT)
  {
    PrintFormat("RSI 出现超买，等待后续 MACD(%s) 死叉。K线=%s，RSI=%.2f。",
                macdTfText,
                FormatBarTimeText(outcome.rsiBarOpenTime),
                outcome.rsiValue);
  }
}

/// @brief 校验平仓成交是否属于本 EA；当服务器止损成交 DEAL_MAGIC 为 0 时回查同持仓开仓成交的魔术号。
bool CRsiMacdCrossStrategy::IsOwnClosedPositionDeal(const ulong dealTicket,
                                                    const long positionId) const
{
  if (HistoryDealGetString(dealTicket, DEAL_SYMBOL) != _Symbol)
    return false;

  const long dealMagic = HistoryDealGetInteger(dealTicket, DEAL_MAGIC);
  if (dealMagic == (long)m_settings.magicNumber)
    return true;

  if (dealMagic != 0 || positionId <= 0)
    return false;

  if (!HistorySelectByPosition(positionId))
    return false;

  const int totalDeals = HistoryDealsTotal();
  for (int i = 0; i < totalDeals; i++)
  {
    const ulong ticket = HistoryDealGetTicket(i);
    if (ticket == 0)
      continue;

    const long entryType = HistoryDealGetInteger(ticket, DEAL_ENTRY);
    if (entryType == DEAL_ENTRY_IN &&
        HistoryDealGetString(ticket, DEAL_SYMBOL) == _Symbol &&
        HistoryDealGetInteger(ticket, DEAL_MAGIC) == (long)m_settings.magicNumber)
      return true;
  }

  return false;
}

/// @brief 根据评估结果中的入场信号分派做多或做空开仓尝试。
void CRsiMacdCrossStrategy::DispatchEntrySignal(const SEvaluationOutcome &outcome)
{
  if (outcome.signal == ENTRY_SIGNAL_BUY)
    TryOpenPosition(true, outcome.signalBarOpenTime, outcome.rsiValue, outcome.triggeredBySlReentry);
  else if (outcome.signal == ENTRY_SIGNAL_SELL)
    TryOpenPosition(false, outcome.signalBarOpenTime, outcome.rsiValue, outcome.triggeredBySlReentry);
}

/// @brief 按固定风控门禁顺序校验并提交市价单，同步更新执行保护状态机与止损重入计数。
void CRsiMacdCrossStrategy::TryOpenPosition(const bool isBuy,
                                            const datetime signalBar,
                                            const double rsiValue,
                                            const bool isSlReentry)
{
  const string macdTfText    = EnumToString(ResolvedMacdTimeframe());
  const string directionText = (isBuy ? "做多" : "做空");
  const string crossText     = (isBuy ? "金叉" : "死叉");
  const string sourceText    = (isSlReentry ? "[止损重入]" : "");
  const string barTimeText   = FormatBarTimeText(signalBar);

  if (!m_settings.enableTrading)
  {
    PrintFormat("出现%s信号，但实际下单已关闭。MACD周期=%s，K线=%s，RSI=%.2f。",
                directionText, macdTfText, barTimeText, rsiValue);
    return;
  }

  if (m_executionGuard.IsLocked())
  {
    PrintFormat("出现%s信号，但执行保护已锁定新开仓，跳过下单。MACD周期=%s，K线=%s。",
                directionText, macdTfText, barTimeText);
    return;
  }

  const int openCount = CountOpenPositions();
  if (openCount >= m_settings.maxPositions)
  {
    PrintFormat("出现%s信号，但本策略已有 %d/%d 笔持仓，跳过下单。MACD周期=%s，K线=%s，RSI=%.2f。",
                directionText, openCount, m_settings.maxPositions, macdTfText, barTimeText, rsiValue);
    return;
  }

  const double entryPrice = SymbolInfoDouble(_Symbol, isBuy ? SYMBOL_ASK : SYMBOL_BID);
  double stopLoss   = 0.0;
  double takeProfit = 0.0;
  if (!CalculateProtection(isBuy, entryPrice, stopLoss, takeProfit))
  {
    PrintFormat("MACD(%s) %s%s已取消：无法读取有效已收盘 ATR 止盈止损。K线=%s，RSI=%.2f。",
                macdTfText, crossText, directionText, barTimeText, rsiValue);
    return;
  }

  if (m_settings.useAtrStopLoss && stopLoss <= 0.0)
  {
    PrintFormat("MACD(%s) %s%s已取消：风控要求每笔订单必须带有效止损。",
                macdTfText, crossText, directionText);
    return;
  }

  double normalizedLots = 0.0;
  string volumeError    = "";
  if (!TryCalculateOrderVolume(isBuy, entryPrice, stopLoss, normalizedLots, volumeError))
  {
    PrintFormat("MACD(%s) %s%s已取消：%s。",
                macdTfText, crossText, directionText, volumeError);
    return;
  }

  double requiredMargin = 0.0;
  const double freeMargin = AccountInfoDouble(ACCOUNT_MARGIN_FREE);
  if (OrderCalcMargin(isBuy ? ORDER_TYPE_BUY : ORDER_TYPE_SELL, _Symbol, normalizedLots, entryPrice, requiredMargin) &&
      MathIsValidNumber(requiredMargin) && requiredMargin > 0.0 &&
      MathIsValidNumber(freeMargin) && requiredMargin > freeMargin)
  {
    PrintFormat("MACD(%s) %s%s已取消：可用保证金不足（需 %.2f，可用 %.2f，手数=%.2f）。",
                macdTfText, crossText, directionText, requiredMargin, freeMargin, normalizedLots);
    return;
  }

  ResetLastError();
  const bool opened = (isBuy
                       ? m_trade.Buy(normalizedLots, _Symbol, entryPrice, stopLoss, takeProfit)
                       : m_trade.Sell(normalizedLots, _Symbol, entryPrice, stopLoss, takeProfit));
  const uint retcode  = m_trade.ResultRetcode();
  const bool accepted = opened && (retcode == TRADE_RETCODE_DONE ||
                                   retcode == TRADE_RETCODE_DONE_PARTIAL ||
                                   retcode == TRADE_RETCODE_PLACED);
  if (accepted)
  {
    m_executionGuard.RecordSuccess();
    if (isSlReentry)
      m_slReentryCount++;
    else
      m_slReentryCount = 0;

    const double executedPrice = (m_trade.ResultPrice() > 0.0 ? m_trade.ResultPrice() : entryPrice);
    PrintFormat("MACD(%s) %s%s%s成功：订单=%I64u，成交价=%.*f，手数=%.2f，SL=%.*f，TP=%.*f，K线=%s，RSI=%.2f。",
                macdTfText,
                sourceText,
                crossText,
                directionText,
                m_trade.ResultOrder(),
                _Digits,
                executedPrice,
                normalizedLots,
                _Digits,
                stopLoss,
                _Digits,
                takeProfit,
                barTimeText,
                rsiValue);
    return;
  }

  const bool lockTriggered = m_executionGuard.RecordFailure();
  PrintFormat("MACD(%s) %s%s失败：retcode=%u %s（连续失败 %d/%d 次），K线=%s，RSI=%.2f。",
              macdTfText,
              crossText,
              directionText,
              retcode,
              m_trade.ResultRetcodeDescription(),
              m_executionGuard.ConsecutiveFailures(),
              m_executionGuard.MaxConsecutiveFailures(),
              barTimeText,
              rsiValue);

  if (IsFatalRetcode(retcode))
  {
    m_executionGuard.Lock();
    PrintFormat("风控保护已触发：因严重交易错误 retcode=%u(%s) 锁定新开仓，请人工检查账户与参数后重启。",
                retcode, m_trade.ResultRetcodeDescription());
  }
  else if (lockTriggered)
  {
    PrintFormat("风控保护已触发：连续 %d 次下单失败，已锁定新开仓，请人工排查后重启。",
                m_executionGuard.ConsecutiveFailures());
  }
}

/// @brief 同步最新已收盘 RSI、MACD 周期、等待方向与执行保护锁定状态到图表注释。
void CRsiMacdCrossStrategy::UpdateChartStatus()
{
  const string pendingText = FormatPendingSignalName(m_engine.PendingSignal()) +
                             (m_engine.ArmedBySlReentry() ? "[止损重入]" : "");
  const string suffix = StringFormat("MACD 周期：%s  等待方向：%s\n执行锁定：%s  持仓：%d/%d",
                                     EnumToString(ResolvedMacdTimeframe()),
                                     pendingText,
                                     m_executionGuard.IsLocked() ? "已锁定" : "正常",
                                     CountOpenPositions(),
                                     m_settings.maxPositions);
  m_rsiJudge.UpdateChartComment(m_engine.CurrentRsiBarOpen(),
                                m_engine.CurrentRsiValue(),
                                m_engine.CurrentRsiZone(),
                                suffix);
}

/// @brief 监听交易成交回报：本 EA 持仓因止损亏损出场时，登记等待同向 MACD 再次交叉重入。
void CRsiMacdCrossStrategy::HandleTradeTransaction(const MqlTradeTransaction &trans,
                                                   const MqlTradeRequest &request,
                                                   const MqlTradeResult &result)
{
  if (!m_initialized)
    return;
  if (trans.type != TRADE_TRANSACTION_DEAL_ADD || trans.deal == 0)
    return;
  if (trans.deal == m_lastHandledCloseDeal)
    return;
  if (!HistoryDealSelect(trans.deal))
    return;

  const long dealEntry = HistoryDealGetInteger(trans.deal, DEAL_ENTRY);
  if (dealEntry != DEAL_ENTRY_OUT && dealEntry != DEAL_ENTRY_OUT_BY)
    return;

  const long positionId = HistoryDealGetInteger(trans.deal, DEAL_POSITION_ID);
  if (!IsOwnClosedPositionDeal(trans.deal, positionId))
    return;

  // IsOwnClosedPositionDeal 可能调用 HistorySelectByPosition，重新选中目标成交确保属性一致
  if (!HistoryDealSelect(trans.deal))
    return;

  m_lastHandledCloseDeal = trans.deal;

  const long     dealReason = HistoryDealGetInteger(trans.deal, DEAL_REASON);
  const long     dealType   = HistoryDealGetInteger(trans.deal, DEAL_TYPE);
  const double   dealProfit = HistoryDealGetDouble(trans.deal, DEAL_PROFIT);
  const datetime dealTime   = (datetime)HistoryDealGetInteger(trans.deal, DEAL_TIME);

  // 非止损平仓或移动止损锁盈平仓时重置重入计数，不触发止损重入
  if (dealReason != DEAL_REASON_SL || dealProfit >= 0.0)
  {
    m_slReentryCount = 0;
    return;
  }

  if (!m_settings.enableSlReentry)
    return;

  if (m_settings.maxSlReentries > 0 && m_slReentryCount >= m_settings.maxSlReentries)
  {
    PrintFormat("持仓ID=%I64d 触及止损（盈亏=%.2f），已达单轮最大重入上限 %d 次，不再自动登记重入。",
                positionId, dealProfit, m_settings.maxSlReentries);
    return;
  }

  // 平多单的 OUT 成交类型为 DEAL_TYPE_SELL -> 登记等金叉做多；平空单为 DEAL_TYPE_BUY -> 等死叉做空
  ENUM_PENDING_SIGNAL reentryDir = PENDING_SIGNAL_NONE;
  if (dealType == DEAL_TYPE_SELL)
    reentryDir = PENDING_SIGNAL_LONG;
  else if (dealType == DEAL_TYPE_BUY)
    reentryDir = PENDING_SIGNAL_SHORT;
  else
    return;

  const datetime effectiveTime = (dealTime > 0 ? dealTime : TimeCurrent());
  if (m_engine.ArmReentryAfterStopLoss(reentryDir, effectiveTime))
  {
    PrintFormat("%s单触及止损（持仓ID=%I64d，盈亏=%.2f），已登记等待下一次 MACD(%s) %s重入%s（当前已重入 %d 次）。",
                (reentryDir == PENDING_SIGNAL_LONG ? "多" : "空"),
                positionId,
                dealProfit,
                EnumToString(ResolvedMacdTimeframe()),
                (reentryDir == PENDING_SIGNAL_LONG ? "金叉" : "死叉"),
                (reentryDir == PENDING_SIGNAL_LONG ? "做多" : "做空"),
                m_slReentryCount);
    UpdateChartStatus();
  }
}

/// @brief 协调图表周期 RSI 与指定周期 MACD 的已收盘 K 线，批量按收盘时间顺序推进状态机并触发交易。
void CRsiMacdCrossStrategy::ProcessNewClosedBar()
{
  if (!m_initialized)
    return;

  const ENUM_TIMEFRAMES resolvedMacdTf = ResolvedMacdTimeframe();
  datetime latestRsiBarTime  = 0;
  datetime latestMacdBarTime = 0;
  const bool hasRsiTime  = GetLatestClosedBarTime(PERIOD_CURRENT, latestRsiBarTime);
  const bool hasMacdTime = GetLatestClosedBarTime(resolvedMacdTf, latestMacdBarTime);

  const bool hasNewRsiCandidate  = (hasRsiTime && latestRsiBarTime != m_engine.LastProcessedRsiBar());
  const bool hasNewMacdCandidate = (hasMacdTime && latestMacdBarTime != m_engine.LastProcessedMacdBar());
  if (!hasNewRsiCandidate && !hasNewMacdCandidate)
    return;

  SClosedRsiBarSnapshot rsiSnapshot;
  rsiSnapshot.Reset();
  if (hasNewRsiCandidate)
  {
    datetime rsiBarOpen = 0;
    double   rsiValue   = 0.0;
    if (m_rsiJudge.ReadLatestClosedRsi(rsiBarOpen, rsiValue))
    {
      rsiSnapshot.isAvailable  = true;
      rsiSnapshot.barOpenTime  = rsiBarOpen;
      rsiSnapshot.barCloseTime = CalculateBarCloseTime(rsiBarOpen, _Period);
      rsiSnapshot.rsiValue     = rsiValue;
    }
  }

  SClosedMacdBarSnapshot pendingMacdSnapshots[];
  if (hasNewMacdCandidate)
    ReadPendingClosedMacdSnapshots(m_engine.LastProcessedMacdBar(), pendingMacdSnapshots);

  SEvaluationOutcome outcomes[];
  const int outcomeCount = m_engine.EvaluateBatch(rsiSnapshot, pendingMacdSnapshots, outcomes);
  for (int i = 0; i < outcomeCount; i++)
  {
    LogEvaluationOutcome(outcomes[i]);
    DispatchEntrySignal(outcomes[i]);
  }

  if (outcomeCount > 0)
    UpdateChartStatus();
}

/// @brief 在每个 tick 中顺序执行已收盘跨周期信号评估与分档移动止损管理。
void CRsiMacdCrossStrategy::ProcessTick()
{
  if (!m_initialized)
    return;

  ProcessNewClosedBar();
  if (m_settings.useTrailingStop)
    m_trailingStop.ManagePositions();
}

/// @brief 输出停机摘要并成对释放 ATR、MACD、RSI 全部指标句柄与运行状态。
void CRsiMacdCrossStrategy::Deinit()
{
  if (m_initialized)
  {
    PrintFormat("RSI+MACD EA 已停止：Magic=%I64u，品种=%s，当前策略持仓数=%d，等待方向=%s，执行锁定=%s。",
                m_settings.magicNumber,
                _Symbol,
                CountOpenPositions(),
                FormatPendingSignalName(m_engine.PendingSignal()),
                m_executionGuard.IsLocked() ? "是" : "否");
  }

  if (m_atrHandle != INVALID_HANDLE)
  {
    IndicatorRelease(m_atrHandle);
    m_atrHandle = INVALID_HANDLE;
  }
  if (m_macdHandle != INVALID_HANDLE)
  {
    IndicatorRelease(m_macdHandle);
    m_macdHandle = INVALID_HANDLE;
  }

  m_engine.ResetAll();
  m_executionGuard.Reset();
  m_rsiJudge.Deinit();
  m_initialized          = false;
  m_slReentryCount       = 0;
  m_lastHandledCloseDeal = 0;
}

#endif // __RSI_MACD_CROSS_STRATEGY_MQH__
//+------------------------------------------------------------------+
