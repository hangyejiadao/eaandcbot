//+------------------------------------------------------------------+
//|                                          SingleInstanceGuard.mqh |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#ifndef SUPEREA_SINGLE_INSTANCE_GUARD_MQH
#define SUPEREA_SINGLE_INSTANCE_GUARD_MQH

/// @brief 终端临时全局变量名称，保存最新接管成功的 SuperEa 实例单调递增序号，旧实例检测到更大序号即主动停机卸载。
#define SUPEREA_ACTIVE_SEQ_NAME        "SuperEa_ActiveSeq"
/// @brief 终端临时全局变量名称，用于在多图表并发初始化时串行化旧实例关闭与端口接管。
#define SUPEREA_TAKEOVER_LOCK_NAME     "SuperEa_TakeoverLock"
/// @brief 接管锁过期时长（单位：毫秒），防止异常中断导致锁长期残留。
#define SUPEREA_TAKEOVER_LOCK_TTL_MS   15000
/// @brief 等待获取接管锁的最大超时时间（单位：毫秒）。
#define SUPEREA_TAKEOVER_LOCK_WAIT_MS  5000
/// @brief 关闭旧 SuperEa 图表后等待其从图表列表消失的最大等待时间（单位：毫秒）。
#define SUPEREA_OLD_CHART_CLOSE_WAIT_MS 2000
/// @brief 等待接管锁与旧图表卸载时的单步轮询间隔（单位：毫秒）。
#define SUPEREA_SINGLE_POLL_STEP_MS    50
/// @brief 触发关闭旧图表后额外等待其 OnDeinit 释放监听端口的缓冲时长（单位：毫秒）。
#define SUPEREA_SOCKET_RELEASE_GRACE_MS 200
/// @brief 遍历终端图表列表的最大数量上限（单位：个），防止异常图表链表导致死循环。
#define SUPEREA_MAX_CHART_SCAN         1000
/// @brief 原子递增活动实例序号的最大 CAS 重试次数（单位：次）。
#define SUPEREA_SEQ_CAS_MAX_RETRIES    64

/// @brief 归一化 EA 程序名称：去除目录路径与 .ex5 后缀并转为小写，便于跨子目录匹配同一 EA。
/// @param rawName 原始 EA 名称或相对路径（来自 MQL_PROGRAM_NAME 或 CHART_EXPERT_NAME）。
/// @return 归一化后的纯小写 EA 名称；输入为空白时返回空字符串。
string NormalizeExpertProgramName(const string rawName) {
   string name = rawName;
   StringTrimLeft(name);
   StringTrimRight(name);
   if(name == "")
      return "";

   int sep = -1;
   for(int i = StringLen(name) - 1; i >= 0; i--) {
      ushort ch = StringGetCharacter(name, i);
      if(ch == '\\' || ch == '/') {
         sep = i;
         break;
      }
   }
   if(sep >= 0)
      name = StringSubstr(name, sep + 1);

   StringToLower(name);
   int len = StringLen(name);
   if(len > 4 && StringSubstr(name, len - 4) == ".ex5")
      name = StringSubstr(name, 0, len - 4);
   return name;
}

/// @brief 判断候选图表挂载的 EA 名称是否与目标 EA 程序名匹配。
/// @param candidateName 候选图表上读取到的 EA 名称。
/// @param targetName 当前 EA 的归一化目标名称（例如 "superea"）。
/// @return 两者归一化后均非空且完全一致时返回 true，否则返回 false。
bool IsSameExpertProgram(const string candidateName, const string targetName) {
   string normalizedTarget = NormalizeExpertProgramName(targetName);
   if(normalizedTarget == "")
      return false;
   string normalizedCandidate = NormalizeExpertProgramName(candidateName);
   if(normalizedCandidate == "")
      return false;
   return (normalizedCandidate == normalizedTarget);
}

/// @brief 判断接管锁当前持有的毫秒时间戳令牌是否已过期（含终端跨重启或计时回绕情形）。
/// @param currentToken 终端全局变量中当前记录的锁令牌（单位：毫秒；0.0 表示未占用）。
/// @param nowMs 当前终端毫秒计时（GetTickCount64，单位：毫秒）。
/// @param ttlMs 接管锁允许的最大占用时长（单位：毫秒）。
/// @return 锁已被占用且已过期或发生时钟回绕时返回 true，否则返回 false。
bool IsTakeoverLockStale(const double currentToken, const ulong nowMs, const ulong ttlMs) {
   if(currentToken <= 0.0)
      return false;
   ulong holderMs = (ulong)currentToken;
   return (nowMs < holderMs) || ((nowMs - holderMs) >= ttlMs);
}

