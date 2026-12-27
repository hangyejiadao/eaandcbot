//+------------------------------------------------------------------+
//|                                          RsiMacdCrossModels.mqh  |
//|                                              Hang                |
//| RSI + MACD 交叉策略核心模型、配置校验、执行保护与日志格式化模块   |
//|                                                                  |
//| 同步自 cBot MacdRsiCrossBot.Core（StrategyModels / ExecutionGuard|
//| / StrategyLogFormatter / TimeFrameDuration）。                   |
//+------------------------------------------------------------------+
#ifndef __RSI_MACD_CROSS_MODELS_MQH__
#define __RSI_MACD_CROSS_MODELS_MQH__

#include "RsiZoneJudge.mqh"

//--- 等待中的交叉方向
enum ENUM_PENDING_SIGNAL
{
  PENDING_SIGNAL_NONE  = 0, // 无等待信号
  PENDING_SIGNAL_LONG  = 1, // 已超卖，等待后续 MACD 金叉做多
  PENDING_SIGNAL_SHORT = 2  // 已超买，等待后续 MACD 死叉做空
};

//--- 策略引擎输出的入场动作类型
enum ENUM_ENTRY_SIGNAL
{
  ENTRY_SIGNAL_NONE = 0, // 本轮无入场信号
  ENTRY_SIGNAL_BUY  = 1, // 满足“RSI 超卖在前 + 后续 MACD 金叉”做多条件
  ENTRY_SIGNAL_SELL = 2  // 满足“RSI 超买在前 + 后续 MACD 死叉”做空条件
};

//--- 已收盘 MACD K 线上观测到的交叉方向
enum ENUM_MACD_CROSS_DIRECTION
{
  MACD_CROSS_NONE   = 0, // 未发生金叉或死叉
  MACD_CROSS_GOLDEN = 1, // MACD 主线上穿信号线（金叉）
  MACD_CROSS_DEATH  = 2  // MACD 主线下穿信号线（死叉）
};

//--- 已收盘 MACD 主线与信号线相对状态（区分新交叉与交叉延续）
enum ENUM_MACD_RELATION_STATE
{
  MACD_STATE_UNKNOWN              = 0, // 尚未计算或数据不可用
  MACD_STATE_GOLDEN_CROSS         = 1, // 本根已收盘柱新形成金叉
  MACD_STATE_DEATH_CROSS          = 2, // 本根已收盘柱新形成死叉
  MACD_STATE_BULLISH_CONTINUATION = 3, // 金叉延续（主线持续高于信号线）
  MACD_STATE_BEARISH_CONTINUATION = 4, // 死叉延续（主线持续低于信号线）
  MACD_STATE_NEUTRAL              = 5  // 粘合（主线等于信号线）
};

//--- 已收盘 MACD 发生交叉但未触发入场信号的原因
enum ENUM_MACD_CROSS_SKIP_REASON
{
  MACD_SKIP_NONE                       = 0, // 无跳过原因（未交叉或已触发信号）
  MACD_SKIP_NO_PENDING_SIGNAL          = 1, // 当前无等待中的 RSI 超卖/超买状态
  MACD_SKIP_PENDING_DIRECTION_MISMATCH = 2, // 等待方向与当前 MACD 交叉方向相反
  MACD_SKIP_ARMED_NOT_BEFORE_MACD_BAR  = 3, // RSI 登记收盘时间不早于本根 MACD 收盘时间
  MACD_SKIP_OPPOSITE_RSI_ZONE          = 4  // 最新已收盘 RSI 已反转至对侧极值区
};

//--- 仓位手数计算模式
enum ENUM_LOT_SIZING_MODE
{
  LOT_SIZING_FIXED        = 0, // 固定手数（直接使用 lotSize）
  LOT_SIZING_RISK_PERCENT = 1, // 按账户净值百分比风险定仓（保留 ATR 止损距离，动态缩/放手数）
  LOT_SIZING_RISK_MONEY   = 2  // 按单笔固定风险金额定仓（单位：账户货币，动态计算手数）
};

