//+------------------------------------------------------------------+
//|                                                    MarketState.mqh |
//|     趋势对冲马丁最终版：ADX/DI 分段、自算防重绘 ZigZag、ATR 取值      |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __FINAL_MARKET_STATE_MQH__
#define __FINAL_MARKET_STATE_MQH__

#include "Enums.mqh"

/// @brief 市场状态计算器：负责 ADX/DI/ATR 句柄生命周期与自算 ZigZag 拐点。
class CMarketState
  {
private:
   string            m_symbol;         ///< 品种名称
   ENUM_TIMEFRAMES   m_tfTrend;        ///< 趋势判定周期（H1）
   ENUM_TIMEFRAMES   m_tfEntry;        ///< 进场执行周期（M15）
   SInputs           m_in;             ///< 输入参数集合

   int               m_hADX;           ///< ADX 指标句柄（0=主线，1=+DI，2=-DI）
   int               m_hATR;           ///< ATR 指标句柄

   double            m_lastHigh;       ///< 最近一个已确认 ZigZag 高点价格
   double            m_prevHigh;       ///< 前一个已确认 ZigZag 高点价格
   double            m_lastLow;        ///< 最近一个已确认 ZigZag 低点价格
   double            m_prevLow;        ///< 前一个已确认 ZigZag 低点价格
   datetime          m_zzCacheBarTime; ///< ZigZag 缓存的已收盘 H1 K 线时间

   /// @brief 从指标缓冲区读取指定数量数值并校验有效性。
   /// @param handle 指标句柄。
   /// @param bufferNum 缓冲区编号。
   /// @param count 需要读取的数量（物理索引 0=当前 K 线，1=最近已收盘 K 线）。
   /// @param values 输出：读取值数组。
   /// @return 数据足够且全部有效时返回 true。
   bool              ReadBuffer(const int handle, const int bufferNum, const int count, double &values[]);

   /// @brief 重算自算 ZigZag 拐点并刷新最近两个高低点缓存。
   void              RebuildZigZag();

   /// @brief 确保 ZigZag 缓存对应当前已收盘 H1 K 线，必要时重算。
   /// @return 已得到至少一个有效拐点时返回 true。
   bool              EnsureZigZag();

public:
   /// @brief 构造并复位句柄与缓存。
   CMarketState();

   /// @brief 析构并释放句柄。
   ~CMarketState();

   /// @brief 初始化：创建 ADX/ATR 句柄并首次计算 ZigZag。
   /// @param symbol 品种名称。
   /// @param tfTrend 趋势判定周期。
   /// @param tfEntry 进场执行周期。
   /// @param inputs 输入参数集合。
   /// @return 句柄创建成功返回 true。
   bool              Init(const string symbol,
                          const ENUM_TIMEFRAMES tfTrend,
                          const ENUM_TIMEFRAMES tfEntry,
                          const SInputs &inputs);

   /// @brief 释放全部指标句柄并复位。
   void              Deinit();

   /// @brief 获取趋势判定周期。
   /// @return 趋势判定周期。
   ENUM_TIMEFRAMES   GetTrendTimeframe();

   /// @brief 获取进场执行周期。
   /// @return 进场执行周期。
   ENUM_TIMEFRAMES   GetEntryTimeframe();

   /// @brief 读取最近已收盘 ADX 主线值。
   /// @return ADX 值；数据不足返回 -1。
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
   ENUM_ADX_REGIME   GetAdxRegime();

   /// @brief 按 +DI/-DI 返回方向倾向。
   /// @return 多头/空头/中性。
   ENUM_SIDE         GetDiSide();

   /// @brief 读取最近已收盘 ATR 值。
   /// @return ATR 值；数据不足返回 -1。
   double            GetAtrValue();

   /// @brief 读取最近已收盘 H1 收盘价。
   /// @return 收盘价；数据不足返回 0。
   double            GetTrendCloseShift1();

   /// @brief 获取最近一个已确认 ZigZag 高点。
   /// @return 高点价格；无有效拐点返回 0。
   double            GetLastHigh();

   /// @brief 获取前一个已确认 ZigZag 高点。
   /// @return 高点价格；无有效拐点返回 0。
   double            GetPrevHigh();

   /// @brief 获取最近一个已确认 ZigZag 低点。
   /// @return 低点价格；无有效拐点返回 0。
   double            GetLastLow();

   /// @brief 获取前一个已确认 ZigZag 低点。
   /// @return 低点价格；无有效拐点返回 0。
   double            GetPrevLow();

   /// @brief 判断是否出现趋势反转共振信号（DI 交叉 + ZigZag 结构 + 价格破位）。
   /// @return 反转信号类型；无信号返回 REVERSAL_NONE。
   ENUM_REVERSAL_SIGNAL GetReversalSignal();

   /// @brief 判断首单突破方向（DI 方向 + 价格突破最近确认 ZigZag 高/低点）。
   /// @return 首单方向；无信号返回 SIDE_NONE。
   ENUM_SIDE         GetBreakoutEntrySide();
  };

