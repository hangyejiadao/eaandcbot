// 参数层：集中定义策略输入参数、分组、单位说明与配置封装类。
#ifndef GIA_INPUTS_MQH
#define GIA_INPUTS_MQH

//============================= 基础设置 =============================//
input group "=== 1. 基础交易与手数设置 ==="
input string           InpTradeSymbol        = "";           // 交易品种（留空表示当前图表品种）
input ulong            InpMagicNumber        = 20261209;     // 核心策略魔术码（可选时段模块自动使用 +1）
input ENUM_TIMEFRAMES  InpWorkTimeframe      = PERIOD_M15;   // 策略工作周期（核心基于 M15 且与挂载图表解耦；默认 MinAsiaBars=16 按 M15 设定）
input int              InpSizeMode           = 1;            // 下单手数模式：0=按净值风险百分比反推，1=固定手数
input double           InpFixedLot           = 0.05;         // 固定手数（单位：手，SizeMode=1 时生效）
input double           InpRiskPercent        = 0.50;         // 单笔风险比例（单位：%，SizeMode=0 时按止损距离计算手数）
input double           InpMinLot             = 0.01;         // 最小允许手数（单位：手）
input double           InpMaxLot             = 5.00;         // 最大允许手数（单位：手）
input int              InpSlippagePoints     = 30;           // 允许滑点上限（单位：点）
input double           InpMaxSpreadPrice     = 0.80;         // 点差上限（单位：报价美元，超出则跳过入场）
input bool             InpAllowBuy           = true;         // 是否允许做多
input bool             InpAllowSell          = true;         // 是否允许做空

//===================== 因子一：亚盘箱体突破（核心） =================//
input group "=== 2. 亚盘箱体突破设置（服务器 UTC+0 时间） ==="
input bool             InpEnableAsiaBreakout = true;         // 是否启用亚盘箱体突破主策略
input int              InpAsiaStartHour      = 0;            // 亚盘统计起始小时（含，单位：小时，UTC+0=0 对应北京时间 08:00）
input int              InpAsiaEndHour        = 7;            // 亚盘统计结束小时（不含，单位：小时，UTC+0=7 对应 00:00-06:59）
input int              InpActiveEndHour      = 16;           // 突破入场截止小时（不含，单位：小时，UTC+0=16 对应 07:00-15:59）
input int              InpFlatCloseHour      = 16;           // 日内强平小时（单位：小时，到达或超过该小时平掉核心仓位）
input int              InpMinAsiaBars        = 16;           // 亚盘最少已收盘 K 线根数（单位：根，M15 不足则当日不交易）
input double           InpMinRangeRatio      = 0.0015;       // 亚盘振幅/现价下限（单位：无量纲比例，0.0015=15 bps）
input double           InpMaxRangeRatio      = 0.0250;       // 亚盘振幅/现价上限（单位：无量纲比例，0.0250=250 bps）
input double           InpStopRangeMult      = 0.60;         // 止损倍数（止损距离 = 亚盘振幅 × 倍数）
input double           InpTakeRangeMult      = 1.00;         // 止盈倍数（止盈距离 = 亚盘振幅 × 倍数，0 表示仅靠日内定时平仓）
input double           InpMinStopPrice       = 1.50;         // 止损距离下限护栏（单位：报价美元）
input double           InpMaxStopPrice       = 80.00;        // 止损距离上限护栏（单位：报价美元）

//=================== 可选增强因子（默认保持基准稳健） ===============//
input group "=== 3. 可选因子过滤（动量对齐与 CLV 微观过滤） ==="
input bool             InpUseAsiaMomAlign    = false;        // 启用亚盘方向动量对齐过滤（开启后仅顺亚盘净涨跌方向突破）
input double           InpMinAsiaMomRatio    = 0.0010;       // 亚盘动量幅度阈值（单位：无量纲比例，0.0010=10 bps）
input bool             InpUseClvFilter       = false;        // 启用 M15 CLV 微观防追高过滤（过滤极端光头追单）
input double           InpMaxBreakoutClv     = 0.92;         // 允许突破 K 线最大绝对 CLV（范围 0~1，超过视作短线过度透支）

