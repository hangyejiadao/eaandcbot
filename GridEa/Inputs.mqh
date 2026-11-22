//+------------------------------------------------------------------+
//|                                                       Inputs.mqh |
//|  网格 EA 参数层：集中声明策略枚举、外部输入参数与配置封装类       |
//+------------------------------------------------------------------+
#ifndef GRIDEA_INPUTS_MQH
#define GRIDEA_INPUTS_MQH

/// @brief 铺网方向模式，控制允许开仓的网格方向。
enum GridMode
{
   MODE_BOTH  = 0,  // 双向铺网（允许同时运行多头与空头篮子）
   MODE_LONG  = 1,  // 只做多（仅开启多头篮子）
   MODE_SHORT = 2   // 只做空（仅开启空头篮子）
};

/// @brief 篮子止盈触发口径，支持按浮盈金额或按现价偏离均价点数。
enum BasketTpMode
{
   TP_BY_MONEY  = 0, // 按单侧篮子总浮盈金额止盈（单位：账户货币）
   TP_BY_POINTS = 1  // 按现价离开单侧均价的点数距离止盈（单位：点）
};

//============================= 基础设置 =============================//
input group "=== 基础 ==="
input long        InpMagic            = 20261120;   // 魔术号，用于与其它 EA 持仓隔离
input GridMode    InpMode             = MODE_BOTH;  // 铺网方向模式（双向/只多/只空）
input string      InpOrderComment     = "GridEa";   // 下单注释文本

//============================= 网格间距 =============================//
input group "=== 网格间距 ==="
input bool        InpUseAtrStep       = true;       // 是否启用 ATR 动态间距（false 时使用固定点数）
input double      InpAtrCoef          = 0.5;        // ATR 间距系数（动态间距 = H1 ATR × 系数，无量纲）
input int         InpAtrPeriod        = 14;         // H1 ATR 计算周期（单位：根 K 线）
input int         InpFixedStepPoints  = 500;        // 固定网格间距（单位：点，InpUseAtrStep=false 时生效）
input int         InpMinStepPoints    = 250;        // 网格最小保底间距（单位：点）

//============================= 层数与手数 ===========================//
input group "=== 层数与手数 ==="
input int         InpMaxLayers        = 15;         // 单侧最大允许层数（单位：层）
input double      InpLotPerLayer      = 0.01;       // 首层基础手数（单位：手）
input double      InpLotMultiplier    = 1.0;        // 逐层手数倍数（1.0=固定手数；硬上限 1.3，无量纲）
input double      InpMaxTotalLots     = 0.30;       // 双侧合计总手数上限（单位：手）

//=========================== 篮子止盈止损 ===========================//
input group "=== 篮子止盈止损 ==="
input BasketTpMode InpBasketTpMode    = TP_BY_MONEY; // 篮子止盈口径（按金额或按均价点数）
input double      InpBasketTpMoney    = 30.0;       // 篮子止盈金额阈值（单位：账户货币）
input int         InpBasketTpPoints   = 300;        // 篮子止盈距离阈值（单位：点，均价口径时生效）
input double      InpBasketStopMoney  = 800.0;      // 单篮最大浮亏阈值（单位：账户货币，触发整篮止损）
input int         InpStopCooldownHours = 4;         // 单篮止损后该侧停机冷却时长（单位：小时）

//============================= 全局风控 =============================//
input group "=== 全局风控 ==="
input double      InpEquityStopPercent = 15.0;      // 账户权益峰值回撤硬止损比例（单位：%，触发全平停机）

//============================= 过滤条件 =============================//
input group "=== 过滤 ==="
input bool        InpUseTrendFilter   = true;       // 是否启用趋势过滤（强趋势时停止逆势侧开新层）
input double      InpAdxThreshold     = 30.0;       // H1 ADX 强趋势判定阈值（无量纲）
input int         InpMaPeriod         = 200;        // H1 趋势均线 SMA 周期（单位：根 K 线）
input double      InpDeviationAtr     = 1.5;        // 现价偏离均线的 ATR 倍数阈值（超过即判强趋势，无量纲）
input bool        InpAvoidRollover      = true;       // 是否避开换日时段开新层（04:55-05:05 服务器时间）
input bool        InpFridayLateStop     = true;       // 是否在周五 23:00 后停止开新层（服务器时间）
input bool        InpUseMaBreakoutEntry = true;       // 是否启用 H1 K 线实体突破均线反转开首层（目标侧空仓时顺势开 1 笔）

