//+------------------------------------------------------------------+
//|                                                    MarketState.mqh |
//|     趋势对冲马丁最终版：ADX/DI 分段、ZigZag 指标取值、ATR 取值      |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __FINAL_MARKET_STATE_MQH__
#define __FINAL_MARKET_STATE_MQH__

#include "Enums.mqh"

#define FINAL_ZZ_READ_BARS 500 ///< 从 ZigZag 指标读取的已收盘 H1 最大 K 线根数（根）

/// @brief 市场状态计算器：负责 ADX/DI/ATR/ZigZag 句柄生命周期与拐点读取。
class CMarketState
  {
private:
   string            m_symbol;         ///< 品种名称
   ENUM_TIMEFRAMES   m_tfTrend;        ///< 趋势判定周期（H1）
   ENUM_TIMEFRAMES   m_tfEntry;        ///< 进场执行周期（M15）
   SInputs           m_in;             ///< 输入参数集合

   int               m_hADX;           ///< ADX 指标句柄（0=主线，1=+DI，2=-DI）
   int               m_hATR;           ///< ATR 指标句柄
   int               m_hZigZag;        ///< ZigZag 指标句柄（0=主线）

   double            m_lastHigh;       ///< 最近一个已确认 ZigZag 高点价格
   double            m_prevHigh;       ///< 前一个已确认 ZigZag 高点价格
   double            m_lastLow;        ///< 最近一个已确认 ZigZag 低点价格
   double            m_prevLow;        ///< 前一个已确认 ZigZag 低点价格
   datetime          m_zzCacheBarTime; ///< ZigZag 缓存的已收盘 H1 K 线时间

   /// @brief 从指标缓冲区读取指定数量数值并校验有效性。
   /// @param handle 指标句柄。
   /// @param bufferNum 缓冲区编号。
   /// @param count 需要读取的数量（series 索引：0=当前 K 线，1=最近已收盘 K 线）。
   /// @param values 输出：读取值数组，读取后按 series 顺序取值。
   /// @return 数据足够且全部有效时返回 true。
   /// @note 使用已收盘 K 线；数据不足时返回 false。
   bool              ReadBuffer(const int handle, const int bufferNum, const int count, double &values[]);

   /// @brief 从 ZigZag 指标缓冲区刷新最近两个高点与低点缓存。
   void              RebuildZigZag();

   /// @brief 确保 ZigZag 缓存对应当前已收盘 H1 K 线，必要时重新读取。
   /// @return 已得到至少一个有效拐点时返回 true。
   bool              EnsureZigZag();

public:
   /// @brief 构造并复位句柄与缓存。
   CMarketState();

   /// @brief 析构并释放句柄。
   ~CMarketState();

   /// @brief 初始化：创建 ADX/ATR/ZigZag 句柄并首次读取 ZigZag。
   /// @param symbol 品种名称。
   /// @param tfTrend 趋势判定周期。
   /// @param tfEntry 进场执行周期。
   /// @param inputs 输入参数集合。
   /// @return 句柄创建成功返回 true。
   bool              InitializeMarketState(const string symbol,
                          const ENUM_TIMEFRAMES tfTrend,
                          const ENUM_TIMEFRAMES tfEntry,
                          const SInputs &inputs);

   /// @brief 释放全部指标句柄并复位。
   void              ReleaseMarketState();

   /// @brief 获取趋势判定周期。
   /// @return 趋势判定周期。
   ENUM_TIMEFRAMES   GetTrendTimeframe();

   /// @brief 获取进场执行周期。
   /// @return 进场执行周期。
   ENUM_TIMEFRAMES   GetEntryTimeframe();

   /// @brief 读取最近已收盘 ADX 主线值。
   /// @return ADX 值；数据不足返回 -1。
   /// @note 数据来源：读取最近已收盘 ADX 主线值。
   double            GetAdxValue();

   /// @brief 读取 +DI/-DI 最近两根已收盘 K 线数值。
   /// @param plusCurr 输出：+DI shift=1。
   /// @param minusCurr 输出：-DI shift=1。
   /// @param plusPrev 输出：+DI shift=2。
   /// @param minusPrev 输出：-DI shift=2。
   /// @return 数据足够时返回 true。
   bool              GetDiValues(double &plusCurr, double &minusCurr, double &plusPrev, double &minusPrev);

   /// @brief 按 ADX 阈值返回市场状态分段。
   /// @return 震荡/中等趋势/强趋势。
   /// @note 数据来源：按 ADX 阈值返回市场状态分段。
   ENUM_ADX_REGIME   GetAdxRegime();

   /// @brief 按 +DI/-DI 返回方向倾向。
   /// @return 多头/空头/中性。
   ENUM_SIDE         GetDiSide();

   /// @brief 读取最近已收盘 ATR 值。
   /// @return ATR 值；数据不足返回 -1。
   double            GetAtrValue();

   /// @brief 读取最近已收盘 H1 收盘价。
   /// @return 收盘价；数据不足返回 0。
   /// @note 数据来源：读取最近已收盘 H1 收盘价。
   double            GetTrendCloseShift1();

   /// @brief 获取最近一个已确认 ZigZag 高点。
   /// @return 高点价格；无有效拐点返回 0。
   double            GetLastHigh();

   /// @brief 获取前一个已确认 ZigZag 高点。
   /// @return 高点价格；无有效拐点返回 0。
   double            GetPrevHigh();

   /// @brief 获取最近一个已确认 ZigZag 低点。
   /// @return 低点价格；无有效拐点返回 0。
   /// @note 数据来源：获取最近一个已确认 ZigZag 低点。
   double            GetLastLow();

   /// @brief 获取前一个已确认 ZigZag 低点。
   /// @return 低点价格；无有效拐点返回 0。
   double            GetPrevLow();

   /// @brief 判断是否出现趋势反转共振信号（DI 交叉 + ZigZag 结构 + 价格破位）。
   /// @return 反转信号类型；无信号返回 REVERSAL_NONE。
   ENUM_REVERSAL_SIGNAL GetReversalSignal();

   /// @brief 判断首单突破方向（DI 方向 + 价格突破最近确认 ZigZag 高/低点）。
   /// @return 首单方向；无信号返回 SIDE_NONE。
   /// @note 数据来源：判断首单突破方向（DI 方向 + 价格突破最近确认 ZigZag 高/低点）。
   /// @note 数据来源：判断是否出现趋势反转共振信号（DI 交叉 + ZigZag 结构 + 价格破位）。
   /// @note 数据来源：获取前一个已确认 ZigZag 低点。
   /// @note 数据来源：获取前一个已确认 ZigZag 高点。
   /// @note 数据来源：获取最近一个已确认 ZigZag 高点。
   /// @note 数据来源：读取最近已收盘 ATR 值。
   /// @note 数据来源：按 +DI/-DI 返回方向倾向。
   /// @note 数据来源：读取 +DI/-DI 最近两根已收盘 K 线数值。
   ENUM_SIDE         GetBreakoutEntrySide();
  };

