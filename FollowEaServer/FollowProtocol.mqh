//+------------------------------------------------------------------+
//|                                               FollowProtocol.mqh |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#ifndef FOLLOW_EA_SERVER_PROTOCOL_MQH
#define FOLLOW_EA_SERVER_PROTOCOL_MQH

/// @brief 从端连接建立后发往服务端的握手消息文本（与 FollowEaClient 约定一致）。
#define FOLLOW_CMD_TOKEN_HANDSHAKE "connect success"
/// @brief 服务端发往从端的通信测试命令文本（与 FollowEaClient 约定一致）。
#define FOLLOW_CMD_TOKEN_TEST      "Test"
/// @brief 服务端发往从端的浮动盈亏查询命令文本（与 FollowEaClient 约定一致）。
#define FOLLOW_CMD_TOKEN_PROFIT    "SlaveClientProfit"
/// @brief 服务端发往从端的一键全平命令文本（与 FollowEaClient 约定一致）。
#define FOLLOW_CMD_TOKEN_CLOSE_ALL "CloseAll"
/// @brief 待发送命令队列的最大容量（单位：条），防止从端异常时内存无限增长。
#define FOLLOW_QUEUE_MAX_CAPACITY  256
/// @brief 队列中交易同步消息的最大有效滞留时长（单位：毫秒），超时后过期丢弃避免下出过期单。
#define FOLLOW_TRADE_QUEUE_TTL_MS  15000

/// @brief 跟单服务端发往从端的命令类型枚举。
enum ENUM_FOLLOW_COMMAND_KIND {
   FOLLOW_CMD_NONE      = 0,  // 当前无命令
   FOLLOW_CMD_TEST      = 1,  // 通信测试指令
   FOLLOW_CMD_PROFIT    = 2,  // 查询从端浮动盈亏指令
   FOLLOW_CMD_CLOSE_ALL = 3,  // 通知从端一键平仓指令
   FOLLOW_CMD_TRADE     = 4   // 主端交易事务同步消息
};

/// @brief ZeroMQ REP 套接字的非阻塞状态机状态枚举。
enum ENUM_FOLLOW_SOCKET_STATE {
   FOLLOW_SOCK_STOPPED        = 0,  // 未启动或已停止
   FOLLOW_SOCK_WAIT_HANDSHAKE = 1,  // 已绑定端口，等待从端发送握手消息（下一步必须 recv）
   FOLLOW_SOCK_READY_TO_SEND  = 2,  // 已收到从端消息，可向从端发送下一条指令（下一步必须 send）
   FOLLOW_SOCK_WAIT_REPLY     = 3   // 已发送指令，等待从端回复或重连握手（下一步必须 recv）
};

/// @brief 跟单服务端配置结构体，集中保存端口、品种过滤、面板开关与超时参数。
struct FollowServerConfig {
   /// @brief 是否启用 ZeroMQ 跟单服务端总开关。
   bool   enabled;
   /// @brief ZeroMQ REP 监听端口（有效范围 1~65535）。
   int    port;
   /// @brief 允许同步到从端的主端品种列表（留空表示全部品种；支持“主:从”或逗号分隔主品种）。
   string relations;
   /// @brief 启用跟单时是否在图表绘制跟单信息面板与控制按钮。
   bool   showPanel;
   /// @brief 向从端轮询浮动盈亏的周期，单位为毫秒（启用时必须大于 0）。
   int    profitPollMs;
   /// @brief 等待从端响应的超时时长，单位为毫秒（启用时必须大于 0）。
   int    replyTimeoutMs;

   /// @brief 重置配置结构体为安全默认值（默认关闭跟单）。
   void Reset() {
      enabled = false;
      port = 9977;
      relations = "";
      showPanel = true;
      profitPollMs = 1000;
      replyTimeoutMs = 5000;
   }
};

