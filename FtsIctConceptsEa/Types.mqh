//+------------------------------------------------------------------+
//|                                                        Types.mqh |
//|           FTS ICT Concepts EA 核心数据结构与信号快照定义         |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_CONCEPTS_TYPES_MQH
#define FTS_ICT_CONCEPTS_TYPES_MQH

#property strict

/// @brief 已确认流动性平价处理方式（对应 Pine takenSt）。
enum ENUM_ICT_TAKEN_STYLE
{
   ICT_TAKEN_DOTTED = 0, // 被刺破后变为虚线并停止向右延伸
   ICT_TAKEN_HIDE   = 1  // 被刺破后隐藏删除
};

/// @brief EA 入场策略模式。
enum ENUM_ICT_ENTRY_MODE
{
   ICT_MODE_FVG_IFVG_PULLBACK = 0, // FVG/IFVG 回踩拒绝入场（可搭配扫流动性与 MSS 过滤，默认完整 2022 模型）
   ICT_MODE_MSS_BREAKOUT      = 1, // 市场结构 BOS/CHoCH 收盘突破当根顺势入场
   ICT_MODE_IFVG_BREAKOUT     = 2  // 缺口反转成 IFVG 瞬间顺势突破入场
};

/// @brief 止损计算方式。
enum ENUM_ICT_SL_MODE
{
   ICT_SL_STRUCT_OR_FVG = 0, // 结构摆动点 / FVG 远端外加 ATR 缓冲
   ICT_SL_ATR_MULT      = 1, // 固定 ATR 倍数止损
   ICT_SL_FIXED_POINTS  = 2  // 固定点数止损
};

/// @brief 止盈计算方式。
enum ENUM_ICT_TP_MODE
{
   ICT_TP_RR_RATIO    = 0, // 固定盈亏比倍数 (RR)
   ICT_TP_NEAREST_LIQ = 1, // 目标最近未取反向流动性（不满足则回退 RR）
   ICT_TP_ATR_MULT    = 2  // 固定 ATR 倍数止盈
};

/// @brief 流动性水平线记录（PDH/PDL, PWH/PWL, 各 Killzone 高低点）。
struct FtsIctLiquidity
{
   int      id;
   double   price;
   bool     isHigh;
   string   name;
   datetime startTime;
   int      startBarIdx;
   bool     taken;
   datetime takenTime;
   int      takenBarIdx;
};

/// @brief Killzone 会话跟踪器状态与矩形记录。
struct FtsIctKillzoneState
{
   bool     on;
   string   name;
   int      startMin;
   int      endMin;
   color    col;
   bool     inSess;
   double   curHi;
   double   curLo;
   int      activeBoxIdx;
};

/// @brief 保存于图表上的 Killzone 矩形盒。
struct FtsIctKzBox
{
   int      id;
   string   name;
   datetime startTime;
   datetime endTime;
   double   high;
   double   low;
   color    col;
};

/// @brief 纽约关键开盘价水平线（Midnight 00:00, 08:30, 09:30）。
struct FtsIctOpenLevel
{
   int      id;
   string   name;
   datetime startTime;
   datetime endTime;
   double   price;
   bool     extending;
};

/// @brief 公允价值缺口及其反转状态（state: 0=FVG, 1=IFVG, 2=Finished）。
struct FtsIctFvg
{
   int      id;
   datetime startTime;
   datetime endTime;
   double   top;
   double   bot;
   bool     isBull;     // 原始缺口方向（true=看涨，false=看跌）
   int      state;      // 0=有效 FVG, 1=反转 IFVG, 2=已结束
   int      createdBar;
   int      invBar;
   bool     traded;
};

/// @brief 市场结构突破记录（BOS / CHoCH）。
struct FtsIctMsBreak
{
   int      id;
   datetime startTime;
   datetime endTime;
   double   price;
   bool     isBull;
   string   tag;
};

/// @brief 摆动高低点标签记录（HH/HL/LH/LL）。
struct FtsIctSwingLabel
{
   int      id;
   datetime time;
   double   price;
   bool     isHigh;
   string   tag;
};

/// @brief 按日线预先构建的零前视每日上下文缓存项。
struct FtsIctDailyContext
{
   datetime dayTime;
   int      dTrPrev; // 截至昨日收盘确认的日线结构偏向（1/-1/0）
   double   yH;
   double   yL;
   double   yC;
   double   ppH;
   double   ppL;
   double   dAtr;
};

/// @brief 单个已收盘 K 线推进后的交易信号与全景面板状态快照。
struct FtsIctSnapshot
{
   int      signalDir;        // 1=做多, -1=做空, 0=无信号
   string   signalReason;
   double   slHint;
   double   tpHint;

   datetime barTime;
   double   closePrice;
   double   atr14;
   double   dAtr;
   int      dTr;
   double   yH;
   double   yL;
   double   yC;
   double   ppH;
   double   ppL;
   double   pwH;
   double   pwL;
   double   moP;

   int      trend;
   int      legDir;
   double   legHi;
   double   legLo;
   datetime legStartTime;

   bool     inKillzone;
   string   activeKzName;

   bool     hasAboveLiq;
   double   aboveLiqPrice;
   string   aboveLiqName;
   bool     hasBelowLiq;
   double   belowLiqPrice;
   string   belowLiqName;

   void Reset()
   {
      signalDir      = 0;
      signalReason   = "";
      slHint         = 0.0;
      tpHint         = 0.0;
      barTime        = 0;
      closePrice     = 0.0;
      atr14          = 0.0;
      dAtr           = 0.0;
      dTr            = 0;
      yH             = 0.0;
      yL             = 0.0;
      yC             = 0.0;
      ppH            = 0.0;
      ppL            = 0.0;
      pwH            = 0.0;
      pwL            = 0.0;
      moP            = 0.0;
      trend          = 0;
      legDir         = 0;
      legHi          = 0.0;
      legLo          = 0.0;
      legStartTime   = 0;
      inKillzone     = false;
      activeKzName   = "";
      hasAboveLiq    = false;
      aboveLiqPrice  = 0.0;
      aboveLiqName   = "";
      hasBelowLiq    = false;
      belowLiqPrice  = 0.0;
      belowLiqName   = "";
   }
};

#endif // FTS_ICT_CONCEPTS_TYPES_MQH
//+------------------------------------------------------------------+