//--- 策略核心配置快照结构体
struct SRsiMacdCrossSettings
{
  int                rsiPeriod;               // RSI 计算周期（单位：根）
  ENUM_APPLIED_PRICE rsiAppliedPrice;         // RSI 计算价格口径
  double             oversoldLevel;           // RSI 超卖阈值（0 < 超卖 < 超买 < 100）
  double             overboughtLevel;         // RSI 超买阈值（0 < 超卖 < 超买 < 100）
  ENUM_TIMEFRAMES    macdTimeframe;           // MACD 应用时间周期（PERIOD_CURRENT 表示当前图表周期）
  int                macdFastPeriod;          // MACD 快线周期（单位：根，须小于慢线周期）
  int                macdSlowPeriod;          // MACD 慢线周期（单位：根，须大于快线周期）
  int                macdSignalPeriod;        // MACD 信号线周期（单位：根）
  ENUM_APPLIED_PRICE macdAppliedPrice;        // MACD 计算价格口径
  ENUM_LOT_SIZING_MODE lotSizingMode;         // 仓位手数计算模式（固定手数 / 净值百分比风险 / 固定风险金额）
  double               lotSize;               // 固定手数模式下的每次交易手数（单位：手）
  double               riskPercent;           // 净值百分比风险模式下的单笔风险比例（单位：%）
  double               riskMoney;             // 固定风险金额模式下的单笔风险金额（单位：账户货币）
  double               maxLotSize;            // 动态定仓允许的最大手数上限（单位：手，0=仅受品种上限约束）
  int                  maxPositions;          // 同品种本 EA 允许的最大同时持仓数（单位：笔）
  int                deviationPoints;         // 最大允许滑点（单位：点）
  ulong              magicNumber;             // EA 持仓识别魔术号
  bool               enableTrading;           // 是否允许发送实际交易请求
  bool               useAtrStopLoss;          // 是否启用 ATR 止损（启用实际下单时强制为 true）
  double             atrStopMultiplier;       // ATR 止损距离倍数（单位：ATR 倍数）
  double             maxStopLossPerLot;       // 单笔最大止损上限（单位：账户货币/手，0=不限制）
  bool               useAtrTakeProfit;        // 是否启用 ATR 止盈
  double             atrTakeProfitMultiplier; // ATR 止盈距离倍数（单位：ATR 倍数）
  int                atrPeriod;               // ATR 计算周期（单位：根）
  bool               useTrailingStop;         // 是否启用三档分档移动止损
  double             trailTrigger1;           // 第一档触发金额（单位：账户货币/手）
  double             trailLock1;              // 第一档锁利金额（单位：账户货币/手）
  double             trailTrigger2;           // 第二档触发金额（单位：账户货币/手）
  double             trailLock2;              // 第二档锁利金额（单位：账户货币/手）
  double             trailTrigger3;           // 第三档触发金额（单位：账户货币/手）
  double             trailLock3;              // 第三档锁利金额（单位：账户货币/手）
  bool               enableSlReentry;         // 是否启用止损后同向 MACD 再次交叉重入
  int                maxSlReentries;          // 单轮止损后最大连续重入次数（单位：次，0=不限制）

  /// @brief 将配置字段重置为与 MacdRsiCrossBot 一致的默认安全值。
  void ResetDefaults()
  {
    rsiPeriod               = 14;
    rsiAppliedPrice         = PRICE_CLOSE;
    oversoldLevel           = 30.0;
    overboughtLevel         = 70.0;
    macdTimeframe           = PERIOD_M30;
    macdFastPeriod          = 12;
    macdSlowPeriod          = 26;
    macdSignalPeriod        = 9;
    macdAppliedPrice        = PRICE_CLOSE;
    lotSizingMode           = LOT_SIZING_RISK_PERCENT;
    lotSize                 = 0.10;
    riskPercent             = 2.0;
    riskMoney               = 200.0;
    maxLotSize              = 1.00;
    maxPositions            = 1;
    deviationPoints         = 20;
    magicNumber             = 20261114;
    enableTrading           = true;
    useAtrStopLoss          = true;
    atrStopMultiplier       = 1.5;
    maxStopLossPerLot       = 3000.0;
    useAtrTakeProfit        = true;
    atrTakeProfitMultiplier = 3.0;
    atrPeriod               = 14;
    useTrailingStop         = false;
    trailTrigger1           = 1000.0;
    trailLock1              = 100.0;
    trailTrigger2           = 1500.0;
    trailLock2              = 500.0;
    trailTrigger3           = 2000.0;
    trailLock3              = 600.0;
    enableSlReentry         = true;
    maxSlReentries          = 0;
  }