//+------------------------------------------------------------------+
//| 构造 / 析构                                                        |
//+------------------------------------------------------------------+
   /// @brief 构造市场状态对象：初始化全部指标句柄为无效句柄并清零 ZigZag 缓存。
CMarketState::CMarketState()
  {
   m_hADX = INVALID_HANDLE;
   m_hATR = INVALID_HANDLE;
   m_hZigZag = INVALID_HANDLE;
   m_lastHigh = 0.0;
   m_prevHigh = 0.0;
   m_lastLow  = 0.0;
   m_prevLow  = 0.0;
   m_zzCacheBarTime = 0;
  }

   /// @brief 析构市场状态对象：释放全部指标句柄，确保资源成对回收。
CMarketState::~CMarketState()
  {
   ReleaseMarketState();
  }

//+------------------------------------------------------------------+
//| 初始化                                                             |
//+------------------------------------------------------------------+
   /// @brief 初始化市场状态：创建 ADX/ATR/ZigZag 句柄并首次读取 ZigZag。
bool CMarketState::InitializeMarketState(const string symbol,
                        const ENUM_TIMEFRAMES tfTrend,
                        const ENUM_TIMEFRAMES tfEntry,
                        const SInputs &inputs)
  {
   // 重复初始化时先释放旧句柄，避免句柄泄漏。
   ReleaseMarketState();
   m_symbol  = symbol;
   m_tfTrend = tfTrend;
   m_tfEntry = tfEntry;
   m_in      = inputs;

   m_hADX = iADX(m_symbol, m_tfTrend, inputs.adxPeriod);
   m_hATR = iATR(m_symbol, m_tfTrend, inputs.reduceAtrPeriod);
   m_hZigZag = iCustom(m_symbol, m_tfTrend, "Examples\\ZigZag",
                       inputs.zigzagDepth, inputs.zigzagDeviation, inputs.zigzagBackstep);
   if(m_hADX == INVALID_HANDLE || m_hATR == INVALID_HANDLE || m_hZigZag == INVALID_HANDLE)
     {
      ReleaseMarketState();
      return false;
     }

   m_zzCacheBarTime = 0;
   RebuildZigZag();
   return true;
  }

