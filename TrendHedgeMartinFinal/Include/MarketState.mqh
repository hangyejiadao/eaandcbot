//+------------------------------------------------------------------+
//|                                                    MarketState.mqh |
//|        趋势对冲马丁最终版：H1 ADX/DI 分段、ATR 取值                  |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __FINAL_MARKET_STATE_MQH__
#define __FINAL_MARKET_STATE_MQH__

#include "Enums.mqh"

/// @brief 市场状态计算器：负责 ADX/DI/ATR 句柄生命周期与已收盘 K 线信号读取。
class CMarketState
  {
private:
   string            m_symbol;         ///< 品种名称
   ENUM_TIMEFRAMES   m_tfTrend;        ///< 趋势判定周期（H1）
   ENUM_TIMEFRAMES   m_tfEntry;        ///< 进场执行周期（M15）
   SInputs           m_in;             ///< 输入参数集合

   int               m_hADX;           ///< H1 ADX 指标句柄（0=主线，1=+DI，2=-DI）
   int               m_hATR;           ///< ATR 指标句柄

   /// @brief 从指标缓冲区读取指定数量数值并校验有效性。
   /// @param handle 指标句柄。
   /// @param bufferNum 缓冲区编号（ADX 0=MAIN_LINE、1=PLUSDI_LINE、2=MINUSDI_LINE；ATR 0=ATR）。
   /// @param count 需要读取的数量（series 索引：0=当前 K 线，1=最近已收盘 K 线）。
   /// @param values 输出：读取值数组，读取后按 series 顺序取值。
   /// @return 数据足够且全部有效时返回 true。
   /// @note 使用已收盘 K 线；数据不足时返回 false。
   bool              ReadBuffer(const int handle, const int bufferNum, const int count, double &values[]);

public:
   /// @brief 构造市场状态对象：初始化全部指标句柄为无效句柄。
   CMarketState();

   /// @brief 析构市场状态对象：释放全部指标句柄，确保资源成对回收。
   ~CMarketState();

   /// @brief 初始化市场状态：创建 ADX/ATR 句柄。
   /// @param symbol 品种名称。
   /// @param tfTrend 趋势判定周期。
   /// @param tfEntry 进场执行周期（仅用于首单防重复的 K 线时间基准）。
   /// @param inputs 输入参数集合。
   /// @return 全部指标句柄均创建成功时返回 true；任一句柄创建失败则先释放已建资源并返回 false。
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
   /// @note 数据来源：`m_tfTrend` shift=1，缓冲区 0=MAIN_LINE。
   double            GetAdxValue();

   /// @brief 读取 +DI/-DI 最近两根已收盘 K 线数值。
   /// @param plusCurr 输出：+DI shift=1。
   /// @param minusCurr 输出：-DI shift=1。
   /// @param plusPrev 输出：+DI shift=2。
   /// @param minusPrev 输出：-DI shift=2。
   /// @return 数据足够时返回 true。
   /// @note 数据来源：`m_tfTrend`，缓冲区 1=PLUSDI_LINE、2=MINUSDI_LINE。
   bool              GetDiValues(double &plusCurr, double &minusCurr, double &plusPrev, double &minusPrev);

   /// @brief 按 ADX 阈值返回市场状态分段。
   /// @return 震荡/中等趋势/强趋势；ADX 数据不足返回震荡分段以避免误判强趋势。
   ENUM_ADX_REGIME   GetAdxRegime();

   /// @brief 按 +DI/-DI 返回方向倾向。
   /// @return 多头/空头/中性；+DI == -DI 或数据不足返回中性。
   /// @note 使用 `m_tfTrend` shift=1 已收盘 K 线。
   ENUM_SIDE         GetDiSide();

   /// @brief 读取最近已收盘 ATR 值。
   /// @return ATR 值（报价货币）；数据不足返回 -1。
   double            GetAtrValue();

   /// @brief 判断是否出现趋势反转信号（+DI/-DI 当前方向反向关系）。
   /// @return 反转信号类型；+DI == -DI 或数据不足返回 REVERSAL_NONE。
   /// @note 已不使用 ZigZag；数据来源为 `m_tfTrend` shift=1 已收盘 K 线，DI 反向关系持续期间保持有效。
   ENUM_REVERSAL_SIGNAL GetReversalSignal();
  };

//+------------------------------------------------------------------+
//| 构造 / 析构                                                        |
//+------------------------------------------------------------------+
   /// @brief 构造市场状态对象：初始化全部指标句柄为无效句柄，保证未初始化时不可用。
CMarketState::CMarketState()
  {
   m_hADX = INVALID_HANDLE;
   m_hATR = INVALID_HANDLE;
  }

   /// @brief 析构市场状态对象：释放全部指标句柄，确保资源成对回收。
CMarketState::~CMarketState()
  {
   ReleaseMarketState();
  }

//+------------------------------------------------------------------+
//| 初始化                                                             |
//+------------------------------------------------------------------+
   /// @brief 初始化市场状态：创建 ADX/ATR 句柄。
   /// @param symbol 品种名称。
   /// @param tfTrend 趋势判定周期。
   /// @param tfEntry 进场执行周期（仅用于首单防重复的 K 线时间基准）。
   /// @param inputs 输入参数集合。
   /// @return 全部指标句柄均创建成功时返回 true；任一句柄创建失败则先释放已建资源并返回 false。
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
   if(m_hADX == INVALID_HANDLE || m_hATR == INVALID_HANDLE)
     {
      ReleaseMarketState();
      return false;
     }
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
   /// @param handle 指标句柄。
   /// @param bufferNum 缓冲区编号（ADX 0=MAIN_LINE、1=PLUSDI_LINE、2=MINUSDI_LINE；ATR 0=ATR）。
   /// @param count 需要读取的数量（series 索引：0=当前 K 线，1=最近已收盘 K 线）。
   /// @param values 输出：读取值数组，读取后按 series 顺序取值。
   /// @return 数据足够且全部有效时返回 true。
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
      if(!MathIsValidNumber(values[i]))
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
//| 反转信号                                                            |
//+------------------------------------------------------------------+
   /// @brief 判断是否出现趋势反转信号（+DI/-DI 当前方向反向关系）。
ENUM_REVERSAL_SIGNAL CMarketState::GetReversalSignal()
  {
   double plusCurr = 0.0;
   double minusCurr = 0.0;
   double plusPrev = 0.0;
   double minusPrev = 0.0;
   if(!GetDiValues(plusCurr, minusCurr, plusPrev, minusPrev))
      return REVERSAL_NONE;

   // 多头持仓要求 DI 空头关系；空头持仓要求 DI 多头关系，相等或数据不足为中性。
   if(plusCurr < minusCurr)
      return REVERSAL_TO_SHORT;
   if(plusCurr > minusCurr)
      return REVERSAL_TO_LONG;
   return REVERSAL_NONE;
  }

#endif