  /// @brief 校验全部策略与风控参数是否处于合法边界内。
  /// @param errorMessage 校验失败时输出具体中文错误原因；成功时为空字符串。
  /// @return 全部参数合法时返回 true，否则返回 false。
  bool Validate(string &errorMessage) const
  {
    if (rsiPeriod <= 0)
    {
      errorMessage = "参数错误：RSI 周期必须大于 0。";
      return false;
    }
    if (!MathIsValidNumber(oversoldLevel) || !MathIsValidNumber(overboughtLevel) ||
        oversoldLevel <= 0.0 || overboughtLevel >= 100.0 || oversoldLevel >= overboughtLevel)
    {
      errorMessage = "参数错误：RSI 阈值必须满足 0 < 超卖阈值 < 超买阈值 < 100。";
      return false;
    }
    if (macdFastPeriod <= 0 || macdSlowPeriod <= 0 || macdSignalPeriod <= 0 ||
        macdFastPeriod >= macdSlowPeriod)
    {
      errorMessage = "参数错误：MACD 周期必须满足 0 < 快线周期 < 慢线周期，且信号线周期 > 0。";
      return false;
    }
    if (lotSizingMode == LOT_SIZING_FIXED)
    {
      if (!MathIsValidNumber(lotSize) || lotSize <= 0.0)
      {
        errorMessage = "参数错误：固定手数模式下，每次交易手数必须大于 0。";
        return false;
      }
    }
    else if (lotSizingMode == LOT_SIZING_RISK_PERCENT)
    {
      if (!MathIsValidNumber(riskPercent) || riskPercent <= 0.0 || riskPercent > 50.0)
      {
        errorMessage = "参数错误：净值百分比风险模式下，单笔风险比例必须满足 0 < 比例 <= 50%。";
        return false;
      }
      if (!useAtrStopLoss)
      {
        errorMessage = "风控拦截：启用动态风险定仓时必须开启 ATR 止损。";
        return false;
      }
    }
    else if (lotSizingMode == LOT_SIZING_RISK_MONEY)
    {
      if (!MathIsValidNumber(riskMoney) || riskMoney <= 0.0)
      {
        errorMessage = "参数错误：固定风险金额模式下，单笔风险金额必须大于 0。";
        return false;
      }
      if (!useAtrStopLoss)
      {
        errorMessage = "风控拦截：启用动态风险定仓时必须开启 ATR 止损。";
        return false;
      }
    }
    if (!MathIsValidNumber(maxLotSize) || maxLotSize < 0.0)
    {
      errorMessage = "参数错误：动态定仓最大手数上限不能小于 0（0=不额外限制）。";
      return false;
    }
    if (maxPositions < 1)
    {
      errorMessage = "参数错误：最大同时持仓数必须大于等于 1。";
      return false;
    }
    if (deviationPoints < 0)
    {
      errorMessage = "参数错误：最大滑点不能小于 0。";
      return false;
    }
    if (magicNumber == 0)
    {
      errorMessage = "参数错误：魔术号必须大于 0。";
      return false;
    }
    if (enableTrading && !useAtrStopLoss)
    {
      errorMessage = "风控拦截：启用实际下单时必须开启 ATR 止损，禁止无止损裸单。";
      return false;
    }
    if ((useAtrStopLoss || useAtrTakeProfit) && atrPeriod <= 0)
    {
      errorMessage = "参数错误：启用 ATR 止盈或止损时，ATR 周期必须大于 0。";
      return false;
    }
    if (useAtrStopLoss && (!MathIsValidNumber(atrStopMultiplier) || atrStopMultiplier <= 0.0))
    {
      errorMessage = "参数错误：ATR 止损倍数必须大于 0。";
      return false;
    }
    if (!MathIsValidNumber(maxStopLossPerLot) || maxStopLossPerLot < 0.0)
    {
      errorMessage = "参数错误：单笔最大止损上限（每手账户货币）不能小于 0。";
      return false;
    }
    if (useAtrTakeProfit && (!MathIsValidNumber(atrTakeProfitMultiplier) || atrTakeProfitMultiplier <= 0.0))
    {
      errorMessage = "参数错误：ATR 止盈倍数必须大于 0。";
      return false;
    }
    if (useTrailingStop)
    {
      if (!MathIsValidNumber(trailTrigger1) || !MathIsValidNumber(trailTrigger2) || !MathIsValidNumber(trailTrigger3) ||
          !MathIsValidNumber(trailLock1) || !MathIsValidNumber(trailLock2) || !MathIsValidNumber(trailLock3))
      {
        errorMessage = "移动止损参数错误：所有触发与锁利金额必须为有效数值。";
        return false;
      }
      if (trailTrigger1 <= 0.0 || trailTrigger2 <= trailTrigger1 || trailTrigger3 <= trailTrigger2)
      {
        errorMessage = "移动止损参数错误：三档触发金额必须严格递增且均大于 0。";
        return false;
      }
      if (trailLock1 < 0.0 || trailLock2 < trailLock1 || trailLock3 < trailLock2)
      {
        errorMessage = "移动止损参数错误：三档锁利金额不能为负，且必须逐档递增。";
        return false;
      }
      if (trailLock1 >= trailTrigger1 || trailLock2 >= trailTrigger2 || trailLock3 >= trailTrigger3)
      {
        errorMessage = "移动止损参数错误：每档锁利金额必须小于对应档位触发金额。";
        return false;
      }
    }
    if (maxSlReentries < 0)
    {
      errorMessage = "参数错误：止损后最大连续重入次数不能小于 0（0=不限制）。";
      return false;
    }

    errorMessage = "";
    return true;
  }
};