/// @brief 待发送给从端的单条排队命令项。
struct FollowCommandItem {
   /// @brief 命令类型枚举。
   ENUM_FOLLOW_COMMAND_KIND kind;
   /// @brief 实际发送给从端的协议正文文本。
   string                   payload;
   /// @brief 入队时刻的终端毫秒计时（GetTickCount64，单位：毫秒）。
   ulong                    enqueueTickMs;

   /// @brief 重置队列项全部字段为空状态。
   void Reset() {
      kind = FOLLOW_CMD_NONE;
      payload = "";
      enqueueTickMs = 0;
   }
};

/// @brief 主端一键全平执行结果统计结构体。
struct FollowCloseAllReport {
   /// @brief 快照生成时账户当前持仓总笔数。
   int totalPositions;
   /// @brief 本次平仓成功的持仓笔数。
   int closedPositions;
   /// @brief 本次平仓失败或因权限/报价条件跳过平仓的持仓笔数。
   int failedPositions;
   /// @brief 执行平仓时已不存在的持仓笔数。
   int missingPositions;

   /// @brief 重置全部统计计数为 0。
   void Reset() {
      totalPositions = 0;
      closedPositions = 0;
      failedPositions = 0;
      missingPositions = 0;
   }
};

/// @brief 去除字符串首尾空白字符并返回新字符串。
/// @param text 待修剪的原始文本。
/// @return 去除首尾空格、制表符和换行符后的文本。
string TrimFollowText(const string text) {
   string value = text;
   StringTrimLeft(value);
   StringTrimRight(value);
   return value;
}

/// @brief 校验跟单服务端配置参数是否合法。
/// @param cfg 待校验的跟单服务端配置结构体。
/// @param errorReason 校验失败时输出中文原因说明；成功时为空字符串。
/// @return 未启用，或已启用且端口、轮询周期与超时时长均有效时返回 true；否则返回 false。
bool ValidateFollowServerConfig(const FollowServerConfig &cfg, string &errorReason) {
   errorReason = "";
   if(!cfg.enabled)
      return true;
   if(cfg.port < 1 || cfg.port > 65535) {
      errorReason = StringFormat("跟单端口 FollowPort=%d 超出有效范围 1~65535", cfg.port);
      return false;
   }
   if(cfg.profitPollMs <= 0) {
      errorReason = StringFormat("从端盈亏轮询周期 FollowProfitPollMs=%d 必须大于 0 毫秒", cfg.profitPollMs);
      return false;
   }
   if(cfg.replyTimeoutMs <= 0) {
      errorReason = StringFormat("从端响应超时 FollowReplyTimeoutMs=%d 必须大于 0 毫秒", cfg.replyTimeoutMs);
      return false;
   }
   return true;
}

/// @brief 清理协议文本字段中的分隔符与换行符，避免破坏 27 字段竖线协议格式。
/// @param text 待发送的原始字符串字段（如交易注释或品种名称）。
/// @return 将“|”替换为“/”、将回车换行替换为空格后的安全文本。
string SanitizeFollowWireField(const string text) {
   string clean = text;
   StringReplace(clean, "|", "/");
   StringReplace(clean, "\r", " ");
   StringReplace(clean, "\n", " ");
   return clean;
}

/// @brief 将浮点数规范格式化为协议传输文本，避免隐式类型转换警告及科学计数/无效值异常。
/// @param value 待格式化的浮点数值（价格或手数）。
/// @param digits 目标小数位数（0~8）；传入负值时保留最多 8 位小数并去除末尾多余 0。
/// @return 合法数值的字符串表示；数值为 0 或非法浮点时返回 "0"。
string FormatFollowNumber(const double value, const int digits = -1) {
   if(!MathIsValidNumber(value) || value == 0.0)
      return "0";

   string formatted = "";
   if(digits >= 0 && digits <= 8) {
      formatted = DoubleToString(value, digits);
   } else {
      formatted = DoubleToString(value, 8);
      int dotPos = StringFind(formatted, ".");
      if(dotPos >= 0) {
         int endIdx = StringLen(formatted) - 1;
         while(endIdx > dotPos && StringGetCharacter(formatted, endIdx) == '0')
            endIdx--;
         if(endIdx == dotPos)
            endIdx--;
         formatted = StringSubstr(formatted, 0, endIdx + 1);
      }
   }

   if(formatted == "-0" || formatted == "-0.0" || formatted == "")
      return "0";
   return formatted;
}

