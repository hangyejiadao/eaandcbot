//+------------------------------------------------------------------+
//|                                                   RsiZoneJudge.mqh |
//|                                              Hang                 |
//| RSI 超卖/超买判断类                                               |
//|                                                                  |
//| 职责：管理 RSI 指标句柄，在已收盘 K 线上判断区域，并输出图表状态。 |
//| 本类不包含任何交易操作。                                           |
//+------------------------------------------------------------------+
#ifndef __RSI_ZONE_JUDGE_MQH__
#define __RSI_ZONE_JUDGE_MQH__

//--- RSI 区域
enum ENUM_RSI_ZONE
{
  RSI_ZONE_UNKNOWN = 0,   // 未判断
  RSI_ZONE_OVERSOLD = 1,  // 超卖
  RSI_ZONE_NEUTRAL = 2,   // 中性
  RSI_ZONE_OVERBOUGHT = 3 // 超买
};

//+------------------------------------------------------------------+
//| RSI 超卖/超买判断类                                               |
//+------------------------------------------------------------------+
class CRsiZoneJudge
{
private:
  int m_rsiHandle;                   // RSI 指标句柄
  int m_rsiPeriod;                   // RSI 计算周期（根）
  ENUM_APPLIED_PRICE m_appliedPrice; // RSI 计算价格类型
  double m_oversoldLevel;            // 超卖判断阈值
  double m_overboughtLevel;          // 超买判断阈值
  datetime m_lastProcessedBar;       // 最近一次已处理的收盘 K 线时间
  datetime m_currentBarTime;         // 当前已处理 K 线的时间
  ENUM_RSI_ZONE m_currentZone;       // 当前已处理 K 线的 RSI 区域
  ENUM_RSI_ZONE m_lastZone;          // 最近一次判断出的 RSI 区域
  double m_lastRsiValue;             // 最近一次读取的已收盘 RSI 数值
  bool m_hasLastZone;                // 是否已完成过至少一次区域判断

  void ResetState();                                     // 重置判断状态
  string ZoneName(const ENUM_RSI_ZONE zone);             // 返回区域中文名称
  ENUM_RSI_ZONE DetermineRsiZone(const double rsiValue); // 根据数值判断区域

public:
  /// @brief 构造函数，初始化全部 RSI 指标句柄与运行状态为默认值。
  CRsiZoneJudge();

  /// @brief 校验参数并创建当前品种、当前图表周期的 RSI 指标句柄；重入时先释放旧句柄。
  /// @param rsiPeriod RSI 计算周期（单位：根）。
  /// @param appliedPrice RSI 计算价格类型。
  /// @param oversoldLevel RSI 超卖阈值（0 < 超卖 < 超买 < 100）。
  /// @param overboughtLevel RSI 超买阈值（0 < 超卖 < 超买 < 100）。
  /// @return 初始化成功返回 INIT_SUCCEEDED；参数非法返回 INIT_PARAMETERS_INCORRECT；句柄创建失败返回 INIT_FAILED。
  int Init(const int rsiPeriod,
           const ENUM_APPLIED_PRICE appliedPrice,
           const double oversoldLevel,
           const double overboughtLevel);

  /// @brief 读取当前品种、当前图表周期最近一根已收盘 K 线（shift=1）的开盘时间与 RSI 数值（缓冲区 0）。
  /// @param barTime 输出已收盘图表 K 线开盘时间（单位：服务器时间秒）。
  /// @param rsiValue 输出已收盘图表 K 线的 RSI 数值。
  /// @return 句柄有效、已计算柱数充足、数据完整且数值有效时返回 true，否则返回 false。
  bool ReadLatestClosedRsi(datetime &barTime,
                           double &rsiValue);

  /// @brief 更新图表左上角状态说明文字（支持展示 MACD 周期、等待方向与执行锁定状态）。
  /// @param barTime 判断所用已收盘 K 线开盘时间（单位：服务器时间秒）。
  /// @param rsiValue 判断所用已收盘 RSI 数值。
  /// @param zone 判断结果对应的 RSI 区域。
  /// @param statusSuffix 可选的附加状态行（如 MACD 等待方向与执行保护状态）。
  void UpdateChartComment(const datetime barTime,
                          const double rsiValue,
                          const ENUM_RSI_ZONE zone,
                          const string statusSuffix = "");

  /// @brief 处理最新已收盘 K 线：读取 RSI 并判断区域；新 K 线成功处理时返回 true。
  /// @return 本次处理了新的已收盘 K 线时返回 true，否则返回 false。
  bool ProcessNewClosedBar();