//+------------------------------------------------------------------+
//| 构造 / 析构                                                        |
//+------------------------------------------------------------------+
CMarketState::CMarketState()
  {
   m_hADX = INVALID_HANDLE;
   m_hATR = INVALID_HANDLE;
   m_lastHigh = 0.0;
   m_prevHigh = 0.0;
   m_lastLow  = 0.0;
   m_prevLow  = 0.0;
   m_zzCacheBarTime = 0;
  }

CMarketState::~CMarketState()
  {
   Deinit();
  }

//+------------------------------------------------------------------+
//| 初始化                                                             |
//+------------------------------------------------------------------+
bool CMarketState::Init(const string symbol,
                        const ENUM_TIMEFRAMES tfTrend,
                        const ENUM_TIMEFRAMES tfEntry,
                        const SInputs &inputs)
  {
   m_symbol  = symbol;
   m_tfTrend = tfTrend;
   m_tfEntry = tfEntry;
   m_in      = inputs;

   m_hADX = iADX(m_symbol, m_tfTrend, inputs.adxPeriod);
   m_hATR = iATR(m_symbol, m_tfTrend, inputs.reduceAtrPeriod);
   if(m_hADX == INVALID_HANDLE || m_hATR == INVALID_HANDLE)
     {
      Deinit();
      return false;
     }

   m_zzCacheBarTime = 0;
   RebuildZigZag();
   return true;
  }

//+------------------------------------------------------------------+
//| 释放句柄                                                           |
//+------------------------------------------------------------------+
void CMarketState::Deinit()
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
  }

//+------------------------------------------------------------------+
//| 周期访问器                                                          |
//+------------------------------------------------------------------+
ENUM_TIMEFRAMES CMarketState::GetTrendTimeframe()
  {
   return m_tfTrend;
  }

ENUM_TIMEFRAMES CMarketState::GetEntryTimeframe()
  {
   return m_tfEntry;
  }

