//+------------------------------------------------------------------+
//|                                                  Application.mqh |
//|     FTS ICT Concepts EA 应用控制器：生命周期编排与信号执行       |
//+------------------------------------------------------------------+
#ifndef FTS_ICT_CONCEPTS_APPLICATION_MQH
#define FTS_ICT_CONCEPTS_APPLICATION_MQH

#property strict

#include "Visuals.mqh"

/// @brief FTS ICT Concepts EA 应用编排类：组合配置、引擎、图表绘制器与交易执行器。
class CFtsIctConceptsApplication
{
private:
   CFtsIctConceptsConfig  m_cfg;
   CFtsIctConceptsEngine  m_engine;
   CFtsIctConceptsVisuals m_visuals;
   CFtsTradeExecutor      m_executor;

public:
   int Initialize()
   {
      m_cfg.LoadFromInputs();
      string err = "";
      if(!m_cfg.Validate(err))
      {
         Print("[FtsIctConceptsEa] 参数校验失败：", err);
         return(INIT_PARAMETERS_INCORRECT);
      }
      if(!m_executor.Configure(m_cfg.tradeCfg, err))
      {
         Print("[FtsIctConceptsEa] 交易执行器初始化失败：", err);
         return(INIT_FAILED);
      }

      m_visuals.Configure(m_cfg);
      if(m_engine.Initialize(m_cfg))
         m_visuals.Render(m_cfg, m_engine);
      else if(m_cfg.verboseLog)
         PrintFormat("[FtsIctConceptsEa] 历史 K 线暂不足以完成预热（%s %s），将在新柱到达时重试。",
                     m_cfg.symbol, EnumToString(m_cfg.workTf));

      PrintFormat("[FtsIctConceptsEa] 初始化完成：symbol=%s tf=%s mode=%s liqSweep=%s mssAligned=%s premDisc=%s onlyKz=%s",
                  m_cfg.symbol, EnumToString(m_cfg.workTf), EnumToString(m_cfg.entryMode),
                  m_cfg.requireLiqSweep ? "ON" : "OFF",
                  m_cfg.requireMssAligned ? "ON" : "OFF",
                  m_cfg.usePremDiscFilter ? "ON" : "OFF",
                  m_cfg.tradeOnlyInKillzones ? "ON" : "OFF");
      return(INIT_SUCCEEDED);
   }

   void Shutdown(const int reason)
   {
      m_visuals.Shutdown();
      if(m_cfg.verboseLog)
         PrintFormat("[FtsIctConceptsEa] 已卸载：symbol=%s reason=%d", m_cfg.symbol, reason);
   }

   void ProcessTick()
   {
      m_executor.ManageOpenPositions();

      FtsIctSnapshot snap;
      if(!m_engine.PollNewClosedBar(snap))
         return;

      m_visuals.Render(m_cfg, m_engine);

      if(snap.signalDir == 0)
         return;

      bool isBuy = (snap.signalDir > 0);
      m_executor.OpenMarketOrder(isBuy, snap.slHint, snap.tpHint, snap.signalReason);
   }
};

#endif // FTS_ICT_CONCEPTS_APPLICATION_MQH
//+------------------------------------------------------------------+