/// @brief 判断交易事务的服务器返回码是否属于可同步给从端的成功/已受理状态。
/// @param retcode 交易服务器返回码（MqlTradeResult.retcode）。
/// @return 返回码为 TRADE_RETCODE_DONE、TRADE_RETCODE_DONE_PARTIAL 或 TRADE_RETCODE_PLACED 时返回 true。
bool IsFollowBroadcastRetcode(const uint retcode) {
   return (retcode == TRADE_RETCODE_DONE ||
           retcode == TRADE_RETCODE_DONE_PARTIAL ||
           retcode == TRADE_RETCODE_PLACED);
}

/// @brief 判断一条 OnTradeTransaction 回调是否应被单向广播给跟单从端。
/// @param trans 终端回调的交易事务结构。
/// @param request 关联的交易请求结构。
/// @param result 关联的交易结果结构。
/// @return 仅当为 TRADE_TRANSACTION_REQUEST、结果含有效订单号、返回码成功且品种非空时返回 true。
bool ShouldBroadcastFollowTransaction(const MqlTradeTransaction &trans,
                                      const MqlTradeRequest &request,
                                      const MqlTradeResult &result) {
   if(trans.type != TRADE_TRANSACTION_REQUEST)
      return false;
   if(result.order == 0)
      return false;
   if(!IsFollowBroadcastRetcode(result.retcode))
      return false;
   if(StringLen(TrimFollowText(request.symbol)) == 0)
      return false;
   return true;
}

/// @brief 解析逗号分隔的品种关系或白名单配置，提取去重后的允许跟单主端品种列表。
/// @param relations 原始配置文本，例如 "XAUUSD:XAUUSDm,BTCUSDm:BTCUSDm" 或 "XAUUSD,BTCUSDm"；空字符串表示不过滤。
/// @param masterSymbols 输出解析后的主端品种名称数组。
/// @return 成功提取到的唯一主端品种数量；配置为空时返回 0。
/// @note 支持同时兼容原 FollowEaServer 的“主:从”写法与纯主品种列表；缺少主品种或含空段的无效条目会被跳过。
int ParseFollowMasterSymbols(const string relations, string &masterSymbols[]) {
   ArrayResize(masterSymbols, 0);
   string trimmed = TrimFollowText(relations);
   if(trimmed == "")
      return 0;

   string entries[];
   ushort commaSep = StringGetCharacter(",", 0);
   int entryCount = StringSplit(trimmed, commaSep, entries);
   if(entryCount <= 0)
      return 0;

   ushort colonSep = StringGetCharacter(":", 0);
   int resultCount = 0;
   for(int i = 0; i < entryCount; i++) {
      string item = TrimFollowText(entries[i]);
      if(item == "")
         continue;

      string masterSymbol = item;
      if(StringFind(item, ":") >= 0) {
         string parts[];
         int partCount = StringSplit(item, colonSep, parts);
         if(partCount != 2)
            continue;
         masterSymbol = TrimFollowText(parts[0]);
         string slaveSymbol = TrimFollowText(parts[1]);
         if(masterSymbol == "" || slaveSymbol == "")
            continue;
      }

      bool exists = false;
      for(int j = 0; j < resultCount; j++) {
         if(masterSymbols[j] == masterSymbol) {
            exists = true;
            break;
         }
      }
      if(!exists) {
         ArrayResize(masterSymbols, resultCount + 1);
         masterSymbols[resultCount] = masterSymbol;
         resultCount++;
      }
   }
   return resultCount;
}

