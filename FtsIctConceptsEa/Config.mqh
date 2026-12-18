//+------------------------------------------------------------------+
//|                                                       Config.mqh |
//|              FTS ICT Concepts EA 参数模型与校验器                |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_CONCEPTS_CONFIG_MQH
#define FTS_ICT_CONCEPTS_CONFIG_MQH

#property strict

#include "Types.mqh"
#include "../FtsIctTradingView/Common/FtsNyTime.mqh"
#include "../FtsIctTradingView/Common/FtsChartDrawer.mqh"
#include "../FtsIctTradingView/Common/FtsTradeExecutor.mqh"

//============================= 输入参数 ==============================//
input group "=== 1. 基础交易与资金管理 ==="
input string               InpTradeSymbol          = "";               // 交易品种（留空=当前图表品种）
input ENUM_TIMEFRAMES      InpWorkTimeframe        = PERIOD_M15;       // 策略工作周期（建议 M5 或 M15，<= H1）
input ulong                InpMagicNumber          = 202612181;        // EA 魔术码
input ENUM_FTS_LOT_MODE    InpLotMode              = FTS_LOT_FIXED;    // 手数模式
input double               InpFixedLot             = 0.01;             // 固定手数
input double               InpRiskPercent          = 1.0;              // 按净值风险百分比（当选择风险比例手数时生效）
input double               InpMaxLot               = 5.0;              // 单笔最大手数上限
input int                  InpSlippagePoints       = 30;               // 允许滑点（点数）
input double               InpMaxSpreadPoints      = 0.0;              // 最大点差限制（点数，<=0 不限）
input int                  InpMaxOpenPositions     = 1;                // 同品种最大同时持仓数
input int                  InpMaxTradesPerDay      = 4;                // 每日最大开仓次数（<=0 不限）
input bool                 InpCloseOnOpposite      = true;             // 反向信号出现时平掉现有对向持仓
input bool                 InpAllowBuy             = true;             // 允许做多
input bool                 InpAllowSell            = true;             // 允许做空

input group "=== 2. 策略入场规则与风控 ==="
input ENUM_ICT_ENTRY_MODE  InpEntryMode            = ICT_MODE_FVG_IFVG_PULLBACK; // 交易入场逻辑模式
input bool                 InpRequireLiqSweep      = true;             // 要求近期发生过对应方向流动性扫损（PDL/PDH/Killzone高低点）
input int                  InpSweepLookbackBars    = 24;               // 流动性扫损有效回看 K 线数
input bool                 InpRequireMssAligned    = true;             // 要求市场结构 BOS/CHoCH 方向对齐
input int                  InpMssLookbackBars      = 40;               // 结构突破在多少根 K 线内有效（0=仅看 trend 状态）
input bool                 InpUseDailyBiasFilter   = false;            // 要求与日线 Daily Bias 方向一致（仅在已确立时过滤）
input bool                 InpUsePremDiscFilter    = true;             // 折价区做多、溢价区做空（FVG回踩与IFVG反转模式生效）
input bool                 InpUseMidnightFilter    = false;            // 多单要求低于午夜开盘价 / 空单要求高于午夜开盘价
input bool                 InpTradeOnlyInKillzones = true;             // 仅在启用的 Killzone 活跃时段内开仓
input ENUM_ICT_SL_MODE     InpSlMode               = ICT_SL_STRUCT_OR_FVG; // 止损模式
input double               InpSlAtrMult            = 1.5;              // ATR 止损倍数（SL_ATR_MULT 时生效）
input double               InpSlBufferAtrMult      = 0.25;             // 结构/FVG 止损外加 ATR 缓冲倍数
input int                  InpSlFixedPoints        = 300;              // 固定止损点数（SL_FIXED_POINTS 时生效）
input ENUM_ICT_TP_MODE     InpTpMode               = ICT_TP_NEAREST_LIQ; // 止盈模式
input double               InpTpRiskReward         = 2.0;              // 固定盈亏比倍数（RR 模式或流动性不可用时回退）
input double               InpTpAtrMult            = 3.0;              // ATR 止盈倍数（TP_ATR_MULT 时生效）
input int                  InpTpFixedPoints        = 600;              // 固定止盈点数
input double               InpMinTargetRR          = 1.2;              // 流动性止盈最小可接受盈亏比（不足则回退固定 RR）
input bool                 InpUseBreakeven         = true;             // 盈利达标自动移动止损保本
input double               InpBreakevenRR          = 1.0;              // 保本触发倍数（盈利 >= 几倍初始风险 R）
input double               InpBreakevenOffsetPts   = 5.0;              // 保本锁定点数（0=保平）
input bool                 InpUseTrailingStop      = false;            // 启用盈利移动止损
input double               InpTrailingStartPts     = 250.0;            // 移动止损启动盈利点数
input double               InpTrailingDistPts      = 150.0;            // 移动止损回撤距离点数
input double               InpTrailingStepPts      = 20.0;             // 移动止损最小推进步长点数
input int                  InpCooldownBars         = 3;                // 两次开仓最小间隔工作 K 线数

