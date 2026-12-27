//+------------------------------------------------------------------+
//|                                          RsiMacdCrossEngine.mqh  |
//|                                              Hang                |
//| RSI 超卖/超买 + 自定义周期 MACD 交叉纯状态机引擎                  |
//|                                                                  |
//| 同步自 cBot MacdRsiCrossBot.Core/MacdRsiCrossEngine.cs：         |
//| - 仅负责纯状态推进与信号判定，不包含任何交易请求。               |
//| - 支持按收盘时间先后合并批量已收盘 MACD 快照，防止跨周期漏柱和   |
//|   未来函数。                                                     |
//+------------------------------------------------------------------+
#ifndef __RSI_MACD_CROSS_ENGINE_MQH__
#define __RSI_MACD_CROSS_ENGINE_MQH__

#include "RsiMacdCrossModels.mqh"

//+------------------------------------------------------------------+
//| RSI + 跨周期 MACD 交叉核心状态机类                               |
//+------------------------------------------------------------------+
class CRsiMacdCrossEngine
{
private:
  double              m_oversoldLevel;       // RSI 超卖阈值（<= 判为超卖）
  double              m_overboughtLevel;     // RSI 超买阈值（>= 判为超买）
  datetime            m_lastProcessedRsiBar; // 最近一次已处理的图表 RSI K 线开盘时间（单位：秒）
  datetime            m_lastProcessedMacdBar;// 最近一次已处理的 MACD K 线开盘时间（单位：秒）
  datetime            m_currentRsiBarOpen;   // 当前最近已处理图表 K 线开盘时间（单位：秒）
  double              m_currentRsiValue;     // 当前最近已处理图表 K 线的 RSI 数值
  ENUM_RSI_ZONE       m_currentRsiZone;      // 当前最近已处理图表 K 线的 RSI 区域
  ENUM_RSI_ZONE       m_lastZone;            // 上一次记录的 RSI 区域（用于判断区域切换）
  bool                m_hasLastZone;         // 是否已完成过至少一次 RSI 区域判定
  ENUM_PENDING_SIGNAL m_pendingSignal;       // 当前等待确认的方向状态
  datetime            m_signalArmedBarOpen;  // RSI 条件首次满足的图表 K 线开盘时间（单位：秒）
  datetime            m_signalArmedClose;    // RSI 条件确认生效的收盘时间（或止损成交时间，单位：秒）
  bool                m_armedBySlReentry;    // 当前等待状态是否由“止损后同向交叉重入”登记

  /// @brief 当已收盘 MACD 出现金叉/死叉却未触发开仓时，归类具体的状态机拦截原因。
  /// @param observedCross 观测到的 MACD 交叉方向。
  /// @param pendingSignal 交叉检查时状态机中的等待方向。
  /// @param armedBeforeCurrentBar RSI 登记收盘时间是否严格早于当前 MACD K 线收盘时间。
  /// @param currentRsiZone 当前最新已收盘图表 K 线的 RSI 区域。
  /// @return 对应的跳过原因枚举。
  ENUM_MACD_CROSS_SKIP_REASON ClassifyCrossSkipReason(const ENUM_MACD_CROSS_DIRECTION observedCross,
                                                      const ENUM_PENDING_SIGNAL pendingSignal,
                                                      const bool armedBeforeCurrentBar,
                                                      const ENUM_RSI_ZONE currentRsiZone) const;

  /// @brief 向输出评估结果数组尾部追加一条有效记录。
  /// @param outcomes 输出评估结果动态数组。
  /// @param outcome 待追加的评估结果。
  void AppendOutcome(SEvaluationOutcome &outcomes[],
                     const SEvaluationOutcome &outcome) const;

public:
  /// @brief 构造函数，将阈值和全部状态字段初始化为安全默认值。
  CRsiMacdCrossEngine();

  /// @brief 使用 RSI 超卖/超买阈值初始化状态机并清空历史状态。
  /// @param oversoldLevel RSI 超卖阈值（须满足 0 < 超卖 < 超买 < 100）。
  /// @param overboughtLevel RSI 超买阈值（须满足 0 < 超卖 < 超买 < 100）。
  /// @return 参数合法时返回 true，否则返回 false。
  bool Init(const double oversoldLevel,
            const double overboughtLevel);

  /// @brief 清空全部运行状态（包含已处理 K 线时间戳与等待方向）。
  void ResetAll();