//--- 图表周期已收盘 K 线的 RSI 数据快照
struct SClosedRsiBarSnapshot
{
  bool     isAvailable;  // 快照数据是否完整有效
  datetime barOpenTime;  // 已收盘图表 K 线开盘时间（单位：服务器时间秒）
  datetime barCloseTime; // 已收盘图表 K 线理论收盘时间（单位：服务器时间秒）
  double   rsiValue;     // 已收盘图表 K 线的 RSI 数值

  /// @brief 重置为数据不可用的空快照。
  void Reset()
  {
    isAvailable  = false;
    barOpenTime  = 0;
    barCloseTime = 0;
    rsiValue     = 0.0;
  }
};

//--- MACD 应用周期已收盘 K 线（shift 与 shift+1）的数据快照
struct SClosedMacdBarSnapshot
{
  bool     isAvailable;    // 快照数据是否完整有效
  datetime barOpenTime;    // 已收盘 MACD K 线开盘时间（单位：服务器时间秒）
  datetime barCloseTime;   // 已收盘 MACD K 线理论收盘时间（单位：服务器时间秒）
  double   mainCurrent;    // 当前已收盘柱（shift）的 MACD 主线（缓冲区 0=MAIN_LINE）
  double   mainPrevious;   // 前一根已收盘柱（shift+1）的 MACD 主线（缓冲区 0=MAIN_LINE）
  double   signalCurrent;  // 当前已收盘柱（shift）的 MACD 信号线（缓冲区 1=SIGNAL_LINE）
  double   signalPrevious; // 前一根已收盘柱（shift+1）的 MACD 信号线（缓冲区 1=SIGNAL_LINE）

