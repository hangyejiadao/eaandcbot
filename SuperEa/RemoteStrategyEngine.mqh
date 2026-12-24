//+------------------------------------------------------------------+
//|                                         RemoteStrategyEngine.mqh |
//|                                  Copyright 2026, MetaQuotes Ltd. |
//|                                             https://www.mql5.com |
//+------------------------------------------------------------------+
#ifndef SUPEREA_REMOTE_STRATEGY_ENGINE_MQH
#define SUPEREA_REMOTE_STRATEGY_ENGINE_MQH

#include "./BtnEnum.mqh"
#include "../Include/JAson.mqh"
#include "../Include/InputModel.mqh"
#include "../Include/Notify.mqh"
#include "../Include/Jiaoyi.mqh"
#include "../Include/Util.mqh"

#define REMOTE_STRATEGY_DIR              "SuperEaRemoteStrategies"
#define REMOTE_STRATEGY_RETRY_COOLDOWN_S 30

/// @brief 单条远程策略条件的评估三态结果：区分不满足、满足与数据尚未就绪。
enum ENUM_REMOTE_COND_STATE {
   REMOTE_COND_FALSE     = 0,  // 数据已就绪且条件不满足
   REMOTE_COND_TRUE      = 1,  // 数据已就绪且条件满足
   REMOTE_COND_NOT_READY = 2   // 历史或指标数据尚未就绪，跳过本轮不改变触发锁存状态
};

/// @brief 远程策略仓位设置（固定手数或账户余额百分比）。
struct RemotePositionSet {
   bool   isFixed;
   bool   isPercentage;
   double fixedValue;
   int    percentageValue;

   void Reset() {
      isFixed = true;
      isPercentage = false;
      fixedValue = 0.1;
      percentageValue = 10;
   }
};

/// @brief 远程策略逆势加仓设置。
struct RemoteAgainstTrend {
   bool isActive;
   int  startPoint;
   int  interval;
   int  maxCount;

   void Reset() {
      isActive = false;
      startPoint = 800;
      interval = 600;
      maxCount = 1;
   }
};

/// @brief MACD 金叉/死叉或零轴条件及其缓存句柄。
struct RemoteMacdCond {
   bool               isActive;
   int                fastPeriod;
   int                slowPeriod;
   int                signalPeriod;
   ENUM_APPLIED_PRICE appliedPrice;
   ENUM_TIMEFRAMES    timeframe;
   int                handle;

   void Reset() {
      isActive = false;
      fastPeriod = 12;
      slowPeriod = 26;
      signalPeriod = 9;
      appliedPrice = PRICE_CLOSE;
      timeframe = PERIOD_H1;
      handle = INVALID_HANDLE;
   }
};

/// @brief RSI 突破条件及其缓存句柄。
struct RemoteRsiCond {
   bool               isActive;
   int                period;
   int                breakBuyValue;
   int                breakSellValue;
   ENUM_APPLIED_PRICE appliedPrice;
   ENUM_TIMEFRAMES    timeframe;
   int                handle;

   void Reset() {
      isActive = false;
      period = 14;
      breakBuyValue = 0;
      breakSellValue = 0;
      appliedPrice = PRICE_CLOSE;
      timeframe = PERIOD_H1;
      handle = INVALID_HANDLE;
   }
};

/// @brief 均线交叉条件及其缓存句柄。
struct RemoteMaCrossCond {
   bool               isActive;
   int                shortPeriod;
   int                longPeriod;
   int                maShift;
   ENUM_MA_METHOD     maMethod;
   ENUM_APPLIED_PRICE appliedPrice;
   ENUM_TIMEFRAMES    timeframe;
   int                shortHandle;
   int                longHandle;

   void Reset() {
      isActive = false;
      shortPeriod = 5;
      longPeriod = 20;
      maShift = 0;
      maMethod = MODE_SMA;
      appliedPrice = PRICE_CLOSE;
      timeframe = PERIOD_H1;
      shortHandle = INVALID_HANDLE;
      longHandle = INVALID_HANDLE;
   }
};

/// @brief 三均线多空排列条件及其缓存句柄。
struct RemoteMaArrangeCond {
   bool               isActive;
   int                shortPeriod;
   int                middlePeriod;
   int                longPeriod;
   int                maShift;
   ENUM_MA_METHOD     maMethod;
   ENUM_APPLIED_PRICE appliedPrice;
   ENUM_TIMEFRAMES    timeframe;
   int                shortHandle;
   int                middleHandle;
   int                longHandle;

   void Reset() {
      isActive = false;
      shortPeriod = 5;
      middlePeriod = 10;
      longPeriod = 20;
      maShift = 0;
      maMethod = MODE_SMA;
      appliedPrice = PRICE_CLOSE;
      timeframe = PERIOD_H1;
      shortHandle = INVALID_HANDLE;
      middleHandle = INVALID_HANDLE;
      longHandle = INVALID_HANDLE;
   }
};

/// @brief 清理本地保存的指标句柄引用并重置为 INVALID_HANDLE。
/// @note MQL5 同一 EA 程序内相同参数的指标句柄共享且引用计数仅为 1，
///       不能在策略热更新或析构时调用 IndicatorRelease，否则会连带销毁新配置、
///       其他策略及 ApiHelper 正在使用的同参句柄；EA 卸载时终端会自动回收全部句柄。
void ReleaseRemoteIndicatorHandle(int &handle) {
   handle = INVALID_HANDLE;
}

/// @brief 单条远程策略条目（独立于 WinForm 面板与旧 Strategy.mqh）。
class CRemoteStrategyEntry {
public:
   long                id;
   string              name;
   bool                isActive;
   int                 orderType;         // 1=Buy, 2=Sell
   bool                closeReverseOrder;
   int                 tradeFrequency;    // 0=Once, 1=Circulation
   RemotePositionSet   positionSet;
   RemoteAgainstTrend  againstTrend;
   RemoteMacdCond      macdCross[];
   RemoteMacdCond      macdZero[];
   RemoteRsiCond       rsiBreak[];
   RemoteMaCrossCond   maCross[];
   RemoteMaArrangeCond maArrange[];

   bool                previousSuccess;
   datetime            lastFailedAttemptTime;
   datetime            lastAddFailedTime;
   int                 lastMatchedCount;
   int                 lastTotalActiveCount;
   string              lastStatusSummary;

   CRemoteStrategyEntry() {
      id = 0;
      name = "";
      isActive = false;
      orderType = Buy;
      closeReverseOrder = false;
      tradeFrequency = Once;
      positionSet.Reset();
      againstTrend.Reset();
      previousSuccess = false;
      lastFailedAttemptTime = 0;
      lastAddFailedTime = 0;
      lastMatchedCount = -1;
      lastTotalActiveCount = 0;
      lastStatusSummary = "";
   }

   ~CRemoteStrategyEntry() {
      ReleaseHandles();
   }

   /// @brief 释放本策略条目持有的全部指标句柄。
   void ReleaseHandles() {
      int n = ArraySize(macdCross);
      for(int i = 0; i < n; i++)
         ReleaseRemoteIndicatorHandle(macdCross[i].handle);
      n = ArraySize(macdZero);
      for(int i = 0; i < n; i++)
         ReleaseRemoteIndicatorHandle(macdZero[i].handle);
      n = ArraySize(rsiBreak);
      for(int i = 0; i < n; i++)
         ReleaseRemoteIndicatorHandle(rsiBreak[i].handle);
      n = ArraySize(maCross);
      for(int i = 0; i < n; i++) {
         ReleaseRemoteIndicatorHandle(maCross[i].shortHandle);
         ReleaseRemoteIndicatorHandle(maCross[i].longHandle);
      }
      n = ArraySize(maArrange);
      for(int i = 0; i < n; i++) {
         ReleaseRemoteIndicatorHandle(maArrange[i].shortHandle);
         ReleaseRemoteIndicatorHandle(maArrange[i].middleHandle);
         ReleaseRemoteIndicatorHandle(maArrange[i].longHandle);
      }
   }
};

/// @brief 单个品种的完整远程策略配置包。
class CRemoteSymbolConfig {
public:
   string                configKey;        // 大写配置键（如 XAUUSD）
   string                requestedSymbol;  // 网站下发的品种名
   string                tradeSymbol;      // 终端实际可交易品种名（兼容经纪商后缀）
   string                rawConfigJson;    // 原始 StrategySummary JSON 文本
   int                   stopLossPoint;
   int                   profitPoint;
   RemotePositionSet     positionSet;
   RemoteAgainstTrend    againstTrend;
   CRemoteStrategyEntry* strategies[];
   long                  disabledOnceIds[];

   CRemoteSymbolConfig() {
      configKey = "";
      requestedSymbol = "";
      tradeSymbol = "";
      rawConfigJson = "";
      stopLossPoint = 1200;
      profitPoint = 3500;
      positionSet.Reset();
      againstTrend.Reset();
   }

   ~CRemoteSymbolConfig() {
      ClearStrategies();
   }

   /// @brief 释放全部策略条目对象与指标句柄。
   void ClearStrategies() {
      int n = ArraySize(strategies);
      for(int i = 0; i < n; i++) {
         if(CheckPointer(strategies[i]) == POINTER_DYNAMIC)
            delete strategies[i];
         strategies[i] = NULL;
      }
      ArrayResize(strategies, 0);
   }

   /// @brief 检查某策略 Id 是否已被一次性触发并标记停用。
   bool IsDisabledOnce(const long strategyId) const {
      int n = ArraySize(disabledOnceIds);
      for(int i = 0; i < n; i++) {
         if(disabledOnceIds[i] == strategyId)
            return true;
      }
      return false;
   }

   /// @brief 记录某一次性策略 Id 为已触发停用。
   void MarkDisabledOnce(const long strategyId) {
      if(IsDisabledOnce(strategyId))
         return;
      int n = ArraySize(disabledOnceIds);
      ArrayResize(disabledOnceIds, n + 1);
      disabledOnceIds[n] = strategyId;
   }

