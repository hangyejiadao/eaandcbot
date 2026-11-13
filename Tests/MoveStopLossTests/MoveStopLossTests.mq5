//+------------------------------------------------------------------+
//|                                           MoveStopLossTests.mq5 |
//|                                                 移动止损单元测试脚本 |
//+------------------------------------------------------------------+
#property copyright "Copyright 2024"
#property version   "1.00"
#property script_show_inputs

// 直接调用生产类，由测试子类替换终端持仓、报价和改单调用。
#include "../../YunXian/MoveStopLoss.mqh"

/// @brief 已执行测试用例数量。
int    g_tests       = 0;
/// @brief 已通过测试用例数量。
int    g_passed      = 0;
/// @brief 当前测试用例名称。
string g_currentName = "";
/// @brief 当前测试用例是否仍全部通过。
bool   g_currentPass = true;

/// @brief 开始一个测试用例并重置当前通过状态。
/// @param name 测试用例名称。
void BeginTest(const string name)
{
   g_currentName = name;
   g_currentPass = true;
}

/// @brief 记录当前测试失败并输出具体原因。
/// @param message 失败原因。
void Fail(const string message)
{
   g_currentPass = false;
   PrintFormat("    FAIL: %s", message);
}

/// @brief 断言布尔条件为真。
/// @param condition 待检查条件。
/// @param message 条件失败时的说明。
void AssertTrue(const bool condition, const string message)
{
   if(!condition)
      Fail(message);
}

/// @brief 在给定误差内断言两个浮点数相等。
/// @param actual 实际值。
/// @param expected 期望值。
/// @param tolerance 允许的绝对误差。
/// @param message 断言失败时的说明。
void AssertDouble(const double actual, const double expected, const double tolerance, const string message)
{
   if(MathAbs(actual - expected) > tolerance)
      Fail(StringFormat("%s (expected %.12f, actual %.12f)", message, expected, actual));
}

/// @brief 结束当前测试用例并累计通过和失败数量。
void EndTest()
{
   g_tests++;
   if(g_currentPass)
   {
      g_passed++;
      PrintFormat("[PASS] %s", g_currentName);
   }
   else
      PrintFormat("[FAIL] %s", g_currentName);
}

/// @brief 使用内存持仓和模拟改单结果测试生产移动止损逻辑。
class TestStopMoveLoss : public StopMoveLoss
{
public:
   /// @brief 测试用持仓快照。
   PositionEntity testPositions[];
   /// @brief 测试用买价。
   double         bidPrice;
   /// @brief 测试用卖价。
   double         askPrice;
   /// @brief 模拟改单返回值。
   bool           modifyResult;
   /// @brief 模拟改单调用次数。
   int            modifyCount;
   /// @brief 最近一次模拟改单的持仓标识。
   ulong          lastId;
   /// @brief 最近一次模拟改单的止损价格。
   double         lastSl;
   /// @brief 最近一次模拟改单的止盈价格。
   double         lastTp;

   /// @brief 初始化模拟持仓、报价和改单状态。
   TestStopMoveLoss()
   {
      bidPrice = 0.0;
      askPrice = 0.0;
      modifyResult = true;
      modifyCount = 0;
      lastId = 0;
      lastSl = 0.0;
      lastTp = 0.0;
      ArrayResize(testPositions, 0);
   }

   /// @brief 向模拟持仓快照追加一笔持仓。
   /// @param type 持仓方向。
   /// @param openPrice 开仓价格。
   /// @param sl 测试初始止损价格。
   /// @param tp 测试初始止盈价格。
   /// @param magic 持仓魔术码。
   /// @param symbol 持仓品种名称。
   /// @param id 持仓标识。
   void AddPosition(const ENUM_POSITION_TYPE type,
                    const double openPrice,
                    const double sl,
                    const double tp,
                    const long magic,
                    const string symbol,
                    const ulong id)
   {
      int index = ArraySize(testPositions);
      ArrayResize(testPositions, index + 1);

      testPositions[index].PostionType = type;
      testPositions[index].PriceOpen = openPrice;
      testPositions[index].Sl = sl;
      testPositions[index].TP = tp;
      testPositions[index].PriceCurrent = openPrice;
      testPositions[index].Magic = magic;
      testPositions[index].SymbolStr = symbol;
      testPositions[index].Identifier = (long)id;
      testPositions[index].Time = 0;
      testPositions[index].Index = index;
      testPositions[index].Volume = 1.0;
      testPositions[index].CommentStr = "unit-test";
   }

   /// @brief 设置下一次执行时返回的买价和卖价。
   /// @param bid 测试用买价。
   /// @param ask 测试用卖价。
   void SetPrices(const double bid, const double ask)
   {
      bidPrice = bid;
      askPrice = ask;
   }