  /// @brief 重置为数据不可用的空快照。
  void Reset()
  {
    isAvailable    = false;
    barOpenTime    = 0;
    barCloseTime   = 0;
    mainCurrent    = 0.0;
    mainPrevious   = 0.0;
    signalCurrent  = 0.0;
    signalPrevious = 0.0;
  }
};

//--- 单轮已收盘状态评估结果，供协调层记录日志与触发交易
struct SEvaluationOutcome
{
  ENUM_ENTRY_SIGNAL           signal;               // 本次触发的入场信号类型
  datetime                    signalBarOpenTime;    // 触发 MACD 交叉的 K 线开盘时间（单位：秒）
  datetime                    rsiBarOpenTime;       // 最新已处理图表 K 线开盘时间（单位：秒）
  double                      rsiValue;             // 当前已收盘 RSI 数值
  ENUM_RSI_ZONE               previousRsiZone;      // 区域切换前的 RSI 区域
  ENUM_RSI_ZONE               currentRsiZone;       // 当前已收盘 RSI 区域
  bool                        rsiZoneChanged;       // 本轮是否发生了 RSI 区域变化
  ENUM_PENDING_SIGNAL         newlyArmedDirection;  // 本轮新登记的等待方向
  ENUM_MACD_CROSS_DIRECTION   observedMacdCross;    // 本轮已收盘 MACD 观测到的交叉方向
  ENUM_MACD_CROSS_SKIP_REASON crossSkipReason;      // MACD 发生交叉但未触发开仓的具体原因
  ENUM_PENDING_SIGNAL         pendingSignalAtCross; // 检查 MACD 交叉时状态机当前的等待方向
  bool                        hasMacdBarUpdate;     // 本轮是否处理了新的已收盘 MACD K 线
  ENUM_MACD_RELATION_STATE    macdState;            // 本根已收盘 MACD K 线的金叉/死叉/延续状态
  double                      macdMainPrevious;     // 前一根已收盘 MACD 主线数值
  double                      macdSignalPrevious;   // 前一根已收盘 MACD 信号线数值
  double                      macdMainCurrent;      // 当前已收盘 MACD 主线数值
  double                      macdSignalCurrent;    // 当前已收盘 MACD 信号线数值
  bool                        triggeredBySlReentry; // 本次入场信号是否由“止损后同向交叉重入”触发

  /// @brief 重置为无活动、无信号的空评估结果。
  void Reset()
  {
    signal               = ENTRY_SIGNAL_NONE;
    signalBarOpenTime    = 0;
    rsiBarOpenTime       = 0;
    rsiValue             = 0.0;
    previousRsiZone      = RSI_ZONE_UNKNOWN;
    currentRsiZone       = RSI_ZONE_UNKNOWN;
    rsiZoneChanged       = false;
    newlyArmedDirection  = PENDING_SIGNAL_NONE;
    observedMacdCross    = MACD_CROSS_NONE;
    crossSkipReason      = MACD_SKIP_NONE;
    pendingSignalAtCross = PENDING_SIGNAL_NONE;
    hasMacdBarUpdate     = false;
    macdState            = MACD_STATE_UNKNOWN;
    macdMainPrevious     = 0.0;
    macdSignalPrevious   = 0.0;
    macdMainCurrent      = 0.0;
    macdSignalCurrent    = 0.0;
    triggeredBySlReentry = false;
  }

  /// @brief 判断本轮评估是否包含任意可观测事件（信号、区域切换、新登记等待或新已收盘 MACD 状态）。
  /// @return 存在任意活动时返回 true，否则返回 false。
  bool HasActivity() const
  {
    return (signal != ENTRY_SIGNAL_NONE ||
            rsiZoneChanged ||
            newlyArmedDirection != PENDING_SIGNAL_NONE ||
            observedMacdCross != MACD_CROSS_NONE ||
            hasMacdBarUpdate);
  }
};

