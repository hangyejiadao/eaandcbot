//+------------------------------------------------------------------+
//|                                                  Application.mqh |
//|           Kaito EA 应用层：生命周期管理与各能力模块统一编排      |
//+------------------------------------------------------------------+
#ifndef KAITO_APPLICATION_MQH
#define KAITO_APPLICATION_MQH

#property strict

#include "Inputs.mqh"
#include "State.mqh"
#include "MarketData.mqh"
#include "Signals.mqh"
#include "Execution.mqh"
#include "Visuals.mqh"

/// @brief Kaito EA 应用控制器，统一管理参数校验、模块初始化、事件调度与资源清理。
class CKaitoApplication
{
private:
   /// @brief 集中运行状态。
   SKaitoRuntimeState  m_state;
   /// @brief 行情与指标数据模块。
   CKaitoMarketData    m_market;
   /// @brief 时间窗口信号引擎。
   CKaitoSignalEngine  m_signals;
   /// @brief 交易执行与风控模块。
   CKaitoTradeExecutor m_executor;
   /// @brief 图表信息面板模块。
   CKaitoPanel         m_panel;
   /// @brief 1 秒定时器是否已成功启动标志，用于卸载时成对清理。
   bool                m_timerActive;

   /// @brief 校验外部输入参数的合法性。
   /// @return 全部参数合法返回 true；存在非法配置时输出说明并返回 false。
   bool ValidateInputs() const
   {
      if(InpRiskType == FixedLots && InpLots <= 0.0)
      {
         Print("Kaito: Fixed Lot Size must be above 0.");
         return(false);
      }
      if(InpUseDailyDD && (InpMaxDailyLossPct <= 0.0 || InpMaxDailyLossPct >= 100.0))
      {
         Print("Kaito: the Daily Drawdown Protector needs a drawdown % above 0 and below 100.");
         return(false);
      }
      if(InpWinterGmtOffset < -12 || InpWinterGmtOffset > 14 ||
         InpSummerGmtOffset < -12 || InpSummerGmtOffset > 14)
      {
         Print("Kaito: Broker GMT offsets must be between -12 and +14 hours.");
         return(false);
      }
      return(true);
   }

   /// @brief 将策略基准分钟数格式化为对应经纪商服务器时间的 HH:MM 字符串。
   /// @param strategyMinute 策略基准时间（单位：距零点分钟数）。
   /// @param shiftSeconds 策略基准时间相对服务器时间的秒数差值（单位：秒）。
   /// @return 经纪商服务器时钟下的 HH:MM 文本。
   string FormatServerClockFromStrategyMinute(const int strategyMinute, const int shiftSeconds) const
   {
      int srvMin = strategyMinute - shiftSeconds / 60;
      while(srvMin < 0)
         srvMin += 1440;
      srvMin %= 1440;
      return(StringFormat("%02d:%02d", srvMin / 60, srvMin % 60));
   }

   /// @brief 打印初始化诊断日志，包括账户模式、经纪商时区换算结果、当日计划入场/平仓时间及风控提示。
   /// @param fillingOk 成交填充模式是否已按品种自动匹配成功。
   void LogInitSummary(const bool fillingOk) const
   {
      string accountMode = MQLInfoInteger(MQL_TESTER) ? "TESTER" :
                           (AccountInfoInteger(ACCOUNT_TRADE_MODE) == ACCOUNT_TRADE_MODE_REAL ? "REAL" : "DEMO");
      datetime serverNow   = TimeCurrent();
      int brokerOffset     = m_market.GetBrokerGmtOffset(serverNow, m_state);
      int shiftSeconds     = m_market.GetStrategyShiftSeconds(serverNow, m_state);
      int refOffset        = brokerOffset + shiftSeconds / 3600;
      string tzModeText    = (InpBrokerTzMode == BrokerTzAuto ?
                              (MQLInfoInteger(MQL_TESTER) ?
                               (m_state.testerTzAutoDetected ? "AUTO(Session)" : "AUTO(Fallback)") :
                               "AUTO(LiveGMT)") :
                              "MANUAL");

      Print("KAITO init OK | mode: ", accountMode, " | symbol: ", m_state.symbol, " | magic: ", InpMagicNumber,
            " | fillingBySymbol: ", fillingOk ? "OK" : "NOT REPORTED (broker may reject orders)");
      PrintFormat("KAITO Broker TZ: %s | broker=GMT%+d (winter=%+d, summer=%+d) | ref=GMT%+d | shift=%+dh",
                  tzModeText, brokerOffset, m_state.brokerWinterOffset, m_state.brokerSummerOffset,
                  refOffset, shiftSeconds / 3600);
      Print("KAITO entries today (server time): leg1 ",
            FormatServerClockFromStrategyMinute(KAITO_ENTRY_MINUTES[0] + m_state.offsetMinutes[0], shiftSeconds),
            " leg2 ",
            FormatServerClockFromStrategyMinute(KAITO_ENTRY_MINUTES[1] + m_state.offsetMinutes[1], shiftSeconds),
            " leg3 ",
            FormatServerClockFromStrategyMinute(KAITO_ENTRY_MINUTES[2] + m_state.offsetMinutes[2], shiftSeconds),
            " close ",
            FormatServerClockFromStrategyMinute(KAITO_BASE_CLOSE_MINUTE + m_state.offsetMinutes[3], shiftSeconds),
            " - entries already past today will not trigger; entries run Mon-Thu only.");

      if(!MQLInfoInteger(MQL_TRADE_ALLOWED) ||
         !TerminalInfoInteger(TERMINAL_TRADE_ALLOWED) ||
         !AccountInfoInteger(ACCOUNT_TRADE_ALLOWED))
      {
         Print("KAITO WARNING: Algo Trading is DISABLED (MT5 Algo button / terminal / account). Orders will be rejected until it is switched ON.");
      }
      if(AccountInfoInteger(ACCOUNT_MARGIN_MODE) == ACCOUNT_MARGIN_MODE_RETAIL_NETTING)
      {
         Print("KAITO WARNING: this is a NETTING account. The 3 buy legs merge into a single position (comments/tickets differ), so per-leg tracking will not match the tester. Use a HEDGING account for identical behaviour.");
      }
   }