   /// @brief 统计当前配置中处于启用状态的策略数量。
   int ActiveStrategyCount() const {
      int count = 0;
      int n = ArraySize(strategies);
      for(int i = 0; i < n; i++) {
         if(CheckPointer(strategies[i]) != POINTER_INVALID && strategies[i].isActive)
            count++;
      }
      return count;
   }
};

/// @brief 独立于 WinForm 面板的远程网页策略执行引擎。
/// @note 通过 /api/SetStrategyConfig 接收网站推送的 StrategySummary JSON，
///       按品种持久化到 MQL5\Files\SuperEaRemoteStrategies\，在 OnInit 自动加载，
///       在 OnTick/OnTimer 中独立执行条件判定、市价开仓、反向平仓与逆势加仓。
class RemoteStrategyEngine {
private:
   InputModel           mInputModel;
   Notify               mNotify;
   jiaoyi               mJiaoyi;
   Util                 mUtil;
   CRemoteSymbolConfig* mConfigs[];
   string               mPendingEventKeys[];
   string               mPendingEvents[];

   void                 EnqueuePendingEvent(const string configKey, const string eventJson);
   void                 ClearPendingEventsForKey(const string configKey);

   string               ToUpperTrim(string text) const;
   string               TimeframeLabel(ENUM_TIMEFRAMES tf) const;
   string               UrlDecode(const string text) const;
   string               SanitizeFileKey(const string key) const;
   string               JsonEscape(const string text) const;
   string               ConfigFilePath(const string configKey) const;
   string               ResolveTradeSymbol(const string requested) const;
   bool                 HasOpenPositionForStrategy(const string tradeSymbol, const long strategyId) const;
   int                  FindConfigIndex(const string configKey) const;
   bool                 WriteUtf8File(const string relPath, const string content) const;
   bool                 ReadUtf8File(const string relPath, string &content) const;
   bool                 SaveConfigToDisk(const CRemoteSymbolConfig *cfg) const;
   void                 DeleteConfigFile(const string configKey) const;

   void                 ParsePositionSet(CJAVal *node, RemotePositionSet &out) const;
   void                 ParseAgainstTrend(CJAVal *node, RemoteAgainstTrend &out) const;
   bool                 ParseConfigJson(const string requestedSymbol,
                                        const string rawJson,
                                        const long &disabledIds[],
                                        CRemoteSymbolConfig *&outCfg,
                                        string &errorOut) const;

   void                 EnsureConfigHandles(CRemoteSymbolConfig *cfg) const;
   void                 EnsureStrategyHandles(const string symbol, CRemoteStrategyEntry *entry) const;
   bool                 IsSeriesReady(const string symbol, ENUM_TIMEFRAMES tf, int requiredBars) const;
   bool                 TryCopyBufferValue(int &handle, int bufferIndex, int shift,
                                           const string symbol, ENUM_TIMEFRAMES tf,
                                           int requiredBars, double &valueOut) const;

   ENUM_REMOTE_COND_STATE EvaluateStrategy(const string symbol,
                                           CRemoteStrategyEntry *entry,
                                           bool &hasActiveCondition,
                                           int &matchedCountOut,
                                           int &totalCountOut,
                                           string &reasonOut,
                                           string &detailOut) const;
   double               CalculateNormalizedLots(const CRemoteSymbolConfig *cfg,
                                                const CRemoteStrategyEntry *entry);
   string               BuildStrategyTagPrefix(const long strategyId) const;
   string               BuildOrderComment(const long strategyId, const string suffix) const;
   void                 ExecuteStrategyOrder(CRemoteSymbolConfig *cfg,
                                             CRemoteStrategyEntry *entry,
                                             const string reason);
   void                 ManageAgainstTrend(CRemoteSymbolConfig *cfg,
                                           CRemoteStrategyEntry *entry);

public:
   RemoteStrategyEngine();
   ~RemoteStrategyEngine();

   /// @brief 注入 EA 输入模型（Magic、点数换算率等）。
   void   SetInputModel(InputModel &obj);

   /// @brief 注入外部通知组件。
   void   SetNotify(Notify &obj);

   /// @brief 启动时从磁盘加载全部已持久化的远程策略配置。
   void   LoadFromDisk();

   /// @brief 释放全部已加载品种配置与指标句柄（EA 卸载或被接管时调用）。
   void   ReleaseAll();

   /// @brief 处理网站经 WebSocket 发来的 /api/SetStrategyConfig?Symbol=...\n{JSON} 请求。
   string HandleSetStrategyConfig(const string txt);

   /// @brief 处理 /api/GetStrategyConfig 查询请求，返回当前远程策略引擎已加载摘要 JSON。
   string HandleGetStrategyConfig(const string txt);

   /// @brief 评估全部已加载品种的启用策略并在满足条件时执行交易。
   void   Execute();

   /// @brief 查看队首待推送到网站的策略事件 JSON（不弹出）。
   bool   PeekPendingEvent(string &eventJsonOut) const;

   /// @brief 弹出队首已成功发送到网站的策略事件。
   void   ConsumePendingEvent();
};

//+------------------------------------------------------------------+
RemoteStrategyEngine::RemoteStrategyEngine() {
}

