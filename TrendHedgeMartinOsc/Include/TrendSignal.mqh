//+------------------------------------------------------------------+
//|                                                   TrendSignal.mqh |
//|      趋势对冲马丁 EA：趋势层（EMA/ADX/MACD）与震荡层（RSI/Stoch）信号  |
//+------------------------------------------------------------------+
#property copyright "Copyright 2026"
#property link      "https://www.mql5.com"

#ifndef __TREND_SIGNAL_MQH__
#define __TREND_SIGNAL_MQH__

/// @brief 趋势方向信号：中性、多头、空头。
enum ENUM_TREND_SIGNAL
  {
   TREND_NONE    = 0,  ///< 中性/数据不足
   TREND_BULLISH = 1,  ///< 多头趋势
   TREND_BEARISH = -1  ///< 空头趋势
  };

/// @brief 进场方向信号：无、做多、做空。
enum ENUM_ENTRY_SIGNAL
  {
   ENTRY_NONE  = 0,  ///< 无进场信号
   ENTRY_LONG  = 1,  ///< 做多进场
   ENTRY_SHORT = -1  ///< 做空进场
  };

/// @brief 趋势层与震荡层信号参数集合。
struct STrendSignalParams
  {
   int               emaFast;         ///< 趋势 EMA 快线周期（单位：根 K 线）
   int               emaSlow;         ///< 趋势 EMA 慢线周期（单位：根 K 线）
   int               adxPeriod;       ///< ADX 周期（单位：根 K 线）
   int               adxMin;          ///< ADX 趋势强度阈值（0..100）
   bool              useMacd;         ///< 是否启用 MACD 共振过滤
   int               macdFast;        ///< MACD 快线周期
   int               macdSlow;        ///< MACD 慢线周期
   int               macdSignal;      ///< MACD 信号线周期
   int               rsiPeriod;       ///< RSI 周期
   double            rsiMaxLong;      ///< 多头进场 RSI 上限（高于等于视为超买不追多）
   double            rsiMinShort;     ///< 空头进场 RSI 下限（低于等于视为超卖不追空）
   int               stochK;          ///< Stochastic %K 周期
   int               stochD;          ///< Stochastic %D 周期
   int               stochSlowing;    ///< Stochastic 平滑周期
   bool              usePullback;     ///< true=金叉/死叉回调；false=K/D 持续排列
   bool              useBreakout;     ///< 是否启用突破过滤
   int               breakoutBars;    ///< 突破窗口 K 线数
   bool              useClosedBar;    ///< true=使用已收盘 K 线（shift=1）
  };

