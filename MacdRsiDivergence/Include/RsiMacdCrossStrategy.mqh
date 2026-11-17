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
  CRsiZoneJudge m_rsiJudge;              // RSI 区域判断对象
  int m_macdHandle;                      // MACD 指标句柄
  int m_macdFastPeriod;                  // MACD 快线周期（根）
  int m_macdSlowPeriod;                  // MACD 慢线周期（根）
  int m_macdSignalPeriod;                // MACD 信号线周期（根）
  ENUM_APPLIED_PRICE m_macdAppliedPrice; // MACD 计算价格类型
  ENUM_PENDING_SIGNAL m_pendingSignal;   // 当前等待确认的方向
  datetime m_signalArmedBar;             // RSI 条件首次满足的 K 线时间
  double m_lotSize;                      // 每次交易手数
  int m_deviationPoints;                 // 允许的最大滑点（点）
  ulong m_magicNumber;                   // EA 持仓识别魔术号
  bool m_enableTrading;                  // 是否允许实际下单
  int m_atrHandle;                       // ATR 指标句柄
  int m_atrPeriod;                       // ATR 周期（根）
  bool m_useAtrStopLoss;                 // 是否启用 ATR 止损
  bool m_useAtrTakeProfit;               // 是否启用 ATR 止盈
  double m_atrStopMultiplier;            // 止损距离（ATR 倍数）
  double m_atrTakeProfitMultiplier;      // 止盈距离（ATR 倍数）
  CTrade m_trade;                        // MQL5 标准交易对象
  CTieredTrailingStop m_trailingStop;     // 分档移动止损管理对象

  void ResetSignalState();                                  // 重置等待信号状态
  bool GetMacdValues(double &mainCurrent,                   // 输出：当前已收盘 MACD 主线
                     double &mainPrevious,                  // 输出：前一根 MACD 主线
                     double &signalCurrent,                 // 输出：当前已收盘 MACD 信号线
                     double &signalPrevious);               // 输出：前一根 MACD 信号线
  bool GetAtrValue(double &atrValue);                        // 读取上一根已收盘 K 线的 ATR
  double NormalizePrice(const double price);                 // 按品种最小跳动规范化价格
  bool CalculateProtection(const bool isBuy,                 // isBuy：是否为多单
                           const double entryPrice,          // entryPrice：预计开仓价
                           double &stopLoss,                 // 输出：止损价（0 表示不设置）
                           double &takeProfit);              // 输出：止盈价（0 表示不设置）
  bool HasOpenPosition();                                   // 检查本 EA 是否已有持仓
  void TryOpenLong(const datetime signalBar,                // signalBar：触发信号的 K 线时间
                   const double rsiValue);                  // rsiValue：触发时的 RSI 数值
  void TryOpenShort(const datetime signalBar,               // signalBar：触发信号的 K 线时间
                    const double rsiValue);                 // rsiValue：触发时的 RSI 数值

public:
  CRsiMacdCrossStrategy();                                  // 构造函数
  int Init(const int rsiPeriod,                             // RSI 周期
           const ENUM_APPLIED_PRICE rsiAppliedPrice,        // RSI 计算价格
           const double oversoldLevel,                      // 超卖阈值
           const double overboughtLevel,                    // 超买阈值
           const int macdFastPeriod,                        // MACD 快线周期
           const int macdSlowPeriod,                        // MACD 慢线周期
           const int macdSignalPeriod,                      // MACD 信号线周期
           const ENUM_APPLIED_PRICE macdAppliedPrice,       // MACD 计算价格
           const double lotSize,                            // 交易手数
           const int deviationPoints,                       // 最大滑点（点）
           const ulong magicNumber,                         // EA 魔术号
           const bool enableTrading,                        // 是否启用实际交易
           const bool useAtrStopLoss,                       // 是否启用 ATR 止损
           const double atrStopMultiplier,                  // 止损距离（ATR 倍数）
           const bool useAtrTakeProfit,                     // 是否启用 ATR 止盈
           const double atrTakeProfitMultiplier,            // 止盈距离（ATR 倍数）
           const int atrPeriod,                             // ATR 周期（根）
           const bool useTrailingStop,                      // 是否启用移动止损
           const double trailingTrigger1,                   // 第一档盈利触发点数
           const double trailingLock1,                      // 第一档锁定利润点数
           const double trailingTrigger2,                   // 第二档盈利触发点数
           const double trailingLock2,                      // 第二档锁定利润点数
           const double trailingTrigger3,                   // 第三档盈利触发点数
           const double trailingLock3);                     // 第三档锁定利润点数
  void ProcessTick();                                       // 每个 tick：判断信号并管理移动止损
  void ProcessNewClosedBar();                               // 处理最新已收盘 K 线
  void Deinit();                                            // 释放指标资源
};

