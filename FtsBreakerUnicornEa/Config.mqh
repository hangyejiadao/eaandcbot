//+------------------------------------------------------------------+
//|                                                       Config.mqh |
//|           FTS Breaker & Unicorn EA 参数定义与合法性校验          |
//+------------------------------------------------------------------+
#ifndef FTS_BU_CONFIG_MQH
#define FTS_BU_CONFIG_MQH

#property strict

#include "Types.mqh"
#include "../FtsIctTradingView/Common/FtsNyTime.mqh"
#include "../FtsIctTradingView/Common/FtsChartDrawer.mqh"
#include "../FtsIctTradingView/Common/FtsTradeExecutor.mqh"

//============================= 输入参数 ==============================//
input group "=== 1. 基础交易与资金管理 ==="
input string               InpTradeSymbol          = "";               // 交易品种（留空=当前图表品种）
input ENUM_TIMEFRAMES      InpWorkTimeframe        = PERIOD_M15;       // 策略工作周期
input ulong                InpMagicNumber          = 202612182;        // EA 魔术码
input ENUM_FTS_LOT_MODE    InpLotMode              = FTS_LOT_FIXED;    // 手数计算模式
input double               InpFixedLot             = 0.01;             // 固定手数
input double               InpRiskPercent          = 1.0;              // 风险百分比（仅按风险算手数时有效）
input double               InpMaxLot               = 5.0;              // 单笔手数上限
input int                  InpSlippagePoints       = 30;               // 允许滑点（点数）
input double               InpMaxSpreadPoints      = 0.0;              // 最大允许点差（点数，<=0 不限）
input int                  InpMaxOpenPositions     = 1;                // 最大同时持仓数
input int                  InpMaxTradesPerDay      = 6;                // 每日最大开仓次数（<=0 不限）
input bool                 InpCloseOnOpposite      = true;             // 反向信号平掉对向持仓
input bool                 InpAllowBuy             = true;             // 允许做多
input bool                 InpAllowSell            = true;             // 允许做空

input group "=== 2. Breaker & Unicorn 核心指标参数 ==="
input int                  InpSwingLength          = 5;                // 摆动高低点左右 K 线数 (2..20)
input int                  InpKeepZonesPerDir      = 3;                // 每个方向最多保留区域数量 (1..10)
input bool                 InpRequireSweep         = true;             // 是否强制要求突破前先扫掉对向流动性（ICT 标准）
input color                InpBullColor            = C'8,153,129';     // 看涨 Breaker 颜色
input color                InpBearColor            = C'242,54,69';     // 看跌 Breaker 颜色
input color                InpUnicornColor         = C'247,166,0';     // Unicorn 黄金重叠区域颜色

input group "=== 3. 策略入场规则与止损止盈 ==="
input ENUM_BU_ENTRY_MODE   InpEntryMode            = BU_ENTRY_ZONE_RETEST; // 入场触发模式
input ENUM_BU_ZONE_FILTER  InpZoneFilter           = BU_FILTER_ALL_ZONES;  // 交易区域过滤（全部 / 仅 Unicorn）
input bool                 InpTouchMidline         = false;            // 回踩模式是否要求触及 50% 中线才触发
input bool                 InpRequireRejectCandle  = true;             // 回踩模式是否要求K线收盘拒绝离开
input bool                 InpExitOnZoneInvalidate = false;            // 当已有订单对应方向 Breaker 被实体突破失效时平仓
input ENUM_BU_SL_MODE      InpSlMode               = BU_SL_ZONE_EDGE;  // 止损计算方式
input double               InpSlBufferAtrMult      = 0.20;             // 区域边缘 / 极值止损外加 ATR 缓冲倍数
input double               InpSlAtrMult            = 1.5;              // ATR 止损倍数（SL_ATR_MULT 模式生效）
input ENUM_BU_TP_MODE      InpTpMode               = BU_TP_RR_RATIO;   // 止盈计算方式
input double               InpTpRiskReward         = 2.0;              // 盈亏比倍数 (RR)
input double               InpTpAtrMult            = 3.0;              // ATR 止盈倍数（TP_ATR_MULT 模式生效）
input bool                 InpUseBreakeven         = true;             // 是否启用保本移损
input double               InpBreakevenRR          = 1.0;              // 盈利达到几倍风险 R 时移至保本
input double               InpBreakevenOffsetPts   = 5.0;              // 保本锁定点数
input bool                 InpUseTrailingStop      = false;            // 启用盈利移动止损
input double               InpTrailingStartPts     = 250.0;            // 移动止损启动盈利点数
input double               InpTrailingDistPts      = 150.0;            // 移动止损回撤距离点数
input double               InpTrailingStepPts      = 20.0;             // 移动止损推进步长点数
input int                  InpCooldownBars         = 2;                // 两次开仓最小间隔 K 线数

