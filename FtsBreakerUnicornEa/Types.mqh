//+------------------------------------------------------------------+
//|                                                        Types.mqh |
//|     FTS Breaker & Unicorn EA 核心数据结构与信号定义              |
//+------------------------------------------------------------------+
#ifndef FTS_BU_TYPES_MQH
#define FTS_BU_TYPES_MQH

#property strict

#define FTS_BU_SCAN_OB 10    // 从摆动点回溯寻找 Order Block K 线的最大步数
#define FTS_BU_LIFE    100   // 摆动点与 Breaker 区域最长存活 K 线数
#define FTS_BU_FVG_MIN 0.10  // FVG 最小尺寸（ATR14 倍数）

/// @brief 交易入场触发模式。
enum ENUM_BU_ENTRY_MODE
{
   BU_ENTRY_ZONE_RETEST = 0, // 回踩 Breaker / Unicorn 区域拒绝确认后入场
   BU_ENTRY_BREAKOUT    = 1  // Breaker / Unicorn 形态收盘确立当根立即顺势入场
};

/// @brief 区域质量过滤模式。
enum ENUM_BU_ZONE_FILTER
{
   BU_FILTER_ALL_ZONES    = 0, // 允许交易全部 Breaker 与 Unicorn 区域
   BU_FILTER_UNICORN_ONLY = 1  // 仅交易重叠了 FVG 的 Unicorn 独角兽区域
};

/// @brief 止损参考方式。
enum ENUM_BU_SL_MODE
{
   BU_SL_ZONE_EDGE     = 0, // 放在 Breaker 失效远端边界外侧 + ATR 缓冲
   BU_SL_SWEEP_EXTREME = 1, // 放在破底/破顶扫流动性极值外侧 + ATR 缓冲
   BU_SL_ATR_MULT      = 2  // 固定 ATR 倍数止损
};

/// @brief 止盈计算方式。
enum ENUM_BU_TP_MODE
{
   BU_TP_RR_RATIO = 0, // 按初始止损距离的盈亏比倍数 (RR)
   BU_TP_ATR_MULT = 1  // 按 ATR14 倍数止盈
};

/// @brief 摆动点结构体（等价 Pine type Swing）。
struct FtsBuSwing
{
   double   p;
   int      b;
   datetime t;
};

/// @brief 同向公允价值缺口记录（等价 Pine type Gap）。
struct FtsBuGap
{
   int      b;         // 缺口第 3 根 K 线 bar_index
   datetime midTime;   // 缺口中间 K 线时间戳
   double   bot;
   double   top;
   bool     bull;
   bool     filled;
};

/// @brief Breaker / Unicorn 区域记录（等价 Pine type Zone）。
struct FtsBuZone
{
   int      id;
   datetime startTime;
   datetime endTime;
   datetime uxStartTime;
   double   top;
   double   bot;
   double   mid;
   double   uxTop;
   double   uxBot;
   bool     bull;
   bool     uni;
   bool     tookSweep;
   double   sweepExtreme;
   double   brokenSwingPrice;
   int      fb;          // 突破确认时的 bar_index
   int      uniBarIdx;   // Unicorn 确立时的 bar_index（创建当根或延迟 1 根）
   bool     tested;
   datetime testedTime;
   bool     traded;
   string   note;
};

/// @brief 本根闭盘后的信号与统计快照。
struct FtsBuSnapshot
{
   int      signalDir;       // 1=做多, -1=做空, 0=无
   string   signalReason;
   double   slHint;
   double   tpHint;
   bool     invalidatedBull; // 是否有看涨区刚被实体跌破失效
   bool     invalidatedBear; // 是否有看跌区刚被实体突破失效
   datetime barTime;
   double   closePrice;
   double   atr14;
   int      activeBullCount;
   int      activeBearCount;
   int      activeUniCount;
   bool     inSession;

   void Reset()
   {
      signalDir       = 0;
      signalReason    = "";
      slHint          = 0.0;
      tpHint          = 0.0;
      invalidatedBull = false;
      invalidatedBear = false;
      barTime         = 0;
      closePrice      = 0.0;
      atr14           = 0.0;
      activeBullCount = 0;
      activeBearCount = 0;
      activeUniCount  = 0;
      inSession       = true;
   }
};

#endif // FTS_BU_TYPES_MQH
//+------------------------------------------------------------------+