/// @brief 判断指定交易品种是否允许通过跟单服务端转发给从端。
/// @param symbol 交易请求中的主端品种名称。
/// @param masterSymbols 已解析的允许主端品种白名单数组；为空数组时放行全部品种。
/// @return 白名单为空或品种命中白名单时返回 true，否则返回 false。
bool IsFollowSymbolAllowed(const string symbol, const string &masterSymbols[]) {
   int total = ArraySize(masterSymbols);
   if(total == 0)
      return true;
   for(int i = 0; i < total; i++) {
      if(masterSymbols[i] == symbol)
         return true;
   }
   return false;
}

/// @brief 将主端 MqlTradeRequest 与 MqlTradeResult 序列化为兼容 FollowEaClient 的 27 字段竖线分隔消息。
/// @param request 主端提交的交易请求结构。
/// @param result 主端返回的交易结果结构。
/// @param symbolDigits 品种报价小数位数（0~8）；未知时传 -1 将自动去尾零格式化。
/// @return 以竖线“|”分隔并带尾部“|”的 27 字段协议文本，可直接由 FollowEaClient 的 ServerOrderTranModel 解析。
/// @note 当市价开仓（TRADE_ACTION_DEAL 且 position==0）的 request.order 为 0 时，自动使用 result.order 填充第 13 字段（arr[12]），
///       确保 FollowEaClient 能正确记录主单号映射（"S:<主单号>"）供后续平仓匹配；同时修复原实现将浮点 sl 截断为整数的问题。
string SerializeFollowTradeTransaction(const MqlTradeRequest &request,
                                       const MqlTradeResult &result,
                                       const int symbolDigits = -1) {
   ulong wireRequestOrder = request.order;
   if(wireRequestOrder == 0 &&
      request.action == TRADE_ACTION_DEAL &&
      request.position == 0 &&
      result.order != 0) {
      wireRequestOrder = result.order;
   }

   string msg = StringFormat("%u|%I64u|%I64u|%s|%s|%s|%s|%s|%u|%d|%d|%I64u|%I64u|%s|%s|%s|%s|%s|%s|%I64u|%d|%d|%d|%I64d|%s|%I64u|%I64u|",
                             result.retcode,
                             result.deal,
                             result.order,
                             FormatFollowNumber(result.volume, -1),
                             FormatFollowNumber(result.price, symbolDigits),
                             FormatFollowNumber(result.bid, symbolDigits),
                             FormatFollowNumber(result.ask, symbolDigits),
                             SanitizeFollowWireField(result.comment),
                             result.request_id,
                             result.retcode_external,
                             (int)request.action,
                             request.magic,
                             wireRequestOrder,
                             SanitizeFollowWireField(request.symbol),
                             FormatFollowNumber(request.volume, -1),
                             FormatFollowNumber(request.price, symbolDigits),
                             FormatFollowNumber(request.stoplimit, symbolDigits),
                             FormatFollowNumber(request.sl, symbolDigits),
                             FormatFollowNumber(request.tp, symbolDigits),
                             request.deviation,
                             (int)request.type,
                             (int)request.type_filling,
                             (int)request.type_time,
                             (long)request.expiration,
                             SanitizeFollowWireField(request.comment),
                             request.position,
                             request.position_by);
   return msg;
}

/// @brief 校验字符串是否为合法的十进制有限数字字面量（允许正负号与单个小数点）。
/// @param text 待校验的已修剪数字文本。
/// @return 文本非空、仅含合法数字字符且至少包含一位数字时返回 true，否则返回 false。
bool IsValidFollowDecimalText(const string text) {
   int len = StringLen(text);
   if(len <= 0)
      return false;

   int start = 0;
   ushort first = StringGetCharacter(text, 0);
   if(first == '+' || first == '-')
      start = 1;
   if(start >= len)
      return false;

   bool hasDigit = false;
   bool hasDot = false;
   for(int i = start; i < len; i++) {
      ushort ch = StringGetCharacter(text, i);
      if(ch >= '0' && ch <= '9') {
         hasDigit = true;
         continue;
      }
      if(ch == '.' && !hasDot) {
         hasDot = true;
         continue;
      }
      return false;
   }
   return hasDigit;
}