//+------------------------------------------------------------------+
//| 缓冲区读取                                                          |
//+------------------------------------------------------------------+
bool CMarketState::ReadBuffer(const int handle, const int bufferNum, const int count, double &values[])
  {
   if(handle == INVALID_HANDLE)
      return false;

   ArrayResize(values, count);
   ResetLastError();
   if(BarsCalculated(handle) < count)
      return false;

   ResetLastError();
   int copied = CopyBuffer(handle, bufferNum, 0, count, values);
   if(copied < count)
      return false;

   for(int i = 0; i < count; ++i)
     {
      if(!MathIsValidNumber(values[i]))
         return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| ADX 主线                                                            |
//+------------------------------------------------------------------+
double CMarketState::GetAdxValue()
  {
   double values[3];
   if(!ReadBuffer(m_hADX, 0, 3, values))
      return -1.0;
   return values[1];
  }

//+------------------------------------------------------------------+
//| +DI/-DI 数值                                                       |
//+------------------------------------------------------------------+
bool CMarketState::GetDiValues(double &plusCurr, double &minusCurr, double &plusPrev, double &minusPrev)
  {
   double plus[3];
   double minus[3];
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
double CMarketState::GetAtrValue()
  {
   double values[2];
   if(!ReadBuffer(m_hATR, 0, 2, values))
      return -1.0;
   return values[1];
  }

//+------------------------------------------------------------------+
//| H1 已收盘收盘价                                                     |
//+------------------------------------------------------------------+
double CMarketState::GetTrendCloseShift1()
  {
   double close[];
   ArrayResize(close, 2);
   ResetLastError();
   if(CopyClose(m_symbol, m_tfTrend, 0, 2, close) < 2)
      return 0.0;
   if(!MathIsValidNumber(close[1]))
      return 0.0;
   return close[1];
  }

//+------------------------------------------------------------------+
//| ZigZag 重算                                                        |
//+------------------------------------------------------------------+
void CMarketState::RebuildZigZag()
  {
   m_lastHigh = 0.0;
   m_prevHigh = 0.0;
   m_lastLow  = 0.0;
   m_prevLow  = 0.0;

   int depth = m_in.zigzagDepth;
   if(depth <= 0)
      return;

   int need = depth * 2 + 10;
   MqlRates rates[];
   ResetLastError();
   if(CopyRates(m_symbol, m_tfTrend, 0, need, rates) < need)
      return;

   double point = SymbolInfoDouble(m_symbol, SYMBOL_POINT);
   if(point <= 0.0)
      return;
   double dev = (double)m_in.zigzagDeviation * point;

   double highs[];
   double lows[];
   ArrayResize(highs, 0);
   ArrayResize(lows, 0);

   int lastHighIdx = 1000000;
   int lastLowIdx  = 1000000;

   // 从旧到新扫描，窗口为左右各 depth 根 K 线；右窗已收盘，保证防重绘。
   for(int i = need - 1 - depth; i >= depth + 1; --i)
     {
      if(!MathIsValidNumber(rates[i].high) || !MathIsValidNumber(rates[i].low))
         continue;

      // 确认高点：窗口内唯一最大值
      bool isHigh = true;
      for(int j = i - depth; j <= i + depth; ++j)
        {
         if(j == i)
            continue;
         if(MathIsValidNumber(rates[j].high) && rates[j].high >= rates[i].high)
           {
            isHigh = false;
            break;
           }
        }
      if(isHigh)
        {
         bool farOk = (lastHighIdx == 1000000) ? true : ((lastHighIdx - i) >= m_in.zigzagBackstep);
         bool devOk = true;
         int lowCount = ArraySize(lows);
         if(lowCount > 0)
            devOk = (rates[i].high - lows[lowCount - 1]) >= dev;
         if(farOk && devOk)
           {
            int n = ArraySize(highs);
            ArrayResize(highs, n + 1);
            highs[n] = rates[i].high;
            lastHighIdx = i;
           }
        }

      // 确认低点：窗口内唯一最小值
      bool isLow = true;
      for(int j = i - depth; j <= i + depth; ++j)
        {
         if(j == i)
            continue;
         if(MathIsValidNumber(rates[j].low) && rates[j].low <= rates[i].low)
           {
            isLow = false;
            break;
           }
        }
      if(isLow)
        {
         bool farOk = (lastLowIdx == 1000000) ? true : ((lastLowIdx - i) >= m_in.zigzagBackstep);
         bool devOk = true;
         int highCount = ArraySize(highs);
         if(highCount > 0)
            devOk = (highs[highCount - 1] - rates[i].low) >= dev;
         if(farOk && devOk)
           {
            int n = ArraySize(lows);
            ArrayResize(lows, n + 1);
            lows[n] = rates[i].low;
            lastLowIdx = i;
           }
        }
     }

   int highCount = ArraySize(highs);
   if(highCount >= 1)
      m_lastHigh = highs[highCount - 1];
   if(highCount >= 2)
      m_prevHigh = highs[highCount - 2];

   int lowCount = ArraySize(lows);
   if(lowCount >= 1)
      m_lastLow = lows[lowCount - 1];
   if(lowCount >= 2)
      m_prevLow = lows[lowCount - 2];
  }

//+------------------------------------------------------------------+
//| ZigZag 缓存更新                                                     |
//+------------------------------------------------------------------+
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
double CMarketState::GetLastHigh()
  {
   EnsureZigZag();
   return m_lastHigh;
  }

double CMarketState::GetPrevHigh()
  {
   EnsureZigZag();
   return m_prevHigh;
  }

double CMarketState::GetLastLow()
  {
   EnsureZigZag();
   return m_lastLow;
  }

double CMarketState::GetPrevLow()
  {
   EnsureZigZag();
   return m_prevLow;
  }

//+------------------------------------------------------------------+
//| 反转信号                                                            |
//+------------------------------------------------------------------+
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