//+------------------------------------------------------------------+
//| 交易执行异常保护状态机（对齐 cBot ExecutionGuard）               |
//+------------------------------------------------------------------+
class CExecutionGuard
{
private:
  int  m_maxConsecutiveFailures; // 连续下单失败触发锁定的次数上限（单位：次）
  int  m_consecutiveFailures;    // 当前累计连续下单失败次数（单位：次）
  bool m_isLocked;               // 当前是否已锁定新开仓

public:
  /// @brief 构造函数，默认连续失败锁定阈值为 3 次，初始未锁定。
  CExecutionGuard()
  {
    m_maxConsecutiveFailures = 3;
    m_consecutiveFailures    = 0;
    m_isLocked               = false;
  }

  /// @brief 初始化连续失败锁定阈值并重置运行状态。
  /// @param maxConsecutiveFailures 连续下单失败触发锁定的次数上限（单位：次，须 >= 1）。
  /// @return 参数合法时返回 true，否则返回 false。
  bool Init(const int maxConsecutiveFailures = 3)
  {
    if (maxConsecutiveFailures < 1)
      return false;

    m_maxConsecutiveFailures = maxConsecutiveFailures;
    Reset();
    return true;
  }

  /// @brief 返回连续下单失败触发锁定的次数上限（单位：次）。
  /// @return 连续失败锁定阈值。
  int MaxConsecutiveFailures() const { return m_maxConsecutiveFailures; }

  /// @brief 返回当前累计连续下单失败次数（单位：次）。
  /// @return 连续失败次数。
  int ConsecutiveFailures() const { return m_consecutiveFailures; }

  /// @brief 返回当前是否已触发执行保护并锁定新开仓。
  /// @return 已锁定时返回 true，否则返回 false。
  bool IsLocked() const { return m_isLocked; }

  /// @brief 记录一次下单成功，并将连续失败计数清零。
  void RecordSuccess()
  {
    m_consecutiveFailures = 0;
  }

  /// @brief 记录一次下单失败，并在达到阈值时锁定新开仓。
  /// @return 若本次失败导致新触发锁定则返回 true，否则返回 false。
  bool RecordFailure()
  {
    const bool wasLocked = m_isLocked;
    m_consecutiveFailures++;
    if (m_consecutiveFailures >= m_maxConsecutiveFailures)
    {
      m_isLocked = true;
      return (!wasLocked);
    }
    return false;
  }

  /// @brief 因严重交易错误立即锁定新开仓。
  void Lock()
  {
    m_isLocked = true;
  }

  /// @brief 重置连续失败计数并解除执行保护锁定。
  void Reset()
  {
    m_consecutiveFailures = 0;
    m_isLocked            = false;
  }
};

