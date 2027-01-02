# -*- coding: utf-8 -*-
"""
大模型自动交易(应用服务,迁移自 .NET AutoTrade 体系):

  - 配置体系:直连旧库 AutoTradeConfigs / AutoTradeRunLogs 两表
    (EF 架构,字段与 .NET 实体一一对应;Lot 等 decimal 列在 SQLite
    里是 TEXT,按 .NET 的不变文化文本读写),老配置直接可见可编辑;
  - 因子层:技术因子复用 factors.factor_panel(与老 AutoTradeFactors
    同一套因子取舍),基本面面板复用 gold_dashboard 的 FRED 拉取与
    逐序列降级,文本格式按老 FundamentalFactors 面板复刻;
  - 运行链路:调度 tick 按配置周期触发一轮(租约防重叠、连续失败
    3 轮自动暂停,与老口径一致);一轮 = 网关报价/账户/持仓 + 各周期
    K 线组装上下文 → 绑定 Skill 的大模型出决策 JSON → 确定性风控
    (置信度阈值、同品种已有持仓、止盈止损方向校验) → 执行;
  - 安全口径:默认只发信号不下单——OPENORDERS_TRADE_ENABLED != "1"
    时,过风控的决策只写入信号台账(signals,source=autotrade:<id>)
    并在运行记录里标 outcome=signal;开关开启后才经 EA 通道下单
    (EaOrderService 内部再过 MT5 账号对账闸门),不新开任何绕过
    闸门的路径。手动 run-now 同样受此口径约束。
  - 模型调用是无工具的一次性补全(同老引擎:决策轮不提供工具);
    muse2api 不支持 tool_calls 在这里不构成降级,老引擎本就禁用。

与老系统的已知差异(详见 BATCH4_NOTES.md):数据源由 MCP 改为
MT5 网关直连;调度由 TickerQ Cron 改为宿主调度循环 tick(周期档位
与 cron 边界语义不变);TickerId 仅为兼容老表结构而生成,新调度
不依赖它;新系统单用户,配置不再按 UserName 过滤。
"""

from __future__ import annotations

import json
import math
import re
import threading
import time
import uuid
from datetime import datetime, timedelta, timezone
from zoneinfo import ZoneInfo
from decimal import Decimal

from ..domain.cron import next_occurrence
from ..infrastructure import llm_client
from ..infrastructure.persistence import ai_configs, ef, sidecar
from . import factors as factors_svc
from . import signals as signals_svc
from .errors import ServiceError

# 运行周期档位(分钟)与 K 线周期:同老 AutoTradeMath 的允许列表。
ALLOWED_CYCLE_MINUTES = (5, 15, 30, 60, 120, 240, 360, 720, 1440)
ALLOWED_TIMEFRAMES = ("M1", "M5", "M15", "M30", "H1", "H4", "D1", "W1")

# 周期代码 -> 网关用的 MT5 周期枚举值(与 mt5_gateway._TF_NAMES 对齐)。
_TF_CONST = {"M1": 1, "M5": 5, "M15": 15, "M30": 30, "H1": 16385,
             "H4": 16388, "D1": 16408, "W1": 32769}

_MAX_CONSECUTIVE_FAILURES = 3   # 同老引擎:连续失败 3 轮自动暂停
_MAX_CONTEXT_BARS = 40          # 上下文里最多附带的 K 线根数(同老)
_BARS_WINDOW = 320              # 每周期拉取根数(因子长窗口需要,同老)
_LEASE_MINUTES = 5              # 运行租约过期时间(同老)
_MIN_PANEL_BARS = 60            # 因子面板最低根数(同老 AutoTradeFactors)

_TIME_FORMAT = "%Y-%m-%d %H:%M:%S"
_LOCAL_TZ = datetime.now().astimezone().tzinfo

# 执行方式:direct=直接交易(默认,现有行为)/approval=发审批。
# 主库 AutoTradeConfigs 不改表,存 sidecar 设置
# autotrade_execution_modes(JSON,键为配置 id 字符串);
# 无记录的老配置一律 direct,语义不变。
EXECUTION_MODES = ("direct", "approval")
_MODES_KEY = "autotrade_execution_modes"


def _execution_modes() -> dict:
    try:
        data = json.loads(sidecar.get_setting(_MODES_KEY, "{}"))
    except ValueError:
        data = {}
    return data if isinstance(data, dict) else {}


def execution_mode_of(config_id) -> str:
    mode = _execution_modes().get(str(config_id), "direct")
    return mode if mode in EXECUTION_MODES else "direct"


def _save_execution_mode(config_id, mode: str) -> None:
    data = _execution_modes()
    if mode == "approval":
        data[str(config_id)] = "approval"
    else:
        data.pop(str(config_id), None)
    sidecar.set_setting(_MODES_KEY, json.dumps(data, ensure_ascii=False))


# 交易时段:每配置一份,存 sidecar autotrade_trading_sessions
# (JSON,键为配置 id 字符串),主库不改表。enabled=False(老配置
# 默认)表示全天可跑,语义不变;启用后调度只在所选星期与时间窗
# 内触发,窗外不调用大模型、不记失败、不更新 LastRunUtc——到期
# 状态保留,时段一开立即补跑一轮。手动「立即运行」不受时段
# 限制(与忽略启用/自动暂停的既有口径一致)。
SESSION_TIMEZONES = ("Asia/Shanghai", "UTC", "Europe/London",
                     "America/New_York")
_SESSIONS_KEY = "autotrade_trading_sessions"
_MAX_SESSION_WINDOWS = 6


def default_trading_session() -> dict:
    return {"enabled": False, "timezone": "Asia/Shanghai",
            "weekdays": [1, 2, 3, 4, 5],
            "windows": [{"start": "09:00", "end": "23:00"}]}


def _parse_hhmm(text) -> int | None:
    m = re.fullmatch(r"([01]\d|2[0-3]):([0-5]\d)",
                     str(text or "").strip())
    if not m:
        return None
    return int(m.group(1)) * 60 + int(m.group(2))


def normalize_trading_session(raw) -> dict:
    """校验并规范化交易时段;非法输入抛 ServiceError(中文)。"""
    if raw is None:
        return default_trading_session()
    if not isinstance(raw, dict):
        raise ServiceError("交易时段配置格式不正确。", 400)
    enabled = bool(raw.get("enabled"))
    tz_name = str(raw.get("timezone") or "Asia/Shanghai").strip()
    if tz_name not in SESSION_TIMEZONES:
        raise ServiceError(
            "交易时段时区只能选择 Asia/Shanghai、UTC、"
            "Europe/London 或 America/New_York。", 400)
    weekdays_raw = raw.get("weekdays")
    if weekdays_raw is None:
        weekdays = [1, 2, 3, 4, 5]
    else:
        try:
            weekdays = sorted({int(d) for d in weekdays_raw})
        except (TypeError, ValueError):
            weekdays = []
        if not weekdays or any(d < 1 or d > 7 for d in weekdays):
            raise ServiceError(
                "交易时段至少选择一个星期几（周一到周日）。", 400)
    windows_raw = raw.get("windows")
    if windows_raw is None:
        windows = [{"start": "09:00", "end": "23:00"}]
    else:
        if not isinstance(windows_raw, list) or \
                not 1 <= len(windows_raw) <= _MAX_SESSION_WINDOWS:
            raise ServiceError(
                f"交易时段需要 1 到 {_MAX_SESSION_WINDOWS} 个时间窗。",
                400)
        windows = []
        for item in windows_raw:
            if not isinstance(item, dict):
                raise ServiceError("交易时段时间窗格式不正确。", 400)
            start = str(item.get("start") or "").strip()
            end = str(item.get("end") or "").strip()
            start_min = _parse_hhmm(start)
            end_min = _parse_hhmm(end)
            if start_min is None or end_min is None:
                raise ServiceError(
                    "交易时段时间须为 HH:MM 格式（如 09:00）。", 400)
            if start_min == end_min:
                raise ServiceError(
                    "交易时段的开始与结束时间不能相同；"
                    "全天运行请关闭交易时段限制。", 400)
            windows.append({"start": start, "end": end})
    return {"enabled": enabled, "timezone": tz_name,
            "weekdays": weekdays, "windows": windows}


