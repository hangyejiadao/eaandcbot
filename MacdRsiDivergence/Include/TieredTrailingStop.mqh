//+------------------------------------------------------------------+
//|                                               TieredTrailingStop.mqh |
//|                                              Hang                 |
//| 分档移动止损管理类                                               |
//|                                                                  |
//| 按每手账户货币毛利评估三档阈值（与实际持仓手数无关）：            |
//|   盈利达到第一档触发金额 -> 止损移动到锁定第一档利润              |
//|   盈利达到第二档触发金额 -> 止损移动到锁定第二档利润              |
//|   盈利达到第三档触发金额 -> 止损移动到锁定第三档利润              |
//| 止损只向盈利方向推进，绝不向回退。                               |
//+------------------------------------------------------------------+
#ifndef __TIERED_TRAILING_STOP_MQH__
#define __TIERED_TRAILING_STOP_MQH__

#include <Trade/Trade.mqh>

//+------------------------------------------------------------------+
//| 分档移动止损管理类                                               |
//+------------------------------------------------------------------+
class CTieredTrailingStop
{
private:
  bool   m_enabled;         // 是否启用移动止损
  double m_trigger1PerLot;  // 第一档盈利触发金额（单位：账户货币/手）
  double m_lock1PerLot;     // 第一档锁定利润金额（单位：账户货币/手）
  double m_trigger2PerLot;  // 第二档盈利触发金额（单位：账户货币/手）
  double m_lock2PerLot;     // 第二档锁定利润金额（单位：账户货币/手）
  double m_trigger3PerLot;  // 第三档盈利触发金额（单位：账户货币/手）
  double m_lock3PerLot;     // 第三档锁定利润金额（单位：账户货币/手）
  ulong  m_magicNumber;     // EA 持仓识别魔术号
  int    m_deviationPoints; // 修改止损允许的最大滑点（单位：点）
  CTrade m_trade;           // MQL5 标准交易对象

  /// @brief 根据当前每手浮盈档位单向推进单个持仓的止损价格。
  /// @param ticket 待管理的持仓单号。
  /// @param bid 当前品种买价（Bid）。
  /// @param ask 当前品种卖价（Ask）。
  void ManagePosition(const ulong ticket,
                      const double bid,
                      const double ask);

public:
  /// @brief 构造函数，将全部移动止损参数初始化为安全默认值。
  CTieredTrailingStop();

  /// @brief 校验并初始化三档每手金额移动止损配置。
  /// @param enabled 是否启用移动止损。
  /// @param trigger1PerLot 第一档盈利触发金额（单位：账户货币/手）。
  /// @param lock1PerLot 第一档锁定利润金额（单位：账户货币/手）。
  /// @param trigger2PerLot 第二档盈利触发金额（单位：账户货币/手）。
  /// @param lock2PerLot 第二档锁定利润金额（单位：账户货币/手）。
  /// @param trigger3PerLot 第三档盈利触发金额（单位：账户货币/手）。
  /// @param lock3PerLot 第三档锁定利润金额（单位：账户货币/手）。
  /// @param magicNumber EA 持仓识别魔术号。
  /// @param deviationPoints 修改止损允许的最大滑点（单位：点）。
  /// @return 参数合法时返回 INIT_SUCCEEDED，否则返回 INIT_PARAMETERS_INCORRECT。
  int Init(const bool enabled,
           const double trigger1PerLot,
           const double lock1PerLot,
           const double trigger2PerLot,
           const double lock2PerLot,
           const double trigger3PerLot,
           const double lock3PerLot,
           const ulong magicNumber,
           const int deviationPoints);

  /// @brief 遍历本 EA 在当前品种上的全部持仓，按每手账户货币毛利单向推进止损。
  void ManagePositions();
};

/// @brief 构造函数：初始化所有成员变量为关闭/零值状态。
CTieredTrailingStop::CTieredTrailingStop()
{
  m_enabled         = false;
  m_trigger1PerLot  = 0.0;
  m_lock1PerLot     = 0.0;
  m_trigger2PerLot  = 0.0;
  m_lock2PerLot     = 0.0;
  m_trigger3PerLot  = 0.0;
  m_lock3PerLot     = 0.0;
  m_magicNumber     = 0;
  m_deviationPoints = 0;
}

