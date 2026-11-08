//+------------------------------------------------------------------+
//|                                                 LicenseCheck.mqh |
//| SuperEa 授权校验：按当前 MT5 交易账号向博客校验接口                  |
//| （/License/VerifyByAccount）校验授权到期日。授权过期后有免费期       |
//| （默认 3 天，免费期首次检出时弹窗提醒），免费期结束弹窗并停掉 EA。   |
//| 设计原则：只有服务器的明确答复（已绑定并给出到期日、或明确未绑定）    |
//| 与据此缓存的到期日才作数；网络不通、服务异常等非权威失败一律放行     |
//| （fail-open），按已缓存到期日继续评估，避免误停实盘 EA。             |
//+------------------------------------------------------------------+
#ifndef SUPEREA_LICENSE_CHECK_MQH
#define SUPEREA_LICENSE_CHECK_MQH

// 授权校验状态（与网站 OpenOrders 的 LicenseGateState 口径对齐）
#define LIC_STATE_UNKNOWN  0   // 尚无服务器权威答复且无可用缓存
#define LIC_STATE_VALID    1   // 授权有效（剩余天数 >= 0）
#define LIC_STATE_GRACE    2   // 已过期、处于免费期（剩余天数 -免费天数..-1）
#define LIC_STATE_LOCKED   3   // 已过期且免费期已结束
#define LIC_STATE_UNBOUND  4   // 服务器明确答复该交易账号未绑定授权