def session_allows(session: dict, moment_utc: datetime) -> bool:
    """moment_utc(带时区)是否落在交易时段内。结束时刻不含;
    跨午夜窗(如 22:00-02:00)按开始日归属星期。"""
    if not session or not session.get("enabled"):
        return True
    try:
        tz = ZoneInfo(session.get("timezone") or "Asia/Shanghai")
    except Exception:
        tz = ZoneInfo("Asia/Shanghai")
    local = moment_utc.astimezone(tz)
    minute = local.hour * 60 + local.minute
    weekday = local.isoweekday()
    prev_weekday = 7 if weekday == 1 else weekday - 1
    weekdays = set(session.get("weekdays") or [])
    for window in session.get("windows") or []:
        start = _parse_hhmm(window.get("start"))
        end = _parse_hhmm(window.get("end"))
        if start is None or end is None or start == end:
            continue
        if start < end:
            if weekday in weekdays and start <= minute < end:
                return True
        else:
            if weekday in weekdays and minute >= start:
                return True
            if prev_weekday in weekdays and minute < end:
                return True
    return False


def _trading_sessions() -> dict:
    try:
        data = json.loads(sidecar.get_setting(_SESSIONS_KEY, "{}"))
    except ValueError:
        data = {}
    return data if isinstance(data, dict) else {}


def trading_session_of(config_id) -> dict:
    raw = _trading_sessions().get(str(config_id))
    try:
        return normalize_trading_session(raw)
    except ServiceError:
        return default_trading_session()


def _save_trading_session(config_id, session: dict) -> None:
    data = _trading_sessions()
    if session and session.get("enabled"):
        data[str(config_id)] = session
    else:
        # 未启用不落记录,老配置语义不变;但保留用户填过的
        # 时区/星期/时间窗,下次打开编辑时还在。
        if session and session != default_trading_session():
            data[str(config_id)] = session
        else:
            data.pop(str(config_id), None)
    sidecar.set_setting(_SESSIONS_KEY,
                        json.dumps(data, ensure_ascii=False))


# ---------------- 纯计算(移植老 AutoTradeMath) ----------------

def to_cron_expression(cycle_minutes: int) -> str | None:
    """运行周期分钟数 -> 五段 cron(同老 ToCronExpression)。"""
    return {
        5: "*/5 * * * *", 15: "*/15 * * * *", 30: "*/30 * * * *",
        60: "0 * * * *", 120: "0 */2 * * *", 240: "0 */4 * * *",
        360: "0 */6 * * *", 720: "0 */12 * * *", 1440: "0 0 * * *",
    }.get(cycle_minutes)


def normalize_timeframes(selected) -> list[str]:
    """规范化 K 线周期选择;含非法值或为空时返回空(校验不通过)。"""
    if not selected:
        return []
    chosen = set()
    for item in selected:
        code = str(item or "").strip().upper()
        if code not in ALLOWED_TIMEFRAMES:
            return []
        chosen.add(code)
    if not chosen:
        return []
    return [tf for tf in ALLOWED_TIMEFRAMES if tf in chosen]


def parse_timeframes(json_text) -> list[str]:
    """解析配置里保存的周期 JSON;缺失/损坏时回退为仅 H1(同老)。"""
    if not json_text or not str(json_text).strip():
        return ["H1"]
    try:
        parsed = json.loads(json_text)
    except (ValueError, TypeError):
        return ["H1"]
    normalized = normalize_timeframes(parsed)
    return normalized if normalized else ["H1"]


def compute_prices(is_buy: bool, bid: float, ask: float,
                   stop_loss_distance: float,
                   take_profit_distance: float):
    """按报价与止盈止损距离推导 (入场参考价, 止损价, 止盈价)。"""
    entry = ask if is_buy else bid
    stop_loss = entry - stop_loss_distance if is_buy \
        else entry + stop_loss_distance
    take_profit = 0.0
    if take_profit_distance > 0:
        take_profit = entry + take_profit_distance if is_buy \
            else entry - take_profit_distance
    return entry, stop_loss, take_profit


def parse_decision(raw_output):
    """从模型原始输出提取决策 JSON(容忍围栏与前后缀文字,同老)。"""
    if not raw_output or not str(raw_output).strip():
        return None
    text = str(raw_output)
    start, end = text.find("{"), text.rfind("}")
    if start < 0 or end <= start:
        return None
    try:
        root = json.loads(text[start:end + 1])
    except ValueError:
        return None
    if not isinstance(root, dict):
        return None
    action = str(root.get("action") or "").strip().lower()
    if action not in ("buy", "sell", "hold"):
        return None
    confidence = root.get("confidence")
    confidence = float(confidence) if isinstance(
        confidence, (int, float)) and not isinstance(
        confidence, bool) else 0.0
    confidence = max(0.0, min(1.0, confidence))
    reason = str(root.get("reason") or "").strip()[:500]
    return {"action": action, "confidence": confidence,
            "reason": reason}


# ---------------- 因子面板文本 ----------------

def _fmt_pct(value) -> str:
    return "不可用" if value is None else f"{value:+.2f}%"


def _fmt_num(value, digits: int = 2) -> str:
    return "不可用" if value is None else f"{value:.{digits}f}"


def factor_panel_text(timeframe: str, bars: list[dict]) -> str | None:
    """多因子面板文本(格式复刻老 AutoTradeFactors.BuildPanelText,
    数值来自现有 factors.factor_panel;不足 60 根时返回 None)。"""
    if len(bars) < _MIN_PANEL_BARS:
        return None
    panel = factors_svc.factor_panel(bars)
    above = panel.get("macd_above_zero")
    zero_text = "不可用" if above is None else ("上方" if above else "下方")
    atr_pct = panel.get("atr14_pct")
    lines = [
        f"多因子面板（{timeframe}，由系统按 K 线计算）：",
        f"动量：ROC24={_fmt_pct(panel.get('roc24_pct'))}；"
        f"ROC168={_fmt_pct(panel.get('roc168_pct'))}",
        f"趋势背景：MA200={_fmt_num(panel.get('ma200'))}；"
        f"价格偏离={_fmt_pct(panel.get('dev_ma200_pct'))}；"
        f"regime={panel.get('regime') or 'unknown'}",
        f"波动：ATR14={_fmt_num(panel.get('atr14'))}（占现价 "
        f"{'不可用' if atr_pct is None else format(atr_pct, '.3f') + '%'}）",
        f"背景读数：RSI14={_fmt_num(panel.get('rsi14'), 1)}"
        "（仅作背景，不得单独定方向）；"
        f"MACD 主线={_fmt_num(panel.get('macd_main'), 3)}；"
        f"信号线={_fmt_num(panel.get('macd_signal'), 3)}；"
        f"零轴位置={zero_text}",
        f"区间：近 50 根最高={_fmt_num(panel.get('swing_high_50'))}；"
        f"最低={_fmt_num(panel.get('swing_low_50'))}",
    ]
    return "\n".join(lines)


# ---------------- 基本面面板文本 ----------------

_fred_cache: dict = {"at": 0.0, "text": None}
_fred_lock = threading.Lock()
_FRED_CACHE_SECONDS = 1800  # 30 分钟(同老 FundamentalFactors)


def _fred_points(fred: dict, series_id: str):
    return fred.get(series_id) or []