input group "=== 4. 纽约交易时段过滤 (可选) ==="
input ENUM_FTS_TZ_MODE     InpTzMode               = FTS_TZ_AUTO_SERVER; // 服务器转纽约时区模式
input double               InpFallbackUtcOffsetHrs = 0.0;              // 回测/兜底服务器 UTC 偏移（小时）
input bool                 InpFallbackUsDst        = false;            // 回测/兜底时服务器自身是否随美东切换夏令时
input bool                 InpUseNySessionFilter   = false;            // 仅在纽约活跃时段内允许开新仓
input string               InpTradeSessionNy       = "0300-1200";      // 允许交易纽约时段 (HHMM-HHMM)

input group "=== 5. 图表显示与预热 ==="
input int                  InpWarmupBars           = 800;              // 初始化历史预热 K 线根数
input bool                 InpDrawOnChart          = true;             // 在图表绘制 Breaker/Unicorn 框、中线与标签
input bool                 InpShowStatusPanel      = true;             // 左上/右上角显示简洁运行状态面板
input ENUM_FTS_PANEL_POS   InpPanelPos             = FTS_PANEL_TOP_RIGHT; // 状态面板位置
input bool                 InpVerboseLog           = true;             // 输出详尽交易日志

/// @brief 配置管理与参数校验器。
class CFtsBreakerUnicornConfig
{
public:
   string              symbol;
   ENUM_TIMEFRAMES     workTf;
   ulong               magic;
   FtsTradeConfig      tradeCfg;

   int                 swingLength;
   int                 keepZonesPerDir;
   bool                requireSweep;
   color               bullColor;
   color               bearColor;
   color               unicornColor;

   ENUM_BU_ENTRY_MODE  entryMode;
   ENUM_BU_ZONE_FILTER zoneFilter;
   bool                touchMidline;
   bool                requireRejectCandle;
   bool                exitOnZoneInvalidate;
   ENUM_BU_SL_MODE     slMode;
   double              slBufferAtrMult;
   double              slAtrMult;
   ENUM_BU_TP_MODE     tpMode;
   double              tpRiskReward;
   double              tpAtrMult;
   int                 cooldownBars;
   bool                allowBuy;
   bool                allowSell;

   ENUM_FTS_TZ_MODE    tzMode;
   double              fallbackUtcOffsetHrs;
   bool                fallbackUsDst;
   bool                useNySessionFilter;
   string              tradeSessionNy;

   int                 warmupBars;
   bool                drawOnChart;
   bool                showStatusPanel;
   ENUM_FTS_PANEL_POS  panelPos;
   bool                verboseLog;