//================= 因子四：固定时段微结构（独立可选） ===============//
input group "=== 4. 固定时段微结构漂移模块（默认关闭） ==="
input bool             InpEnableTodDrift     = false;        // 启用固定时段微结构独立交易（23/06/11 UTC 做多，15 UTC 做空）
input double           InpTodFixedLot        = 0.02;         // 时段模块固定手数（单位：手）
input int              InpTodHoldMinutes     = 55;           // 时段模块单笔持有时长（单位：分钟，约 1 小时后平仓）

//============================= 日志设置 =============================//
input group "=== 5. 日志与诊断 ==="
input bool             InpEnableVerboseLog   = true;         // 是否输出详细运行日志

/// @brief 黄金日内多因子策略配置封装类，负责读取外部 input 参数、执行合法性校验并提供只读访问接口。
class CGiaConfig
{
private:
   /// @brief 当前生效的交易品种名称。
   string          m_symbol;

   /// @brief 核心策略魔术码。
   ulong           m_magicNumber;

   /// @brief 可选时段微结构模块魔术码（等于核心魔术码 + 1）。
   ulong           m_todMagicNumber;

   /// @brief 策略工作周期。
   ENUM_TIMEFRAMES m_workTimeframe;

   /// @brief 下单手数计算模式（0=按净值风险百分比反推，1=固定手数）。
   int             m_sizeMode;

   /// @brief 固定手数（单位：手）。
   double          m_fixedLot;

   /// @brief 单笔风险百分比（单位：%）。
   double          m_riskPercent;

   /// @brief 最小允许手数（单位：手）。
   double          m_minLot;

   /// @brief 最大允许手数（单位：手）。
   double          m_maxLot;

   /// @brief 允许最大下单滑点（单位：点）。
   int             m_slippagePoints;

   /// @brief 允许入场的点差上限（单位：报价美元）。
   double          m_maxSpreadPrice;

   /// @brief 是否允许做多。
   bool            m_allowBuy;

   /// @brief 是否允许做空。
   bool            m_allowSell;

   /// @brief 是否启用亚盘箱体突破主策略。
   bool            m_enableAsiaBreakout;

   /// @brief 亚盘统计起始小时（含，单位：小时，服务器 UTC+0）。
   int             m_asiaStartHour;

   /// @brief 亚盘统计结束小时（不含，单位：小时，服务器 UTC+0）。
   int             m_asiaEndHour;

   /// @brief 突破入场截止小时（不含，单位：小时，服务器 UTC+0）。
   int             m_activeEndHour;

   /// @brief 日内强平小时（单位：小时，服务器 UTC+0）。
   int             m_flatCloseHour;

   /// @brief 亚盘最少已收盘 K 线根数（单位：根）。
   int             m_minAsiaBars;

   /// @brief 亚盘振幅相对收盘价的比例下限（单位：无量纲比例）。
   double          m_minRangeRatio;

   /// @brief 亚盘振幅相对收盘价的比例上限（单位：无量纲比例）。
   double          m_maxRangeRatio;

   /// @brief 止损距离相对于亚盘振幅的倍数（单位：无量纲倍数）。
   double          m_stopRangeMult;

   /// @brief 止盈距离相对于亚盘振幅的倍数（单位：无量纲倍数，0 表示不设固定止盈）。
   double          m_takeRangeMult;

   /// @brief 止损距离下限护栏（单位：报价美元）。
   double          m_minStopPrice;

   /// @brief 止损距离上限护栏（单位：报价美元）。
   double          m_maxStopPrice;

   /// @brief 是否启用亚盘方向动量对齐过滤。
   bool            m_useAsiaMomAlign;

   /// @brief 亚盘动量幅度最小比例阈值（单位：无量纲比例）。
   double          m_minAsiaMomRatio;

   /// @brief 是否启用 M15 CLV 微观防追高过滤。
   bool            m_useClvFilter;

   /// @brief 允许突破 K 线的最大绝对 CLV 阈值（单位：无量纲，范围 0~1）。
   double          m_maxBreakoutClv;

   /// @brief 是否启用固定时段微结构独立交易模块。
   bool            m_enableTodDrift;

   /// @brief 时段微结构模块固定手数（单位：手）。
   double          m_todFixedLot;

   /// @brief 时段微结构模块单笔持有时长（单位：分钟）。
   int             m_todHoldMinutes;

   /// @brief 是否输出详细运行日志。
   bool            m_enableVerboseLog;

public:
   /// @brief 构造配置对象并自动加载当前外部 input 参数。
   CGiaConfig()
   {
      LoadFromInputs();
   }

