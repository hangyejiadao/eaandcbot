//+------------------------------------------------------------------+
//|                                                   MarketData.mqh |
//|  网格 EA 行情层：封装指标句柄生命周期、实时报价与已收盘指标读取   |
//+------------------------------------------------------------------+
#ifndef GRIDEA_MARKETDATA_MQH
#define GRIDEA_MARKETDATA_MQH

#include "State.mqh"

/// @brief 网格 EA 行情与指标访问类，负责 H1 指标句柄管理、实时报价读取及动态间距计算，不含交易决策。
class CGridMarketData
{
private:
   /// @brief 当前绑定的交易品种名称。
   string m_symbol;

   /// @brief 当前品种 H1 周期 ATR 指标句柄，由 InitializeHandles 创建并在 ReleaseHandles 中释放。
   int    m_hAtr;

   /// @brief 当前品种 H1 周期 ADX 指标句柄，由 InitializeHandles 创建并在 ReleaseHandles 中释放。
   int    m_hAdx;

   /// @brief 当前品种 H1 周期 SMA 均线句柄，由 InitializeHandles 创建并在 ReleaseHandles 中释放。
   int    m_hMa;

   /// @brief 读取指定指标句柄在最近一根已收盘 K 线（shift=1）上的单个缓冲区数值。
   /// @param handle 指标句柄，需为已成功创建的有效句柄。
   /// @param buffer 指标缓冲区编号（如 ATR/MA 均为 0，ADX 主线为 0=MAIN_LINE）。
   /// @param value 输出指标值；读取失败或数值无效时置为 0.0，调用方不得当作有效数据使用。
   /// @return 句柄有效、已计算柱数充足、返回数量为 1 且数值有效时返回 true，否则返回 false。
   bool ReadClosedIndicator(const int handle, const int buffer, double &value) const
   {
      value = 0.0;
      if(handle == INVALID_HANDLE)
         return false;
      if(BarsCalculated(handle) < 2)
         return false;

      double buf[];
      if(CopyBuffer(handle, buffer, 1, 1, buf) != 1)
         return false;
      if(!MathIsValidNumber(buf[0]) || buf[0] == EMPTY_VALUE)
         return false;

      value = buf[0];
      return true;
   }

public:
   /// @brief 构造行情数据对象，将所有指标句柄初始化为 INVALID_HANDLE。
   CGridMarketData()
      : m_symbol(_Symbol),
        m_hAtr(INVALID_HANDLE),
        m_hAdx(INVALID_HANDLE),
        m_hMa(INVALID_HANDLE)
   {
   }

   /// @brief 析构行情数据对象，兜底释放全部已创建的指标句柄。
   ~CGridMarketData()
   {
      ReleaseHandles();
   }

   /// @brief 按配置创建当前品种 PERIOD_H1 的 ATR、ADX 与 SMA 指标句柄。
   /// @param config 策略配置对象（提供品种、ATR 周期与 MA 周期）。
   /// @return 全部句柄创建成功时返回 true；任一句柄失败时释放已建句柄并返回 false。
   /// @note 重建前会先释放已有旧句柄，防止资源泄漏。
   bool InitializeHandles(const CGridConfig &config)
   {
      ReleaseHandles();
      m_symbol = config.Symbol();

      ResetLastError();
      m_hAtr = iATR(m_symbol, PERIOD_H1, config.AtrPeriod());
      m_hAdx = iADX(m_symbol, PERIOD_H1, GRID_ADX_PERIOD);
      m_hMa  = iMA(m_symbol, PERIOD_H1, config.MaPeriod(), 0, MODE_SMA, PRICE_CLOSE);
      if(m_hAtr == INVALID_HANDLE || m_hAdx == INVALID_HANDLE || m_hMa == INVALID_HANDLE)
      {
         int err = GetLastError();
         PrintFormat("GridEa指标句柄创建失败：symbol=%s err=%d", m_symbol, err);
         ReleaseHandles();
         return false;
      }
      return true;
   }

   /// @brief 释放全部已创建的 H1 指标句柄，并将其重置为 INVALID_HANDLE。
   void ReleaseHandles()
   {
      if(m_hAtr != INVALID_HANDLE)
      {
         IndicatorRelease(m_hAtr);
         m_hAtr = INVALID_HANDLE;
      }
      if(m_hAdx != INVALID_HANDLE)
      {
         IndicatorRelease(m_hAdx);
         m_hAdx = INVALID_HANDLE;
      }
      if(m_hMa != INVALID_HANDLE)
      {
         IndicatorRelease(m_hMa);
         m_hMa = INVALID_HANDLE;
      }
   }