/// @brief 生成下一个非零接管锁令牌，确保与当前旧令牌不同以便 CAS 原子抢占。
/// @param currentToken 当前全局变量中的锁令牌值（单位：毫秒）。
/// @param nowMs 当前终端毫秒计时（GetTickCount64，单位：毫秒）。
/// @return 大于 0 且不同于 currentToken 的新锁令牌（单位：毫秒）。
double NextTakeoverLockToken(const double currentToken, const ulong nowMs) {
   double candidate = (double)(nowMs > 0 ? nowMs : 1);
   if(candidate == currentToken)
      candidate += 1.0;
   return candidate;
}

/// @brief 判断本地实例序号是否已被终端内更新的活动实例序号取代。
/// @param activeSeqValue 终端全局变量中读取到的最新活动实例序号（无符号整数转换值）。
/// @param localSeq 当前实例所持有的单调序号。
/// @return 仅当本地序号有效（> 0）且最新活动序号严格大于本地序号时返回 true。
bool IsInstanceSeqSuperseded(const double activeSeqValue, const ulong localSeq) {
   if(localSeq == 0 || activeSeqValue <= 0.0)
      return false;
   return ((ulong)MathFloor(activeSeqValue)) > localSeq;
}

/// @brief 扫描终端所有已打开图表，收集除当前图表外正在运行指定 EA 的图表 ID 快照。
/// @param selfChartId 当前正在初始化的图表 ID。
/// @param targetExpertName 目标 EA 名称（例如 "superea"）。
/// @param otherChartIds 输出匹配到的其他图表 ID 数组。
/// @return 收集到的其他同款 EA 图表数量（单位：个）。
int CollectOtherExpertCharts(const long selfChartId, const string targetExpertName, long &otherChartIds[]) {
   ArrayResize(otherChartIds, 0);
   string normalizedTarget = NormalizeExpertProgramName(targetExpertName);
   if(normalizedTarget == "")
      return 0;

   int count = 0;
   int scanned = 0;
   for(long chartId = ChartFirst(); chartId >= 0 && scanned < SUPEREA_MAX_CHART_SCAN; chartId = ChartNext(chartId)) {
      scanned++;
      if(chartId == selfChartId)
         continue;
      ResetLastError();
      string chartExpert = ChartGetString(chartId, CHART_EXPERT_NAME);
      if(!IsSameExpertProgram(chartExpert, normalizedTarget))
         continue;
      ArrayResize(otherChartIds, count + 1);
      otherChartIds[count] = chartId;
      count++;
   }
   return count;
}

/// @brief 通过 CAS 原子递增并认领终端级最新 SuperEa 实例序号（临时全局变量，不落盘）。
/// @param claimedSeq 输出当前实例认领到的严格递增序号（>= 1）。
/// @return 成功认领序号时返回 true；超过重试上限或实例被终端提前停止时返回 false。
bool ClaimNextSuperEaActiveSeq(ulong &claimedSeq) {
   claimedSeq = 0;
   for(int attempt = 0; attempt < SUPEREA_SEQ_CAS_MAX_RETRIES && !IsStopped(); attempt++) {
      if(!GlobalVariableCheck(SUPEREA_ACTIVE_SEQ_NAME)) {
         ResetLastError();
         if(GlobalVariableSet(SUPEREA_ACTIVE_SEQ_NAME, 0.0) == 0) {
            Sleep(SUPEREA_SINGLE_POLL_STEP_MS);
            continue;
         }
         GlobalVariableTemp(SUPEREA_ACTIVE_SEQ_NAME);
      }

      double current = GlobalVariableGet(SUPEREA_ACTIVE_SEQ_NAME);
      if(current < 0.0)
         current = 0.0;
      double nextVal = MathFloor(current) + 1.0;

      ResetLastError();
      if(GlobalVariableSetOnCondition(SUPEREA_ACTIVE_SEQ_NAME, nextVal, current)) {
         GlobalVariableTemp(SUPEREA_ACTIVE_SEQ_NAME);
         claimedSeq = (ulong)nextVal;
         return true;
      }
      Sleep(10);
   }
   return false;
}