/// @brief 趋势+震荡信号计算器：负责指标句柄生命周期与已收盘 K 线信号读取。
class CTrendSignal
  {
private:
   string            m_symbol;         ///< 品种名称
   ENUM_TIMEFRAMES   m_tfTrend;        ///< 趋势层周期（默认 H1）
   ENUM_TIMEFRAMES   m_tfEntry;        ///< 震荡层周期（默认 M15）

   int               m_hEmaFast;       ///< 趋势快线句柄
   int               m_hEmaSlow;       ///< 趋势慢线句柄
   int               m_hAdx;           ///< ADX 句柄
   int               m_hMacd;          ///< MACD 句柄（未启用时为 INVALID_HANDLE）
   int               m_hRsi;           ///< RSI 句柄
   int               m_hStoch;         ///< Stochastic 句柄

   STrendSignalParams m_params;        ///< 信号参数集合

   /// @brief 从指标缓冲区读取指定数量数值并校验有效性。
   /// @param handle 指标句柄。
   /// @param bufferNum 缓冲区编号（0=主线，1=信号线等）。
   /// @param count 需要读取的数量（物理顺序：索引 0=当前 K 线，1=最近已收盘 K 线，2=前一根已收盘 K 线）。
   /// @param values 输出：读取到的数值数组。
   /// @return 数据足够且全部为有效数字时返回 true。
   bool              ReadBuffer(const int handle, const int bufferNum, const int count, double &values[]);

   /// @brief 读取趋势层 EMA 快慢线最近两根已收盘 K 线数值。
   /// @param fastCurr 输出：快线 shift=1 值。
   /// @param slowCurr 输出：慢线 shift=1 值。
   /// @param fastPrev 输出：快线 shift=2 值。
   /// @param slowPrev 输出：慢线 shift=2 值。
   /// @return 数据足够时返回 true。
   bool              ReadEmaValues(double &fastCurr, double &slowCurr, double &fastPrev, double &slowPrev);

   /// @brief 读取趋势层 ADX 主线最近已收盘 K 线数值。
   /// @param adx 输出：ADX shift=1 值（0..100）。
   /// @return 数据足够时返回 true。
   bool              ReadAdxValue(double &adx);

   /// @brief 读取趋势层 MACD 主线与信号线最近两根已收盘 K 线数值。
   /// @param mainCurr 输出：主线 shift=1 值。
   /// @param signalCurr 输出：信号线 shift=1 值。
   /// @param mainPrev 输出：主线 shift=2 值。
   /// @param signalPrev 输出：信号线 shift=2 值。
   /// @return 数据足够时返回 true。
   bool              ReadMacdValues(double &mainCurr, double &signalCurr, double &mainPrev, double &signalPrev);

   /// @brief 读取震荡层 RSI 最近已收盘 K 线数值。
   /// @param rsiCurr 输出：RSI shift=1 值（0..100）。
   /// @return 数据足够时返回 true。
   bool              ReadRsiValue(double &rsiCurr);

   /// @brief 读取震荡层 Stochastic %K/%D 最近两根已收盘 K 线数值。
   /// @param kCurr 输出：%K shift=1 值。
   /// @param dCurr 输出：%D shift=1 值。
   /// @param kPrev 输出：%K shift=2 值。
   /// @param dPrev 输出：%D shift=2 值。
   /// @return 数据足够时返回 true。
   bool              ReadStochValues(double &kCurr, double &dCurr, double &kPrev, double &dPrev);

   /// @brief 判断震荡层是否发生指定方向的已收盘 K 线突破。
   /// @param trend 趋势方向（决定多头上破前高/空头下破前低）。
   /// @param isBreakout 输出：是否突破。
   /// @return 数据足够时返回 true；数据不足时返回 false。
   bool              ReadBreakout(const ENUM_TREND_SIGNAL trend, bool &isBreakout);

public:
   /// @brief 构造并复位指标句柄。
   CTrendSignal();

   /// @brief 析构并释放指标句柄。
   ~CTrendSignal();

   /// @brief 创建全部指标句柄并检查 INVALID_HANDLE，失败时释放已创建句柄。
   /// @param symbol 品种名称。
   /// @param tfTrend 趋势层周期。
   /// @param tfEntry 震荡层周期。
   /// @param params 信号参数集合。
   /// @return 所有必需句柄创建成功时返回 true。
   bool              Init(const string symbol,
                          const ENUM_TIMEFRAMES tfTrend,
                          const ENUM_TIMEFRAMES tfEntry,
                          const STrendSignalParams &params);

   /// @brief 释放全部指标句柄并复位为 INVALID_HANDLE。
   void              Deinit();

   /// @brief 计算趋势层方向信号（基于已收盘 K 线 shift=1/2）。
   /// @return TREND_BULLISH / TREND_BEARISH / TREND_NONE。
   ENUM_TREND_SIGNAL GetTrendSignal();

   /// @brief 计算震荡层进场方向信号（基于已收盘 K 线 shift=1/2）。
   /// @param trend 当前趋势方向。
   /// @return ENTRY_LONG / ENTRY_SHORT / ENTRY_NONE。
   ENUM_ENTRY_SIGNAL GetEntrySignal(const ENUM_TREND_SIGNAL trend);
  };