def fundamentals_text() -> str:
    """基本面因子面板文本(复刻老 FundamentalFactors 面板格式;
    数据复用 gold_dashboard 的 FRED 拉取与逐序列降级,30 分钟缓存;
    整体不可用时返回降级说明,不抛异常)。"""
    now = time.time()
    if _fred_cache["text"] is not None \
            and now - _fred_cache["at"] < _FRED_CACHE_SECONDS:
        return _fred_cache["text"]
    with _fred_lock:
        if _fred_cache["text"] is not None \
                and time.time() - _fred_cache["at"] < _FRED_CACHE_SECONDS:
            return _fred_cache["text"]
        try:
            from . import gold_dashboard as gold_svc
            fred = gold_svc.load_fred()
            cosd = (datetime.now(timezone.utc)
                    - timedelta(days=900)).strftime("%Y-%m-%d")
            _sid, cpi_points = gold_svc._fetch_fred_series(
                "CPIAUCSL", cosd)
            if cpi_points:
                fred["CPIAUCSL"] = cpi_points
        except Exception:
            return ("（基本面因子不可用：读取失败，本轮仅凭技术面与"
                    "持仓决策。）")
        if not any(_fred_points(fred, sid) for sid in
                   ("DFII10", "DGS10", "DTWEXBGS", "VIXCLS", "CPIAUCSL")):
            return _fred_cache["text"] or (
                "（基本面因子不可用：FRED 数据源暂时无法访问，"
                "本轮仅凭技术面与持仓决策。）")
        text = _build_fundamentals_text(fred)
        _fred_cache.update({"at": time.time(), "text": text})
        return text


def _yield_line(fred: dict, series_id: str, label: str) -> str:
    points = _fred_points(fred, series_id)
    if not points:
        return f"{label}：不可用"
    date, value = points[-1]
    change = "不可用"
    if len(points) > 20:
        change = f"{(value - points[-21][1]) * 100:+.0f}bp"
    return f"{label}：{value:.2f}%（{date}），近 20 期 {change}"


def _build_fundamentals_text(fred: dict) -> str:
    lines = ["基本面因子（数据来源 FRED，读数标注数据日期；"
             "实际利率与美元是黄金的核心驱动）："]
    lines.append(_yield_line(fred, "DFII10", "实际利率"))
    lines.append(_yield_line(fred, "DGS10", "名义利率"))
    points = _fred_points(fred, "DTWEXBGS")
    if not points:
        lines.append("美元：不可用")
    else:
        date, value = points[-1]
        change = "不可用"
        if len(points) > 20 and points[-21][1] > 0:
            change = f"{(value / points[-21][1] - 1.0) * 100:+.2f}%"
        lines.append(f"美元：广义美元指数 {value:.2f}（{date}），"
                     f"近 20 期 {change}")
    points = _fred_points(fred, "VIXCLS")
    if not points:
        lines.append("风险情绪：不可用")
    else:
        date, value = points[-1]
        change = "不可用"
        if len(points) > 5:
            change = f"{value - points[-6][1]:+.2f}"
        lines.append(f"风险情绪：VIX {value:.2f}（{date}），"
                     f"近 5 期 {change}")
    points = _fred_points(fred, "CPIAUCSL")
    if len(points) <= 12 or points[-13][1] <= 0:
        lines.append("通胀：不可用")
    else:
        date, value = points[-1]
        yoy = (value / points[-13][1] - 1.0) * 100.0
        lines.append(f"通胀：CPI 同比 {yoy:+.2f}%"
                     f"（数据月 {str(date)[:7]}）")
    return "\n".join(lines)


# ---------------- 通用小工具 ----------------

def _dec_text(value: float) -> str:
    """decimal 列的 TEXT 写法:与 .NET decimal 的不变文化文本对齐
    (0.01 -> '0.01',5 -> '5',0 -> '0')。"""
    return format(Decimal(str(value)).normalize(), "f")


def _dec_value(raw) -> float:
    try:
        return float(raw)
    except (TypeError, ValueError):
        return 0.0


def _limit(value: str, maximum: int) -> str:
    suffix = "\n（内容过长，已截断。）"
    if len(value) <= maximum:
        return value
    return value[:maximum - len(suffix)] + suffix


def _utc_local_text(value) -> str | None:
    moment = ef.parse_dt(value)
    if moment is None:
        return None
    return moment.astimezone(_LOCAL_TZ).strftime(_TIME_FORMAT)


def _fmt_price(value: float) -> str:
    text = f"{value:.5f}"
    if "." in text:
        text = text.rstrip("0").rstrip(".")
    return text or "0"


_LOG_SKILL_HEADER = "=== 使用的 Skill ==="
_LOG_SYSTEM_HEADER = "=== System 提示词（Skill 内容 + 方向约束） ==="
_LOG_USER_HEADER = "=== User 上下文（行情、因子、基本面与持仓） ==="


def _format_log_context(skill: dict, provider: dict, model_name: str,
                        instruction: str, user_context: str) -> str:
    """将本次调用的 Skill、模型、System 提示词与 User 上下文按固定分段拼装入库。"""
    skill_name = (skill.get("name") or "").strip()
    skill_id = skill.get("id")
    provider_name = (provider.get("name") or "").strip()
    model_line = (f"{provider_name} / {model_name}"
                  if provider_name else model_name)
    return (
        f"{_LOG_SKILL_HEADER}\n"
        f"名称：{skill_name} (ID: {skill_id})\n"
        f"模型：{model_line}\n\n"
        f"{_LOG_SYSTEM_HEADER}\n"
        f"{instruction}\n\n"
        f"{_LOG_USER_HEADER}\n"
        f"{user_context}"
    )


def _parse_log_context(raw: str) -> dict:
    """拆解 ContextText 中的 Skill 信息、System 提示词与 User 上下文，兼容旧日志。"""
    text = raw or ""
    if not text.startswith(_LOG_SKILL_HEADER):
        return {
            "skill_name": "",
            "skill_id": None,
            "model_info": "",
            "system_prompt": "",
            "user_context": text,
        }
    skill_name = ""
    skill_id = None
    model_info = ""
    system_prompt = ""
    user_context = ""

    sys_marker = f"\n\n{_LOG_SYSTEM_HEADER}\n"
    user_marker = f"\n\n{_LOG_USER_HEADER}\n"
    sys_idx = text.find(sys_marker)
    user_idx = text.find(user_marker, sys_idx + len(sys_marker)
                         if sys_idx >= 0 else 0)

    header_block = text[:sys_idx] if sys_idx >= 0 else text
    for line in header_block.splitlines()[1:]:
        if line.startswith("名称："):
            val = line[len("名称："):].strip()
            m = re.match(r"^(.*)\s+\(ID:\s*(\d+)\)$", val)
            if m:
                skill_name = m.group(1).strip()
                skill_id = int(m.group(2))
            else:
                skill_name = val
        elif line.startswith("模型："):
            model_info = line[len("模型："):].strip()

    if sys_idx >= 0:
        sys_start = sys_idx + len(sys_marker)
        if user_idx >= 0:
            system_prompt = text[sys_start:user_idx]
            user_context = text[user_idx + len(user_marker):]
        else:
            system_prompt = text[sys_start:]
    return {
        "skill_name": skill_name,
        "skill_id": skill_id,
        "model_info": model_info,
        "system_prompt": system_prompt,
        "user_context": user_context,
    }


# ---------------- 配置服务 + 引擎 ----------------