//+------------------------------------------------------------------+
//| 释放句柄                                                           |
//+------------------------------------------------------------------+
   /// @brief 释放全部指标句柄并复位。
void CMarketState::ReleaseMarketState()
  {
   if(m_hADX != INVALID_HANDLE)
     {
      IndicatorRelease(m_hADX);
      m_hADX = INVALID_HANDLE;
     }
   if(m_hATR != INVALID_HANDLE)
     {
      IndicatorRelease(m_hATR);
      m_hATR = INVALID_HANDLE;
     }
   if(m_hZigZag != INVALID_HANDLE)
     {
      IndicatorRelease(m_hZigZag);
      m_hZigZag = INVALID_HANDLE;
     }
   m_lastHigh = 0.0;
   m_prevHigh = 0.0;
   m_lastLow  = 0.0;
   m_prevLow  = 0.0;
   m_zzCacheBarTime = 0;
  }

//+------------------------------------------------------------------+
//| 周期访问器                                                          |
//+------------------------------------------------------------------+
   /// @brief 获取趋势判定周期。
ENUM_TIMEFRAMES CMarketState::GetTrendTimeframe()
  {
   return m_tfTrend;
  }

   /// @brief 获取进场执行周期。
ENUM_TIMEFRAMES CMarketState::GetEntryTimeframe()
  {
   return m_tfEntry;
  }

//+------------------------------------------------------------------+
//| 缓冲区读取                                                          |
//+------------------------------------------------------------------+
   /// @brief 从指标缓冲区读取指定数量数值并校验有效性。