//+------------------------------------------------------------------+
//| 构造 / 析构                                                        |
//+------------------------------------------------------------------+
CTrendSignal::CTrendSignal()
  {
   m_hEmaFast = INVALID_HANDLE;
   m_hEmaSlow = INVALID_HANDLE;
   m_hAdx     = INVALID_HANDLE;
   m_hMacd    = INVALID_HANDLE;
   m_hRsi     = INVALID_HANDLE;
   m_hStoch   = INVALID_HANDLE;
  }

CTrendSignal::~CTrendSignal()
  {
   Deinit();
  }

//+------------------------------------------------------------------+
//| 初始化指标句柄                                                      |
//+------------------------------------------------------------------+
bool CTrendSignal::Init(const string symbol,
                        const ENUM_TIMEFRAMES tfTrend,
                        const ENUM_TIMEFRAMES tfEntry,
                        const STrendSignalParams &params)
  {
   m_symbol  = symbol;
   m_tfTrend = tfTrend;
   m_tfEntry = tfEntry;
   m_params  = params;

   m_hEmaFast = iMA(m_symbol, m_tfTrend, params.emaFast, 0, MODE_EMA, PRICE_CLOSE);
   m_hEmaSlow = iMA(m_symbol, m_tfTrend, params.emaSlow, 0, MODE_EMA, PRICE_CLOSE);
   m_hAdx     = iADX(m_symbol, m_tfTrend, params.adxPeriod);
   m_hRsi     = iRSI(m_symbol, m_tfEntry, params.rsiPeriod, PRICE_CLOSE);
   m_hStoch   = iStochastic(m_symbol, m_tfEntry, params.stochK, params.stochD, params.stochSlowing, MODE_SMA, STO_LOWHIGH);

   if(params.useMacd)
      m_hMacd = iMACD(m_symbol, m_tfTrend, params.macdFast, params.macdSlow, params.macdSignal, PRICE_CLOSE);
   else
      m_hMacd = INVALID_HANDLE;

   if(m_hEmaFast == INVALID_HANDLE || m_hEmaSlow == INVALID_HANDLE || m_hAdx == INVALID_HANDLE ||
      m_hRsi == INVALID_HANDLE || m_hStoch == INVALID_HANDLE)
     {
      Print("趋势/震荡指标句柄创建失败，释放已创建句柄。");
      Deinit();
      return false;
     }

   if(params.useMacd && m_hMacd == INVALID_HANDLE)
     {
      Print("MACD 句柄创建失败。");
      Deinit();
      return false;
     }

   return true;
  }

//+------------------------------------------------------------------+
//| 释放指标句柄                                                        |
//+------------------------------------------------------------------+
void CTrendSignal::Deinit()
  {
   if(m_hEmaFast != INVALID_HANDLE)
     {
      IndicatorRelease(m_hEmaFast);
      m_hEmaFast = INVALID_HANDLE;
     }
   if(m_hEmaSlow != INVALID_HANDLE)
     {
      IndicatorRelease(m_hEmaSlow);
      m_hEmaSlow = INVALID_HANDLE;
     }
   if(m_hAdx != INVALID_HANDLE)
     {
      IndicatorRelease(m_hAdx);
      m_hAdx = INVALID_HANDLE;
     }
   if(m_hMacd != INVALID_HANDLE)
     {
      IndicatorRelease(m_hMacd);
      m_hMacd = INVALID_HANDLE;
     }
   if(m_hRsi != INVALID_HANDLE)
     {
      IndicatorRelease(m_hRsi);
      m_hRsi = INVALID_HANDLE;
     }
   if(m_hStoch != INVALID_HANDLE)
     {
      IndicatorRelease(m_hStoch);
      m_hStoch = INVALID_HANDLE;
     }
  }

//+------------------------------------------------------------------+
//| 通用缓冲区读取                                                      |
//+------------------------------------------------------------------+
bool CTrendSignal::ReadBuffer(const int handle, const int bufferNum, const int count, double &values[])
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
     {
      PrintFormat("CopyBuffer 数量不足 handle=%d buffer=%d need=%d copied=%d error=%d",
                  handle, bufferNum, count, copied, GetLastError());
      return false;
     }

   for(int i = 0; i < count; ++i)
     {
      if(!MathIsValidNumber(values[i]))
         return false;
     }
   return true;
  }