input group "=== 3. 纽约时区与 Killzones 设置 ==="
input ENUM_FTS_TZ_MODE     InpTzMode               = FTS_TZ_AUTO_SERVER; // 服务器转纽约时区模式
input double               InpFallbackUtcOffsetHrs = 0.0;              // 回测/兜底服务器 UTC 偏移（小时，Exness 填 0）
input bool                 InpFallbackUsDst        = false;            // 回测/兜底时服务器自身是否随美东切换夏令时
input bool                 InpShowKillzones        = true;             // 绘制 Killzones 背景区间
input bool                 InpKzAsiaOn             = true;             // 亚盘 Killzone
input string               InpKzAsiaSession        = "2000-0000";       // 亚盘纽约时段
input color                InpKzAsiaColor          = C'156,39,176';    // 亚盘颜色
input bool                 InpKzLondonOn           = true;             // 伦敦 Killzone
input string               InpKzLondonSession      = "0300-0500";       // 伦敦纽约时段
input color                InpKzLondonColor        = C'41,98,255';     // 伦敦颜色
input bool                 InpKzNyOn               = true;             // 纽约 Killzone
input string               InpKzNySession          = "0830-1100";       // 纽约早盘时段
input color                InpKzNyColor            = C'8,153,129';     // 纽约颜色
input bool                 InpKzLondonCloseOn      = true;             // 伦敦收盘 Killzone
input string               InpKzLondonCloseSession = "1100-1200";       // 伦敦收盘纽约时段
input color                InpKzLondonCloseColor   = C'247,166,0';     // 伦敦收盘颜色
input bool                 InpSilverBulletOn       = false;            // Silver Bullet 窗口 (10:00-11:00 & 14:00-15:00 NY)
input int                  InpKzDaysKept           = 3;                // 图表保留的 Killzone 天数 (1..15)
input bool                 InpKzKeepLiquidity      = true;             // Killzone 结束后保留高低点作流动性水平

input group "=== 4. 流动性水平与纽约关键开盘价 ==="
input bool                 InpPdhPdlOn             = true;             // 昨日高低点 (PDH / PDL)
input bool                 InpPwhPwlOn             = true;             // 上周高低点 (PWH / PWL)
input color                InpLiqColor             = C'120,123,134';   // 流动性线颜色
input ENUM_ICT_TAKEN_STYLE InpTakenStyle           = ICT_TAKEN_DOTTED; // 流动性被刺破后的处理
input int                  InpMaxLiqLevels         = 30;               // 最多保留流动性线数量 (5..100)
input double               InpLiqHideFarAtr        = 3.0;              // 隐藏距现价超过 N 倍日线 ATR 的未触发水平 (0=永不隐藏)
input bool                 InpMidnightOpenOn       = true;             // 纽约 00:00 午夜开盘价
input bool                 InpOpen0830On           = true;             // 纽约 08:30 开盘价
input bool                 InpOpen0930On           = true;             // 纽约 09:30 美股现金开盘价
input color                InpOpenColor            = C'41,98,255';     // 开盘价线颜色
input int                  InpOpenDaysKept         = 2;                // 保留开盘线天数 (1..10)