  /// @brief 清除当前等待确认的 RSI 信号状态，保留已处理 K 线时间戳以防同柱重复触发。
  void ResetPendingSignal();

  /// @brief 持仓触及止损后登记同向 MACD 再次交叉重入状态（金叉止损等金叉做多，死叉止损等死叉做空）。
  /// @param direction 待重入的方向（PENDING_SIGNAL_LONG=等金叉做多，PENDING_SIGNAL_SHORT=等死叉做空）。
  /// @param stopLossTime 止损成交时间（单位：服务器时间秒）；仅放行收盘时间严格晚于该时刻的后续 MACD 交叉。
  /// @return 成功登记重入等待状态时返回 true，方向无效或当前 RSI 已处于对侧极值区时返回 false。
  bool ArmReentryAfterStopLoss(const ENUM_PENDING_SIGNAL direction,
                               const datetime stopLossTime);

  /// @brief 根据已收盘 RSI 数值判断所属区域（<= 超卖为超卖，>= 超买为超买，其余为中性）。
  /// @param rsiValue 已收盘 K 线的 RSI 数值。
  /// @return 对应的 RSI 区域枚举。
  ENUM_RSI_ZONE DetermineRsiZone(const double rsiValue) const;

  /// @brief 按收盘时间先后顺序合并评估最新已收盘图表 RSI 快照与一批未处理的已收盘 MACD 快照。
  /// @param rsiSnapshot 图表周期最新已收盘 K 线的 RSI 快照。
  /// @param macdSnapshots 按开盘时间升序排列的未处理已收盘 MACD 快照数组。
  /// @param outcomes 输出按时间顺序产生的有效评估结果数组。
  /// @return 产生的有效评估结果条数。
  /// @note 先评估早于 RSI 收盘的 MACD K 线（避免未来函数与跨周期漏柱），再合并评估同一时刻或更晚收盘的 MACD K 线。
  int EvaluateBatch(const SClosedRsiBarSnapshot &rsiSnapshot,
                    const SClosedMacdBarSnapshot &macdSnapshots[],
                    SEvaluationOutcome &outcomes[]);

  /// @brief 使用单个已收盘图表 RSI 快照与单个已收盘 MACD 快照推进策略状态机。
  /// @param rsiSnapshot 图表周期已收盘 RSI 快照（可标记 isAvailable=false 表示本轮无新 RSI 柱）。
  /// @param macdSnapshot MACD 应用周期已收盘快照（可标记 isAvailable=false 表示本轮无新 MACD 柱）。
  /// @param outcome 输出本轮状态推进结果。
  void Evaluate(const SClosedRsiBarSnapshot &rsiSnapshot,
                const SClosedMacdBarSnapshot &macdSnapshot,
                SEvaluationOutcome &outcome);

  /// @brief 返回当前等待确认的信号方向。
  /// @return 当前等待方向枚举。
  ENUM_PENDING_SIGNAL PendingSignal() const { return m_pendingSignal; }

  /// @brief 返回 RSI 条件首次满足的图表 K 线开盘时间（单位：秒）。
  /// @return 图表 K 线开盘时间戳。
  datetime SignalArmedBarOpen() const { return m_signalArmedBarOpen; }

  /// @brief 返回 RSI 条件确认生效的收盘时间（单位：秒）。
  /// @return 生效收盘时间戳。
  datetime SignalArmedClose() const { return m_signalArmedClose; }

  /// @brief 返回最近已处理图表 K 线的 RSI 区域。
  /// @return 当前 RSI 区域枚举。
  ENUM_RSI_ZONE CurrentRsiZone() const { return m_currentRsiZone; }

  /// @brief 返回最近已处理图表 K 线的 RSI 数值。
  /// @return 当前 RSI 数值。
  double CurrentRsiValue() const { return m_currentRsiValue; }

  /// @brief 返回最近已处理图表 K 线的开盘时间（单位：秒）。
  /// @return 图表 K 线开盘时间戳。
  datetime CurrentRsiBarOpen() const { return m_currentRsiBarOpen; }

  /// @brief 返回当前等待状态是否来自“止损后同向交叉重入”。
  /// @return 若为 SL 重入等待则返回 true，否则返回 false。
  bool ArmedBySlReentry() const { return m_armedBySlReentry; }