class AutoTradeLlmService:
    """配置 CRUD 与一轮决策引擎。宿主注入:

    - gateway_factory(symbol):返回 MT5 网关,不可用抛 ServiceError;
    - ea_send(request):经 EA 通道发送(内部过对账闸门),失败抛
      ServiceError(409 表示被对账闸门拦截、请求未发出);
    - trade_enabled_fn():OPENORDERS_TRADE_ENABLED 是否开启;
    - license_ok_fn():授权闸门是否放行(调度触发用,同老 Jobs);
    - notify_fn(text):微信+邮件通知(失败内部吞掉);
    - record_writer(conn, ...):写 TradeOrderRecords 留档,返回编号;
    - direction_validator(is_buy, symbol, sl, tp, bid, ask):
      市价单方向校验(复用表现层既有校验),返回错误文本或 None;
    - log(message, level):应用日志。
    """

    def __init__(self, connect, gateway_factory, ea_send,
                 trade_enabled_fn, license_ok_fn, notify_fn,
                 record_writer, direction_validator, log,
                 approval_creator=None):
        self._connect = connect
        self._gateway_factory = gateway_factory
        self._ea_send = ea_send
        self._trade_enabled_fn = trade_enabled_fn
        self._license_ok_fn = license_ok_fn
        self._notify_fn = notify_fn
        self._record_writer = record_writer
        self._direction_validator = direction_validator
        self._log = log
        # approval_creator(**kwargs)->dict|None:发审批模式生成
        # 待审批单(复用 TradeApprovalService.create_from_autotrade);
        # 未注入时发审批配置按失败记录,绝不退化为直接下单。
        self._approval_creator = approval_creator

    # ---------- DTO ----------

    def _config_public(self, conn, row) -> dict:
        names = {}
        for provider in ai_configs.list_providers(conn):
            names[provider["id"]] = provider["name"]
        for skill in ai_configs.list_skills(conn):
            names[skill["id"]] = skill["name"]
        return self._config_public_with_names(row, names)

    def _config_public_with_names(self, row, names: dict) -> dict:
        session = trading_session_of(row["Id"])
        in_session = session_allows(session, ef.utc_now())
        next_run = None
        if row["Enabled"] and not row["AutoPaused"]:
            cron = to_cron_expression(row["CycleMinutes"])
            if cron:
                nxt = next_occurrence(cron, ef.utc_now(), "UTC")
                # 跳过时段外(周末/夜里)的周期点,下次运行
                # 显示真正会触发的那一轮;上限防死循环。
                for _ in range(3000):
                    if nxt is None or session_allows(session, nxt):
                        break
                    nxt = next_occurrence(cron, nxt, "UTC")
                if nxt is not None and session_allows(session, nxt):
                    next_run = nxt.astimezone(_LOCAL_TZ).strftime(
                        _TIME_FORMAT)
        return {
            "id": row["Id"], "name": row["Name"],
            "enabled": 1 if row["Enabled"] else 0,
            "symbol": row["Symbol"],
            "provider_id": row["ProviderId"],
            "provider_name": names.get(row["ProviderId"], ""),
            "model_name": row["ModelName"] or "",
            "skill_id": row["SkillId"],
            "skill_name": names.get(row["SkillId"], ""),
            "cycle_minutes": row["CycleMinutes"],
            "timeframes": parse_timeframes(row["TimeframesJson"]),
            "lot": _dec_value(row["Lot"]),
            "stop_loss_distance": _dec_value(row["StopLossDistance"]),
            "take_profit_distance": _dec_value(
                row["TakeProfitDistance"]),
            "confidence_threshold": row["ConfidenceThreshold"],
            "execution_mode": execution_mode_of(row["Id"]),
            "trading_session": session,
            "in_trading_session": in_session,
            "status": row["Status"] or "idle",
            "auto_paused": 1 if row["AutoPaused"] else 0,
            "consecutive_failures": row["ConsecutiveFailures"],
            "last_run_at": _utc_local_text(row["LastRunUtc"]),
            "last_finished_at": _utc_local_text(
                row["LastFinishedUtc"]),
            "next_run_at": next_run,
            "created_at": _utc_local_text(row["CreatedUtc"]),
            "updated_at": _utc_local_text(row["UpdatedUtc"]),
        }

    @staticmethod
    def _log_public(row, config_name: str) -> dict:
        raw_context = row["ContextText"] or ""
        parsed = _parse_log_context(raw_context)
        return {
            "id": row["Id"], "config_id": row["ConfigId"],
            "config_name": config_name,
            "started_at": _utc_local_text(row["StartedUtc"]),
            "finished_at": _utc_local_text(row["FinishedUtc"]),
            "outcome": row["Outcome"], "action": row["Action"],
            "confidence": row["Confidence"],
            "reason": row["Reason"] or "",
            "skill_name": parsed["skill_name"],
            "skill_id": parsed["skill_id"],
            "model_info": parsed["model_info"],
            "system_prompt": parsed["system_prompt"],
            "user_context": parsed["user_context"],
            "context_text": raw_context,
            "model_output": row["ModelOutput"] or "",
            "risk_note": row["RiskNote"] or "",
            "ea_request": row["EaRequest"],
            "ea_response": row["EaResponse"],
            "trade_order_record_id": row["TradeOrderRecordId"],
            "error": row["Error"],
        }

    # ---------- CRUD ----------

    def list_configs(self) -> list[dict]:
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT * FROM AutoTradeConfigs ORDER BY Name"
            ).fetchall()
            names = {}
            for provider in ai_configs.list_providers(conn):
                names[provider["id"]] = provider["name"]
            for skill in ai_configs.list_skills(conn):
                names[skill["id"]] = skill["name"]
            return [self._config_public_with_names(r, names)
                    for r in rows]
        finally:
            conn.close()

    def get_options(self) -> dict:
        """表单候选项:供应方(含默认模型与可选模型)+ 已启用 Skill
        (同老 GetOptions 口径)。"""
        conn = self._connect()
        try:
            providers = [{
                "id": p["id"], "name": p["name"],
                "default_model": p["model"] or "",
                "models": p["models"],
            } for p in ai_configs.list_providers(conn)]
            skills = [{"id": s["id"], "name": s["name"]}
                      for s in ai_configs.list_skills(conn)
                      if s["enabled"]]
            return {"providers": providers, "skills": skills}
        finally:
            conn.close()

    def _validate(self, conn, payload: dict, exclude_id) -> dict:
        """校验并规范化表单输入(同老 ValidateAsync,消息为中文)。"""
        def pick(key, default=None):
            return payload.get(key, default)

        name = str(pick("name", "") or "").strip()
        if not 1 <= len(name) <= 100:
            raise ServiceError("配置名称长度需要在 1 到 100 个字符之间。", 400)
        if exclude_id is not None:
            row = conn.execute(
                "SELECT Id FROM AutoTradeConfigs WHERE Name=?"
                " AND Id<>?", (name, exclude_id)).fetchone()
        else:
            row = conn.execute(
                "SELECT Id FROM AutoTradeConfigs WHERE Name=?",
                (name,)).fetchone()
        if row is not None:
            raise ServiceError(f"已存在同名配置「{name}」，请换一个名称。", 400)
        symbol = str(pick("symbol", "") or "").strip()
        if not 1 <= len(symbol) <= 32:
            raise ServiceError("交易品种不能为空且不能超过 32 个字符。", 400)
        provider_id = pick("provider_id")
        provider = ai_configs.get_provider(conn, int(provider_id)) \
            if provider_id else None
        if provider is None:
            raise ServiceError("所选大模型配置不存在，请刷新页面后重新选择。", 400)
        model_name = str(pick("model_name", "") or "").strip()
        if model_name and model_name.lower() != (
                provider["model"] or "").lower() and model_name not in \
                provider["models"]:
            raise ServiceError("所选模型不属于该大模型配置，请刷新页面后重新选择。", 400)
        skill_id = pick("skill_id")
        skill = ai_configs.get_skill(conn, int(skill_id)) \
            if skill_id else None
        if skill is None or not skill["enabled"]:
            raise ServiceError("所选 Skill 不存在或已停用，请刷新页面后重新选择。", 400)
        try:
            cycle = int(pick("cycle_minutes", 60))
        except (TypeError, ValueError):
            cycle = -1
        if to_cron_expression(cycle) is None:
            raise ServiceError(
                "运行周期只能选择预设档位（5、15、30、60、120、240、360、720、1440 分钟）。", 400)
        timeframes = normalize_timeframes(pick("timeframes", ["H1"]))
        if not timeframes:
            raise ServiceError(
                "K 线数据周期至少选择一个，且只能取 M1、M5、M15、M30、H1、H4、D1、W1。", 400)
        lot = float(pick("lot", 0.01) or 0)
        if lot <= 0 or lot > 10:
            raise ServiceError("仓位大小（手数）需要在 0 到 10 之间。", 400)
        stop_loss = float(pick("stop_loss_distance", 5) or 0)
        if stop_loss <= 0 or stop_loss > 100000:
            raise ServiceError("止损距离必须大于 0（价格单位）。", 400)
        take_profit = float(pick("take_profit_distance", 0) or 0)
        if take_profit < 0 or take_profit > 100000:
            raise ServiceError("止盈距离不能小于 0（价格单位）；0 表示不设置止盈。", 400)
        execution_mode = str(pick("execution_mode", "direct")
                             or "direct").strip().lower()
        if execution_mode not in EXECUTION_MODES:
            raise ServiceError(
                "执行方式只能是 direct（直接交易）或 approval（发审批）。",
                400)
        if "trading_session" in payload:
            trading_session = normalize_trading_session(
                pick("trading_session"))
        elif exclude_id is not None:
            # 旧客户端/MCP 更新未带时段字段时保留已有配置,
            # 不悄悄清掉用户设好的交易时段。
            trading_session = trading_session_of(exclude_id)
        else:
            trading_session = default_trading_session()
        threshold = float(pick("confidence_threshold", 0.6))
        if math.isnan(threshold) or threshold < 0 or threshold > 1:
            raise ServiceError("置信度阈值需要在 0 到 1 之间。", 400)
        return {
            "name": name, "enabled": 1 if pick("enabled", 0) else 0,
            "symbol": symbol, "provider_id": provider["id"],
            "model_name": model_name, "skill_id": skill["id"],
            "cycle_minutes": int(cycle), "timeframes": timeframes,
            "lot": lot, "stop_loss_distance": stop_loss,
            "take_profit_distance": take_profit,
            "confidence_threshold": threshold,
            "execution_mode": execution_mode,
            "trading_session": trading_session,
        }

    def create_config(self, owner: str, payload: dict) -> dict:
        conn = self._connect()
        try:
            fields = self._validate(conn, payload, None)
            now = ef.utc_text()
            cur = conn.execute(
                "INSERT INTO AutoTradeConfigs (UserName, Name, Enabled,"
                " Symbol, ProviderId, ModelName, SkillId, CycleMinutes,"
                " TimeframesJson, Lot, StopLossDistance,"
                " TakeProfitDistance, ConfidenceThreshold,"
                " StrategyIdsJson, TickerId, Status, LastRunUtc,"
                " LastFinishedUtc, LastExecutionId, ConsecutiveFailures,"
                " AutoPaused, CreatedUtc, UpdatedUtc) VALUES (?, ?, ?,"
                " ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, '[]', ?, 'idle', NULL,"
                " NULL, NULL, 0, 0, ?, ?)",
                (owner or "", fields["name"], fields["enabled"],
                 fields["symbol"], fields["provider_id"],
                 fields["model_name"], fields["skill_id"],
                 fields["cycle_minutes"],
                 json.dumps(fields["timeframes"]),
                 _dec_text(fields["lot"]),
                 _dec_text(fields["stop_loss_distance"]),
                 _dec_text(fields["take_profit_distance"]),
                 fields["confidence_threshold"], str(uuid.uuid4()),
                 now, now))
            conn.commit()
            _save_execution_mode(cur.lastrowid, fields["execution_mode"])
            _save_trading_session(cur.lastrowid,
                                  fields["trading_session"])
            row = conn.execute(
                "SELECT * FROM AutoTradeConfigs WHERE Id=?",
                (cur.lastrowid,)).fetchone()
            return self._config_public(conn, row)
        finally:
            conn.close()

    def update_config(self, config_id: int, payload: dict) -> dict:
        conn = self._connect()
        try:
            exists = conn.execute(
                "SELECT Id FROM AutoTradeConfigs WHERE Id=?",
                (config_id,)).fetchone()
            if exists is None:
                raise ServiceError("配置不存在或没有访问权限。", 404)
            fields = self._validate(conn, payload, config_id)
            conn.execute(
                "UPDATE AutoTradeConfigs SET Name=?, Enabled=?,"
                " Symbol=?, ProviderId=?, ModelName=?, SkillId=?,"
                " CycleMinutes=?, TimeframesJson=?, Lot=?,"
                " StopLossDistance=?, TakeProfitDistance=?,"
                " ConfidenceThreshold=?, AutoPaused=0,"
                " ConsecutiveFailures=0, UpdatedUtc=? WHERE Id=?",
                (fields["name"], fields["enabled"], fields["symbol"],
                 fields["provider_id"], fields["model_name"],
                 fields["skill_id"], fields["cycle_minutes"],
                 json.dumps(fields["timeframes"]),
                 _dec_text(fields["lot"]),
                 _dec_text(fields["stop_loss_distance"]),
                 _dec_text(fields["take_profit_distance"]),
                 fields["confidence_threshold"], ef.utc_text(),
                 config_id))
            conn.commit()
            _save_execution_mode(config_id, fields["execution_mode"])
            _save_trading_session(config_id, fields["trading_session"])
            row = conn.execute(
                "SELECT * FROM AutoTradeConfigs WHERE Id=?",
                (config_id,)).fetchone()
            return self._config_public(conn, row)
        finally:
            conn.close()

    def delete_config(self, config_id: int) -> bool:
        """删除配置(历史运行记录保留,同老 DeleteAsync)。"""
        conn = self._connect()
        try:
            cur = conn.execute(
                "DELETE FROM AutoTradeConfigs WHERE Id=?",
                (config_id,))
            conn.commit()
            if cur.rowcount > 0:
                _save_execution_mode(config_id, "direct")
                _save_trading_session(config_id,
                                      default_trading_session())
            return cur.rowcount > 0
        finally:
            conn.close()

    def resume(self, config_id: int) -> bool:
        """人工恢复自动暂停:清暂停标记与连续失败计数(同老)。"""
        conn = self._connect()
        try:
            cur = conn.execute(
                "UPDATE AutoTradeConfigs SET AutoPaused=0,"
                " ConsecutiveFailures=0, UpdatedUtc=? WHERE Id=?",
                (ef.utc_text(), config_id))
            conn.commit()
            return cur.rowcount > 0
        finally:
            conn.close()

    def config_exists(self, config_id: int) -> bool:
        conn = self._connect()
        try:
            return conn.execute(
                "SELECT Id FROM AutoTradeConfigs WHERE Id=?",
                (config_id,)).fetchone() is not None
        finally:
            conn.close()

    def list_logs(self, config_id: int, page: int,
                  page_size: int) -> dict:
        page = max(1, page)
        page_size = max(1, min(100, page_size))
        conn = self._connect()
        try:
            total = conn.execute(
                "SELECT COUNT(*) AS n FROM AutoTradeRunLogs"
                " WHERE ConfigId=?", (config_id,)).fetchone()["n"]
            rows = conn.execute(
                "SELECT * FROM AutoTradeRunLogs WHERE ConfigId=?"
                " ORDER BY StartedUtc DESC LIMIT ? OFFSET ?",
                (config_id, page_size,
                 (page - 1) * page_size)).fetchall()
            name_row = conn.execute(
                "SELECT Name FROM AutoTradeConfigs WHERE Id=?",
                (config_id,)).fetchone()
            config_name = name_row["Name"] if name_row else ""
            return {"items": [self._log_public(r, config_name)
                              for r in rows], "total": total}
        finally:
            conn.close()

    def latest_log(self, config_id: int) -> dict | None:
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM AutoTradeRunLogs WHERE ConfigId=?"
                " ORDER BY StartedUtc DESC LIMIT 1",
                (config_id,)).fetchone()
            if row is None:
                return None
            name_row = conn.execute(
                "SELECT Name FROM AutoTradeConfigs WHERE Id=?",
                (config_id,)).fetchone()
            return self._log_public(
                row, name_row["Name"] if name_row else "")
        finally:
            conn.close()

    # ---------- 调度 ----------

    def tick(self) -> int:
        """宿主调度循环调用:授权闸门未放行时整轮跳过(同老 Jobs);
        到期的启用配置各起一线程跑一轮(租约防重叠),返回触发数。"""
        try:
            if not self._license_ok_fn():
                return 0
        except Exception:
            return 0
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT Id, CycleMinutes, LastRunUtc, CreatedUtc"
                " FROM AutoTradeConfigs WHERE Enabled=1"
                " AND AutoPaused=0").fetchall()
        finally:
            conn.close()
        now = ef.utc_now()
        due = []
        for row in rows:
            cron = to_cron_expression(row["CycleMinutes"])
            if not cron:
                continue
            base = ef.parse_dt(row["LastRunUtc"]) \
                or ef.parse_dt(row["CreatedUtc"]) or now
            nxt = next_occurrence(cron, base, "UTC")
            if nxt is not None and nxt <= now and session_allows(
                    trading_session_of(row["Id"]), now):
                due.append(row["Id"])
        for config_id in due:
            threading.Thread(
                target=self._run_guarded, args=(config_id,),
                daemon=True).start()
        return len(due)

    def _run_guarded(self, config_id: int) -> None:
        try:
            self.run_once(config_id, str(uuid.uuid4()), manual=False)
        except Exception as e:
            self._log(f"自动交易一轮执行异常，配置={config_id}：{e}",
                      "error")

    def run_now(self, config_id: int) -> bool:
        """页面手动触发一轮(忽略启用与自动暂停,同老 RunManual)。"""
        return self.run_once(config_id, str(uuid.uuid4()), manual=True)

    # ---------- 一轮决策 ----------

    def run_once(self, config_id: int, execution_id: str,
                 manual: bool) -> bool:
        """执行一轮并落库;租约认领失败/被跳过时返回 False(同老)。"""
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM AutoTradeConfigs WHERE Id=?",
                (config_id,)).fetchone()
        finally:
            conn.close()
        if row is None:
            return False
        config = dict(row)
        if not manual and (not config["Enabled"]
                           or config["AutoPaused"]):
            return False
        started = ef.utc_now()
        expired_lease = started - timedelta(minutes=_LEASE_MINUTES)
        conn = self._connect()
        try:
            cur = conn.execute(
                "UPDATE AutoTradeConfigs SET Status='running',"
                " LastRunUtc=?, LastExecutionId=? WHERE Id=?"
                " AND LastExecutionId IS NOT ? AND (Status<>'running'"
                " OR LastRunUtc IS NULL OR LastRunUtc<?)",
                (ef.utc_text(started), execution_id, config_id,
                 execution_id, ef.utc_text(expired_lease)))
            conn.commit()
            if cur.rowcount == 0:
                return False
        finally:
            conn.close()

        log = {"ConfigId": config_id,
               "UserName": config["UserName"] or "",
               "StartedUtc": ef.utc_text(started), "FinishedUtc": None,
               "Outcome": "failed", "Action": None, "Confidence": None,
               "Reason": "", "ContextText": "", "ModelOutput": "",
               "RiskNote": "", "EaRequest": None, "EaResponse": None,
               "TradeOrderRecordId": None, "Error": None}
        try:
            self._execute_cycle(config, log)
        except Exception as e:
            self._log(f"自动交易一轮执行异常，配置={config_id}：{e}",
                      "error")
            log["Outcome"] = "failed"
            log["Error"] = "本轮执行异常，详情见服务日志。"
        failure_counted = log["Outcome"] == "failed"
        finished = ef.utc_now()
        log["FinishedUtc"] = ef.utc_text(finished)
        failures = (config["ConsecutiveFailures"] + 1
                    if failure_counted else 0)
        auto_paused = bool(config["AutoPaused"]) or \
            failures >= _MAX_CONSECUTIVE_FAILURES
        if not manual and auto_paused and not config["AutoPaused"]:
            self._notify(
                f"自动交易「{config['Name']}」已连续失败 {failures} 轮，"
                "已自动暂停调度，请到自动交易页面查看运行日志后恢复。")
        conn = self._connect()
        try:
            conn.execute(
                "UPDATE AutoTradeConfigs SET Status='idle',"
                " LastFinishedUtc=?, ConsecutiveFailures=?,"
                " AutoPaused=? WHERE Id=? AND LastExecutionId=?",
                (ef.utc_text(finished), failures,
                 1 if auto_paused else 0, config_id, execution_id))
            conn.execute(
                "INSERT INTO AutoTradeRunLogs (ConfigId, UserName,"
                " StartedUtc, FinishedUtc, Outcome, Action, Confidence,"
                " Reason, ContextText, ModelOutput, RiskNote, EaRequest,"
                " EaResponse, TradeOrderRecordId, Error) VALUES"
                " (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
                (log["ConfigId"], log["UserName"], log["StartedUtc"],
                 log["FinishedUtc"], log["Outcome"], log["Action"],
                 log["Confidence"], log["Reason"], log["ContextText"],
                 log["ModelOutput"], log["RiskNote"], log["EaRequest"],
                 log["EaResponse"], log["TradeOrderRecordId"],
                 log["Error"]))
            conn.commit()
        finally:
            conn.close()
        return True

    def _notify(self, text: str) -> None:
        try:
            self._notify_fn(text)
        except Exception:
            pass  # 通知失败不影响本轮结果(同老 NotifyAsync)

    def _execute_cycle(self, config: dict, log: dict) -> None:
        """一轮主流程:采集 → 组装 → 决策 → 风控 → 执行/发信号,
        结果全部写入 log(原地填充,同老 ExecuteCycleAsync)。"""
        symbol = config["Symbol"]
        try:
            gw = self._gateway_factory(symbol)
        except ServiceError as e:
            log["Error"] = (f"未能取得 {symbol} 的 MT5 实时报价，"
                            f"本轮作废（未调用模型、未下单）：{e.message}")
            return
        try:
            tick = gw.tick()
        except Exception:
            tick = None
        if not tick or tick.get("bid", 0) <= 0 \
                or tick.get("ask", 0) <= 0:
            log["Error"] = (f"未能取得 {symbol} 的 MT5 实时报价，"
                            "本轮作废（未调用模型、未下单）。"
                            "请确认 MT5 已登录且终端可用。")
            return
        ea_symbol = (getattr(gw, "symbol", "") or "").strip() or symbol
        try:
            account = gw.account()
            positions = gw.positions()
        except Exception as e:
            self._log(f"自动交易读取账户与持仓失败，配置={config['Id']}：{e}",
                      "error")
            log["Error"] = ("未能读取 MT5 账户与持仓，本轮作废"
                            "（未调用模型、未下单）。请确认 MT5 终端可用。")
            return

        timeframes = parse_timeframes(config["TimeframesJson"])
        bars_text, first_panel, first_bar_time = self._load_bars_text(
            gw, config, timeframes)
        try:
            fundamentals = fundamentals_text()
        except Exception:
            fundamentals = ("（基本面因子不可用：读取失败，本轮仅凭"
                            "技术面与持仓决策。）")
        context = self._build_context(
            config, tick, account, positions, bars_text, fundamentals)
        log["ContextText"] = _limit(context, 32000)

        conn = self._connect()
        try:
            provider = ai_configs.get_provider(
                conn, config["ProviderId"])
            skill = ai_configs.get_skill(conn, config["SkillId"])
        finally:
            conn.close()
        if provider is None or skill is None \
                or not (skill["content"] or "").strip():
            log["Error"] = ("绑定的大模型配置或 Skill 已不存在或内容"
                            "为空，本轮作废。请到自动交易页面重新"
                            "保存配置。")
            return
        if provider["api_key"] is None:
            log["Error"] = ("供应方密钥是 .NET 加密存储且新系统无法"
                            "解密，本轮作废。请先在 AI 配置页重新"
                            "保存该供应方。")
            return
        model_name = (config["ModelName"] or "").strip() \
            or (provider["model"] or "").strip() \
            or (provider["models"][0] if provider["models"] else "")
        if not model_name:
            log["Error"] = ("绑定的大模型配置没有可用模型，本轮作废。"
                            "请在配置管理中为该提供商设置默认模型。")
            return

        instruction = skill["content"] + (
            "\n\n你只负责判断方向：输出 buy、sell 或 hold。"
            "仓位大小、止损与止盈由系统按固定参数执行，你不要在"
            "输出里给价格或手数。已有同品种持仓时系统不会开新仓。"
            "数据不足或信号不明确时输出 hold。")
        log["ContextText"] = _limit(
            _format_log_context(
                skill, provider, model_name, instruction, context),
            48000)
        raw_output = llm_client.chat_messages(
            provider["base_url"], provider["api_key"] or "not-required",
            model_name,
            [{"role": "system", "content": instruction},
             {"role": "user", "content": context}],
            timeout=120)
        log["ModelOutput"] = _limit(raw_output, 16000)
        decision = parse_decision(raw_output)
        if decision is None:
            log["Error"] = ("模型输出无法解析为决策 JSON，本轮按失败"
                            "处理（未下单）。")
            return
        log["Action"] = decision["action"]
        log["Confidence"] = decision["confidence"]
        log["Reason"] = decision["reason"]
        if decision["action"] == "hold":
            log["Outcome"] = "hold"
            log["RiskNote"] = "模型决定观望，本轮不开仓。"
            return
        threshold = config["ConfidenceThreshold"]
        if decision["confidence"] < threshold:
            log["Outcome"] = "rejected"
            log["RiskNote"] = (f"置信度 {decision['confidence']:.2f} "
                               f"低于阈值 {threshold:.2f}，按拒绝处理。")
            return
        if positions:
            tickets = "、".join(str(p["ticket"]) for p in positions)
            log["Outcome"] = "rejected"
            log["RiskNote"] = (f"账户已有 {symbol} 持仓 {len(positions)} "
                               f"笔（票号 {tickets}），为避免叠加仓位"
                               "本轮不开新仓。")
            return
        is_buy = decision["action"] == "buy"
        lot = _dec_value(config["Lot"])
        entry, stop_loss, take_profit = compute_prices(
            is_buy, tick["bid"], tick["ask"],
            _dec_value(config["StopLossDistance"]),
            _dec_value(config["TakeProfitDistance"]))
        direction_error = self._direction_validator(
            is_buy, symbol, stop_loss, take_profit,
            tick["bid"], tick["ask"])
        if direction_error:
            log["Outcome"] = "rejected"
            log["RiskNote"] = "止盈止损方向校验未通过：" + direction_error
            return

        # 过风控的可执行决策写入信号台账(与信号页共用一套回验/统计;
        # 未设止盈的决策不入台账——回验需要止盈价判定输赢)。
        if take_profit > 0:
            try:
                signals_svc.create_signal(
                    symbol, timeframes[0], first_bar_time,
                    1 if is_buy else -1, entry, stop_loss, take_profit,
                    confidence=decision["confidence"],
                    regime=(first_panel or {}).get("regime", ""),
                    quality=0, reason=decision["reason"],
                    factors=first_panel or {},
                    source=f"autotrade:{config['Id']}")
            except Exception as e:
                self._log(f"自动交易信号入台账失败，配置={config['Id']}：{e}",
                          "warn")

        if execution_mode_of(config["Id"]) == "approval":
            # 发审批:不直接下单,生成待审批单走微信/邮件通知,
            # 人工通过后才经审批链路下单(过对账闸门,止损止盈
            # 按通过时市价+配置距离重算);拒绝/过期不下单。
            if self._approval_creator is None:
                log["Error"] = ("执行方式为发审批,但审批服务未注入,"
                                "本轮未下单。")
                return
            try:
                digits = 2
                try:
                    digits = int(gw.symbol_info().get("digits", 2))
                except Exception:
                    pass
                approval = self._approval_creator(
                    config_id=int(config["Id"]),
                    config_name=config["Name"],
                    symbol=ea_symbol,
                    timeframe=timeframes[0],
                    direction="buy" if is_buy else "sell",
                    lot=lot, entry=entry, stop_loss=stop_loss,
                    take_profit=take_profit,
                    sl_distance=_dec_value(config["StopLossDistance"]),
                    tp_distance=_dec_value(
                        config["TakeProfitDistance"]),
                    confidence=decision["confidence"],
                    reason=decision["reason"],
                    expire_minutes=30, digits=digits, tick=tick)
            except Exception as e:
                log["Error"] = f"生成审批单失败,本轮未下单:{e}"
                return
            log["Outcome"] = "approval"
            if approval is None:
                log["RiskNote"] = (
                    "执行方式为发审批;该配置已有待审批单未裁决,"
                    "本轮不重复生成、未下单。")
            else:
                log["RiskNote"] = (
                    f"执行方式为发审批;已生成审批单 #{approval['id']}"
                    f"(有效期至 {approval['expires_at']}),"
                    "已推送通知,人工通过后才下单,未直接下单。"
                    f"入场参考价 {_fmt_price(entry)}、止损 "
                    f"{_fmt_price(stop_loss)}"
                    + (f"、止盈 {_fmt_price(take_profit)}"
                       if take_profit > 0 else "、未设止盈")
                    + "。")
            return

        if not self._trade_enabled_fn():
            log["Outcome"] = "signal"
            log["RiskNote"] = (
                "方向校验通过；当前为只发信号模式"
                "（OPENORDERS_TRADE_ENABLED 未开启），决策已记入"
                "信号台账，未下单。"
                f"入场参考价 {_fmt_price(entry)}、止损 "
                f"{_fmt_price(stop_loss)}"
                + (f"、止盈 {_fmt_price(take_profit)}"
                   if take_profit > 0 else "、未设止盈")
                + "。")
            return

        operation = "Buy" if is_buy else "Sell"
        path = "/api/Buy" if is_buy else "/api/Sell"
        request = (f"{path}?Symbol={ea_symbol}&Lot={lot:g}"
                   f"&Sl={_fmt_price(stop_loss)}")
        if take_profit > 0:
            request += f"&Tp={_fmt_price(take_profit)}"
        request += f"&Comment=OOAI-{config['Id']}"
        log["EaRequest"] = request
        try:
            response = self._ea_send(request)
        except ServiceError as e:
            if e.status == 409:
                # 对账闸门拦截:请求根本没有发给 EA(同老 EaOrderClient
                # 闸门口径),按风控拒绝记录而不是通信失败。
                log["Outcome"] = "rejected"
                log["RiskNote"] = "MT5 账号对账闸门拦截，未下单：" + e.message
                return
            log["Error"] = ("EA 通信失败：" + e.message
                            + "。下单结果未知，请先在终端核对，勿重复运行。")
            return
        log["EaResponse"] = _limit(response, 16000)
        succeeded = "成功" in response and "失败" not in response
        record_id = None
        try:
            conn = self._connect()
            try:
                record_id = self._record_writer(
                    conn, operation=operation, symbol=ea_symbol, lot=lot,
                    sl=stop_loss, tp=take_profit,
                    reason=(f"自动交易「{config['Name']}」："
                            f"{decision['reason']}")[:500],
                    ea_request=request, ea_response=response)
                conn.commit()
            finally:
                conn.close()
        except Exception as e:
            self._log(f"自动交易已下单但复盘记录保存失败，配置={config['Id']}：{e}",
                      "error")
        log["TradeOrderRecordId"] = record_id
        if not succeeded:
            log["Outcome"] = "failed"
            log["Error"] = "EA 拒绝或未能确认下单：" + _limit(
                response.strip(), 300)
            return
        log["Outcome"] = "executed"
        notes = (f"方向校验通过；已按入场参考价 {_fmt_price(entry)} "
                 f"计算止损 {_fmt_price(stop_loss)}")
        if take_profit > 0:
            notes += f"、止盈 {_fmt_price(take_profit)}"
        notes += "。"
        notes += self._verify_take_profit(gw, config, take_profit)
        log["RiskNote"] = notes
        self._notify(
            f"自动交易「{config['Name']}」已下单：{ea_symbol} "
            f"{'买入' if is_buy else '卖出'} {lot:g} 手，"
            f"止损 {_fmt_price(stop_loss)}"
            + (f"，止盈 {_fmt_price(take_profit)}" if take_profit > 0
               else "")
            + f"。理由：{decision['reason']}")

    def _load_bars_text(self, gw, config: dict, timeframes):
        """各周期 K 线文本 + 首周期因子面板与最后一根时间(信号台账用);
        单周期失败只降级该段(同老 LoadBarsText 口径)。"""
        sections = []
        first_panel = None
        first_bar_time = ""
        for index, timeframe in enumerate(timeframes):
            try:
                bars = gw.closed_bars(_TF_CONST[timeframe],
                                      _BARS_WINDOW)
            except Exception as e:
                self._log(f"自动交易读取 K 线失败，配置={config['Id']}，"
                          f"周期={timeframe}：{e}", "error")
                sections.append(f"（{timeframe} K 线不可用：读取失败。）")
                continue
            if not bars:
                sections.append(
                    f"（{timeframe} K 线不可用：网关未返回历史数据。）")
                continue
            panel = factors_svc.factor_panel(bars) \
                if len(bars) >= _MIN_PANEL_BARS else None
            if index == 0:
                first_panel = panel
                first_bar_time = datetime.fromtimestamp(
                    bars[-1]["time"]).strftime(_TIME_FORMAT)
            lines = []
            panel_text = factor_panel_text(timeframe, bars)
            if panel_text:
                lines.append(panel_text)
                lines.append("")
            lines.append(f"{timeframe} K 线（最近 "
                         f"{min(_MAX_CONTEXT_BARS, len(bars))} 根，"
                         "时间为 MT5 服务器时间）：")
            for bar in bars[-_MAX_CONTEXT_BARS:]:
                stamp = datetime.fromtimestamp(
                    bar["time"]).strftime(_TIME_FORMAT)
                lines.append(
                    f"{stamp} O={_fmt_price(bar['open'])} "
                    f"H={_fmt_price(bar['high'])} "
                    f"L={_fmt_price(bar['low'])} "
                    f"C={_fmt_price(bar['close'])}")
            sections.append("\n".join(lines))
        return "\n\n".join(sections), first_panel, first_bar_time

    @staticmethod
    def _build_context(config: dict, tick: dict, account: dict,
                       positions: list[dict], bars_text: str,
                       fundamentals: str) -> str:
        """组装决策上下文(结构同老 BuildContext;账户字段按网关
        可提供项:余额/净值/可用保证金/同品种持仓浮盈合计)。"""
        symbol = config["Symbol"]
        lot = _dec_value(config["Lot"])
        lines = [
            "现在执行一轮自动交易决策。请依据你的策略指令与下面的"
            "实时数据，只输出一个决策 JSON。",
            "",
            "多因子面板使用规则：以动量（ROC）与 MA200 趋势背景定"
            "方向，两者冲突时降低置信度；RSI 仅作背景参考，不得"
            "单独作为开仓依据；ATR 只用于评估波动与止损尺度，"
            "不定方向。",
            "",
            f"品种：{symbol}；Bid={_fmt_price(tick['bid'])}；"
            f"Ask={_fmt_price(tick['ask'])}；"
            f"点差={_fmt_price(tick['ask'] - tick['bid'])}",
            "",
            bars_text,
            "",
            fundamentals,
            "",
            "基本面面板使用规则：实际利率下行、美元走弱通常利多"
            "黄金，实际利率上行、美元走强通常利空；基本面定背景"
            "方向、技术因子定入场时机，两者冲突时降低置信度。",
            "",
            f"余额={_fmt_price(account.get('balance', 0))}；"
            f"净值={_fmt_price(account.get('equity', 0))}；"
            f"可用保证金={_fmt_price(account.get('margin_free', 0))}；"
            f"同品种持仓浮盈合计="
            f"{_fmt_price(sum(p.get('profit', 0) for p in positions))}",
            "",
            f"同品种（{symbol}）当前持仓：",
        ]
        if not positions:
            lines.append(
                "无。注意：只要已有同品种持仓，系统本轮就不会开新仓，"
                "你仍可按策略判断给出动作，系统会记录并拦截。")
        else:
            for p in positions:
                lines.append(
                    f"票号 {p['ticket']}；"
                    f"方向 {'买入' if p['direction'] > 0 else '卖出'}；"
                    f"手数 {p['volume']:g}；"
                    f"开仓价 {_fmt_price(p['price_open'])}；"
                    f"现价 {_fmt_price(p['price_current'])}；"
                    f"止损 {_fmt_price(p['sl'])}；"
                    f"止盈 {_fmt_price(p['tp'])}；"
                    f"浮盈 {_fmt_price(p['profit'])}")
        lines += [
            "",
            f"仓位大小：{lot:g} 手；"
            f"止损距离：{_fmt_price(_dec_value(config['StopLossDistance']))}"
            "（价格单位）；"
            f"止盈距离：{_fmt_price(_dec_value(config['TakeProfitDistance']))}"
            "（0 表示不设止盈）；"
            f"置信度低于 {config['ConfidenceThreshold']:.2f} 的"
            "开仓决策会被系统拒绝。",
            "",
            "只输出一个 JSON 对象，不要输出任何其他文字：",
            '{"action":"buy|sell|hold","confidence":0到1的小数,'
            '"reason":"不超过200字的理由"}',
        ]
        return "\n".join(lines)

    def _verify_take_profit(self, gw, config: dict,
                            expected_take_profit: float) -> str:
        """下单后回读持仓核对止盈(按备注 OOAI-配置编号识别,同老)。"""
        if expected_take_profit <= 0:
            return ""
        try:
            positions = gw.positions()
        except Exception as e:
            self._log(f"自动交易下单后核对止盈失败，配置={config['Id']}：{e}",
                      "error")
            return "下单后核对止盈时读取持仓失败，请人工核对终端。"
        if not positions:
            return "下单后未能在持仓中找到新仓位，请人工核对终端。"
        marker = f"OOAI-{config['Id']}"
        marked = [p for p in positions
                  if marker in (p.get("comment") or "")]
        position = max(marked or positions, key=lambda p: p["ticket"])
        if position["tp"] > 0:
            return (f"下单后核对：新仓位（票号 {position['ticket']}）"
                    f"止盈已挂上（{_fmt_price(position['tp'])}）。")
        return ("下单后核对：新仓位未带止盈，EA 可能尚未支持 Tp 参数"
                "（需更新 SuperEa），请人工核对并补设止盈。")