   /// @brief 从全局 input 参数加载配置快照并解析生效的交易品种与魔术码。
   void LoadFromInputs()
   {
      m_symbol             = (InpTradeSymbol == "" ? _Symbol : InpTradeSymbol);
      m_magicNumber        = InpMagicNumber;
      m_todMagicNumber     = InpMagicNumber + 1;
      m_workTimeframe      = InpWorkTimeframe;
      m_sizeMode           = InpSizeMode;
      m_fixedLot           = InpFixedLot;
      m_riskPercent        = InpRiskPercent;
      m_minLot             = InpMinLot;
      m_maxLot             = InpMaxLot;
      m_slippagePoints     = InpSlippagePoints;
      m_maxSpreadPrice     = InpMaxSpreadPrice;
      m_allowBuy           = InpAllowBuy;
      m_allowSell          = InpAllowSell;
      m_enableAsiaBreakout = InpEnableAsiaBreakout;
      m_asiaStartHour      = InpAsiaStartHour;
      m_asiaEndHour        = InpAsiaEndHour;
      m_activeEndHour      = InpActiveEndHour;
      m_flatCloseHour      = InpFlatCloseHour;
      m_minAsiaBars        = InpMinAsiaBars;
      m_minRangeRatio      = InpMinRangeRatio;
      m_maxRangeRatio      = InpMaxRangeRatio;
      m_stopRangeMult      = InpStopRangeMult;
      m_takeRangeMult      = InpTakeRangeMult;
      m_minStopPrice       = InpMinStopPrice;
      m_maxStopPrice       = InpMaxStopPrice;
      m_useAsiaMomAlign    = InpUseAsiaMomAlign;
      m_minAsiaMomRatio    = InpMinAsiaMomRatio;
      m_useClvFilter       = InpUseClvFilter;
      m_maxBreakoutClv     = InpMaxBreakoutClv;
      m_enableTodDrift     = InpEnableTodDrift;
      m_todFixedLot        = InpTodFixedLot;
      m_todHoldMinutes     = InpTodHoldMinutes;
      m_enableVerboseLog   = InpEnableVerboseLog;
   }

   /// @brief 订阅目标交易品种并校验核心时段参数合法性。
   /// @return 品种可用且时段参数合法时返回 INIT_SUCCEEDED，否则返回 INIT_FAILED。
   int Validate() const
   {
      if(!SymbolSelect(m_symbol, true))
      {
         PrintFormat("无法订阅交易品种：%s", m_symbol);
         return(INIT_FAILED);
      }

      if(m_asiaStartHour < 0 || m_asiaEndHour <= m_asiaStartHour || m_activeEndHour <= m_asiaEndHour)
      {
         Print("亚盘/活跃时段小时参数配置不合法，请检查 Start < End <= ActiveEnd");
         return(INIT_FAILED);
      }

      return(INIT_SUCCEEDED);
   }

   /// @brief 获取当前生效的交易品种名称。
   /// @return 交易品种字符串。
   string Symbol() const { return(m_symbol); }

   /// @brief 获取核心亚盘突破策略魔术码。
   /// @return 核心魔术码。
   ulong MagicNumber() const { return(m_magicNumber); }

   /// @brief 获取可选时段微结构模块魔术码。
   /// @return 时段模块魔术码（核心魔术码 + 1）。
   ulong TodMagicNumber() const { return(m_todMagicNumber); }

   /// @brief 获取策略工作周期。
   /// @return ENUM_TIMEFRAMES 周期枚举值。
   ENUM_TIMEFRAMES WorkTimeframe() const { return(m_workTimeframe); }

   /// @brief 获取下单手数计算模式。
   /// @return 0=按净值风险百分比反推，1=固定手数。
   int SizeMode() const { return(m_sizeMode); }

   /// @brief 获取固定下单手数。
   /// @return 固定手数（单位：手）。
   double FixedLot() const { return(m_fixedLot); }

   /// @brief 获取单笔风险比例。
   /// @return 单笔风险百分比（单位：%）。
   double RiskPercent() const { return(m_riskPercent); }

   /// @brief 获取最小允许下单手数。
   /// @return 最小手数（单位：手）。
   double MinLot() const { return(m_minLot); }

   /// @brief 获取最大允许下单手数。
   /// @return 最大手数（单位：手）。
   double MaxLot() const { return(m_maxLot); }