   /// @brief 执行日内回撤保护检查，若本次刚触发熔断则立即重绘面板。
   void RunDailyLossProtection()
   {
      bool justBreached = false;
      m_executor.CheckDailyLoss(m_market, m_state, justBreached);
      if(justBreached)
         m_panel.Render(m_state, true);
   }

public:
   /// @brief 构造函数，初始化定时器标志并清零运行状态。
   CKaitoApplication() : m_timerActive(false)
   {
      m_state.Reset();
   }

   /// @brief 初始化全部模块、创建指标与定时器并渲染初始面板。
   /// @return 参数非法返回 INIT_PARAMETERS_INCORRECT；关键资源创建失败时释放已创建资源并返回 INIT_FAILED；成功返回 INIT_SUCCEEDED。
   /// @note 由 OnInit 回调触发。
   int Initialize()
   {
      if(!ValidateInputs())
         return(INIT_PARAMETERS_INCORRECT);

      m_state.Reset();
      m_state.symbol = _Symbol;
      for(int i = 0; i < KAITO_LEG_COUNT; i++)
         m_state.legComment[i] = InpTradeComment + IntegerToString(i + 1);

      bool fillingOk = false;
      m_executor.Configure(m_state.symbol, fillingOk);

      if(!m_market.Initialize(m_state.symbol))
      {
         Print("Kaito: could not create the ATR indicator - the EA cannot run.");
         Shutdown(REASON_INITFAILED);
         return(INIT_FAILED);
      }

      if(InpBrokerTzMode == BrokerTzAuto && MQLInfoInteger(MQL_TESTER))
      {
         m_state.testerTzAutoDetected = m_market.DetectTesterBrokerOffsets(m_state.brokerWinterOffset,
                                                                           m_state.brokerSummerOffset);
      }
      else
      {
         m_state.brokerWinterOffset   = InpWinterGmtOffset;
         m_state.brokerSummerOffset   = InpSummerGmtOffset;
         m_state.testerTzAutoDetected = false;
      }

      m_state.initialBalance = AccountInfoDouble(ACCOUNT_BALANCE);
      if(MQLInfoInteger(MQL_TESTER))
         MathSrand(KAITO_TESTER_RAND_SEED); // 策略测试器使用固定种子以保证回测完全可复现
      else
         MathSrand((uint)GetTickCount() ^ (uint)TimeCurrent()); // 实盘/模拟盘按挂载时刻随机化

      m_signals.RandomizeDailyOffsets(m_state);
      LogInitSummary(fillingOk);

      Comment("");
      m_panel.Configure(m_state.symbol);
      m_panel.Render(m_state, true);
      m_timerActive = EventSetTimer(1);
      return(INIT_SUCCEEDED);
   }

   /// @brief 卸载 EA 并成对释放定时器、指标句柄、图表画布及注释资源。
   /// @param reason 终端传入的卸载原因代码。
   /// @note 由 OnDeinit 回调触发，也可在初始化失败回滚路径复用。
   void Shutdown(const int reason)
   {
      if(m_timerActive)
      {
         EventKillTimer();
         m_timerActive = false;
      }
      m_market.Shutdown();
      m_panel.Destroy();
      Comment("");
   }

