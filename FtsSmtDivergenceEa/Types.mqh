//+------------------------------------------------------------------+
//|                                                        Types.mqh |
//|     FTS SMT Divergence EA 核心数据结构与多品种对齐信号定义       |
//+------------------------------------------------------------------+
#ifndef FTS_SMT_TYPES_MQH
#define FTS_SMT_TYPES_MQH

#property strict

#define FTS_SMT_SESS   2    // 摆动点在突破会话及随后 2 个会话内保持有效
#define FTS_SMT_MINB   200  // 且至少保持监控 200 根 K 线
#define FTS_SMT_MAXLV  200  // 每侧最多同时监控 200 个摆动高/低点
#define FTS_SMT_MAXLEG 400  // 超过 400 根 K 线的腿部不扫描

/// @brief 摆动源选择模式（对应 Pine swMode）。
enum ENUM_SMT_SWING_MODE
{
   SMT_SWINGS_LEG_ONLY = 0, // 仅结构破位所来源的腿部高低点（Leg highs and lows）
   SMT_SWINGS_ALL      = 1  // 结构腿高低点 + 所有分形摆动点（All swings）
};

/// @brief EA 入场模式。
enum ENUM_SMT_ENTRY_MODE
{
   SMT_ENTRY_DIRECT_CONFIRM = 0, // SMT 背离出现且收盘拒绝确认后直接入场
   SMT_ENTRY_MSS_CONFIRM    = 1  // 有效 SMT 出现后等待本品种小级别结构突破确认入场
};

/// @brief SMT 扫损方过滤。
enum ENUM_SMT_KIND_FILTER
{
   SMT_KIND_BOTH        = 0, // 任意一方破前高低点均可 (k=1 或 k=2)
   SMT_KIND_CHART_SWEPT = 1, // 仅主图表品种扫破流动性而对比品种不破 (k=1)
   SMT_KIND_PEER_SWEPT  = 2  // 仅对比品种扫破流动性而主图表品种走强/走弱 (k=2)
};

/// @brief 止损计算方式。
enum ENUM_SMT_SL_MODE
{
   SMT_SL_SWING_EXTREME = 0, // 放在 SMT 摆动扫损极值外侧 + ATR 缓冲
   SMT_SL_ATR_MULT      = 1, // 固定 ATR 倍数止损
   SMT_SL_FIXED_POINTS  = 2  // 固定点数止损
};

/// @brief 止盈计算方式。
enum ENUM_SMT_TP_MODE
{
   SMT_TP_RR_RATIO   = 0, // 固定盈亏比倍数 (RR)
   SMT_TP_ATR_MULT   = 1, // 固定 ATR 倍数止盈
   SMT_TP_FIXED_PTS  = 2  // 固定点数止盈
};

/// @brief 与主图表时间戳严格对齐的对比品种极值缓存单元。
struct FtsSmtPeerBar
{
   bool   valid;
   double high;
   double low;
};

/// @brief 已绘 SMT 背离对象记录（等价 Pine type Smt）。
struct FtsSmtDrawing
{
   int      id;
   datetime startTime;
   double   startPrice;
   datetime endTime;
   double   endPrice;
   bool     bull;
   color    col;
   bool     active;
   bool     gone;
   string   tip;
};

/// @brief 待监控摆动/结构水平记录（等价 Pine type Lvl）。
struct FtsSmtLevel
{
   double   p;          // 主品种摆动价格
   int      b;          // 摆动点 bar_index
   datetime t;          // 摆动点时间戳
   double   o;          // 对比品种同期最高/最低价格
   datetime bt;         // 结构确立（或摆动确认）时间戳
   double   cExt;       // 自确认后主品种运行极值
   bool     hasCExt;
   double   oExt;       // 自确认后对比品种运行极值
   bool     hasOExt;
   bool     cTook;      // 主品种是否已突破 p
   bool     oTook;      // 对比品种是否已突破 o
   int      smtId;      // 若已生成 SMT 绘图，对应 m_allS 中 id（-1=无）
   int      sn;         // 确认时所在会话号
   int      bb;         // 确认时 bar_index
   bool     leg;        // true=结构腿起止高低点, false=All swings 普通摆动点
};

/// @brief SMT 引擎状态与交易信号快照。
struct FtsSmtSnapshot
{
   int      signalDir;        // 1=做多, -1=做空, 0=无信号
   string   signalReason;
   double   slHint;
   double   tpHint;

   bool     hasNewBullSmt;
   bool     hasNewBearSmt;
   int      newBullKind;
   int      newBearKind;
   bool     closedBullSmt;    // 是否有活跃看涨 SMT 刚在本根关闭
   bool     closedBearSmt;    // 是否有活跃看跌 SMT 刚在本根关闭

   datetime barTime;
   double   closePrice;
   double   atr14;
   bool     peerAligned;
   double   peerHigh;
   double   peerLow;
   int      watchedHighs;
   int      watchedLows;
   int      activeSmtCount;
   bool     inSession;

   void Reset()
   {
      signalDir      = 0;
      signalReason   = "";
      slHint         = 0.0;
      tpHint         = 0.0;
      hasNewBullSmt  = false;
      hasNewBearSmt  = false;
      newBullKind    = 0;
      newBearKind    = 0;
      closedBullSmt  = false;
      closedBearSmt  = false;
      barTime        = 0;
      closePrice     = 0.0;
      atr14          = 0.0;
      peerAligned    = false;
      peerHigh       = 0.0;
      peerLow        = 0.0;
      watchedHighs   = 0;
      watchedLows    = 0;
      activeSmtCount = 0;
      inSession      = true;
   }
};

#endif // FTS_SMT_TYPES_MQH
//+------------------------------------------------------------------+