   /// @brief 获取最大允许下单滑点。
   /// @return 滑点上限（单位：点）。
   int SlippagePoints() const { return(m_slippagePoints); }

   /// @brief 获取允许入场的最大点差。
   /// @return 点差上限（单位：报价美元）。
   double MaxSpreadPrice() const { return(m_maxSpreadPrice); }

   /// @brief 获取是否允许做多。
   /// @return 允许做多返回 true。
   bool AllowBuy() const { return(m_allowBuy); }

   /// @brief 获取是否允许做空。
   /// @return 允许做空返回 true。
   bool AllowSell() const { return(m_allowSell); }

   /// @brief 获取是否启用亚盘箱体突破主策略。
   /// @return 启用返回 true。
   bool EnableAsiaBreakout() const { return(m_enableAsiaBreakout); }

   /// @brief 获取亚盘统计起始小时（含）。
   /// @return 起始小时（单位：小时，UTC+0）。
   int AsiaStartHour() const { return(m_asiaStartHour); }

   /// @brief 获取亚盘统计结束小时（不含）。
   /// @return 结束小时（单位：小时，UTC+0）。
   int AsiaEndHour() const { return(m_asiaEndHour); }

   /// @brief 获取突破入场截止小时（不含）。
   /// @return 截止小时（单位：小时，UTC+0）。
   int ActiveEndHour() const { return(m_activeEndHour); }

   /// @brief 获取日内定时强平小时。
   /// @return 强平小时（单位：小时，UTC+0）。
   int FlatCloseHour() const { return(m_flatCloseHour); }

   /// @brief 获取亚盘最少已收盘 K 线根数要求。
   /// @return 最少 K 线根数（单位：根）。
   int MinAsiaBars() const { return(m_minAsiaBars); }

   /// @brief 获取亚盘振幅比例下限。
   /// @return 振幅/收盘价比例下限（无量纲）。
   double MinRangeRatio() const { return(m_minRangeRatio); }

   /// @brief 获取亚盘振幅比例上限。
   /// @return 振幅/收盘价比例上限（无量纲）。
   double MaxRangeRatio() const { return(m_maxRangeRatio); }

   /// @brief 获取止损距离相对亚盘振幅的倍数。
   /// @return 止损倍数（无量纲）。
   double StopRangeMult() const { return(m_stopRangeMult); }

   /// @brief 获取止盈距离相对亚盘振幅的倍数。
   /// @return 止盈倍数（无量纲）。
   double TakeRangeMult() const { return(m_takeRangeMult); }

   /// @brief 获取止损距离下限护栏。
   /// @return 最小止损距离（单位：报价美元）。
   double MinStopPrice() const { return(m_minStopPrice); }

   /// @brief 获取止损距离上限护栏。
   /// @return 最大止损距离（单位：报价美元）。
   double MaxStopPrice() const { return(m_maxStopPrice); }

   /// @brief 获取是否启用亚盘方向动量对齐过滤。
   /// @return 启用返回 true。
   bool UseAsiaMomAlign() const { return(m_useAsiaMomAlign); }

   /// @brief 获取亚盘动量幅度最小比例阈值。
   /// @return 最小动量比例（无量纲）。
   double MinAsiaMomRatio() const { return(m_minAsiaMomRatio); }

   /// @brief 获取是否启用 M15 CLV 微观防追高过滤。
   /// @return 启用返回 true。
   bool UseClvFilter() const { return(m_useClvFilter); }

   /// @brief 获取允许突破 K 线的最大绝对 CLV 阈值。
   /// @return 最大绝对 CLV（无量纲，范围 0~1）。
   double MaxBreakoutClv() const { return(m_maxBreakoutClv); }

   /// @brief 获取是否启用固定时段微结构独立交易模块。
   /// @return 启用返回 true。
   bool EnableTodDrift() const { return(m_enableTodDrift); }

   /// @brief 获取时段微结构模块固定下单手数。
   /// @return 固定手数（单位：手）。
   double TodFixedLot() const { return(m_todFixedLot); }

   /// @brief 获取时段微结构模块单笔持有时长。
   /// @return 持有时长（单位：分钟）。
   int TodHoldMinutes() const { return(m_todHoldMinutes); }

   /// @brief 获取是否输出详细运行日志。
   /// @return 开启详细日志返回 true。
   bool EnableVerboseLog() const { return(m_enableVerboseLog); }
};

#endif