   /// @brief 读取当前绑定品种的最新市场报价。
   /// @param tick 输出最新报价结构体（包含 bid、ask 等报价货币字段）。
   /// @return 报价读取成功时返回 true，无报价或终端读取失败时返回 false。
   bool ReadTick(MqlTick &tick) const
   {
      return SymbolInfoTick(m_symbol, tick);
   }

   /// @brief 获取当前绑定品种 H1 周期当前未收盘 K 线（shift=0）的开盘时间。
   /// @return H1 当前柱开盘时间戳（单位：服务器时间秒）；数据不可用时返回 0。
   /// @note 仅用于检测新 H1 柱出现以触发间距刷新，不作为信号收盘确认值。
   datetime GetH1BarTime() const
   {
      return iTime(m_symbol, PERIOD_H1, 0);
   }

   /// @brief 计算当前网格间距（价格单位）：ATR 模式下取 H1 已收盘 ATR×系数，并受最小点数保底。
   /// @param config 策略配置对象（提供 ATR 开关、系数、固定间距与保底间距）。
   /// @return 计算后的网格间距（单位：报价价格差）。
   /// @note 使用当前品种 PERIOD_H1 最近已收盘 K 线（shift=1）的 ATR 主缓冲区（编号 0）；若 ATR 不可用则回退为固定点数间距。
   double ComputeStepPrice(const CGridConfig &config) const
   {
      double point = SymbolInfoDouble(m_symbol, SYMBOL_POINT);
      if(point <= 0.0)
         point = _Point;

      double step = config.FixedStepPoints() * point;
      if(config.UseAtrStep())
      {
         double atr = 0.0;
         if(ReadClosedIndicator(m_hAtr, 0, atr) && atr > 0.0)
            step = atr * config.AtrCoef();
      }
      double minStep = config.MinStepPoints() * point;
      if(step < minStep)
         step = minStep;
      return step;
   }

   /// @brief 读取趋势过滤所需的 H1 最近已收盘 K 线（shift=1）指标快照。
   /// @param ma 输出 H1 趋势均线值（SMA 缓冲区 0，单位：报价价格）。
   /// @param adx 输出 H1 ADX 主线值（ADX 缓冲区 0=MAIN_LINE，无量纲）；若读取失败则保持 0.0。
   /// @param atr 输出 H1 ATR 值（ATR 缓冲区 0，单位：报价价格差）。
   /// @return 均线和 ATR 均成功读取且大于 0 时返回 true；任一关键指标未就绪时返回 false。
   /// @note 与原策略保持一致：仅要求 MA 与 ATR 大于 0 才认为趋势指标可用，ADX 读取失败时按 0.0 处理。
   bool ReadTrendIndicators(double &ma, double &adx, double &atr) const
   {
      ma  = 0.0;
      adx = 0.0;
      atr = 0.0;

      bool maOk  = ReadClosedIndicator(m_hMa, 0, ma);
      ReadClosedIndicator(m_hAdx, 0, adx);
      bool atrOk = ReadClosedIndicator(m_hAtr, 0, atr);

      if(!maOk || !atrOk || ma <= 0.0 || atr <= 0.0)
         return false;
      return true;
   }

   /// @brief 读取当前品种 PERIOD_H1 最近已收盘 K 线（shift=1）的开盘价、收盘价、开盘时间及同柱 SMA 均线值。
   /// @param openPrice 输出已收盘 K 线开盘价（单位：报价价格）。
   /// @param closePrice 输出已收盘 K 线收盘价（单位：报价价格）。
   /// @param barTime 输出已收盘 K 线开盘时间戳（单位：服务器时间秒）。
   /// @param maValue 输出同根已收盘 K 线（shift=1）的 SMA 均线值（缓冲区 0，单位：报价价格）。
   /// @return K 线与均线数据均成功读取且数值有效（均大于 0）时返回 true；任一数据缺失或无效时返回 false。
   /// @note 使用同一 symbol、PERIOD_H1 与 shift=1 已收盘 K 线，避免盘中重绘和跨柱拼接。
   bool ReadClosedH1BarAndMa(double &openPrice, double &closePrice,
                             datetime &barTime, double &maValue) const
   {
      openPrice  = 0.0;
      closePrice = 0.0;
      barTime    = 0;
      maValue    = 0.0;

      MqlRates rates[];
      if(CopyRates(m_symbol, PERIOD_H1, 1, 1, rates) != 1)
         return false;
      if(rates[0].time <= 0)
         return false;
      if(!MathIsValidNumber(rates[0].open) || !MathIsValidNumber(rates[0].close))
         return false;
      if(rates[0].open <= 0.0 || rates[0].close <= 0.0)
         return false;

      if(!ReadClosedIndicator(m_hMa, 0, maValue) || maValue <= 0.0)
         return false;

      openPrice  = rates[0].open;
      closePrice = rates[0].close;
      barTime    = rates[0].time;
      return true;
   }
};

#endif