//=========================== 对冲削仓解套 ===========================//
input group "=== 对冲解套 ==="
input bool        InpUseHedgeClose      = true;       // 是否启用双侧同时持仓时的盈利冲抵亏损削仓解套
input double      InpHedgeNetProfit     = 10.0;       // 对冲削仓触发的最低合并净盈利阈值（单位：账户货币）

/// @brief 网格 EA 参数配置类，封装外部 input 参数并提供合法性校验与只读访问接口。
class CGridConfig
{
private:
   /// @brief 当前运行图表品种名称，由初始化阶段注入。
   string       m_symbol;

   /// @brief EA 魔术号，用于隔离本策略持仓。
   long         m_magic;

   /// @brief 铺网方向模式（双向/只多/只空）。
   GridMode     m_mode;

   /// @brief 下单注释字符串。
   string       m_orderComment;

   /// @brief 是否启用 H1 ATR 动态网格间距。
   bool         m_useAtrStep;

   /// @brief H1 ATR 动态间距系数（无量纲）。
   double       m_atrCoef;

   /// @brief H1 ATR 指标计算周期（单位：根 K 线）。
   int          m_atrPeriod;

   /// @brief 固定网格间距（单位：点）。
   int          m_fixedStepPoints;

   /// @brief 网格最小保底间距（单位：点）。
   int          m_minStepPoints;

   /// @brief 单侧最大允许开仓层数（单位：层）。
   int          m_maxLayers;

   /// @brief 首层基础下单手数（单位：手）。
   double       m_lotPerLayer;

   /// @brief 逐层手数递增倍数（无量纲，允许范围 1.0~1.3）。
   double       m_lotMultiplier;

   /// @brief 多空双侧合计最大持仓总手数上限（单位：手）。
   double       m_maxTotalLots;

   /// @brief 篮子止盈触发口径（按金额或按均价点数）。
   BasketTpMode m_basketTpMode;

   /// @brief 单侧篮子止盈金额阈值（单位：账户货币）。
   double       m_basketTpMoney;

   /// @brief 单侧篮子止盈均价偏离点数阈值（单位：点）。
   int          m_basketTpPoints;

   /// @brief 单侧篮子最大浮亏止损金额阈值（单位：账户货币）。
   double       m_basketStopMoney;

   /// @brief 单侧篮子止损后的停机冷却时长（单位：小时）。
   int          m_stopCooldownHours;

   /// @brief 账户权益自峰值回撤硬止损百分比阈值（单位：%）。
   double       m_equityStopPercent;

   /// @brief 是否启用 H1 强趋势逆势加仓过滤。
   bool         m_useTrendFilter;

   /// @brief H1 ADX 强趋势判定阈值（无量纲）。
   double       m_adxThreshold;

   /// @brief H1 趋势过滤 SMA 均线周期（单位：根 K 线）。
   int          m_maPeriod;

   /// @brief 现价偏离 H1 均线的 ATR 倍数阈值（无量纲）。
   double       m_deviationAtr;

   /// @brief 是否在每日换日时段（04:55~05:05）暂停开新层。
   bool         m_avoidRollover;

   /// @brief 是否在周五 23:00 及以后暂停开新层。
   bool         m_fridayLateStop;

   /// @brief 是否启用 H1 K 线实体跨过均线时的顺势反转首层开仓。
   bool         m_useMaBreakoutEntry;

   /// @brief 是否启用双侧同时持仓时的盈利冲抵亏损削仓解套。
   bool         m_useHedgeClose;

   /// @brief 对冲削仓解套触发的最低合并净盈利阈值（单位：账户货币）。
   double       m_hedgeNetProfit;

public:
   /// @brief 构造默认配置对象并按外部输入参数完成初始赋值。
   CGridConfig()
   {
      LoadFromInputs(_Symbol);
   }

