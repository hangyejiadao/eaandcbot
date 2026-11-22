//+------------------------------------------------------------------+
//|                                                        State.mqh |
//|  网格 EA 状态层：集中声明运行状态、篮子统计结构及终端持久化存取   |
//+------------------------------------------------------------------+
#ifndef GRIDEA_STATE_MQH
#define GRIDEA_STATE_MQH

#include <Trade\Trade.mqh>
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
};

/// @brief 交易执行对象，由应用层在初始化时配置魔术号与滑点，仅由执行层发送交易请求。
CTrade   g_trade;

/// @brief 当前品种 H1 周期 ATR 指标句柄，由应用层创建并在反初始化时成对释放。
int      g_hAtr              = INVALID_HANDLE;

/// @brief 当前品种 H1 周期 ADX 指标句柄，由应用层创建并在反初始化时成对释放。
int      g_hAdx              = INVALID_HANDLE;

/// @brief 当前品种 H1 周期 SMA 均线句柄，由应用层创建并在反初始化时成对释放。
int      g_hMa               = INVALID_HANDLE;

/// @brief 网格锚点参考价格（单位：报价价格，持久化），由状态恢复与应用层空仓重置写入。
double   g_anchor            = 0.0;

/// @brief 当前生效的网格间距（单位：报价价格差），由应用层在启动及 H1 新柱时刷新写入。
double   g_stepPrice         = 0.0;

/// @brief 硬止损或连续失败停机标志（持久化），由权益硬止损与执行层连续失败保护置为 true。
bool     g_halted            = false;

/// @brief 历史最高账户权益峰值（单位：账户货币，持久化），由状态恢复与应用层权益监控更新。
double   g_peakEquity        = 0.0;

/// @brief 多头侧篮子止损后的冷却截止时间（单位：服务器时间秒，持久化），由应用层写入。
datetime g_buyCooldownUntil  = 0;

/// @brief 空头侧篮子止损后的冷却截止时间（单位：服务器时间秒，持久化），由应用层写入。
datetime g_sellCooldownUntil = 0;

/// @brief 连续下单或平仓失败计数（单位：次），由执行层交易结果登记逻辑递增或清零。
int      g_failCount         = 0;

/// @brief 最近一次已处理的 H1 K 线开盘时间（单位：服务器时间秒），由应用层新柱检测写入。
datetime g_lastBarTime       = 0;

/// @brief 生成按当前图表品种与魔术号隔离的终端全局变量键名。
/// @param name 状态字段短名称（如 anchor、halted、peak、buyCd、sellCd）。
/// @return 完整的终端全局变量键名字符串。
string GridGvKey(const string name)
{
   return StringFormat("GridEa.%s.%I64d.%s", _Symbol, InpMagic, name);
}

/// @brief 将关键运行状态写入终端全局变量，确保 EA 或终端重启后可恢复。
/// @note 持久化字段包含锚点价格、停机标志、权益峰值及多空双侧冷却截止时间。
void GridSaveState()
{
   GlobalVariableSet(GridGvKey("anchor"), g_anchor);
   GlobalVariableSet(GridGvKey("halted"), g_halted ? 1.0 : 0.0);
   GlobalVariableSet(GridGvKey("peak"), g_peakEquity);
   GlobalVariableSet(GridGvKey("buyCd"), (double)g_buyCooldownUntil);
   GlobalVariableSet(GridGvKey("sellCd"), (double)g_sellCooldownUntil);
}

/// @brief 从终端全局变量读取并恢复运行状态；若无历史记录则用当前权益和报价中间价初始化。
/// @note 读取或初始化完成后会立刻回写持久化状态；若读取当前品种报价失败则锚点保持原值。
void GridLoadState()
{
   if(GlobalVariableCheck(GridGvKey("anchor")))
      g_anchor = GlobalVariableGet(GridGvKey("anchor"));
   if(GlobalVariableCheck(GridGvKey("halted")))
      g_halted = (GlobalVariableGet(GridGvKey("halted")) > 0.5);
   if(GlobalVariableCheck(GridGvKey("peak")))
      g_peakEquity = GlobalVariableGet(GridGvKey("peak"));
   if(GlobalVariableCheck(GridGvKey("buyCd")))
      g_buyCooldownUntil = (datetime)GlobalVariableGet(GridGvKey("buyCd"));
   if(GlobalVariableCheck(GridGvKey("sellCd")))
      g_sellCooldownUntil = (datetime)GlobalVariableGet(GridGvKey("sellCd"));

   double equity = AccountInfoDouble(ACCOUNT_EQUITY);
   if(g_peakEquity <= 0.0)
      g_peakEquity = equity;
   if(g_anchor <= 0.0)
   {
      MqlTick tick;
      if(SymbolInfoTick(_Symbol, tick))
         g_anchor = (tick.bid + tick.ask) * 0.5;
   }
   GridSaveState();
}

#endif
