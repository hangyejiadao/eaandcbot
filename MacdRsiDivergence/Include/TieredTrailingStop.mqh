//+------------------------------------------------------------------+
//|                                               TieredTrailingStop.mqh |
//|                                              Hang                 |
//| 分档移动止损管理类                                               |
//|                                                                  |
//| 默认档位：                                                       |
//|   盈利 100 点 -> 止损移动到开仓价 +10 点                         |
//|   盈利 150 点 -> 止损移动到开仓价 +50 点                         |
//|   盈利 200 点 -> 止损移动到开仓价 +60 点                         |
//| 止损只向盈利方向移动，不向回退。                                 |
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
  bool m_enabled;                // 是否启用移动止损
  double m_trigger1Points;       // 第一档盈利触发点数
  double m_lock1Points;          // 第一档锁定利润点数
  double m_trigger2Points;       // 第二档盈利触发点数
  double m_lock2Points;          // 第二档锁定利润点数
  double m_trigger3Points;       // 第三档盈利触发点数
  double m_lock3Points;          // 第三档锁定利润点数
  ulong m_magicNumber;           // EA 持仓识别魔术号
  int m_deviationPoints;         // 修改止损允许的最大滑点
  CTrade m_trade;                // MQL5 标准交易对象

  void ManagePosition(const ulong ticket, // 待管理的持仓单号
                      const double bid,   // 当前买价
                      const double ask);  // 当前卖价

public:
  CTieredTrailingStop(); // 构造函数
  int Init(const bool enabled,             // 是否启用移动止损
           const double trigger1Points,    // 第一档盈利触发点数
           const double lock1Points,       // 第一档锁定利润点数
           const double trigger2Points,    // 第二档盈利触发点数
           const double lock2Points,       // 第二档锁定利润点数
           const double trigger3Points,    // 第三档盈利触发点数
           const double lock3Points,       // 第三档锁定利润点数
           const ulong magicNumber,        // EA 魔术号
           const int deviationPoints);     // 最大滑点（点）
  void ManagePositions();                  // 管理本 EA 的全部持仓
};

//+------------------------------------------------------------------+
//| 构造函数：初始化所有成员变量                                     |
//+------------------------------------------------------------------+
CTieredTrailingStop::CTieredTrailingStop()
{
  m_enabled = false;          // 初始不启用移动止损
  m_trigger1Points = 0.0;     // 初始第一档触发点为 0
  m_lock1Points = 0.0;        // 初始第一档锁定利润为 0
  m_trigger2Points = 0.0;     // 初始第二档触发点为 0
  m_lock2Points = 0.0;        // 初始第二档锁定利润为 0
  m_trigger3Points = 0.0;     // 初始第三档触发点为 0
  m_lock3Points = 0.0;        // 初始第三档锁定利润为 0
  m_magicNumber = 0;          // 初始魔术号为 0
  m_deviationPoints = 0;      // 初始允许滑点为 0
}

