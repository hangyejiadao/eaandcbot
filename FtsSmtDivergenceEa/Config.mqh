//+------------------------------------------------------------------+
//|                                                       Config.mqh |
//|           FTS SMT Divergence EA 参数、配对解析与校验器           |
//+------------------------------------------------------------------+
#ifndef FTS_SMT_CONFIG_MQH
#define FTS_SMT_CONFIG_MQH

#property strict

#include "Types.mqh"
#include "../FtsIctTradingView/Common/FtsNyTime.mqh"
#include "../FtsIctTradingView/Common/FtsChartDrawer.mqh"
#include "../FtsIctTradingView/Common/FtsTradeExecutor.mqh"

//============================= 输入参数 ==============================//
input group "=== 1. 基础交易与资金管理 ==="
input string               InpTradeSymbol           = "";               // 主交易品种（留空=当前图表品种）
input string               InpCompareSymbol         = "";               // 关联对比品种（留空自动配对 NQ<->ES, NAS100<->US500, XAU<->XAG, EUR<->GBP 等）
input ENUM_TIMEFRAMES      InpWorkTimeframe         = PERIOD_M15;       // 策略工作周期
input ulong                InpMagicNumber           = 202612183;        // EA 魔术码
input ENUM_FTS_LOT_MODE    InpLotMode               = FTS_LOT_FIXED;    // 手数计算模式
input double               InpFixedLot              = 0.01;             // 固定手数
input double               InpRiskPercent           = 1.0;              // 风险百分比（仅按风险算手数时有效）
input double               InpMaxLot                = 5.0;              // 单笔最大手数
input int                  InpSlippagePoints        = 30;               // 允许滑点（点数）
input double               InpMaxSpreadPoints       = 0.0;              // 最大允许点差（点数，<=0 不限）
input int                  InpMaxOpenPositions      = 1;                // 最大同时持仓笔数
input int                  InpMaxTradesPerDay       = 6;                // 每日最大开仓次数（<=0 不限）
input bool                 InpCloseOnOpposite       = true;             // 反向信号平掉已有对向持仓
input bool                 InpAllowBuy              = true;             // 允许做多
input bool                 InpAllowSell             = true;             // 允许做空

input group "=== 2. FTS SMT 核心指标参数 ==="
input int                  InpSwingLength           = 3;                // 摆动高低点左右确认根数 (1..10)
input ENUM_SMT_SWING_MODE  InpSwingMode             = SMT_SWINGS_LEG_ONLY; // 监控摆动模式（结构腿高低 / 全部摆动）
input int                  InpShowSmtKeepN          = 5;                // 图表最多保留 SMT 数量 (1..50)
input bool                 InpHideClosedSmts        = true;             // SMT 失效或完成后从图表隐藏移除
input color                InpBullColor             = C'8,153,129';     // 看涨 SMT 颜色
input color                InpBearColor             = C'242,54,69';     // 看跌 SMT 颜色

input group "=== 3. 策略入场规则与止损止盈 ==="
input ENUM_SMT_ENTRY_MODE  InpEntryMode             = SMT_ENTRY_DIRECT_CONFIRM; // 入场模式（即时拒绝 / 等小级别破位确认）
input ENUM_SMT_KIND_FILTER InpKindFilter            = SMT_KIND_BOTH;    // 扫损归属过滤（任意方 / 主品种扫 / 对比品种扫）
input bool                 InpRequireRejectCandle   = true;             // 即时模式要求当前 K 线收阳/收阴拒绝确认
input int                  InpMssConfirmWindowBars  = 16;               // 等待小级别结构确认的有效 K 线窗口（MSS 模式生效）
input bool                 InpCloseWhenSmtCloses    = false;            // 当已有订单对应的滞后市场追平导致 SMT 关闭时平仓
input ENUM_SMT_SL_MODE     InpSlMode                = SMT_SL_SWING_EXTREME; // 止损参考方式
input double               InpSlBufferAtrMult       = 0.25;             // 极值止损外加 ATR 缓冲倍数
input double               InpSlAtrMult             = 1.5;              // ATR 止损倍数
input int                  InpSlFixedPoints         = 300;              // 固定止损点数
input ENUM_SMT_TP_MODE     InpTpMode                = SMT_TP_RR_RATIO;  // 止盈计算方式
input double               InpTpRiskReward          = 2.0;              // 盈亏比倍数 (RR)
input double               InpTpAtrMult             = 3.0;              // ATR 止盈倍数
input int                  InpTpFixedPoints         = 600;              // 固定止盈点数
input bool                 InpUseBreakeven          = true;             // 盈利达标自动保本
input double               InpBreakevenRR           = 1.0;              // 保本触发 R 倍数
input double               InpBreakevenOffsetPts    = 5.0;              // 保本锁定点数
input bool                 InpUseTrailingStop       = false;            // 启用盈利移动止损
input double               InpTrailingStartPts      = 250.0;            // 移动止损启动盈利点数
input double               InpTrailingDistPts       = 150.0;            // 移动止损回撤距离点数
input double               InpTrailingStepPts       = 20.0;             // 移动止损推进步长点数
input int                  InpCooldownBars          = 2;                // 两次开仓最小间隔 K 线数