//+------------------------------------------------------------------+
//| 读取 EMA                                                           |
//+------------------------------------------------------------------+
bool CTrendSignal::ReadEmaValues(double &fastCurr, double &slowCurr, double &fastPrev, double &slowPrev)
  {
   double fast[3];
   double slow[3];
   if(!ReadBuffer(m_hEmaFast, 0, 3, fast))
      return false;
   if(!ReadBuffer(m_hEmaSlow, 0, 3, slow))
      return false;

   fastCurr = fast[m_params.useClosedBar ? 1 : 0];
   slowCurr = slow[m_params.useClosedBar ? 1 : 0];
   fastPrev = fast[m_params.useClosedBar ? 2 : 1];
   slowPrev = slow[m_params.useClosedBar ? 2 : 1];
   return true;
  }

//+------------------------------------------------------------------+
//| 读取 ADX                                                           |
//+------------------------------------------------------------------+
bool CTrendSignal::ReadAdxValue(double &adx)
  {
   double values[3];
   if(!ReadBuffer(m_hAdx, 0, 3, values))
      return false;
   adx = values[m_params.useClosedBar ? 1 : 0];
   return true;
  }

//+------------------------------------------------------------------+
//| 读取 MACD                                                          |
//+------------------------------------------------------------------+
bool CTrendSignal::ReadMacdValues(double &mainCurr, double &signalCurr, double &mainPrev, double &signalPrev)
  {
   double main[3];
   double signal[3];
   if(!ReadBuffer(m_hMacd, 0, 3, main))
      return false;
   if(!ReadBuffer(m_hMacd, 1, 3, signal))
      return false;

   mainCurr    = main[m_params.useClosedBar ? 1 : 0];
   signalCurr  = signal[m_params.useClosedBar ? 1 : 0];
   mainPrev    = main[m_params.useClosedBar ? 2 : 1];
   signalPrev  = signal[m_params.useClosedBar ? 2 : 1];
   return true;
  }

//+------------------------------------------------------------------+
//| 读取 RSI                                                           |
//+------------------------------------------------------------------+
bool CTrendSignal::ReadRsiValue(double &rsiCurr)
  {
   double values[3];
   if(!ReadBuffer(m_hRsi, 0, 3, values))
      return false;
   rsiCurr = values[m_params.useClosedBar ? 1 : 0];
   return true;
  }

//+------------------------------------------------------------------+
//| 读取 Stochastic                                                     |
//+------------------------------------------------------------------+
bool CTrendSignal::ReadStochValues(double &kCurr, double &dCurr, double &kPrev, double &dPrev)
  {
   double k[3];
   double d[3];
   if(!ReadBuffer(m_hStoch, 0, 3, k))
      return false;
   if(!ReadBuffer(m_hStoch, 1, 3, d))
      return false;

   kCurr = k[m_params.useClosedBar ? 1 : 0];
   dCurr = d[m_params.useClosedBar ? 1 : 0];
   kPrev = k[m_params.useClosedBar ? 2 : 1];
   dPrev = d[m_params.useClosedBar ? 2 : 1];
   return true;
  }