//+------------------------------------------------------------------+
RemoteStrategyEngine::~RemoteStrategyEngine() {
   ReleaseAll();
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::SetInputModel(InputModel &obj) {
   mInputModel = obj;
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::SetNotify(Notify &obj) {
   mNotify = obj;
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::ReleaseAll() {
   int n = ArraySize(mConfigs);
   for(int i = 0; i < n; i++) {
      if(CheckPointer(mConfigs[i]) == POINTER_DYNAMIC)
         delete mConfigs[i];
      mConfigs[i] = NULL;
   }
   ArrayResize(mConfigs, 0);
   ArrayResize(mPendingEventKeys, 0);
   ArrayResize(mPendingEvents, 0);
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::EnqueuePendingEvent(const string configKey, const string eventJson) {
   if(eventJson == "")
      return;
   int n = ArraySize(mPendingEvents);
   if(n >= 64) {
      for(int i = 0; i < n - 1; i++) {
         mPendingEventKeys[i] = mPendingEventKeys[i + 1];
         mPendingEvents[i] = mPendingEvents[i + 1];
      }
      mPendingEventKeys[n - 1] = configKey;
      mPendingEvents[n - 1] = eventJson;
      return;
   }
   ArrayResize(mPendingEventKeys, n + 1);
   ArrayResize(mPendingEvents, n + 1);
   mPendingEventKeys[n] = configKey;
   mPendingEvents[n] = eventJson;
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::ClearPendingEventsForKey(const string configKey) {
   int n = ArraySize(mPendingEvents);
   int writeIdx = 0;
   for(int i = 0; i < n; i++) {
      if(mPendingEventKeys[i] == configKey)
         continue;
      if(writeIdx != i) {
         mPendingEventKeys[writeIdx] = mPendingEventKeys[i];
         mPendingEvents[writeIdx] = mPendingEvents[i];
      }
      writeIdx++;
   }
   if(writeIdx != n) {
      ArrayResize(mPendingEventKeys, writeIdx);
      ArrayResize(mPendingEvents, writeIdx);
   }
}

//+------------------------------------------------------------------+
bool RemoteStrategyEngine::PeekPendingEvent(string &eventJsonOut) const {
   if(ArraySize(mPendingEvents) <= 0) {
      eventJsonOut = "";
      return false;
   }
   eventJsonOut = mPendingEvents[0];
   return true;
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::ConsumePendingEvent() {
   int n = ArraySize(mPendingEvents);
   if(n <= 0)
      return;
   for(int i = 0; i < n - 1; i++) {
      mPendingEventKeys[i] = mPendingEventKeys[i + 1];
      mPendingEvents[i] = mPendingEvents[i + 1];
   }
   ArrayResize(mPendingEventKeys, n - 1);
   ArrayResize(mPendingEvents, n - 1);
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::ToUpperTrim(string text) const {
   StringTrimLeft(text);
   StringTrimRight(text);
   StringToUpper(text);
   return text;
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::TimeframeLabel(ENUM_TIMEFRAMES tf) const {
   string s = EnumToString(tf);
   StringReplace(s, "PERIOD_", "");
   return s;
}

//+------------------------------------------------------------------+
bool RemoteStrategyEngine::HasOpenPositionForStrategy(const string tradeSymbol, const long strategyId) const {
   string tagPrefix = BuildStrategyTagPrefix(strategyId);
   int total = PositionsTotal();
   for(int i = 0; i < total; i++) {
      if(PositionGetTicket(i) == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != tradeSymbol)
         continue;
      if((int)PositionGetInteger(POSITION_MAGIC) != mInputModel.Magic)
         continue;
      if(StringFind(PositionGetString(POSITION_COMMENT), tagPrefix) == 0)
         return true;
   }
   return false;
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::UrlDecode(const string text) const {
   int len = StringLen(text);
   string out = "";
   for(int i = 0; i < len; i++) {
      ushort ch = StringGetCharacter(text, i);
      if(ch == '+') {
         out += " ";
      } else if(ch == '%' && i + 2 < len) {
         string hex = StringSubstr(text, i + 1, 2);
         int val = 0;
         bool valid = true;
         for(int k = 0; k < 2; k++) {
            ushort hc = StringGetCharacter(hex, k);
            int d = -1;
            if(hc >= '0' && hc <= '9') d = hc - '0';
            else if(hc >= 'A' && hc <= 'F') d = hc - 'A' + 10;
            else if(hc >= 'a' && hc <= 'f') d = hc - 'a' + 10;
            if(d < 0) {
               valid = false;
               break;
            }
            val = val * 16 + d;
         }
         if(valid) {
            out += ShortToString((ushort)val);
            i += 2;
         } else {
            out += ShortToString(ch);
         }
      } else {
         out += ShortToString(ch);
      }
   }
   return out;
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::SanitizeFileKey(const string key) const {
   string safe = key;
   StringReplace(safe, "\\", "_");
   StringReplace(safe, "/", "_");
   StringReplace(safe, ":", "_");
   StringReplace(safe, "*", "_");
   StringReplace(safe, "?", "_");
   StringReplace(safe, "\"", "_");
   StringReplace(safe, "<", "_");
   StringReplace(safe, ">", "_");
   StringReplace(safe, "|", "_");
   if(safe == "")
      safe = "DEFAULT";
   return safe;
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::JsonEscape(const string text) const {
   string out = text;
   StringReplace(out, "\\", "\\\\");
   StringReplace(out, "\"", "\\\"");
   StringReplace(out, "\r", "\\r");
   StringReplace(out, "\n", "\\n");
   StringReplace(out, "\t", "\\t");
   return out;
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::ConfigFilePath(const string configKey) const {
   return StringFormat("%s\\%s.json", REMOTE_STRATEGY_DIR, SanitizeFileKey(configKey));
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::ResolveTradeSymbol(const string requested) const {
   string sym = requested;
   StringTrimLeft(sym);
   StringTrimRight(sym);
   if(sym == "")
      sym = Symbol();

   if(SymbolSelect(sym, true))
      return sym;

   string upperReq = ToUpperTrim(sym);
   string chartSym = Symbol();
   string upperChart = ToUpperTrim(chartSym);
   if(StringFind(upperChart, upperReq) == 0 && SymbolSelect(chartSym, true))
      return chartSym;

   int total = SymbolsTotal(false);
   for(int i = 0; i < total; i++) {
      string candidate = SymbolName(i, false);
      string upperCand = ToUpperTrim(candidate);
      if(upperCand == upperReq && SymbolSelect(candidate, true))
         return candidate;
   }
   for(int i = 0; i < total; i++) {
      string candidate = SymbolName(i, false);
      string upperCand = ToUpperTrim(candidate);
      if(StringFind(upperCand, upperReq) == 0 && StringLen(upperCand) > StringLen(upperReq)) {
         ushort nextCh = StringGetCharacter(upperCand, StringLen(upperReq));
         if(nextCh == '.' || nextCh == '_' || nextCh == '-' || nextCh == '+' || nextCh == '#' ||
            nextCh == 'M' || nextCh == 'C' || nextCh == 'P') {
            if(SymbolSelect(candidate, true))
               return candidate;
         }
      }
   }
   return sym;
}

//+------------------------------------------------------------------+
int RemoteStrategyEngine::FindConfigIndex(const string configKey) const {
   int n = ArraySize(mConfigs);
   for(int i = 0; i < n; i++) {
      if(CheckPointer(mConfigs[i]) != POINTER_INVALID && mConfigs[i].configKey == configKey)
         return i;
   }
   return -1;
}

//+------------------------------------------------------------------+
bool RemoteStrategyEngine::WriteUtf8File(const string relPath, const string content) const {
   FolderCreate(REMOTE_STRATEGY_DIR);
   ResetLastError();
   int fh = FileOpen(relPath, FILE_WRITE | FILE_BIN);
   if(fh == INVALID_HANDLE) {
      PrintFormat("RemoteStrategy 写入配置文件失败: path=%s err=%d", relPath, GetLastError());
      return false;
   }
   uchar bytes[];
   int count = StringToCharArray(content, bytes, 0, WHOLE_ARRAY, CP_UTF8);
   if(count > 0 && bytes[count - 1] == 0)
      count--;
   bool ok = true;
   if(count > 0)
      ok = (FileWriteArray(fh, bytes, 0, count) == (uint)count);
   FileClose(fh);
   if(!ok)
      PrintFormat("RemoteStrategy 写入配置文件字节不完整: path=%s err=%d", relPath, GetLastError());
   return ok;
}

//+------------------------------------------------------------------+
bool RemoteStrategyEngine::ReadUtf8File(const string relPath, string &content) const {
   content = "";
   ResetLastError();
   int fh = FileOpen(relPath, FILE_READ | FILE_BIN);
   if(fh == INVALID_HANDLE)
      return false;
   ulong size = FileSize(fh);
   if(size == 0) {
      FileClose(fh);
      return true;
   }
   uchar bytes[];
   ArrayResize(bytes, (int)size);
   uint read = FileReadArray(fh, bytes, 0, (int)size);
   FileClose(fh);
   if(read == 0)
      return false;
   content = CharArrayToString(bytes, 0, (int)read, CP_UTF8);
   return true;
}

//+------------------------------------------------------------------+
bool RemoteStrategyEngine::SaveConfigToDisk(const CRemoteSymbolConfig *cfg) const {
   if(CheckPointer(cfg) == POINTER_INVALID)
      return false;
   string disabledJson = "[";
   int dn = ArraySize(cfg.disabledOnceIds);
   for(int i = 0; i < dn; i++) {
      if(i > 0)
         disabledJson += ",";
      disabledJson += IntegerToString(cfg.disabledOnceIds[i]);
   }
   disabledJson += "]";

   string envelope = "{\"Symbol\":\"" + JsonEscape(cfg.requestedSymbol)
                   + "\",\"DisabledOnceIds\":" + disabledJson
                   + ",\"Config\":" + cfg.rawConfigJson + "}";
   return WriteUtf8File(ConfigFilePath(cfg.configKey), envelope);
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::DeleteConfigFile(const string configKey) const {
   string relPath = ConfigFilePath(configKey);
   if(FileIsExist(relPath))
      FileDelete(relPath);
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::ParsePositionSet(CJAVal *node, RemotePositionSet &out) const {
   out.Reset();
   if(CheckPointer(node) == POINTER_INVALID || node.m_type != jtOBJ)
      return;
   CJAVal *v = NULL;
   v = node.HasKey("IsFixedPosition");
   if(CheckPointer(v) != POINTER_INVALID)
      out.isFixed = v.m_bv;
   v = node.HasKey("IsPercentage");
   if(CheckPointer(v) != POINTER_INVALID)
      out.isPercentage = v.m_bv;
   v = node.HasKey("FixedPositionValue");
   if(CheckPointer(v) != POINTER_INVALID)
      out.fixedValue = v.m_dv;
   v = node.HasKey("PercentageValue");
   if(CheckPointer(v) != POINTER_INVALID)
      out.percentageValue = (int)v.m_iv;
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::ParseAgainstTrend(CJAVal *node, RemoteAgainstTrend &out) const {
   out.Reset();
   if(CheckPointer(node) == POINTER_INVALID || node.m_type != jtOBJ)
      return;
   CJAVal *v = NULL;
   v = node.HasKey("IsActive");
   if(CheckPointer(v) != POINTER_INVALID)
      out.isActive = v.m_bv;
   v = node.HasKey("StartPoint");
   if(CheckPointer(v) != POINTER_INVALID)
      out.startPoint = (int)v.m_iv;
   v = node.HasKey("AddPositionInterval");
   if(CheckPointer(v) != POINTER_INVALID)
      out.interval = (int)v.m_iv;
   v = node.HasKey("MaxAddPositionCount");
   if(CheckPointer(v) != POINTER_INVALID)
      out.maxCount = (int)v.m_iv;
}

//+------------------------------------------------------------------+
bool RemoteStrategyEngine::ParseConfigJson(const string requestedSymbol,
                                           const string rawJson,
                                           const long &disabledIds[],
                                           CRemoteSymbolConfig *&outCfg,
                                           string &errorOut) const {
   outCfg = NULL;
   errorOut = "";

   CJAVal root(NULL, jtUNDEF);
   if(!root.Deserialize(rawJson, CP_UTF8) || root.m_type != jtOBJ) {
      errorOut = "InvalidJson";
      return false;
   }

   CRemoteSymbolConfig *cfg = new CRemoteSymbolConfig();
   cfg.requestedSymbol = requestedSymbol;
   cfg.configKey = ToUpperTrim(requestedSymbol);
   cfg.tradeSymbol = ResolveTradeSymbol(requestedSymbol);
   cfg.rawConfigJson = rawJson;

   int dn = ArraySize(disabledIds);
   for(int i = 0; i < dn; i++)
      cfg.MarkDisabledOnce(disabledIds[i]);

   CJAVal *v = NULL;
   v = root.HasKey("StopLossPoint");
   if(CheckPointer(v) != POINTER_INVALID)
      cfg.stopLossPoint = (int)v.m_iv;
   v = root.HasKey("ProfitPoint");
   if(CheckPointer(v) != POINTER_INVALID)
      cfg.profitPoint = (int)v.m_iv;

   ParsePositionSet(root.HasKey("PositionSet"), cfg.positionSet);
   ParseAgainstTrend(root.HasKey("AddPositionAgainstTrend"), cfg.againstTrend);

   CJAVal *strategiesNode = root.HasKey("Strategies", jtARRAY);
   if(CheckPointer(strategiesNode) != POINTER_INVALID) {
      int sc = strategiesNode.Size();
      ArrayResize(cfg.strategies, sc);
      for(int i = 0; i < sc; i++) {
         CJAVal *item = (*strategiesNode)[i];
         CRemoteStrategyEntry *entry = new CRemoteStrategyEntry();
         if(CheckPointer(item) != POINTER_INVALID && item.m_type == jtOBJ) {
            v = item.HasKey("Id");
            if(CheckPointer(v) != POINTER_INVALID)
               entry.id = (v.m_type == jtSTR) ? StringToInteger(v.m_sv) : v.m_iv;
            if(entry.id <= 0)
               entry.id = i + 1;

            v = item.HasKey("StrategyName");
            if(CheckPointer(v) != POINTER_INVALID)
               entry.name = v.m_sv;

            v = item.HasKey("IsActive");
            if(CheckPointer(v) != POINTER_INVALID)
               entry.isActive = v.m_bv;
            if(cfg.IsDisabledOnce(entry.id))
               entry.isActive = false;

            v = item.HasKey("OrderType");
            if(CheckPointer(v) != POINTER_INVALID)
               entry.orderType = (int)v.m_iv;

            v = item.HasKey("CloseReverseOrder");
            if(CheckPointer(v) != POINTER_INVALID)
               entry.closeReverseOrder = v.m_bv;

            v = item.HasKey("TradeFrequency");
            if(CheckPointer(v) != POINTER_INVALID)
               entry.tradeFrequency = (int)v.m_iv;

            CJAVal *psNode = item.HasKey("PositionSet", jtOBJ);
            if(CheckPointer(psNode) != POINTER_INVALID)
               ParsePositionSet(psNode, entry.positionSet);
            else
               entry.positionSet = cfg.positionSet;

            CJAVal *atNode = item.HasKey("PositionAgainstTrend", jtOBJ);
            if(CheckPointer(atNode) != POINTER_INVALID)
               ParseAgainstTrend(atNode, entry.againstTrend);

            //--- MacdCrossEntities
            CJAVal *mcList = item.HasKey("MacdCrossEntities", jtARRAY);
            if(CheckPointer(mcList) != POINTER_INVALID) {
               int cn = mcList.Size();
               ArrayResize(entry.macdCross, cn);
               for(int k = 0; k < cn; k++) {
                  entry.macdCross[k].Reset();
                  CJAVal *c = (*mcList)[k];
                  if(CheckPointer(c) == POINTER_INVALID || c.m_type != jtOBJ)
                     continue;
                  entry.macdCross[k].isActive = c.getBool("IsActive");
                  entry.macdCross[k].fastPeriod = c.getInt("Fast_EMA_PERIOD");
                  entry.macdCross[k].slowPeriod = c.getInt("SLOW_EMA_PERIOD");
                  entry.macdCross[k].signalPeriod = c.getInt("MACD_SMA");
                  int ap = c.getInt("Applied_Price");
                  entry.macdCross[k].appliedPrice = (ap > 0) ? (ENUM_APPLIED_PRICE)ap : PRICE_CLOSE;
                  int tf = c.getInt("Time");
                  entry.macdCross[k].timeframe = (tf > 0) ? (ENUM_TIMEFRAMES)tf : PERIOD_H1;
               }
            }

            //--- MacdZeroEntities
            CJAVal *mzList = item.HasKey("MacdZeroEntities", jtARRAY);
            if(CheckPointer(mzList) != POINTER_INVALID) {
               int cn = mzList.Size();
               ArrayResize(entry.macdZero, cn);
               for(int k = 0; k < cn; k++) {
                  entry.macdZero[k].Reset();
                  CJAVal *c = (*mzList)[k];
                  if(CheckPointer(c) == POINTER_INVALID || c.m_type != jtOBJ)
                     continue;
                  entry.macdZero[k].isActive = c.getBool("IsActive");
                  entry.macdZero[k].fastPeriod = c.getInt("Fast_EMA_PERIOD");
                  entry.macdZero[k].slowPeriod = c.getInt("SLOW_EMA_PERIOD");
                  entry.macdZero[k].signalPeriod = c.getInt("MACD_SMA");
                  int ap = c.getInt("Applied_Price");
                  entry.macdZero[k].appliedPrice = (ap > 0) ? (ENUM_APPLIED_PRICE)ap : PRICE_CLOSE;
                  int tf = c.getInt("Time");
                  entry.macdZero[k].timeframe = (tf > 0) ? (ENUM_TIMEFRAMES)tf : PERIOD_H1;
               }
            }

            //--- RsiBreakEntity (兼容数组与旧版单对象)
            CJAVal *rsiNode = item.HasKey("RsiBreakEntity");
            if(CheckPointer(rsiNode) != POINTER_INVALID) {
               if(rsiNode.m_type == jtARRAY) {
                  int cn = rsiNode.Size();
                  ArrayResize(entry.rsiBreak, cn);
                  for(int k = 0; k < cn; k++) {
                     entry.rsiBreak[k].Reset();
                     CJAVal *c = (*rsiNode)[k];
                     if(CheckPointer(c) == POINTER_INVALID || c.m_type != jtOBJ)
                        continue;
                     entry.rsiBreak[k].isActive = c.getBool("IsActive");
                     entry.rsiBreak[k].period = c.getInt("Period");
                     entry.rsiBreak[k].breakBuyValue = c.getInt("BreakBuyValue");
                     entry.rsiBreak[k].breakSellValue = c.getInt("BreakSellValue");
                     int ap = c.getInt("Applied_Price");
                     if(ap <= 0)
                        ap = c.getInt("AppliedPrice");
                     entry.rsiBreak[k].appliedPrice = (ap > 0) ? (ENUM_APPLIED_PRICE)ap : PRICE_CLOSE;
                     int tf = c.getInt("Time");
                     entry.rsiBreak[k].timeframe = (tf > 0) ? (ENUM_TIMEFRAMES)tf : PERIOD_H1;
                  }
               } else if(rsiNode.m_type == jtOBJ) {
                  ArrayResize(entry.rsiBreak, 1);
                  entry.rsiBreak[0].Reset();
                  entry.rsiBreak[0].isActive = rsiNode.getBool("IsActive");
                  entry.rsiBreak[0].period = rsiNode.getInt("Period");
                  entry.rsiBreak[0].breakBuyValue = rsiNode.getInt("BreakBuyValue");
                  entry.rsiBreak[0].breakSellValue = rsiNode.getInt("BreakSellValue");
                  int ap = rsiNode.getInt("Applied_Price");
                  if(ap <= 0)
                     ap = rsiNode.getInt("AppliedPrice");
                  entry.rsiBreak[0].appliedPrice = (ap > 0) ? (ENUM_APPLIED_PRICE)ap : PRICE_CLOSE;
                  int tf = rsiNode.getInt("Time");
                  entry.rsiBreak[0].timeframe = (tf > 0) ? (ENUM_TIMEFRAMES)tf : PERIOD_H1;
               }
            }

            //--- MaCrossEntity
            CJAVal *macList = item.HasKey("MaCrossEntity", jtARRAY);
            if(CheckPointer(macList) != POINTER_INVALID) {
               int cn = macList.Size();
               ArrayResize(entry.maCross, cn);
               for(int k = 0; k < cn; k++) {
                  entry.maCross[k].Reset();
                  CJAVal *c = (*macList)[k];
                  if(CheckPointer(c) == POINTER_INVALID || c.m_type != jtOBJ)
                     continue;
                  entry.maCross[k].isActive = c.getBool("IsActive");
                  entry.maCross[k].shortPeriod = c.getInt("ShortMaPeriod");
                  entry.maCross[k].longPeriod = c.getInt("LongMaPeriod");
                  entry.maCross[k].maShift = c.getInt("MaShift");
                  entry.maCross[k].maMethod = (ENUM_MA_METHOD)c.getInt("MaMethod");
                  int ap = c.getInt("AppliedPrice");
                  if(ap <= 0)
                     ap = c.getInt("Applied_Price");
                  entry.maCross[k].appliedPrice = (ap > 0) ? (ENUM_APPLIED_PRICE)ap : PRICE_CLOSE;
                  int tf = c.getInt("Time");
                  entry.maCross[k].timeframe = (tf > 0) ? (ENUM_TIMEFRAMES)tf : PERIOD_H1;
               }
            }

            //--- MaArrangeEntity
            CJAVal *maaList = item.HasKey("MaArrangeEntity", jtARRAY);
            if(CheckPointer(maaList) != POINTER_INVALID) {
               int cn = maaList.Size();
               ArrayResize(entry.maArrange, cn);
               for(int k = 0; k < cn; k++) {
                  entry.maArrange[k].Reset();
                  CJAVal *c = (*maaList)[k];
                  if(CheckPointer(c) == POINTER_INVALID || c.m_type != jtOBJ)
                     continue;
                  entry.maArrange[k].isActive = c.getBool("IsActive");
                  entry.maArrange[k].shortPeriod = c.getInt("ShortMaPeriod");
                  entry.maArrange[k].middlePeriod = c.getInt("MiddleMaPeriod");
                  entry.maArrange[k].longPeriod = c.getInt("LongMaPeriod");
                  entry.maArrange[k].maShift = c.getInt("MaShift");
                  entry.maArrange[k].maMethod = (ENUM_MA_METHOD)c.getInt("MaMethod");
                  int ap = c.getInt("AppliedPrice");
                  if(ap <= 0)
                     ap = c.getInt("Applied_Price");
                  entry.maArrange[k].appliedPrice = (ap > 0) ? (ENUM_APPLIED_PRICE)ap : PRICE_CLOSE;
                  int tf = c.getInt("Time");
                  entry.maArrange[k].timeframe = (tf > 0) ? (ENUM_TIMEFRAMES)tf : PERIOD_H1;
               }
            }
         }
         cfg.strategies[i] = entry;
      }
   }

   outCfg = cfg;
   return true;
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::EnsureStrategyHandles(const string symbol, CRemoteStrategyEntry *entry) const {
   if(CheckPointer(entry) == POINTER_INVALID || !entry.isActive)
      return;
   if(!SymbolSelect(symbol, true))
      return;

   int n = ArraySize(entry.macdCross);
   for(int i = 0; i < n; i++) {
      if(!entry.macdCross[i].isActive || entry.macdCross[i].handle != INVALID_HANDLE)
         continue;
      if(entry.macdCross[i].fastPeriod > 0 && entry.macdCross[i].slowPeriod > 0 &&
         entry.macdCross[i].signalPeriod > 0 && entry.macdCross[i].fastPeriod < entry.macdCross[i].slowPeriod) {
         ResetLastError();
         entry.macdCross[i].handle = iMACD(symbol, entry.macdCross[i].timeframe,
                                           entry.macdCross[i].fastPeriod,
                                           entry.macdCross[i].slowPeriod,
                                           entry.macdCross[i].signalPeriod,
                                           entry.macdCross[i].appliedPrice);
         if(entry.macdCross[i].handle == INVALID_HANDLE)
            PrintFormat("RemoteStrategy 创建 MACD 金叉句柄失败: symbol=%s tf=%s err=%d",
                        symbol, EnumToString(entry.macdCross[i].timeframe), GetLastError());
      }
   }

   n = ArraySize(entry.macdZero);
   for(int i = 0; i < n; i++) {
      if(!entry.macdZero[i].isActive || entry.macdZero[i].handle != INVALID_HANDLE)
         continue;
      if(entry.macdZero[i].fastPeriod > 0 && entry.macdZero[i].slowPeriod > 0 &&
         entry.macdZero[i].signalPeriod > 0 && entry.macdZero[i].fastPeriod < entry.macdZero[i].slowPeriod) {
         ResetLastError();
         entry.macdZero[i].handle = iMACD(symbol, entry.macdZero[i].timeframe,
                                          entry.macdZero[i].fastPeriod,
                                          entry.macdZero[i].slowPeriod,
                                          entry.macdZero[i].signalPeriod,
                                          entry.macdZero[i].appliedPrice);
         if(entry.macdZero[i].handle == INVALID_HANDLE)
            PrintFormat("RemoteStrategy 创建 MACD 零轴句柄失败: symbol=%s tf=%s err=%d",
                        symbol, EnumToString(entry.macdZero[i].timeframe), GetLastError());
      }
   }

   n = ArraySize(entry.rsiBreak);
   for(int i = 0; i < n; i++) {
      if(!entry.rsiBreak[i].isActive || entry.rsiBreak[i].handle != INVALID_HANDLE)
         continue;
      if(entry.rsiBreak[i].period > 0) {
         ResetLastError();
         entry.rsiBreak[i].handle = iRSI(symbol, entry.rsiBreak[i].timeframe,
                                         entry.rsiBreak[i].period,
                                         entry.rsiBreak[i].appliedPrice);
         if(entry.rsiBreak[i].handle == INVALID_HANDLE)
            PrintFormat("RemoteStrategy 创建 RSI 句柄失败: symbol=%s tf=%s err=%d",
                        symbol, EnumToString(entry.rsiBreak[i].timeframe), GetLastError());
      }
   }

   n = ArraySize(entry.maCross);
   for(int i = 0; i < n; i++) {
      if(!entry.maCross[i].isActive)
         continue;
      if(entry.maCross[i].shortHandle == INVALID_HANDLE && entry.maCross[i].shortPeriod > 0) {
         ResetLastError();
         entry.maCross[i].shortHandle = iMA(symbol, entry.maCross[i].timeframe,
                                            entry.maCross[i].shortPeriod,
                                            entry.maCross[i].maShift,
                                            entry.maCross[i].maMethod,
                                            entry.maCross[i].appliedPrice);
      }
      if(entry.maCross[i].longHandle == INVALID_HANDLE && entry.maCross[i].longPeriod > 0) {
         ResetLastError();
         entry.maCross[i].longHandle = iMA(symbol, entry.maCross[i].timeframe,
                                           entry.maCross[i].longPeriod,
                                           entry.maCross[i].maShift,
                                           entry.maCross[i].maMethod,
                                           entry.maCross[i].appliedPrice);
      }
   }

   n = ArraySize(entry.maArrange);
   for(int i = 0; i < n; i++) {
      if(!entry.maArrange[i].isActive)
         continue;
      if(entry.maArrange[i].shortHandle == INVALID_HANDLE && entry.maArrange[i].shortPeriod > 0) {
         entry.maArrange[i].shortHandle = iMA(symbol, entry.maArrange[i].timeframe,
                                              entry.maArrange[i].shortPeriod,
                                              entry.maArrange[i].maShift,
                                              entry.maArrange[i].maMethod,
                                              entry.maArrange[i].appliedPrice);
      }
      if(entry.maArrange[i].middleHandle == INVALID_HANDLE && entry.maArrange[i].middlePeriod > 0) {
         entry.maArrange[i].middleHandle = iMA(symbol, entry.maArrange[i].timeframe,
                                               entry.maArrange[i].middlePeriod,
                                               entry.maArrange[i].maShift,
                                               entry.maArrange[i].maMethod,
                                               entry.maArrange[i].appliedPrice);
      }
      if(entry.maArrange[i].longHandle == INVALID_HANDLE && entry.maArrange[i].longPeriod > 0) {
         entry.maArrange[i].longHandle = iMA(symbol, entry.maArrange[i].timeframe,
                                             entry.maArrange[i].longPeriod,
                                             entry.maArrange[i].maShift,
                                             entry.maArrange[i].maMethod,
                                             entry.maArrange[i].appliedPrice);
      }
   }
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::EnsureConfigHandles(CRemoteSymbolConfig *cfg) const {
   if(CheckPointer(cfg) == POINTER_INVALID)
      return;
   int n = ArraySize(cfg.strategies);
   for(int i = 0; i < n; i++)
      EnsureStrategyHandles(cfg.tradeSymbol, cfg.strategies[i]);
}

//+------------------------------------------------------------------+
bool RemoteStrategyEngine::IsSeriesReady(const string symbol, ENUM_TIMEFRAMES tf, int requiredBars) const {
   long synced = 0;
   if(!SeriesInfoInteger(symbol, tf, SERIES_SYNCHRONIZED, synced) || synced == 0)
      return false;
   int avail = Bars(symbol, tf);
   return (avail >= requiredBars);
}

//+------------------------------------------------------------------+
bool RemoteStrategyEngine::TryCopyBufferValue(int &handle, int bufferIndex, int shift,
                                              const string symbol, ENUM_TIMEFRAMES tf,
                                              int requiredBars, double &valueOut) const {
   valueOut = EMPTY_VALUE;
   if(handle == INVALID_HANDLE || shift < 0)
      return false;
   if(!IsSeriesReady(symbol, tf, requiredBars))
      return false;
   ResetLastError();
   int calc = BarsCalculated(handle);
   if(calc < requiredBars) {
      if(calc < 0 && GetLastError() == ERR_INDICATOR_WRONG_HANDLE)
         handle = INVALID_HANDLE;
      return false;
   }

   double buf[];
   ArraySetAsSeries(buf, true);
   ResetLastError();
   int copied = CopyBuffer(handle, bufferIndex, shift, 1, buf);
   if(copied != 1 || ArraySize(buf) < 1) {
      if(copied < 0 && GetLastError() == ERR_INDICATOR_WRONG_HANDLE)
         handle = INVALID_HANDLE;
      return false;
   }
   if(!MathIsValidNumber(buf[0]) || buf[0] == EMPTY_VALUE)
      return false;
   valueOut = buf[0];
   return true;
}

//+------------------------------------------------------------------+
ENUM_REMOTE_COND_STATE RemoteStrategyEngine::EvaluateStrategy(const string symbol,
                                                              CRemoteStrategyEntry *entry,
                                                              bool &hasActiveCondition,
                                                              int &matchedCountOut,
                                                              int &totalCountOut,
                                                              string &reasonOut,
                                                              string &detailOut) const {
   hasActiveCondition = false;
   matchedCountOut = 0;
   totalCountOut = 0;
   reasonOut = "";
   detailOut = "";
   if(CheckPointer(entry) == POINTER_INVALID || !entry.isActive)
      return REMOTE_COND_FALSE;

   EnsureStrategyHandles(symbol, entry);

   bool isBuy = (entry.orderType == Buy);
   bool isSell = (entry.orderType == Sell);
   if(!isBuy && !isSell)
      return REMOTE_COND_FALSE;

   bool allOk = true;

   //--- 1. MACD 金叉/死叉（多周期共振：每个启用项在各自周期闭合 K 线 shift=1 判定）
   int n = ArraySize(entry.macdCross);
   for(int i = 0; i < n; i++) {
      if(!entry.macdCross[i].isActive)
         continue;
      hasActiveCondition = true;
      totalCountOut++;
      string tfTag = TimeframeLabel(entry.macdCross[i].timeframe);
      int req = MathMax(entry.macdCross[i].slowPeriod + entry.macdCross[i].signalPeriod + 2, 5);
      double mainVal = 0.0, sigVal = 0.0;
      if(!TryCopyBufferValue(entry.macdCross[i].handle, 0, 1, symbol, entry.macdCross[i].timeframe, req, mainVal) ||
         !TryCopyBufferValue(entry.macdCross[i].handle, 1, 1, symbol, entry.macdCross[i].timeframe, req, sigVal))
         return REMOTE_COND_NOT_READY;
      bool ok = isBuy ? (mainVal > sigVal) : (mainVal < sigVal);
      if(detailOut != "") detailOut += "; ";
      detailOut += StringFormat("MACD交叉(%s)=%s", tfTag, ok ? "OK" : "WAIT");
      if(!ok)
         allOk = false;
      else {
         matchedCountOut++;
         reasonOut += StringFormat("%s(%s) ", isBuy ? "MACD金叉" : "MACD死叉", tfTag);
      }
   }

   //--- 2. MACD 零轴（多周期共振：每个启用项在各自周期闭合 K 线 shift=1 判定）
   n = ArraySize(entry.macdZero);
   for(int i = 0; i < n; i++) {
      if(!entry.macdZero[i].isActive)
         continue;
      hasActiveCondition = true;
      totalCountOut++;
      string tfTag = TimeframeLabel(entry.macdZero[i].timeframe);
      int req = MathMax(entry.macdZero[i].slowPeriod + entry.macdZero[i].signalPeriod + 2, 5);
      double mainVal = 0.0;
      if(!TryCopyBufferValue(entry.macdZero[i].handle, 0, 1, symbol, entry.macdZero[i].timeframe, req, mainVal))
         return REMOTE_COND_NOT_READY;
      bool ok = isBuy ? (mainVal > 0.0) : (mainVal < 0.0);
      if(detailOut != "") detailOut += "; ";
      detailOut += StringFormat("MACD零轴(%s)=%s", tfTag, ok ? "OK" : "WAIT");
      if(!ok)
         allOk = false;
      else {
         matchedCountOut++;
         reasonOut += StringFormat("%s(%s) ", isBuy ? "MACD0轴上方" : "MACD0轴下方", tfTag);
      }
   }

   //--- 3. RSI 突破（多周期共振：每个启用项在各自周期闭合 K 线 shift=1 判定）
   n = ArraySize(entry.rsiBreak);
   for(int i = 0; i < n; i++) {
      if(!entry.rsiBreak[i].isActive)
         continue;
      hasActiveCondition = true;
      totalCountOut++;
      string tfTag = TimeframeLabel(entry.rsiBreak[i].timeframe);
      int req = MathMax(entry.rsiBreak[i].period + 2, 5);
      double rsiVal = 0.0;
      if(!TryCopyBufferValue(entry.rsiBreak[i].handle, 0, 1, symbol, entry.rsiBreak[i].timeframe, req, rsiVal))
         return REMOTE_COND_NOT_READY;
      bool ok = isBuy
                ? (entry.rsiBreak[i].breakBuyValue > 0 && rsiVal >= (double)entry.rsiBreak[i].breakBuyValue)
                : (entry.rsiBreak[i].breakSellValue > 0 && rsiVal <= (double)entry.rsiBreak[i].breakSellValue);
      if(detailOut != "") detailOut += "; ";
      detailOut += StringFormat("RSI突破(%s,%.1f)=%s", tfTag, rsiVal, ok ? "OK" : "WAIT");
      if(!ok)
         allOk = false;
      else {
         matchedCountOut++;
         reasonOut += StringFormat("%s(%s) ", isBuy ? "RSI向上突破" : "RSI向下突破", tfTag);
      }
   }

   //--- 4. 均线交叉（多周期共振：每个启用项在各自周期闭合 K 线 shift=1 判定）
   n = ArraySize(entry.maCross);
   for(int i = 0; i < n; i++) {
      if(!entry.maCross[i].isActive)
         continue;
      hasActiveCondition = true;
      totalCountOut++;
      string tfTag = TimeframeLabel(entry.maCross[i].timeframe);
      int shift = 1 - entry.maCross[i].maShift;
      if(shift < 0)
         shift = 1;
      int req = MathMax(entry.maCross[i].shortPeriod, entry.maCross[i].longPeriod) + MathMax(shift, 1) + 1;
      double shortVal = 0.0, longVal = 0.0;
      if(!TryCopyBufferValue(entry.maCross[i].shortHandle, 0, shift, symbol, entry.maCross[i].timeframe, req, shortVal) ||
         !TryCopyBufferValue(entry.maCross[i].longHandle, 0, shift, symbol, entry.maCross[i].timeframe, req, longVal))
         return REMOTE_COND_NOT_READY;
      bool ok = isBuy ? (shortVal > longVal) : (shortVal < longVal);
      if(detailOut != "") detailOut += "; ";
      detailOut += StringFormat("均线交叉(%s)=%s", tfTag, ok ? "OK" : "WAIT");
      if(!ok)
         allOk = false;
      else {
         matchedCountOut++;
         reasonOut += StringFormat("%s(%s) ", isBuy ? "均线金叉" : "均线死叉", tfTag);
      }
   }

   //--- 5. 三均线排列（多周期共振：每个启用项在各自周期闭合 K 线 shift=1 判定）
   n = ArraySize(entry.maArrange);
   for(int i = 0; i < n; i++) {
      if(!entry.maArrange[i].isActive)
         continue;
      hasActiveCondition = true;
      totalCountOut++;
      string tfTag = TimeframeLabel(entry.maArrange[i].timeframe);
      int shift = 1 - entry.maArrange[i].maShift;
      if(shift < 0)
         shift = 1;
      int maxP = MathMax(entry.maArrange[i].shortPeriod,
                         MathMax(entry.maArrange[i].middlePeriod, entry.maArrange[i].longPeriod));
      int req = maxP + MathMax(shift, 1) + 1;
      double shortVal = 0.0, midVal = 0.0, longVal = 0.0;
      if(!TryCopyBufferValue(entry.maArrange[i].shortHandle, 0, shift, symbol, entry.maArrange[i].timeframe, req, shortVal) ||
         !TryCopyBufferValue(entry.maArrange[i].middleHandle, 0, shift, symbol, entry.maArrange[i].timeframe, req, midVal) ||
         !TryCopyBufferValue(entry.maArrange[i].longHandle, 0, shift, symbol, entry.maArrange[i].timeframe, req, longVal))
         return REMOTE_COND_NOT_READY;
      bool ok = isBuy ? (shortVal > midVal && midVal > longVal) : (shortVal < midVal && midVal < longVal);
      if(detailOut != "") detailOut += "; ";
      detailOut += StringFormat("均线排列(%s)=%s", tfTag, ok ? "OK" : "WAIT");
      if(!ok)
         allOk = false;
      else {
         matchedCountOut++;
         reasonOut += StringFormat("%s(%s) ", isBuy ? "均线多头排列" : "均线空头排列", tfTag);
      }
   }

   if(!hasActiveCondition)
      return REMOTE_COND_FALSE;
   return allOk ? REMOTE_COND_TRUE : REMOTE_COND_FALSE;
}

//+------------------------------------------------------------------+
double RemoteStrategyEngine::CalculateNormalizedLots(const CRemoteSymbolConfig *cfg,
                                                     const CRemoteStrategyEntry *entry) {
   RemotePositionSet ps = entry.positionSet;
   bool entryValid = (ps.isFixed && ps.fixedValue > 0.0) || (ps.isPercentage && ps.percentageValue > 0);
   if(!entryValid)
      ps = cfg.positionSet;

   double lot = 0.0;
   if(ps.isFixed) {
      lot = ps.fixedValue;
   } else if(ps.isPercentage) {
      double balance = AccountInfoDouble(ACCOUNT_BALANCE);
      lot = mUtil.GetLot((double)ps.percentageValue, balance);
   }

   double minVol  = SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_VOLUME_MIN);
   double maxVol  = SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_VOLUME_MAX);
   double stepVol = SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_VOLUME_STEP);
   if(!MathIsValidNumber(minVol) || minVol <= 0.0)
      minVol = 0.01;
   if(!MathIsValidNumber(maxVol) || maxVol < minVol)
      maxVol = 100.0;
   if(!MathIsValidNumber(stepVol) || stepVol <= 0.0)
      stepVol = 0.01;

   if(!MathIsValidNumber(lot) || lot < minVol)
      lot = minVol;
   if(lot > maxVol)
      lot = maxVol;

   lot = MathFloor((lot - minVol) / stepVol + 1e-9) * stepVol + minVol;
   int volDigits = 2;
   if(stepVol >= 1.0) volDigits = 0;
   else if(stepVol >= 0.1) volDigits = 1;
   else if(stepVol >= 0.01) volDigits = 2;
   else volDigits = 3;
   return NormalizeDouble(MathMin(maxVol, MathMax(minVol, lot)), volDigits);
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::BuildStrategyTagPrefix(const long strategyId) const {
   return StringFormat("RS#%I64d:", strategyId);
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::BuildOrderComment(const long strategyId, const string suffix) const {
   string comment = BuildStrategyTagPrefix(strategyId) + suffix;
   if(StringLen(comment) > 31)
      comment = StringSubstr(comment, 0, 31);
   return comment;
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::ExecuteStrategyOrder(CRemoteSymbolConfig *cfg,
                                                CRemoteStrategyEntry *entry,
                                                const string reason) {
   datetime now = TimeCurrent();
   if(entry.lastFailedAttemptTime > 0 && (now - entry.lastFailedAttemptTime) < REMOTE_STRATEGY_RETRY_COOLDOWN_S)
      return;

   if(!TerminalInfoInteger(TERMINAL_TRADE_ALLOWED) || !MQLInfoInteger(MQL_TRADE_ALLOWED)) {
      entry.lastFailedAttemptTime = now;
      PrintFormat("RemoteStrategy 无法下单（终端或 EA 自动交易未启用）: symbol=%s id=%I64d name=%s",
                  cfg.tradeSymbol, entry.id, entry.name);
      return;
   }

   if(!SymbolSelect(cfg.tradeSymbol, true)) {
      entry.lastFailedAttemptTime = now;
      PrintFormat("RemoteStrategy 无法选择品种: symbol=%s id=%I64d", cfg.tradeSymbol, entry.id);
      return;
   }

   double lot = CalculateNormalizedLots(cfg, entry);
   int digits = (int)SymbolInfoInteger(cfg.tradeSymbol, SYMBOL_DIGITS);
   double point = SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_POINT);
   double symbolRate = mInputModel.ResolveRate(cfg.tradeSymbol);
   double pricePoint = point * symbolRate;
   if(!MathIsValidNumber(pricePoint) || pricePoint <= 0.0) {
      entry.lastFailedAttemptTime = now;
      PrintFormat("RemoteStrategy 品种点值无效: symbol=%s point=%.8f rate=%.6f",
                  cfg.tradeSymbol, point, symbolRate);
      return;
   }

   bool isBuy = (entry.orderType == Buy);
   double openPrice = isBuy ? SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_ASK)
                            : SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_BID);
   if(!MathIsValidNumber(openPrice) || openPrice <= 0.0) {
      entry.lastFailedAttemptTime = now;
      PrintFormat("RemoteStrategy 品种暂无有效报价: symbol=%s id=%I64d", cfg.tradeSymbol, entry.id);
      return;
   }

   double slPrice = 0.0;
   double tpPrice = 0.0;
   if(cfg.stopLossPoint > 0) {
      slPrice = isBuy ? NormalizeDouble(openPrice - cfg.stopLossPoint * pricePoint, digits)
                      : NormalizeDouble(openPrice + cfg.stopLossPoint * pricePoint, digits);
      if(slPrice < 0.0)
         slPrice = 0.0;
   }
   if(cfg.profitPoint > 0) {
      tpPrice = isBuy ? NormalizeDouble(openPrice + cfg.profitPoint * pricePoint, digits)
                      : NormalizeDouble(openPrice - cfg.profitPoint * pricePoint, digits);
      if(tpPrice < 0.0)
         tpPrice = 0.0;
   }

   string comment = BuildOrderComment(entry.id, entry.name != "" ? entry.name : reason);
   ulong orderTicket = 0;
   if(isBuy)
      orderTicket = mJiaoyi.buyWithPrice(cfg.tradeSymbol, lot, slPrice, tpPrice, comment, mInputModel.Magic);
   else
      orderTicket = mJiaoyi.sellWithPrice(cfg.tradeSymbol, lot, slPrice, tpPrice, comment, mInputModel.Magic);

   if(!mJiaoyi.getLastSendOk()) {
      entry.lastFailedAttemptTime = now;
      PrintFormat("RemoteStrategy 下单失败: symbol=%s id=%I64d name=%s dir=%s lot=%.2f sl=%.5f tp=%.5f retcode=%u",
                  cfg.tradeSymbol, entry.id, entry.name, isBuy ? "BUY" : "SELL",
                  lot, slPrice, tpPrice, mJiaoyi.getLastRetcode());
      return;
   }

   entry.previousSuccess = true;
   entry.lastFailedAttemptTime = 0;

   if(entry.closeReverseOrder) {
      if(isBuy)
         mJiaoyi.closeallsell(cfg.tradeSymbol, mInputModel.Magic);
      else
         mJiaoyi.closeallbuy(cfg.tradeSymbol, mInputModel.Magic);
   }

   if(entry.tradeFrequency == Once) {
      entry.isActive = false;
      cfg.MarkDisabledOnce(entry.id);
      SaveConfigToDisk(cfg);
      string evtJson = "{\"Event\":\"StrategyOnceTriggered\",\"Symbol\":\"" + JsonEscape(cfg.requestedSymbol)
                     + "\",\"TradeSymbol\":\"" + JsonEscape(cfg.tradeSymbol)
                     + "\",\"StrategyId\":" + IntegerToString(entry.id)
                     + ",\"StrategyName\":\"" + JsonEscape(entry.name)
                     + "\",\"IsActive\":false,\"RemainingActive\":" + IntegerToString(cfg.ActiveStrategyCount())
                     + ",\"OrderTicket\":" + StringFormat("%I64u", orderTicket)
                     + ",\"Reason\":\"" + JsonEscape(reason) + "\"}";
      EnqueuePendingEvent(cfg.configKey, evtJson);
   }

   string msg = StringFormat("RemoteStrategy 执行成功: symbol=%s id=%I64d name=%s dir=%s lot=%.2f open=%.5f sl=%.5f tp=%.5f order=%I64u reason=%s freq=%s",
                             cfg.tradeSymbol, entry.id, entry.name, isBuy ? "BUY" : "SELL",
                             lot, openPrice, slPrice, tpPrice, orderTicket, reason,
                             entry.tradeFrequency == Once ? "Once(已停用)" : "Circulation");
   Print(msg);
   mNotify.Info(msg);
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::ManageAgainstTrend(CRemoteSymbolConfig *cfg,
                                              CRemoteStrategyEntry *entry) {
   RemoteAgainstTrend rule = entry.againstTrend;
   if(!rule.isActive)
      rule = cfg.againstTrend;
   if(!rule.isActive || rule.startPoint <= 0 || rule.interval <= 0 || rule.maxCount <= 0)
      return;

   datetime now = TimeCurrent();
   if(entry.lastAddFailedTime > 0 && (now - entry.lastAddFailedTime) < REMOTE_STRATEGY_RETRY_COOLDOWN_S)
      return;

   string tagPrefix = BuildStrategyTagPrefix(entry.id);
   int posCount = 0;
   datetime earliestTime = LONG_MAX;
   datetime latestTime = 0;
   double baseOpenPrice = 0.0;
   double baseVolume = 0.0;
   double lastOpenPrice = 0.0;
   ENUM_POSITION_TYPE baseType = POSITION_TYPE_BUY;

   int total = PositionsTotal();
   for(int i = 0; i < total; i++) {
      ulong ticket = PositionGetTicket(i);
      if(ticket == 0)
         continue;
      if(PositionGetString(POSITION_SYMBOL) != cfg.tradeSymbol)
         continue;
      if((int)PositionGetInteger(POSITION_MAGIC) != mInputModel.Magic)
         continue;
      string pComment = PositionGetString(POSITION_COMMENT);
      if(StringFind(pComment, tagPrefix) != 0)
         continue;

      posCount++;
      datetime pTime = (datetime)PositionGetInteger(POSITION_TIME);
      double pOpen = PositionGetDouble(POSITION_PRICE_OPEN);
      if(pTime < earliestTime) {
         earliestTime = pTime;
         baseOpenPrice = pOpen;
         baseVolume = PositionGetDouble(POSITION_VOLUME);
         baseType = (ENUM_POSITION_TYPE)PositionGetInteger(POSITION_TYPE);
      }
      if(pTime >= latestTime) {
         latestTime = pTime;
         lastOpenPrice = pOpen;
      }
   }

   if(posCount == 0)
      return;

   int addCount = posCount - 1;
   if(addCount >= rule.maxCount)
      return;

   double point = SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_POINT);
   double pricePoint = point * mInputModel.ResolveRate(cfg.tradeSymbol);
   if(!MathIsValidNumber(pricePoint) || pricePoint <= 0.0)
      return;

   bool isBuy = (baseType == POSITION_TYPE_BUY);
   double currentPrice = isBuy ? SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_BID)
                               : SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_ASK);
   if(!MathIsValidNumber(currentPrice) || currentPrice <= 0.0)
      return;

   double adverseFromBase = isBuy ? (baseOpenPrice - currentPrice) / pricePoint
                                  : (currentPrice - baseOpenPrice) / pricePoint;
   double adverseFromLast = isBuy ? (lastOpenPrice - currentPrice) / pricePoint
                                  : (currentPrice - lastOpenPrice) / pricePoint;

   double neededStep = (addCount == 0) ? 0.0 : (double)rule.interval;
   if(adverseFromBase < (double)rule.startPoint || adverseFromLast < neededStep)
      return;

   int digits = (int)SymbolInfoInteger(cfg.tradeSymbol, SYMBOL_DIGITS);
   double entryPrice = isBuy ? SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_ASK)
                             : SymbolInfoDouble(cfg.tradeSymbol, SYMBOL_BID);
   double slPrice = 0.0;
   double tpPrice = 0.0;
   if(cfg.stopLossPoint > 0)
      slPrice = isBuy ? NormalizeDouble(entryPrice - cfg.stopLossPoint * pricePoint, digits)
                      : NormalizeDouble(entryPrice + cfg.stopLossPoint * pricePoint, digits);
   if(cfg.profitPoint > 0)
      tpPrice = isBuy ? NormalizeDouble(entryPrice + cfg.profitPoint * pricePoint, digits)
                      : NormalizeDouble(entryPrice - cfg.profitPoint * pricePoint, digits);

   string comment = BuildOrderComment(entry.id, "add");
   if(isBuy)
      mJiaoyi.buyWithPrice(cfg.tradeSymbol, baseVolume, slPrice, tpPrice, comment, mInputModel.Magic);
   else
      mJiaoyi.sellWithPrice(cfg.tradeSymbol, baseVolume, slPrice, tpPrice, comment, mInputModel.Magic);

   if(!mJiaoyi.getLastSendOk()) {
      entry.lastAddFailedTime = now;
      PrintFormat("RemoteStrategy 逆势加仓失败: symbol=%s id=%I64d retcode=%u",
                  cfg.tradeSymbol, entry.id, mJiaoyi.getLastRetcode());
   } else {
      entry.lastAddFailedTime = 0;
      PrintFormat("RemoteStrategy 逆势加仓成功: symbol=%s id=%I64d 第%d笔 lot=%.2f",
                  cfg.tradeSymbol, entry.id, addCount + 1, baseVolume);
   }
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::LoadFromDisk() {
   ReleaseAll();
   string searchPattern = REMOTE_STRATEGY_DIR + "\\*.json";
   string fileName = "";
   long searchHandle = FileFindFirst(searchPattern, fileName);
   if(searchHandle == INVALID_HANDLE)
      return;

   do {
      string relPath = REMOTE_STRATEGY_DIR + "\\" + fileName;
      string envelopeText = "";
      if(!ReadUtf8File(relPath, envelopeText) || envelopeText == "")
         continue;

      CJAVal env(NULL, jtUNDEF);
      if(!env.Deserialize(envelopeText, CP_UTF8) || env.m_type != jtOBJ) {
         PrintFormat("RemoteStrategy 跳过无效持久化文件: %s", relPath);
         continue;
      }

      string sym = "";
      CJAVal *symNode = env.HasKey("Symbol");
      if(CheckPointer(symNode) != POINTER_INVALID)
         sym = symNode.m_sv;
      if(sym == "") {
         sym = fileName;
         StringReplace(sym, ".json", "");
      }

      long disabledIds[];
      CJAVal *disNode = env.HasKey("DisabledOnceIds", jtARRAY);
      if(CheckPointer(disNode) != POINTER_INVALID) {
         int dn = disNode.Size();
         ArrayResize(disabledIds, dn);
         for(int i = 0; i < dn; i++) {
            CJAVal *el = (*disNode)[i];
            disabledIds[i] = (CheckPointer(el) != POINTER_INVALID) ? el.m_iv : 0;
         }
      }

      // 提取原始 Config JSON 子串，保留完整精度与中文字符
      string rawConfig = "";
      int cfgMarker = StringFind(envelopeText, "\"Config\":");
      if(cfgMarker >= 0) {
         int braceStart = StringFind(envelopeText, "{", cfgMarker);
         int lastBrace = -1;
         int totalLen = StringLen(envelopeText);
         for(int p = totalLen - 1; p >= 0; p--) {
            if(StringGetCharacter(envelopeText, p) == '}') {
               lastBrace = p;
               break;
            }
         }
         if(braceStart >= 0 && lastBrace > braceStart) {
            // 外层 envelope 末尾的 '}' 前一个字符开始往前找内层 Config 的 '}'
            int innerEnd = -1;
            for(int p = lastBrace - 1; p >= braceStart; p--) {
               if(StringGetCharacter(envelopeText, p) == '}') {
                  innerEnd = p;
                  break;
               }
            }
            if(innerEnd >= braceStart)
               rawConfig = StringSubstr(envelopeText, braceStart, innerEnd - braceStart + 1);
         }
      }
      if(rawConfig == "")
         continue;

      CRemoteSymbolConfig *cfg = NULL;
      string err = "";
      if(!ParseConfigJson(sym, rawConfig, disabledIds, cfg, err)) {
         PrintFormat("RemoteStrategy 解析持久化文件失败: file=%s err=%s", relPath, err);
         continue;
      }

      EnsureConfigHandles(cfg);
      // 重启恢复时，若循环策略已有该策略持仓，先锁存 previousSuccess 防止同波段重复开仓
      int sc = ArraySize(cfg.strategies);
      for(int s = 0; s < sc; s++) {
         CRemoteStrategyEntry *e = cfg.strategies[s];
         if(CheckPointer(e) != POINTER_INVALID && e.isActive && e.tradeFrequency == Circulation &&
            HasOpenPositionForStrategy(cfg.tradeSymbol, e.id)) {
            e.previousSuccess = true;
         }
      }
      int idx = ArraySize(mConfigs);
      ArrayResize(mConfigs, idx + 1);
      mConfigs[idx] = cfg;
      PrintFormat("RemoteStrategy 已从磁盘恢复策略配置: symbol=%s(trade=%s) strategies=%d active=%d",
                  cfg.requestedSymbol, cfg.tradeSymbol, ArraySize(cfg.strategies), cfg.ActiveStrategyCount());
   } while(FileFindNext(searchHandle, fileName));

   FileFindClose(searchHandle);
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::HandleSetStrategyConfig(const string txt) {
   int sep = StringFind(txt, "\n");
   string header = (sep >= 0) ? StringSubstr(txt, 0, sep) : txt;
   string body   = (sep >= 0) ? StringSubstr(txt, sep + 1) : "";
   StringTrimLeft(header);
   StringTrimRight(header);
   StringTrimLeft(body);
   StringTrimRight(body);

   string symbol = Symbol();
   int qPos = StringFind(header, "?");
   if(qPos >= 0) {
      string query = StringSubstr(header, qPos + 1);
      string params[];
      int count = StringSplit(query, '&', params);
      for(int i = 0; i < count; i++) {
         int eq = StringFind(params[i], "=");
         if(eq <= 0)
            continue;
         string k = StringSubstr(params[i], 0, eq);
         string v = UrlDecode(StringSubstr(params[i], eq + 1));
         if(k == "Symbol" && v != "")
            symbol = v;
      }
   }

   if(body == "")
      return "{\"Success\":false,\"Error\":\"EmptyPayload\"}";

   long emptyDisabled[];
   ArrayResize(emptyDisabled, 0);
   CRemoteSymbolConfig *newCfg = NULL;
   string err = "";
   if(!ParseConfigJson(symbol, body, emptyDisabled, newCfg, err))
      return "{\"Success\":false,\"Error\":\"" + JsonEscape(err) + "\"}";

   string configKey = newCfg.configKey;
   ClearPendingEventsForKey(configKey);
   int stratCount = ArraySize(newCfg.strategies);
   int activeCount = newCfg.ActiveStrategyCount();
   string tradeSymbol = newCfg.tradeSymbol;

   int existingIdx = FindConfigIndex(configKey);
   if(stratCount == 0) {
      // 策略为空：清理内存与磁盘文件
      delete newCfg;
      if(existingIdx >= 0) {
         if(CheckPointer(mConfigs[existingIdx]) == POINTER_DYNAMIC)
            delete mConfigs[existingIdx];
         int last = ArraySize(mConfigs) - 1;
         for(int i = existingIdx; i < last; i++)
            mConfigs[i] = mConfigs[i + 1];
         ArrayResize(mConfigs, last);
      }
      DeleteConfigFile(configKey);
      PrintFormat("RemoteStrategy 已清空品种策略配置: symbol=%s", symbol);
      return "{\"Success\":true,\"Symbol\":\"" + JsonEscape(symbol)
           + "\",\"TradeSymbol\":\"" + JsonEscape(tradeSymbol)
           + "\",\"Strategies\":0,\"ActiveStrategies\":0,\"Cleared\":true}";
   }

   if(existingIdx >= 0) {
      if(CheckPointer(mConfigs[existingIdx]) == POINTER_DYNAMIC)
         delete mConfigs[existingIdx];
      mConfigs[existingIdx] = newCfg;
   } else {
      int n = ArraySize(mConfigs);
      ArrayResize(mConfigs, n + 1);
      mConfigs[n] = newCfg;
   }
   EnsureConfigHandles(newCfg);

   bool saved = SaveConfigToDisk(newCfg);
   PrintFormat("RemoteStrategy 已接收并生效策略配置: symbol=%s(trade=%s) strategies=%d active=%d saved=%s",
               symbol, tradeSymbol, stratCount, activeCount, saved ? "true" : "false");
   return "{\"Success\":true,\"Symbol\":\"" + JsonEscape(symbol)
        + "\",\"TradeSymbol\":\"" + JsonEscape(tradeSymbol)
        + "\",\"Strategies\":" + IntegerToString(stratCount)
        + ",\"ActiveStrategies\":" + IntegerToString(activeCount)
        + ",\"Persisted\":" + (saved ? "true" : "false") + "}";
}

//+------------------------------------------------------------------+
string RemoteStrategyEngine::HandleGetStrategyConfig(const string txt) {
   string filterKey = "";
   int qPos = StringFind(txt, "?");
   if(qPos >= 0) {
      string query = StringSubstr(txt, qPos + 1);
      string params[];
      int count = StringSplit(query, '&', params);
      for(int i = 0; i < count; i++) {
         int eq = StringFind(params[i], "=");
         if(eq <= 0)
            continue;
         if(StringSubstr(params[i], 0, eq) == "Symbol")
            filterKey = ToUpperTrim(UrlDecode(StringSubstr(params[i], eq + 1)));
      }
   }

   string json = "{\"Success\":true,\"Items\":[";
   int emitted = 0;
   int n = ArraySize(mConfigs);
   for(int i = 0; i < n; i++) {
      CRemoteSymbolConfig *cfg = mConfigs[i];
      if(CheckPointer(cfg) == POINTER_INVALID)
         continue;
      if(filterKey != "" && cfg.configKey != filterKey)
         continue;
      if(emitted > 0)
         json += ",";
      json += "{\"Symbol\":\"" + JsonEscape(cfg.requestedSymbol)
            + "\",\"TradeSymbol\":\"" + JsonEscape(cfg.tradeSymbol)
            + "\",\"StopLossPoint\":" + IntegerToString(cfg.stopLossPoint)
            + ",\"ProfitPoint\":" + IntegerToString(cfg.profitPoint)
            + ",\"Strategies\":[";
      int sn = ArraySize(cfg.strategies);
      for(int s = 0; s < sn; s++) {
         CRemoteStrategyEntry *e = cfg.strategies[s];
         if(s > 0)
            json += ",";
         json += "{\"Id\":" + IntegerToString(e.id)
               + ",\"StrategyName\":\"" + JsonEscape(e.name)
               + "\",\"IsActive\":" + (e.isActive ? "true" : "false")
               + ",\"OrderType\":" + IntegerToString(e.orderType)
               + ",\"TradeFrequency\":" + IntegerToString(e.tradeFrequency)
               + ",\"PreviousSuccess\":" + (e.previousSuccess ? "true" : "false")
               + ",\"MatchedConditions\":" + IntegerToString(MathMax(e.lastMatchedCount, 0))
               + ",\"TotalActiveConditions\":" + IntegerToString(e.lastTotalActiveCount)
               + ",\"ResonanceStatus\":\"" + JsonEscape(e.lastStatusSummary) + "\"}";
      }
      json += "],\"DisabledOnceIds\":[";
      int dn = ArraySize(cfg.disabledOnceIds);
      for(int d = 0; d < dn; d++) {
         if(d > 0)
            json += ",";
         json += IntegerToString(cfg.disabledOnceIds[d]);
      }
      json += "]}";
      emitted++;
   }
   json += "]}";
   return json;
}

//+------------------------------------------------------------------+
void RemoteStrategyEngine::Execute() {
   int n = ArraySize(mConfigs);
   for(int i = 0; i < n; i++) {
      CRemoteSymbolConfig *cfg = mConfigs[i];
      if(CheckPointer(cfg) == POINTER_INVALID)
         continue;
      int sn = ArraySize(cfg.strategies);
      for(int s = 0; s < sn; s++) {
         CRemoteStrategyEntry *entry = cfg.strategies[s];
         if(CheckPointer(entry) == POINTER_INVALID)
            continue;

         if(entry.isActive) {
            bool hasCond = false;
            int matchedCount = 0;
            int totalCount = 0;
            string reason = "";
            string detail = "";
            ENUM_REMOTE_COND_STATE state = EvaluateStrategy(cfg.tradeSymbol, entry, hasCond,
                                                            matchedCount, totalCount, reason, detail);
            if(state != REMOTE_COND_NOT_READY) {
               string summary = StringFormat("%d/%d: %s", matchedCount, totalCount, detail);
               if(matchedCount != entry.lastMatchedCount || totalCount != entry.lastTotalActiveCount ||
                  summary != entry.lastStatusSummary) {
                  entry.lastMatchedCount = matchedCount;
                  entry.lastTotalActiveCount = totalCount;
                  entry.lastStatusSummary = summary;
                  PrintFormat("RemoteStrategy 共振状态变更: symbol=%s id=%I64d name=%s %s",
                              cfg.tradeSymbol, entry.id, entry.name, summary);
               }
            }
            if(state == REMOTE_COND_TRUE && hasCond) {
               if(!entry.previousSuccess)
                  ExecuteStrategyOrder(cfg, entry, reason);
            } else if(state == REMOTE_COND_FALSE) {
               entry.previousSuccess = false;
            }
         }

         if(entry.isActive || cfg.IsDisabledOnce(entry.id))
            ManageAgainstTrend(cfg, entry);
      }
   }
}

#endif // SUPEREA_REMOTE_STRATEGY_ENGINE_MQH
