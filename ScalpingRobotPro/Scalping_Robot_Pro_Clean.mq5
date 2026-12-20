//+------------------------------------------------------------------+
//|                                     Scalping_Robot_Pro_Clean.mq5 |
//| 模块化整理版：基于 Scalping_Robot_Pro.mq5 无损拆分重构           |
//|                                         Copyright 2026, JONAVYFX |
//|                                       https://t.me/jonavyFxTrade |
//+------------------------------------------------------------------+
#property copyright   "SCALPING ROBOT PRO - JONAVY FX (Clean Modular Edition)"
#property link        "https://t.me/jonavyFxTrade"
#property description "Scalping Robot Pro 模块化整理版（保持与原版行为等价）。"
#property strict
#property version     "1.01"

//--- 按原始依赖顺序引入拆分后的能力模块
#include "CleanInclude/PanelArtwork.mqh"
#include "CleanInclude/Inputs.mqh"
#include "CleanInclude/EntryFilters.mqh"
#include "CleanInclude/EntryOrderPaths.mqh"
#include "CleanInclude/TradingSchedule.mqh"
#include "CleanInclude/OnTickEntryAndTimer.mqh"
#include "CleanInclude/OnTickMarketPrelude.mqh"
#include "CleanInclude/OnTickContinuation.mqh"
#include "CleanInclude/OnTickDispatch.mqh"
#include "CleanInclude/Indicators.mqh"
#include "CleanInclude/TesterSarPipeline.mqh"
#include "CleanInclude/OnInitAndDeinit.mqh"
#include "CleanInclude/InputAdapters.mqh"
#include "CleanInclude/RuntimeBindings.mqh"
#include "CleanInclude/LiveNonSarRoute.mqh"

//--- 运行时集中状态声明
SrpTesterSarPipelineSettings    g_pipeline_settings;              ///< OnTick 流水线静态配置
SrpTesterSarPipelineState       g_pipeline_state;                 ///< OnTick 流水线动态运行状态
SrpOnInitBootstrapState         g_bootstrap;                      ///< 初始化阶段创建的对象、指标句柄与状态集合
SrpOnInitInputsManaged          g_oninit_inputs;                  ///< 映射后的 OnInit 输入参数
SrpOnInitFilterSettingsManaged  g_filter_settings;                ///< 初始化过滤器配置（时间、新闻、外部过滤等）
SrpTimerExternalSettings        g_external_settings;              ///< 外部 AI 过滤配置
SrpLiveNonSarInputs             g_non_sar_inputs;                 ///< 实时非 SAR 路由输入配置
int                             g_last_processed_bars_960ac = 0;  ///< 上次已处理的 K 线总数（bars）
int                             g_pending_side_9bb60        = 0;  ///< 待处理挂单方向编码
long                            g_pending_started_9bb58     = 0;  ///< 待处理挂单起始时间戳
double                          g_pending_base_9bb68        = 0.0;///< 待处理挂单基准手数（lots）

uchar                           g_panel_created_9bb80       = 0;     ///< 信息面板是否已创建标记（非0=已创建）
bool                            g_tester_marker_96170       = false; ///< 回测模式辅助标记
bool                            g_timer_registered_9b9f0    = false; ///< 定时器是否已注册标记
int                             g_raw_oninit_result         = 0;     ///< OnInit 返回给终端的结果码
int                             g_raw_oninit_status         = -1;    ///< 内部初始化编排状态码
bool                            g_oninit_completed          = false; ///< OnInit 是否已成功完成

bool                            g_runtime_halt_latched      = false; ///< 运行时严重错误锁存标记
string                          g_runtime_halt_reason       = "";    ///< 运行时停止原因文本

SrpManagedArrayInt              g_sample_ms;                         ///< 波动率采样时间戳缓冲区（毫秒）
SrpManagedArrayDouble           g_sample_bid;                        ///< 波动率采样 Bid 价格缓冲区（price）
SrpManagedArrayInt              g_activity_ms;                       ///< Tick 活跃度时间戳缓冲区（毫秒）
double                          g_spread_history_960b0[];            ///< 历史点差缓冲区（points）
double                          g_price_samples_960f0[];             ///< 价格采样缓冲区（price）
int                             g_second_samples_96130[];            ///< 秒级采样时间戳缓冲区（秒）