//+------------------------------------------------------------------+
//| 初始化移动止损参数                                               |
//+------------------------------------------------------------------+
int CTieredTrailingStop::Init(const bool enabled,          // enabled：是否启用移动止损
                              const double trigger1Points, // trigger1Points：第一档触发点数
                              const double lock1Points,    // lock1Points：第一档锁定点数
                              const double trigger2Points, // trigger2Points：第二档触发点数
                              const double lock2Points,    // lock2Points：第二档锁定点数
                              const double trigger3Points, // trigger3Points：第三档触发点数
                              const double lock3Points,    // lock3Points：第三档锁定点数
                              const ulong magicNumber,     // magicNumber：EA 魔术号
                              const int deviationPoints)   // deviationPoints：最大滑点
{
  m_enabled = enabled;                  // 保存启用状态
  m_trigger1Points = trigger1Points;    // 保存第一档触发点数
  m_lock1Points = lock1Points;          // 保存第一档锁定利润点数
  m_trigger2Points = trigger2Points;    // 保存第二档触发点数
  m_lock2Points = lock2Points;          // 保存第二档锁定利润点数
  m_trigger3Points = trigger3Points;    // 保存第三档触发点数
  m_lock3Points = lock3Points;          // 保存第三档锁定利润点数
  m_magicNumber = magicNumber;          // 保存 EA 魔术号
  m_deviationPoints = deviationPoints;  // 保存修改止损最大滑点

  if (!m_enabled)
    return INIT_SUCCEEDED;

  if (m_trigger1Points <= 0.0 ||
      m_trigger2Points <= m_trigger1Points ||
      m_trigger3Points <= m_trigger2Points)
  {
    Print("移动止损参数错误：三档触发点数必须严格递增且均大于 0。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (m_lock1Points < 0.0 ||
      m_lock2Points < m_lock1Points ||
      m_lock3Points < m_lock2Points)
  {
    Print("移动止损参数错误：锁定利润点数不能为负，且必须逐档递增。");
    return INIT_PARAMETERS_INCORRECT;
  }
  if (m_lock1Points >= m_trigger1Points ||
      m_lock2Points >= m_trigger2Points ||
      m_lock3Points >= m_trigger3Points)
  {
    Print("移动止损参数错误：每档锁定利润点数必须小于对应触发点数。");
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
  m_trade.SetAsyncMode(false);

  PrintFormat("移动止损初始化完成：%.0f点锁%.0f点，%.0f点锁%.0f点，%.0f点锁%.0f点。",
              m_trigger1Points, m_lock1Points,
              m_trigger2Points, m_lock2Points,
              m_trigger3Points, m_lock3Points);
  return INIT_SUCCEEDED;
}

//+------------------------------------------------------------------+
//| 管理本 EA 在当前品种上的全部持仓                                 |
//+------------------------------------------------------------------+
void CTieredTrailingStop::ManagePositions()
{
  if (!m_enabled)
    return;

  const double bid = SymbolInfoDouble(_Symbol, SYMBOL_BID); // 当前买价
  const double ask = SymbolInfoDouble(_Symbol, SYMBOL_ASK); // 当前卖价
  if (bid <= 0.0 || ask <= 0.0)
    return;

  const int totalPositions = PositionsTotal(); // 当前账户持仓总数

  for (int index = totalPositions - 1; index >= 0; index--) // 遍历全部持仓
  {
    const ulong ticket = PositionGetTicket(index); // 当前遍历的持仓单号
    if (ticket == 0)
      continue;

    if (PositionGetString(POSITION_SYMBOL) != _Symbol ||
        PositionGetInteger(POSITION_MAGIC) != (long)m_magicNumber)
      continue;

   ManagePosition(ticket, bid, ask);
  }
}

//+------------------------------------------------------------------+
//| 根据当前盈利档位移动单个持仓的止损                               |
//+------------------------------------------------------------------+
void CTieredTrailingStop::ManagePosition(const ulong ticket, // ticket：待管理的持仓单号
                                         const double bid,   // bid：当前买价
                                         const double ask)   // ask：当前卖价
{
  const long positionType = PositionGetInteger(POSITION_TYPE);        // 当前持仓方向
  const double openPrice = PositionGetDouble(POSITION_PRICE_OPEN);    // 当前持仓开仓价
  const double currentStopLoss = PositionGetDouble(POSITION_SL);      // 当前止损价
  const double currentTakeProfit = PositionGetDouble(POSITION_TP);    // 当前止盈价
  if (openPrice <= 0.0)
    return;

  // 统一按一手的账户货币毛利计量，与实际持仓手数无关。
  const double tickSize = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE);
  const double tickValue = SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE_PROFIT);
  if (tickSize <= 0.0 || tickValue <= 0.0)
    return;
  const double pricePerUnit = tickSize / tickValue;
  double profitPoints = 0.0;       // 当前持仓盈利点数
  double targetLockPoints = 0.0;   // 当前档位要求锁定的利润点数
  int reachedTier = 0;             // 当前达到的移动止损档位
  double targetStopLoss = 0.0;     // 计算出的目标止损价

  if (positionType == POSITION_TYPE_BUY)
  {
    profitPoints = (bid - openPrice) / pricePerUnit; // 多单按买价计算盈利点数
    if (profitPoints >= m_trigger3Points)
    {
      targetLockPoints = m_lock3Points; // 使用第三档锁定利润
      reachedTier = 3;                  // 标记已达到第三档
    }
    else if (profitPoints >= m_trigger2Points)
    {
      targetLockPoints = m_lock2Points; // 使用第二档锁定利润
      reachedTier = 2;                  // 标记已达到第二档
    }
    else if (profitPoints >= m_trigger1Points)
    {
      targetLockPoints = m_lock1Points; // 使用第一档锁定利润
      reachedTier = 1;                  // 标记已达到第一档
    }
    else
      return;

    targetStopLoss = NormalizeDouble(MathFloor((openPrice + targetLockPoints * pricePerUnit) / tickSize + 1e-9) * tickSize, _Digits); // 多单目标止损
  }
  else if (positionType == POSITION_TYPE_SELL)
  {
    profitPoints = (openPrice - ask) / pricePerUnit; // 空单按卖价计算盈利点数
    if (profitPoints >= m_trigger3Points)
    {
      targetLockPoints = m_lock3Points; // 使用第三档锁定利润
      reachedTier = 3;                  // 标记已达到第三档
    }
    else if (profitPoints >= m_trigger2Points)
    {
      targetLockPoints = m_lock2Points; // 使用第二档锁定利润
      reachedTier = 2;                  // 标记已达到第二档
    }
    else if (profitPoints >= m_trigger1Points)
    {
      targetLockPoints = m_lock1Points; // 使用第一档锁定利润
      reachedTier = 1;                  // 标记已达到第一档
    }
    else
      return;

    targetStopLoss = NormalizeDouble(MathCeil((openPrice - targetLockPoints * pricePerUnit) / tickSize - 1e-9) * tickSize, _Digits); // 空单目标止损
  }
  else
    return;

  const long stopLevelPoints = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_STOPS_LEVEL);   // 经纪商最小止损距离
  const long freezeLevelPoints = SymbolInfoInteger(_Symbol, SYMBOL_TRADE_FREEZE_LEVEL); // 经纪商冻结距离
  const double minimumDistance = (double)MathMax(stopLevelPoints, freezeLevelPoints) * _Point; // 最小有效距离
  const double comparisonTolerance = _Point / 2.0; // 比较止损改善时使用的价格容差
  bool canModify = false;                           // 当前目标止损是否满足修改条件

  if (positionType == POSITION_TYPE_BUY)
  {
    canModify = (targetStopLoss <= bid - minimumDistance); // 多单止损需低于买价足够距离
    if (canModify && currentStopLoss > 0.0)
      canModify = (targetStopLoss > currentStopLoss + comparisonTolerance); // 多单止损只能上移
  }
  else
  {
    canModify = (targetStopLoss >= ask + minimumDistance); // 空单止损需高于卖价足够距离
    if (canModify && currentStopLoss > 0.0)
      canModify = (targetStopLoss < currentStopLoss - comparisonTolerance); // 空单止损只能下移
  }

  if (!canModify)
    return;

  const bool modified = m_trade.PositionModify(ticket, targetStopLoss, currentTakeProfit); // 修改止损执行结果
  if (modified)
  {
    PrintFormat("移动止损成功：持仓=%I64u，第%d档，每手盈利=%.2f，目标锁利=%.2f，止损=%.*f。",
                ticket, reachedTier, profitPoints, targetLockPoints, _Digits, targetStopLoss);
  }
  else
  {
    PrintFormat("移动止损失败：持仓=%I64u，第%d档，retcode=%d，止损=%.*f。",
                ticket, reachedTier, m_trade.ResultRetcode(), _Digits, targetStopLoss);
  }
}

#endif // __TIERED_TRAILING_STOP_MQH__
//+------------------------------------------------------------------+