   /// @brief 从全局 input 参数与指定品种加载配置快照。
   /// @param symbol 当前运行的交易品种名称。
   void LoadFromInputs(const string symbol)
   {
      m_symbol            = symbol;
      m_magic             = InpMagic;
      m_mode              = InpMode;
      m_orderComment      = InpOrderComment;
      m_useAtrStep        = InpUseAtrStep;
      m_atrCoef           = InpAtrCoef;
      m_atrPeriod         = InpAtrPeriod;
      m_fixedStepPoints   = InpFixedStepPoints;
      m_minStepPoints     = InpMinStepPoints;
      m_maxLayers         = InpMaxLayers;
      m_lotPerLayer       = InpLotPerLayer;
      m_lotMultiplier     = InpLotMultiplier;
      m_maxTotalLots      = InpMaxTotalLots;
      m_basketTpMode      = InpBasketTpMode;
      m_basketTpMoney     = InpBasketTpMoney;
      m_basketTpPoints    = InpBasketTpPoints;
      m_basketStopMoney   = InpBasketStopMoney;
      m_stopCooldownHours = InpStopCooldownHours;
      m_equityStopPercent = InpEquityStopPercent;
      m_useTrendFilter    = InpUseTrendFilter;
      m_adxThreshold      = InpAdxThreshold;
      m_maPeriod          = InpMaPeriod;
      m_deviationAtr      = InpDeviationAtr;
      m_avoidRollover      = InpAvoidRollover;
      m_fridayLateStop     = InpFridayLateStop;
      m_useMaBreakoutEntry = InpUseMaBreakoutEntry;
      m_useHedgeClose      = InpUseHedgeClose;
      m_hedgeNetProfit     = InpHedgeNetProfit;
   }

   /// @brief 校验配置参数合法性，阻止不安全或无意义配置加载。
   /// @return 全部参数合法时返回 INIT_SUCCEEDED，存在非法参数时返回 INIT_PARAMETERS_INCORRECT。
   int Validate() const
   {
      if(m_maxLayers < 1 || m_lotPerLayer <= 0.0 || m_maxTotalLots <= 0.0)
      {
         Print("GridEa参数错误：层数/手数必须为正");
         return INIT_PARAMETERS_INCORRECT;
      }
      if(m_lotMultiplier < 1.0 || m_lotMultiplier > 1.3)
      {
         PrintFormat("GridEa参数错误：手数倍数只允许1.0~1.3，当前%.2f", m_lotMultiplier);
         return INIT_PARAMETERS_INCORRECT;
      }
      if(m_equityStopPercent <= 0.0 || m_equityStopPercent >= 100.0)
      {
         Print("GridEa参数错误：权益回撤硬止损%应在(0,100)之间");
         return INIT_PARAMETERS_INCORRECT;
      }
      if(!MathIsValidNumber(m_hedgeNetProfit))
      {
         Print("GridEa参数错误：对冲削仓净盈利阈值无效");
         return INIT_PARAMETERS_INCORRECT;
      }
      return INIT_SUCCEEDED;
   }

   /// @brief 获取当前绑定的交易品种名称。
   /// @return 交易品种字符串。
   string Symbol() const { return m_symbol; }

   /// @brief 获取 EA 魔术号。
   /// @return 魔术号整数值。
   long Magic() const { return m_magic; }

   /// @brief 获取铺网方向模式。
   /// @return GridMode 枚举值。
   GridMode Mode() const { return m_mode; }

   /// @brief 获取下单注释文本。
   /// @return 订单注释字符串。
   string OrderComment() const { return m_orderComment; }

   /// @brief 获取是否启用 ATR 动态间距。
   /// @return 启用返回 true，使用固定点数间距返回 false。
   bool UseAtrStep() const { return m_useAtrStep; }

   /// @brief 获取 ATR 动态间距系数。
   /// @return ATR 乘数系数（无量纲）。
   double AtrCoef() const { return m_atrCoef; }