/// @brief SuperEa 授权校验器：负责联网校验、到期日缓存与停机判定。
/// @note 到期日与未绑定标记按交易账号存入终端全局变量，终端重启后仍可离线评估；
///       日期口径与网站一致，按北京时间自然日计算剩余天数。
class CLicenseChecker
  {
private:
   string   m_url;              // 校验接口完整地址
   string   m_appKey;           // 应用 AppKey（可空，空则跨应用按账号查、取到期最晚）
   int      m_checkHours;       // 联网复查间隔（小时）
   int      m_graceDays;        // 过期后免费天数
   int      m_state;            // 最近一次权威状态（重点是未绑定标记）
   datetime m_expireDay;        // 已缓存到期日（北京时间日期口径）；0 表示未知
   datetime m_nextCheckAt;      // 下一次联网校验时间（GMT）
   bool     m_graceAlerted;     // 本次运行是否已弹过免费期提示
   bool     m_whitelistAlerted; // 本次运行是否已弹过白名单提示
   bool     m_stopped;          // 是否已执行停机（避免重复弹窗）

   /// @brief 北京时间今天的日期（以 GMT+8 墙钟折算，与到期日解析口径一致，便于按天相减）。
   /// @return 北京时间当日 0 点对应的时间值。
   datetime BeijingToday()
     {
      long beijingNow = (long)TimeGMT() + 8 * 3600;
      long dayFloor = (beijingNow / 86400) * 86400;
      return (datetime)dayFloor;
     }

   /// @brief 当前交易账号对应的终端全局变量键名（不同账号互不串扰）。
   /// @param suffix 变量后缀（ExpireDay / Unbound）。
   /// @return 完整的全局变量名。
   string CacheKey(const string suffix)
     {
      long login = (long)AccountInfoInteger(ACCOUNT_LOGIN);
      return "SuperEaLic." + IntegerToString(login) + "." + suffix;
     }

   /// @brief 把已缓存的到期日与未绑定标记写入终端全局变量。
   void SaveCache()
     {
      GlobalVariableSet(CacheKey("ExpireDay"), (double)m_expireDay);
      GlobalVariableSet(CacheKey("Unbound"), m_state == LIC_STATE_UNBOUND ? 1.0 : 0.0);
     }

   /// @brief 从终端全局变量读回上次缓存的到期日与未绑定标记（不存在则保持未知）。
   void LoadCache()
     {
      string expireKey = CacheKey("ExpireDay");
      if(GlobalVariableCheck(expireKey))
         m_expireDay = (datetime)GlobalVariableGet(expireKey);
      string unboundKey = CacheKey("Unbound");
      if(GlobalVariableCheck(unboundKey) && GlobalVariableGet(unboundKey) > 0.5)
         m_state = LIC_STATE_UNBOUND;
     }

   /// @brief 按已缓存的到期日与未绑定标记评估当前状态（不联网）。
   /// @return LIC_STATE_* 状态值。
   int EvaluateCached()
     {
      if(m_state == LIC_STATE_UNBOUND)
         return LIC_STATE_UNBOUND;
      if(m_expireDay <= 0)
         return LIC_STATE_UNKNOWN;
      long remainingDays = ((long)m_expireDay - (long)BeijingToday()) / 86400;
      if(remainingDays >= 0)
         return LIC_STATE_VALID;
      if(remainingDays >= -m_graceDays)
         return LIC_STATE_GRACE;
      return LIC_STATE_LOCKED;
     }

   /// @brief 从校验接口响应正文中解析 ExpireDate 的日期部分。
   /// @param body 响应正文（形如 {"Success":true,...,"ExpireDate":"2027-10-26T00:00:00+08:00",...}）。
   /// @return 到期日（当日 0 点口径）；未找到或格式异常返回 0。
   datetime ParseExpireDay(const string body)
     {
      string marker = "\"ExpireDate\":\"";
      int pos = StringFind(body, marker);
      if(pos < 0)
         return 0;
      int start = pos + StringLen(marker);
      if(start + 10 > StringLen(body))
         return 0;
      string datePart = StringSubstr(body, start, 10);
      StringReplace(datePart, "-", ".");
      return StringToTime(datePart);
     }

   /// @brief 向博客校验接口发一次请求并应用权威答复（更新缓存到期日/未绑定标记）。
   /// @return true 表示拿到了服务器权威答复；false 表示网络/服务异常，调用方应放行并稍后重试。
   bool DoHttpCheck()
     {
      string account = IntegerToString((long)AccountInfoInteger(ACCOUNT_LOGIN));
      string json = "{\"account\":\"" + account + "\"";
      if(StringLen(m_appKey) > 0)
         json += ",\"appKey\":\"" + m_appKey + "\"";
      json += "}";

      char post[];
      int postLen = StringToCharArray(json, post, 0, WHOLE_ARRAY, CP_UTF8);
      if(postLen > 0 && post[postLen - 1] == 0)
         ArrayResize(post, postLen - 1);

      char result[];
      string responseHeaders;
      ResetLastError();
      int status = WebRequest("POST", m_url, "Content-Type: application/json\r\n", 10000, post, result, responseHeaders);
      if(status == -1)
        {
         int error = GetLastError();
         if(error == 4014)
           {
            Print("授权校验未生效：校验域名未加入 MT5 白名单。请在「工具→选项→EA交易」勾选允许 WebRequest 请求以下 URL 并添加 https://hangyejiadao.vip");
            if(!m_whitelistAlerted)
              {
               m_whitelistAlerted = true;
               Alert("SuperEa 授权校验未生效：请在 MT5「工具→选项→EA交易」中允许 WebRequest 请求 https://hangyejiadao.vip，否则 EA 无法校验授权。");
              }
           }
         else
           {
            PrintFormat("授权校验请求失败，错误码=%d；网络异常时 EA 继续运行，稍后重试", error);
           }
         return false;
        }
      if(status != 200)
        {
         PrintFormat("授权校验服务返回 HTTP %d；EA 继续运行，稍后重试", status);
         return false;
        }

      string body = CharArrayToString(result, 0, WHOLE_ARRAY, CP_UTF8);
      if(StringFind(body, "\"Success\":true") >= 0)
        {
         datetime expireDay = ParseExpireDay(body);
         if(expireDay <= 0)
           {
            Print("授权校验答复成功但未解析出到期日，按未确认处理，EA 继续运行");
            return false;
           }
         m_expireDay = expireDay;
         m_state = LIC_STATE_UNKNOWN;
         SaveCache();
         PrintFormat("授权校验完成：账号=%s，到期日=%s", account, TimeToString(m_expireDay, TIME_DATE));
         return true;
        }
      if(StringFind(body, "\"Success\":false") >= 0)
        {
         m_state = LIC_STATE_UNBOUND;
         SaveCache();
         PrintFormat("授权校验未通过：账号=%s 未绑定有效授权", account);
         return true;
        }
      Print("授权校验答复内容无法识别，按未确认处理，EA 继续运行");
      return false;
     }

   /// @brief 免费期提示：本次运行只弹一次窗，日志每次评估都可查。
   void NotifyGrace()
     {
      long remainingDays = ((long)m_expireDay - (long)BeijingToday()) / 86400;
      long graceLeft = remainingDays + m_graceDays;
      string tail = graceLeft > 0
                    ? StringFormat("免费期含今天还剩 %d 天", (int)graceLeft)
                    : "今天是免费期最后一天";
      string message = StringFormat("SuperEa 授权已过期（到期日 %s），%s，超期将自动停止运行，请及时续期。",
                                    TimeToString(m_expireDay, TIME_DATE), tail);
      Print(message);
      if(!m_graceAlerted)
        {
         m_graceAlerted = true;
         Alert(message);
        }
     }

   /// @brief 停机统一出口：弹窗说明原因并记录日志（只执行一次）。
   /// @param reason 停机原因（写入弹窗与日志）。
   void StopWithAlert(const string reason)
     {
      if(m_stopped)
         return;
      m_stopped = true;
      string message = "SuperEa 已停止运行：" + reason;
      Print(message);
      Alert(message);
     }

public:
   /// @brief 构造校验器并初始化为未知状态（须再调用 Configure 注入配置）。
   CLicenseChecker()
     {
      m_url = "";
      m_appKey = "";
      m_checkHours = 6;
      m_graceDays = 3;
      m_state = LIC_STATE_UNKNOWN;
      m_expireDay = 0;
      m_nextCheckAt = 0;
      m_graceAlerted = false;
      m_whitelistAlerted = false;
      m_stopped = false;
     }

   /// @brief 注入校验配置并读回本账号的缓存状态。
   /// @param url 校验接口完整地址。
   /// @param appKey 应用 AppKey，可空。
   /// @param checkHours 联网复查间隔（小时），非正数时按 6 小时。
   /// @param graceDays 过期后免费天数，负数时按 3 天。
   void Configure(const string url, const string appKey, const int checkHours, const int graceDays)
     {
      m_url = url;
      m_appKey = appKey;
      m_checkHours = checkHours > 0 ? checkHours : 6;
      m_graceDays = graceDays >= 0 ? graceDays : 3;
      LoadCache();
     }

   /// @brief EA 初始化时调用：联网校验一次并按缓存评估；明确未绑定或已超期时弹窗并返回 false。
   /// @return true 表示 EA 可继续运行；false 表示应中止初始化（EA 不加载）。
   bool CheckOnInit()
     {
      bool authoritative = DoHttpCheck();
      m_nextCheckAt = TimeGMT() + (authoritative ? m_checkHours * 3600 : 300);
      int state = EvaluateCached();
      if(state == LIC_STATE_UNBOUND)
        {
         StopWithAlert("当前交易账号未绑定授权，请在博客后台「授权管理」为该账号绑定授权码后续期或绑定后再加载 EA。");
         return false;
        }
      if(state == LIC_STATE_LOCKED)
        {
         StopWithAlert("授权已过期且免费期已结束，请续期后重新加载 EA。");
         return false;
        }
      if(state == LIC_STATE_GRACE)
         NotifyGrace();
      return true;
     }

   /// @brief EA 定时器中调用：到点联网复查，其余时间按缓存到期日评估；跨过停机线立即弹窗并卸载 EA。
   void OnTimerTick()
     {
      if(m_stopped)
         return;
      if(TimeGMT() >= m_nextCheckAt)
        {
         bool authoritative = DoHttpCheck();
         m_nextCheckAt = TimeGMT() + (authoritative ? m_checkHours * 3600 : 300);
        }
      int state = EvaluateCached();
      if(state == LIC_STATE_UNBOUND)
        {
         StopWithAlert("当前交易账号未绑定授权，请在博客后台「授权管理」为该账号绑定授权码。");
         ExpertRemove();
         return;
        }
      if(state == LIC_STATE_LOCKED)
        {
         StopWithAlert("授权已过期且免费期已结束，请续期后重新加载 EA。");
         ExpertRemove();
         return;
        }
      if(state == LIC_STATE_GRACE)
         NotifyGrace();
     }
  };

#endif