/// @brief 校验三档触发与锁利金额递增边界，并配置内部 CTrade 参数。
int CTieredTrailingStop::Init(const bool enabled,
                              const double trigger1PerLot,
                              const double lock1PerLot,
                              const double trigger2PerLot,
                              const double lock2PerLot,
                              const double trigger3PerLot,
                              const double lock3PerLot,
                              const ulong magicNumber,
                              const int deviationPoints)
{
  m_enabled         = enabled;
  m_trigger1PerLot  = trigger1PerLot;
  m_lock1PerLot     = lock1PerLot;
  m_trigger2PerLot  = trigger2PerLot;
  m_lock2PerLot     = lock2PerLot;
  m_trigger3PerLot  = trigger3PerLot;
  m_lock3PerLot     = lock3PerLot;
  m_magicNumber     = magicNumber;
  m_deviationPoints = deviationPoints;

  if (!m_enabled)
    return INIT_SUCCEEDED;

  if (!MathIsValidNumber(m_trigger1PerLot) || !MathIsValidNumber(m_trigger2PerLot) || !MathIsValidNumber(m_trigger3PerLot) ||
      !MathIsValidNumber(m_lock1PerLot) || !MathIsValidNumber(m_lock2PerLot) || !MathIsValidNumber(m_lock3PerLot))
  {
    Print("移动止损参数错误：触发与锁利金额必须为有效数值。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (m_trigger1PerLot <= 0.0 ||
      m_trigger2PerLot <= m_trigger1PerLot ||
      m_trigger3PerLot <= m_trigger2PerLot)
  {
    Print("移动止损参数错误：三档触发金额必须严格递增且均大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (m_lock1PerLot < 0.0 ||
      m_lock2PerLot < m_lock1PerLot ||
      m_lock3PerLot < m_lock2PerLot)
  {
    Print("移动止损参数错误：三档锁利金额不能为负，且必须逐档递增。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (m_lock1PerLot >= m_trigger1PerLot ||
      m_lock2PerLot >= m_trigger2PerLot ||
      m_lock3PerLot >= m_trigger3PerLot)
  {
    Print("移动止损参数错误：每档锁利金额必须小于对应档位触发金额。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (m_magicNumber == 0)
  {
    Print("移动止损参数错误：魔术号必须大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (m_deviationPoints < 0)
  {
    Print("移动止损参数错误：最大滑点不能小于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }

  m_trade.SetExpertMagicNumber(m_magicNumber);
  m_trade.SetDeviationInPoints((ulong)m_deviationPoints);
  m_trade.SetTypeFillingBySymbol(_Symbol);
  m_trade.SetAsyncMode(false);

  PrintFormat("移动止损初始化完成（每手账户货币）：%.2f锁%.2f，%.2f锁%.2f，%.2f锁%.2f。",
              m_trigger1PerLot, m_lock1PerLot,
              m_trigger2PerLot, m_lock2PerLot,
              m_trigger3PerLot, m_lock3PerLot);
  return INIT_SUCCEEDED;
}

/// @brief 遍历当前品种与魔术号匹配的全部持仓，逐笔检查并推进移动止损。
void CTieredTrailingStop::ManagePositions()
{
  if (!m_enabled)
    return;

  const double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID);
  const double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK);
  if (!MathIsValidNumber(bid) || !MathIsValidNumber(ask) || bid <= 0.0 || ask <= 0.0)
    return;

  const int totalPositions = PositionsTotal();
  for (int index = totalPositions - 1; index >= 0; index--)
  {
    const ulong ticket = PositionGetTicket(index);
    if (ticket == 0)
      continue;

    if (PositionGetString(POSITION_SYMBOL) != _Symbol ||
        PositionGetInteger(POSITION_MAGIC) != (long)m_magicNumber)
      continue;

    ManagePosition(ticket, bid, ask);
  }
}

/// @brief 按每手账户货币毛利评估单个持仓命中档位，满足最小距离与单向改善时提交止损修改。
void CTieredTrailingStop::ManagePosition(const ulong ticket,
                                         const double bid,
                                         const double ask)
{
  const long   positionType      = PositionGetInteger(POSITION_TYPE);
  const double openPrice         = PositionGetDouble(POSITION_PRICE_OPEN);
  const double currentStopLoss   = PositionGetDouble(POSITION_SL);
  const double currentTakeProfit = PositionGetDouble(POSITION_TP);
  if (!MathIsValidNumber(openPrice) || openPrice <= 0.0)
    return;

  // 统一按一手的账户货币毛利计量，与实际持仓手数无关（对齐 cBot ProtectionAndTrailingCalculator）。
  const double tickSize  = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
  const double tickValue = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE_PROFIT);
  if (!MathIsValidNumber(tickSize) || tickSize <= 0.0 ||
      !MathIsValidNumber(tickValue) || tickValue <= 0.0)
    return;

  const double pricePerUnit = tickSize / tickValue;
  double profitPerLot       = 0.0;
  double targetLockPerLot   = 0.0;
  int    reachedTier        = 0;
  double targetStopLoss     = 0.0;

  if (positionType == POSITION_TYPE_BUY)
  {
    profitPerLot = (bid - openPrice) / pricePerUnit;
    if (profitPerLot >= m_trigger3PerLot)
    {
      targetLockPerLot = m_lock3PerLot;
      reachedTier      = 3;
    }
    else if (profitPerLot >= m_trigger2PerLot)
    {
      targetLockPerLot = m_lock2PerLot;
      reachedTier      = 2;
    }
    else if (profitPerLot >= m_trigger1PerLot)
    {
      targetLockPerLot = m_lock1PerLot;
      reachedTier      = 1;
    }
    else
      return;

    targetStopLoss = NormalizeDouble(
        MathFloor((openPrice + targetLockPerLot * pricePerUnit) / tickSize + 1e-9) * tickSize,
        _Digits);
  }
  else if (positionType == POSITION_TYPE_SELL)
  {
    profitPerLot = (openPrice - ask) / pricePerUnit;
    if (profitPerLot >= m_trigger3PerLot)
    {
      targetLockPerLot = m_lock3PerLot;
      reachedTier      = 3;
    }
    else if (profitPerLot >= m_trigger2PerLot)
    {
      targetLockPerLot = m_lock2PerLot;
      reachedTier      = 2;
    }
    else if (profitPerLot >= m_trigger1PerLot)
    {
      targetLockPerLot = m_lock1PerLot;
      reachedTier      = 1;
    }
    else
      return;

    targetStopLoss = NormalizeDouble(
        MathCeil((openPrice - targetLockPerLot * pricePerUnit) / tickSize - 1e-9) * tickSize,
        _Digits);
  }
  else
    return;

  const long   stopLevelPoints     = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL);
  const long   freezeLevelPoints   = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_FREEZE_LEVEL);
  const double brokerMinDistance   = (double)MathMax(stopLevelPoints, freezeLevelPoints) * _Point;
  const double minimumDistance     = MathMax(brokerMinDistance, tickSize);
  const double comparisonTolerance = MathMax(tickSize, _Point) * 0.5;
  bool         canModify           = false;

  if (positionType == POSITION_TYPE_BUY)
  {
    canModify = (targetStopLoss <= bid - minimumDistance);
    if (canModify && currentStopLoss > 0.0)
      canModify = (targetStopLoss > currentStopLoss + comparisonTolerance);
  }
  else
  {
    canModify = (targetStopLoss >= ask + minimumDistance);
    if (canModify && currentStopLoss > 0.0)
      canModify = (targetStopLoss < currentStopLoss - comparisonTolerance);
  }

  if (!canModify)
    return;

  ResetLastError();
  const bool modified = m_trade.PositionModify(ticket, targetStopLoss, currentTakeProfit);
  const uint retcode  = m_trade.ResultRetcode();
  const bool accepted = modified && (retcode == TRADE_RETCODE_DONE ||
                                     retcode == TRADE_RETCODE_DONE_PARTIAL ||
                                     retcode == TRADE_RETCODE_PLACED);
  if (accepted)
  {
    PrintFormat("移动止损成功：持仓ID=%I64u，第%d档，每手盈利=%.2f，目标锁利=%.2f，新止损=%.*f。",
                ticket, reachedTier, profitPerLot, targetLockPerLot, _Digits, targetStopLoss);
  }
  else
  {
    PrintFormat("移动止损失败：持仓ID=%I64u，第%d档，retcode=%u %s，目标止损=%.*f。",
                ticket,
                reachedTier,
                retcode,
                m_trade.ResultRetcodeDescription(),
                _Digits,
                targetStopLoss);
  }
}

#endif // __TIERED_TRAILING_STOP_MQH__
//+------------------------------------------------------------------+