//+------------------------------------------------------------------+
//|                                                  Application.mqh |
//|     FTS SMT Divergence EA 应用控制器：生命周期编排与执行管理       |
//+------------------------------------------------------------------+
#ifndef FTS_SMT_APPLICATION_MQH
#define FTS_SMT_APPLICATION_MQH

#property strict

#include "Visuals.mqh"

/// @brief FTS SMT Divergence EA 应用编排类。
class CFtsSmtApplication
{
private:
   CFtsSmtConfig     m_cfg;
   CFtsSmtEngine     m_engine;
   CFtsSmtVisuals    m_visuals;
   CFtsTradeExecutor m_executor;

public:
   int Initialize()
   {
      m_cfg.LoadFromInputs();
      string err = "";
      if(!m_cfg.ValidateAndResolve(err))
      {
         Print("[FtsSmtDivergenceEa] 参数与对比品种校验失败：", err);
         return(INIT_PARAMETERS_INCORRECT);
      }
      if(!m_executor.Configure(m_cfg.tradeCfg, err))
      {
         Print("[FtsSmtDivergenceEa] 交易执行器初始化失败：", err);
         return(INIT_FAILED);
      }

      m_visuals.Configure(m_cfg);
      if(m_engine.Initialize(m_cfg))
         m_visuals.Render(m_cfg, m_engine);
      else if(m_cfg.verboseLog)
         PrintFormat("[FtsSmtDivergenceEa] 历史 K 线暂不足以完成预热（%s vs %s %s），将在新柱到达时重试。",
                     m_cfg.symbol, m_cfg.compareSymbol, EnumToString(m_cfg.workTf));

      PrintFormat("[FtsSmtDivergenceEa] 初始化完成：main=%s compare=%s tf=%s swMode=%s entry=%s kind=%s",
                  m_cfg.symbol, m_cfg.compareSymbol, EnumToString(m_cfg.workTf),
                  EnumToString(m_cfg.swingMode), EnumToString(m_cfg.entryMode), EnumToString(m_cfg.kindFilter));
      return(INIT_SUCCEEDED);
   }

   void Shutdown(const int reason)
   {
      m_visuals.Shutdown();
      if(m_cfg.verboseLog)
         PrintFormat("[FtsSmtDivergenceEa] 已卸载：symbol=%s compare=%s reason=%d",
                     m_cfg.symbol, m_cfg.compareSymbol, reason);
   }

   void ProcessTick()
   {
      m_executor.ManageOpenPositions();

      FtsSmtSnapshot snap;
      if(!m_engine.PollNewClosedBar(snap))
         return;

      m_visuals.Render(m_cfg, m_engine);

      // 可选：当滞后市场追平导致原有 SMT 关闭时自动平掉同向持仓
      if(m_cfg.closeWhenSmtCloses)
      {
         if(snap.closedBullSmt && m_executor.CountPositions(1) > 0)
            m_executor.ClosePositions(1, "SMT看涨背离结束平多");
         if(snap.closedBearSmt && m_executor.CountPositions(-1) > 0)
            m_executor.ClosePositions(-1, "SMT看跌背离结束平空");
      }

      if(snap.signalDir == 0)
         return;

      bool isBuy = (snap.signalDir > 0);
      m_executor.OpenMarketOrder(isBuy, snap.slHint, snap.tpHint, snap.signalReason);
   }
};

#endif // FTS_SMT_APPLICATION_MQH
//+------------------------------------------------------------------+