/// @brief 检查当前实例在非回测模式下是否已被更新的 SuperEa 实例接管取代。
/// @param localSeq 当前实例在初始化阶段认领到的单调序号。
/// @return 在实时运行模式下检测到终端最新活动序号大于 localSeq 时返回 true，否则返回 false。
bool IsSuperEaInstanceSuperseded(const ulong localSeq) {
   if((bool)MQLInfoInteger(MQL_TESTER) || (bool)MQLInfoInteger(MQL_OPTIMIZATION))
      return false;
   if(localSeq == 0 || !GlobalVariableCheck(SUPEREA_ACTIVE_SEQ_NAME))
      return false;
   return IsInstanceSeqSuperseded(GlobalVariableGet(SUPEREA_ACTIVE_SEQ_NAME), localSeq);
}

/// @brief 在限定超时时间内原子获取终端临时接管锁，防止多图表同时初始化互相关闭。
/// @param acquiredToken 输出成功获取到的锁令牌，释放锁时需原样传入。
/// @param localSeq 当前实例已认领的活动序号；等待期间若发现更新序号接管则立即让位退出。
/// @return 成功获取锁时返回 true；超时、被更新实例取代或被终端停止时返回 false。
/// @note 仅允许在 OnInit 中调用，禁止在 OnTick/OnTimer 中调用。
bool AcquireSuperEaTakeoverLock(double &acquiredToken, const ulong localSeq) {
   acquiredToken = 0.0;
   ulong deadline = GetTickCount64() + SUPEREA_TAKEOVER_LOCK_WAIT_MS;

   while(!IsStopped() && !IsSuperEaInstanceSuperseded(localSeq)) {
      ulong nowMs = GetTickCount64();
      if(!GlobalVariableCheck(SUPEREA_TAKEOVER_LOCK_NAME)) {
         ResetLastError();
         if(GlobalVariableSet(SUPEREA_TAKEOVER_LOCK_NAME, 0.0) == 0) {
            int err = GetLastError();
            PrintFormat("初始化 SuperEa 接管锁全局变量失败，错误码: %d", err);
         } else {
            GlobalVariableTemp(SUPEREA_TAKEOVER_LOCK_NAME);
         }
      }

      double current = GlobalVariableGet(SUPEREA_TAKEOVER_LOCK_NAME);
      double candidate = NextTakeoverLockToken(current, nowMs);
      if(current == 0.0) {
         ResetLastError();
         if(GlobalVariableSetOnCondition(SUPEREA_TAKEOVER_LOCK_NAME, candidate, 0.0)) {
            GlobalVariableTemp(SUPEREA_TAKEOVER_LOCK_NAME);
            acquiredToken = candidate;
            return true;
         }
      } else if(IsTakeoverLockStale(current, nowMs, SUPEREA_TAKEOVER_LOCK_TTL_MS)) {
         ResetLastError();
         if(GlobalVariableSetOnCondition(SUPEREA_TAKEOVER_LOCK_NAME, candidate, current)) {
            GlobalVariableTemp(SUPEREA_TAKEOVER_LOCK_NAME);
            acquiredToken = candidate;
            return true;
         }
      }

      if(GetTickCount64() >= deadline)
         return false;
      Sleep(SUPEREA_SINGLE_POLL_STEP_MS);
   }
   return false;
}

/// @brief 仅当当前仍持有对应令牌时释放终端接管锁。
/// @param acquiredToken 获取锁时返回的令牌值；小于等于 0 时直接忽略。
void ReleaseSuperEaTakeoverLock(const double acquiredToken) {
   if(acquiredToken <= 0.0)
      return;
   GlobalVariableSetOnCondition(SUPEREA_TAKEOVER_LOCK_NAME, 0.0, acquiredToken);
}

