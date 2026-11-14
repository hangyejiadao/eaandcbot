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
  void UpdateChartComment(const datetime barTime,        // 判断所用 K 线时间
                          const double rsiValue,         // 判断所用 RSI 数值
                          const ENUM_RSI_ZONE zone);     // 判断结果区域

public:
  CRsiZoneJudge();                                // 构造函数
  int Init(const int rsiPeriod,                   // RSI 周期
           const ENUM_APPLIED_PRICE appliedPrice, // RSI 计算价格
           const double oversoldLevel,            // 超卖阈值
           const double overboughtLevel);         // 超买阈值
  bool ProcessNewClosedBar();                     // 处理最新已收盘 K 线；新 K 线成功处理时返回 true
  ENUM_RSI_ZONE CurrentZone();                    // 返回当前 RSI 区域
  double CurrentRsiValue();                       // 返回当前已收盘 RSI 数值
  datetime CurrentBarTime();                      // 返回当前已处理 K 线时间
  void Deinit();                                  // 释放资源并清理显示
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

//+------------------------------------------------------------------+
//| 初始化 RSI 判断类                                                |
//+------------------------------------------------------------------+
int CRsiZoneJudge::Init(const int rsiPeriod,                   // rsiPeriod：RSI 计算周期
                        const ENUM_APPLIED_PRICE appliedPrice, // appliedPrice：RSI 计算价格
                        const double oversoldLevel,            // oversoldLevel：超卖阈值
                        const double overboughtLevel)          // overboughtLevel：超买阈值
{
  if (rsiPeriod <= 0)
  {
    Print("参数错误：RSI 周期必须大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (oversoldLevel <= 0.0 || overboughtLevel >= 100.0 ||
      oversoldLevel >= overboughtLevel)
  {
    Print("参数错误：阈值必须满足 0 < 超卖阈值 < 超买阈值 < 100。");
    return INIT_PARAMETERS_INCORRECT;
  }

  m_rsiPeriod = rsiPeriod;             // 保存 RSI 计算周期
  m_appliedPrice = appliedPrice;       // 保存 RSI 计算价格类型
  m_oversoldLevel = oversoldLevel;     // 保存超卖阈值
  m_overboughtLevel = overboughtLevel; // 保存超买阈值

  m_rsiHandle = iRSI(_Symbol, PERIOD_CURRENT, m_rsiPeriod, m_appliedPrice);
  if (m_rsiHandle == INVALID_HANDLE)
  {
    PrintFormat("创建 RSI 句柄失败，错误码=%d", GetLastError());
    return INIT_FAILED;
  }

  ResetState();

  PrintFormat("RSI 判断初始化完成：周期=%d，超卖<=%.1f，超买>=%.1f。",
              m_rsiPeriod, m_oversoldLevel, m_overboughtLevel);
  return INIT_SUCCEEDED;
}

//+------------------------------------------------------------------+
//| 返回 RSI 区域名称                                                |
//+------------------------------------------------------------------+
string CRsiZoneJudge::ZoneName(const ENUM_RSI_ZONE zone) // zone：待转换名称的区域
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

//+------------------------------------------------------------------+
//| 根据 RSI 数值判断所属区域                                        |
//+------------------------------------------------------------------+
ENUM_RSI_ZONE CRsiZoneJudge::DetermineRsiZone(const double rsiValue) // rsiValue：待判断的 RSI 数值
{
  if (rsiValue <= m_oversoldLevel)
    return RSI_ZONE_OVERSOLD;
  if (rsiValue >= m_overboughtLevel)
    return RSI_ZONE_OVERBOUGHT;
  return RSI_ZONE_NEUTRAL;
}

//+------------------------------------------------------------------+
//| 更新图表状态文字                                                 |
//+------------------------------------------------------------------+
void CRsiZoneJudge::UpdateChartComment(const datetime barTime,   // barTime：判断所用 K 线时间
                                       const double rsiValue,    // rsiValue：判断所用 RSI 数值
                                       const ENUM_RSI_ZONE zone) // zone：RSI 当前所属区域
{
  Comment(StringFormat(
      "RSI(%d) 判断\n"
      "品种：%s  周期：%s\n"
      "判断K线：%s\n"
      "RSI：%.2f\n"
      "区域：%s  （超卖<=%.1f，超买>=%.1f）",
      m_rsiPeriod,
      _Symbol,
      EnumToString(_Period),
      TimeToString(barTime, TIME_DATE | TIME_MINUTES),
      rsiValue,
      ZoneName(zone),
      m_oversoldLevel,
      m_overboughtLevel));
}

//+------------------------------------------------------------------+
//| 处理最新已收盘 K 线：读取 RSI 并判断区域                         |
//+------------------------------------------------------------------+
bool CRsiZoneJudge::ProcessNewClosedBar()
{
  datetime barTime[]; // 保存通过 CopyTime 读取的已收盘 K 线时间
  if (CopyTime(_Symbol, PERIOD_CURRENT, 1, 1, barTime) != 1)
    return false;

  const datetime closedBarTime = barTime[0]; // 当前最新的已收盘 K 线时间
  if (closedBarTime == m_lastProcessedBar)
    return false;

  double rsiValue[]; // 保存通过 CopyBuffer 读取的已收盘 RSI 数值
  if (CopyBuffer(m_rsiHandle, 0, 1, 1, rsiValue) != 1)
    return false;

  const double rsi = rsiValue[0]; // 当前最新已收盘 K 线的 RSI 数值
  if (!MathIsValidNumber(rsi))
    return false;

  const ENUM_RSI_ZONE zone = DetermineRsiZone(rsi); // 当前 RSI 数值所属区域

  m_lastProcessedBar = closedBarTime;           // 记录本次已处理 K 线
  m_currentBarTime = closedBarTime;             // 保存当前 K 线时间
  m_currentZone = zone;                         // 保存当前 RSI 区域
  m_lastRsiValue = rsi;                         // 记录本次 RSI 数值
  UpdateChartComment(closedBarTime, rsi, zone); // 更新图表状态显示

  if (!m_hasLastZone || zone != m_lastZone)
  {
    PrintFormat("RSI 区域变化：%s -> %s，RSI=%.2f，K线=%s。",
                ZoneName(m_lastZone),
                ZoneName(zone),
                rsi,
                TimeToString(closedBarTime, TIME_DATE | TIME_MINUTES));
  }

  m_lastZone = zone;    // 保存本次判断区域
  m_hasLastZone = true; // 标记已完成区域判断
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