  /// @brief 返回最近已处理的图表 RSI 已收盘 K 线开盘时间（单位：秒）。
  /// @return 最近已处理的 RSI K 线开盘时间。
  datetime LastProcessedRsiBar() const { return m_lastProcessedRsiBar; }

  /// @brief 返回最近已处理的 MACD 已收盘 K 线开盘时间（单位：秒）。
  /// @return 最近已处理的 MACD K 线开盘时间。
  datetime LastProcessedMacdBar() const { return m_lastProcessedMacdBar; }
};

/// @brief 构造函数：将全部成员初始化为安全默认值。
CRsiMacdCrossEngine::CRsiMacdCrossEngine()
{
  m_oversoldLevel   = 30.0;
  m_overboughtLevel = 70.0;
  ResetAll();
}

/// @brief 校验并保存 RSI 阈值，同时重置引擎运行状态。
bool CRsiMacdCrossEngine::Init(const double oversoldLevel,
                               const double overboughtLevel)
{
  if (!MathIsValidNumber(oversoldLevel) || !MathIsValidNumber(overboughtLevel) ||
      oversoldLevel <= 0.0 || overboughtLevel >= 100.0 || oversoldLevel >= overboughtLevel)
    return false;

  m_oversoldLevel   = oversoldLevel;
  m_overboughtLevel = overboughtLevel;
  ResetAll();
  return true;
}

/// @brief 重置引擎全部已处理时间戳、RSI 缓存与等待信号。
void CRsiMacdCrossEngine::ResetAll()
{
  m_lastProcessedRsiBar  = 0;
  m_lastProcessedMacdBar = 0;
  m_currentRsiBarOpen    = 0;
  m_currentRsiValue      = 0.0;
  m_currentRsiZone       = RSI_ZONE_UNKNOWN;
  m_lastZone             = RSI_ZONE_UNKNOWN;
  m_hasLastZone          = false;
  ResetPendingSignal();
}

/// @brief 仅重置等待确认方向与起始时间，保留已处理 K 线时间戳防止重复触发。
void CRsiMacdCrossEngine::ResetPendingSignal()
{
  m_pendingSignal      = PENDING_SIGNAL_NONE;
  m_signalArmedBarOpen = 0;
  m_signalArmedClose   = 0;
  m_armedBySlReentry   = false;
}

/// @brief 止损出场后登记同向 MACD 交叉重入等待；若当前 RSI 已反转至对侧极值区则不逆向登记。
bool CRsiMacdCrossEngine::ArmReentryAfterStopLoss(const ENUM_PENDING_SIGNAL direction,
                                                  const datetime stopLossTime)
{
  if (direction != PENDING_SIGNAL_LONG && direction != PENDING_SIGNAL_SHORT)
    return false;
  if (stopLossTime <= 0)
    return false;

  if (direction == PENDING_SIGNAL_LONG && m_currentRsiZone == RSI_ZONE_OVERBOUGHT)
    return false;
  if (direction == PENDING_SIGNAL_SHORT && m_currentRsiZone == RSI_ZONE_OVERSOLD)
    return false;

  m_pendingSignal      = direction;
  m_signalArmedBarOpen = stopLossTime;
  m_signalArmedClose   = stopLossTime;
  m_armedBySlReentry   = true;
  return true;
}

/// @brief 严格按边界规则划分 RSI 区域：<= 超卖为超卖，>= 超买为超买，其余为中性。
ENUM_RSI_ZONE CRsiMacdCrossEngine::DetermineRsiZone(const double rsiValue) const
{
  if (rsiValue <= m_oversoldLevel)
    return RSI_ZONE_OVERSOLD;
  if (rsiValue >= m_overboughtLevel)
    return RSI_ZONE_OVERBOUGHT;
  return RSI_ZONE_NEUTRAL;
}