bool CMarketState::ReadBuffer(const int handle, const int bufferNum, const int count, double &values[])
  {
   if(handle == INVALID_HANDLE)
      return false;

   if(ArrayResize(values, count) < 0)
      return false;
   // 动态数组按 series 顺序读取：0=当前 K 线，1=最近已收盘 K 线。
   if(!ArraySetAsSeries(values, true))
      return false;
   ResetLastError();
   if(BarsCalculated(handle) < count)
      return false;

   ResetLastError();
   int copied = CopyBuffer(handle, bufferNum, 0, count, values);
   if(copied < count)
      return false;

   for(int i = 0; i < count; ++i)
     {
      if(!MathIsValidNumber(values[i]) || values[i] <= 0.0)
         return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| ADX 主线                                                            |
//+------------------------------------------------------------------+
   /// @brief 读取最近已收盘 ADX 主线值。
double CMarketState::GetAdxValue()
  {
   double values[];
   if(!ReadBuffer(m_hADX, 0, 3, values))
      return -1.0;
   return values[1];
  }

//+------------------------------------------------------------------+
//| +DI/-DI 数值                                                       |
//+------------------------------------------------------------------+
   /// @brief 读取 +DI/-DI 最近两根已收盘 K 线数值。
bool CMarketState::GetDiValues(double &plusCurr, double &minusCurr, double &plusPrev, double &minusPrev)
  {
   double plus[];
   double minus[];
   if(!ReadBuffer(m_hADX, 1, 3, plus))
      return false;
   if(!ReadBuffer(m_hADX, 2, 3, minus))
      return false;

   plusCurr  = plus[1];
   minusCurr = minus[1];
   plusPrev  = plus[2];
   minusPrev = minus[2];
   return true;
  }

//+------------------------------------------------------------------+
//| ADX 分段                                                           |
//+------------------------------------------------------------------+
   /// @brief 按 ADX 阈值返回市场状态分段。
ENUM_ADX_REGIME CMarketState::GetAdxRegime()
  {
   double adx = GetAdxValue();
   if(adx < 0.0)
      return REGIME_RANGING; // 数据不足时按震荡处理，避免误判强趋势
   if(adx >= 35.0)
      return REGIME_STRONG;
   if(adx >= 25.0)
      return REGIME_MODERATE;
   return REGIME_RANGING;
  }

//+------------------------------------------------------------------+
//| DI 方向                                                            |
//+------------------------------------------------------------------+
   /// @brief 按 +DI/-DI 返回方向倾向。
ENUM_SIDE CMarketState::GetDiSide()
  {
   double plusCurr = 0.0;
   double minusCurr = 0.0;
   double plusPrev = 0.0;
   double minusPrev = 0.0;
   if(!GetDiValues(plusCurr, minusCurr, plusPrev, minusPrev))
      return SIDE_NONE;

   if(plusCurr > minusCurr)
      return SIDE_LONG;
   if(plusCurr < minusCurr)
      return SIDE_SHORT;
   return SIDE_NONE;
  }

//+------------------------------------------------------------------+
//| ATR 值                                                             |
//+------------------------------------------------------------------+
   /// @brief 读取最近已收盘 ATR 值。
double CMarketState::GetAtrValue()
  {
   double values[];
   if(!ReadBuffer(m_hATR, 0, 2, values))
      return -1.0;
   return values[1];
  }

//+------------------------------------------------------------------+
//| H1 已收盘收盘价                                                     |
//+------------------------------------------------------------------+
   /// @brief 读取最近已收盘 H1 收盘价。
double CMarketState::GetTrendCloseShift1()
  {
   double close[];
   if(ArrayResize(close, 2) < 0)
      return 0.0;
   if(!ArraySetAsSeries(close, true))
      return 0.0;
   ResetLastError();
   if(CopyClose(m_symbol, m_tfTrend, 0, 2, close) < 2)
      return 0.0;
   if(!MathIsValidNumber(close[0]) || !MathIsValidNumber(close[1]) || close[0] <= 0.0 || close[1] <= 0.0)
      return 0.0;
   return close[1];
  }

//+------------------------------------------------------------------+
//| ZigZag 读取                                                        |
//+------------------------------------------------------------------+
   /// @brief 从 ZigZag 指标缓冲区刷新最近两个高点与低点缓存。
void CMarketState::RebuildZigZag()
  {
   m_lastHigh = 0.0;
   m_prevHigh = 0.0;
   m_lastLow  = 0.0;
   m_prevLow  = 0.0;

   if(m_hZigZag == INVALID_HANDLE)
      return;
   if(BarsCalculated(m_hZigZag) <= 1)
      return;

   double values[];
   if(!ArraySetAsSeries(values, true))
      return;
   ResetLastError();
   int copied = CopyBuffer(m_hZigZag, 0, 1, FINAL_ZZ_READ_BARS, values);
   if(copied < 2)
      return;

   // 从最新到最旧收集 ZigZag 主线的非零拐点价格。
   double pivots[];
   int pivotCount = 0;
   for(int i = 0; i < copied; ++i)
     {
      if(!MathIsValidNumber(values[i]) || values[i] <= 0.0)
         continue;
      int n = pivotCount;
      if(ArrayResize(pivots, n + 1) < 0)
         return;
      pivots[n] = values[i];
      pivotCount++;
     }
   if(pivotCount < 2)
      return;

   // ZigZag 主线上的非零值按高点/低点交替出现，从新到旧判断类型并保留最新两个高点与低点。
   int highCount = 0;
   int lowCount = 0;
   for(int i = 0; i < pivotCount; ++i)
     {
      bool isHigh = false;
      if(i + 1 < pivotCount)
         isHigh = (pivots[i] > pivots[i + 1]);
      else
         isHigh = (pivots[i] > pivots[i - 1]);

      if(isHigh)
        {
         if(highCount == 0)
            m_lastHigh = pivots[i];
         else if(highCount == 1)
            m_prevHigh = pivots[i];
         highCount++;
        }
      else
        {
         if(lowCount == 0)
            m_lastLow = pivots[i];
         else if(lowCount == 1)
            m_prevLow = pivots[i];
         lowCount++;
        }
     }
  }

//+------------------------------------------------------------------+
//| ZigZag 缓存更新                                                     |
//+------------------------------------------------------------------+
   /// @brief 确保 ZigZag 缓存对应当前已收盘 H1 K 线，必要时重新读取。
bool CMarketState::EnsureZigZag()
  {
   datetime barTime = iTime(m_symbol, m_tfTrend, 1);
   if(barTime != 0 && barTime == m_zzCacheBarTime)
      return (m_lastHigh > 0.0 || m_lastLow > 0.0);

   m_zzCacheBarTime = barTime;
   RebuildZigZag();
   return (m_lastHigh > 0.0 || m_lastLow > 0.0);
  }

//+------------------------------------------------------------------+
//| 拐点访问器                                                          |
//+------------------------------------------------------------------+
   /// @brief 获取最近一个已确认 ZigZag 高点。
double CMarketState::GetLastHigh()
  {
   EnsureZigZag();
   return m_lastHigh;
  }

   /// @brief 获取前一个已确认 ZigZag 高点。
double CMarketState::GetPrevHigh()
  {
   EnsureZigZag();
   return m_prevHigh;
  }

   /// @brief 获取最近一个已确认 ZigZag 低点。
double CMarketState::GetLastLow()
  {
   EnsureZigZag();
   return m_lastLow;
  }

   /// @brief 获取前一个已确认 ZigZag 低点。
double CMarketState::GetPrevLow()
  {
   EnsureZigZag();
   return m_prevLow;
  }

//+------------------------------------------------------------------+
//| 反转信号                                                            |
//+------------------------------------------------------------------+
   /// @brief 判断是否出现趋势反转共振信号（DI 交叉 + ZigZag 结构 + 价格破位）。
ENUM_REVERSAL_SIGNAL CMarketState::GetReversalSignal()
  {
   if(!EnsureZigZag())
      return REVERSAL_NONE;

   double plusCurr = 0.0;
   double minusCurr = 0.0;
   double plusPrev = 0.0;
   double minusPrev = 0.0;
   if(!GetDiValues(plusCurr, minusCurr, plusPrev, minusPrev))
      return REVERSAL_NONE;

   double close = GetTrendCloseShift1();
   if(!MathIsValidNumber(close) || close <= 0.0)
      return REVERSAL_NONE;

   // 多→空
   bool diCrossDown  = (plusCurr < minusCurr) && (plusPrev >= minusPrev);
   bool highsFalling = (m_prevHigh > 0.0 && m_lastHigh > 0.0 && m_lastHigh < m_prevHigh);
   bool priceBreakLow = (m_lastLow > 0.0 && close < m_lastLow);
   if(diCrossDown && highsFalling && priceBreakLow)
      return REVERSAL_TO_SHORT;

   // 空→多
   bool diCrossUp = (plusCurr > minusCurr) && (plusPrev <= minusPrev);
   bool lowsRising = (m_prevLow > 0.0 && m_lastLow > 0.0 && m_lastLow > m_prevLow);
   bool priceBreakHigh = (m_lastHigh > 0.0 && close > m_lastHigh);
   if(diCrossUp && lowsRising && priceBreakHigh)
      return REVERSAL_TO_LONG;

   return REVERSAL_NONE;
  }

//+------------------------------------------------------------------+
//| 首单突破方向                                                         |
//+------------------------------------------------------------------+
   /// @brief 判断首单突破方向（DI 方向 + 价格突破最近确认 ZigZag 高/低点）。
ENUM_SIDE CMarketState::GetBreakoutEntrySide()
  {
   if(!EnsureZigZag())
      return SIDE_NONE;

   ENUM_SIDE side = GetDiSide();
   if(side == SIDE_NONE)
      return SIDE_NONE;

   double close = GetTrendCloseShift1();
   if(!MathIsValidNumber(close) || close <= 0.0)
      return SIDE_NONE;

   if(side == SIDE_LONG && m_lastHigh > 0.0 && close > m_lastHigh)
      return SIDE_LONG;
   if(side == SIDE_SHORT && m_lastLow > 0.0 && close < m_lastLow)
      return SIDE_SHORT;
   return SIDE_NONE;
  }

#endif