/// @brief 计算指定周期某根 K 线的理论收盘时间（月线按自然月推进，其余周期按 PeriodSeconds 推进）。
/// @param barOpenTime K 线开盘时间（单位：服务器时间秒）。
/// @param timeframe K 线所属时间周期（PERIOD_CURRENT 映射为当前图表周期 _Period）。
/// @return 对应 K 线的理论收盘时间（单位：服务器时间秒）；开盘时间无效时返回 0。
datetime CalculateBarCloseTime(const datetime barOpenTime,
                               const ENUM_TIMEFRAMES timeframe)
{
  if (barOpenTime <= 0)
    return 0;

  const ENUM_TIMEFRAMES resolvedTf = (timeframe == PERIOD_CURRENT ? _Period : timeframe);
  if (resolvedTf == PERIOD_MN1)
  {
    MqlDateTime dt;
    TimeToStruct(barOpenTime, dt);
    dt.day  = 1;
    dt.hour = 0;
    dt.min  = 0;
    dt.sec  = 0;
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

/// @brief 将 RSI 区域枚举转换为中文日志描述。
/// @param zone 待格式化的 RSI 区域枚举。
/// @return 对应的中文区域名称（“超卖”、“中性”、“超买”或“未判断”）。
string FormatRsiZoneName(const ENUM_RSI_ZONE zone)
{
  switch (zone)
  {
    case RSI_ZONE_OVERSOLD:
      return "超卖";
    case RSI_ZONE_NEUTRAL:
      return "中性";
    case RSI_ZONE_OVERBOUGHT:
      return "超买";
    default:
      return "未判断";
  }
}

/// @brief 将等待信号方向枚举转换为可读文本，便于与 cBot 日志一致排查。
/// @param direction 待格式化的等待信号方向枚举。
/// @return “Long”、“Short”或“None”。
string FormatPendingSignalName(const ENUM_PENDING_SIGNAL direction)
{
  switch (direction)
  {
    case PENDING_SIGNAL_LONG:
      return "Long(等金叉做多)";
    case PENDING_SIGNAL_SHORT:
      return "Short(等死叉做空)";
    default:
      return "None";
  }
}

/// @brief 将 MACD 交叉方向枚举转换为中文描述。
/// @param direction 待格式化的 MACD 交叉方向枚举。
/// @return “金叉”、“死叉”或“无”。
string FormatMacdCrossDirection(const ENUM_MACD_CROSS_DIRECTION direction)
{
  switch (direction)
  {
    case MACD_CROSS_GOLDEN:
      return "金叉";
    case MACD_CROSS_DEATH:
      return "死叉";
    default:
      return "无";
  }
}

/// @brief 将已收盘 MACD 相对状态枚举转换为中文描述，明确区分新交叉与延续状态。
/// @param state 待格式化的 MACD 状态枚举。
/// @return 对应的中文状态说明。
string FormatMacdRelationState(const ENUM_MACD_RELATION_STATE state)
{
  switch (state)
  {
    case MACD_STATE_GOLDEN_CROSS:
      return "金叉(新交叉)";
    case MACD_STATE_DEATH_CROSS:
      return "死叉(新交叉)";
    case MACD_STATE_BULLISH_CONTINUATION:
      return "金叉延续(主线>信号线)";
    case MACD_STATE_BEARISH_CONTINUATION:
      return "死叉延续(主线<信号线)";
    case MACD_STATE_NEUTRAL:
      return "粘合(主线=信号线)";
    default:
      return "未知";
  }
}

/// @brief 将 MACD 交叉未触发开仓的原因枚举转换为便于排查的中文说明。
/// @param reason 未触发开仓的原因枚举。
/// @return 对应的中文原因描述。
string FormatMacdCrossSkipReason(const ENUM_MACD_CROSS_SKIP_REASON reason)
{
  switch (reason)
  {
    case MACD_SKIP_NO_PENDING_SIGNAL:
      return "当前无等待中的RSI超卖/超买状态";
    case MACD_SKIP_PENDING_DIRECTION_MISMATCH:
      return "等待方向与当前MACD交叉方向相反";
    case MACD_SKIP_ARMED_NOT_BEFORE_MACD_BAR:
      return "RSI登记收盘时间不早于本根MACD收盘时间";
    case MACD_SKIP_OPPOSITE_RSI_ZONE:
      return "最新已收盘RSI已反转至对侧极值区";
    default:
      return "未知";
  }
}

/// @brief 将仓位手数计算模式枚举转换为中文名称。
/// @param mode 仓位计算模式枚举。
/// @return 对应的中文模式描述。
string FormatLotSizingMode(const ENUM_LOT_SIZING_MODE mode)
{
  switch (mode)
  {
    case LOT_SIZING_RISK_PERCENT:
      return "净值百分比风险";
    case LOT_SIZING_RISK_MONEY:
      return "固定风险金额";
    default:
      return "固定手数";
  }
}

/// @brief 将服务器时间戳格式化为日期+分钟字符串；无效时间返回“无”。
/// @param barTime 待格式化的 K 线时间戳（单位：服务器时间秒）。
/// @return 格式化后的时间文本或“无”。
string FormatBarTimeText(const datetime barTime)
{
  if (barTime <= 0)
    return "无";
  return TimeToString(barTime, TIME_DATE | TIME_MINUTES);
}

#endif // __RSI_MACD_CROSS_MODELS_MQH__
//+------------------------------------------------------------------+