/// @brief 实盘/回测运行时日历致命错误回调提供器。
class SrpRuntimeCalendarFatalProvider : public SrpIOnInitFilterProvidersManaged
{
public:
   /// @brief 当新闻日历缓存超出容量限制时触发运行时停机并请求移除 EA。
   virtual void RaiseCalendarCapacityFailure()
   {
      g_runtime_halt_reason  = "Calendar capacity exceeded";
      g_runtime_halt_latched = true;
      Print("Scalping_Robot_Pro_Clean 运行时停机: ", g_runtime_halt_reason);
      ExpertRemove();
   }
};

SrpRuntimeCalendarFatalProvider g_calendar_fatal_provider; ///< 日历致命错误回调实例

/// @brief 锁存停机标记、打印错误原因并请求终端移除 EA。
/// @param reason 导致停机的原因说明。
void Srp_RuntimeHalt(const string reason)
{
   if(g_runtime_halt_latched)
      return;
   g_runtime_halt_reason  = reason;
   g_runtime_halt_latched = true;
   Print("Scalping_Robot_Pro_Clean 运行时停机: ", reason);
   ExpertRemove();
}

/// @brief EA 初始化事件：加载输入参数、创建指标与面板对象、绑定流水线状态。
/// @return 初始化成功返回 INIT_SUCCEEDED，失败返回 INIT_FAILED 或对应错误码。
/// @note 会打印当前品种名称、小数位数(_Digits)和点值(_Point)，便于核对 2 位/3 位小数参数预设。
int OnInit()
{
   g_oninit_completed     = false;
   g_runtime_halt_latched = false;
   g_runtime_halt_reason  = "";
   g_raw_oninit_result    = INIT_FAILED;
   g_raw_oninit_status    = 0;

   PrintFormat("[SRP Clean] 初始化开始: symbol=%s, period=%s, digits=%d, point=%.*f, magic=%d",
               _Symbol, EnumToString(_Period), _Digits, _Digits, _Point, Magic);

   Srp_InitializeTesterSarFixedStateManaged(
      g_pipeline_settings, g_pipeline_state, g_oninit_inputs);
   Srp_LoadTesterSarDeclaredInputsManaged(g_pipeline_settings);
   Srp_LoadOnInitDeclaredInputsManaged(g_oninit_inputs);
   Srp_LoadTimerDeclaredInputsManaged(g_pipeline_state.timer_state);
   Srp_LoadLiveNonSarInputsManaged(g_non_sar_inputs);

   const string initial_news_url = Srp_InitialNewsSourceUrlManaged();
   const string initial_signing_material =
      Srp_InitialExternalSigningMaterialManaged();
   Srp_InitializeOnInitFilterGlobalsManaged(
      initial_news_url, initial_signing_material,
      ReportForUSD, ReportForEUR,
      doNotTradeBeforeInMinutes, doNotTradeAfterInMinutes,
      g_filter_settings, g_external_settings, g_pipeline_state.timer_state,
      g_timer_registered_9b9f0);

   const SrpOnInitCompositionResult init_status = Srp_RunOnInitManaged(
      g_oninit_inputs, g_filter_settings, g_external_settings,
      g_pipeline_state.timer_state,
      g_bootstrap, g_pipeline_settings.schedule, g_pipeline_state.panel_state,
      g_panel_created_9bb80, g_tester_marker_96170, g_timer_registered_9b9f0,
      g_pipeline_state.day_scoped_storage_96168, g_calendar_fatal_provider,
      g_raw_oninit_result);
   g_raw_oninit_status = (int)init_status;

   if(init_status == SRP_ONINIT_INDICATOR_FAILURE)
   {
      g_runtime_halt_reason = "Indicator initialization failed";
      return g_raw_oninit_result;
   }
   if(init_status != SRP_ONINIT_NORMAL_SUCCESS)
   {
      Srp_RuntimeHalt("Initialization status=" +
                      IntegerToString((int)init_status, 0, 0x20));
      return INIT_FAILED;
   }

   if(g_bootstrap.trade_9bb78 == NULL || g_bootstrap.position_9bb70 == NULL)
   {
      g_runtime_halt_reason  = "OnInit object allocation did not produce both native objects";
      g_runtime_halt_latched = true;
      ExpertRemove();
      return INIT_FAILED;
   }

   Srp_BindCompletedOnInitToTesterSarManaged(
      g_bootstrap, g_filter_settings, g_timer_registered_9b9f0,
      _Symbol, _Point, _Digits, g_pipeline_settings, g_pipeline_state);
   g_pipeline_settings.external_filter = g_external_settings;

   g_last_processed_bars_960ac = (int)g_bootstrap.raw_dword_960ac;
   g_pending_side_9bb60        = (int)g_bootstrap.raw_dword_9bb60;
   g_pending_started_9bb58     = (long)g_bootstrap.raw_qword_9bb58;

   SrpVolumeDoubleBits pending_base_bits;
   pending_base_bits.bits = g_bootstrap.raw_qword_9bb68;
   g_pending_base_9bb68   = pending_base_bits.value;

   g_oninit_completed = true;
   PrintFormat("[SRP Clean] 初始化完成: symbol=%s, digits=%d, maxOrders=%d, EntryDistance=%d, MaxSpread=%d, totalSL=%d",
               _Symbol, _Digits, maxOrders, EntryDistance, MaxSpreadForTrading, totalSL);
   return g_raw_oninit_result;
}