input group "=== 4. 纽约交易时段过滤 (可选) ==="
input ENUM_FTS_TZ_MODE     InpTzMode                = FTS_TZ_AUTO_SERVER; // 服务器转纽约时区模式
input double               InpFallbackUtcOffsetHrs  = 0.0;              // 回测/兜底服务器 UTC 偏移（小时）
input bool                 InpFallbackUsDst         = false;            // 回测/兜底时服务器自身是否随美东切换夏令时
input bool                 InpUseNySessionFilter    = false;            // 仅在纽约活跃时段内允许开新仓
input string               InpTradeSessionNy        = "0800-1600";      // 允许交易纽约时段 (HHMM-HHMM)

input group "=== 5. 图表显示与预热 ==="
input int                  InpWarmupBars            = 800;              // 初始化历史预热 K 线根数
input bool                 InpDrawOnChart           = true;             // 在图表绘制 SMT 连线与标签
input bool                 InpShowStatusPanel       = true;             // 显示多品种 SMT 状态监控面板
input ENUM_FTS_PANEL_POS   InpPanelPos              = FTS_PANEL_TOP_RIGHT; // 状态面板锚点位置
input bool                 InpVerboseLog            = true;             // 输出详细运行日志

/// @brief 配置封装与关联品种智能解析器。
class CFtsSmtConfig
{
private:
   static bool BrokerHasSymbol(const string sym, string &resolvedName)
   {
      resolvedName = "";
      if(sym == "")
         return(false);

      // 优先精确匹配
      if(SymbolInfoInteger(sym, SYMBOL_SELECT) || SymbolSelect(sym, true))
      {
         resolvedName = sym;
         return(true);
      }

      // 大小写不敏感扫描 MarketWatch 与券商全量品种列表
      string upperTarget = sym;
      StringToUpper(upperTarget);
      int total = SymbolsTotal(false);
      for(int i = 0; i < total; i++)
      {
         string candidate = SymbolName(i, false);
         string upperCand = candidate;
         StringToUpper(upperCand);
         if(upperCand == upperTarget && SymbolSelect(candidate, true))
         {
            resolvedName = candidate;
            return(true);
         }
      }
      return(false);
   }

   /// @brief 根据主品种及其后缀推导并检查正相关配对品种。
   static bool TryAutoPair(const string mainSym, string &peerOut)
   {
      peerOut = "";
      string basesSrc[] = {
         "MNQ",   "MES",
         "NQ",    "ES",
         "NAS100","US500",
         "USTEC", "SP500",
         "NDX",   "SPX500",
         "US100", "US500",
         "XAU",   "XAG",
         "GOLD",  "SILVER",
         "EURUSD","GBPUSD",
         "AUDUSD","NZDUSD",
         "USOIL", "UKOIL",
         "WTI",   "BRENT",
         "XTI",   "XBR",
         "BTC",   "ETH"
      };

      string upperMain = mainSym;
      StringToUpper(upperMain);

      int pairCount = ArraySize(basesSrc) / 2;
      for(int i = 0; i < pairCount; i++)
      {
         string a = basesSrc[i * 2];
         string b = basesSrc[i * 2 + 1];

         string matchFrom = "", matchTo = "";
         int posA = StringFind(upperMain, a);
         int posB = StringFind(upperMain, b);
         if(posA >= 0)
         {
            matchFrom = a;
            matchTo   = b;
         }
         else if(posB >= 0)
         {
            matchFrom = b;
            matchTo   = a;
         }
         else
         {
            continue;
         }

         int matchPos = (posA >= 0) ? posA : posB;
         string prefix = StringSubstr(mainSym, 0, matchPos);
         string suffix = StringSubstr(mainSym, matchPos + StringLen(matchFrom));
         string cand1 = prefix + matchTo + suffix;
         if(BrokerHasSymbol(cand1, peerOut))
            return(true);

         // 备用：无后缀核心名（例如 USTEC.c -> US500.c 不存在但 US500m 存在时做前匹配）
         int total = SymbolsTotal(false);
         string lookUpper = matchTo;
         StringToUpper(lookUpper);
         for(int s = 0; s < total; s++)
         {
            string symName = SymbolName(s, false);
            string uSym = symName;
            StringToUpper(uSym);
            if(StringFind(uSym, lookUpper) == 0 && StringLen(symName) <= StringLen(matchTo) + 4)
            {
               if(suffix == "" || StringFind(uSym, suffix) >= 0)
               {
                  if(SymbolSelect(symName, true))
                  {
                     peerOut = symName;
                     return(true);
                  }
               }
            }
         }
      }
      return(false);
   }

public:
   string               symbol;
   string               compareSymbol;
   ENUM_TIMEFRAMES      workTf;
   ulong                magic;
   FtsTradeConfig       tradeCfg;