input group "=== 5. Fair Value Gaps (FVG / IFVG) 与市场结构 ==="
input bool                 InpShowFvgs             = true;             // 显示 FVG 失衡缺口
input bool                 InpShowIfvgs            = true;             // 显示反转缺口 IFVG
input double               InpFvgMinAtr            = 0.10;             // FVG 最小尺寸（ATR14 倍数）
input int                  InpFvgMaxPerSide        = 8;                // 每个方向最多保留 FVG 数量
input color                InpFvgBullColor         = C'8,153,129';     // 看涨 FVG 颜色
input color                InpFvgBearColor         = C'242,54,69';     // 看跌 FVG 颜色
input color                InpFvgInvColor          = C'120,123,134';   // 反转 IFVG 颜色
input bool                 InpShowStructure        = true;             // 显示 BOS / CHoCH
input int                  InpSwingLength          = 5;                // 摆动高低点左右确认根数 (2..20)
input bool                 InpLabelSwings          = true;             // 标注摆动点 (HH/HL/LH/LL)
input color                InpMsBullColor          = C'8,153,129';     // 看涨结构色
input color                InpMsBearColor          = C'242,54,69';     // 看跌结构色
input int                  InpMsKeepCount          = 20;               // 保留结构突破线数量 (5..100)
input bool                 InpShowPremDisc         = true;             // 显示最近结构腿的溢价/折价区与 50% 均衡线

input group "=== 6. 每日偏向面板与绘图参数 ==="
input bool                 InpShowPanel            = true;             // 显示 Daily Bias 上下文面板
input ENUM_FTS_PANEL_POS   InpPanelPos             = FTS_PANEL_TOP_RIGHT; // 面板锚点位置
input int                  InpPanelFontSize        = 8;                // 面板字体大小
input int                  InpDailySwingLength     = 2;                // 日线摆动确认长度 (1..5)
input int                  InpWarmupBars           = 800;              // 初始化历史预热 K 线根数
input bool                 InpDrawOnChart          = true;             // 在图表绘制指标对象（优化器下自动禁用）
input bool                 InpVerboseLog           = true;             // 打印详细运行日志

/// @brief 配置封装与合法性验证类。
class CFtsIctConceptsConfig
{
public:
   string               symbol;
   ENUM_TIMEFRAMES      workTf;
   ulong                magic;
   FtsTradeConfig       tradeCfg;

   ENUM_ICT_ENTRY_MODE  entryMode;
   bool                 requireLiqSweep;
   int                  sweepLookbackBars;
   bool                 requireMssAligned;
   int                  mssLookbackBars;
   bool                 useDailyBiasFilter;
   bool                 usePremDiscFilter;
   bool                 useMidnightFilter;
   bool                 tradeOnlyInKillzones;
   ENUM_ICT_SL_MODE     slMode;
   double               slAtrMult;
   double               slBufferAtrMult;
   int                  slFixedPoints;
   ENUM_ICT_TP_MODE     tpMode;
   double               tpRiskReward;
   double               tpAtrMult;
   int                  tpFixedPoints;
   double               minTargetRR;
   int                  cooldownBars;
   bool                 allowBuy;
   bool                 allowSell;

