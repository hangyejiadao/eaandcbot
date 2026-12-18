//+------------------------------------------------------------------+
//|                                                  Application.mqh |
//|   FTS Breaker & Unicorn EA 应用控制器：调度引擎、绘图与交易执行  |
//+------------------------------------------------------------------+
#ifndef FTS_BU_APPLICATION_MQH
#define FTS_BU_APPLICATION_MQH

#property strict

#include "Visuals.mqh"

/// @brief FTS Breaker & Unicorn EA 生命周期与调度控制器。
class CFtsBreakerUnicornApplication
{
private:
   CFtsBreakerUnicornConfig  m_cfg;
   CFtsBreakerUnicornEngine  m_engine;
   CFtsBreakerUnicornVisuals m_visuals;
   CFtsTradeExecutor         m_executor;

public:
   int Initialize()
   {
      m_cfg.LoadFromInputs();
      string err = "";
      if(!m_cfg.Validate(err))
      {
         Print("[FtsBreakerUnicornEa] 参数校验失败：", err);
         return(INIT_PARAMETERS_INCORRECT);
      }
      if(!m_executor.Configure(m_cfg.tradeCfg, err))
      {
         Print("[FtsBreakerUnicornEa] 交易执行器初始化失败：", err);
         return(INIT_FAILED);
      }

      m_visuals.Configure(m_cfg);
      if(m_engine.Initialize(m_cfg))
         m_visuals.Render(m_cfg, m_engine);
      else if(m_cfg.verboseLog)
         PrintFormat("[FtsBreakerUnicornEa] 历史 K 线暂不足以完成预热（%s %s），将在新柱到达时重试。",
                     m_cfg.symbol, EnumToString(m_cfg.workTf));

      PrintFormat("[FtsBreakerUnicornEa] 初始化完成：symbol=%s tf=%s entry=%s filter=%s sweep=%s",
                  m_cfg.symbol, EnumToString(m_cfg.workTf),
                  EnumToString(m_cfg.entryMode), EnumToString(m_cfg.zoneFilter),
                  m_cfg.requireSweep ? "ON" : "OFF");
      return(INIT_SUCCEEDED);
   }

   void Shutdown(const int reason)
   {
      m_visuals.Shutdown();
      if(m_cfg.verboseLog)
         PrintFormat("[FtsBreakerUnicornEa] 已卸载：symbol=%s reason=%d", m_cfg.symbol, reason);
   }

   void ProcessTick()
   {
      m_executor.ManageOpenPositions();

      FtsBuSnapshot snap;
      if(!m_engine.PollNewClosedBar(snap))
         return;

      m_visuals.Render(m_cfg, m_engine);

      // 可选：当对应方向的 Breaker 区域被实体收盘跌破/突破失效时自动平掉同向持仓
      if(m_cfg.exitOnZoneInvalidate)
      {
         if(snap.invalidatedBull && m_executor.CountPositions(1) > 0)
            m_executor.ClosePositions(1, "Breaker看涨区失效平多");
         if(snap.invalidatedBear && m_executor.CountPositions(-1) > 0)
            m_executor.ClosePositions(-1, "Breaker看跌区失效平空");
      }

      if(snap.signalDir == 0)
         return;

      bool isBuy = (snap.signalDir > 0);
      m_executor.OpenMarketOrder(isBuy, snap.slHint, snap.tpHint, snap.signalReason);
   }
};

#endif // FTS_BU_APPLICATION_MQH
//+------------------------------------------------------------------+