  /// @brief 返回最近处理 K 线对应的 RSI 区域。
  /// @return 当前 RSI 区域枚举。
  ENUM_RSI_ZONE CurrentZone();

  /// @brief 返回最近处理 K 线对应的已收盘 RSI 数值。
  /// @return 当前已收盘 RSI 数值。
  double CurrentRsiValue();

  /// @brief 返回最近处理 K 线的开盘时间（单位：服务器时间秒）。
  /// @return 当前已处理 K 线开盘时间。
  datetime CurrentBarTime();

  /// @brief 释放 RSI 指标句柄并清理图表状态显示。
  void Deinit();
};

//+------------------------------------------------------------------+
//| 构造函数：初始化所有成员变量                                     |
//+------------------------------------------------------------------+
CRsiZoneJudge::CRsiZoneJudge()
{
  m_rsiHandle = INVALID_HANDLE;  // 初始 RSI 句柄无效
  m_rsiPeriod = 0;               // 初始 RSI 周期为 0
  m_appliedPrice = PRICE_CLOSE;  // 初始计算价格类型为收盘价
  m_oversoldLevel = 0.0;         // 初始超卖阈值为 0
  m_overboughtLevel = 0.0;       // 初始超买阈值为 0
  m_lastProcessedBar = 0;        // 初始尚无已处理 K 线
  m_currentBarTime = 0;          // 初始当前 K 线时间为 0
  m_currentZone = RSI_ZONE_UNKNOWN; // 初始当前区域为未判断
  m_lastZone = RSI_ZONE_UNKNOWN; // 初始最近区域为未判断
  m_lastRsiValue = 0.0;          // 初始 RSI 数值为 0
  m_hasLastZone = false;         // 初始尚未完成区域判断
}

//+------------------------------------------------------------------+
//| 重置判断状态                                                     |
//+------------------------------------------------------------------+
void CRsiZoneJudge::ResetState()
{
  m_lastProcessedBar = 0;           // 清除最近处理 K 线时间
  m_currentBarTime = 0;             // 清除当前 K 线时间
  m_currentZone = RSI_ZONE_UNKNOWN; // 清除当前 RSI 区域
  m_lastZone = RSI_ZONE_UNKNOWN;    // 清除最近 RSI 区域
  m_lastRsiValue = 0.0;             // 清除最近 RSI 数值
  m_hasLastZone = false;            // 标记尚未完成区域判断
}