/// @brief 归类 MACD 发生交叉却未触发开仓的具体拦截原因。
ENUM_MACD_CROSS_SKIP_REASON CRsiMacdCrossEngine::ClassifyCrossSkipReason(const ENUM_MACD_CROSS_DIRECTION observedCross,
                                                                         const ENUM_PENDING_SIGNAL pendingSignal,
                                                                         const bool armedBeforeCurrentBar,
                                                                         const ENUM_RSI_ZONE currentRsiZone) const
{
  if (pendingSignal == PENDING_SIGNAL_NONE)
    return MACD_SKIP_NO_PENDING_SIGNAL;

  const ENUM_PENDING_SIGNAL expectedPending = (observedCross == MACD_CROSS_GOLDEN
                                               ? PENDING_SIGNAL_LONG
                                               : PENDING_SIGNAL_SHORT);
  if (pendingSignal != expectedPending)
    return MACD_SKIP_PENDING_DIRECTION_MISMATCH;

  if (!armedBeforeCurrentBar)
    return MACD_SKIP_ARMED_NOT_BEFORE_MACD_BAR;

  if ((observedCross == MACD_CROSS_GOLDEN && currentRsiZone == RSI_ZONE_OVERBOUGHT) ||
      (observedCross == MACD_CROSS_DEATH && currentRsiZone == RSI_ZONE_OVERSOLD))
    return MACD_SKIP_OPPOSITE_RSI_ZONE;

  return MACD_SKIP_NONE;
}

/// @brief 将有效评估结果追加到动态结果数组末尾。
void CRsiMacdCrossEngine::AppendOutcome(SEvaluationOutcome &outcomes[],
                                        const SEvaluationOutcome &outcome) const
{
  const int nextIndex = ArraySize(outcomes);
  ArrayResize(outcomes, nextIndex + 1);
  outcomes[nextIndex] = outcome;
}

/// @brief 按收盘时间顺序将批量未处理 MACD 快照与最新已收盘 RSI 快照合并推进。
int CRsiMacdCrossEngine::EvaluateBatch(const SClosedRsiBarSnapshot &rsiSnapshot,
                                       const SClosedMacdBarSnapshot &macdSnapshots[],
                                       SEvaluationOutcome &outcomes[])
{
  ArrayResize(outcomes, 0);

  const bool hasUnprocessedRsi = (rsiSnapshot.isAvailable &&
                                  rsiSnapshot.barOpenTime > 0 &&
                                  rsiSnapshot.barOpenTime != m_lastProcessedRsiBar &&
                                  MathIsValidNumber(rsiSnapshot.rsiValue));

  const int macdCount = ArraySize(macdSnapshots);
  SClosedMacdBarSnapshot unavailableMacd;
  unavailableMacd.Reset();
  SClosedRsiBarSnapshot unavailableRsi;
  unavailableRsi.Reset();

  if (macdCount == 0)
  {
    SEvaluationOutcome singleOutcome;
    Evaluate(rsiSnapshot, unavailableMacd, singleOutcome);
    if (singleOutcome.HasActivity())
      AppendOutcome(outcomes, singleOutcome);
    return ArraySize(outcomes);
  }

  bool rsiConsumed = !hasUnprocessedRsi;
  for (int i = 0; i < macdCount; i++)
  {
    if (!macdSnapshots[i].isAvailable)
      continue;

    if (!rsiConsumed && macdSnapshots[i].barCloseTime >= rsiSnapshot.barCloseTime)
    {
      SEvaluationOutcome mergedOutcome;
      Evaluate(rsiSnapshot, macdSnapshots[i], mergedOutcome);
      rsiConsumed = true;
      if (mergedOutcome.HasActivity())
        AppendOutcome(outcomes, mergedOutcome);
      continue;
    }

    SEvaluationOutcome macdOnlyOutcome;
    Evaluate(unavailableRsi, macdSnapshots[i], macdOnlyOutcome);
    if (macdOnlyOutcome.HasActivity())
      AppendOutcome(outcomes, macdOnlyOutcome);
  }

  if (!rsiConsumed)
  {
    SEvaluationOutcome trailingRsiOutcome;
    Evaluate(rsiSnapshot, unavailableMacd, trailingRsiOutcome);
    if (trailingRsiOutcome.HasActivity())
      AppendOutcome(outcomes, trailingRsiOutcome);
  }

  return ArraySize(outcomes);
}