/// @brief 在非回测环境下声明最新实例序号、获取接管锁并请求关闭所有旧 SuperEa 图表。
/// @param acquiredToken 输出成功获取的接管锁令牌，调用方需在初始化收尾后调用 ReleaseSuperEaTakeoverLock 释放。
/// @param localSeq 输出当前实例认领到的单调序号，供运行时检测是否被更新实例取代。
/// @return 当前实例仍为最新且旧图表已请求关闭时返回 true；被关闭或被更新实例取代时释放锁并返回 false。
/// @note MT5 UI 异步销毁旧图表窗口在并发启动时可能略晚于 OnInit 返回；只要当前序号未被取代且未被停止，
///       新实例继续初始化并由旧实例基于序号或 ChartClose 主动退出，避免所有实例互相拒绝而全部停机。
bool AcquireAndStopOtherSuperEaInstances(double &acquiredToken, ulong &localSeq) {
   acquiredToken = 0.0;
   localSeq = 0;
   if((bool)MQLInfoInteger(MQL_TESTER) || (bool)MQLInfoInteger(MQL_OPTIMIZATION))
      return true;

   if(!ClaimNextSuperEaActiveSeq(localSeq)) {
      if(!IsStopped()) {
         PrintFormat("认领 SuperEa 活动实例序号失败（图表 ID=%I64d），终止本次初始化", ChartID());
      }
      return false;
   }

   if(!AcquireSuperEaTakeoverLock(acquiredToken, localSeq)) {
      if(!IsStopped() && !IsSuperEaInstanceSuperseded(localSeq)) {
         PrintFormat("获取 SuperEa 单实例接管锁超时（图表 ID=%I64d，序号=%I64u），终止本次初始化以防多实例并行",
                     ChartID(), localSeq);
      }
      return false;
   }

   if(IsStopped() || IsSuperEaInstanceSuperseded(localSeq)) {
      ReleaseSuperEaTakeoverLock(acquiredToken);
      acquiredToken = 0.0;
      return false;
   }

   string targetExpertName = NormalizeExpertProgramName(MQLInfoString(MQL_PROGRAM_NAME));
   if(targetExpertName == "")
      targetExpertName = "superea";

   long selfChartId = ChartID();
   long otherCharts[];
   int otherCount = CollectOtherExpertCharts(selfChartId, targetExpertName, otherCharts);
   if(otherCount <= 0)
      return true;

   for(int i = 0; i < otherCount; i++) {
      ResetLastError();
      bool closed = ChartClose(otherCharts[i]);
      int err = closed ? 0 : GetLastError();
      PrintFormat("检测到旧 SuperEa 实例，已请求关闭旧图表：oldChartId=%I64d newChartId=%I64d newSeq=%I64u requested=%s err=%d",
                  otherCharts[i], selfChartId, localSeq, closed ? "true" : "false", err);
   }

   ulong closeDeadline = GetTickCount64() + SUPEREA_OLD_CHART_CLOSE_WAIT_MS;
   int remainingCount = otherCount;
   while(!IsStopped() && !IsSuperEaInstanceSuperseded(localSeq)) {
      long remainingCharts[];
      remainingCount = CollectOtherExpertCharts(selfChartId, targetExpertName, remainingCharts);
      if(remainingCount == 0)
         break;
      if(GetTickCount64() >= closeDeadline)
         break;
      Sleep(SUPEREA_SINGLE_POLL_STEP_MS);
   }

   if(IsStopped() || IsSuperEaInstanceSuperseded(localSeq)) {
      ReleaseSuperEaTakeoverLock(acquiredToken);
      acquiredToken = 0.0;
      return false;
   }

   ulong graceDeadline = GetTickCount64() + SUPEREA_SOCKET_RELEASE_GRACE_MS;
   while(!IsStopped() && !IsSuperEaInstanceSuperseded(localSeq) && GetTickCount64() < graceDeadline)
      Sleep(SUPEREA_SINGLE_POLL_STEP_MS);

   if(IsStopped() || IsSuperEaInstanceSuperseded(localSeq)) {
      ReleaseSuperEaTakeoverLock(acquiredToken);
      acquiredToken = 0.0;
      return false;
   }

   if(remainingCount > 0) {
      PrintFormat("已触发旧 SuperEa 图表关闭并由序号 %I64u 接管（窗口销毁异步进行中，剩余旧图表=%d，当前图表 ID=%I64d）",
                  localSeq, remainingCount, selfChartId);
   } else {
      PrintFormat("旧 SuperEa 实例已全部停止并卸载，当前图表 ID=%I64d（序号=%I64u）将作为唯一实例继续初始化",
                  selfChartId, localSeq);
   }
   return true;
}

#endif // SUPEREA_SINGLE_INSTANCE_GUARD_MQH