   /// @brief 获取 H1 ATR 指标计算周期。
   /// @return ATR 周期（单位：根 K 线）。
   int AtrPeriod() const { return m_atrPeriod; }

   /// @brief 获取固定网格间距点数。
   /// @return 固定间距（单位：点）。
   int FixedStepPoints() const { return m_fixedStepPoints; }

   /// @brief 获取网格最小保底间距点数。
   /// @return 最小保底间距（单位：点）。
   int MinStepPoints() const { return m_minStepPoints; }

   /// @brief 获取单侧最大允许层数。
   /// @return 最大层数（单位：层）。
   int MaxLayers() const { return m_maxLayers; }

   /// @brief 获取首层基础下单手数。
   /// @return 首层手数（单位：手）。
   double LotPerLayer() const { return m_lotPerLayer; }

   /// @brief 获取逐层手数递增倍数。
   /// @return 手数倍数（无量纲）。
   double LotMultiplier() const { return m_lotMultiplier; }

   /// @brief 获取双侧合计最大总手数上限。
   /// @return 总手数上限（单位：手）。
   double MaxTotalLots() const { return m_maxTotalLots; }

   /// @brief 获取篮子止盈触发口径。
   /// @return BasketTpMode 枚举值。
   BasketTpMode TpMode() const { return m_basketTpMode; }

   /// @brief 获取篮子止盈金额阈值。
   /// @return 止盈金额（单位：账户货币）。
   double BasketTpMoney() const { return m_basketTpMoney; }

   /// @brief 获取篮子止盈均价偏离点数阈值。
   /// @return 止盈距离（单位：点）。
   int BasketTpPoints() const { return m_basketTpPoints; }

   /// @brief 获取单篮最大浮亏止损金额阈值。
   /// @return 止损金额阈值（单位：账户货币）。
   double BasketStopMoney() const { return m_basketStopMoney; }

   /// @brief 获取单篮止损后的冷却停机时长。
   /// @return 冷却时长（单位：小时）。
   int StopCooldownHours() const { return m_stopCooldownHours; }

   /// @brief 获取账户权益峰值回撤硬止损比例。
   /// @return 硬止损回撤百分比（单位：%）。
   double EquityStopPercent() const { return m_equityStopPercent; }

   /// @brief 获取是否启用趋势过滤。
   /// @return 启用趋势过滤返回 true，否则返回 false。
   bool UseTrendFilter() const { return m_useTrendFilter; }

   /// @brief 获取 H1 ADX 强趋势判定阈值。
   /// @return ADX 阈值（无量纲）。
   double AdxThreshold() const { return m_adxThreshold; }

   /// @brief 获取 H1 趋势均线 SMA 计算周期。
   /// @return 均线周期（单位：根 K 线）。
   int MaPeriod() const { return m_maPeriod; }

   /// @brief 获取现价偏离均线的 ATR 倍数阈值。
   /// @return 偏离 ATR 倍数（无量纲）。
   double DeviationAtr() const { return m_deviationAtr; }

   /// @brief 获取是否避开每日换日时段开新层。
   /// @return 避开换日时段返回 true，否则返回 false。
   bool AvoidRollover() const { return m_avoidRollover; }

   /// @brief 获取是否在周五晚间停止开新层。
   /// @return 周五 23:00 后停开新层返回 true，否则返回 false。
   bool FridayLateStop() const { return m_fridayLateStop; }

   /// @brief 获取是否启用 H1 K 线实体突破均线反转开首层。
   /// @return 启用返回 true，关闭返回 false。
   bool UseMaBreakoutEntry() const { return m_useMaBreakoutEntry; }

   /// @brief 获取是否启用双侧同时持仓时的对冲削仓解套。
   /// @return 启用返回 true，关闭返回 false。
   bool UseHedgeClose() const { return m_useHedgeClose; }

   /// @brief 获取对冲削仓解套的最低合并净盈利阈值。
   /// @return 最低合并净盈利（单位：账户货币）。
   double HedgeNetProfit() const { return m_hedgeNetProfit; }
};

#endif