//+------------------------------------------------------------------+
//| 构造函数：初始化所有成员变量                                     |
//+------------------------------------------------------------------+
CRsiMacdCrossStrategy::CRsiMacdCrossStrategy()
{
  m_macdHandle = INVALID_HANDLE;          // 初始 MACD 句柄无效
  m_macdFastPeriod = 0;                    // 初始 MACD 快线周期为 0
  m_macdSlowPeriod = 0;                    // 初始 MACD 慢线周期为 0
  m_macdSignalPeriod = 0;                  // 初始 MACD 信号线周期为 0
  m_macdAppliedPrice = PRICE_CLOSE;        // 初始 MACD 计算价格为收盘价
  m_pendingSignal = PENDING_SIGNAL_NONE;   // 初始没有等待信号
  m_signalArmedBar = 0;                    // 初始没有信号起始 K 线
  m_lotSize = 0.0;                         // 初始交易手数为 0
  m_deviationPoints = 0;                   // 初始允许滑点为 0
  m_magicNumber = 0;                       // 初始魔术号为 0
  m_enableTrading = false;                 // 初始不允许实际下单
  m_atrHandle = INVALID_HANDLE;            // 初始 ATR 句柄无效
  m_atrPeriod = 0;                         // 初始 ATR 周期为 0
  m_useAtrStopLoss = false;                // 初始不启用 ATR 止损
  m_useAtrTakeProfit = false;              // 初始不启用 ATR 止盈
  m_atrStopMultiplier = 0.0;               // 初始止损倍数为 0
  m_atrTakeProfitMultiplier = 0.0;         // 初始止盈倍数为 0
}