/// @brief 行情 Tick 事件：驱动主策略流水线，处理持仓保护、信号过滤与入场/平仓逻辑。
/// @note 由 MT5 终端在新报价到达时触发；不执行 Sleep 或无上限阻塞。
void OnTick()
{
   if(!g_oninit_completed || g_runtime_halt_latched)
      return;

   g_pipeline_settings.trade_suppressed = IsStopped();

   SrpTesterSarPipelineResult tick_result;
   const SrpTesterSarPipelineStatus status = Srp_RunTesterSarPipelineManaged(
      *g_bootstrap.trade_9bb78, g_bootstrap.position_9bb70,
      g_pipeline_settings, g_pipeline_state,
      g_bootstrap.indicators, g_activity_ms, g_sample_ms, g_sample_bid,
      g_spread_history_960b0, g_price_samples_960f0, g_second_samples_96130,
      tick_result);

   if(status == SRP_TESTER_SAR_PIPELINE_CALLBACK_COMPLETED)
      return;

   if(status == SRP_TESTER_SAR_PIPELINE_NON_SAR_CONTINUATION_REQUIRED)
   {
      const int tick_activity_count = g_activity_ms.Total();
      SrpLiveNonSarContinuationResult non_sar_result;
      const SrpLiveNonSarContinuationStatus non_sar_status =
         Srp_ContinueLiveNonSarAfterPreludeManaged(
            *g_bootstrap.trade_9bb78, g_bootstrap.position_9bb70,
            g_pipeline_settings, g_pipeline_state,
            tick_result, g_non_sar_inputs, g_bootstrap.indicators,
            tick_activity_count, g_last_processed_bars_960ac,
            g_pending_side_9bb60, g_pending_started_9bb58, g_pending_base_9bb68,
            non_sar_result);
      if(non_sar_status == SRP_LIVE_NON_SAR_CALLBACK_COMPLETED)
         return;

      Srp_RuntimeHalt("Signal processing status=" +
                      IntegerToString((int)non_sar_status, 0, 0x20) + " VA=" +
                      IntegerToString(non_sar_result.next_initial_route, 0, 0x20));
      return;
   }

   Srp_RuntimeHalt("Tick processing status=" +
                   IntegerToString((int)status, 0, 0x20) + " VA=" +
                   IntegerToString(tick_result.next_initial_route, 0, 0x20));
}

/// @brief 定时器事件：刷新时段/新闻/外部过滤状态以及图表信息面板。
/// @note 由 OnInit 注册的终端定时器触发，在 OnDeinit 中释放。
void OnTimer()
{
   if(!g_oninit_completed || g_runtime_halt_latched)
      return;

   const SrpTimerRunResult result = Srp_RunTimerNormalManaged(
      *g_bootstrap.trade_9bb78, g_pipeline_state.timer_state,
      g_pipeline_state.panel_state,
      g_pipeline_settings.schedule, g_pipeline_settings.news,
      g_pipeline_settings.external_filter, _Symbol,
      g_pipeline_state.day_scoped_storage_96168);
   if(result != SRP_TIMER_COMPLETED)
      Srp_RuntimeHalt("Timer processing status=" +
                      IntegerToString((int)result, 0, 0x20));
}

/// @brief EA 卸载事件：释放交易/持仓对象、指标句柄、数组缓存、定时器及图表对象。
/// @param reason 终端卸载原因码（REASON_*）。
void OnDeinit(const int reason)
{
   bool panel_flag_adapter = (g_panel_created_9bb80 != 0);
   Srp_OnDeinitManaged(
      g_bootstrap.trade_9bb78, g_bootstrap.position_9bb70, (uint)reason,
      g_bootstrap.indicators, g_activity_ms, g_sample_bid,
      g_sample_ms, panel_flag_adapter);

   g_panel_created_9bb80 = 0;
   PrintFormat("[SRP Clean] 卸载完成: symbol=%s, reason=%d", _Symbol, reason);
}
