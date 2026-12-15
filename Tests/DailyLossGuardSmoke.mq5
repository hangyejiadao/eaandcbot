//+------------------------------------------------------------------+
//|                                          DailyLossGuardSmoke.mq5 |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property strict
#include "../SuperEa/DailyLossGuard.mqh"
#include "../SuperEa/SingleLossGuard.mqh"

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

/// @brief 初始化测试器并验证每日最大亏损、当日最大盈利与单笔最大止损风控的纯计算、边界与配置校验。
/// @return 全部断言通过时返回 INIT_SUCCEEDED，否则返回 INIT_FAILED。
/// @note 本烟测不依赖外部 DLL，不发送网络请求，也不发起实盘下单。
int OnInit() {
   // 1. 当日零点计算测试
   Check(CalcServerDayStart(0) == 0, "无效时间戳 0 返回 0");
   Check(CalcServerDayStart(D'2026.11.23 14:52:05') == D'2026.11.23 00:00:00', "交易日盘中时间正确归零到当日 00:00:00");
   Check(CalcServerDayStart(D'2026.11.23 00:00:00') == D'2026.11.23 00:00:00', "交易日零点保持不变");
   Check(CalcServerDayStart(D'2026.11.24 00:00:01') == D'2026.11.24 00:00:00', "跨交易日零点正确切换");

   // 2. 每日亏损换算与边界判定测试
   Check(CalcDailyLossAmount(50.0) == 0.0, "当日盈利时亏损金额为 0");
   Check(CalcDailyLossAmount(0.0) == 0.0, "当日持平时亏损金额为 0");
   Check(MathAbs(CalcDailyLossAmount(-42.5) - 42.5) < 1e-9, "当日亏损时正确取绝对值");

   Check(!IsDailyLossThresholdReached(10.0, 100.0), "盈利时不触发每日最大亏损");
   Check(!IsDailyLossThresholdReached(0.0, 100.0), "零盈亏时不触发每日最大亏损");
   Check(!IsDailyLossThresholdReached(-99.99, 100.0), "亏损小于上限时不触发每日最大亏损");
   Check(IsDailyLossThresholdReached(-100.0, 100.0), "亏损恰好等于上限时触发每日最大亏损");
   Check(IsDailyLossThresholdReached(-100.01, 100.0), "亏损超过上限时触发每日最大亏损");
   Check(!IsDailyLossThresholdReached(-449.99, 450.0), "默认上限 450.0 下未达上限不触发每日最大亏损");
   Check(IsDailyLossThresholdReached(-450.0, 450.0), "默认上限 450.0 相等边界触发每日最大亏损");
   Check(!IsDailyLossThresholdReached(-200.0, 0.0), "上限为 0 时拒绝触发");
   Check(!IsDailyLossThresholdReached(-200.0, -50.0), "上限为负数时拒绝触发");

   // 3. 当日盈利换算与边界判定测试
   Check(CalcDailyProfitAmount(-50.0) == 0.0, "当日亏损时盈利金额为 0");
   Check(CalcDailyProfitAmount(0.0) == 0.0, "当日持平时盈利金额为 0");
   Check(MathAbs(CalcDailyProfitAmount(88.25) - 88.25) < 1e-9, "当日盈利时返回正数金额");

   Check(!IsDailyProfitThresholdReached(-10.0, 100.0), "亏损时不触发当日最大盈利");
   Check(!IsDailyProfitThresholdReached(0.0, 100.0), "零盈亏时不触发当日最大盈利");
   Check(!IsDailyProfitThresholdReached(99.99, 100.0), "盈利小于上限时不触发当日最大盈利");
   Check(IsDailyProfitThresholdReached(100.0, 100.0), "盈利恰好等于上限时触发当日最大盈利");
   Check(IsDailyProfitThresholdReached(100.01, 100.0), "盈利超过上限时触发当日最大盈利");
   Check(!IsDailyProfitThresholdReached(200.0, 0.0), "盈利上限为 0 时拒绝触发");
   Check(!IsDailyProfitThresholdReached(200.0, -50.0), "盈利上限为负数时拒绝触发");

   // 4. 单笔持仓亏损换算与边界判定测试
   Check(CalcSinglePositionLossAmount(25.0) == 0.0, "单笔持仓盈利时亏损金额为 0");
   Check(CalcSinglePositionLossAmount(0.0) == 0.0, "单笔持仓持平时亏损金额为 0");
   Check(MathAbs(CalcSinglePositionLossAmount(-37.5) - 37.5) < 1e-9, "单笔持仓亏损时正确取绝对值");

   Check(!IsSingleLossThresholdReached(10.0, 50.0), "单笔盈利时不触发单笔止损");
   Check(!IsSingleLossThresholdReached(0.0, 50.0), "单笔持平时不触发单笔止损");
   Check(!IsSingleLossThresholdReached(-49.99, 50.0), "单笔亏损小于上限时不触发单笔止损");
   Check(IsSingleLossThresholdReached(-50.0, 50.0), "单笔亏损恰好等于上限时触发单笔止损");
   Check(IsSingleLossThresholdReached(-50.01, 50.0), "单笔亏损超过上限时触发单笔止损");
   Check(!IsSingleLossThresholdReached(-100.0, 0.0), "单笔上限为 0 时拒绝触发");
   Check(!IsSingleLossThresholdReached(-100.0, -20.0), "单笔上限为负数时拒绝触发");

   // 5. 配置校验与禁用/启用状态测试
   Check(ValidateDailyMaxLossConfig(false, 0.0), "每日亏损未启用时允许上限为 0");
   Check(ValidateDailyMaxLossConfig(false, -10.0), "每日亏损未启用时允许任意上限值");
   Check(!ValidateDailyMaxLossConfig(true, 0.0), "每日亏损已启用时拒绝上限为 0");
   Check(!ValidateDailyMaxLossConfig(true, -100.0), "每日亏损已启用时拒绝负上限");
   Check(ValidateDailyMaxLossConfig(true, 100.0), "每日亏损已启用且正上限校验通过");

   Check(ValidateDailyMaxProfitConfig(false, 0.0), "当日盈利未启用时允许上限为 0");
   Check(ValidateDailyMaxProfitConfig(false, -10.0), "当日盈利未启用时允许任意上限值");
   Check(!ValidateDailyMaxProfitConfig(true, 0.0), "当日盈利已启用时拒绝上限为 0");
   Check(!ValidateDailyMaxProfitConfig(true, -100.0), "当日盈利已启用时拒绝负上限");
   Check(ValidateDailyMaxProfitConfig(true, 150.0), "当日盈利已启用且正上限校验通过");

   Check(ValidateSingleMaxLossConfig(false, 0.0), "单笔止损未启用时允许上限为 0");
   Check(ValidateSingleMaxLossConfig(false, -10.0), "单笔止损未启用时允许任意上限值");
   Check(!ValidateSingleMaxLossConfig(true, 0.0), "单笔止损已启用时拒绝上限为 0");
   Check(!ValidateSingleMaxLossConfig(true, -50.0), "单笔止损已启用时拒绝负上限");
   Check(ValidateSingleMaxLossConfig(true, 50.0), "单笔止损已启用且正上限校验通过");

   // 6. 返回码判定测试
   Check(IsCloseRetcodeSuccess(TRADE_RETCODE_DONE), "平仓返回 DONE 判定成功");
   Check(IsCloseRetcodeSuccess(TRADE_RETCODE_DONE_PARTIAL), "平仓返回 DONE_PARTIAL 判定成功");
   Check(IsCloseRetcodeSuccess(TRADE_RETCODE_PLACED), "平仓返回 PLACED 判定成功");
   Check(!IsCloseRetcodeSuccess(TRADE_RETCODE_REJECT), "平仓返回 REJECT 判定失败");
   Check(IsDeleteRetcodeSuccess(TRADE_RETCODE_DONE), "撤单返回 DONE 判定成功");
   Check(IsDeleteRetcodeSuccess(TRADE_RETCODE_PLACED), "撤单返回 PLACED 判定成功");
   Check(!IsDeleteRetcodeSuccess(TRADE_RETCODE_MARKET_CLOSED), "撤单返回 MARKET_CLOSED 判定失败");

   // 7. 每日守护对象配置与双限额组合测试
   DailyLossGuard guard;
   Check(!guard.IsEnabled(), "默认构造时每日风控未启用");
   Check(!guard.Configure(true, 0.0) && !guard.IsEnabled(), "非法每日亏损正上限配置返回失败并保持禁用");
   Check(guard.Configure(false, 100.0) && !guard.IsEnabled(), "仅传禁用亏损配置成功且 IsEnabled 为 false");
   Check(!guard.Configure(true, 100.0, true, 0.0) && !guard.IsEnabled(), "非法当日盈利正上限配置返回失败并整体禁用");
   Check(guard.Configure(false, 0.0, true, 200.0) &&
         guard.IsEnabled() && !guard.IsLossLimitEnabled() && guard.IsProfitLimitEnabled(),
         "仅启用当日最大盈利时配置生效");
   Check(guard.Configure(true, 100.0, true, 200.0) &&
         guard.IsEnabled() && guard.IsLossLimitEnabled() && guard.IsProfitLimitEnabled(),
         "同时启用每日最大亏损与当日最大盈利时配置生效");

   string notice = "stale";
   guard.Configure(false, 100.0, false, 200.0);
   Check(!guard.Enforce(notice) && notice == "", "双禁用状态下每日 Enforce 返回 false 并清空通知");

   Check(guard.Configure(true, 100.0, true, 200.0) && guard.IsEnabled(), "启用双限额后 IsEnabled 为 true");
   Check(guard.BreachReason() == DAILY_GUARD_BREACH_NONE, "初始启用状态下熔断原因为 NONE");
   Check(!guard.IsBreachedOnDay(D'2026.11.23 12:00:00'), "初始启用状态下未处于熔断状态");

   // 8. 单笔守护对象配置与空操作行为测试
   SingleLossGuard singleGuard;
   Check(!singleGuard.IsEnabled(), "默认构造时单笔止损风控未启用");
   Check(!singleGuard.Configure(true, 0.0) && !singleGuard.IsEnabled(), "非法单笔止损正上限配置返回失败并保持禁用");
   Check(singleGuard.Configure(false, 50.0) && !singleGuard.IsEnabled(), "禁用单笔止损配置成功且 IsEnabled 为 false");

   notice = "stale";
   Check(!singleGuard.Enforce(notice) && notice == "", "禁用状态下单笔 Enforce 返回 false 并清空通知");
   Check(singleGuard.Configure(true, 50.0) && singleGuard.IsEnabled(), "启用有效单笔止损上限后 IsEnabled 为 true");

   SingleLossExecutionReport report;
   notice = "stale";
   Check(!singleGuard.EnforceWithReport(notice, report) && notice == "" && report.breachedCount == 0,
         "无持仓时单笔 EnforceWithReport 返回 false 且统计归零");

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