   int                  swingLength;
   ENUM_SMT_SWING_MODE  swingMode;
   int                  showSmtKeepN;
   bool                 hideClosedSmts;
   color                bullColor;
   color                bearColor;

   ENUM_SMT_ENTRY_MODE  entryMode;
   ENUM_SMT_KIND_FILTER kindFilter;
   bool                 requireRejectCandle;
   int                  mssConfirmWindowBars;
   bool                 closeWhenSmtCloses;
   ENUM_SMT_SL_MODE     slMode;
   double               slBufferAtrMult;
   double               slAtrMult;
   int                  slFixedPoints;
   ENUM_SMT_TP_MODE     tpMode;
   double               tpRiskReward;
   double               tpAtrMult;
   int                  tpFixedPoints;
   int                  cooldownBars;
   bool                 allowBuy;
   bool                 allowSell;

   ENUM_FTS_TZ_MODE     tzMode;
   double               fallbackUtcOffsetHrs;
   bool                 fallbackUsDst;
   bool                 useNySessionFilter;
   string               tradeSessionNy;

   int                  warmupBars;
   bool                 drawOnChart;
   bool                 showStatusPanel;
   ENUM_FTS_PANEL_POS   panelPos;
   bool                 verboseLog;

   void LoadFromInputs()
   {
      symbol        = (InpTradeSymbol == "") ? Symbol() : InpTradeSymbol;
      compareSymbol = InpCompareSymbol;
      workTf        = (InpWorkTimeframe == PERIOD_CURRENT) ? Period() : InpWorkTimeframe;
      magic         = InpMagicNumber;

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
      swingMode            = InpSwingMode;
      showSmtKeepN         = InpShowSmtKeepN;
      hideClosedSmts       = InpHideClosedSmts;
      bullColor            = InpBullColor;
      bearColor            = InpBearColor;

      entryMode            = InpEntryMode;
      kindFilter           = InpKindFilter;
      requireRejectCandle  = InpRequireRejectCandle;
      mssConfirmWindowBars = InpMssConfirmWindowBars;
      closeWhenSmtCloses   = InpCloseWhenSmtCloses;
      slMode               = InpSlMode;
      slBufferAtrMult      = InpSlBufferAtrMult;
      slAtrMult            = InpSlAtrMult;
      slFixedPoints        = InpSlFixedPoints;
      tpMode               = InpTpMode;
      tpRiskReward         = InpTpRiskReward;
      tpAtrMult            = InpTpAtrMult;
      tpFixedPoints        = InpTpFixedPoints;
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

   /// @brief 解析对比品种（支持手填或自动匹配）并校检全量配置。
   bool ValidateAndResolve(string &errorReason)
   {
      errorReason = "";
      if(swingLength < 1 || swingLength > 10)
      {
         errorReason = "InpSwingLength 必须在 [1, 10] 范围内";
         return(false);
      }
      if(showSmtKeepN < 1 || showSmtKeepN > 50)
      {
         errorReason = "InpShowSmtKeepN 必须在 [1, 50] 范围内";
         return(false);
      }
      if(warmupBars < MathMax(250, FTS_SMT_MAXLEG + 20))
      {
         errorReason = "InpWarmupBars 建议至少 >= 420（需覆盖结构腿扫描最大 400 根历史）";
         return(false);
      }
      if(slAtrMult <= 0.0 || tpRiskReward <= 0.0 || tpAtrMult <= 0.0 || slFixedPoints <= 0 || tpFixedPoints <= 0)
      {
         errorReason = "止损止盈参数必须大于 0";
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

      string resolved = "";
      if(compareSymbol != "")
      {
         if(!BrokerHasSymbol(compareSymbol, resolved))
         {
            errorReason = "对比品种不可用或未在市场报价找到: " + compareSymbol;
            return(false);
         }
         compareSymbol = resolved;
      }
      else
      {
         if(!TryAutoPair(symbol, resolved))
         {
            errorReason = StringFormat("无法为 %s 自动匹配相关对比品种，请在 InpCompareSymbol 手动指定（如 XAGUSDm / US500 等）", symbol);
            return(false);
         }
         compareSymbol = resolved;
      }

      if(compareSymbol == symbol)
      {
         errorReason = "主品种与对比品种不能相同: " + symbol;
         return(false);
      }

      return(true);
   }
};

#endif // FTS_SMT_CONFIG_MQH
//+------------------------------------------------------------------+