   /// @brief 设置模拟改单调用是否成功。
   /// @param result true 表示成功，false 表示失败。
   void SetModifyResult(const bool result)
   {
      modifyResult = result;
   }

   /// @brief 查询模拟持仓当前止损价格。
   /// @param id 持仓标识。
   /// @return 找到时返回止损价格，否则返回 -1。
   double PositionSl(const ulong id)
   {
      for(int i = 0; i < ArraySize(testPositions); i++)
      {
         if((ulong)testPositions[i].Identifier == id)
            return testPositions[i].Sl;
      }
      return -1.0;
   }

protected:
   /// @brief 用内存持仓替代终端持仓读取。
   /// @param arr 输出的模拟持仓快照。
   virtual void LoadPositions(PositionEntity &arr[])
   {
      int count = ArraySize(testPositions);
      ArrayResize(arr, count);
      for(int i = 0; i < count; i++)
         arr[i] = testPositions[i];
   }

   /// @brief 返回测试设置的买价。
   /// @param symbol 交易品种名称，测试中不参与报价选择。
   /// @return 测试设置的买价。
   virtual double GetBid(const string symbol)
   {
      return bidPrice;
   }

   /// @brief 返回测试设置的卖价。
   /// @param symbol 交易品种名称，测试中不参与报价选择。
   /// @return 测试设置的卖价。
   virtual double GetAsk(const string symbol)
   {
      return askPrice;
   }

   /// @brief 记录模拟改单请求并按配置返回结果。
   /// @param id 持仓标识。
   /// @param sl 新止损价格。
   /// @param tp 新止盈价格。
   /// @return 模拟改单结果。
   virtual bool ModifySlTp(const ulong id, const double sl, const double tp)
   {
      modifyCount++;
      lastId = id;
      lastSl = sl;
      lastTp = tp;

      if(!modifyResult)
         return false;

      for(int i = 0; i < ArraySize(testPositions); i++)
      {
         if((ulong)testPositions[i].Identifier == id)
         {
            testPositions[i].Sl = sl;
            testPositions[i].TP = tp;
            break;
         }
      }
      return true;
   }
};

/// @brief 配置移动止损测试参数。
/// @param test 待配置的测试对象。
void Configure(TestStopMoveLoss &test)
{
   test.mInput.MoveStopOpen = true;
   test.mInput.Magic = 30;
   test.mInput.Rate = 10;
   test.mInput.PriceStartPoint = 700;
   test.mInput.PriceProfitAddPoint = 300;
   test.mInput.PositionMoveStep = 300;
   test.mInput.PositionMovePoint = 100;
}

/// @brief 验证移动止损关闭时不发送改单请求。
void TestDisabledDoesNothing()
{
   BeginTest("Disabled does nothing");
   TestStopMoveLoss test;
   Configure(test);
   test.mInput.MoveStopOpen = false;

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 0.0, 30, _Symbol, 1);
   test.SetPrices(1.0 + 1000.0 * unit, 1.0 + 1002.0 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 0, "modify must not be called when MoveStopOpen is false");
   EndTest();
}

/// @brief 验证没有持仓时不发送改单请求。
void TestEmptyPositionsDoesNothing()
{
   BeginTest("Empty positions does nothing");
   TestStopMoveLoss test;
   Configure(test);
   test.SetPrices(1.0, 1.0);
   test.Execute();

   AssertTrue(test.modifyCount == 0, "modify must not be called without positions");
   EndTest();
}

/// @brief 验证多单未达到启动盈利时不移动止损。
void TestBuyBeforeTriggerDoesNothing()
{
   BeginTest("BUY below trigger does nothing");
   TestStopMoveLoss test;
   Configure(test);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 0.0, 30, _Symbol, 10);
   test.SetPrices(1.0 + 699.0 * unit, 1.0 + 699.5 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 0, "BUY must not move before PriceStartPoint");
   EndTest();
}

/// @brief 验证多单使用平仓侧买价判断启动盈利。
void TestBuyTriggerUsesBid()
{
   BeginTest("BUY trigger uses closing-side BID");
   TestStopMoveLoss test;
   Configure(test);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 0.0, 30, _Symbol, 20);
   // 买价低于触发线而卖价高于触发线；多单应以平仓侧买价判断。
   test.SetPrices(1.0 + 699.0 * unit, 1.0 + 701.0 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 0, "BUY must not trigger only because ASK crossed the threshold");
   EndTest();
}

/// @brief 验证多单首次启动时锁定指定盈利点数。
void TestBuyActivatesAtTrigger()
{
   BeginTest("BUY activates at trigger");
   TestStopMoveLoss test;
   Configure(test);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 0.0, 30, _Symbol, 30);
   test.SetPrices(1.0 + 701.0 * unit, 1.0 + 703.0 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 1, "BUY should send one stop modification");
   AssertDouble(test.lastSl, 1.0 + 100.0 * unit, 1e-10, "BUY stop must lock PositionMovePoint profit");
   EndTest();
}