   ENUM_FTS_TZ_MODE     tzMode;
   double               fallbackUtcOffsetHrs;
   bool                 fallbackUsDst;
   bool                 showKillzones;
   bool                 kzAsiaOn;
   string               kzAsiaSession;
   color                kzAsiaColor;
   bool                 kzLondonOn;
   string               kzLondonSession;
   color                kzLondonColor;
   bool                 kzNyOn;
   string               kzNySession;
   color                kzNyColor;
   bool                 kzLcOn;
   string               kzLcSession;
   color                kzLcColor;
   bool                 silverBulletOn;
   int                  kzDaysKept;
   bool                 kzKeepLiquidity;

   bool                 pdhPdlOn;
   bool                 pwhPwlOn;
   color                liqColor;
   ENUM_ICT_TAKEN_STYLE takenStyle;
   int                  maxLiqLevels;
   double               liqHideFarAtr;
   bool                 midnightOpenOn;
   bool                 open0830On;
   bool                 open0930On;
   color                openColor;
   int                  openDaysKept;

   bool                 showFvgs;
   bool                 showIfvgs;
   double               fvgMinAtr;
   int                  fvgMaxPerSide;
   color                fvgBullColor;
   color                fvgBearColor;
   color                fvgInvColor;
   bool                 showStructure;
   int                  swingLength;
   bool                 labelSwings;
   color                msBullColor;
   color                msBearColor;
   int                  msKeepCount;
   bool                 showPremDisc;

   bool                 showPanel;
   ENUM_FTS_PANEL_POS   panelPos;
   int                  panelFontSize;
   int                  dailySwingLength;
   int                  warmupBars;
   bool                 drawOnChart;
   bool                 verboseLog;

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

      entryMode            = InpEntryMode;
      requireLiqSweep      = InpRequireLiqSweep;
      sweepLookbackBars    = InpSweepLookbackBars;
      requireMssAligned    = InpRequireMssAligned;
      mssLookbackBars      = InpMssLookbackBars;
      useDailyBiasFilter   = InpUseDailyBiasFilter;
      usePremDiscFilter    = InpUsePremDiscFilter;
      useMidnightFilter    = InpUseMidnightFilter;
      tradeOnlyInKillzones = InpTradeOnlyInKillzones;
      slMode               = InpSlMode;
      slAtrMult            = InpSlAtrMult;
      slBufferAtrMult      = InpSlBufferAtrMult;
      slFixedPoints        = InpSlFixedPoints;
      tpMode               = InpTpMode;
      tpRiskReward         = InpTpRiskReward;
      tpAtrMult            = InpTpAtrMult;
      tpFixedPoints        = InpTpFixedPoints;
      minTargetRR          = InpMinTargetRR;
      cooldownBars         = InpCooldownBars;
      allowBuy             = InpAllowBuy;
      allowSell            = InpAllowSell;

      tzMode               = InpTzMode;
      fallbackUtcOffsetHrs = InpFallbackUtcOffsetHrs;
      fallbackUsDst        = InpFallbackUsDst;
      showKillzones        = InpShowKillzones;
      kzAsiaOn             = InpKzAsiaOn;
      kzAsiaSession        = InpKzAsiaSession;
      kzAsiaColor          = InpKzAsiaColor;
      kzLondonOn           = InpKzLondonOn;
      kzLondonSession      = InpKzLondonSession;
      kzLondonColor        = InpKzLondonColor;
      kzNyOn               = InpKzNyOn;
      kzNySession          = InpKzNySession;
      kzNyColor            = InpKzNyColor;
      kzLcOn               = InpKzLondonCloseOn;
      kzLcSession          = InpKzLondonCloseSession;
      kzLcColor            = InpKzLondonCloseColor;
      silverBulletOn       = InpSilverBulletOn;
      kzDaysKept           = InpKzDaysKept;
      kzKeepLiquidity      = InpKzKeepLiquidity;