//+------------------------------------------------------------------+
//| 初始化 RSI 判断、MACD 指标和交易参数                             |
//+------------------------------------------------------------------+
int CRsiMacdCrossStrategy::Init(const int rsiPeriod,                   // rsiPeriod：RSI 周期
                                const ENUM_APPLIED_PRICE rsiAppliedPrice, // rsiAppliedPrice：RSI 计算价格
                                const double oversoldLevel,            // oversoldLevel：超卖阈值
                                const double overboughtLevel,          // overboughtLevel：超买阈值
                                const int macdFastPeriod,              // macdFastPeriod：MACD 快线周期
                                const int macdSlowPeriod,              // macdSlowPeriod：MACD 慢线周期
                                const int macdSignalPeriod,            // macdSignalPeriod：MACD 信号线周期
                                const ENUM_APPLIED_PRICE macdAppliedPrice, // macdAppliedPrice：MACD 计算价格
                                const double lotSize,                  // lotSize：交易手数
                                const int deviationPoints,             // deviationPoints：最大滑点
                                const ulong magicNumber,               // magicNumber：EA 魔术号
                                const bool enableTrading,              // enableTrading：是否启交易
                                const bool useAtrStopLoss,             // useAtrStopLoss：是否启用 ATR 止损
                                const double atrStopMultiplier,        // atrStopMultiplier：止损 ATR 倍数
                                const bool useAtrTakeProfit,           // useAtrTakeProfit：是否启用 ATR 止盈
                                const double atrTakeProfitMultiplier,  // atrTakeProfitMultiplier：止盈 ATR 倍数
                                const int atrPeriod,                   // atrPeriod：ATR 周期
                                const bool useTrailingStop,            // useTrailingStop：是否启用移动止损
                                const double trailingTrigger1,         // trailingTrigger1：第一档触发点数
                                const double trailingLock1,            // trailingLock1：第一档锁定点数
                                const double trailingTrigger2,         // trailingTrigger2：第二档触发点数
                                const double trailingLock2,            // trailingLock2：第二档锁定点数
                                const double trailingTrigger3,         // trailingTrigger3：第三档触发点数
                                const double trailingLock3)            // trailingLock3：第三档锁定点数
{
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

  m_macdFastPeriod = macdFastPeriod;       // 保存 MACD 快线周期
  m_macdSlowPeriod = macdSlowPeriod;       // 保存 MACD 慢线周期
  m_macdSignalPeriod = macdSignalPeriod;   // 保存 MACD 信号线周期
  m_macdAppliedPrice = macdAppliedPrice;   // 保存 MACD 计算价格
  m_lotSize = lotSize;                     // 保存交易手数
  m_deviationPoints = deviationPoints;     // 保存最大滑点
  m_magicNumber = magicNumber;             // 保存 EA 魔术号
  m_enableTrading = enableTrading;         // 保存是否允许下单
  m_atrPeriod = atrPeriod;                 // 保存 ATR 周期
  m_useAtrStopLoss = useAtrStopLoss;       // 保存 ATR 止损开关
  m_useAtrTakeProfit = useAtrTakeProfit;   // 保存 ATR 止盈开关
  m_atrStopMultiplier = atrStopMultiplier; // 保存 ATR 止损倍数
  m_atrTakeProfitMultiplier = atrTakeProfitMultiplier; // 保存 ATR 止盈倍数

  m_macdHandle = iMACD(_Symbol,
                       PERIOD_CURRENT,
                       m_macdFastPeriod,
                       m_macdSlowPeriod,
                       m_macdSignalPeriod,
                       m_macdAppliedPrice);
  if (m_macdHandle == INVALID_HANDLE)
  {
    PrintFormat("创建 MACD 句柄失败，错误码=%d", GetLastError());
    m_rsiJudge.Deinit();
    return INIT_FAILED;
  }

  if (m_useAtrStopLoss || m_useAtrTakeProfit)
  {
    m_atrHandle = iATR(_Symbol, PERIOD_CURRENT, m_atrPeriod);
    if (m_atrHandle == INVALID_HANDLE)
    {
      PrintFormat("创建 ATR 句柄失败，错误码=%d", GetLastError());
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

  PrintFormat("RSI+MACD 策略初始化完成：RSI(%d)，MACD(%d,%d,%d)，手数=%.2f，实际交易=%s，ATR止损=%s(%.2f ATR)，ATR止盈=%s(%.2f ATR)，移动止损=%s。",
              rsiPeriod,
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

//+------------------------------------------------------------------+
//| 重置等待信号状态                                                 |
//+------------------------------------------------------------------+
void CRsiMacdCrossStrategy::ResetSignalState()
{
  m_pendingSignal = PENDING_SIGNAL_NONE; // 清除等待方向
  m_signalArmedBar = 0;                  // 清除信号起始 K 线时间
}

//+------------------------------------------------------------------+
//| 读取当前和前一根已收盘 K 线的 MACD 主线与信号线                  |
//+------------------------------------------------------------------+
bool CRsiMacdCrossStrategy::GetMacdValues(double &mainCurrent,    // 输出：当前 MACD 主线
                                          double &mainPrevious,   // 输出：前一根 MACD 主线
                                          double &signalCurrent,  // 输出：当前 MACD 信号线
                                          double &signalPrevious) // 输出：前一根 MACD 信号线
{
  double mainNow[];          // 保存当前已收盘 MACD 主线
  double mainBefore[];       // 保存前一根已收盘 MACD 主线
  double signalNow[];        // 保存当前已收盘 MACD 信号线
  double signalBefore[];     // 保存前一根已收盘 MACD 信号线

  if (CopyBuffer(m_macdHandle, 0, 1, 1, mainNow) != 1)
    return false;
  if (CopyBuffer(m_macdHandle, 0, 2, 1, mainBefore) != 1)
    return false;
  if (CopyBuffer(m_macdHandle, 1, 1, 1, signalNow) != 1)
    return false;
  if (CopyBuffer(m_macdHandle, 1, 2, 1, signalBefore) != 1)
    return false;

  mainCurrent = mainNow[0];       // 输出当前 MACD 主线数值
  mainPrevious = mainBefore[0];   // 输出前一根 MACD 主线数值
  signalCurrent = signalNow[0];   // 输出当前 MACD 信号线数值
  signalPrevious = signalBefore[0]; // 输出前一根 MACD 信号线数值

  return MathIsValidNumber(mainCurrent) &&
         MathIsValidNumber(mainPrevious) &&
         MathIsValidNumber(signalCurrent) &&
         MathIsValidNumber(signalPrevious);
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

//+------------------------------------------------------------------+
//| 尝试开多单                                                       |
//+------------------------------------------------------------------+
void CRsiMacdCrossStrategy::TryOpenLong(const datetime signalBar, // signalBar：金叉 K 线时间
                                        const double rsiValue)    // rsiValue：当前 RSI 数值
{
  if (!m_enableTrading)
  {
    PrintFormat("出现做多信号，但实际交易已关闭。K线=%s，RSI=%.2f。",
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }
  if (HasOpenPosition())
  {
    PrintFormat("出现做多信号，但本 EA 已有持仓，跳过下单。K线=%s，RSI=%.2f。",
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }

  const double entryPrice = SymbolInfoDouble(_Symbol, SYMBOL_ASK); // 多单预计成交价
  double stopLoss = 0.0;
  double takeProfit = 0.0;
  if (!CalculateProtection(true, entryPrice, stopLoss, takeProfit))
  {
    PrintFormat("MACD 金叉做多已取消：无法计算 ATR 止盈止损。K线=%s，RSI=%.2f。",
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }

  const bool opened = m_trade.Buy(m_lotSize,
                                  _Symbol,
                                  entryPrice,
                                  stopLoss,
                                  takeProfit); // 带 ATR 止盈止损的市价多单执行结果
  if (opened)
  {
    PrintFormat("MACD 金叉做多成功：手数=%.2f，K线=%s，RSI=%.2f，止损=%.*f，止盈=%.*f。",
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
    PrintFormat("MACD 金叉做多失败：retcode=%d，K线=%s，RSI=%.2f。",
                m_trade.ResultRetcode(),
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES),
                rsiValue);
  }
}

//+------------------------------------------------------------------+
//| 尝试开空单                                                       |
//+------------------------------------------------------------------+
void CRsiMacdCrossStrategy::TryOpenShort(const datetime signalBar, // signalBar：死叉 K 线时间
                                         const double rsiValue)    // rsiValue：当前 RSI 数值
{
  if (!m_enableTrading)
  {
    PrintFormat("出现做空信号，但实际交易已关闭。K线=%s，RSI=%.2f。",
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }
  if (HasOpenPosition())
  {
    PrintFormat("出现做空信号，但本 EA 已有持仓，跳过下单。K线=%s，RSI=%.2f。",
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }

  const double entryPrice = SymbolInfoDouble(_Symbol, SYMBOL_BID); // 空单预计成交价
  double stopLoss = 0.0;
  double takeProfit = 0.0;
  if (!CalculateProtection(false, entryPrice, stopLoss, takeProfit))
  {
    PrintFormat("MACD 死叉做空已取消：无法计算 ATR 止盈止损。K线=%s，RSI=%.2f。",
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES), rsiValue);
    return;
  }

  const bool opened = m_trade.Sell(m_lotSize,
                                   _Symbol,
                                   entryPrice,
                                   stopLoss,
                                   takeProfit); // 带 ATR 止盈止损的市价空单执行结果
  if (opened)
  {
    PrintFormat("MACD 死叉做空成功：手数=%.2f，K线=%s，RSI=%.2f，止损=%.*f，止盈=%.*f。",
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
    PrintFormat("MACD 死叉做空失败：retcode=%d，K线=%s，RSI=%.2f。",
                m_trade.ResultRetcode(),
                TimeToString(signalBar, TIME_DATE | TIME_MINUTES),
                rsiValue);
  }
}

//+------------------------------------------------------------------+
//| 处理最新已收盘 K 线并执行策略                                    |
//+------------------------------------------------------------------+
void CRsiMacdCrossStrategy::ProcessNewClosedBar()
{
  if (!m_rsiJudge.ProcessNewClosedBar())
    return;

  const datetime closedBarTime = m_rsiJudge.CurrentBarTime(); // 本次处理 K 线时间
  const double rsiValue = m_rsiJudge.CurrentRsiValue();        // 本次处理 K 线 RSI
  const ENUM_RSI_ZONE rsiZone = m_rsiJudge.CurrentZone();      // 本次处理 K 线 RSI 区域

  double macdMainCurrent = 0.0;    // 当前已收盘 MACD 主线数值
  double macdMainPrevious = 0.0;   // 前一根已收盘 MACD 主线数值
  double macdSignalCurrent = 0.0;  // 当前已收盘 MACD 信号线数值
  double macdSignalPrevious = 0.0; // 前一根已收盘 MACD 信号线数值

  if (!GetMacdValues(macdMainCurrent,
                     macdMainPrevious,
                     macdSignalCurrent,
                     macdSignalPrevious))
    return;

  const bool goldenCross = (macdMainPrevious <= macdSignalPrevious &&
                            macdMainCurrent > macdSignalCurrent); // MACD 金叉
  const bool deathCross = (macdMainPrevious >= macdSignalPrevious &&
                           macdMainCurrent < macdSignalCurrent); // MACD 死叉
  const bool armedBeforeCurrentBar = (m_signalArmedBar > 0 &&
                                      m_signalArmedBar < closedBarTime); // RSI 条件是否早于本根 K 线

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
    TryOpenLong(closedBarTime, rsiValue);
    ResetSignalState();
    return;
  }

  if (shortSignal)
  {
    TryOpenShort(closedBarTime, rsiValue);
    ResetSignalState();
    return;
  }

  if (rsiZone == RSI_ZONE_OVERSOLD && m_pendingSignal != PENDING_SIGNAL_LONG)
  {
    m_pendingSignal = PENDING_SIGNAL_LONG; // 记录已出现超卖，等待后续金叉
    m_signalArmedBar = closedBarTime;      // 记录超卖条件出现的时间
    PrintFormat("RSI 出现超卖，等待后续 MACD 金叉。K线=%s，RSI=%.2f。",
                TimeToString(closedBarTime, TIME_DATE | TIME_MINUTES), rsiValue);
  }
  else if (rsiZone == RSI_ZONE_OVERBOUGHT && m_pendingSignal != PENDING_SIGNAL_SHORT)
  {
    m_pendingSignal = PENDING_SIGNAL_SHORT; // 记录已出现超买，等待后续死叉
    m_signalArmedBar = closedBarTime;       // 记录超买条件出现的时间
    PrintFormat("RSI 出现超买，等待后续 MACD 死叉。K线=%s，RSI=%.2f。",
                TimeToString(closedBarTime, TIME_DATE | TIME_MINUTES), rsiValue);
  }
}

//+------------------------------------------------------------------+
//| 每个 tick：处理收盘信号，并持续管理移动止损                      |
//+------------------------------------------------------------------+
void CRsiMacdCrossStrategy::ProcessTick()
{
  ProcessNewClosedBar();              // 处理新的已收盘 K 线交易信号
  m_trailingStop.ManagePositions();   // 每个 tick 检查并推进移动止损
}

//+------------------------------------------------------------------+
//| 释放指标资源                                                     |
//+------------------------------------------------------------------+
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
  m_rsiJudge.Deinit();
}

#endif // __RSI_MACD_CROSS_STRATEGY_MQH__
//+------------------------------------------------------------------+
