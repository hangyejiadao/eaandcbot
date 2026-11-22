//+------------------------------------------------------------------+
//|                                                        State.mqh |
//|  网格 EA 状态层：封装运行状态类、篮子统计结构及终端持久化存取     |
//+------------------------------------------------------------------+
#ifndef GRIDEA_STATE_MQH
#define GRIDEA_STATE_MQH

#include "Inputs.mqh"

/// @brief 连续交易失败触发停机保护的次数上限（单位：次）。
const int GRID_MAX_CONSECUTIVE_FAILURES = 3;

/// @brief 交易请求默认允许的最大滑点（单位：点）。
const ulong GRID_TRADE_DEVIATION_POINTS = 30;

/// @brief 趋势过滤使用的 H1 ADX 指标周期（单位：根 K 线）。
const int GRID_ADX_PERIOD = 14;

/// @brief 单侧持仓篮子的汇总统计快照。
struct SideStats
{
   int    count;      // 本侧当前持仓笔数（单位：笔）
   double lots;       // 本侧当前持仓总手数（单位：手）
   double avgPrice;   // 本侧按手数加权的平均开仓价（单位：报价价格）
   double profit;     // 本侧当前总浮动盈亏（含库存费，单位：账户货币）
   double minOpen;    // 本侧所有持仓中的最低开仓价（多头层级参考，单位：报价价格）
   double maxOpen;    // 本侧所有持仓中的最高开仓价（空头层级参考，单位：报价价格）

   /// @brief 将单侧持仓统计快照全部字段清零。
   void Reset()
   {
      count    = 0;
      lots     = 0.0;
      avgPrice = 0.0;
      profit   = 0.0;
      minOpen  = 0.0;
      maxOpen  = 0.0;
   }
};

/// @brief 单笔持仓的稳定快照结构，用于对冲配对计算与稳定 ticket 批量平仓。
struct PositionSnapshot
{
   ulong              ticket;   // 持仓订单号
   ENUM_POSITION_TYPE type;     // 持仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）
   double             lots;     // 持仓手数（单位：手）
   double             open;     // 开仓价格（单位：报价价格）
   double             profit;   // 当前浮动盈亏（含库存费，单位：账户货币）

   /// @brief 将单笔持仓快照全部字段重置为默认值。
   void Reset()
   {
      ticket = 0;
      type   = POSITION_TYPE_BUY;
      lots   = 0.0;
      open   = 0.0;
      profit = 0.0;
   }
};

/// @brief 对冲削仓平仓计划汇总结构，记录盈利侧、被冲抵亏损侧及合并净盈利。
struct HedgePlan
{
   ENUM_POSITION_TYPE winType;    // 盈利侧方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）
   ENUM_POSITION_TYPE lossType;   // 被冲抵的亏损侧方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）
   int                winCount;   // 参与本次对冲的盈利侧持仓笔数（单位：笔）
   double             winProfit;  // 参与本次对冲的盈利侧合计浮盈（单位：账户货币）
   int                lossCount;  // 本次被削仓平掉的亏损侧持仓笔数（单位：笔）
   double             lossProfit; // 本次被削仓平掉的亏损侧合计浮亏（单位：账户货币，负值）
   double             netProfit;  // 本次对冲合并预计净盈亏（单位：账户货币）

   /// @brief 将对冲平仓计划各字段重置为默认值。
   void Reset()
   {
      winType    = POSITION_TYPE_BUY;
      lossType   = POSITION_TYPE_SELL;
      winCount   = 0;
      winProfit  = 0.0;
      lossCount  = 0;
      lossProfit = 0.0;
      netProfit  = 0.0;
   }
};

/// @brief 网格 EA 运行时状态与持久化管理类，集中维护锚点、间距、权益峰值、冷却期与停机标志。
class CGridState
{
private:
   /// @brief 当前绑定的交易品种名称，用于拼接持久化键名与读取初始报价。
   string   m_symbol;

   /// @brief 当前绑定的 EA 魔术号，用于拼接持久化键名。
   long     m_magic;

   /// @brief 网格锚点参考价格（单位：报价价格，持久化），由状态恢复与应用层空仓重置写入。
   double   m_anchor;

   /// @brief 当前生效的网格间距（单位：报价价格差），由应用层在启动及 H1 新柱时刷新写入。
   double   m_stepPrice;

   /// @brief 硬止损或连续失败停机标志（持久化），由权益硬止损与执行层连续失败保护置为 true。
   bool     m_halted;

