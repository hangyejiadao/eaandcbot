//+------------------------------------------------------------------+
//|                                                FtsMarketUtil.mqh |
//|     FTS ICT 通用行情工具：时间序缓存、Wilder ATR 与分形枢轴点   |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_COMMON_MARKET_UTIL_MQH
#define FTS_ICT_COMMON_MARKET_UTIL_MQH

#property strict

/// @brief 对时间升序排列（0=最旧，total-1=最新已收盘）的 MqlRates 计算 Wilder RMA ATR 序列（等价 TradingView ta.atr）。
class CFtsMarketUtil
{
public:
   /// @brief 计算并返回最新一根 Wilder ATR 值；同时填充整条 atrSeries[]（长度与 rates 一致，前 period-1 根为 0）。
   static bool BuildAtrSeries(const MqlRates &rates[], const int total, const int period, double &atrOut[])
   {
      if(total <= 0 || period <= 0)
         return(false);
      ArrayResize(atrOut, total);
      ArrayInitialize(atrOut, 0.0);

      double tr[];
      ArrayResize(tr, total);
      for(int i = 0; i < total; i++)
      {
         double hl = rates[i].high - rates[i].low;
         if(i == 0)
         {
            tr[i] = hl;
         }
         else
         {
            double prevClose = rates[i - 1].close;
            double hc = MathAbs(rates[i].high - prevClose);
            double lc = MathAbs(rates[i].low - prevClose);
            tr[i] = MathMax(hl, MathMax(hc, lc));
         }
      }

      if(total < period)
         return(false);

      double sum = 0.0;
      for(int i = 0; i < period; i++)
         sum += tr[i];

      double rma = sum / (double)period;
      atrOut[period - 1] = rma;

      double alpha = 1.0 / (double)period;
      for(int i = period; i < total; i++)
      {
         rma = alpha * tr[i] + (1.0 - alpha) * rma;
         atrOut[i] = rma;
      }
      return(true);
   }

   /// @brief 增量推进一根新 K 线的 Wilder ATR 值。
   static double StepWilderAtr(const MqlRates &prevBar, const MqlRates &curBar, const double prevAtr, const int period)
   {
      if(period <= 0)
         return(prevAtr);
      double hl = curBar.high - curBar.low;
      double hc = MathAbs(curBar.high - prevBar.close);
      double lc = MathAbs(curBar.low - prevBar.close);
      double tr = MathMax(hl, MathMax(hc, lc));
      if(prevAtr <= 0.0)
         return(tr);
      double alpha = 1.0 / (double)period;
      return(alpha * tr + (1.0 - alpha) * prevAtr);
   }

   /// @brief 在时间升序数组 rates[] 上判定在 barPos 确认的摆动高点（等价 ta.pivothigh(high, len, len)）。
   /// @note 枢轴实际位于 center = barPos - len；左侧允许 >= 以确保平顶在最右确认，右侧严格 > 避免重绘。
   static bool ConfirmPivotHigh(const MqlRates &rates[], const int barPos, const int len, int &centerIdxOut, double &priceOut)
   {
      centerIdxOut = -1;
      priceOut = 0.0;
      if(len < 1 || barPos < 2 * len)
         return(false);

      int c = barPos - len;
      double pv = rates[c].high;
      for(int k = c - len; k < c; k++)
      {
         if(rates[k].high > pv)
            return(false);
      }
      for(int k = c + 1; k <= barPos; k++)
      {
         if(rates[k].high >= pv)
            return(false);
      }

      centerIdxOut = c;
      priceOut = pv;
      return(true);
   }

   /// @brief 在时间升序数组 rates[] 上判定在 barPos 确认的摆动低点（等价 ta.pivotlow(low, len, len)）。
   static bool ConfirmPivotLow(const MqlRates &rates[], const int barPos, const int len, int &centerIdxOut, double &priceOut)
   {
      centerIdxOut = -1;
      priceOut = 0.0;
      if(len < 1 || barPos < 2 * len)
         return(false);

      int c = barPos - len;
      double pv = rates[c].low;
      for(int k = c - len; k < c; k++)
      {
         if(rates[k].low < pv)
            return(false);
      }
      for(int k = c + 1; k <= barPos; k++)
      {
         if(rates[k].low <= pv)
            return(false);
      }

      centerIdxOut = c;
      priceOut = pv;
      return(true);
   }

   /// @brief 拷贝指定品种与周期上从 startShift 往回数 count 根 K 线，并按时间升序返回（startShift=1 表示仅已收盘 K 线）。
   static int CopyClosedRatesChrono(const string symbol,
                                    const ENUM_TIMEFRAMES tf,
                                    const int maxCount,
                                    MqlRates &ratesOut[],
                                    const int startShift = 1)
   {
      int safeShift = MathMax(startShift, 0);
      int avail = Bars(symbol, tf) - safeShift;
      if(avail <= 0)
         return(0);
      int toCopy = MathMin(avail, maxCount);
      if(toCopy <= 0)
         return(0);

      ArraySetAsSeries(ratesOut, false);
      int copied = CopyRates(symbol, tf, safeShift, toCopy, ratesOut);
      if(copied <= 0)
         return(0);
      return(copied);
   }
};

#endif // FTS_ICT_COMMON_MARKET_UTIL_MQH
//+------------------------------------------------------------------+