/// @brief 初始化 RSI 判断类：重建句柄前先释放旧句柄，并校验周期与阈值边界。
int CRsiZoneJudge::Init(const int rsiPeriod,
                        const ENUM_APPLIED_PRICE appliedPrice,
                        const double oversoldLevel,
                        const double overboughtLevel)
{
  Deinit();

  if (rsiPeriod <= 0)
  {
    Print("参数错误：RSI 周期必须大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (!MathIsValidNumber(oversoldLevel) || !MathIsValidNumber(overboughtLevel) ||
      oversoldLevel <= 0.0 || overboughtLevel >= 100.0 ||
      oversoldLevel >= overboughtLevel)
  {
    Print("参数错误：阈值必须满足 0 < 超卖阈值 < 超买阈值 < 100。");
    return INIT_PARAMETERS_INCORRECT;
  }

  m_rsiPeriod = rsiPeriod;
  m_appliedPrice = appliedPrice;
  m_oversoldLevel = oversoldLevel;
  m_overboughtLevel = overboughtLevel;

  ResetLastError();
  m_rsiHandle = iRSI(_Symbol, PERIOD_CURRENT, m_rsiPeriod, m_appliedPrice);
  if (m_rsiHandle == INVALID_HANDLE)
  {
    const int err = GetLastError();
    PrintFormat("创建 RSI 句柄失败：symbol=%s，timeframe=%s，错误码=%d",
                _Symbol, EnumToString(_Period), err);
    return INIT_FAILED;
  }

  ResetState();

  PrintFormat("RSI 判断初始化完成：周期=%d，超卖<=%.1f，超买>=%.1f。",
              m_rsiPeriod, m_oversoldLevel, m_overboughtLevel);
  return INIT_SUCCEEDED;
}

/// @brief 返回 RSI 区域对应的中文名称。
string CRsiZoneJudge::ZoneName(const ENUM_RSI_ZONE zone)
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

/// @brief 根据已收盘 RSI 数值判断所属区域。
ENUM_RSI_ZONE CRsiZoneJudge::DetermineRsiZone(const double rsiValue)
{
  if (rsiValue <= m_oversoldLevel)
    return RSI_ZONE_OVERSOLD;
  if (rsiValue >= m_overboughtLevel)
    return RSI_ZONE_OVERBOUGHT;
  return RSI_ZONE_NEUTRAL;
}

/// @brief 读取当前图表周期最近一根已收盘 K 线（shift=1）的开盘时间与 RSI 数值（缓冲区 0）。
bool CRsiZoneJudge::ReadLatestClosedRsi(datetime &barTime,
                                        double &rsiValue)
{
  barTime = 0;
  rsiValue = 0.0;

  if (m_rsiHandle == INVALID_HANDLE)
    return false;
  if (BarsCalculated(m_rsiHandle) < 2)
    return false;

  datetime closedTime[];
  if (CopyTime(_Symbol, PERIOD_CURRENT, 1, 1, closedTime) != 1 || closedTime[0] <= 0)
    return false;

  double rsiBuffer[];
  if (CopyBuffer(m_rsiHandle, 0, 1, 1, rsiBuffer) != 1)
    return false;

  if (!MathIsValidNumber(rsiBuffer[0]) || rsiBuffer[0] == EMPTY_VALUE)
    return false;

  barTime = closedTime[0];
  rsiValue = rsiBuffer[0];
  return true;
}

/// @brief 更新图表左上角状态说明文字，可附加 MACD 等待与执行保护状态。
void CRsiZoneJudge::UpdateChartComment(const datetime barTime,
                                       const double rsiValue,
                                       const ENUM_RSI_ZONE zone,
                                       const string statusSuffix)
{
  string text = StringFormat(
      "RSI(%d) 判断\n"
      "品种：%s  周期：%s\n"
      "判断K线：%s\n"
      "RSI：%.2f\n"
      "区域：%s  （超卖<=%.1f，超买>=%.1f）",
      m_rsiPeriod,
      _Symbol,
      EnumToString(_Period),
      (barTime > 0 ? TimeToString(barTime, TIME_DATE | TIME_MINUTES) : "无"),
      rsiValue,
      ZoneName(zone),
      m_oversoldLevel,
      m_overboughtLevel);

  if (StringLen(statusSuffix) > 0)
    text += "\n" + statusSuffix;

  Comment(text);
}

/// @brief 处理最新已收盘 K 线：读取 RSI 并判断区域；新 K 线成功处理时返回 true。
bool CRsiZoneJudge::ProcessNewClosedBar()
{
  datetime closedBarTime = 0;
  double rsi = 0.0;
  if (!ReadLatestClosedRsi(closedBarTime, rsi))
    return false;

  if (closedBarTime == m_lastProcessedBar)
    return false;

  const ENUM_RSI_ZONE zone = DetermineRsiZone(rsi);

  m_lastProcessedBar = closedBarTime;
  m_currentBarTime = closedBarTime;
  m_currentZone = zone;
  m_lastRsiValue = rsi;
  UpdateChartComment(closedBarTime, rsi, zone);

  if (!m_hasLastZone || zone != m_lastZone)
  {
    PrintFormat("RSI 区域变化：%s -> %s，RSI=%.2f，K线=%s。",
                ZoneName(m_lastZone),
                ZoneName(zone),
                rsi,
                TimeToString(closedBarTime, TIME_DATE | TIME_MINUTES));
  }

  m_lastZone = zone;
  m_hasLastZone = true;
  return true;
}

//+------------------------------------------------------------------+
//| 返回当前 RSI 区域                                                |
//+------------------------------------------------------------------+
ENUM_RSI_ZONE CRsiZoneJudge::CurrentZone()
{
  return m_currentZone; // 返回最近处理 K 线对应的区域
}

//+------------------------------------------------------------------+
//| 返回当前已收盘 RSI 数值                                          |
//+------------------------------------------------------------------+
double CRsiZoneJudge::CurrentRsiValue()
{
  return m_lastRsiValue; // 返回最近处理 K 线对应的 RSI 数值
}

//+------------------------------------------------------------------+
//| 返回当前已处理 K 线时间                                          |
//+------------------------------------------------------------------+
datetime CRsiZoneJudge::CurrentBarTime()
{
  return m_currentBarTime; // 返回最近处理 K 线的时间
}

//+------------------------------------------------------------------+
//| 释放 RSI 句柄并清理图表状态                                      |
//+------------------------------------------------------------------+
void CRsiZoneJudge::Deinit()
{
  if (m_rsiHandle != INVALID_HANDLE)
  {
    IndicatorRelease(m_rsiHandle);
    m_rsiHandle = INVALID_HANDLE; // 标记句柄已释放
  }
  Comment("");   // 清除图表状态文字
  ChartRedraw(); // 立即刷新图表
}

#endif // __RSI_ZONE_JUDGE_MQH__
//+------------------------------------------------------------------+