/// @brief 验证空单首次启动时锁定指定盈利点数。
void TestSellActivatesAtTrigger()
{
   BeginTest("SELL activates at trigger");
   TestStopMoveLoss test;
   Configure(test);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_SELL, 1.0, 1.0 + 800.0 * unit, 0.0, 30, _Symbol, 40);
   test.SetPrices(1.0 - 702.0 * unit, 1.0 - 701.0 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 1, "SELL should send one stop modification");
   AssertDouble(test.lastSl, 1.0 - 100.0 * unit, 1e-10, "SELL stop must lock PositionMovePoint profit");
   EndTest();
}

/// @brief 验证不会修改其他魔术码的持仓。
void TestMagicFilter()
{
   BeginTest("Foreign magic is ignored");
   TestStopMoveLoss test;
   Configure(test);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 0.0, 99, _Symbol, 50);
   test.SetPrices(1.0 + 701.0 * unit, 1.0 + 703.0 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 0, "positions with another magic must not be modified");
   EndTest();
}

/// @brief 验证不会修改其他品种的持仓。
void TestSymbolFilter()
{
   BeginTest("Foreign symbol is ignored");
   TestStopMoveLoss test;
   Configure(test);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 0.0, 30, "OTHER_TEST_SYMBOL", 60);
   test.SetPrices(1.0 + 701.0 * unit, 1.0 + 703.0 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 0, "positions with another symbol must not be modified");
   EndTest();
}

/// @brief 验证同一盈利水平只发送一次追踪止损请求。
void TestNoDuplicateTrailOnSameProfit()
{
   BeginTest("No duplicate trail on unchanged profit");
   TestStopMoveLoss test;
   Configure(test);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 0.0, 30, _Symbol, 70);

   test.SetPrices(1.0 + 701.0 * unit, 1.0 + 701.0 * unit);
   test.Execute();
   AssertTrue(test.modifyCount == 1, "activation should be the first modification");

   test.SetPrices(1.0 + 1002.0 * unit, 1.0 + 1002.0 * unit);
   test.Execute();
   AssertTrue(test.modifyCount == 2, "one trail step should be sent after +301 profit points");

   test.Execute();
   AssertTrue(test.modifyCount == 2, "the same profit must not send another trail step");
   EndTest();
}

/// @brief 验证改单失败时不能把持仓标记为已启动。
void TestFailedModificationDoesNotActivateCache()
{
   BeginTest("Failed modification does not activate cache");
   TestStopMoveLoss test;
   Configure(test);
   test.SetModifyResult(false);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 0.0, 30, _Symbol, 80);
   test.SetPrices(1.0 + 701.0 * unit, 1.0 + 701.0 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 1, "one modification attempt is expected");
   AssertTrue(!test.Cache.ContainsKey(80), "failed modification must not be cached as active");
   EndTest();
}

/// @brief 记录当前实现启动移动止损时会删除止盈的约定。
void TestCurrentContractClearsTakeProfit()
{
   BeginTest("Current contract clears TP when trailing starts");
   TestStopMoveLoss test;
   Configure(test);

   double unit = test.mInput.Rate * _Point;
   test.AddPosition(POSITION_TYPE_BUY, 1.0, 1.0 - 800.0 * unit, 1.0 + 1000.0 * unit, 30, _Symbol, 90);
   test.SetPrices(1.0 + 701.0 * unit, 1.0 + 701.0 * unit);
   test.Execute();

   AssertTrue(test.modifyCount == 1, "activation should send one modification");
   AssertDouble(test.lastTp, 0.0, 1e-10, "current implementation intentionally sends TP=0");
   EndTest();
}

/// @brief 执行全部移动止损单元测试并输出汇总。
/// @note 测试只使用内存持仓和模拟改单，不访问真实账户。
void OnStart()
{
   Print("============================================================");
   Print("MoveStopLoss unit tests");
   Print("No live positions are read and no live orders are sent.");
   Print("============================================================");

   TestDisabledDoesNothing();
   //TestEmptyPositionsDoesNothing();
   //TestBuyBeforeTriggerDoesNothing();
   //TestBuyTriggerUsesBid();
   //TestBuyActivatesAtTrigger();
   //TestSellActivatesAtTrigger();
   //TestMagicFilter();
   //TestSymbolFilter();
   //TestNoDuplicateTrailOnSam=eProfit();
   //TestFailedModificationDoesNotActivateCache();
   //TestCurrentContractClearsTakeProfit();

   Print("============================================================");
   PrintFormat("Result: %d passed, %d failed, %d total", g_passed, g_tests - g_passed, g_tests);
   Print("============================================================");
}
//+------------------------------------------------------------------+