   void LoadFromInputs()
   {
      symbol = (InpTradeSymbol == "") ? Symbol() : InpTradeSymbol;
      workTf = (InpWorkTimeframe == PERIOD_CURRENT) ? Period() : InpWorkTimeframe;
      magic  = InpMagicNumber;

      tradeCfg.Reset();
      tradeCfg.symbol              = symbol;
      tradeCfg.magic               = InpMagicNumber;
      tradeCfg.lotMode             = InpLotMode;
      tradeCfg.fixedLot            = InpFixedLot;
      tradeCfg.riskPercent         = InpRiskPercent;
      tradeCfg.maxLot              = InpMaxLot;
      tradeCfg.slippagePoints      = InpSlippagePoints;
      tradeCfg.maxSpreadPoints     = InpMaxSpreadPoints;
      tradeCfg.maxOpenPositions    = InpMaxOpenPositions;
      tradeCfg.maxTradesPerDay     = InpMaxTradesPerDay;
      tradeCfg.closeOppositeSignal = InpCloseOnOpposite;
      tradeCfg.useBreakeven        = InpUseBreakeven;
      tradeCfg.breakevenTriggerRR  = InpBreakevenRR;
      tradeCfg.breakevenOffsetPts  = InpBreakevenOffsetPts;
      tradeCfg.useTrailingStop     = InpUseTrailingStop;
      tradeCfg.trailingStartPts    = InpTrailingStartPts;
      tradeCfg.trailingDistPts     = InpTrailingDistPts;
      tradeCfg.trailingStepPts     = InpTrailingStepPts;
      tradeCfg.verboseLog          = InpVerboseLog;

      swingLength          = InpSwingLength;
      keepZonesPerDir      = InpKeepZonesPerDir;
      requireSweep         = InpRequireSweep;
      bullColor            = InpBullColor;
      bearColor            = InpBearColor;
      unicornColor         = InpUnicornColor;

      entryMode            = InpEntryMode;
      zoneFilter           = InpZoneFilter;
      touchMidline         = InpTouchMidline;
      requireRejectCandle  = InpRequireRejectCandle;
      exitOnZoneInvalidate = InpExitOnZoneInvalidate;
      slMode               = InpSlMode;
      slBufferAtrMult      = InpSlBufferAtrMult;
      slAtrMult            = InpSlAtrMult;
      tpMode               = InpTpMode;
      tpRiskReward         = InpTpRiskReward;
      tpAtrMult            = InpTpAtrMult;
      cooldownBars         = InpCooldownBars;
      allowBuy             = InpAllowBuy;
      allowSell            = InpAllowSell;

      tzMode               = InpTzMode;
      fallbackUtcOffsetHrs = InpFallbackUtcOffsetHrs;
      fallbackUsDst        = InpFallbackUsDst;
      useNySessionFilter   = InpUseNySessionFilter;
      tradeSessionNy       = InpTradeSessionNy;

      warmupBars           = InpWarmupBars;
      drawOnChart          = InpDrawOnChart;
      showStatusPanel      = InpShowStatusPanel;
      panelPos             = InpPanelPos;
      verboseLog           = InpVerboseLog;
   }

   bool Validate(string &errorReason) const
   {
      errorReason = "";
      if(swingLength < 2 || swingLength > 20)
      {
         errorReason = "InpSwingLength 必须在 [2, 20] 范围内";
         return(false);
      }
      if(keepZonesPerDir < 1 || keepZonesPerDir > 10)
      {
         errorReason = "InpKeepZonesPerDir 必须在 [1, 10] 范围内";
         return(false);
      }
      if(warmupBars < MathMax(100, swingLength * 4))
      {
         errorReason = "InpWarmupBars 至少需 >= 100";
         return(false);
      }
      if(slAtrMult <= 0.0 || tpRiskReward <= 0.0 || tpAtrMult <= 0.0)
      {
         errorReason = "止损止盈倍数必须大于 0";
         return(false);
      }
      if(useNySessionFilter)
      {
         int sMin = 0, eMin = 0;
         if(!CFtsNyTime::ParseSessionRange(tradeSessionNy, sMin, eMin))
         {
            errorReason = "纽约交易时段格式无效 (需 HHMM-HHMM): " + tradeSessionNy;
            return(false);
         }
      }
      if(!allowBuy && !allowSell)
      {
         errorReason = "InpAllowBuy 与 InpAllowSell 不能同时为 false";
         return(false);
      }
      return(true);
   }
};

#endif // FTS_BU_CONFIG_MQH
//+------------------------------------------------------------------+