   /// @brief 历史最高账户权益峰值（单位：账户货币，持久化），由状态恢复与应用层权益监控更新。
   double   m_peakEquity;

   /// @brief 多头侧篮子止损后的冷却截止时间（单位：服务器时间秒，持久化），由应用层写入。
   datetime m_buyCooldownUntil;

   /// @brief 空头侧篮子止损后的冷却截止时间（单位：服务器时间秒，持久化），由应用层写入。
   datetime m_sellCooldownUntil;

   /// @brief 连续下单或平仓失败计数（单位：次），由执行层交易结果登记逻辑递增或清零。
   int      m_failCount;

   /// @brief 最近一次已处理的 H1 K 线开盘时间（单位：服务器时间秒），由应用层新柱检测写入。
   datetime m_lastBarTime;

   /// @brief 记录本策略此前是否持有未平仓仓位，用于检测“有仓→双侧全平”转换以触发锚点重置。
   bool     m_hadPositions;

   /// @brief 最近一次已处理的均线实体突破反转信号对应的已收盘 H1 K 线开盘时间（单位：服务器时间秒），用于按柱去重。
   datetime m_lastMaBreakoutBarTime;

   /// @brief 生成按当前品种与魔术号隔离的终端全局变量键名。
   /// @param name 状态字段短名称（如 anchor、halted、peak、buyCd、sellCd）。
   /// @return 完整的终端全局变量键名字符串。
   string BuildGvKey(const string name) const
   {
      return StringFormat("GridEa.%s.%I64d.%s", m_symbol, m_magic, name);
   }

public:
   /// @brief 构造并初始化默认运行状态。
   CGridState()
      : m_symbol(_Symbol),
        m_magic(0),
        m_anchor(0.0),
        m_stepPrice(0.0),
        m_halted(false),
        m_peakEquity(0.0),
        m_buyCooldownUntil(0),
        m_sellCooldownUntil(0),
        m_failCount(0),
        m_lastBarTime(0),
        m_hadPositions(false),
        m_lastMaBreakoutBarTime(0)
   {
   }

   /// @brief 绑定当前运行配置中的品种与魔术号，并重置瞬时运行计数。
   /// @param config 已加载的策略配置对象。
   void Configure(const CGridConfig &config)
   {
      m_symbol                = config.Symbol();
      m_magic                 = config.Magic();
      m_failCount             = 0;
      m_lastBarTime           = 0;
      m_hadPositions          = false;
      m_lastMaBreakoutBarTime = 0;
   }

   /// @brief 将关键运行状态写入终端全局变量，确保 EA 或终端重启后可恢复。
   /// @note 持久化字段包含锚点价格、停机标志、权益峰值及多空双侧冷却截止时间。
   void Save() const
   {
      GlobalVariableSet(BuildGvKey("anchor"), m_anchor);
      GlobalVariableSet(BuildGvKey("halted"), m_halted ? 1.0 : 0.0);
      GlobalVariableSet(BuildGvKey("peak"), m_peakEquity);
      GlobalVariableSet(BuildGvKey("buyCd"), (double)m_buyCooldownUntil);
      GlobalVariableSet(BuildGvKey("sellCd"), (double)m_sellCooldownUntil);
   }

   /// @brief 从终端全局变量读取并恢复运行状态；若无历史记录则用当前权益和报价中间价初始化。
   /// @note 读取或初始化完成后会立刻回写持久化状态；若读取当前品种报价失败则锚点保持原值。
   void Load()
   {
      if(GlobalVariableCheck(BuildGvKey("anchor")))
         m_anchor = GlobalVariableGet(BuildGvKey("anchor"));
      if(GlobalVariableCheck(BuildGvKey("halted")))
         m_halted = (GlobalVariableGet(BuildGvKey("halted")) > 0.5);
      if(GlobalVariableCheck(BuildGvKey("peak")))
         m_peakEquity = GlobalVariableGet(BuildGvKey("peak"));
      if(GlobalVariableCheck(BuildGvKey("buyCd")))
         m_buyCooldownUntil = (datetime)GlobalVariableGet(BuildGvKey("buyCd"));
      if(GlobalVariableCheck(BuildGvKey("sellCd")))
         m_sellCooldownUntil = (datetime)GlobalVariableGet(BuildGvKey("sellCd"));

      double equity = AccountInfoDouble(ACCOUNT_EQUITY);
      if(m_peakEquity <= 0.0)
         m_peakEquity = equity;
      if(m_anchor <= 0.0)
      {
         MqlTick tick;
         if(SymbolInfoTick(m_symbol, tick) && tick.bid > 0.0 && tick.ask > 0.0)
            m_anchor = (tick.bid + tick.ask) * 0.5;
      }
      Save();
   }

