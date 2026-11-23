//+------------------------------------------------------------------+
//|                                          DailyLossGuardSmoke.mq5 |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property strict
#include "../SuperEa/DailyLossGuard.mqh"

/// @brief 本次烟测失败的断言数量。
int g_failures = 0;

/// @brief 记录单项边界检查是否符合预期。
/// @param passed 实际断言是否通过。
/// @param message 检查项中文说明。
void Check(const bool passed, const string message) {
   if(!passed) {
      g_failures++;
      Print("检查失败：", message);
   }
}

/// @brief 初始化测试器并验证每日最大亏损风控的纯计算函数、边界条件与配置校验。
/// @return 全部断言通过时返回 INIT_SUCCEEDED，否则返回 INIT_FAILED。
/// @note 本烟测不依赖外部 DLL，不发送网络请求，也不发起实盘下单。
int OnInit() {
   // 1. 当日零点计算测试
   Check(CalcServerDayStart(0) == 0, "无效时间戳 0 返回 0");
   Check(CalcServerDayStart(D'2026.11.23 14:52:05') == D'2026.11.23 00:00:00', "交易日盘中时间正确归零到当日 00:00:00");
   Check(CalcServerDayStart(D'2026.11.23 00:00:00') == D'2026.11.23 00:00:00', "交易日零点保持不变");
   Check(CalcServerDayStart(D'2026.11.24 00:00:01') == D'2026.11.24 00:00:00', "跨交易日零点正确切换");

   // 2. 亏损换算与边界判定测试
   Check(CalcDailyLossAmount(50.0) == 0.0, "当日盈利时亏损金额为 0");
   Check(CalcDailyLossAmount(0.0) == 0.0, "当日持平时亏损金额为 0");
   Check(MathAbs(CalcDailyLossAmount(-42.5) - 42.5) < 1e-9, "当日亏损时正确取绝对值");

   Check(!IsDailyLossThresholdReached(10.0, 100.0), "盈利时不触发每日最大亏损");
   Check(!IsDailyLossThresholdReached(0.0, 100.0), "零盈亏时不触发每日最大亏损");
   Check(!IsDailyLossThresholdReached(-99.99, 100.0), "亏损小于上限时不触发每日最大亏损");
   Check(IsDailyLossThresholdReached(-100.0, 100.0), "亏损恰好等于上限时触发每日最大亏损");
   Check(IsDailyLossThresholdReached(-100.01, 100.0), "亏损超过上限时触发每日最大亏损");
   Check(!IsDailyLossThresholdReached(-200.0, 0.0), "上限为 0 时拒绝触发");
   Check(!IsDailyLossThresholdReached(-200.0, -50.0), "上限为负数时拒绝触发");

   // 3. 配置校验与禁用/启用状态测试
   Check(ValidateDailyMaxLossConfig(false, 0.0), "未启用时允许上限为 0");
   Check(ValidateDailyMaxLossConfig(false, -10.0), "未启用时允许任意上限值");
   Check(!ValidateDailyMaxLossConfig(true, 0.0), "已启用时拒绝上限为 0");
   Check(!ValidateDailyMaxLossConfig(true, -100.0), "已启用时拒绝负上限");
   Check(ValidateDailyMaxLossConfig(true, 100.0), "已启用且正上限校验通过");

   // 4. 返回码判定测试
   Check(IsCloseRetcodeSuccess(TRADE_RETCODE_DONE), "平仓返回 DONE 判定成功");
   Check(IsCloseRetcodeSuccess(TRADE_RETCODE_DONE_PARTIAL), "平仓返回 DONE_PARTIAL 判定成功");
   Check(IsCloseRetcodeSuccess(TRADE_RETCODE_PLACED), "平仓返回 PLACED 判定成功");
   Check(!IsCloseRetcodeSuccess(TRADE_RETCODE_REJECT), "平仓返回 REJECT 判定失败");
   Check(IsDeleteRetcodeSuccess(TRADE_RETCODE_DONE), "撤单返回 DONE 判定成功");
   Check(IsDeleteRetcodeSuccess(TRADE_RETCODE_PLACED), "撤单返回 PLACED 判定成功");
   Check(!IsDeleteRetcodeSuccess(TRADE_RETCODE_MARKET_CLOSED), "撤单返回 MARKET_CLOSED 判定失败");

   // 5. 守护对象配置与未启用空操作行为测试
   DailyLossGuard guard;
   Check(!guard.IsEnabled(), "默认构造时风控未启用");
   Check(!guard.Configure(true, 0.0) && !guard.IsEnabled(), "非法正上限配置返回失败并保持禁用");
   Check(guard.Configure(false, 100.0) && !guard.IsEnabled(), "禁用配置成功且 IsEnabled 为 false");

   string notice = "stale";
   Check(!guard.Enforce(notice) && notice == "", "禁用状态下 Enforce 返回 false 并清空通知");

   Check(guard.Configure(true, 100.0) && guard.IsEnabled(), "启用有效上限后 IsEnabled 为 true");
   Check(!guard.IsBreachedOnDay(D'2026.11.23 12:00:00'), "初始启用状态下未处于熔断状态");

   PrintFormat("DailyLossGuardSmoke: %d failures", g_failures);
   return g_failures == 0 ? INIT_SUCCEEDED : INIT_FAILED;
}

/// @brief 首个报价到达后移除测试 EA，结束烟测。
void OnTick() {
   ExpertRemove();
}

/// @brief 返回测试器可读取的烟测结果。
/// @return 全部检查通过时返回 1.0，否则返回 0.0。
double OnTester() {
   return g_failures == 0 ? 1.0 : 0.0;
}