//+------------------------------------------------------------------+
//| 突破判断                                                           |
//+------------------------------------------------------------------+
bool CTrendSignal::ReadBreakout(const ENUM_TREND_SIGNAL trend, bool &isBreakout)
  {
   isBreakout = false;
   int need = m_params.breakoutBars + 2;
   MqlRates rates[];
   ArrayResize(rates, need);

   ResetLastError();
   int copied = CopyRates(m_symbol, m_tfEntry, 0, need, rates);
   if(copied < need)
      return false;

   double closeClosed = rates[m_params.useClosedBar ? 1 : 0].close;
   if(!MathIsValidNumber(closeClosed))
      return false;

   if(trend == TREND_BULLISH)
     {
      double highest = rates[1].high;
      for(int i = 1; i <= m_params.breakoutBars; ++i)
        {
         if(MathIsValidNumber(rates[i].high) && rates[i].high > highest)
            highest = rates[i].high;
        }
      isBreakout = closeClosed > highest;
      return true;
     }

   if(trend == TREND_BEARISH)
     {
      double lowest = rates[1].low;
      for(int i = 1; i <= m_params.breakoutBars; ++i)
        {
         if(MathIsValidNumber(rates[i].low) && rates[i].low < lowest)
            lowest = rates[i].low;
        }
      isBreakout = closeClosed < lowest;
      return true;
     }
   return false;
  }

//+------------------------------------------------------------------+
//| 趋势层信号                                                          |
//+------------------------------------------------------------------+
ENUM_TREND_SIGNAL CTrendSignal::GetTrendSignal()
  {
   double fastCurr = 0.0;
   double slowCurr = 0.0;
   double fastPrev = 0.0;
   double slowPrev = 0.0;
   if(!ReadEmaValues(fastCurr, slowCurr, fastPrev, slowPrev))
      return TREND_NONE;

   bool bullish = fastCurr > slowCurr;
   bool bearish = fastCurr < slowCurr;
   if(!bullish && !bearish)
      return TREND_NONE;

   double adx = 0.0;
   if(!ReadAdxValue(adx))
      return TREND_NONE;
   if(adx < (double)m_params.adxMin)
      return TREND_NONE;

   if(m_params.useMacd)
     {
      double mainCurr = 0.0;
      double signalCurr = 0.0;
      double mainPrev = 0.0;
      double signalPrev = 0.0;
      if(!ReadMacdValues(mainCurr, signalCurr, mainPrev, signalPrev))
         return TREND_NONE;

      if(bullish && mainCurr <= 0.0)
         return TREND_NONE;
      if(bearish && mainCurr >= 0.0)
         return TREND_NONE;
     }

   return bullish ? TREND_BULLISH : TREND_BEARISH;
  }

//+------------------------------------------------------------------+
//| 震荡层进场信号                                                      |
//+------------------------------------------------------------------+
ENUM_ENTRY_SIGNAL CTrendSignal::GetEntrySignal(const ENUM_TREND_SIGNAL trend)
  {
   if(trend == TREND_NONE)
      return ENTRY_NONE;

   double rsiCurr = 0.0;
   if(!ReadRsiValue(rsiCurr))
      return ENTRY_NONE;

   double kCurr = 0.0;
   double dCurr = 0.0;
   double kPrev = 0.0;
   double dPrev = 0.0;
   if(!ReadStochValues(kCurr, dCurr, kPrev, dPrev))
      return ENTRY_NONE;

   if(trend == TREND_BULLISH)
     {
      if(rsiCurr >= m_params.rsiMaxLong)
         return ENTRY_NONE;

      bool stochOk = m_params.usePullback ? (kPrev <= dPrev && kCurr > dCurr) : (kCurr > dCurr);
      if(!stochOk)
         return ENTRY_NONE;

      if(m_params.useBreakout)
        {
         bool isBreakout = false;
         if(!ReadBreakout(trend, isBreakout) || !isBreakout)
            return ENTRY_NONE;
        }
      return ENTRY_LONG;
     }

   if(trend == TREND_BEARISH)
     {
      if(rsiCurr <= m_params.rsiMinShort)
         return ENTRY_NONE;

      bool stochOk = m_params.usePullback ? (kPrev >= dPrev && kCurr < dCurr) : (kCurr < dCurr);
      if(!stochOk)
         return ENTRY_NONE;

      if(m_params.useBreakout)
        {
         bool isBreakout = false;
         if(!ReadBreakout(trend, isBreakout) || !isBreakout)
            return ENTRY_NONE;
        }
      return ENTRY_SHORT;
     }

   return ENTRY_NONE;
  }

#endif