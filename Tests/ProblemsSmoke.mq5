#property strict
#include "../Include/InputModel.mqh"
#include "../Include/CSafeList.mqh"

/// @brief 本次边界检查失败的断言数量。
int g_failures = 0;

/// @brief 记录生产方法的实际结果是否满足预期。
/// @param passed 实际检查结果。
/// @param message 检查项说明。
void Check(bool passed, string message) {
   if(!passed) {
      g_failures++;
      Print("检查失败：", message);
   }
}

/// @brief 测试器初始化时检查列表复制、索引边界和品种比例解析。
/// @return 全部检查通过时返回 INIT_SUCCEEDED，否则返回 INIT_FAILED。
/// @note 仅使用测试账户的品种属性，不调用交易、通知、DLL 或网络接口。
int OnInit() {
   if(SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_VALUE) <= 0 ||
      SymbolInfoDouble(_Symbol, SYMBOL_TRADE_TICK_SIZE) <= 0 ||
      SymbolInfoDouble(_Symbol, SYMBOL_POINT) <= 0) {
      Print("检查环境不可用：缺少品种点值或最小价格变动属性");
      return INIT_FAILED;
   }

   CSafeList<int> original;
   int value = 91;
   Check(!original.Find(0, value) && value == 91, "空列表读取失败且保留输出值");
   Check(!original.Find(-1, value) && value == 91, "拒绝负索引");
   int first = 37;
   int second = 88;
   original.Insert(first);
   original.Insert(second);
   CSafeList<int> copied(original);
   Check(copied.Count() == 2, "复制列表保留有效元素数量");
   Check(copied.Find(0, value) && value == 37, "复制列表首元素一致");
   Check(copied.Find(1, value) && value == 88, "复制列表末元素一致");
   value = 91;
   Check(!copied.Find(2, value) && value == 91, "拒绝读取容量范围内的无效元素");
   original.Insert(first);
   Check(original.Count() == 3 && copied.Count() == 2, "复制后独立增加元素");

   InputModel model;
   model.OtherRate = "EURUSD:2.5,broken,GBPUSD:3:4,USDJPY:0.75";
   model.SetOtherInfo();
   double rate = 0;
   Check(model.OtherMap.TryGetValue("EURUSD", rate) && rate == 2.5, "解析正常比例");
   Check(model.OtherMap.TryGetValue("USDJPY", rate) && rate == 0.75, "异常项后继续解析");
   Check(!model.OtherMap.ContainsKey("broken"), "跳过缺少比例的项目");
   Check(!model.OtherMap.ContainsKey("GBPUSD"), "跳过字段过多的项目");
   model.OtherRate = "";
   model.SetOtherInfo();
   Check(model.OtherMap.TryGetValue("EURUSD", rate) && rate == 2.5, "空配置保持已有缓存");

   PrintFormat("ProblemsSmoke: %d failures", g_failures);
   return g_failures == 0 ? INIT_SUCCEEDED : INIT_FAILED;
}

/// @brief 测试器首个报价到达后移除测试 EA，结束烟测。
/// @note 不开仓、不平仓，也不修改图表指标。
void OnTick() {
   ExpertRemove();
}

/// @brief 返回测试器可读取的边界检查结果。
/// @return 全部检查通过时返回 1，否则返回 0。
double OnTester() {
   return g_failures == 0 ? 1.0 : 0.0;
}