/// @brief 从 FollowEaClient 对 SlaveClientProfit 的回复文本中提取从端账户浮动盈亏。
/// @param reply 从端返回的回复文本，形如 "Profit:12.50,123456:0.10"。
/// @param slaveProfit 解析成功时输出从端浮动盈亏（单位：账户货币）；失败时置为 0.0。
/// @return 找到合法的 Profit 键且数值为有限浮点时返回 true，否则返回 false。
/// @note 纯单向模式下本函数仅提取从端盈亏用于汇总展示，不解析也不触发任何反向平主单逻辑。
bool TryParseFollowSlaveProfit(const string reply, double &slaveProfit) {
   slaveProfit = 0.0;
   string trimmed = TrimFollowText(reply);
   if(trimmed == "")
      return false;

   string pairs[];
   ushort commaSep = StringGetCharacter(",", 0);
   int pairCount = StringSplit(trimmed, commaSep, pairs);
   if(pairCount <= 0)
      return false;

   ushort colonSep = StringGetCharacter(":", 0);
   for(int i = 0; i < pairCount; i++) {
      string entry = TrimFollowText(pairs[i]);
      if(entry == "")
         continue;
      string kv[];
      if(StringSplit(entry, colonSep, kv) != 2)
         continue;
      string key = TrimFollowText(kv[0]);
      if(key != "Profit")
         continue;
      string valText = TrimFollowText(kv[1]);
      if(!IsValidFollowDecimalText(valText))
         return false;
      double parsed = StringToDouble(valText);
      if(!MathIsValidNumber(parsed))
         return false;
      slaveProfit = parsed;
      return true;
   }
   return false;
}

/// @brief 计算主端与从端的合计浮动盈亏，并排除 NaN/无穷大数值。
/// @param masterProfit 主端当前账户浮动盈亏，单位为账户货币。
/// @param slaveProfit 从端最新有效账户浮动盈亏，单位为账户货币。
/// @param combinedProfit 输出主从合并浮动盈亏，单位为账户货币；任一输入非法时置为 0.0。
/// @return 两个输入与相加结果均为有限数值时返回 true，否则返回 false。
bool CalcFollowCombinedProfit(const double masterProfit, const double slaveProfit, double &combinedProfit) {
   combinedProfit = 0.0;
   if(!MathIsValidNumber(masterProfit) || !MathIsValidNumber(slaveProfit))
      return false;
   double total = masterProfit + slaveProfit;
   if(!MathIsValidNumber(total))
      return false;
   combinedProfit = total;
   return true;
}

/// @brief 有界 FIFO 跟单指令队列，负责缓冲在途回复期间的新增交易与控制指令并淘汰过期交易。
class FollowCommandQueue {
private:
   /// @brief 队列元素存储数组，索引 0 始终为队头待发送项。
   FollowCommandItem m_items[];
   /// @brief 队列允许容纳的最大元素数量（单位：条）。
   int               m_capacity;

public:
   /// @brief 构造有界命令队列。
   /// @param capacity 最大队列容量（单位：条），传入非正值时回退为 FOLLOW_QUEUE_MAX_CAPACITY。
   FollowCommandQueue(const int capacity = FOLLOW_QUEUE_MAX_CAPACITY);

   /// @brief 清空队列中的所有待发送命令。
   void              Clear();

   /// @brief 获取当前队列中的待发送命令条数。
   /// @return 队列长度（单位：条）。
   int               Count() const;

   /// @brief 将一条命令加入待发送队列，高优先级控制命令可插队至队头并自动去重。
   /// @param kind 命令类型枚举。
   /// @param payload 待发送的协议文本正文。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @param highPriority 是否插队至队头（如 CloseAll 紧急全平指令）。
   /// @return 入队成功（或同类控制指令已存在无需重复入队）时返回 true；队列已满时返回 false。
   bool              Enqueue(const ENUM_FOLLOW_COMMAND_KIND kind,
                             const string payload,
                             const ulong nowMs,
                             const bool highPriority = false);