      pdhPdlOn             = InpPdhPdlOn;
      pwhPwlOn             = InpPwhPwlOn;
      liqColor             = InpLiqColor;
      takenStyle           = InpTakenStyle;
      maxLiqLevels         = InpMaxLiqLevels;
      liqHideFarAtr        = InpLiqHideFarAtr;
      midnightOpenOn       = InpMidnightOpenOn;
      open0830On           = InpOpen0830On;
      open0930On           = InpOpen0930On;
      openColor            = InpOpenColor;
      openDaysKept         = InpOpenDaysKept;

      showFvgs             = InpShowFvgs;
      showIfvgs            = InpShowIfvgs;
      fvgMinAtr            = InpFvgMinAtr;
      fvgMaxPerSide        = InpFvgMaxPerSide;
      fvgBullColor         = InpFvgBullColor;
      fvgBearColor         = InpFvgBearColor;
      fvgInvColor          = InpFvgInvColor;
      showStructure        = InpShowStructure;
      swingLength          = InpSwingLength;
      labelSwings          = InpLabelSwings;
      msBullColor          = InpMsBullColor;
      msBearColor          = InpMsBearColor;
      msKeepCount          = InpMsKeepCount;
      showPremDisc         = InpShowPremDisc;

      showPanel            = InpShowPanel;
      panelPos             = InpPanelPos;
      panelFontSize        = InpPanelFontSize;
      dailySwingLength     = InpDailySwingLength;
      warmupBars           = InpWarmupBars;
      drawOnChart          = InpDrawOnChart;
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
      if(dailySwingLength < 1 || dailySwingLength > 5)
      {
         errorReason = "InpDailySwingLength 必须在 [1, 5] 范围内";
         return(false);
      }
      if(maxLiqLevels < 5 || maxLiqLevels > 100)
      {
         errorReason = "InpMaxLiqLevels 必须在 [5, 100] 范围内";
         return(false);
      }
      if(fvgMaxPerSide < 1 || fvgMaxPerSide > 50)
      {
         errorReason = "InpFvgMaxPerSide 必须在 [1, 50] 范围内";
         return(false);
      }
      if(msKeepCount < 5 || msKeepCount > 100)
      {
         errorReason = "InpMsKeepCount 必须在 [5, 100] 范围内";
         return(false);
      }
      if(warmupBars < MathMax(100, swingLength * 4))
      {
         errorReason = "InpWarmupBars 过小，至少需 >= 100";
         return(false);
      }
      int sMin = 0, eMin = 0;
      if(kzAsiaOn && !CFtsNyTime::ParseSessionRange(kzAsiaSession, sMin, eMin))
      {
         errorReason = "亚盘 Killzone 时段格式非法（需 HHMM-HHMM）: " + kzAsiaSession;
         return(false);
      }
      if(kzLondonOn && !CFtsNyTime::ParseSessionRange(kzLondonSession, sMin, eMin))
      {
         errorReason = "伦敦 Killzone 时段格式非法（需 HHMM-HHMM）: " + kzLondonSession;
         return(false);
      }
      if(kzNyOn && !CFtsNyTime::ParseSessionRange(kzNySession, sMin, eMin))
      {
         errorReason = "纽约 Killzone 时段格式非法（需 HHMM-HHMM）: " + kzNySession;
         return(false);
      }
      if(kzLcOn && !CFtsNyTime::ParseSessionRange(kzLcSession, sMin, eMin))
      {
         errorReason = "伦敦收盘 Killzone 时段格式非法（需 HHMM-HHMM）: " + kzLcSession;
         return(false);
      }
      if(slAtrMult <= 0.0 || tpRiskReward <= 0.0 || tpAtrMult <= 0.0 || slFixedPoints <= 0 || tpFixedPoints <= 0)
      {
         errorReason = "止损止盈参数必须大于 0";
         return(false);
      }
      if(!allowBuy && !allowSell)
      {
         errorReason = "InpAllowBuy 与 InpAllowSell 不能同时为 false";
         return(false);
      }
      return(true);
   }
};

#endif // FTS_ICT_CONCEPTS_CONFIG_MQH
//+------------------------------------------------------------------+