/// @brief 单步推进 RSI 与 MACD 状态机，严格保证 RSI 确认收盘早于 MACD 交叉收盘，且触发后当柱不重登记。
void CRsiMacdCrossEngine::Evaluate(const SClosedRsiBarSnapshot &rsiSnapshot,
                                   const SClosedMacdBarSnapshot &macdSnapshot,
                                   SEvaluationOutcome &outcome)
{
  outcome.Reset();

  bool hasNewRsiBar = false;
  bool rsiZoneChanged = false;
  const ENUM_RSI_ZONE previousZone = m_lastZone;

  if (rsiSnapshot.isAvailable &&
      rsiSnapshot.barOpenTime > 0 &&
      rsiSnapshot.barOpenTime != m_lastProcessedRsiBar &&
      MathIsValidNumber(rsiSnapshot.rsiValue))
  {
    const ENUM_RSI_ZONE zone = DetermineRsiZone(rsiSnapshot.rsiValue);
    m_lastProcessedRsiBar = rsiSnapshot.barOpenTime;
    m_currentRsiBarOpen   = rsiSnapshot.barOpenTime;
    m_currentRsiValue     = rsiSnapshot.rsiValue;
    m_currentRsiZone      = zone;

    if (!m_hasLastZone || zone != m_lastZone)
      rsiZoneChanged = true;

    m_lastZone    = zone;
    m_hasLastZone = true;
    hasNewRsiBar  = true;
  }

  const bool hasNewMacdBar = (macdSnapshot.isAvailable &&
                              macdSnapshot.barOpenTime > 0 &&
                              macdSnapshot.barOpenTime != m_lastProcessedMacdBar &&
                              MathIsValidNumber(macdSnapshot.mainCurrent) &&
                              MathIsValidNumber(macdSnapshot.mainPrevious) &&
                              MathIsValidNumber(macdSnapshot.signalCurrent) &&
                              MathIsValidNumber(macdSnapshot.signalPrevious));

  if (!hasNewRsiBar && !hasNewMacdBar)
    return;

  ENUM_MACD_CROSS_DIRECTION   observedCross = MACD_CROSS_NONE;
  ENUM_MACD_CROSS_SKIP_REASON crossSkipReason = MACD_SKIP_NONE;
  const ENUM_PENDING_SIGNAL   pendingAtCross = m_pendingSignal;
  datetime                    observedMacdBarOpen = 0;
  ENUM_MACD_RELATION_STATE    macdState = MACD_STATE_UNKNOWN;
  double                      macdMainPrevious = 0.0;
  double                      macdSignalPrevious = 0.0;
  double                      macdMainCurrent = 0.0;
  double                      macdSignalCurrent = 0.0;

  if (hasNewMacdBar)
  {
    m_lastProcessedMacdBar = macdSnapshot.barOpenTime;
    observedMacdBarOpen    = macdSnapshot.barOpenTime;
    macdMainPrevious       = macdSnapshot.mainPrevious;
    macdSignalPrevious     = macdSnapshot.signalPrevious;
    macdMainCurrent        = macdSnapshot.mainCurrent;
    macdSignalCurrent      = macdSnapshot.signalCurrent;

    const bool goldenCross = (macdSnapshot.mainPrevious <= macdSnapshot.signalPrevious &&
                              macdSnapshot.mainCurrent > macdSnapshot.signalCurrent);
    const bool deathCross = (macdSnapshot.mainPrevious >= macdSnapshot.signalPrevious &&
                             macdSnapshot.mainCurrent < macdSnapshot.signalCurrent);
    const bool armedBeforeCurrentBar = (m_signalArmedClose > 0 &&
                                        m_signalArmedClose < macdSnapshot.barCloseTime);

    if (goldenCross)
    {
      observedCross = MACD_CROSS_GOLDEN;
      macdState     = MACD_STATE_GOLDEN_CROSS;
    }
    else if (deathCross)
    {
      observedCross = MACD_CROSS_DEATH;
      macdState     = MACD_STATE_DEATH_CROSS;
    }
    else if (macdSnapshot.mainCurrent > macdSnapshot.signalCurrent)
    {
      macdState = MACD_STATE_BULLISH_CONTINUATION;
    }
    else if (macdSnapshot.mainCurrent < macdSnapshot.signalCurrent)
    {
      macdState = MACD_STATE_BEARISH_CONTINUATION;
    }
    else
    {
      macdState = MACD_STATE_NEUTRAL;
    }

    const bool longSignal = (armedBeforeCurrentBar &&
                             m_pendingSignal == PENDING_SIGNAL_LONG &&
                             m_currentRsiZone != RSI_ZONE_OVERBOUGHT &&
                             goldenCross);
    const bool shortSignal = (armedBeforeCurrentBar &&
                              m_pendingSignal == PENDING_SIGNAL_SHORT &&
                              m_currentRsiZone != RSI_ZONE_OVERSOLD &&
                              deathCross);

    if (longSignal || shortSignal)
    {
      const bool fromSlReentry = m_armedBySlReentry;
      ResetPendingSignal();
      outcome.signal               = (longSignal ? ENTRY_SIGNAL_BUY : ENTRY_SIGNAL_SELL);
      outcome.signalBarOpenTime    = macdSnapshot.barOpenTime;
      outcome.rsiBarOpenTime       = m_currentRsiBarOpen;
      outcome.rsiValue             = m_currentRsiValue;
      outcome.previousRsiZone      = previousZone;
      outcome.currentRsiZone       = m_currentRsiZone;
      outcome.rsiZoneChanged       = rsiZoneChanged;
      outcome.newlyArmedDirection  = PENDING_SIGNAL_NONE;
      outcome.observedMacdCross    = observedCross;
      outcome.crossSkipReason      = MACD_SKIP_NONE;
      outcome.pendingSignalAtCross = pendingAtCross;
      outcome.hasMacdBarUpdate     = true;
      outcome.macdState            = macdState;
      outcome.macdMainPrevious     = macdMainPrevious;
      outcome.macdSignalPrevious   = macdSignalPrevious;
      outcome.macdMainCurrent      = macdMainCurrent;
      outcome.macdSignalCurrent    = macdSignalCurrent;
      outcome.triggeredBySlReentry = fromSlReentry;
      return;
    }

    if (observedCross != MACD_CROSS_NONE)
    {
      crossSkipReason = ClassifyCrossSkipReason(observedCross,
                                                m_pendingSignal,
                                                armedBeforeCurrentBar,
                                                m_currentRsiZone);
    }
  }

  ENUM_PENDING_SIGNAL newlyArmed = PENDING_SIGNAL_NONE;
  if (hasNewRsiBar)
  {
    if (m_currentRsiZone == RSI_ZONE_OVERSOLD)
    {
      if (m_pendingSignal != PENDING_SIGNAL_LONG)
      {
        m_pendingSignal      = PENDING_SIGNAL_LONG;
        m_signalArmedBarOpen = rsiSnapshot.barOpenTime;
        m_signalArmedClose   = rsiSnapshot.barCloseTime;
        m_armedBySlReentry   = false;
        newlyArmed           = PENDING_SIGNAL_LONG;
      }
      else if (m_armedBySlReentry)
      {
        // 止损重入等待期间若出现新的 RSI 超卖，升级为新一轮 RSI 信号（重置重入计数语义）
        m_armedBySlReentry = false;
      }
    }
    else if (m_currentRsiZone == RSI_ZONE_OVERBOUGHT)
    {
      if (m_pendingSignal != PENDING_SIGNAL_SHORT)
      {
        m_pendingSignal      = PENDING_SIGNAL_SHORT;
        m_signalArmedBarOpen = rsiSnapshot.barOpenTime;
        m_signalArmedClose   = rsiSnapshot.barCloseTime;
        m_armedBySlReentry   = false;
        newlyArmed           = PENDING_SIGNAL_SHORT;
      }
      else if (m_armedBySlReentry)
      {
        m_armedBySlReentry = false;
      }
    }
  }

  outcome.signal               = ENTRY_SIGNAL_NONE;
  outcome.signalBarOpenTime    = observedMacdBarOpen;
  outcome.rsiBarOpenTime       = m_currentRsiBarOpen;
  outcome.rsiValue             = m_currentRsiValue;
  outcome.previousRsiZone      = previousZone;
  outcome.currentRsiZone       = m_currentRsiZone;
  outcome.rsiZoneChanged       = rsiZoneChanged;
  outcome.newlyArmedDirection  = newlyArmed;
  outcome.observedMacdCross    = observedCross;
  outcome.crossSkipReason      = crossSkipReason;
  outcome.pendingSignalAtCross = pendingAtCross;
  outcome.hasMacdBarUpdate     = hasNewMacdBar;
  outcome.macdState            = macdState;
  outcome.macdMainPrevious     = macdMainPrevious;
  outcome.macdSignalPrevious   = macdSignalPrevious;
  outcome.macdMainCurrent      = macdMainCurrent;
  outcome.macdSignalCurrent    = macdSignalCurrent;
}

#endif // __RSI_MACD_CROSS_ENGINE_MQH__
//+------------------------------------------------------------------+
