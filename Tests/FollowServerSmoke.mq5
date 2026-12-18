//+------------------------------------------------------------------+
//|                                            FollowServerSmoke.mq5 |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#property strict
#include "../FollowEaServer/FollowProtocol.mqh"
#include "../FollowEaClient/FollowEaHelper.mqh"

/// @brief 本次跟单协议烟测失败的断言数量。
int g_followFailures = 0;

/// @brief 记录单项跟单协议断言结果，失败时输出中文定位说明。
/// @param passed 实际断言是否通过。
/// @param message 断言项中文说明。
void CheckFollow(const bool passed, const string message) {
   if(!passed) {
      g_followFailures++;
      Print("跟单烟测检查失败：", message);
   }
}

/// @brief 初始化跟单协议烟测 EA，覆盖配置校验、品种过滤、事务过滤、27 字段序列化、从端盈亏解析与有界命令队列。
/// @return 全部断言通过时返回 INIT_SUCCEEDED，否则返回 INIT_FAILED。
/// @note 本烟测仅依赖纯 MQL5 协议模块 FollowProtocol.mqh，不加载 libzmq.dll，不发起网络通信或实盘交易。
int OnInit() {
   // 1. 配置校验测试
   FollowServerConfig cfg;
   cfg.Reset();
   string err = "";
   CheckFollow(ValidateFollowServerConfig(cfg, err) && err == "", "默认关闭状态配置校验通过");

   cfg.enabled = false;
   cfg.port = 0;
   cfg.profitPollMs = -1;
   cfg.replyTimeoutMs = 0;
   CheckFollow(ValidateFollowServerConfig(cfg, err), "关闭状态下允许任意端口和周期值");

   cfg.Reset();
   cfg.enabled = true;
   CheckFollow(ValidateFollowServerConfig(cfg, err) && err == "", "启用且默认参数(端口9977/轮询1000ms/超时5000ms)校验通过");

   cfg.port = 0;
   CheckFollow(!ValidateFollowServerConfig(cfg, err) && err != "", "启用时拒绝端口 0");
   cfg.port = 65536;
   CheckFollow(!ValidateFollowServerConfig(cfg, err) && err != "", "启用时拒绝端口 65536");
   cfg.port = 9977;
   cfg.profitPollMs = 0;
   CheckFollow(!ValidateFollowServerConfig(cfg, err) && err != "", "启用时拒绝盈亏轮询周期 <= 0");
   cfg.profitPollMs = 1000;
   cfg.replyTimeoutMs = -5;
   CheckFollow(!ValidateFollowServerConfig(cfg, err) && err != "", "启用时拒绝响应超时 <= 0");

   // 2. 品种过滤与“主:从”关系解析测试
   string symbols[];
   CheckFollow(ParseFollowMasterSymbols("", symbols) == 0 && IsFollowSymbolAllowed("XAUUSD", symbols),
               "空品种配置解析为 0 条并放行全部品种");

   int symCount = ParseFollowMasterSymbols(" XAUUSD:XAUUSDm , BTCUSDm:BTCUSDm , XAUUSD:XAUUSD.c , :BAD , BAD2: , A:B:C ", symbols);
   CheckFollow(symCount == 2, "主从关系解析正确去重并跳过非法条目");
   CheckFollow(IsFollowSymbolAllowed("XAUUSD", symbols), "白名单放行 XAUUSD");
   CheckFollow(IsFollowSymbolAllowed("BTCUSDm", symbols), "白名单放行 BTCUSDm");
   CheckFollow(!IsFollowSymbolAllowed("EURUSD", symbols), "白名单拦截未配置品种 EURUSD");

   int plainCount = ParseFollowMasterSymbols("XAUUSD, USDJPY", symbols);
   CheckFollow(plainCount == 2 && IsFollowSymbolAllowed("USDJPY", symbols) && !IsFollowSymbolAllowed("GBPUSD", symbols),
               "支持纯逗号分隔主端品种白名单");

   // 3. 交易事务过滤规则测试
   MqlTradeTransaction trans;
   MqlTradeRequest req;
   MqlTradeResult res;
   ZeroMemory(trans);
   ZeroMemory(req);
   ZeroMemory(res);

   trans.type = TRADE_TRANSACTION_DEAL_ADD;
   req.symbol = "XAUUSD";
   res.order = 1001;
   res.retcode = TRADE_RETCODE_DONE;
   CheckFollow(!ShouldBroadcastFollowTransaction(trans, req, res), "非 TRADE_TRANSACTION_REQUEST 事件不广播");

   trans.type = TRADE_TRANSACTION_REQUEST;
   res.order = 0;
   CheckFollow(!ShouldBroadcastFollowTransaction(trans, req, res), "result.order 为 0 时不广播");

   res.order = 1001;
   res.retcode = TRADE_RETCODE_REJECT;
   CheckFollow(!ShouldBroadcastFollowTransaction(trans, req, res), "交易返回失败状态码时不广播");

   res.retcode = TRADE_RETCODE_DONE;
   req.symbol = "   ";
   CheckFollow(!ShouldBroadcastFollowTransaction(trans, req, res), "品种为空白时不广播");

   req.symbol = "XAUUSD";
   CheckFollow(ShouldBroadcastFollowTransaction(trans, req, res), "DONE 成功请求允许广播");
   res.retcode = TRADE_RETCODE_DONE_PARTIAL;
   CheckFollow(ShouldBroadcastFollowTransaction(trans, req, res), "DONE_PARTIAL 部分成交请求允许广播");
   res.retcode = TRADE_RETCODE_PLACED;
   CheckFollow(ShouldBroadcastFollowTransaction(trans, req, res), "PLACED 已受理请求允许广播");

   // 4. 27 字段协议序列化测试（与 FollowEaClient::ServerOrderTranModel 字段索引逐项核对）
   ZeroMemory(req);
   ZeroMemory(res);
   res.retcode = TRADE_RETCODE_DONE;
   res.deal = 88001;
   res.order = 987654321;
   res.volume = 0.25;
   res.price = 2650.45;
   res.bid = 2650.35;
   res.ask = 2650.45;
   res.comment = "done|ok\nok";
   res.request_id = 42;
   res.retcode_external = 0;

   req.action = TRADE_ACTION_DEAL;
   req.magic = 10;
   req.order = 0; // 市价开仓 EA 请求原值通常为 0，应回退填充为 result.order
   req.symbol = "XAUUSD";
   req.volume = 0.25;
   req.price = 2650.45;
   req.stoplimit = 0.0;
   req.sl = 2638.45;
   req.tp = 2668.45;
   req.deviation = 50;
   req.type = ORDER_TYPE_BUY;
   req.type_filling = ORDER_FILLING_IOC;
   req.type_time = ORDER_TIME_GTC;
   req.expiration = 0;
   req.comment = "SuperEa|Open\r\nTest";
   req.position = 0;
   req.position_by = 0;

   string wire = SerializeFollowTradeTransaction(req, res, 2);
   string fields[];
   ushort pipeSep = StringGetCharacter("|", 0);
   int fieldCount = StringSplit(wire, pipeSep, fields);
   CheckFollow(fieldCount == 28 && fields[27] == "", "序列化输出保持 27 字段及末尾竖线格式");
   if(fieldCount >= 27) {
      CheckFollow(fields[0] == IntegerToString((int)TRADE_RETCODE_DONE), "arr[0] 为 retcode");
      CheckFollow(fields[1] == "88001", "arr[1] 为 deal");
      CheckFollow(fields[2] == "987654321", "arr[2] 为 result.order");
      CheckFollow(fields[3] == "0.25", "arr[3] 为 result.volume 且去除尾零");
      CheckFollow(fields[4] == "2650.45", "arr[4] 为 result.price");
      CheckFollow(fields[7] == "done/ok ok", "arr[7] 已清洗竖线与换行符");
      CheckFollow(fields[8] == "42", "arr[8] 为 request_id");
      CheckFollow(fields[10] == IntegerToString((int)TRADE_ACTION_DEAL), "arr[10] 为 request.action");
      CheckFollow(fields[11] == "10", "arr[11] 为 request.magic");
      CheckFollow(fields[12] == "987654321", "arr[12] 市价开仓自动回填主单号 result.order");
      CheckFollow(fields[13] == "XAUUSD", "arr[13] 为 request.symbol");
      CheckFollow(fields[14] == "0.25", "arr[14] 为 request.volume");
      CheckFollow(fields[17] == "2638.45", "arr[17] 保留完整浮点止损价而非截断整数");
      CheckFollow(fields[18] == "2668.45", "arr[18] 保留完整浮点止盈价");
      CheckFollow(fields[24] == "SuperEa/Open  Test", "arr[24] 注释中的竖线与回车换行已清洗");
      CheckFollow(fields[25] == "0", "arr[25] 开仓时 position 为 0");
   }

   // 平仓场景下 arr[12] 保持原 request.order=0，arr[25] 保留目标主单 position
   req.order = 0;
   req.position = 987654321;
   req.type = ORDER_TYPE_SELL;
   res.order = 999111;
   string closeWire = SerializeFollowTradeTransaction(req, res, 2);
   string closeFields[];
   int closeFieldCount = StringSplit(closeWire, pipeSep, closeFields);
   CheckFollow(closeFieldCount == 28 && closeFields[12] == "0" && closeFields[25] == "987654321",
               "平仓序列化保留 request.position 且不误改 request.order");

   // 5. 从端浮动盈亏解析与合并计算测试（纯单向，不反向平仓）
   double slaveProfit = 999.0;
   CheckFollow(TryParseFollowSlaveProfit("Profit:12.34000000,987654321:0.25000000", slaveProfit) &&
               MathAbs(slaveProfit - 12.34) < 1e-9,
               "正确解析带持仓明细的正盈利从端回包");
   CheckFollow(TryParseFollowSlaveProfit("Profit:-45.67", slaveProfit) &&
               MathAbs(slaveProfit - (-45.67)) < 1e-9,
               "正确解析负盈利从端回包");
   CheckFollow(TryParseFollowSlaveProfit("Profit:0.00000000", slaveProfit) &&
               MathAbs(slaveProfit) < 1e-9,
               "正确解析零盈利从端回包");
   CheckFollow(!TryParseFollowSlaveProfit("", slaveProfit), "空回包解析返回 false");
   CheckFollow(!TryParseFollowSlaveProfit("handle", slaveProfit), "非盈亏回复解析返回 false");
   CheckFollow(!TryParseFollowSlaveProfit("Profit:", slaveProfit), "缺失数值的 Profit 回包返回 false");
   CheckFollow(!TryParseFollowSlaveProfit("Profit:abc", slaveProfit), "非法数字文本返回 false");
   CheckFollow(!TryParseFollowSlaveProfit("Profit:1.2.3", slaveProfit), "多小数点非法数字返回 false");
   CheckFollow(!TryParseFollowSlaveProfit("123456:0.10", slaveProfit), "缺少 Profit 键时返回 false");

   double combined = 0.0;
   CheckFollow(CalcFollowCombinedProfit(100.5, -25.25, combined) && MathAbs(combined - 75.25) < 1e-9,
               "主从盈亏合并计算正确");

   // 6. 有界 FIFO 命令队列与过期交易淘汰测试
   FollowCommandQueue queue(3);
   CheckFollow(queue.Count() == 0, "新队列初始长度为 0");
   CheckFollow(queue.Enqueue(FOLLOW_CMD_TRADE, "trade-1", 1000, false), "交易 1 入队成功");
   CheckFollow(queue.Enqueue(FOLLOW_CMD_TRADE, "trade-2", 5000, false), "交易 2 入队成功");
   CheckFollow(queue.Enqueue(FOLLOW_CMD_CLOSE_ALL, FOLLOW_CMD_TOKEN_CLOSE_ALL, 6000, true), "CloseAll 高优先级插队成功");
   CheckFollow(queue.Count() == 3, "队列达到容量上限 3");
   CheckFollow(queue.Enqueue(FOLLOW_CMD_CLOSE_ALL, FOLLOW_CMD_TOKEN_CLOSE_ALL, 6500, true), "重复 CloseAll 自动去重不报错");
   CheckFollow(!queue.Enqueue(FOLLOW_CMD_TRADE, "trade-3", 7000, false), "队列满时拒绝新交易入队");

   FollowCommandItem head;
   CheckFollow(queue.Peek(head) && head.kind == FOLLOW_CMD_CLOSE_ALL && head.payload == FOLLOW_CMD_TOKEN_CLOSE_ALL,
               "高优先级 CloseAll 位于队头");

   // 在 18000ms 时刻按 15000ms TTL 淘汰：trade-1(age=17000) 过期，trade-2(age=13000) 保留，CloseAll 不受交易 TTL 影响
   int dropped = queue.PruneExpiredTrades(18000, 15000);
   CheckFollow(dropped == 1 && queue.Count() == 2, "仅淘汰过期交易消息，保留未过期交易与 CloseAll 指令");

   queue.Pop();
   CheckFollow(queue.Peek(head) && head.kind == FOLLOW_CMD_TRADE && head.payload == "trade-2",
               "弹出队头 CloseAll 后下一个出队为未过期交易 2");

   queue.Clear();
   CheckFollow(queue.Count() == 0 && !queue.Peek(head), "清空队列后长度为 0 且 Peek 返回 false");


   // 7. 从端固定 0.01 手数归一化、注释反解与 27 字段回包解析测试
   CheckFollow(MathAbs(NormalizeClientLotStep(0.01, 0.01, 100.0, 0.01) - 0.01) < 1e-9,
               "固定手数 0.01 规范化保持 0.01");
   CheckFollow(MathAbs(NormalizeClientLotStep(0.001, 0.01, 100.0, 0.01) - 0.01) < 1e-9,
               "低于最小手数时自动钳位到 0.01");
   CheckFollow(MathAbs(NormalizeClientLotStep(0.014, 0.01, 100.0, 0.01) - 0.01) < 1e-9,
               "非步长整数倍手数按步长四舍五入至 0.01");

   long parsedMasterId = 0;
   CheckFollow(TryParseFollowMasterIdFromComment("S:31616256", parsedMasterId) && parsedMasterId == 31616256,
               "从端注释 S:<单号> 正确反解主端单号");
   CheckFollow(!TryParseFollowMasterIdFromComment("SRP_XAUm_Safe", parsedMasterId),
               "非跟单注释不误判为主端单号");
   CheckFollow(!TryParseFollowMasterIdFromComment("S:0", parsedMasterId),
               "主端单号为 0 时拒绝映射");

   ServerOrderTranModel parsedModel(wire);
   CheckFollow(parsedModel.valid &&
               parsedModel.request.symbol == "XAUUSD" &&
               parsedModel.request.order == 987654321 &&
               MathAbs(parsedModel.request.sl - 2638.45) < 1e-9 &&
               MathAbs(parsedModel.request.tp - 2668.45) < 1e-9,
               "ServerOrderTranModel 正确还原 27 字段开仓消息与浮点 SL/TP");

   ServerOrderTranModel parsedClose(closeWire);
   CheckFollow(parsedClose.valid &&
               parsedClose.request.order == 0 &&
               parsedClose.request.position == 987654321,
               "ServerOrderTranModel 正确还原平仓消息与 position 票号");

   PrintFormat("FollowServerSmoke: %d failures", g_followFailures);
   return g_followFailures == 0 ? INIT_SUCCEEDED : INIT_FAILED;
}

/// @brief 首个报价到达后自动移除测试 EA，结束烟测。
void OnTick() {
   ExpertRemove();
}

/// @brief 返回策略测试器可读取的烟测通过标记。
/// @return 全部断言通过时返回 1.0，否则返回 0.0。
double OnTester() {
   return g_followFailures == 0 ? 1.0 : 0.0;
}