   /// @brief 获取当前网格锚点价格。
   /// @return 锚点价格（单位：报价价格）。
   double Anchor() const { return m_anchor; }

   /// @brief 设置网格锚点价格。
   /// @param anchor 新的锚点价格（单位：报价价格）。
   void SetAnchor(const double anchor) { m_anchor = anchor; }

   /// @brief 获取当前生效的网格间距。
   /// @return 网格间距（单位：报价价格差）。
   double StepPrice() const { return m_stepPrice; }

   /// @brief 设置当前生效的网格间距。
   /// @param stepPrice 新的网格间距（单位：报价价格差）。
   void SetStepPrice(const double stepPrice) { m_stepPrice = stepPrice; }

   /// @brief 获取当前是否已处于风控停机状态。
   /// @return 已停机返回 true，正常运行返回 false。
   bool IsHalted() const { return m_halted; }

   /// @brief 设置风控停机状态标志。
   /// @param halted 是否停机。
   void SetHalted(const bool halted) { m_halted = halted; }

   /// @brief 获取历史最高账户权益峰值。
   /// @return 历史权益峰值（单位：账户货币）。
   double PeakEquity() const { return m_peakEquity; }

   /// @brief 更新历史最高账户权益峰值。
   /// @param peakEquity 新的权益峰值（单位：账户货币）。
   void SetPeakEquity(const double peakEquity) { m_peakEquity = peakEquity; }

   /// @brief 获取指定方向篮子止损后的冷却截止时间。
   /// @param type 持仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @return 冷却截止时间戳（单位：服务器时间秒）。
   datetime CooldownUntil(const ENUM_POSITION_TYPE type) const
   {
      return (type == POSITION_TYPE_BUY) ? m_buyCooldownUntil : m_sellCooldownUntil;
   }

   /// @brief 设置指定方向篮子止损后的冷却截止时间。
   /// @param type 持仓方向（POSITION_TYPE_BUY 或 POSITION_TYPE_SELL）。
   /// @param until 冷却截止时间戳（单位：服务器时间秒）。
   void SetCooldownUntil(const ENUM_POSITION_TYPE type, const datetime until)
   {
      if(type == POSITION_TYPE_BUY)
         m_buyCooldownUntil = until;
      else
         m_sellCooldownUntil = until;
   }

   /// @brief 获取当前连续交易失败次数。
   /// @return 连续失败次数（单位：次）。
   int FailCount() const { return m_failCount; }

   /// @brief 清零连续交易失败次数。
   void ResetFailCount() { m_failCount = 0; }

   /// @brief 将连续交易失败次数加 1 并返回累加后的值。
   /// @return 递增后的连续失败次数（单位：次）。
   int IncrementFailCount()
   {
      m_failCount++;
      return m_failCount;
   }

   /// @brief 获取最近一次已处理的 H1 K 线开盘时间。
   /// @return H1 K 线开盘时间戳（单位：服务器时间秒）。
   datetime LastBarTime() const { return m_lastBarTime; }

   /// @brief 更新最近一次已处理的 H1 K 线开盘时间。
   /// @param barTime H1 K 线开盘时间戳（单位：服务器时间秒）。
   void SetLastBarTime(const datetime barTime) { m_lastBarTime = barTime; }

   /// @brief 获取本策略此前是否处于有持仓状态。
   /// @return 此前存在未平仓仓位返回 true，一直空仓返回 false。
   bool HadPositions() const { return m_hadPositions; }

   /// @brief 设置本策略的有持仓跟踪标志。
   /// @param hadPositions 是否持有未平仓仓位。
   void SetHadPositions(const bool hadPositions) { m_hadPositions = hadPositions; }

   /// @brief 获取最近一次已处理的均线实体突破信号对应的已收盘 H1 K 线开盘时间。
   /// @return 已处理已收盘 H1 K 线开盘时间戳（单位：服务器时间秒）。
   datetime LastMaBreakoutBarTime() const { return m_lastMaBreakoutBarTime; }

   /// @brief 更新最近一次已处理的均线实体突破信号对应的已收盘 H1 K 线开盘时间。
   /// @param barTime 已收盘 H1 K 线开盘时间戳（单位：服务器时间秒）。
   void SetLastMaBreakoutBarTime(const datetime barTime) { m_lastMaBreakoutBarTime = barTime; }
};

#endif
