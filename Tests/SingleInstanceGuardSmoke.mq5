//+------------------------------------------------------------------+
//|                                      SingleInstanceGuardSmoke.mq5 |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property strict
#include "../SuperEa/SingleInstanceGuard.mqh"

/// @brief 本次单实例守卫烟测失败的断言数量（单位：个）。
int g_singleFailures = 0;

/// @brief 记录单项单实例守卫断言结果，失败时输出中文定位日志。
/// @param passed 实际断言是否通过。
/// @param message 检查项中文说明。
void CheckSingle(const bool passed, const string message) {
   if(!passed) {
      g_singleFailures++;
      Print("单实例烟测检查失败：", message);
   }
}

/// @brief 初始化单实例守卫烟测 EA，覆盖名称归一化、同款 EA 匹配、接管锁过期与令牌生成边界。
/// @return 全部断言通过时返回 INIT_SUCCEEDED，否则返回 INIT_FAILED。
/// @note 本烟测仅验证纯函数与接管锁逻辑，不关闭真实交易图表。
int OnInit() {
   // 1. 程序名归一化测试
   CheckSingle(NormalizeExpertProgramName("") == "", "空字符串归一化为空");
   CheckSingle(NormalizeExpertProgramName("   ") == "", "空白字符串归一化为空");
   CheckSingle(NormalizeExpertProgramName("SuperEa") == "superea", "纯名称转小写");
   CheckSingle(NormalizeExpertProgramName("SuperEa.ex5") == "superea", "带 .ex5 后缀去除后缀");
   CheckSingle(NormalizeExpertProgramName("SuperEa.EX5") == "superea", "带大写 .EX5 后缀去除后缀");
   CheckSingle(NormalizeExpertProgramName("eaandcbot\\SuperEa\\SuperEa") == "superea", "反斜杠相对路径提取程序名");
   CheckSingle(NormalizeExpertProgramName("Experts\\eaandcbot\\SuperEa\\SuperEa.ex5") == "superea", "完整反斜杠路径提取程序名并去后缀");
   CheckSingle(NormalizeExpertProgramName("  Experts/eaandcbot/SuperEa/SuperEa.ex5  ") == "superea", "正斜杠路径去空白并提取程序名");

   // 2. 同款 EA 匹配测试
   CheckSingle(IsSameExpertProgram("SuperEa", "superea"), "大小写不同判定为同款 EA");
   CheckSingle(IsSameExpertProgram("Experts\\eaandcbot\\SuperEa\\SuperEa.ex5", "SuperEa"), "跨路径与后缀判定为同款 EA");
   CheckSingle(!IsSameExpertProgram("", "SuperEa"), "空图表面板专家名不误判为同款 EA");
   CheckSingle(!IsSameExpertProgram("ExpertMACD", "SuperEa"), "其他 EA 名称不误判为同款 EA");
   CheckSingle(!IsSameExpertProgram("SuperEa2", "SuperEa"), "前缀相似的其他 EA 不误判为同款 EA");

   // 3. 接管锁过期与令牌生成测试
   CheckSingle(!IsTakeoverLockStale(0.0, 10000, 15000), "未加锁状态不判定为过期");
   CheckSingle(!IsTakeoverLockStale(5000.0, 19999, 15000), "未达过期边界时不判定为过期");
   CheckSingle(IsTakeoverLockStale(5000.0, 20000, 15000), "恰好达到 TTL 边界时判定为过期");
   CheckSingle(IsTakeoverLockStale(50000.0, 1000, 15000), "终端重启或计时回绕时判定为过期");

   CheckSingle(NextTakeoverLockToken(0.0, 0) == 1.0, "计时为 0 时生成非零令牌 1.0");
   CheckSingle(NextTakeoverLockToken(1234.0, 1234) == 1235.0, "同毫秒抢占时令牌自动避让递增");
   CheckSingle(NextTakeoverLockToken(1000.0, 2000) == 2000.0, "新毫秒抢占时直接采用当前计时");

   // 4. 活动实例序号取代判定测试
   CheckSingle(!IsInstanceSeqSuperseded(5.0, 0), "回测/未认领序号 0 不判定为被取代");
   CheckSingle(!IsInstanceSeqSuperseded(0.0, 1), "活动序号无效时不判定为被取代");
   CheckSingle(!IsInstanceSeqSuperseded(2.0, 2), "与活动序号相等时不判定为被取代");
   CheckSingle(IsInstanceSeqSuperseded(3.0, 2), "存在更大活动序号时判定为被取代");

   if(g_singleFailures > 0) {
      PrintFormat("SingleInstanceGuardSmoke 失败，共计 %d 项未通过", g_singleFailures);
      return INIT_FAILED;
   }
   Print("SingleInstanceGuardSmoke 全部断言通过");
   return INIT_SUCCEEDED;
}
//+------------------------------------------------------------------+