   /// @brief 读取队头待发送命令但不将其移出队列。
   /// @param itemOut 输出队头命令项副本。
   /// @return 队列非空时返回 true，否则返回 false。
   bool              Peek(FollowCommandItem &itemOut) const;

   /// @brief 弹出队头命令项；队列为空时安全忽略。
   void              Pop();

   /// @brief 清理队列中超过最大有效滞留时长的过期交易同步消息，防止恢复连接后下出过期单。
   /// @param nowMs 当前终端毫秒计时（单位：毫秒）。
   /// @param ttlMs 交易同步消息最大允许滞留时长（单位：毫秒）。
   /// @return 本次因过期被移除的交易同步消息条数。
   int               PruneExpiredTrades(const ulong nowMs, const ulong ttlMs);
};

/// @brief 构造有界命令队列并初始化容量。
FollowCommandQueue::FollowCommandQueue(const int capacity) {
   m_capacity = (capacity > 0) ? capacity : FOLLOW_QUEUE_MAX_CAPACITY;
   ArrayResize(m_items, 0);
}

/// @brief 清空队列中的所有待发送命令。
void FollowCommandQueue::Clear() {
   ArrayResize(m_items, 0);
}

/// @brief 获取当前队列中的待发送命令条数。
int FollowCommandQueue::Count() const {
   return ArraySize(m_items);
}

/// @brief 将命令压入有界 FIFO 队列，实现见类声明处说明。
bool FollowCommandQueue::Enqueue(const ENUM_FOLLOW_COMMAND_KIND kind,
                                 const string payload,
                                 const ulong nowMs,
                                 const bool highPriority) {
   if(kind == FOLLOW_CMD_NONE || payload == "")
      return false;

   int size = ArraySize(m_items);
   if(kind == FOLLOW_CMD_TEST || kind == FOLLOW_CMD_CLOSE_ALL) {
      for(int i = 0; i < size; i++) {
         if(m_items[i].kind == kind)
            return true;
      }
   }

   if(size >= m_capacity)
      return false;

   ArrayResize(m_items, size + 1);
   if(highPriority && size > 0) {
      for(int i = size; i > 0; i--)
         m_items[i] = m_items[i - 1];
      m_items[0].kind = kind;
      m_items[0].payload = payload;
      m_items[0].enqueueTickMs = nowMs;
      return true;
   }

   m_items[size].kind = kind;
   m_items[size].payload = payload;
   m_items[size].enqueueTickMs = nowMs;
   return true;
}

/// @brief 读取队头待发送命令但不弹出。
bool FollowCommandQueue::Peek(FollowCommandItem &itemOut) const {
   if(ArraySize(m_items) <= 0) {
      itemOut.Reset();
      return false;
   }
   itemOut = m_items[0];
   return true;
}

/// @brief 移除队头命令并前移剩余元素。
void FollowCommandQueue::Pop() {
   int size = ArraySize(m_items);
   if(size <= 0)
      return;
   for(int i = 1; i < size; i++)
      m_items[i - 1] = m_items[i];
   ArrayResize(m_items, size - 1);
}

/// @brief 淘汰队列中超时的交易同步指令，实现见类声明处说明。
int FollowCommandQueue::PruneExpiredTrades(const ulong nowMs, const ulong ttlMs) {
   if(ttlMs == 0)
      return 0;
   int size = ArraySize(m_items);
   if(size <= 0)
      return 0;

   int writeIdx = 0;
   int dropped = 0;
   for(int i = 0; i < size; i++) {
      bool expired = (m_items[i].kind == FOLLOW_CMD_TRADE &&
                      nowMs >= m_items[i].enqueueTickMs &&
                      (nowMs - m_items[i].enqueueTickMs) > ttlMs);
      if(expired) {
         dropped++;
         continue;
      }
      if(writeIdx != i)
         m_items[writeIdx] = m_items[i];
      writeIdx++;
   }
   if(writeIdx != size)
      ArrayResize(m_items, writeIdx);
   return dropped;
}

#endif // FOLLOW_EA_SERVER_PROTOCOL_MQH