   /// @brief 响应实时报价事件：执行日内回撤守卫，并在新 M1 K 线到来时驱动跨日重置、到期平仓与三腿开仓逻辑。
   /// @note 由 OnTick 回调触发；仅在 M1 新柱到达时执行主策略逻辑，避免同分钟重复计算与下单。
   void ProcessTick()
   {
      RunDailyLossProtection();

      int bars = m_market.GetMinuteBarCount();
      if(bars == m_state.minuteBars)
         return;
      m_state.minuteBars = bars;

      datetime serverNow       = TimeCurrent();
      int shiftSeconds         = m_market.GetStrategyShiftSeconds(serverNow, m_state);
      datetime strategyNow     = serverNow + shiftSeconds;
      int currentStrategyDay   = (int)((long)strategyNow / 86400);
      if(currentStrategyDay != m_state.strategyDay)
      {
         m_state.strategyDay = currentStrategyDay;
         ArrayInitialize(m_state.didEnter, false);
         m_signals.RandomizeDailyOffsets(m_state);
      }

      m_panel.Render(m_state, false);

      double bid = 0.0, ask = 0.0;
      if(!m_market.GetBidAsk(bid, ask))
         return;

      MqlDateTime t;
      TimeToStruct(strategyNow, t);
      int minute                = t.hour * 60 + t.min;
      datetime strategyMidnight = (datetime)((long)currentStrategyDay * 86400);
      int cutoff                = m_signals.GetClosingMinute(m_market, m_state, strategyMidnight, shiftSeconds);
      bool closeAll             = false;
      if(m_signals.ShouldTriggerCloseCheck(minute, cutoff, m_state, closeAll))
         m_executor.CloseDuePositions(m_market, m_state, closeAll, strategyMidnight);

      double dailyAtr = 0.0;
      if(!m_market.TryGetClosedDailyAtr(dailyAtr))
      {
         if(!MQLInfoInteger(MQL_TESTER) && TimeCurrent() - m_state.lastAtrWarnTime >= 60)
         {
            m_state.lastAtrWarnTime = TimeCurrent();
            Print("Kaito: waiting for D1 ATR history (", m_market.GetDailyBarCount(),
                  " D1 bars so far) - entries pause until history syncs, then resume automatically.");
         }
         return;
      }

      double raw      = m_signals.ComputeRandomizedStopDistance(dailyAtr);
      double distance = ask - NormalizeDouble(ask - raw, _Digits);
      double buyLots  = m_executor.CalculateLots(m_state, ORDER_TYPE_BUY, ask, distance);
      //--- 保留原策略空头侧手数试算调用以严格对齐随机数序列（结果不用于下单）
      m_executor.CalculateLots(m_state, ORDER_TYPE_SELL, bid, NormalizeDouble(bid + raw, _Digits) - bid);

      serverNow    = TimeCurrent();
      shiftSeconds = m_market.GetStrategyShiftSeconds(serverNow, m_state);
      strategyNow  = serverNow + shiftSeconds;
      TimeToStruct(strategyNow, t);
      if(!m_signals.IsEntryAllowedToday(m_state, t.day_of_week))
         return;

      bool occupied[];
      m_executor.GetOccupiedLegs(m_state, occupied);

      for(int i = 0; i < KAITO_LEG_COUNT; i++)
      {
         serverNow        = TimeCurrent();
         shiftSeconds     = m_market.GetStrategyShiftSeconds(serverNow, m_state);
         strategyNow      = serverNow + shiftSeconds;
         TimeToStruct(strategyNow, t);
         minute           = t.hour * 60 + t.min;
         strategyMidnight = (datetime)((long)strategyNow / 86400 * 86400);
         int legCutoff    = m_signals.GetClosingMinute(m_market, m_state, strategyMidnight, shiftSeconds);
         if(m_signals.ShouldEnterLeg(i, occupied[i], minute, legCutoff, m_state))
         {
            if(m_executor.OpenLeg(m_market, m_state, i, buyLots, distance))
            {
               m_state.didEnter[i] = true;
               Print("Buy Signal...");
            }
         }
      }
   }

   /// @brief 响应 1 秒定时器事件：在无报价跳动时持续巡检日内回撤保护并刷新信息面板。
   /// @note 由 OnTimer 回调触发。
   void ProcessTimer()
   {
      RunDailyLossProtection();
      m_panel.Render(m_state, false);
   }
};

#endif // KAITO_APPLICATION_MQH
//+------------------------------------------------------------------+
