# -*- coding: utf-8 -*-
"""
FastAPI 管理端 —— OpenOrders 的 Python 对应物。

功能对照:
  策略配置(按品种存 StrategySummary JSON)  <-> OpenOrders SuperEa 配置页
  账户/持仓/手动交易/批量改止损止盈        <-> 经 MT5 网关直连终端(不再经 EA)
  AI 供应方配置                            <-> OpenOrders AI 配置(多供应方)
  定时信号任务 + 信号台账 + 胜率统计       <-> 旧系统缺失的部分(设计稿落地)
  日志                                    <-> app_logs 表

交易类接口一直开启(OPENORDERS_TRADE_ENABLED 开关已于 2026-12-01 去掉);
管理密码 OPENORDERS_ADMIN_PASSWORD(默认 admin,部署必须改)。
"""

from __future__ import annotations

import hashlib
import json
import os
import threading
import time
from datetime import datetime, timedelta, timezone
from pathlib import Path

from fastapi import FastAPI, HTTPException, Request
from fastapi.responses import (FileResponse, JSONResponse, RedirectResponse,
                               Response, StreamingResponse)

from ..application import price_alerts as price_alert_svc
from ..application import cross_alerts as cross_alert_svc
from ..application import order_record_pnl as record_pnl_svc
from ..application import signals as signal_svc
from ..application.accounts import Mt5AccountService
from ..application.autotrade import AutoTradeManager
from ..application.ea_orders import EaOrderService
from ..application.errors import ServiceError
from ..domain import ea_protocol as ea_proto
from ..domain.models import StrategySummary
from ..infrastructure.chanlun_engine import (
    CHANLUN_TF_SPECS,
    EmbeddedChanlun,
    build_mt5_dataset,
    normalize_chanlun_timeframe,
)
from ..infrastructure.ea_ws_client import EaWsClient
from ..infrastructure.mt5_gateway import Mt5Gateway
from ..infrastructure.tradex_engine import EmbeddedTradeX
from ..infrastructure.persistence import db
from ..simulator import load_csv

TF_MAP = {"M1": 1, "M5": 5, "M15": 15, "M30": 30,
          "H1": 16385, "H4": 16388, "D1": 16408, "W1": 32769}
STATIC_DIR = Path(__file__).resolve().parent / "static"

app = FastAPI(title="openorders 管理端")

# 全站 gzip:此前 1.5MB 的 JS 包以原文下发,手机端冷加载要数秒;
# 文本类应答(JS/CSS/HTML/JSON)统一压缩后再发,WS 与已编码应答不受影响。
from starlette.middleware.gzip import GZipMiddleware

app.add_middleware(GZipMiddleware, minimum_size=1024)

# ---------------- 登录与用户 ----------------
# 多用户(users 表,PBKDF2 哈希)+ 环境变量引导管理员(用户名 admin,
# 令牌与旧版单密码模式同值)。中间件同时记录请求日志(/api/*)。

from ..application.users import UserService
from ..infrastructure.persistence import ai_configs
from ..infrastructure.persistence import strategy_configs as configs_repo
from ..infrastructure.persistence import sidecar

_users = UserService(db.connect)
_tradex = EmbeddedTradeX()
_chanlun = EmbeddedChanlun()
_PUBLIC_PATHS = {"/", "/api/login", "/favicon.ico",
                 "/api/auth/validate", "/api/system/health",
                 "/api/system/version"}

# ---------------- 请求日志采集(口径同 .NET RequestLogMiddleware) ------
import re as _re
import traceback as _traceback
import uuid as _uuid
from urllib.parse import parse_qsl as _parse_qsl
from urllib.parse import urlencode as _urlencode

_PARAM_LIMIT = 32768
_SENSITIVE_KEY = _re.compile(
    r"password|passwd|pwd|token|secret|authorization|cookie|api.?key"
    r"|credential|verify.?code|qrcode|密码", _re.IGNORECASE)
_SCRUB_TEXT = _re.compile(
    r"(bearer\s+|(?:password|token|secret|api[_-]?key)\s*[=:]\s*)"
    r"[^\s,;]+", _re.IGNORECASE)


def _scrub_text(text: str) -> str:
    return _SCRUB_TEXT.sub(r"\1[已脱敏]", text or "")


def _redact_node(node):
    if isinstance(node, dict):
        return {key: ("[已脱敏]" if _SENSITIVE_KEY.search(str(key))
                      else _redact_node(value))
                for key, value in node.items()}
    if isinstance(node, list):
        return [_redact_node(item) for item in node]
    return node


async def _capture_parameters(request: Request) -> str:
    """采集查询/JSON/表单参数并脱敏(同 .NET ReadParametersAsync):
    只记结构化参数,不记原始正文与文件内容,总量上限 32768 字符。"""
    result: dict = {}
    query: dict = {}
    for key, value in request.query_params.multi_items():
        query[key] = "[已脱敏]" if _SENSITIVE_KEY.search(key) else value
    result["query"] = query
    try:
        content_length = request.headers.get("content-length")
        if content_length is not None and int(content_length) > 1048576:
            result["body"] = "[正文过大，未记录内容]"
            text = json.dumps(result, ensure_ascii=False)
            return text[:_PARAM_LIMIT]
        body = await request.body()
    except Exception:
        body = b""
    if body:
        if len(body) > _PARAM_LIMIT:
            result["body"] = "[参数超过 32768 字符，未记录正文]"
        else:
            ctype = request.headers.get("content-type", "")
            if "application/json" in ctype:
                try:
                    result["body"] = _redact_node(
                        json.loads(body.decode("utf-8")))
                except Exception:
                    result["captureStatus"] = \
                        "参数不可解析或读取失败，未记录原始正文"
            elif "application/x-www-form-urlencoded" in ctype:
                form: dict = {}
                for key, value in _parse_qsl(
                        body.decode("utf-8", "replace"),
                        keep_blank_values=True):
                    form[key] = "[已脱敏]" if _SENSITIVE_KEY.search(key) \
                        else value
                result["form"] = form
            else:
                result["body"] = "[非 JSON/表单正文，未记录内容]"
    text = json.dumps(result, ensure_ascii=False)
    return text if len(text) <= _PARAM_LIMIT else \
        "[脱敏参数超过 32768 字符，未记录]"


def _record_request_log(request: Request, username: str, status: int,
                        duration_ms: int, trace_id: str = "",
                        parameters: str = "",
                        failure: BaseException | None = None) -> None:
    try:
        from ..infrastructure.persistence import ef as _ef
        exc_type = exc_message = exc_stack = exc_json = None
        if failure is not None:
            exc_type = type(failure).__name__
            messages = []
            current: BaseException | None = failure
            while current is not None:
                messages.append(str(current))
                current = current.__cause__ or current.__context__
            exc_message = _scrub_text("\n".join(messages))
            exc_stack = _scrub_text("".join(_traceback.format_exception(
                type(failure), failure, failure.__traceback__)))
            exc_json = json.dumps(
                {"type": exc_type, "message": exc_message,
                 "stackTrace": exc_stack}, ensure_ascii=False)
        conn = db.connect()
        try:
            conn.execute(
                "INSERT INTO RequestLogs (CreatedUtc, TraceId, Method,"
                " Path, Parameters, StatusCode, ElapsedMilliseconds,"
                " RemoteIp, UserName, ExceptionType, ExceptionMessage,"
                " ExceptionStackTrace, ExceptionJson) VALUES"
                " (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)",
                (_ef.utc_text(), trace_id, request.method,
                 request.url.path, parameters, status, duration_ms,
                 request.client.host if request.client else "",
                 username or None, exc_type, exc_message, exc_stack,
                 exc_json))
            conn.commit()
        finally:
            conn.close()
    except Exception:
        pass  # 日志失败不影响业务请求


@app.middleware("http")
async def auth_middleware(request: Request, call_next):
    import time as _t
    path = request.url.path
    started = _t.time()
    username = ""
    trace_id = _uuid.uuid4().hex
    request.state.trace_id = trace_id
    parameters = ""
    if path.startswith("/api/"):
        parameters = await _capture_parameters(request)
    failure: BaseException | None = None
    response = None
    try:
        if path in _PUBLIC_PATHS or not path.startswith("/api/"):
            response = await call_next(request)
        else:
            username = _users.validate_token(
                request.cookies.get("openorders_session") or "") or ""
            if not username:
                response = JSONResponse({"detail": "未登录"},
                                        status_code=401)
            elif (username == "admin"
                  and _users.admin_must_change_password()
                  and path not in ("/api/me", "/api/logout",
                                   "/api/users/me/password",
                                   "/api/auth/change-password")):
                # 引导管理员还在用初始密码:除查状态/改密/退出外一律拦住,
                # 先改密再用系统(初始密码是安装时生成的随机串)。
                response = JSONResponse(
                    {"detail": "当前是初始密码,请先修改密码",
                     "must_change_password": True},
                    status_code=403)
            else:
                request.state.username = username
                if _license_gate_blocks(path):
                    response = JSONResponse(
                        {"detail": "授权无效或已过期,请先在授权设置页处理",
                         "gate_state": _license_gate_state()},
                        status_code=403)
                else:
                    response = await call_next(request)
    except Exception as e:
        failure = e
        raise
    finally:
        if path.startswith("/api/"):
            status = 500 if failure is not None else response.status_code
            _record_request_log(request, username, status,
                                int((_t.time() - started) * 1000),
                                trace_id, parameters, failure)
    if response is not None:
        response.headers["X-Trace-Id"] = trace_id
    return response


@app.post("/api/login")
async def login(payload: dict):
    result = _users.authenticate(str(payload.get("username", "")),
                                 str(payload.get("password", "")))
    if result is None:
        raise HTTPException(401, "用户名或密码不正确")
    username, token = result
    resp = JSONResponse({"ok": True, "username": username})
    resp.set_cookie("openorders_session", token, httponly=True,
                    max_age=7 * 24 * 3600)
    return resp


@app.post("/api/logout")
async def logout():
    resp = JSONResponse({"ok": True})
    resp.delete_cookie("openorders_session")
    return resp


@app.get("/api/me")
async def me(request: Request):
    username = getattr(request.state, "username", "")
    return {"username": username, "is_admin": _users.is_admin(username),
            "must_change_password": username == "admin"
            and _users.admin_must_change_password()}


# ---------------- 对外凭据校验(复刻 .NET AuthController) -------------
# 老系统 Razor 页经 OpenOrdersApiClient 回环调用这两个接口;路径与
# 响应形状原样保留,避免既有调用方落空。validate 匿名,change-password
# 需登录(cookie 会话),且不受授权闸门拦截(同 .NET:API 不过页面闸门)。

def _auth_initialized() -> bool:
    """账户是否已初始化:Users 表有行,或引导管理员可用(环境密码/
    改密后哈希任一存在)。"""
    if os.environ.get("OPENORDERS_ADMIN_PASSWORD", "admin") \
            or _users.admin_must_change_password() is False:
        return True
    conn = db.connect()
    try:
        row = conn.execute("SELECT COUNT(*) AS n FROM Users").fetchone()
        return bool(row and row["n"])
    except Exception:
        return True
    finally:
        conn.close()


@app.post("/api/auth/validate")
async def auth_validate(payload: dict):
    if not _auth_initialized():
        return JSONResponse(
            {"error": "账户尚未初始化，请联系管理员。"}, status_code=503)
    username = str(payload.get("userName",
                               payload.get("UserName", "")))
    password = str(payload.get("password",
                               payload.get("Password", "")))
    result = _users.authenticate(username, password)
    if result is None:
        return JSONResponse({"error": "用户名或密码错误"},
                            status_code=401)
    return {"userName": result[0]}


@app.post("/api/auth/change-password")
async def auth_change_password(request: Request, payload: dict):
    username = getattr(request.state, "username", "")
    if not username:
        return JSONResponse({"error": "未登录"}, status_code=401)
    current = str(payload.get("currentPassword",
                              payload.get("old_password", "")))
    new = str(payload.get("newPassword",
                          payload.get("new_password", "")))
    try:
        token = _users.change_password(username, current, new)
    except ServiceError as e:
        return JSONResponse({"error": e.message}, status_code=400)
    resp = JSONResponse({"changed": True})
    resp.set_cookie("openorders_session", token, httponly=True,
                    max_age=7 * 24 * 3600)
    return resp


# ---------------- 系统健康/版本(复刻 .NET SystemController) ----------

@app.get("/api/system/health")
async def system_health():
    return {"status": "ok",
            "tradex": _tradex.is_ready,
            "chanlun": _chanlun.is_ready,
            "timestampUtc": datetime.now(timezone.utc).isoformat()}


@app.get("/api/system/version")
async def system_version():
    candidates = []
    configured = os.environ.get("OPENORDERS_RELEASE_LOG", "")
    if configured:
        candidates.append(Path(configured))
    candidates.append(Path.cwd() / "release.log")
    candidates.append(Path(__file__).resolve().parent.parent.parent
                      / "release.log")
    for candidate in candidates:
        if candidate.exists():
            return Response(candidate.read_text(encoding="utf-8"),
                            media_type="text/plain; charset=utf-8")
    return JSONResponse({"message": "Release log is unavailable."},
                        status_code=404)


def _require_admin(request: Request) -> str:
    username = getattr(request.state, "username", "")
    if not _users.is_admin(username):
        raise HTTPException(403, "需要管理员权限")
    return username


@app.get("/api/users")
async def list_users(request: Request):
    _require_admin(request)
    return _users.list_users()


@app.post("/api/users")
async def create_user(request: Request, payload: dict):
    _require_admin(request)
    try:
        return _users.create_user(str(payload.get("username", "")),
                                  str(payload.get("password", "")),
                                  str(payload.get("role", "user")))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.put("/api/users/{user_id}")
async def update_user(request: Request, user_id: str, payload: dict):
    _require_admin(request)
    try:
        _users.update_user(user_id, payload)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    return {"ok": True}


@app.delete("/api/users/{user_id}")
async def delete_user(request: Request, user_id: str):
    current = _require_admin(request)
    try:
        _users.delete_user(user_id, current)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    return {"ok": True}


@app.post("/api/users/me/password")
async def change_my_password(request: Request, payload: dict):
    username = getattr(request.state, "username", "")
    try:
        token = _users.change_password(
            username,
            str(payload.get("old_password", "")),
            str(payload.get("new_password", "")))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    # 改密后旧令牌即失效,用新令牌刷新 cookie,免得用户被踢回登录页
    resp = JSONResponse({"ok": True})
    resp.set_cookie("openorders_session", token, httponly=True,
                    max_age=7 * 24 * 3600)
    return resp


@app.get("/api/request-logs")
async def list_request_logs(page: int = 1, page_size: int = 50,
                            path: str = "", trace_id: str = "",
                            method: str = "", status: int = 0,
                            errors_only: bool = False):
    """请求日志分页(口径同 .NET RequestLogQueryService:默认 50/页,
    上限 100;支持路径搜索、TraceId 精确、方法、仅失败筛选,行内带
    参数与异常详情供页面展开)。"""
    from ..infrastructure.persistence import ef as _ef
    page_size = max(1, min(page_size, 100))
    conn = db.connect()
    try:
        sql = "SELECT * FROM RequestLogs WHERE 1=1"
        count_sql = "SELECT COUNT(*) AS n FROM RequestLogs WHERE 1=1"
        cond = ""
        args: list = []
        if path:
            cond += " AND Path LIKE ?"
            args.append(f"%{path}%")
        if trace_id:
            cond += " AND TraceId=?"
            args.append(trace_id.strip())
        if method:
            cond += " AND Method=?"
            args.append(method.upper())
        if status:
            cond += " AND StatusCode=?"
            args.append(status)
        if errors_only:
            cond += " AND StatusCode>=400"
        total = conn.execute(count_sql + cond, args).fetchone()["n"]
        total_pages = max(1, -(-total // page_size))
        page = max(1, min(page, total_pages))
        rows = conn.execute(
            sql + cond + " ORDER BY Id DESC LIMIT ? OFFSET ?",
            args + [page_size, (page - 1) * page_size]).fetchall()
        items = [{
            "id": r["Id"],
            "created_at": _ef.utc_text(
                _ef.parse_dt(r["CreatedUtc"]) or _ef.utc_now()),
            "trace_id": r["TraceId"] or "",
            "username": r["UserName"] or "", "method": r["Method"],
            "path": r["Path"], "status": r["StatusCode"],
            "duration_ms": r["ElapsedMilliseconds"],
            "ip": r["RemoteIp"] or "",
            "parameters": r["Parameters"] or "",
            "exception_type": r["ExceptionType"] or "",
            "exception_message": r["ExceptionMessage"] or "",
            "exception_stack_trace": r["ExceptionStackTrace"] or "",
            "exception_json": r["ExceptionJson"] or "",
        } for r in rows]
        return {"items": items, "total": total, "page": page,
                "page_size": page_size, "total_pages": total_pages}
    finally:
        conn.close()


@app.get("/")
async def index():
    headers = {"Cache-Control": "no-cache, no-store, must-revalidate"}
    if _FRONTEND_DIR is not None:
        return FileResponse(_FRONTEND_DIR / "index.html", headers=headers)
    return FileResponse(STATIC_DIR / "index.html", headers=headers)


# ---------------- MT5 网关(懒连接,按品种缓存) ----------------

_gateways: dict[str, Mt5Gateway] = {}


def gateway(symbol: str, *, require_symbol: bool = True) -> Mt5Gateway:
    gw = _gateways.get(symbol)
    if gw is None:
        try:
            gw = Mt5Gateway(symbol)
            gw.connect(require_symbol=require_symbol)
        except Exception as e:
            raise HTTPException(503, f"MT5 不可用:{e}")
        _gateways[symbol] = gw
    elif require_symbol:
        try:
            gw.connect(require_symbol=True)
        except Exception as e:
            raise HTTPException(503, f"MT5 不可用:{e}")
    return gw


def _resolve_ea_symbol(symbol: str, gw=None) -> str:
    """优先取 MT5 网关解析后的真实经纪商品种名(如 XAUUSD -> XAUUSDm),
    防止带后缀账户发给 EA 时因原始品种名不匹配报 retcode=10013。"""
    target = (symbol or "").strip()
    if gw is None and target:
        try:
            gw = gateway(target)
        except Exception:
            return target
    resolved = (getattr(gw, "symbol", "") or "").strip() if gw is not None else ""
    return resolved or target


def trade_enabled() -> None:
    # 2026-12-01 用户拍板:去掉 OPENORDERS_TRADE_ENABLED 交易开关,
    # 下单类接口一直开启;本函数保留为放行占位(各下单接口仍在调用)。
    return None


def bars_for(symbol: str, timeframe: str, source: str,
             csv_path: str | None, count: int = 500) -> list[dict]:
    if source == "csv":
        if not csv_path:
            raise HTTPException(400, "source=csv 时必须提供 csv_path")
        bars = load_csv(csv_path)
        for b in bars:
            b["time"] = str(b["time"])
        return bars[-count:]
    gw = gateway(symbol)
    bars = gw.closed_bars(TF_MAP[timeframe], count)
    for b in bars:
        b["time"] = datetime.fromtimestamp(b["time"]).strftime("%Y-%m-%d %H:%M:%S")
    return bars


# ---------------- 策略配置 ----------------

_configs_state_lock = threading.Lock()
_configs_version = 0
_configs_last_event: dict | None = None


def _notify_configs_changed(event: dict | None = None) -> int:
    """递增配置版本号并记录最近一次变更事件，供 /ws/configs 实时推送到前端。"""
    global _configs_version, _configs_last_event
    with _configs_state_lock:
        _configs_version += 1
        _configs_last_event = dict(event) if isinstance(event, dict) else None
        return _configs_version


def _configs_state_snapshot() -> tuple[int, dict | None]:
    with _configs_state_lock:
        return _configs_version, (dict(_configs_last_event)
                                  if isinstance(_configs_last_event, dict)
                                  else None)


def _handle_ea_event(payload: str) -> None:
    """处理 SuperEa 经 WebSocket 主动推送的 EVENT 帧（如一次性策略触发自动停用）。"""
    try:
        data = json.loads(payload)
    except Exception as e:
        db.log(f"忽略无法解析的 EA 事件帧:{e}", "warn")
        return
    if not isinstance(data, dict):
        return
    event_name = str(data.get("Event") or "").strip()
    if event_name != "StrategyOnceTriggered":
        return

    symbol = str(data.get("Symbol") or data.get("TradeSymbol") or "").strip().upper()
    if not symbol:
        return
    try:
        strategy_id = int(data.get("StrategyId") or 0)
    except (TypeError, ValueError):
        strategy_id = 0
    strategy_name = str(data.get("StrategyName") or "").strip()
    order_ticket = data.get("OrderTicket")

    conn = db.connect()
    try:
        updated = configs_repo.disable_strategy_entry(
            conn, symbol, strategy_id=strategy_id, strategy_name=strategy_name)
        conn.commit()
    finally:
        conn.close()

    if updated is None:
        db.log(f"收到 SuperEa 一次性策略触发事件但未找到本地配置: "
               f"{symbol} #{strategy_id} {strategy_name}", "warn")
        return

    db.log(f"SuperEa 一次性策略已触发开仓并自动停止: {updated['symbol']} "
           f"#{strategy_id} {strategy_name} (order={order_ticket}, "
           f"remaining_active={updated['remaining_active']})")
    _notify_configs_changed({
        "Event": "StrategyOnceTriggered",
        "Symbol": updated["symbol"],
        "StrategyId": strategy_id,
        "StrategyName": strategy_name,
        "OrderTicket": order_ticket,
        "IsActive": updated["is_active"],
        "RemainingActive": updated["remaining_active"],
        "Reason": str(data.get("Reason") or ""),
    })


@app.get("/api/configs")
async def list_configs():
    conn = db.connect()
    try:
        return configs_repo.list_symbols(conn)
    finally:
        conn.close()


@app.get("/api/configs/{symbol}")
async def get_config(symbol: str):
    conn = db.connect()
    try:
        payload = configs_repo.get_payload(conn, symbol)
        if payload is None:
            raise HTTPException(404, "该品种暂无配置")
        return {"symbol": symbol, "config": payload,
                "updated_at": db.now_str()}
    finally:
        conn.close()


@app.get("/api/configs/{symbol}/export")
async def export_config(symbol: str):
    """导出该品种配置为 {Symbol}Config.json 下载(同老 export 口径)。"""
    conn = db.connect()
    try:
        payload = configs_repo.get_payload(conn, symbol)
    finally:
        conn.close()
    if payload is None:
        raise HTTPException(404, "该品种暂无配置")
    body = json.dumps(payload, ensure_ascii=False, indent=2)
    return Response(
        content=body, media_type="application/json",
        headers={"Content-Disposition":
                 f'attachment; filename="{symbol}Config.json"'})


def _has_active_strategy(payload: dict | None) -> bool:
    """判断配置载荷中是否至少包含一条已启用的策略。"""
    if not isinstance(payload, dict):
        return False
    strategies = payload.get("Strategies")
    if not isinstance(strategies, list):
        return False
    return any(isinstance(s, dict) and bool(s.get("IsActive"))
               for s in strategies)


def _try_push_config_to_ea(symbol: str,
                           config_json: str | None = None) -> dict:
    """尽力把品种策略配置推送到 SuperEa，不因 EA 离线/异常阻断保存或删除。"""
    try:
        if config_json is None:
            result = _push_config_to_ea(symbol)
        else:
            result = _push_config_payload_to_ea(symbol, config_json)
        out = {
            "attempted": True,
            "ok": bool(result.get("ok")),
            "message": str(result.get("message", "")),
            "response": str(result.get("response", "")),
        }
        level = "info" if out["ok"] else "warn"
        db.log(f"自动推送策略配置到 SuperEa {symbol}: "
               f"ok={out['ok']} {out['message']}", level)
        return out
    except HTTPException as e:
        msg = str(e.detail)
        db.log(f"自动推送策略配置到 SuperEa 失败 {symbol}: {msg}", "warn")
        return {"attempted": True, "ok": False, "message": msg, "response": ""}
    except Exception as e:
        msg = str(e)
        db.log(f"自动推送策略配置到 SuperEa 异常 {symbol}: {msg}", "warn")
        return {"attempted": True, "ok": False, "message": msg, "response": ""}


@app.put("/api/configs/{symbol}")
async def put_config(symbol: str, payload: dict):
    symbol = symbol.strip().upper()
    try:
        summary = StrategySummary.from_dict(payload)  # 结构校验
    except Exception as e:
        raise HTTPException(400, f"配置结构不合法:{e}")
    conn = db.connect()
    try:
        prev_payload = configs_repo.get_payload(conn, symbol)
        had_active = _has_active_strategy(prev_payload)
        # 校验过后存原始载荷:条件列表等结构由仓库原样落 JSON 列,
        # 避免 from_dict/to_dict 往返把未知字段丢掉。
        configs_repo.save_payload(conn, symbol, payload)
        conn.commit()
    finally:
        conn.close()
    active_count = sum(1 for s in summary.strategies if s.is_active)
    db.log(f"保存策略配置 {symbol}({len(summary.strategies)} 个策略,"
           f"启用 {active_count} 个)")
    if active_count > 0 or had_active:
        ea_push = _try_push_config_to_ea(symbol)
    else:
        ea_push = {
            "attempted": False,
            "ok": False,
            "message": "当前无启用策略,未推送到 SuperEa。",
            "response": "",
        }
    _notify_configs_changed({"Event": "ConfigSaved", "Symbol": symbol})
    return {
        "ok": True,
        "strategies": len(summary.strategies),
        "active_strategies": active_count,
        "ea_push": ea_push,
    }


@app.post("/api/configs/{symbol}/toggle")
async def toggle_config_active(symbol: str, body: dict):
    """一键启停品种下所有 SuperEa 策略，并自动同步推送到 SuperEa。"""
    symbol = symbol.strip().upper()
    enabled = bool(body.get("enabled"))
    conn = db.connect()
    try:
        payload = configs_repo.get_payload(conn, symbol)
        if payload is None:
            raise HTTPException(404, "该品种暂无配置")
        strategies = payload.get("Strategies")
        if not isinstance(strategies, list) or not strategies:
            if enabled:
                raise HTTPException(400, "该品种暂无策略，请先编辑添加策略")
            strategies = []
        for s in strategies:
            if isinstance(s, dict):
                s["IsActive"] = enabled
        payload["Strategies"] = strategies
        configs_repo.save_payload(conn, symbol, payload)
        conn.commit()
    finally:
        conn.close()
    active_count = len(strategies) if enabled else 0
    db.log(f"{'启动' if enabled else '停止'} SuperEa 策略配置 {symbol}"
           f"({len(strategies)} 个策略)")
    ea_push = _try_push_config_to_ea(symbol)
    _notify_configs_changed({
        "Event": "ConfigToggled",
        "Symbol": symbol,
        "IsActive": enabled,
    })
    return {
        "ok": True,
        "symbol": symbol,
        "is_active": enabled,
        "strategies": len(strategies),
        "active_strategies": active_count,
        "ea_push": ea_push,
    }


@app.delete("/api/configs/{symbol}")
async def delete_config(symbol: str):
    symbol = symbol.strip().upper()
    conn = db.connect()
    try:
        prev_payload = configs_repo.get_payload(conn, symbol)
        had_strategies = bool(
            isinstance(prev_payload, dict) and prev_payload.get("Strategies"))
        configs_repo.delete(conn, symbol)
        conn.commit()
    finally:
        conn.close()
    if had_strategies:
        empty_json = json.dumps(
            {"StopLossPoint": 0, "ProfitPoint": 0, "Strategies": []},
            ensure_ascii=False)
        ea_push = _try_push_config_to_ea(symbol, config_json=empty_json)
    else:
        ea_push = {
            "attempted": False,
            "ok": False,
            "message": "",
            "response": "",
        }
    _notify_configs_changed({"Event": "ConfigDeleted", "Symbol": symbol})
    return {"ok": True, "ea_push": ea_push}


# ---------------- 账户 / 持仓 / 交易 ----------------

@app.get("/api/account")
async def account(symbol: str = "XAUUSD"):
    return gateway(symbol, require_symbol=False).account()


@app.get("/api/market/daily-pnl")
async def daily_pnl(symbol: str = "XAUUSD"):
    """当日盈亏(服务器交易日口径):已平仓+浮动,供开仓页显示。"""
    return gateway(symbol).daily_pnl()


@app.get("/api/market/quote")
async def market_quote(symbol: str = "XAUUSD"):
    """单品种实时报价(Bid/Ask/点差/digits),供开仓页随品种显示。

    前端约 1.5 秒轮询一次;品种不存在/终端未连接时 gateway 抛
    503,前端显示 -- 占位不刷屏。
    """
    return gateway(symbol.strip().upper() or "XAUUSD").quote()


@app.get("/api/positions")
async def positions(symbol: str = "XAUUSD"):
    return gateway(symbol).positions()


def _gate_block_reason() -> str | None:
    """MT5 账号对账闸门(与 EA 订单通道同一口径):新下单路径先过闸门,
    终端当前登录与当前档案不一致时不许下单。_accounts 在模块后部组装,
    函数运行时已存在。"""
    try:
        return _accounts.block_reason()
    except Exception:
        return None


def _check_gate() -> None:
    reason = _gate_block_reason()
    if reason:
        raise HTTPException(409, reason)


# 下单方向校验(复刻老 OrderDirectionValidator):市价单按实时报价校验
# 止损/止盈方向,挂单按挂单价校验止损,漂移单不拦截(由 EA 自行校验);
# 取不到报价时放行,不让行情抖动堵死全部下单(同老口径)。
def _validate_market_direction(is_buy: bool, symbol: str, sl: float,
                               tp: float, bid: float, ask: float):
    if is_buy:
        if sl > 0 and sl >= bid:
            return (f"买单止损方向错误:{symbol} 买单止损 {sl} 必须低于"
                    f"当前买价 {bid}(卖价 {ask}),已拒绝下单。")
        if tp > 0 and tp <= ask:
            return (f"买单止盈方向错误:{symbol} 买单止盈 {tp} 必须高于"
                    f"当前卖价 {ask}(买价 {bid}),已拒绝下单。")
        return None
    if sl > 0 and sl <= ask:
        return (f"卖单止损方向错误:{symbol} 卖单止损 {sl} 必须高于"
                f"当前卖价 {ask}(买价 {bid}),已拒绝下单。")
    if tp > 0 and tp >= bid:
        return (f"卖单止盈方向错误:{symbol} 卖单止盈 {tp} 必须低于"
                f"当前买价 {bid}(卖价 {ask}),已拒绝下单。")
    return None


def _validate_pending_direction(is_buy: bool, symbol: str, sl: float,
                                pending_price: float):
    if sl <= 0:
        return None
    if is_buy and sl >= pending_price:
        return (f"买入挂单止损方向错误:{symbol} 挂单价 {pending_price},"
                f"止损 {sl} 必须低于挂单价,已拒绝下单。")
    if not is_buy and sl <= pending_price:
        return (f"卖出挂单止损方向错误:{symbol} 挂单价 {pending_price},"
                f"止损 {sl} 必须高于挂单价,已拒绝下单。")
    return None


_TF_SCREENSHOT_KEYS = {
    "M1", "M2", "M3", "M4", "M5", "M6", "M10", "M12", "M15", "M20",
    "M30", "H1", "H2", "H3", "H4", "H6", "H8", "H12", "D1", "W1", "MN1",
}


def _extract_screenshot_paths(response: str) -> dict:
    """从 EA 应答提取截图路径(复刻老 TradeOrderScreenshots.ExtractPaths):
    应答为分号分隔的 KEY=value,SCREENSHOTPATH 归 H1,SCREENSHOT<周期>
    归对应周期。"""
    paths: dict[str, str] = {}
    for item in (response or "").split(";"):
        item = item.strip()
        sep = item.find("=")
        if sep <= 0 or sep == len(item) - 1:
            continue
        key = item[:sep].strip().upper()
        if key == "SCREENSHOTPATH":
            key = "H1"
        elif key.startswith("SCREENSHOT"):
            key = key[len("SCREENSHOT"):]
        if key in _TF_SCREENSHOT_KEYS:
            paths[key] = item[sep + 1:].strip()
    return paths


def _resolve_strategy_names(conn, payload: dict) -> list[str]:
    """开仓所选策略快照:优先按 strategy_ids 查名,兼容直接传名字。"""
    names: list[str] = []
    for sid in payload.get("strategy_ids") or []:
        row = conn.execute(
            "SELECT Name FROM TradingStrategies WHERE Id=?",
            (int(sid),)).fetchone()
        if row is None:
            raise HTTPException(400, f"策略不存在:{sid}")
        names.append(row["Name"])
    for name in payload.get("strategy_names") or []:
        if str(name) not in names:
            names.append(str(name))
    return names


# ---------------- 订单记录开仓价/盈亏匹配 ----------------
# 主库 TradeOrderRecords 无开仓价/ticket 列且不改表,EA 应答也不带
# 成交价:靠 MT5 历史成交按品种+方向+手数+时间窗批量匹配,结果落
# sidecar order_record_links 缓存(见 application/order_record_pnl.py)。

_snapshot_cache: dict = {}


def _server_offset(snapshot: dict) -> int:
    """服务器时钟相对 UTC 的偏移秒数:tick 时间新鲜时实测并存
    sidecar;周末 tick 停在周五收盘时实测值失真,改用上次存的。"""
    server_time = int(snapshot.get("server_time") or 0)
    if server_time > 0:
        raw = server_time - int(time.time())
        if abs(raw) <= 14 * 3600 and abs(raw % 900) <= 600:
            offset = int(round(raw / 900.0)) * 900
            try:
                sidecar.set_setting("mt5_server_offset", str(offset))
            except Exception:
                pass
            return offset
    try:
        saved = sidecar.get_setting("mt5_server_offset", "")
        if saved:
            return int(float(saved))
    except Exception:
        pass
    if server_time > 0:
        raw = server_time - int(time.time())
        return max(-12 * 3600, min(14 * 3600,
                                   int(round(raw / 3600.0)) * 3600))
    return 0


def _trade_snapshot(from_epoch: int, to_epoch: int) -> dict:
    """带 8 秒缓存的 MT5 快照,分页/刷新不反复打终端。"""
    key = (from_epoch // 86400, to_epoch // 86400)
    cached = _snapshot_cache.get(key)
    if cached and time.time() - cached[0] < 8:
        return cached[1]
    snapshot = gateway("XAUUSD", require_symbol=False).trade_snapshot(
        from_epoch, to_epoch)
    _snapshot_cache.clear()
    _snapshot_cache[key] = (time.time(), snapshot)
    return snapshot


def _match_input(row) -> dict:
    from ..infrastructure.persistence import ef as _ef
    created = _ef.parse_dt(row["CreatedUtc"])
    return {
        "id": int(row["Id"]),
        "created_epoch": int(created.timestamp()) if created else 0,
        "operation": row["Operation"], "symbol": row["Symbol"],
        "lot": float(row["Lot"] or 0),
        "pending_price": row["PendingPrice"],
        "ea_response": row["EaResponse"] or "",
    }


def _enrich_record_items(conn, rows, items) -> dict:
    """给订单记录列表/详情补 open_price/close_price/pnl/trade_status。

    匹配时把本页时间范围前后一天的记录一并纳入全局分配,避免同
    品种同手数连开时本页记录抢走邻页记录的成交。MT5 不可达时
    页面照常返回,字段走 sidecar 缓存(无缓存为 unknown/—)。
    返回 mt5 元信息 dict 供前端提示。
    """
    if not rows:
        return {"mt5_available": True}
    inputs = [_match_input(r) for r in rows]
    ids = [i["id"] for i in inputs]
    links = {}
    try:
        links = record_pnl_svc.load_links(sidecar, ids)
    except Exception:
        links = {}
    epochs = [i["created_epoch"] for i in inputs if i["created_epoch"]]
    now_epoch = int(time.time())
    from_epoch = (min(epochs) if epochs else now_epoch) - 3 * 86400
    to_epoch = now_epoch + 86400
    if to_epoch - from_epoch > 400 * 86400:
        from_epoch = to_epoch - 400 * 86400
    try:
        snapshot = _trade_snapshot(from_epoch, to_epoch)
    except Exception as e:
        for item in items:
            res = record_pnl_svc.cached_result(links.get(item["id"]))
            _attach_record_pnl(item, res)
        return {"mt5_available": False,
                "mt5_error": str(getattr(e, "detail", e))[:200]}
    offset = _server_offset(snapshot)
    # 邻居记录一并匹配(上限 500 条),匹配结果同样落缓存。
    match_inputs = list(inputs)
    try:
        from ..infrastructure.persistence import ef as _ef
        lo = _ef.utc_text(datetime.fromtimestamp(
            (min(epochs) if epochs else now_epoch) - 86400,
            tz=timezone.utc))
        hi = _ef.utc_text(datetime.fromtimestamp(
            (max(epochs) if epochs else now_epoch) + 86400,
            tz=timezone.utc))
        neighbor_rows = conn.execute(
            "SELECT * FROM TradeOrderRecords"
            " WHERE CreatedUtc >= ? AND CreatedUtc <= ?"
            " ORDER BY Id DESC LIMIT 500", (lo, hi)).fetchall()
        seen = set(ids)
        extra = [_match_input(r) for r in neighbor_rows
                 if int(r["Id"]) not in seen]
        if extra:
            match_inputs.extend(extra)
            links.update(record_pnl_svc.load_links(
                sidecar, [i["id"] for i in extra]))
    except Exception:
        pass
    results = record_pnl_svc.match_records(
        match_inputs, snapshot["deals"], snapshot["positions"],
        snapshot["orders"], offset, links)
    try:
        record_pnl_svc.save_links(sidecar, results, snapshot["login"])
    except Exception:
        pass
    for item in items:
        _attach_record_pnl(item, results.get(item["id"])
                           or record_pnl_svc.cached_result(
                               links.get(item["id"])))
    return {"mt5_available": True,
            "account_login": snapshot["login"],
            "account_server": snapshot["server"],
            "currency": snapshot.get("currency", "")}


def _attach_record_pnl(item: dict, res: dict) -> None:
    item["open_price"] = res.get("open_price")
    item["close_price"] = res.get("close_price")
    item["pnl"] = res.get("pnl")
    item["floating_pnl"] = res.get("floating_pnl")
    item["realized_pnl"] = res.get("realized_pnl")
    item["trade_status"] = res.get("status") or "unknown"
    item["position_id"] = res.get("position_id")
    item["order_ticket"] = res.get("order_ticket")


def _link_new_record_best_effort(record_id: int, *, operation: str,
                                 symbol: str, lot: float,
                                 pending_price: float,
                                 ea_response: str) -> None:
    """新单落档后立即尝试关联 MT5 持仓并缓存开仓价/ticket;
    失败绝不影响下单,列表页打开时还会再匹配。"""
    if record_pnl_svc.record_failed(ea_response):
        return
    try:
        now_epoch = int(time.time())
        snapshot = _trade_snapshot(now_epoch - 2 * 86400,
                                   now_epoch + 86400)
        offset = _server_offset(snapshot)
        rec = {"id": int(record_id), "created_epoch": now_epoch,
               "operation": operation, "symbol": symbol, "lot": lot,
               "pending_price": pending_price or None,
               "ea_response": ea_response}
        results = record_pnl_svc.match_records(
            [rec], snapshot["deals"], snapshot["positions"],
            snapshot["orders"], offset, {})
        record_pnl_svc.save_links(sidecar, results, snapshot["login"])
    except Exception:
        pass


def _insert_order_record(conn, *, operation: str, symbol: str, lot: float,
                         sl: float, tp: float, pending_price: float,
                         profit_point: float, reason: str, news: str,
                         ea_request: str, ea_response: str,
                         screenshot_paths: dict,
                         strategy_names: list[str],
                         screenshot_urls: dict | None = None) -> int:
    """下单留档:写 TradeOrderRecords + 策略快照行(同老 PlaceOrder)。
    落库前先把 EA 截图压缩同步上传图床(用户 2026-12-01 要求),
    记录直接带图床地址保存、本地文件在上传时已删;未配置或上传
    失败的部分留空,后台补传 Worker 兜底。截图的事绝不让下单
    留档失败,同步上传整体异常时按无地址落库。"""
    from ..infrastructure.persistence import ef as _ef
    if screenshot_urls is None:
        try:
            screenshot_urls = _screenshot_upload_svc.upload_paths_now(
                db.log, screenshot_paths)
        except Exception:
            screenshot_urls = {}
    first_key = next(iter(screenshot_paths), None)
    cur = conn.execute(
        "INSERT INTO TradeOrderRecords (UserName, CreatedUtc,"
        " Operation, Symbol, Lot, StopLossPrice, PendingPrice,"
        " ProfitPoint, TakeProfitPrice, Reason, News,"
        " ChartInterval, StudiesJson, EaRequest, EaResponse,"
        " ScreenshotPath, ScreenshotUrl, ReviewNotes,"
        " ChartScreenshotPathsJson, ChartScreenshotUrlsJson)"
        " VALUES ('', ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, '60', '[]', ?, ?,"
        " ?, ?, '', ?, ?)",
        (_ef.utc_text(), operation, symbol, lot, sl,
         pending_price if pending_price > 0 else None,
         profit_point if profit_point > 0 else None,
         tp if tp > 0 else None, reason, news, ea_request, ea_response,
         next(iter(screenshot_paths.values()), None),
         screenshot_urls.get(first_key) if first_key else None,
         json.dumps(screenshot_paths, ensure_ascii=False),
         json.dumps(screenshot_urls, ensure_ascii=False)))
    record_id = int(cur.lastrowid)
    for name in strategy_names:
        found = conn.execute(
            "SELECT Id FROM TradingStrategies WHERE Name=?",
            (name,)).fetchone()
        conn.execute(
            "INSERT INTO TradeOrderRecordStrategies"
            " (TradeOrderRecordId, StrategyId, StrategyName)"
            " VALUES (?, ?, ?)",
            (record_id, found["Id"] if found else 0, name))
    _link_new_record_best_effort(
        record_id, operation=operation, symbol=symbol, lot=lot,
        pending_price=pending_price, ea_response=ea_response)
    return record_id


_ORDER_OPERATIONS = {"Buy", "Sell", "DriftBuy", "DriftSell",
                     "PendingBuy", "PendingSell"}


# ---------------- 交易配置 ----------------

@app.get("/api/trade-config")
async def get_trade_config():
    """交易配置(存 sidecar 设置表):目前只有默认手数,开仓页据此
    初始化手数输入框;未配置时 default_lots 为 null,前端用内置值。"""
    raw = sidecar.get_setting("default_lots", "")
    try:
        lots = float(raw) if raw else None
    except ValueError:
        lots = None
    return {"default_lots": lots}


@app.put("/api/trade-config")
async def put_trade_config(payload: dict):
    lots = payload.get("default_lots")
    if isinstance(lots, bool) or not isinstance(lots, (int, float)):
        raise HTTPException(400, "默认手数必须是数字")
    lots = float(lots)
    if not (0 < lots <= 10000):
        raise HTTPException(400, "默认手数须大于 0 且不超过 10000")
    sidecar.set_setting("default_lots", str(lots))
    return {"ok": True, "default_lots": lots}


def _fmt_num(value: float) -> str:
    """EA 请求参数的数字格式:去尾零的定点文本(同老 .NET
    InvariantCulture 短格式口径),避免 :g 的 6 位有效数字截断价格。"""
    text = f"{float(value):.10f}".rstrip("0").rstrip(".")
    return text or "0"


@app.post("/api/trade/order")
async def trade_order(payload: dict):
    """统一开仓:全部操作经 EA 通道下单(同老 PlaceOrder 口径——
    Buy/Sell 市价、GuaBuy/GuaSell 挂单、BuyWithDriftStopLoss/
    SellWithDriftStopLoss 漂移单;路径与查询串按老 ResolveEaPath/
    BuildOrderQuery 构造,魔术码由 EA 按其自身配置盖,网页不指定)。
    带 operation 的请求按老口径校验(理由必填、止损必填、挂单/漂移单
    禁填止盈价、方向校验、策略必选),执行后一律留档到
    TradeOrderRecords。无 operation 的旧载荷保持原行为,不强制
    理由/策略。"""
    trade_enabled()
    symbol = str(payload.get("symbol", "XAUUSD") or "XAUUSD").strip() or "XAUUSD"
    operation = str(payload.get("operation", "") or "")
    legacy = operation not in _ORDER_OPERATIONS
    if legacy:
        operation = "Buy" if payload.get("direction", "buy") == "buy" \
            else "Sell"
    is_buy = operation in ("Buy", "DriftBuy", "PendingBuy")
    is_pending = operation in ("PendingBuy", "PendingSell")
    is_drift = operation in ("DriftBuy", "DriftSell")
    volume = float(payload.get("volume", payload.get("lot", 0)) or 0)
    sl = float(payload.get("sl", payload.get("stop_loss_price", 0)) or 0)
    tp = float(payload.get("tp", payload.get("take_profit_price", 0)) or 0)
    pending_price = float(payload.get("pending_price", 0) or 0)
    profit_point = float(payload.get("profit_point", 0) or 0)
    reason = str(payload.get("reason", ""))
    news = str(payload.get("news", ""))

    if not legacy:
        if not reason.strip():
            raise HTTPException(400, "请填写开仓理由。")
        if sl == 0:
            raise HTTPException(400, "请填写止损价格。")
        if tp < 0:
            raise HTTPException(400, "止盈价格不能为负数。")
        if is_pending and tp > 0:
            raise HTTPException(
                400, "挂单暂不支持止盈价格,请将止盈价格留空(0),"
                     "或改用市价开仓。")
        if is_drift and tp > 0:
            raise HTTPException(
                400, "漂移止损单请使用止盈点数,止盈价格请留空(0)。")
        if is_pending and pending_price <= 0:
            raise HTTPException(400, "请填写挂单价格。")
        if volume <= 0:
            raise HTTPException(400, "手数必须大于 0。")

    # 挂单方向校验只看挂单价、不需要终端报价,先于网关连接执行
    # (同老 ValidatePendingOrder 的无依赖口径)。
    if is_pending:
        error = _validate_pending_direction(
            is_buy, symbol, sl, pending_price)
        if error:
            raise HTTPException(400, error)

    conn = db.connect()
    try:
        strategy_names = _resolve_strategy_names(conn, payload) \
            if not legacy else []
        if not legacy and not strategy_names:
            raise HTTPException(400, "请至少选择一个策略。")

        gw = gateway(symbol)
        ea_symbol = _resolve_ea_symbol(symbol, gw)

        # 市价单方向校验(经网关只读取报价,同老口径:取不到报价放行)。
        if not legacy and not is_pending and not is_drift:
            try:
                tick = gw.tick()
                ea_symbol = _resolve_ea_symbol(symbol, gw)
                error = _validate_market_direction(
                    is_buy, ea_symbol, sl, tp, tick["bid"], tick["ask"])
                if error:
                    raise HTTPException(400, error)
            except HTTPException:
                raise
            except Exception as e:
                db.log(f"下单方向校验取报价失败,本次放行:{e}", "warn")

        # 开仓全部经 EA 通道(同老 PlaceOrder):路径按老 ResolveEaPath
        # 映射,查询串按老 BuildOrderQuery 构造(Symbol/Lot/Sl 必带;
        # 挂单加 Price、漂移加 ProfitPoint、市价加 Tp,均仅在 >0 时)。
        # 魔术码由 EA 按其自身配置(InputModel.Magic)盖,网页不指定;
        # 发送经 EaOrderService,内含 MT5 账号对账闸门。
        if is_drift:
            path = "/api/BuyWithDriftStopLoss" if is_buy \
                else "/api/SellWithDriftStopLoss"
        elif is_pending:
            path = "/api/GuaBuy" if is_buy else "/api/GuaSell"
        else:
            path = "/api/Buy" if is_buy else "/api/Sell"
        ea_request = (f"{path}?Symbol={ea_symbol}"
                      f"&Lot={_fmt_num(volume)}&Sl={_fmt_num(sl)}")
        if is_pending:
            ea_request += f"&Price={_fmt_num(pending_price)}"
        elif is_drift:
            if profit_point > 0:
                ea_request += f"&ProfitPoint={_fmt_num(profit_point)}"
        elif tp > 0:
            ea_request += f"&Tp={_fmt_num(tp)}"
        try:
            ea_response = ea_send(ea_request)
            result = {"channel": "ea", "request": ea_request,
                      "response": ea_response,
                      "success": "成功" in ea_response
                                 and "失败" not in ea_response}
        except HTTPException as e:
            ea_response = f"EA request failed: {e.detail}"
            result = {"channel": "ea", "request": ea_request,
                      "response": ea_response, "success": False}

        screenshot_paths = _extract_screenshot_paths(ea_response)
        record_id = _insert_order_record(
            conn, operation=operation, symbol=ea_symbol, lot=volume, sl=sl,
            tp=tp, pending_price=pending_price,
            profit_point=profit_point, reason=reason, news=news,
            ea_request=ea_request, ea_response=ea_response,
            screenshot_paths=screenshot_paths,
            strategy_names=strategy_names)
        conn.commit()
    finally:
        conn.close()
    db.log(f"下单 {operation} {ea_symbol} {volume}手 -> {result} "
           f"(留档 #{record_id})")
    return {**result, "record_id": record_id, "operation": operation}


@app.post("/api/trade/close")
async def trade_close(payload: dict):
    trade_enabled()
    symbol = str(payload.get("symbol", "XAUUSD"))
    result = gateway(symbol).close_position(int(payload["ticket"]))
    db.log(f"平仓 {symbol} ticket {payload['ticket']} -> {result}")
    return result


@app.get("/api/pending-orders")
async def pending_orders(symbol: str | None = None):
    """当前账户全部挂单(可按品种过滤),字段同老「当前挂单」表。"""
    gw = gateway(symbol or "XAUUSD")
    return gw.pending_orders(_resolve_ea_symbol(symbol, gw) if symbol else None)


@app.post("/api/trade/delete-order")
async def trade_delete_order(payload: dict):
    """删除指定票号的挂单(网关 TRADE_ACTION_REMOVE)。"""
    trade_enabled()
    _check_gate()
    symbol = str(payload.get("symbol", "XAUUSD") or "XAUUSD").strip() or "XAUUSD"
    ticket = int(payload["ticket"])
    result = gateway(symbol).remove_order(ticket)
    db.log(f"删除挂单 {symbol} ticket {ticket} -> {result}")
    return result


@app.post("/api/trade/modify-sltp")
async def trade_modify_sltp(payload: dict):
    """单笔改止盈止损(票号级,复刻老 ModifySlTp 语义):
    kind=position 改持仓、kind=order 改挂单;sl/tp 不传或 null 表示
    保持不变,0 表示清除,大于 0 表示设为该价。"""
    trade_enabled()
    _check_gate()
    symbol = str(payload.get("symbol", "XAUUSD") or "XAUUSD").strip() or "XAUUSD"
    kind = str(payload.get("kind", "position"))
    ticket = int(payload["ticket"])
    gw = gateway(symbol)
    if kind == "position":
        current = next((p for p in gw.positions()
                        if p["ticket"] == ticket), None)
        if current is None:
            raise HTTPException(404, "持仓不存在")
        sl = current["sl"] if payload.get("sl") is None \
            else float(payload["sl"])
        tp = current["tp"] if payload.get("tp") is None \
            else float(payload["tp"])
        result = gw.modify_sltp(ticket, sl, tp)
    elif kind == "order":
        current = next((o for o in gw.pending_orders(_resolve_ea_symbol(symbol, gw))
                        if o["ticket"] == ticket), None)
        if current is None:
            raise HTTPException(404, "挂单不存在")
        sl = current["sl"] if payload.get("sl") is None \
            else float(payload["sl"])
        tp = current["tp"] if payload.get("tp") is None \
            else float(payload["tp"])
        result = gw.modify_order_sltp(ticket, sl, tp)
    else:
        raise HTTPException(400, "kind 必须是 position 或 order")
    db.log(f"单笔改止损止盈 {symbol} {kind} ticket {ticket} -> {result}")
    return result


@app.post("/api/trade/batch-sltp")
async def trade_batch_sltp(payload: dict):
    trade_enabled()
    symbol = str(payload.get("symbol", "XAUUSD"))
    direction = 1 if payload.get("direction", "buy") == "buy" else -1
    sl = payload.get("sl")
    tp = payload.get("tp")
    result = gateway(symbol).batch_set_sltp(
        direction, float(sl) if sl is not None else None,
        float(tp) if tp is not None else None)
    db.log(f"批量改止损止盈 {symbol} -> {result}")
    return result


# ---------------- 价格提醒 ----------------
# 一次性提醒:触发后自动停用并记日志(与旧系统 PriceAlertMonitorService
# 的 fire-once 口径一致);微信/邮件通知通道在后续期次接入后挂到触发点。

def _price_alert_public(row) -> dict:
    from ..infrastructure.persistence import ef as _ef
    return {
        "id": row["Id"], "symbol": row["Symbol"],
        "direction": "above" if row["Condition"] == "Above" else "below",
        "price": float(row["TargetPrice"]), "note": row["Note"],
        "enabled": 1 if row["IsActive"] else 0,
        "created_at": _ef.utc_text(
            _ef.parse_dt(row["CreatedUtc"]) or _ef.utc_now()),
        "last_triggered_at": _ef.utc_text(
            _ef.parse_dt(row["TriggeredUtc"]) or _ef.utc_now())
        if row["TriggeredUtc"] else "",
    }


@app.get("/api/price-alerts")
async def list_price_alerts():
    conn = db.connect()
    try:
        rows = conn.execute(
            "SELECT * FROM PriceAlerts ORDER BY Id DESC").fetchall()
        return [_price_alert_public(r) for r in rows]
    finally:
        conn.close()


@app.post("/api/price-alerts")
async def create_price_alert(payload: dict):
    direction = str(payload.get("direction", "above"))
    if direction not in ("above", "below"):
        raise HTTPException(400, "direction 只能是 above/below")
    price = float(payload.get("price", 0))
    if price <= 0:
        raise HTTPException(400, "价格必须大于 0")
    symbol = str(payload.get("symbol", "XAUUSD")).upper()
    from ..infrastructure.persistence import ef as _ef
    conn = db.connect()
    try:
        cur = conn.execute(
            "INSERT INTO PriceAlerts (UserName, Symbol, Condition,"
            " TargetPrice, Note, IsActive, CreatedUtc) VALUES ('', ?,"
            " ?, ?, ?, 1, ?)",
            (symbol, "Above" if direction == "above" else "Below",
             price, str(payload.get("note", "")), _ef.utc_text()))
        conn.commit()
        return {"ok": True, "id": cur.lastrowid}
    finally:
        conn.close()


@app.put("/api/price-alerts/{alert_id}")
async def update_price_alert(alert_id: int, payload: dict):
    conn = db.connect()
    try:
        row = conn.execute("SELECT * FROM PriceAlerts WHERE Id=?",
                           (alert_id,)).fetchone()
        if row is None:
            raise HTTPException(404, "提醒不存在")
        current = _price_alert_public(row)
        enabled = int(payload.get("enabled", current["enabled"]))
        price = float(payload.get("price", current["price"]))
        note = str(payload.get("note", current["note"]))
        conn.execute(
            "UPDATE PriceAlerts SET IsActive=?, TargetPrice=?, Note=?"
            " WHERE Id=?", (enabled, price, note, alert_id))
        conn.commit()
        return {"ok": True}
    finally:
        conn.close()


@app.delete("/api/price-alerts/{alert_id}")
async def delete_price_alert(alert_id: int):
    conn = db.connect()
    try:
        conn.execute("DELETE FROM PriceAlerts WHERE Id=?", (alert_id,))
        conn.commit()
        return {"ok": True}
    finally:
        conn.close()


# ---------------- 交易策略(复盘标签库) ----------------
# 直连旧库 TradingStrategies:用户自定义的策略条目(名称+说明+启用),
# 开仓时可多选、随订单记录保存供复盘。名称全局唯一(名称 ≤100 字、
# 说明 ≤1000 字)。

def _strategy_notes() -> dict:
    """策略注意事项:主库 TradingStrategies 不改表,存 sidecar
    设置 strategy_notes(JSON,键为策略 id 字符串)。"""
    try:
        data = json.loads(sidecar.get_setting("strategy_notes", "{}"))
    except ValueError:
        data = {}
    return data if isinstance(data, dict) else {}


def _save_strategy_note(strategy_id: int, notes: str) -> None:
    data = _strategy_notes()
    text = str(notes or "")[:2000]
    if text.strip():
        data[str(strategy_id)] = text
    else:
        data.pop(str(strategy_id), None)
    sidecar.set_setting("strategy_notes",
                        json.dumps(data, ensure_ascii=False))


def _strategy_public(row, notes_map: dict | None = None) -> dict:
    from ..infrastructure.persistence import ef as _ef
    return {"id": row["Id"], "name": row["Name"],
            "description": row["Description"],
            "notes": (notes_map or {}).get(str(row["Id"]), ""),
            "enabled": 1 if row["Enabled"] else 0,
            "created_at": _ef.utc_text(
                _ef.parse_dt(row["CreatedUtc"]) or _ef.utc_now()),
            "updated_at": _ef.utc_text(
                _ef.parse_dt(row["UpdatedUtc"]) or _ef.utc_now())}


@app.get("/api/trading-strategies")
async def list_trading_strategies():
    conn = db.connect()
    try:
        rows = conn.execute(
            "SELECT * FROM TradingStrategies ORDER BY Id").fetchall()
        notes_map = _strategy_notes()
        return [_strategy_public(r, notes_map) for r in rows]
    finally:
        conn.close()


@app.post("/api/trading-strategies")
async def create_trading_strategy(payload: dict):
    name = str(payload.get("name", "")).strip()
    if not name or len(name) > 100:
        raise HTTPException(400, "名称必填且不超过 100 字")
    description = str(payload.get("description", ""))[:1000]
    from ..infrastructure.persistence import ef as _ef
    conn = db.connect()
    try:
        if conn.execute("SELECT 1 FROM TradingStrategies WHERE Name=?",
                        (name,)).fetchone():
            raise HTTPException(400, "同名策略已存在")
        stamp = _ef.utc_text()
        cur = conn.execute(
            "INSERT INTO TradingStrategies (UserName, Name,"
            " Description, Enabled, CreatedUtc, UpdatedUtc) VALUES"
            " ('', ?, ?, ?, ?, ?)",
            (name, description, int(payload.get("enabled", 1)),
             stamp, stamp))
        conn.commit()
        new_id = cur.lastrowid
        if "notes" in payload:
            _save_strategy_note(new_id, payload.get("notes", ""))
        return {"ok": True, "id": new_id}
    finally:
        conn.close()


@app.put("/api/trading-strategies/{strategy_id}")
async def update_trading_strategy(strategy_id: int, payload: dict):
    from ..infrastructure.persistence import ef as _ef
    conn = db.connect()
    try:
        row = conn.execute("SELECT * FROM TradingStrategies WHERE Id=?",
                           (strategy_id,)).fetchone()
        if row is None:
            raise HTTPException(404, "策略不存在")
        name = str(payload.get("name", row["Name"])).strip()
        if not name or len(name) > 100:
            raise HTTPException(400, "名称必填且不超过 100 字")
        if conn.execute(
                "SELECT 1 FROM TradingStrategies WHERE Name=?"
                " AND Id<>?", (name, strategy_id)).fetchone():
            raise HTTPException(400, "同名策略已存在")
        conn.execute(
            "UPDATE TradingStrategies SET Name=?, Description=?,"
            " Enabled=?, UpdatedUtc=? WHERE Id=?",
            (name, str(payload.get("description",
                                   row["Description"]))[:1000],
             int(payload.get("enabled", row["Enabled"])),
             _ef.utc_text(), strategy_id))
        conn.commit()
        if "notes" in payload:
            _save_strategy_note(strategy_id, payload.get("notes", ""))
        return {"ok": True}
    finally:
        conn.close()


@app.delete("/api/trading-strategies/{strategy_id}")
async def delete_trading_strategy(strategy_id: int):
    conn = db.connect()
    try:
        conn.execute("DELETE FROM TradingStrategies WHERE Id=?",
                     (strategy_id,))
        conn.commit()
        _save_strategy_note(strategy_id, "")
        return {"ok": True}
    finally:
        conn.close()


# ---------------- 自动交易(runner 托管) ----------------
# 表现层只做参数翻译,托管逻辑在应用服务 AutoTradeManager。

def _gateway_or_error(symbol: str) -> Mt5Gateway:
    try:
        return gateway(symbol)
    except HTTPException as e:
        raise ServiceError(str(e.detail), e.status_code)


def _trade_enabled_or_error() -> None:
    try:
        trade_enabled()
    except HTTPException as e:
        raise ServiceError(str(e.detail), e.status_code)


_autotrade = AutoTradeManager(db.connect, _gateway_or_error,
                              _trade_enabled_or_error, db.log, db.now_str)


@app.get("/api/autotrade")
async def autotrade_status():
    return _autotrade.status_all()


@app.post("/api/autotrade/start")
async def autotrade_start(payload: dict):
    try:
        _autotrade.start(str(payload.get("symbol", "XAUUSD")),
                         bool(payload.get("send", False)),
                         bool(payload.get("trailing", False)))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    return {"ok": True}


@app.post("/api/autotrade/stop")
async def autotrade_stop(payload: dict):
    try:
        _autotrade.stop(str(payload.get("symbol", "XAUUSD")))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    return {"ok": True}


# ---------------- EA 通信 ----------------
# 对应 .NET 版 EaCommunication 页 + EaOrderClient + 通信设置服务:
# 设置存 DB 单行、现读现用、改动即时生效;WS 客户端随应用启动拉起
# (独立线程 + 事件循环,协议见 openorders/ea.py)。

def _ea_settings_row():
    conn = db.connect()
    try:
        row = conn.execute(
            "SELECT * FROM EaCommunicationSettings ORDER BY Id"
            " LIMIT 1").fetchone()
        if row is None:
            return None
        return {"ws_token": row["WsToken"], "ws_host": row["WsHost"],
                "ws_port": row["WsPort"],
                "updated_at": row["UpdatedUtc"]}
    finally:
        conn.close()


def _ea_settings_save(token: str, host: str, port: int) -> None:
    from ..infrastructure.persistence import ef as _ef
    conn = db.connect()
    try:
        row = conn.execute(
            "SELECT Id FROM EaCommunicationSettings ORDER BY Id"
            " LIMIT 1").fetchone()
        if row is None:
            conn.execute(
                "INSERT INTO EaCommunicationSettings (WsToken,"
                " WsHost, WsPort, UpdatedBy, UpdatedUtc) VALUES"
                " (?, ?, ?, 'python', ?)",
                (token, host, port, _ef.utc_text()))
        else:
            conn.execute(
                "UPDATE EaCommunicationSettings SET WsToken=?,"
                " WsHost=?, WsPort=?, UpdatedBy='python',"
                " UpdatedUtc=? WHERE Id=?",
                (token, host, port, _ef.utc_text(), row["Id"]))
        conn.commit()
    finally:
        conn.close()


def _ea_provider():
    """解析当前生效的 (令牌, 主机, 端口):未保存逐项回退默认值。"""
    row = _ea_settings_row()
    token = row["ws_token"].strip() if row else ""
    host = (row["ws_host"].strip()
            if row and row["ws_host"].strip() else ea_proto.DEFAULT_WS_HOST)
    port = (row["ws_port"]
            if row and row["ws_port"] > 0 else ea_proto.DEFAULT_WS_PORT)
    return token, host, port


_ea_client = EaWsClient(_ea_provider, logger=db.log,
                         event_handler=_handle_ea_event)

# 应用服务组装(组合根):账号服务提供对账闸门,EA 订单服务经闸门发送,
# 账号服务的切换后重推反过来经 EA 订单服务发送。
_accounts = Mt5AccountService(db.connect, _ea_client.status, db.log)
_ea_orders = EaOrderService(_ea_client, _accounts.block_reason)
_accounts.bind_ea_orders(_ea_orders)


def ea_send(request: str) -> str:
    """表现层适配:把 EA 订单服务的结果/异常翻译为 HTTP 语义。"""
    try:
        return _ea_orders.send(request)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.get("/api/ea/settings")
async def get_ea_settings():
    row = _ea_settings_row()
    token, host, port = _ea_provider()
    return {
        "has_token": bool(token),
        "ws_token_masked": ea_proto.mask_token(token),
        "ws_host": host,
        "ws_port": port,
        "updated_at": row["updated_at"] if row else "",
    }


@app.put("/api/ea/settings")
async def put_ea_settings(payload: dict):
    row = _ea_settings_row()
    try:
        if "ws_token" in payload:
            token = ea_proto.validate_ws_token(payload.get("ws_token"))
            if not token:
                raise HTTPException(400, "令牌不能为空;如需停用请清除设置。")
        else:
            token = row["ws_token"] if row else ""
        host = (ea_proto.validate_ws_host(payload.get("ws_host"))
                if "ws_host" in payload else (row["ws_host"] if row else ""))
        port = (ea_proto.validate_ws_port(payload.get("ws_port"))
                if "ws_port" in payload else (row["ws_port"] if row else 0))
    except ValueError as e:
        raise HTTPException(400, str(e))
    _ea_settings_save(token, host, port)
    db.log("EA 通信设置已保存")
    return {"ok": True}


@app.post("/api/ea/settings/generate-token")
async def generate_ea_token():
    """生成并立即保存新令牌;完整令牌只在本次响应里返回一次,供抄到 EA 侧。"""
    token = ea_proto.generate_ws_token()
    row = _ea_settings_row()
    _ea_settings_save(token, row["ws_host"] if row else "",
                      row["ws_port"] if row else 0)
    db.log("EA WebSocket 令牌已重新生成")
    return {"ok": True, "token": token}


@app.post("/api/ea/settings/reset")
async def reset_ea_settings():
    _ea_settings_save("", "", 0)
    db.log("EA 通信设置已清除")
    return {"ok": True}


@app.get("/api/ea/status")
async def ea_status():
    _, host, port = _ea_provider()
    status = _ea_client.status()
    status["endpoint"] = f"{host}:{port}"
    return status


@app.post("/api/ea/test")
async def ea_test():
    """只读往返测试(同 .NET 设置页):取 XAUUSD 指标数据验证通道。"""
    ea_symbol = _resolve_ea_symbol("XAUUSD")
    payload = ea_send(f"/api/GetIndicatorData?Symbol={ea_symbol}")
    return {"ok": True, "bytes": len(payload), "preview": payload[:200]}


@app.post("/api/ea/request")
async def ea_request(payload: dict):
    request = str(payload.get("request", "")).strip()
    if not request.startswith("/api/"):
        raise HTTPException(400, "请求文本须以 /api/ 开头")
    return {"response": ea_send(request)}


def _push_config_payload_to_ea(symbol: str, config_json: str) -> dict:
    """按成帧协议把指定 JSON 载荷经 WebSocket 发送到 SuperEa /api/SetStrategyConfig。"""
    from urllib.parse import quote
    request = (f"/api/SetStrategyConfig?Symbol={quote(symbol)}\n"
               f"{config_json}")
    response = ea_send(request)
    if not response.strip():
        return {"ok": False,
                "message": "EA 返回空应答:当前 EA 版本可能尚未支持 "
                           "/api/SetStrategyConfig 路由。",
                "response": response}
    ok = '"Success":true' in response.replace(" ", "")
    return {"ok": ok,
            "message": "EA 已确认接收配置。" if ok else "EA 未确认成功,见原始应答。",
            "response": response}


def _push_config_to_ea(symbol: str) -> dict:
    """把已保存的品种配置推送到 EA(同 .NET PushAsync 的成帧与口径),
    配置页与微信页共用。"""
    conn = db.connect()
    try:
        config_json = configs_repo.get_payload_text(conn, symbol)
    finally:
        conn.close()
    if config_json is None:
        raise HTTPException(404, "该品种尚未保存配置,请先保存后再发送到 EA。")
    return _push_config_payload_to_ea(symbol, config_json)


@app.post("/api/ea/push-config")
async def ea_push_config(payload: dict):
    symbol = str(payload.get("symbol", "XAUUSD")).upper()
    return _push_config_to_ea(symbol)


@app.post("/api/ea/command")
async def ea_command(payload: dict):
    """手动命令白名单(同 SuperEaConfigController command 端点):
    命令名先经白名单构造为 EA 路由文本,不接受页面直接指定路由。"""
    request, error = ea_proto.build_command_request(
        payload.get("command"), payload.get("argument"))
    if error:
        raise HTTPException(400, error)
    response = ea_send(request)
    db.log(f"EA 命令 {payload.get('command')} -> {request} -> {response[:120]}")
    return {"request": request, "response": response}


@app.post("/api/ea/batch-tpsl")
async def ea_batch_tpsl(payload: dict):
    """经 EA 批量设置某品种某方向全部持仓的止盈止损(同 .NET 路由)。"""
    raw_symbol = payload.get("symbol")
    resolved_symbol = _resolve_ea_symbol(str(raw_symbol)) if raw_symbol else raw_symbol
    request, error = ea_proto.build_batch_tpsl_request(
        resolved_symbol, payload.get("direction"),
        payload.get("stop_loss_price"), payload.get("take_profit_price"))
    if error:
        raise HTTPException(400, error)
    response = ea_send(request)
    db.log(f"EA 批量止盈止损 {request} -> {response[:120]}")
    return {"request": request, "response": response}


# ---------------- 交易订单记录 ----------------
# 直连旧库 TradeOrderRecords(+ TradeOrderRecordStrategies 策略名
# 快照):下单留档(操作/品种/手数/止损止盈/理由/新闻/所选策略/EA
# 请求与应答),事后补复盘笔记与截图链接。

def _record_public(row) -> dict:
    from ..infrastructure.persistence import ef as _ef
    return {
        "id": row["Id"],
        "created_at": _ef.utc_text(
            _ef.parse_dt(row["CreatedUtc"]) or _ef.utc_now()),
        "operation": row["Operation"], "symbol": row["Symbol"],
        "lot": row["Lot"], "stop_loss_price": row["StopLossPrice"],
        "pending_price": row["PendingPrice"],
        "profit_point": row["ProfitPoint"],
        "take_profit_price": row["TakeProfitPrice"],
        "reason": row["Reason"], "news": row["News"],
        "chart_interval": row["ChartInterval"],
        "studies_json": row["StudiesJson"],
        "ea_request": row["EaRequest"], "ea_response": row["EaResponse"],
        "screenshot_path": row["ScreenshotPath"],
        "screenshot_url": row["ScreenshotUrl"],
        "review_notes": row["ReviewNotes"],
        "screenshot_paths": _record_screenshot_paths(row),
        "screenshot_urls": _read_screenshot_map(
            row["ChartScreenshotUrlsJson"]),
    }


def _record_screenshot_paths(row) -> dict:
    """记录的周期->本地截图路径:优先 ChartScreenshotPathsJson;
    老记录只有单张 ScreenshotPath 时按 H1 兜底(同老
    TradeOrderScreenshots.GetPaths 兼容旧字段的口径)。"""
    paths = _read_screenshot_map(row["ChartScreenshotPathsJson"])
    if not paths and row["ScreenshotPath"]:
        paths = {"H1": row["ScreenshotPath"]}
    return paths


def _read_screenshot_map(text) -> dict:
    """读截图归档 JSON(周期->路径/地址),损坏或非对象一律返回空字典
    (同老 TradeOrderScreenshots.ReadMap)。"""
    try:
        data = json.loads(text or "{}")
    except ValueError:
        return {}
    if not isinstance(data, dict):
        return {}
    return {str(k).strip().upper(): str(v).strip()
            for k, v in data.items()
            if isinstance(v, str) and str(v).strip()}


def _record_with_strategies(conn, row) -> dict:
    item = _record_public(row)
    names = conn.execute(
        "SELECT StrategyName FROM TradeOrderRecordStrategies"
        " WHERE TradeOrderRecordId=? ORDER BY Id",
        (row["Id"],)).fetchall()
    item["strategy_names"] = [n["StrategyName"] for n in names]
    return item


@app.get("/api/order-records")
async def list_order_records(symbol: str | None = None,
                             keyword: str | None = None,
                             page: int = 1, page_size: int = 20):
    """订单记录分页查询:keyword 按「品种或操作」关键字模糊搜
    (同老 TradeOrdersController),返回 items/total/page/page_size。"""
    page = max(1, page)
    page_size = max(1, min(page_size, 100))
    conn = db.connect()
    try:
        where = " WHERE 1=1"
        args: list = []
        if symbol:
            where += " AND Symbol=?"
            args.append(symbol.upper())
        if keyword:
            where += " AND (Symbol LIKE ? OR Operation LIKE ?)"
            args.append(f"%{keyword}%")
            args.append(f"%{keyword}%")
        total = conn.execute(
            f"SELECT COUNT(*) AS c FROM TradeOrderRecords{where}",
            args).fetchone()["c"]
        rows = conn.execute(
            f"SELECT * FROM TradeOrderRecords{where}"
            " ORDER BY Id DESC LIMIT ? OFFSET ?",
            (*args, page_size, (page - 1) * page_size)).fetchall()
        items = [_record_with_strategies(conn, r) for r in rows]
        meta = _enrich_record_items(conn, rows, items)
        return {"items": items, "total": total, "page": page,
                "page_size": page_size, **meta}
    finally:
        conn.close()


@app.get("/api/order-records/{record_id}")
async def get_order_record(record_id: int):
    conn = db.connect()
    try:
        row = conn.execute(
            "SELECT * FROM TradeOrderRecords WHERE Id=?",
            (record_id,)).fetchone()
        if row is None:
            raise HTTPException(404, "记录不存在")
        item = _record_with_strategies(conn, row)
        meta = _enrich_record_items(conn, [row], [item])
        item.update(meta)
        return item
    finally:
        conn.close()


@app.post("/api/order-records")
async def create_order_record(payload: dict):
    from ..infrastructure.persistence import ef as _ef
    conn = db.connect()
    try:
        cur = conn.execute(
            "INSERT INTO TradeOrderRecords (UserName, CreatedUtc,"
            " Operation, Symbol, Lot, StopLossPrice, PendingPrice,"
            " ProfitPoint, TakeProfitPrice, Reason, News,"
            " ChartInterval, StudiesJson, EaRequest, EaResponse,"
            " ScreenshotPath, ScreenshotUrl, ReviewNotes,"
            " ChartScreenshotPathsJson, ChartScreenshotUrlsJson)"
            " VALUES ('', ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?,"
            " ?, ?, ?, '{}', '{}')",
            (_ef.utc_text(), str(payload.get("operation", "")),
             str(payload.get("symbol", "")).upper(),
             float(payload.get("lot", 0)),
             float(payload.get("stop_loss_price", 0)),
             payload.get("pending_price"), payload.get("profit_point"),
             payload.get("take_profit_price"),
             str(payload.get("reason", "")), str(payload.get("news", "")),
             str(payload.get("chart_interval", "60")),
             json.dumps(payload.get("studies", []), ensure_ascii=False),
             str(payload.get("ea_request", "")),
             str(payload.get("ea_response", "")),
             payload.get("screenshot_path"), payload.get("screenshot_url"),
             str(payload.get("review_notes", ""))))
        record_id = cur.lastrowid
        for name in payload.get("strategy_names", []):
            found = conn.execute(
                "SELECT Id FROM TradingStrategies WHERE Name=?",
                (str(name),)).fetchone()
            conn.execute(
                "INSERT INTO TradeOrderRecordStrategies"
                " (TradeOrderRecordId, StrategyId, StrategyName)"
                " VALUES (?, ?, ?)",
                (record_id, found["Id"] if found else 0, str(name)))
        conn.commit()
        return {"ok": True, "id": record_id}
    finally:
        conn.close()


@app.put("/api/order-records/{record_id}")
async def update_order_record(record_id: int, payload: dict):
    conn = db.connect()
    try:
        row = conn.execute(
            "SELECT * FROM TradeOrderRecords WHERE Id=?",
            (record_id,)).fetchone()
        if row is None:
            raise HTTPException(404, "记录不存在")
        conn.execute(
            "UPDATE TradeOrderRecords SET ReviewNotes=?,"
            " ScreenshotUrl=? WHERE Id=?",
            (str(payload.get("review_notes", row["ReviewNotes"])),
             payload.get("screenshot_url", row["ScreenshotUrl"]),
             record_id))
        conn.commit()
        return {"ok": True}
    finally:
        conn.close()


# ---------------- 订单截图(手动上传/补传) ----------------
# EA 自动截图由图床补传 Worker 处理(见
# application/screenshot_upload.py:上传图床存 URL 后删本地);
# 这里是本站手动上传/补传:图片以 base64 JSON 上传(避免引入
# python-multipart 依赖),存主库同目录的 order_screenshots/ 下,
# 文件名写进 ChartScreenshotPathsJson 的 MANUAL* 键。

_SCREENSHOT_DIR_NAME = "order_screenshots"
_SCREENSHOT_EXTS = {".png", ".jpg", ".jpeg", ".gif", ".webp"}
_SCREENSHOT_MAX_BYTES = 10 * 1024 * 1024


def _screenshot_dir() -> Path:
    directory = Path(db.db_path()).parent / _SCREENSHOT_DIR_NAME
    directory.mkdir(parents=True, exist_ok=True)
    return directory


@app.post("/api/order-records/{record_id}/screenshots")
async def upload_order_screenshot(record_id: int, payload: dict):
    import base64
    import binascii
    import secrets as _secrets
    filename = str(payload.get("filename", "screenshot.png"))
    ext = Path(filename).suffix.lower()
    if ext not in _SCREENSHOT_EXTS:
        raise HTTPException(400, "只支持 png/jpg/gif/webp 图片")
    try:
        raw = base64.b64decode(str(payload.get("data_base64", "")),
                               validate=True)
    except (binascii.Error, ValueError):
        raise HTTPException(400, "图片数据不是合法 base64")
    if not raw or len(raw) > _SCREENSHOT_MAX_BYTES:
        raise HTTPException(400, "图片为空或超过 10MB")
    conn = db.connect()
    try:
        row = conn.execute(
            "SELECT * FROM TradeOrderRecords WHERE Id=?",
            (record_id,)).fetchone()
        if row is None:
            raise HTTPException(404, "记录不存在")
        stored = f"{record_id}_{_secrets.token_hex(6)}{ext}"
        (_screenshot_dir() / stored).write_bytes(raw)
        paths = _read_screenshot_map(row["ChartScreenshotPathsJson"])
        n = 1
        while f"MANUAL{n}" in paths:
            n += 1
        key = f"MANUAL{n}"
        paths[key] = stored
        conn.execute(
            "UPDATE TradeOrderRecords SET ChartScreenshotPathsJson=?,"
            " ScreenshotPath=COALESCE(ScreenshotPath, ?) WHERE Id=?",
            (json.dumps(paths, ensure_ascii=False), stored, record_id))
        conn.commit()
        return {"ok": True, "key": key, "filename": stored,
                "screenshot_paths": paths}
    finally:
        conn.close()


@app.get("/api/order-records/{record_id}/screenshots/{name}")
async def get_order_screenshot(record_id: int, name: str):
    if Path(name).name != name:
        raise HTTPException(404, "截图不存在")
    target = _screenshot_dir() / name
    if not target.is_file():
        raise HTTPException(404, "截图不存在")
    return FileResponse(target)


@app.get("/api/order-records/{record_id}/screenshots/ea/{tf}")
async def get_order_ea_screenshot(record_id: int, tf: str):
    """EA 自动截图查看(兜底):图床补传 Worker 上传成功后本地
    文件会删除、页面走图床外链;上传完成前或图床未配置时,经
    这里按记录存档的路径同机直读本地文件,让图先能看见。路径
    只取该记录自己的存档、只认图片扩展名,不接受请求方路径。"""
    conn = db.connect()
    try:
        row = conn.execute(
            "SELECT ChartScreenshotPathsJson, ScreenshotPath"
            " FROM TradeOrderRecords WHERE Id=?",
            (record_id,)).fetchone()
    finally:
        conn.close()
    if row is None:
        raise HTTPException(404, "记录不存在")
    raw = _record_screenshot_paths(row).get(tf.strip().upper())
    if not raw:
        raise HTTPException(404, "截图不存在")
    target = Path(raw)
    if target.suffix.lower() not in _SCREENSHOT_EXTS:
        raise HTTPException(404, "截图不存在")
    if not target.is_file():
        raise HTTPException(404, "截图文件不存在")
    return FileResponse(target)


@app.delete("/api/order-records/{record_id}")
async def delete_order_record(record_id: int):
    conn = db.connect()
    try:
        conn.execute("DELETE FROM TradeOrderRecords WHERE Id=?",
                     (record_id,))
        conn.execute(
            "DELETE FROM TradeOrderRecordStrategies"
            " WHERE TradeOrderRecordId=?", (record_id,))
        conn.commit()
        try:
            record_pnl_svc.delete_link(sidecar, record_id)
        except Exception:
            pass
        return {"ok": True}
    finally:
        conn.close()


# ---------------- MT5 账号与 MCP 配置 ----------------
# 表现层:配置/档案的 CRUD 与状态/切换端点;切换与对账逻辑在应用服务
# Mt5AccountService(见 application/accounts.py,对应 .NET 9392b22 口径:
# 密码不落库、对账闸门登录号级精确核对、消费方钉当前档案的 MCP 配置)。

def _mcp_config_public(item: dict) -> dict:
    item = dict(item)
    token = item.pop("token", None)
    item["token_masked"] = ea_proto.mask_token(token or "")
    item["has_token"] = token is not None
    # 编辑表单回显已存令牌(密码形式展示、可切换明文查看),
    # 按用户明确要求一并返回明文;页面均为登录后可见。
    item["token"] = token or ""
    return item


@app.get("/api/mcp-configs")
async def list_mcp_configs():
    conn = db.connect()
    try:
        return [_mcp_config_public(d)
                for d in ai_configs.list_mcp_configs(conn)]
    finally:
        conn.close()


@app.post("/api/mcp-configs")
async def create_mcp_config(payload: dict):
    name = str(payload.get("name", "")).strip()
    url = str(payload.get("url", "")).strip()
    if not name or not url:
        raise HTTPException(400, "名称与端点地址必填")
    conn = db.connect()
    try:
        new_id = ai_configs.create_mcp_config(
            conn, name, url, str(payload.get("token", "")),
            bool(payload.get("enabled", True)))
        conn.commit()
        return {"ok": True, "id": new_id}
    finally:
        conn.close()


@app.put("/api/mcp-configs/{config_id}")
async def update_mcp_config(config_id: int, payload: dict):
    conn = db.connect()
    try:
        row = ai_configs.get_mcp_config(conn, config_id)
        if row is None:
            raise HTTPException(404, "MCP 配置不存在")
        token = row["token"]
        if "token" in payload:
            token = str(payload["token"])
        ai_configs.update_mcp_config(
            conn, config_id,
            str(payload.get("name", row["name"])),
            str(payload.get("url", row["url"])), token,
            bool(payload.get("enabled", row["enabled"])))
        conn.commit()
        return {"ok": True}
    finally:
        conn.close()


@app.post("/api/mcp-configs/{config_id}/test")
async def test_mcp_config(config_id: int):
    """测试某个 MCP 配置是否正常:连上去 initialize + 列工具。"""
    config = _accounts.get_mcp_config(config_id)
    if config is None:
        raise HTTPException(404, "MCP 配置不存在")
    from ..infrastructure.mcp_client import McpClient
    client = McpClient(config["url"], config["token"] or "",
                       timeout=15.0)
    try:
        info = client.initialize()
        tools = client.list_tools()
    except Exception as e:
        return {"ok": False, "error": str(e)}
    server = {}
    if isinstance(info, dict):
        server = info.get("serverInfo") or {}
    return {"ok": True, "server": server,
            "tool_count": len(tools),
            "tools": [t.get("name", "") for t in tools][:100]}


@app.delete("/api/mcp-configs/{config_id}")
async def delete_mcp_config(config_id: int):
    conn = db.connect()
    try:
        used = conn.execute(
            "SELECT COUNT(*) AS n FROM Mt5AccountProfiles"
            " WHERE McpConfigurationId=?", (config_id,)).fetchone()
        if used["n"]:
            raise HTTPException(400, "该 MCP 配置仍被账号档案引用,不能删除")
        ai_configs.delete_mcp_config(conn, config_id)
        conn.commit()
        return {"ok": True}
    finally:
        conn.close()


@app.get("/api/mt5-accounts")
async def list_mt5_accounts():
    return _accounts.list_profiles()


@app.post("/api/mt5-accounts")
async def create_mt5_account(payload: dict):
    login = str(payload.get("login", "")).strip()
    server = str(payload.get("server", "")).strip()
    config_id = payload.get("mcp_configuration_id")
    if not login or not server or not config_id:
        raise HTTPException(400, "登录号、服务器与 MCP 配置必填")
    if _accounts.get_mcp_config(int(config_id)) is None:
        raise HTTPException(400, "所选 MCP 配置不存在")
    new_id = _accounts.create_profile(
        str(payload.get("name", "")), login, server, int(config_id))
    return {"ok": True, "id": new_id}


@app.put("/api/mt5-accounts/{profile_id}")
async def update_mt5_account(profile_id: int, payload: dict):
    try:
        _accounts.update_profile(profile_id, payload)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    return {"ok": True}


@app.delete("/api/mt5-accounts/{profile_id}")
async def delete_mt5_account(profile_id: int):
    _accounts.delete_profile(profile_id)
    _accounts.invalidate_cache()
    return {"ok": True}


@app.get("/api/mt5-accounts/status")
async def mt5_account_status():
    return _accounts.account_status()


@app.post("/api/mt5-accounts/{profile_id}/switch")
async def switch_mt5_account(profile_id: int, payload: dict):
    """切换当前终端账号:密码只用于当次 login 调用,不落库不写日志。"""
    try:
        return _accounts.switch(profile_id,
                                str(payload.get("password", "")))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


# ---------------- AI 助手 ----------------

from ..application import attachments as attachments_svc
from ..application.assistant import AssistantService
from ..infrastructure.mcp_client import (McpClient, find_tool,
                                         parse_json_text)

_assistant = AssistantService(db.connect)

# TradeX 内置 MCP:无需配置,站内 Agent 自动挂载;报价走 MT5 网关
from ..application.tradex_mcp import TradeXMcpService
_tradex_mcp = TradeXMcpService(
    _tradex, quote_fn=lambda sym: gateway(sym).quote())
_assistant.tradex_mcp = _tradex_mcp


def _assistant_context(kind: str) -> str:
    """对话内只读上下文:从 MT5 网关取账户/持仓快照拼成提示文本
    (muse2api 不支持 tool_calls 时的降级替代,模型不能主动调
    工具,只能用随消息注入的只读数据)。"""
    if kind == "account":
        info = gateway("XAUUSD", require_symbol=False).account()
        return ("【实时只读数据:MT5 账户】\n"
                + json.dumps(info, ensure_ascii=False, default=str))
    if kind == "positions":
        rows = gateway("XAUUSD").positions()
        return ("【实时只读数据:当前全部持仓】\n"
                + json.dumps(rows, ensure_ascii=False, default=str))
    return ""


# 已知品种表(识别消息里提到的品种,按出现顺序取,最多 2 个)
_MCP_SYMBOLS = ("XAUUSD", "XAGUSD", "EURUSD", "GBPUSD", "USDJPY",
                "USDCHF", "AUDUSD", "USDCAD", "NZDUSD", "EURGBP",
                "GBPJPY", "EURJPY", "BTCUSD", "ETHUSD", "US30",
                "NAS100", "SPX500", "USOIL", "UKOIL")
_MCP_SYMBOL_ALIASES = (
    ("黄金", "XAUUSD"), ("金价", "XAUUSD"), ("现货黄金", "XAUUSD"),
    ("伦敦金", "XAUUSD"), ("白银", "XAGUSD"), ("银价", "XAGUSD"),
    ("原油", "USOIL"), ("美油", "USOIL"), ("布油", "UKOIL"),
    ("比特币", "BTCUSD"), ("以太坊", "ETHUSD"), ("纳指", "NAS100"),
    ("道指", "US30"), ("标普", "SPX500"), ("欧美", "EURUSD"),
    ("镑美", "GBPUSD"), ("美日", "USDJPY"),
)
_MCP_ACCOUNT_KEYWORDS = ("账户", "账号", "余额", "净值", "持仓", "仓位",
                         "浮盈", "浮亏", "盈亏", "保证金", "爆仓",
                         "订单", "挂单", "平仓", "多单", "空单",
                         "手数", "止损", "止盈")
_MCP_MARKET_KEYWORDS = ("行情", "盘面", "走势", "趋势", "K线", "k线",
                        "价格", "报价", "现价", "价位", "点差", "最新价",
                        "做多", "做空", "多头", "空头", "多空", "入场",
                        "点位", "支撑", "阻力", "突破", "结构", "形态",
                        "下降", "上涨", "下跌", "反弹", "回调",
                        "SMC", "Smc", "smc", "ICT", "Ict", "ict",
                        "Pinbar", "pinbar")
_MCP_CAPABILITY_KEYWORDS = ("MCP", "mcp", "MT5", "mt5", "工具",
                            "接入")
_MCP_CONTEXT_LIMIT = 14000
# 周期识别:消息里写明的周期优先(用户点名 1h/4h/1D 就按点名拉),
# 没写明时默认 H1+M15。每周期:(单根秒数, 注入的最近根数)。
_MCP_PERIOD_SPECS = {
    "M1": (60, 60), "M5": (300, 60), "M15": (900, 60),
    "M30": (1800, 60), "H1": (3600, 60), "H4": (14400, 60),
    "D1": (86400, 60), "W1": (604800, 40),
}
_MCP_PERIOD_ALIASES = (
    (("M1", "1M", "1分钟", "1分"), "M1"),
    (("M5", "5M", "5分钟", "5分"), "M5"),
    (("M15", "15M", "15分钟"), "M15"),
    (("M30", "30M", "30分钟", "半小时"), "M30"),
    (("H1", "1H", "1小时", "小时线", "1时"), "H1"),
    (("H4", "4H", "4小时", "4时"), "H4"),
    (("D1", "1D", "日线", "天线", "日K", "每日"), "D1"),
    (("W1", "1W", "周线", "周K"), "W1"),
)
_MCP_DEFAULT_PERIODS = ("H1", "M15")


def _mcp_detect_symbols(text: str) -> list:
    """从一段文本里按出现顺序识别品种(代码或中文别名),去重。"""
    text = text or ""
    upper = text.upper()
    hits = []
    for sym in _MCP_SYMBOLS:
        pos = upper.find(sym)
        if pos >= 0:
            hits.append((pos, sym))
    for alias, sym in _MCP_SYMBOL_ALIASES:
        pos = text.find(alias)
        if pos >= 0:
            hits.append((pos, sym))
    hits.sort()
    symbols = []
    for _, sym in hits:
        if sym not in symbols:
            symbols.append(sym)
    return symbols


def _mcp_detect_periods(text: str) -> list:
    """从一段文本里按出现顺序识别周期(M15/1h/4小时/日线…),去重。
    按跨度贪心取不重叠命中(同位置取更长的别名),避免「M15」里
    再误检出「M1」、「15M」里误检出「5M」。"""
    text = text or ""
    upper = text.upper()
    spans = []
    for aliases, period in _MCP_PERIOD_ALIASES:
        for alias in aliases:
            haystack = (text if any("一" <= ch <= "鿿" for ch in alias)
                        else upper)
            start = 0
            while True:
                pos = haystack.find(alias, start)
                if pos < 0:
                    break
                spans.append((pos, pos + len(alias), period))
                start = pos + 1
    spans.sort(key=lambda s: (s[0], -(s[1] - s[0])))
    periods = []
    taken_until = -1
    for start, end, period in spans:
        if start < taken_until:
            continue
        taken_until = end
        if period not in periods:
            periods.append(period)
    return periods


def _resolve_assistant_mcp_config(conn):
    """解析 AI 助手应使用的启用态 MCP 配置:
    优先当前激活 MT5 账号档案绑定的已启用 MCP,其次取第一条已启用 MCP;
    同时返回库中是否存在任意 MCP 配置(用于区分未配置 vs 已配置但停用)。"""
    active = _accounts.active_profile()
    config = None
    if active and active.get("mcp_configuration_id"):
        candidate = ai_configs.get_mcp_config(
            conn, int(active["mcp_configuration_id"]))
        if candidate is not None and candidate.get("enabled"):
            config = candidate
    if config is None:
        config = ai_configs.first_enabled_mcp(conn)
    any_config = bool(ai_configs.list_mcp_configs(conn)) if config is None else True
    return config, any_config


def _mcp_status_note() -> str:
    """MCP 接入状态注记(只查配置库,不连 MCP):用户问起
    MCP/工具能不能用时让模型如实回答,而不是按通用口径
    误报「本会话没有 MCP 工具、需要先在客户端接入」。"""
    conn = db.connect()
    try:
        config, any_config = _resolve_assistant_mcp_config(conn)
    finally:
        conn.close()
    if config is not None:
        return (
            "【重要系统说明:本会话已接入 MT5 MCP(配置名「"
            + str(config.get("name") or "mt5")
            + "」,已启用),这是确定事实。你没有工具调用列表,"
            "但不需要:当用户询问行情、盘面、账户或持仓时,"
            "系统会在你回答前把 MCP 的实时数据直接提供到"
            "对话里,你用那些数据回答。当用户问你能否调用"
            " MCP 时,必须回答:可以,本会话已接入 MT5 MCP,"
            "你问行情我就能给你实时数据。禁止声称没有接入"
            " MCP,禁止让用户去客户端接入或开放工具。"
            "本条消息没有触发数据拉取。】")
    if any_config:
        return (
            "【系统注记:系统里有 MCP 配置,但没有一条处于启用"
            "状态,所以暂时拉不到实时数据。若用户问起,请提醒"
            "他到「AI 配置」的 MCP 配置里把配置启用。】")
    return (
        "【系统注记:系统里尚未配置 MCP 数据源。若用户问起,"
        "请说明需要在「AI 配置」里添加并启用 MT5 MCP 后,"
        "才能在对话里用上实时行情数据。】")


def _assistant_mcp_context_stream(content: str, history_texts=()):
    """发送前从已配置的 MT5 MCP 实时拉只读数据(账户/持仓/行情/K 线),
    以生成器形式逐个产出 tool_call / tool_result 过程事件,最后产出
    {"type": "context", "text": ...} 供模型注入(降级模式与原生模式同样
    在聊天界面可见每一步调用的 MCP 方法、参数、耗时与结果)。"""
    text = content or ""
    symbols = _mcp_detect_symbols(text)
    symbol_source = text if symbols else ""
    if not symbols:
        for past in history_texts or ():
            found = _mcp_detect_symbols(past)
            if found:
                symbols = found
                symbol_source = past
                break
    if not symbols:
        # 整段对话都没点名品种、但明显在聊行情时,默认按黄金
        # (本系统的主品种)拉数据——用户常默认「就是看黄金」,
        # 不点名时若直接不注入,模型会误报没有 MCP。
        market_talk = any(
            kw in t for t in [text, *(history_texts or ())]
            for kw in _MCP_MARKET_KEYWORDS)
        if market_talk:
            symbols = ["XAUUSD"]
    symbols = symbols[:2]
    want_account = any(kw in text for kw in _MCP_ACCOUNT_KEYWORDS)
    if not symbols and not want_account:
        # 没有行情意图时不拉数据;但用户问起 MCP 本身能不能用
        # 时给一条状态注记(只查库、不发网络请求),不然模型
        # 会按通用口径误报「本会话没有 MCP 工具」。
        if any(kw in text for kw in _MCP_CAPABILITY_KEYWORDS):
            yield {"type": "context", "text": _mcp_status_note()}
            return
        yield {"type": "context", "text": ""}
        return
    periods = _mcp_detect_periods(text)
    if not periods and symbol_source and symbol_source != text:
        periods = _mcp_detect_periods(symbol_source)
    if not periods:
        periods = list(_MCP_DEFAULT_PERIODS)
    periods = periods[:3] if len(symbols) <= 1 else periods[:2]
    conn = db.connect()
    try:
        config, any_config = _resolve_assistant_mcp_config(conn)
    finally:
        conn.close()
    if config is None:
        if any_config:
            raise RuntimeError(
                "MCP 配置存在但没有一条处于启用状态,"
                "请到「AI 配置」的 MCP 配置里启用它")
        yield {
            "type": "context",
            "text": (
                "【系统注记:本次未注入实时数据——系统里尚未配置"
                " MCP 数据源。若用户询问实时行情/账户,请说明需要在"
                "「AI 配置」里添加并启用 MT5 MCP 后才能拉取实时"
                "数据,不要编造价格。】"),
        }
        return
    if config["token"] is None:
        raise RuntimeError(
            "MCP 令牌读不到，请在「MCP 配置」页重新录入一次令牌")
    server_name = str(config.get("name") or "MT5 MCP")
    client = McpClient(config["url"], config["token"] or "",
                       timeout=15)
    tools = client.list_tools()
    seq = 0

    def _run_tool(tool, args):
        nonlocal seq
        if tool is None:
            return None, None, []
        seq += 1
        call_id = f"prefetch_{seq}"
        tname = tool["name"]
        events = [{
            "type": "tool_call",
            "id": call_id,
            "server": server_name,
            "name": tname,
            "arguments": args,
            "mode": "prefetch",
        }]
        started = time.monotonic()
        try:
            body, is_error = client.call_tool(tname, args)
            elapsed_ms = int((time.monotonic() - started) * 1000)
            body_text = str(body or "")
            events.append({
                "type": "tool_result",
                "id": call_id,
                "server": server_name,
                "name": tname,
                "ok": not is_error,
                "duration_ms": elapsed_ms,
                "mode": "prefetch",
                "result": body_text[:4000],
            })
            if is_error:
                return None, RuntimeError(body_text[:200]), events
            return body_text, None, events
        except Exception as e:
            elapsed_ms = int((time.monotonic() - started) * 1000)
            events.append({
                "type": "tool_result",
                "id": call_id,
                "server": server_name,
                "name": tname,
                "ok": False,
                "duration_ms": elapsed_ms,
                "mode": "prefetch",
                "result": str(e)[:400],
            })
            return None, e, events

    sections = []
    if want_account:
        acct_tool = find_tool(tools, "get_trading_account_info", "account")
        if acct_tool is not None:
            body, err, evs = _run_tool(acct_tool, {})
            for ev in evs:
                yield ev
            if err is not None:
                sections.append(f"— 账户\n(拉取失败：{str(err)[:200]})")
            elif body is not None:
                parsed = parse_json_text(body)
                sections.append(
                    "— 账户\n" + json.dumps(
                        parsed, ensure_ascii=False,
                        default=str)[:1500])
        pos_tool = find_tool(
            tools, "get_open_positions", "positions", "position")
        if pos_tool is not None:
            body, err, evs = _run_tool(pos_tool, {})
            for ev in evs:
                yield ev
            if err is not None:
                sections.append(f"— 持仓\n(拉取失败：{str(err)[:200]})")
            elif body is not None:
                sections.append("— 持仓\n" + str(body)[:2000])
    now = datetime.now(timezone.utc)
    mw_tool = find_tool(tools, "get_marketwatch_symbols", "marketwatch")
    history_tool = find_tool(tools, "get_chart_history", "chart_history")
    for sym in symbols:
        lines = []
        if mw_tool is not None:
            body, err, evs = _run_tool(mw_tool, {"symbol": sym})
            for ev in evs:
                yield ev
            if err is not None:
                lines.append(f"(拉取失败：{str(err)[:200]})")
            elif body is not None:
                lines.append(str(body)[:1000])
        for period in periods:
            if history_tool is None:
                break
            bar_seconds, tail_count = _MCP_PERIOD_SPECS[period]
            args = {
                "symbol": sym, "period": period,
                "datetime_from": (
                    now - timedelta(seconds=bar_seconds * 330)
                ).strftime("%Y-%m-%dT%H:%M:%SZ"),
                "datetime_to": (
                    now + timedelta(days=1)
                ).strftime("%Y-%m-%dT%H:%M:%SZ"),
                "limit": 300,
            }
            body, err, evs = _run_tool(history_tool, args)
            for ev in evs:
                yield ev
            if err is not None:
                lines.append(f"(拉取失败：{str(err)[:200]})")
                continue
            if body is None:
                continue
            parsed = parse_json_text(body)
            bars = (parsed.get("history")
                    if isinstance(parsed, dict) else None)
            if not isinstance(bars, list):
                lines.append(str(body)[:300])
                continue
            tail = bars[-tail_count:]
            lines.append(f"{sym} {period} 最近 {len(tail)} 根")
            for bar in tail:
                if not isinstance(bar, dict):
                    lines.append(str(bar))
                    continue
                lines.append(
                    f"{bar.get('time', '')}"
                    f" O={bar.get('open', '')}"
                    f" H={bar.get('high', '')}"
                    f" L={bar.get('low', '')}"
                    f" C={bar.get('close', '')}")
        sections.append(f"— {sym} 行情\n" + "\n".join(lines))
    header = (
        f"【实时只读数据：来自已配置的 MT5 MCP「{server_name}」，"
        f"拉取时间 {now.strftime('%Y-%m-%d %H:%M:%S')} UTC】"
        "以下是系统在发送前通过 MCP 实时拉取的数据，请据此回答，"
        "不要声称未连接 MCP。K 线时间为终端服务器时间，"
        "最后一根可能尚未收盘。")
    result = header + "\n" + "\n".join(sections)
    if len(result) > _MCP_CONTEXT_LIMIT:
        result = result[:_MCP_CONTEXT_LIMIT] + "\n(数据过长已截断)"
    yield {"type": "context", "text": result}


def _assistant_mcp_context(content: str,
                           history_texts=()) -> str:
    """同步包装:执行 _assistant_mcp_context_stream 并返回最终拼好的上下文文本。"""
    text = ""
    for ev in _assistant_mcp_context_stream(content, history_texts):
        if ev.get("type") == "context":
            text = ev.get("text") or ""
    return text


def _assistant_mcp_configs() -> list[dict]:
    """返回 AI 助手可用的全部已启用 MCP 配置列表:
    优先把当前激活 MT5 账号档案绑定的已启用 MCP 排在首位,随后按 Id 附带其余已启用 MCP。"""
    conn = db.connect()
    try:
        all_enabled = [c for c in ai_configs.list_mcp_configs(conn)
                       if c.get("enabled")]
    finally:
        conn.close()
    if len(all_enabled) <= 1:
        return all_enabled
    active = _accounts.active_profile()
    active_mcp_id = (int(active["mcp_configuration_id"])
                     if active and active.get("mcp_configuration_id")
                     else None)
    if active_mcp_id is None:
        return all_enabled
    primary = [c for c in all_enabled if c.get("id") == active_mcp_id]
    others = [c for c in all_enabled if c.get("id") != active_mcp_id]
    return primary + others


_assistant.context_provider = _assistant_context
_assistant.mcp_context_provider = _assistant_mcp_context
_assistant.mcp_context_stream_provider = _assistant_mcp_context_stream
_assistant.mcp_configs_provider = _assistant_mcp_configs


def _default_provider_id() -> int | None:
    """读边车库 local_settings 里的默认供应方 id(在「AI 配置」页
    设为默认时写入);未设置或内容非法时返回 None,供应方解析口径
    由 AssistantService 落回第一个启用的供应方。"""
    try:
        return int(sidecar.get_setting("default_provider_id"))
    except (TypeError, ValueError):
        return None


_assistant.default_provider_lookup = _default_provider_id


@app.get("/api/assistant/conversations")
async def list_conversations():
    return _assistant.list_conversations()


@app.post("/api/assistant/conversations")
async def create_conversation(payload: dict):
    return _assistant.create_conversation(
        str(payload.get("title", "")),
        payload.get("provider_id"),
        str(payload.get("model", "")))


@app.put("/api/assistant/conversations/{conversation_id}")
async def rename_conversation(conversation_id: int, payload: dict):
    try:
        _assistant.rename_conversation(conversation_id,
                                       str(payload.get("title", "")))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    return {"ok": True}


@app.delete("/api/assistant/conversations/{conversation_id}")
async def delete_conversation(conversation_id: int):
    _assistant.delete_conversation(conversation_id)
    return {"ok": True}


@app.get("/api/assistant/conversations/{conversation_id}/messages")
async def list_conversation_messages(conversation_id: int):
    try:
        return _assistant.list_messages(conversation_id)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.post("/api/assistant/attachments")
async def stage_assistant_attachment(payload: dict):
    """上传附件暂存(JSON + base64):返回 staged_id,发送消息时认领。"""
    import base64
    import binascii
    try:
        data = base64.b64decode(
            str(payload.get("content_base64", "")), validate=True)
    except (binascii.Error, ValueError):
        raise HTTPException(400, "附件内容不是合法的 base64")
    try:
        return attachments_svc.stage(
            str(payload.get("file_name", "")), data)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.get("/api/assistant/attachments/{attachment_id}")
async def download_assistant_attachment(attachment_id: int):
    conn = db.connect()
    try:
        found = attachments_svc.get_file(conn, attachment_id)
    finally:
        conn.close()
    if found is None:
        raise HTTPException(404, "附件不存在")
    row, path = found
    return FileResponse(path, media_type=row["ContentType"],
                        filename=row["FileName"])


@app.post("/api/assistant/conversations/{conversation_id}/send")
async def send_conversation_message(conversation_id: int, payload: dict):
    try:
        return _assistant.send(
            conversation_id,
            str(payload.get("content", "")),
            payload.get("provider_id"),
            str(payload.get("model", "")),
            skill_id=payload.get("skill_id"),
            attachment_ids=payload.get("attachment_ids") or [],
            include_context=payload.get("include_context") or [],
            reasoning_effort=str(payload.get("reasoning_effort") or ""))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.post("/api/assistant/conversations/{conversation_id}/send-stream")
async def send_conversation_message_stream(conversation_id: int,
                                           payload: dict):
    """流式发送(SSE):data 行依次为 {"type":"delta",...} 增量、
    {"type":"done",...} 落库结果或 {"type":"error",...}。
    前端断开(取消)后生成器被关闭,本次消息不落库。"""
    def events():
        try:
            stream = _assistant.send_stream(
                conversation_id,
                str(payload.get("content", "")),
                payload.get("provider_id"),
                str(payload.get("model", "")),
                skill_id=payload.get("skill_id"),
                attachment_ids=payload.get("attachment_ids") or [],
                include_context=payload.get("include_context") or [],
                reasoning_effort=str(payload.get("reasoning_effort") or ""))
            for event in stream:
                yield ("data: "
                       + json.dumps(event, ensure_ascii=False) + "\n\n")
        except ServiceError as e:
            yield ("data: " + json.dumps(
                {"type": "error", "detail": e.message},
                ensure_ascii=False) + "\n\n")
        except Exception as e:
            yield ("data: " + json.dumps(
                {"type": "error", "detail": f"发送失败:{e}"},
                ensure_ascii=False) + "\n\n")

    return StreamingResponse(
        events(), media_type="text/event-stream",
        headers={"Cache-Control": "no-cache",
                 "X-Accel-Buffering": "no"})


# ---------------- AI 定时任务 ----------------

from ..application.scheduled_tasks import ScheduledTaskService

_ai_tasks = ScheduledTaskService(db.connect)
# 助手聊天里的定时任务管理指令与调度器共用同一任务服务实例
_assistant.bind_tasks(_ai_tasks)


@app.get("/api/ai-tasks")
async def list_ai_tasks(kind: str = ""):
    return _ai_tasks.list_tasks(kind)


@app.post("/api/ai-tasks")
async def create_ai_task(payload: dict):
    try:
        return _ai_tasks.create_task(payload)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.put("/api/ai-tasks/{task_id}")
async def update_ai_task(task_id: str, payload: dict):
    try:
        return _ai_tasks.update_task(task_id, payload)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.delete("/api/ai-tasks/{task_id}")
async def delete_ai_task(task_id: str):
    _ai_tasks.delete_task(task_id)
    return {"ok": True}


@app.post("/api/ai-tasks/{task_id}/run")
async def run_ai_task(task_id: str):
    try:
        return _ai_tasks.run_now(task_id)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.get("/api/ai-tasks/{task_id}/result")
async def ai_task_result(task_id: str):
    """查看任务最近一次执行的完整结果/错误(同 .NET result 端点)。"""
    try:
        return _ai_tasks.get_result(task_id)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.post("/api/ai-tasks/{task_id}/cancel")
async def cancel_ai_task(task_id: str):
    """取消任务:停止后续执行;正在执行的只能标记取消,其结果
    返回后会被丢弃、不投递(同 .NET 口径)。"""
    try:
        return _ai_tasks.cancel_task(task_id)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


# ---------------- AI 供应方 ----------------

@app.get("/api/providers")
async def list_providers():
    conn = db.connect()
    try:
        # 单用户自用系统:按用户要求回真实密钥,编辑框以密码框
        # 形式显示原值(可点眼睛查看),不再打码成 ***。
        rows = ai_configs.list_providers(conn)
        default_id = _default_provider_id()
        for row in rows:
            row["is_default"] = row["id"] == default_id
        return rows
    finally:
        conn.close()


@app.post("/api/providers/{provider_id}/set-default")
async def set_default_provider(provider_id: int):
    conn = db.connect()
    try:
        row = ai_configs.get_provider(conn, provider_id)
        if row is None:
            raise HTTPException(404, "供应方不存在")
    finally:
        conn.close()
    sidecar.set_setting("default_provider_id", str(provider_id))
    return {"ok": True, "default_provider_id": provider_id}


@app.post("/api/providers")
async def create_provider(payload: dict):
    conn = db.connect()
    try:
        new_id = ai_configs.create_provider(
            conn, payload["name"], payload["base_url"],
            payload.get("api_key", ""), payload.get("model", ""),
            bool(payload.get("enabled", True)))
        conn.commit()
        return {"id": new_id}
    finally:
        conn.close()


@app.delete("/api/providers/{provider_id}")
async def delete_provider(provider_id: int):
    conn = db.connect()
    try:
        ai_configs.delete_provider(conn, provider_id)
        conn.commit()
    finally:
        conn.close()
    try:
        sidecar.delete_provider_model_settings(provider_id)
    except Exception:
        pass
    return {"ok": True}


@app.put("/api/providers/{provider_id}")
async def update_provider(provider_id: int, payload: dict):
    conn = db.connect()
    try:
        row = ai_configs.get_provider(conn, provider_id)
        if row is None:
            raise HTTPException(404, "供应方不存在")
        api_key = row["api_key"]
        if "api_key" in payload and payload["api_key"] not in ("", "***"):
            api_key = payload["api_key"]
        elif row["secret_protected"]:
            api_key = None  # 密文原样保留,不覆盖
        ai_configs.update_provider(
            conn, provider_id,
            str(payload.get("name", row["name"])),
            str(payload.get("base_url", row["base_url"])),
            api_key,
            str(payload.get("model", row["model"])),
            bool(payload.get("enabled", row["enabled"])))
        conn.commit()
        return {"ok": True}
    finally:
        conn.close()


@app.put("/api/providers/{provider_id}/models")
async def set_provider_models(provider_id: int, payload: dict):
    """保存供应方的可选模型列表及其扩展设置(显示名、上下文窗口、推理/思考等级)。"""
    conn = db.connect()
    try:
        row = ai_configs.get_provider(conn, provider_id)
        if row is None:
            raise HTTPException(404, "供应方不存在")
        model_configs = payload.get("model_configs")
        names: list[str] = []
        if isinstance(model_configs, list):
            for item in model_configs:
                if isinstance(item, dict):
                    name = str(item.get("name") or "").strip()
                    if name and name not in names:
                        names.append(name)
        for n in (payload.get("models") or []):
            s = str(n or "").strip()
            if s and s not in names:
                names.append(s)
        ai_configs.set_provider_models(conn, provider_id, names)
        conn.commit()
        if isinstance(model_configs, list):
            sidecar.save_provider_model_settings(provider_id, model_configs)
        fresh = ai_configs.get_provider(conn, provider_id)
        return {"ok": True,
                "models": fresh["models"],
                "model_details": fresh["model_details"]}
    finally:
        conn.close()


@app.post("/api/providers/models")
async def fetch_provider_models(payload: dict):
    """加载供应方的全部模型与元数据(上下文窗口/思考等级等),供配置页使用。

    可传 provider_id(用已存的地址与密钥),也可传 base_url/api_key
    覆盖(编辑框里改了地址或重填了密钥时以表单为准)。
    """
    stored = None
    pid = payload.get("provider_id")
    if pid:
        stored = _provider_by_id(int(pid))
        if stored is None:
            raise HTTPException(404, "供应方不存在")
    base_url = str(payload.get("base_url") or "").strip()
    if not base_url and stored:
        base_url = stored["base_url"]
    api_key = str(payload.get("api_key") or "")
    if (not api_key or api_key == "***") and stored:
        api_key = stored["api_key"]
    if not base_url:
        raise HTTPException(400, "请先填写 Base URL")
    from ..infrastructure import llm_client
    try:
        detailed = llm_client.list_models_detailed(base_url, api_key)
    except Exception as e:
        raise HTTPException(502, f"加载模型失败:{e}")
    return {"models": [m["name"] for m in detailed],
            "model_metas": detailed}


@app.put("/api/providers/{provider_id}/models/multimodal")
async def set_provider_model_multimodal(provider_id: int, payload: dict):
    """手动标记某模型是否多模态(写 AiProviderModels.Multimodal 并
    刷新检测时间);自动检测不可用时的兜底口径。"""
    provider = _provider_by_id(provider_id)
    if provider is None:
        raise HTTPException(404, "供应方不存在")
    model = str(payload.get("model") or "")
    if not model:
        raise HTTPException(400, "请指定模型")
    conn = db.connect()
    try:
        ai_configs.set_model_multimodal(
            conn, provider_id, model, bool(payload.get("multimodal")))
        conn.commit()
        detail = ai_configs.get_model_multimodal(conn, provider_id,
                                                 model)
    finally:
        conn.close()
    return {"ok": True, "multimodal": detail}


@app.post("/api/providers/{provider_id}/probe-multimodal")
async def probe_provider_multimodal(provider_id: int, payload: dict):
    """多模态自动检测:给指定模型发一张测试图判定是否支持看图,
    结果写回 AiProviderModels 的 Multimodal/MultimodalCheckedUtc
    (同 .NET probe-multimodal 口径)。"""
    provider = _provider_by_id(provider_id)
    if provider is None:
        raise HTTPException(404, "供应方不存在")
    model = str(payload.get("model") or provider["model"] or "")
    if not model:
        raise HTTPException(400, "请先指定要检测的模型")
    if provider["api_key"] is None:
        raise HTTPException(
            400, "该供应方的密钥是 .NET 加密存储,请先重新录入一次密钥")
    from ..infrastructure import llm_client
    try:
        result = llm_client.probe_multimodal(
            provider["base_url"], provider["api_key"], model)
    except Exception as e:
        raise HTTPException(502, f"检测失败:{e}")
    multimodal = {"supported": True,
                  "not_supported": False}.get(result["outcome"])
    conn = db.connect()
    try:
        ai_configs.set_model_multimodal(conn, provider_id, model,
                                        multimodal)
        conn.commit()
        detail = ai_configs.get_model_multimodal(conn, provider_id,
                                                 model)
    finally:
        conn.close()
    return {"outcome": result["outcome"], "reason": result["reason"],
            "model": model, "multimodal": detail}


@app.post("/api/providers/test")
async def test_provider_form(payload: dict):
    """测试供应方连通性(表单版):用编辑框里的当前值发一条最小对话。

    解析口径同 /api/providers/models:表单值优先,缺项回退已存配置;
    api_key 为空或 "***" 时回退已存密钥,model 缺失回退已存默认模型。
    """
    stored = None
    pid = payload.get("provider_id")
    if pid:
        stored = _provider_by_id(int(pid))
        if stored is None:
            raise HTTPException(404, "供应方不存在")
    base_url = str(payload.get("base_url") or "").strip()
    if not base_url and stored:
        base_url = stored["base_url"]
    api_key = str(payload.get("api_key") or "")
    if (not api_key or api_key == "***") and stored:
        api_key = stored["api_key"]
    model = str(payload.get("model") or "").strip()
    if not model and stored:
        model = stored["model"]
    if not stored and not api_key:
        raise HTTPException(400, "请先填写 API Key")
    if not base_url:
        raise HTTPException(400, "请先填写 Base URL")
    if not model:
        raise HTTPException(400, "请先指定模型")
    from ..infrastructure import llm_client
    try:
        reply = llm_client.chat_messages(
            base_url, api_key, model,
            [{"role": "user", "content": "请只回复两个字:正常"}],
            timeout=30)
    except Exception as e:
        raise HTTPException(502, f"供应方调用失败:{e}")
    return {"ok": True, "reply": reply[:80]}


@app.post("/api/providers/{provider_id}/test")
async def test_provider(provider_id: int):
    """测试供应方连通性:发一条最小对话,回模型答复摘要。"""
    provider = _provider_by_id(provider_id)
    if provider is None:
        raise HTTPException(404, "供应方不存在")
    from ..infrastructure import llm_client
    try:
        reply = llm_client.chat_messages(
            provider["base_url"], provider["api_key"], provider["model"],
            [{"role": "user", "content": "请只回复两个字:正常"}],
            timeout=30)
    except Exception as e:
        raise HTTPException(502, f"供应方调用失败:{e}")
    return {"ok": True, "reply": reply[:80]}


@app.get("/api/skills")
async def list_skills():
    conn = db.connect()
    try:
        return ai_configs.list_skills(conn)
    finally:
        conn.close()


@app.post("/api/skills")
async def create_skill(payload: dict):
    name = str(payload.get("name", "")).strip()
    if not name:
        raise HTTPException(400, "Skill 名称必填")
    conn = db.connect()
    try:
        new_id = ai_configs.create_skill(
            conn, name, str(payload.get("content", "")),
            bool(payload.get("enabled", True)))
        conn.commit()
        return {"ok": True, "id": new_id}
    finally:
        conn.close()


@app.put("/api/skills/{skill_id}")
async def update_skill(skill_id: int, payload: dict):
    conn = db.connect()
    try:
        row = ai_configs.get_skill(conn, skill_id)
        if row is None:
            raise HTTPException(404, "Skill 不存在")
        ai_configs.update_skill(
            conn, skill_id,
            str(payload.get("name", row["name"])),
            str(payload.get("content", row["content"])),
            bool(payload.get("enabled", row["enabled"])))
        conn.commit()
        return {"ok": True}
    finally:
        conn.close()


@app.delete("/api/skills/{skill_id}")
async def delete_skill(skill_id: int):
    conn = db.connect()
    try:
        ai_configs.delete_skill(conn, skill_id)
        conn.commit()
        return {"ok": True}
    finally:
        conn.close()


def _provider_by_id(provider_id: int | None) -> dict | None:
    conn = db.connect()
    try:
        if provider_id:
            return ai_configs.get_provider(conn, provider_id)
        return ai_configs.first_enabled_provider(conn)
    finally:
        conn.close()


# ---------------- AI 信号 ----------------

@app.post("/api/signals/generate")
async def generate_signal(payload: dict):
    symbol = str(payload.get("symbol", "XAUUSD"))
    timeframe = str(payload.get("timeframe", "H4"))
    source = str(payload.get("source", "mt5"))
    bars = bars_for(symbol, timeframe, source, payload.get("csv_path"))
    if len(bars) < 60:
        raise HTTPException(400, f"K 线不足({len(bars)} 根)")
    provider = _provider_by_id(payload.get("provider_id"))
    result = signal_svc.generate(symbol, timeframe, bars, provider, source)
    if result.get("signal"):
        db.log(f"生成信号 {symbol} {timeframe} -> id {result['signal']['id']} "
               f"状态 {result['signal']['status']}")
    return result


@app.post("/api/signals")
async def create_signal(payload: dict):
    row = signal_svc.create_signal(
        str(payload.get("symbol", "XAUUSD")), str(payload.get("timeframe", "H4")),
        str(payload.get("bar_time", "")), int(payload["direction"]),
        float(payload["entry"]), float(payload["stop_loss"]),
        float(payload["take_profit"]), float(payload.get("confidence", 0.0)),
        str(payload.get("regime", "")), int(payload.get("quality", 0)),
        str(payload.get("reason", "")))
    return row


@app.get("/api/signals")
async def list_signals(status: str | None = None, limit: int = 100):
    conn = sidecar.connect()
    try:
        if status:
            rows = conn.execute(
                "SELECT * FROM signals WHERE status=? ORDER BY id DESC LIMIT ?",
                (status, limit)).fetchall()
        else:
            rows = conn.execute(
                "SELECT * FROM signals ORDER BY id DESC LIMIT ?",
                (limit,)).fetchall()
        return [dict(r) for r in rows]
    finally:
        conn.close()


@app.post("/api/signals/verdict")
async def verdict(payload: dict):
    symbol = str(payload.get("symbol", "XAUUSD"))
    timeframe = str(payload.get("timeframe", "H4"))
    source = str(payload.get("source", "csv"))
    bars = bars_for(symbol, timeframe, source, payload.get("csv_path"),
                    count=100000)
    result = signal_svc.run_verdicts(symbol, bars)
    db.log(f"信号回验 {symbol}:{result}")
    return result


@app.get("/api/signals/stats")
async def signal_stats():
    return signal_svc.stats()


# ---------------- 定时信号任务 ----------------

@app.get("/api/tasks")
async def list_tasks():
    conn = sidecar.connect()
    try:
        rows = conn.execute("SELECT * FROM scheduled_tasks ORDER BY id").fetchall()
        return [dict(r) for r in rows]
    finally:
        conn.close()


@app.post("/api/tasks")
async def create_task(payload: dict):
    conn = sidecar.connect()
    try:
        cur = conn.execute(
            "INSERT INTO scheduled_tasks (name, symbol, timeframe,"
            " interval_minutes, provider_id, enabled) VALUES (?, ?, ?, ?, ?, ?)",
            (payload["name"], payload.get("symbol", "XAUUSD"),
             payload.get("timeframe", "H4"),
             int(payload.get("interval_minutes", 240)),
             payload.get("provider_id"),
             1 if payload.get("enabled") else 0))
        conn.commit()
        return {"id": int(cur.lastrowid)}
    finally:
        conn.close()


@app.put("/api/tasks/{task_id}")
async def update_task(task_id: int, payload: dict):
    conn = sidecar.connect()
    try:
        row = conn.execute("SELECT * FROM scheduled_tasks WHERE id=?",
                           (task_id,)).fetchone()
        if row is None:
            raise HTTPException(404, "任务不存在")
        merged = {**dict(row), **payload}
        conn.execute(
            "UPDATE scheduled_tasks SET name=?, symbol=?, timeframe=?,"
            " interval_minutes=?, provider_id=?, enabled=? WHERE id=?",
            (merged["name"], merged["symbol"], merged["timeframe"],
             int(merged["interval_minutes"]), merged["provider_id"],
             1 if merged["enabled"] else 0, task_id))
        conn.commit()
    finally:
        conn.close()
    return {"ok": True}


@app.delete("/api/tasks/{task_id}")
async def delete_task(task_id: int):
    conn = sidecar.connect()
    try:
        conn.execute("DELETE FROM scheduled_tasks WHERE id=?", (task_id,))
        conn.commit()
    finally:
        conn.close()
    return {"ok": True}


def _scheduler_loop() -> None:
    while True:
        try:
            conn = sidecar.connect()
            try:
                tasks = conn.execute(
                    "SELECT * FROM scheduled_tasks WHERE enabled=1").fetchall()
            finally:
                conn.close()
            now = datetime.now()
            for task in tasks:
                last = task["last_run_at"]
                due = True
                if last:
                    last_dt = datetime.strptime(last, "%Y-%m-%d %H:%M:%S")
                    due = (now - last_dt).total_seconds() >= \
                        task["interval_minutes"] * 60
                if not due:
                    continue
                result_text = ""
                try:
                    bars = bars_for(task["symbol"], task["timeframe"], "mt5",
                                    None)
                    provider = _provider_by_id(task["provider_id"])
                    result = signal_svc.generate(task["symbol"],
                                                 task["timeframe"], bars,
                                                 provider, "mt5-task")
                    sig = result.get("signal")
                    result_text = (f"信号 id {sig['id']} 状态 {sig['status']}"
                                   if sig else result.get("note", "无信号"))
                except Exception as e:
                    result_text = f"失败:{e}"
                conn = sidecar.connect()
                try:
                    conn.execute(
                        "UPDATE scheduled_tasks SET last_run_at=?,"
                        " last_result=? WHERE id=?",
                        (db.now_str(), result_text[:500], task["id"]))
                    conn.commit()
                finally:
                    conn.close()
                db.log(f"定时任务「{task['name']}」:{result_text}")
        except Exception as e:
            db.log(f"调度器异常:{e}", "error")
        try:
            _ai_tasks.tick()  # AI 定时任务到期执行(与信号任务共用调度循环)
        except Exception as e:
            db.log(f"AI 定时任务调度异常:{e}", "error")
        try:
            _autotrade_llm.tick()  # 大模型自动交易到期配置(同上共用循环)
        except Exception as e:
            db.log(f"自动交易调度异常:{e}", "error")
        time.sleep(60)


@app.on_event("startup")
async def _startup() -> None:
    db.init()  # 校验 OPENORDERS_DB 指向旧 .NET 库(直连,不建表)
    try:
        # 提前建齐扩展表(含 pine_scripts / pine_script_drafts)并完成一次性迁移
        sidecar.connect().close()
    except Exception as e:
        db.log(f"扩展表初始化失败:{e}", "error")
    try:
        conn = db.connect()
        try:
            ai_configs.cleanup_seeded_default_provider(
                conn, sidecar.get_setting, sidecar.set_setting)
        finally:
            conn.close()
    except Exception as e:
        # 清理失败不阻断启动:标记还在,下次启动会重试
        db.log(f"误补种默认供应方清理失败:{e}", "error")
    try:
        _ai_tasks.recover_interrupted()
    except Exception:
        pass  # 恢复失败不阻断启动,残留 running 由下次 tick 兜底
    # TradeX 已与 OpenOrdersNext 合并为同一进程服务,预览模式也拉起看图引擎。
    _tradex.start(db.log)
    if _chanlun.load():
        _cl_st = _chanlun.status()
        db.log(
            f"内嵌 Chanlun-Engine 已就绪（v{_cl_st['version']} / 核心 {_cl_st['engine_version']}）"
        )
    else:
        db.log(f"内嵌 Chanlun-Engine 未就绪：{_chanlun.error}", "warn")
    if os.environ.get("OPENORDERS_BACKGROUND_ENABLED", "1") == "0":
        db.log("后台任务未启动:OPENORDERS_BACKGROUND_ENABLED=0(预览模式)")
        return
    threading.Thread(target=_scheduler_loop, daemon=True).start()
    threading.Thread(
        target=price_alert_svc.run_loop,
        args=(db.connect, gateway, db.log, db.now_str),
        daemon=True).start()
    threading.Thread(
        target=cross_alert_svc.run_loop,
        args=(_cross_alert_load_bars, _cross_alert_weixin,
              db.log, db.now_str),
        kwargs={"notify_email": _cross_alert_email},
        daemon=True).start()
    threading.Thread(
        target=system_info_svc.run_disk_monitor_loop,
        args=(_system_info, db.log),
        daemon=True).start()
    _forward_manager.start()
    _forward_manager.sync()
    _system_info.notify = _notify_channels
    threading.Thread(target=_weixin.run_receiver_loop,
                     daemon=True).start()
    threading.Thread(
        target=license_svc.run_license_monitor_loop,
        args=(_license, _current_terminal_login, db.log),
        daemon=True).start()
    from ..application import log_retention as _log_retention
    threading.Thread(
        target=_log_retention.run_log_retention_loop,
        args=(db.log,), daemon=True).start()
    threading.Thread(target=_tradex_warmup_loop, daemon=True).start()
    from ..application import screenshot_upload as _screenshot_upload
    threading.Thread(
        target=_screenshot_upload.run_loop,
        args=(db.connect, db.log), daemon=True).start()
    threading.Thread(target=_trade_approval_loop, daemon=True).start()
    _ea_client.start()


_LOG_LEVELS = ("Verbose", "Debug", "Information", "Warning",
               "Error", "Fatal")
_LOG_LEVEL_SHORT = {"Verbose": "verbose", "Debug": "debug",
                    "Information": "info", "Warning": "warn",
                    "Error": "error", "Fatal": "fatal"}
_LOG_LEVEL_ALIASES = {"info": "Information", "warn": "Warning",
                      "warning": "Warning", "error": "Error",
                      "debug": "Debug", "verbose": "Verbose",
                      "fatal": "Fatal"}


@app.get("/api/logs")
async def list_logs(page: int = 1, page_size: int = 25,
                    start_date: str = "", end_date: str = "",
                    trace_id: str = "", level: str = "",
                    keyword: str = "", exceptions_only: bool = False):
    """应用日志分页(口径同 .NET SerilogQueryService:日期按北京时间
    换算 UTC、TraceId 精确、六档等级原名、关键字搜消息/异常/属性/
    TraceId、仅异常筛选;行内带异常与属性供页面展开详情)。"""
    if start_date and end_date and start_date > end_date:
        raise HTTPException(400, "开始日期不能晚于结束日期。")
    level_name = ""
    if level:
        level_name = _LOG_LEVEL_ALIASES.get(level.lower(), level)
        if level_name not in _LOG_LEVELS:
            raise HTTPException(400, "日志等级无效。")
    page_size = max(1, min(page_size, 100))
    conn = db.connect_log()
    try:
        columns = {row["name"] for row in conn.execute(
            "PRAGMA table_info(SerilogEvents)")}
        has_trace = "TraceId" in columns
        if not columns:
            # 日志库里还没有 SerilogEvents 表时返回空页,不抛 500
            # (建表归 .NET 的 EnsureCreated,Python 侧不建表)。
            return {"items": [], "total": 0, "page": 1,
                    "page_size": page_size, "total_pages": 1}
        cond = ""
        args: list = []
        # Timestamp 可能是 " " 或 "T" 分隔的 UTC 文本,先归一成
        # 前 19 位空格分隔再做字符串比较,避免分隔符差异影响边界。
        ts_expr = "replace(substr(Timestamp,1,19),'T',' ')"
        if start_date:
            cond += f" AND {ts_expr}>=?"
            args.append(_beijing_date_to_utc_text(start_date))
        if end_date:
            cond += f" AND {ts_expr}<?"
            args.append(_beijing_date_to_utc_text(end_date, plus_days=1))
        if trace_id and has_trace:
            cond += " AND TraceId=?"
            args.append(trace_id.strip())
        if level_name:
            cond += " AND Level=?"
            args.append(level_name)
        if keyword:
            like = f"%{keyword}%"
            parts = ["Message LIKE ?", "Exception LIKE ?",
                     "Properties LIKE ?"]
            args += [like, like, like]
            if has_trace:
                parts.append("TraceId LIKE ?")
                args.append(like)
            cond += " AND (" + " OR ".join(parts) + ")"
        if exceptions_only:
            cond += " AND Exception IS NOT NULL AND Exception<>''"
        total = conn.execute(
            "SELECT COUNT(*) AS n FROM SerilogEvents WHERE 1=1" + cond,
            args).fetchone()["n"]
        total_pages = max(1, -(-total // page_size))
        page = max(1, min(page, total_pages))
        rows = conn.execute(
            "SELECT * FROM SerilogEvents WHERE 1=1" + cond
            + " ORDER BY Id DESC LIMIT ? OFFSET ?",
            args + [page_size, (page - 1) * page_size]).fetchall()
        items = [{
            "id": r["Id"], "created_at": r["Timestamp"],
            "level": _LOG_LEVEL_SHORT.get(r["Level"], "info"),
            "level_name": r["Level"],
            "message": r["Message"],
            "message_template": r["MessageTemplate"] or "",
            "exception": r["Exception"] or "",
            "properties": r["Properties"] or "",
            "trace_id": (r["TraceId"] or "") if has_trace else "",
        } for r in rows]
        return {"items": items, "total": total, "page": page,
                "page_size": page_size, "total_pages": total_pages}
    finally:
        conn.close()


def _beijing_date_to_utc_text(date_text: str, plus_days: int = 0) -> str:
    """北京时间日期 00:00 对应的 UTC 文本(SerilogEvents.Timestamp 是
    UTC 文本,格式与 db.log 写入一致,可直接字符串比较)。"""
    day = datetime.strptime(date_text, "%Y-%m-%d") + timedelta(
        days=plus_days)
    utc = day - timedelta(hours=8)
    return utc.strftime("%Y-%m-%d %H:%M:%S")


@app.post("/api/logs/cleanup")
async def cleanup_logs_now(request: Request):
    """立即执行一次日志保留清理(管理员;同 .NET 的立即清理入口)。"""
    _require_admin(request)
    from ..application import log_retention
    result = log_retention.cleanup_logs()
    db.log(f"手动日志保留清理完成:请求日志删除 "
           f"{result['request_logs_deleted']} 条,应用日志删除 "
           f"{result['app_logs_deleted']} 条,文件日志删除 "
           f"{result['file_logs_deleted']} 个")
    return {"ok": True, **result}


# ---------------- 日志 MCP ----------------

from ..application.log_mcp import LogMcpService

_log_mcp = LogMcpService(db.connect)


@app.post("/mcp/logs")
async def mcp_logs_endpoint(request: Request):
    try:
        payload = await request.json()
    except Exception:
        return JSONResponse(
            {"jsonrpc": "2.0", "id": None,
             "error": {"code": -32700, "message": "请求体不是合法 JSON"}},
            status_code=400)
    client_host = request.client.host if request.client else ""
    is_loopback = client_host in ("127.0.0.1", "::1", "localhost")
    auth = request.headers.get("Authorization", "")
    bearer = auth[7:] if auth.lower().startswith("bearer ") else ""
    status, body = _log_mcp.handle_rpc(payload, is_loopback, bearer)
    if body is None:
        return JSONResponse(None, status_code=status)
    return JSONResponse(body, status_code=status)


@app.get("/api/log-mcp/settings")
async def get_log_mcp_settings(request: Request):
    _require_admin(request)
    result = _log_mcp.get_settings_public()
    result["endpoint"] = "/mcp/logs"
    result["client_json"] = _log_mcp.client_json(str(request.base_url))
    return result


@app.put("/api/log-mcp/settings")
async def save_log_mcp_settings(request: Request, payload: dict):
    _require_admin(request)
    token = payload.get("token")
    result = _log_mcp.save_settings(
        bool(payload.get("enabled", False)),
        None if token is None else str(token))
    result["client_json"] = _log_mcp.client_json(str(request.base_url))
    return result


@app.post("/api/log-mcp/settings/generate-token")
async def generate_log_mcp_token(request: Request):
    _require_admin(request)
    token = _log_mcp.generate_and_save()
    result = _log_mcp.get_settings_public()
    result["token"] = token  # 完整令牌仅此次返回,供复制进客户端配置
    result["client_json"] = _log_mcp.client_json(str(request.base_url))
    return result


@app.post("/api/log-mcp/settings/test")
async def test_log_mcp(request: Request):
    _require_admin(request)
    status, body = _log_mcp.handle_rpc(
        {"jsonrpc": "2.0", "id": 1, "method": "tools/list"}, True, "")
    tools = []
    if body and body.get("result"):
        tools = [t["name"] for t in body["result"].get("tools", [])]
    return {"ok": status == 200 and bool(tools), "tools": tools}


# ---------------- 授权 ----------------

from ..application import license as license_svc

_license = license_svc.LicenseService(db.connect)
_license_gate_cache = {"state": "Valid", "at": 0.0}
_LICENSE_GATE_ALLOWED = ("/api/license/", "/api/login", "/api/me",
                         "/api/logout", "/api/auth/",
                         "/api/users/me/password",
                         "/api/system/health", "/api/system/version")


def _license_gate_state() -> str:
    import time as _t
    now = _t.time()
    if now - _license_gate_cache["at"] > 10:
        try:
            _license_gate_cache["state"] = _license.get_status()[
                "gate_state"]
        except Exception:
            _license_gate_cache["state"] = "Valid"  # 读状态失败放行(同 .NET)
        _license_gate_cache["at"] = now
    return _license_gate_cache["state"]


def _license_gate_blocks(path: str) -> bool:
    if not license_svc.gate_enabled():
        return False
    if any(path.startswith(p) for p in _LICENSE_GATE_ALLOWED):
        return False
    return _license_gate_state() != "Valid"


@app.get("/api/license/status")
async def license_status():
    result = _license.get_status()
    result["gate_enabled"] = license_svc.gate_enabled()
    return result


@app.post("/api/license/save-key")
async def license_save_key(request: Request, payload: dict):
    _require_admin(request)
    try:
        return _license.save_key(str(payload.get("license_key", "")))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.post("/api/license/refresh-by-account")
async def license_refresh_by_account(request: Request, payload: dict):
    _require_admin(request)
    account = str(payload.get("account", "")).strip()
    if not account:
        account = _current_terminal_login() or ""
    try:
        return _license.refresh_by_account(account)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.post("/api/license/clear")
async def license_clear(request: Request):
    """清除已保存的授权与验证缓存(管理员;同 .NET ClearAsync)。"""
    username = _require_admin(request)
    try:
        cleared = _license.clear(username)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    if cleared:
        db.log(f"授权设置已清除,操作者={username}", "warn")
    result = _license.get_status()
    result["cleared"] = cleared
    return result


@app.post("/api/license/verify")
async def license_verify(request: Request):
    _require_admin(request)
    return _license.verify_saved_key()


def _current_terminal_login() -> str:
    """优先经当前 MT5 档案绑定的 MCP 读终端登录号;失败时回退到本地 MT5 网关。"""
    try:
        config = _accounts.resolve_mcp_config()
        if config is not None:
            info, _error = _accounts.fetch_terminal_account(config)
            if info and info.get("login"):
                return str(info["login"])
    except Exception:
        pass
    try:
        info = gateway("XAUUSD", require_symbol=False).account()
        if info and info.get("login"):
            return str(info["login"])
    except Exception:
        pass
    return ""


# ---------------- 端口转发 ----------------

from ..application.port_forwards import ForwardManager, PortForwardService

_port_forwards = PortForwardService(db.connect)
_forward_manager = ForwardManager(_port_forwards, db.log)


@app.get("/api/port-forwards")
async def list_port_forwards():
    states = _forward_manager.states()
    result = []
    for rule in _port_forwards.list_rules():
        item = dict(rule)
        item["runtime"] = states.get(
            rule["id"], {"state": "stopped" if not rule["enabled"]
                         else "starting",
                         "connections": 0, "error": ""})
        result.append(item)
    return result


@app.post("/api/port-forwards")
async def create_port_forward(payload: dict):
    try:
        result = _port_forwards.create_rule(payload)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    _forward_manager.sync()
    return result


@app.put("/api/port-forwards/{rule_id}")
async def update_port_forward(rule_id: int, payload: dict):
    try:
        result = _port_forwards.update_rule(rule_id, payload)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    _forward_manager.sync()
    return result


@app.delete("/api/port-forwards/{rule_id}")
async def delete_port_forward(rule_id: int):
    try:
        _port_forwards.delete_rule(rule_id)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)
    _forward_manager.sync()
    return {"ok": True}


# ---------------- 微信(iLink) ----------------

from ..application.weixin import WeixinService
from ..infrastructure import email_client

_weixin = WeixinService(db.connect, _assistant, db.log)


def _weixin_owner(request: Request) -> str:
    return getattr(request.state, "username", "admin")


@app.get("/api/weixin/account")
async def weixin_account(request: Request):
    return _weixin.get_account(_weixin_owner(request)) or {}


@app.post("/api/weixin/login/start")
async def weixin_login_start(request: Request, payload: dict):
    try:
        return _weixin.start_login(
            _weixin_owner(request), int(payload.get("provider_id", 0)),
            str(payload.get("model", "")),
            bool(payload.get("enabled", True)),
            payload.get("skill_id"))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.post("/api/weixin/login/poll")
async def weixin_login_poll(request: Request, payload: dict):
    try:
        return _weixin.poll_login(
            _weixin_owner(request), str(payload.get("session_id", "")),
            str(payload.get("verify_code", "")))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.put("/api/weixin/settings")
async def weixin_settings(request: Request, payload: dict):
    try:
        return _weixin.update_settings(
            _weixin_owner(request), int(payload.get("provider_id", 0)),
            str(payload.get("model", "")),
            bool(payload.get("enabled", True)),
            payload.get("skill_id"))
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


@app.post("/api/weixin/push-ea-config")
async def weixin_push_ea_config(payload: dict):
    """微信页的 EA 推送入口:把已保存的 SuperEa 品种配置推送到 EA
    (与配置页「发送到 EA」同一通道与口径)。"""
    symbol = str(payload.get("symbol", "XAUUSD")).upper()
    return _push_config_to_ea(symbol)


@app.post("/api/weixin/unbind")
async def weixin_unbind(request: Request):
    _weixin.unbind(_weixin_owner(request))
    return {"ok": True}


@app.get("/api/weixin/peers")
async def weixin_peers(request: Request):
    return _weixin.list_peers(_weixin_owner(request))


@app.get("/api/weixin/messages")
async def weixin_messages(request: Request, limit: int = 50):
    return _weixin.list_messages(_weixin_owner(request), limit)


@app.post("/api/weixin/send")
async def weixin_send(request: Request, payload: dict):
    ok, note = _weixin.send_direct(
        _weixin_owner(request), str(payload.get("peer_id", "")),
        str(payload.get("text", "")))
    if not ok:
        raise HTTPException(502, f"微信发送失败:{note}")
    return {"ok": True}


def _notify_channels(text: str) -> None:
    """系统通知双通道:微信(第一个已绑定账号的白名单用户)+ 邮件。"""
    try:
        conn = db.connect()
        try:
            row = conn.execute(
                "SELECT UserName, AllowedUserId FROM WeixinAccounts"
                " WHERE Enabled=1 ORDER BY UserName LIMIT 1").fetchone()
        finally:
            conn.close()
        if row is not None and row["AllowedUserId"]:
            _weixin.send_direct(row["UserName"],
                                row["AllowedUserId"], text)
    except Exception:
        pass
    try:
        config = email_client.load_email_config(db.connect,
                                                sidecar.connect)
        if config:
            email_client.send_email(config, "OpenOrders 系统通知", text)
    except Exception:
        pass


def _task_weixin_sender(task, text: str):
    return _weixin.send_for_task(
        task["weixin_bot_id"], task["weixin_peer_id"],
        f"【定时任务「{task['name']}」】\n{text}")


def _task_email_sender(task, text: str):
    config = email_client.load_email_config(db.connect,
                                            sidecar.connect)
    if not config:
        return False, "未配置邮件(SMTP)"
    return email_client.send_email(
        config, f"OpenOrders 定时任务:{task['name']}", text)


_ai_tasks.weixin_sender = _task_weixin_sender
_ai_tasks.email_sender = _task_email_sender


@app.get("/api/system/email-config")
async def get_email_config(request: Request):
    _require_admin(request)
    config = email_client.load_email_config(db.connect,
                                            sidecar.connect)
    result = {key: value for key, value in config.items()
              if not key.startswith("_")}
    # 密码回真实值（同 MCP 配置口径）：页面是密码框 + 小眼睛，
    # 打码成 *** 只会让人误以为密码就是三个星号。Secret 是解不开
    # 的密文时 load 已按空返回，secret_unreadable 标记另行带出。
    return result


@app.put("/api/system/email-config")
async def save_email_config(request: Request, payload: dict):
    _require_admin(request)
    config = email_client.load_email_config(db.connect,
                                            sidecar.connect)
    for key in ("host", "username", "from_addr", "to_addr"):
        if key in payload:
            config[key] = str(payload[key])
    if "port" in payload:
        config["port"] = int(payload["port"])
    if "use_ssl" in payload:
        config["use_ssl"] = bool(payload["use_ssl"])
    if payload.get("password") and payload["password"] != "***":
        config["password"] = str(payload["password"])
    email_client.save_email_config(db.connect, sidecar.connect, config)
    return {"ok": True}


@app.post("/api/system/email-config/test")
async def test_email_config(request: Request):
    """发送测试邮件到默认收件人,验证已存 SMTP 配置可用(管理员)。"""
    _require_admin(request)
    config = email_client.load_email_config(db.connect,
                                            sidecar.connect)
    ok, message = email_client.send_email(
        config, "OpenOrders 邮件配置测试",
        f"这是一封来自 OpenOrders 的测试邮件。\n"
        f"发送时间:{db.now_str()}\n收到即说明 SMTP 配置可用。")
    if ok:
        return {"ok": True, "message": "测试邮件已发送,请查收默认收件人邮箱"}
    return {"ok": False, "message": message or "发送失败"}


# ---------------- 图床配置(订单截图上传) ----------------
# 配置存 sidecar(image_bed_*);sidecar 没配时后端自动回退老系统
# appsettings 的图床段(见 application/screenshot_upload.py)。

from ..application import screenshot_upload as _screenshot_upload_svc


@app.get("/api/system/image-bed-config")
async def get_image_bed_config(request: Request):
    _require_admin(request)
    config = _screenshot_upload_svc.load_config()
    return {"provider": config["provider"],
            "repository": config["repository"],
            "branch": config["branch"],
            "token": "***" if config["token"] else "",
            "configured": _screenshot_upload_svc.is_configured(
                config),
            "source": config["source"]}


@app.put("/api/system/image-bed-config")
async def save_image_bed_config(request: Request, payload: dict):
    _require_admin(request)
    provider = str(payload.get("provider") or "GitHub")
    if provider not in ("GitHub", "Gitee"):
        raise HTTPException(400, "图床只支持 GitHub 或 Gitee")
    token = payload.get("token")
    _screenshot_upload_svc.save_config(
        provider,
        str(payload.get("repository") or "").strip(),
        str(payload.get("branch") or "").strip(),
        str(token) if token and token != "***" else None)
    return {"ok": True}


@app.post("/api/system/image-bed-config/test")
async def test_image_bed_config(request: Request):
    """上传一张 1x1 测试图,验证图床令牌与仓库可用(管理员)。"""
    _require_admin(request)
    import base64 as _b64
    config = _screenshot_upload_svc.load_config()
    if not _screenshot_upload_svc.is_configured(config):
        return {"ok": False, "message": "未配置图床(令牌或仓库为空)"}
    tiny = _b64.b64decode(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR4"
        "2mP8Xw8AAwMCAO+ip1sAAAAASUVORK5CYII=")
    try:
        url = _screenshot_upload_svc.upload_bytes(
            config, tiny,
            f"trade-charts/_test/{_uuid.uuid4().hex}.png")
    except Exception as e:
        return {"ok": False, "message": str(e)}
    return {"ok": True, "message": f"图床可用,测试图已上传:{url}",
            "url": url}


# ---------------- 服务器信息 ----------------

from ..application import system_info as system_info_svc

_system_info = system_info_svc.SystemInfoService(db.connect, db.db_path())


@app.get("/api/system/server-info")
async def server_info():
    return _system_info.collect()


@app.put("/api/system/disk-threshold")
async def set_disk_threshold(request: Request, payload: dict):
    _require_admin(request)
    percent = _system_info.set_disk_threshold(
        int(payload.get("percent", 90)))
    return {"ok": True, "percent": percent}


# ---------------- 行情因子 ----------------

from ..application.factors import factor_panel


@app.get("/api/market/factors")
async def market_factors(symbol: str = "XAUUSD", tf: str = "H4"):
    bars = bars_for(symbol, tf, "mt5", None, 400)
    if not bars:
        raise HTTPException(503, "无可用 K 线数据")
    panel = factor_panel(bars)
    panel["symbol"] = symbol
    panel["timeframe"] = tf
    if _is_gold_symbol(symbol):
        # 黄金类品种补 FRED 基本面行(同老因子面板):逐序列降级,
        # 47 直连 FRED 超时是已知事实,拉不到的序列值为 null。
        panel["fred"] = _fred_summary()
    return panel


def _is_gold_symbol(symbol: str) -> bool:
    s = symbol.upper()
    return "XAU" in s or s.startswith("GOLD")


_fred_summary_cache: dict = {"at": 0.0, "data": None}


def _fred_summary() -> dict:
    """FRED 基本面最新值摘要(实际利率/名义利率/美元/VIX/CPI 同比),
    复用 gold_dashboard 的拉取与逐序列降级;10 分钟缓存,失败序列为
    null,整体拉不到时各值均为 null(前端降级显示)。"""
    now = time.time()
    if _fred_summary_cache["data"] is not None \
            and now - _fred_summary_cache["at"] < 600:
        return _fred_summary_cache["data"]
    fred = gold_svc.load_fred()
    cosd = (datetime.now(timezone.utc)
            - timedelta(days=900)).strftime("%Y-%m-%d")
    _sid, cpi_points = gold_svc._fetch_fred_series("CPIAUCSL", cosd)
    if cpi_points:
        fred["CPIAUCSL"] = cpi_points

    def latest(series_id: str):
        points = fred.get(series_id) or []
        if not points:
            return None
        d, v = points[-1]
        return {"value": v, "date": d}

    cpi_yoy = None
    points = fred.get("CPIAUCSL") or []
    if len(points) >= 13:
        latest_v = points[-1][1]
        year_ago_v = points[-13][1]
        if year_ago_v:
            cpi_yoy = {"value": round((latest_v / year_ago_v - 1) * 100, 2),
                       "date": points[-1][0]}
    data = {
        "real_rate": latest("DFII10"),
        "nominal_rate": latest("DGS10"),
        "dollar_index": latest("DTWEXBGS"),
        "vix": latest("VIXCLS"),
        "cpi_yoy": cpi_yoy,
    }
    _fred_summary_cache.update({"at": now, "data": data})
    return data


@app.get("/api/market/symbols")
async def market_symbols():
    """品种目录:终端全部品种 + 按分类路径第一段归类的类别列表。"""
    gw = gateway("XAUUSD")
    symbols = gw.all_symbols()
    categories = sorted({(s["path"].split("\\")[0] if s["path"] else "其他")
                         for s in symbols})
    return {"symbols": symbols, "categories": categories}


@app.get("/api/market/favorites")
async def list_symbol_favorites():
    try:
        data = json.loads(sidecar.get_setting("symbol_favorites", "[]"))
    except ValueError:
        data = []
    return data if isinstance(data, list) else []


@app.post("/api/market/favorites")
async def add_symbol_favorite(payload: dict):
    symbol = str(payload.get("symbol", "")).strip().upper()
    if not symbol:
        raise HTTPException(400, "品种不能为空")
    favorites = await list_symbol_favorites()
    if symbol not in favorites:
        favorites.append(symbol)
        sidecar.set_setting("symbol_favorites",
                            json.dumps(favorites, ensure_ascii=False))
    return favorites


@app.delete("/api/market/favorites/{symbol}")
async def remove_symbol_favorite(symbol: str):
    favorites = [s for s in await list_symbol_favorites()
                 if s != symbol.upper()]
    sidecar.set_setting("symbol_favorites",
                        json.dumps(favorites, ensure_ascii=False))
    return favorites


_MATRIX_TFS = ["M15", "H1", "H4", "D1"]


@app.get("/api/market/indicator-matrix")
async def market_indicator_matrix(symbols: str = "XAUUSD"):
    """EA 指标矩阵:多品种 × 四周期(M15/H1/H4/D1)的指标方向读数,
    每格由 MA/MACD/RSI/ROC 四组读数投票汇总(见 factors.indicator_cell),
    并给出每个周期的跨品种共振计数。"""
    from ..application.factors import indicator_cell
    wanted = [s.strip().upper() for s in symbols.split(",") if s.strip()][:8]
    rows = []
    resonance = {tf: {"long": 0, "short": 0, "neutral": 0}
                 for tf in _MATRIX_TFS}
    for symbol in wanted:
        cells: dict = {}
        try:
            gw = gateway(symbol)
        except HTTPException:
            rows.append({"symbol": symbol, "cells": cells,
                         "error": "品种不可用"})
            continue
        for tf in _MATRIX_TFS:
            bars = gw.closed_bars(TF_MAP[tf], 260)
            cell = indicator_cell(bars) if bars else None
            cells[tf] = cell
            if cell:
                resonance[tf][cell["direction"]] += 1
        rows.append({"symbol": symbol, "cells": cells})
    return {"timeframes": _MATRIX_TFS, "rows": rows,
            "resonance": resonance}


_ANALYSIS_TFS = ["M30", "H1", "H4", "D1"]


@app.get("/api/market/indicator-analysis")
async def market_indicator_analysis(symbol: str = "XAUUSD"):
    """指标分析(完整版):单品种 × 四周期(M30/H1/H4/D1),逐周期
    8 指标(MACD 零轴/关系、均线关系/排列、RSI、K 线形态、Wilder ADX、
    经典枢轴点)方向判定 + 每周期共振汇总(见 application/
    indicator_analysis)。与批次①简化矩阵 indicator-matrix 并存,
    互不影响。网关不可用时返回带 error 的响应(不抛 500),
    服务端 30 秒缓存。"""
    from ..application import indicator_analysis as analysis_svc
    symbol = symbol.strip().upper() or "XAUUSD"

    def load_bars(tf_name: str):
        gw = gateway(symbol)
        return gw.closed_bars(TF_MAP[tf_name],
                              analysis_svc.BARS_PER_TIMEFRAME)

    return analysis_svc.get_analysis(symbol, load_bars)


# ---------------- 均线/MACD 金叉死叉提醒 ----------------

def _cross_alert_load_bars(symbol: str, timeframe: str):
    return gateway(symbol).closed_bars(
        TF_MAP[timeframe], cross_alert_svc.BARS_COUNT)


def _cross_alert_weixin(text: str) -> tuple[bool, str]:
    """金叉死叉提醒的微信通道:第一个已绑定账号的白名单用户
    (同 _notify_channels 的微信半边,不带邮件)。"""
    try:
        conn = db.connect()
        try:
            row = conn.execute(
                "SELECT UserName, AllowedUserId FROM WeixinAccounts"
                " WHERE Enabled=1 ORDER BY UserName LIMIT 1").fetchone()
        finally:
            conn.close()
        if row is None or not row["AllowedUserId"]:
            return False, "尚未绑定微信机器人或无白名单用户"
        return _weixin.send_direct(row["UserName"],
                                   row["AllowedUserId"], text)
    except Exception as e:
        return False, str(e)


def _cross_alert_email(subject: str, text: str,
                       to_addr: str = "") -> tuple[bool, str]:
    """金叉死叉提醒的邮件通道:复用站内现有邮件配置(SMTP)。
    to_addr 为空时用系统邮件配置的默认收件人。"""
    try:
        config = email_client.load_email_config(db.connect,
                                                sidecar.connect)
        if not config:
            return False, "未配置邮件(SMTP)"
        return email_client.send_email(config, subject, text,
                                       to_addr or "")
    except Exception as e:
        return False, str(e)


@app.get("/api/market/cross-alerts")
async def market_cross_alerts():
    """金叉死叉提醒:当前配置 + 最近提醒记录 + 扫描状态。
    配置存 sidecar,保存后扫描线程下一轮即生效,无需重启。
    email_default_to 只回系统邮件配置的默认收件人(页面占位提示),
    不带任何凭据。"""
    state = cross_alert_svc.load_state()
    try:
        email_cfg = email_client.load_email_config(db.connect,
                                                   sidecar.connect)
        email_default_to = str(email_cfg.get("to_addr", "") or "")
    except Exception:
        email_default_to = ""
    return {
        "config": cross_alert_svc.load_config(),
        "records": cross_alert_svc.load_records(),
        "last_scan_at": state.get("last_scan_at", ""),
        "last_error": state.get("last_error", ""),
        "email_default_to": email_default_to,
    }


@app.put("/api/market/cross-alerts/config")
async def market_cross_alerts_save_config(payload: dict):
    return {"config": cross_alert_svc.save_config(payload)}


@app.post("/api/market/cross-alerts/test")
async def market_cross_alerts_test():
    """发一条测试消息验证微信通道(不产生提醒记录)。"""
    ok, note = _cross_alert_weixin(
        "【金叉死叉与形态提醒】测试消息:微信通道正常,"
        "均线/MACD 金叉死叉及 K 线形态触发时会这样推送。")
    if not ok:
        raise HTTPException(502, f"微信发送失败:{note}")
    return {"ok": True}


@app.post("/api/market/cross-alerts/test-email")
async def market_cross_alerts_test_email():
    """发一封测试邮件验证邮件通道(不产生提醒记录)。
    收件地址取提醒配置的 email_to,留空用系统邮件配置默认收件人。"""
    config = cross_alert_svc.load_config()
    ok, note = _cross_alert_email(
        "【金叉死叉与形态提醒】测试邮件",
        "【金叉死叉与形态提醒】测试邮件:邮件通道正常,"
        "均线/MACD 金叉死叉及 K 线形态触发时会这样推送。\n"
        f"发送时间:{db.now_str()}",
        config.get("email_to", ""))
    if not ok:
        raise HTTPException(502, f"邮件发送失败:{note}")
    return {"ok": True}


# ---------------- 黄金看板 ----------------

from ..application import gold_dashboard as gold_svc


@app.get("/api/market/gold-dashboard")
async def market_gold_dashboard(symbol: str = "XAUUSD"):
    def load_daily_bars():
        # 与 .NET 版同口径:D1 先行（约 1700 天窗口）;不足 350 根改拉 H4 聚合
        gw = gateway(symbol)
        d1 = gold_svc.bars_to_daily(gw.closed_bars(TF_MAP["D1"], 1800))
        if len(d1) >= 350:
            return gold_svc.trim_window(d1)
        return gold_svc.aggregate_daily(gw.closed_bars(TF_MAP["H4"], 4200))

    return gold_svc.get_dashboard(symbol, load_daily_bars)


# ---------------- TradeX 看图(进程内合并) ----------------
# TradeX 已与 OpenOrdersNext 合并为同一个单进程服务(无独立 TradeXHub
# 服务、无 8770/8765 回环端口):所有 /tradex/* 与根路径 WebSocket 都在
# 本 FastAPI 进程内直接鉴权、过授权闸门并调用内嵌 TradeX 引擎,共享同
# 一个 MT5 锁与终端连接。仅当本地未打包内嵌资源且显式配置了
# OPENORDERS_TRADEX_HTTP/WS 时才回退到外部代理模式(供本地联调)。
# 保留的四项前端适配不变:
#   1. 文本应答里的绝对路径 /api/ 等改写到 /tradex/ 前缀下;
#   2. /api/symbols 应答的 ws_port 直接写为本站端口,浏览器连到
#      本站根路径 WS(@app.websocket("/"))直接驱动 TradeX 流;
#   3. lab.js 的 K 线 history 改走本站 /ws/bars WebSocket 通道,
#      WS 不可用时页面自动回退原来的 HTTP fetch;
#   4. vela.html 桌面布局、画线工具栏加亮、成交量 95% 不透明度与
#      Pine 脚本服务器同步补丁全部保留。
# TradeX 为 AGPL-3.0,界面自带的 "Based on TradeX" 署名不得去除。

import asyncio
import httpx
import websockets as _ws_client
from fastapi import WebSocket

_TRADEX_HTTP_ENV = (os.environ.get("OPENORDERS_TRADEX_HTTP") or "").strip()
_TRADEX_WS_ENV = (os.environ.get("OPENORDERS_TRADEX_WS") or "").strip()
_TRADEX_ORIGIN = "http://localhost:8770"
_REWRITE_TYPES = ("text/html", "application/javascript",
                  "text/javascript")
_NO_CACHE_HEADERS = {
    "Cache-Control": "no-cache, no-store, must-revalidate",
    "Pragma": "no-cache",
    "Expires": "0",
}

_LABJS_WSURL_ANCHOR = (
    'const wsUrl = () => `ws://${location.hostname || "localhost"}'
    ':${window.LabWSPort || 8765}`;'
)
_LABJS_WSURL_PATCH = (
    'const wsUrl = () => `${location.protocol === "https:" ? "wss:" : "ws:"}'
    '//${location.hostname || "localhost"}:${window.LabWSPort || 8765}`;'
)


# lab.js 的 LabFeed.history 原走 HTTP fetch /api/bars;经本站代理
# 时改走 /ws/bars WebSocket 通道(见 bars_ws)。锚点是 history 里
# 的两行原文,上游改版对不上时补丁自动跳过、退回原 HTTP 行为。
_LABJS_BARS_ANCHOR = ("const r = await fetch(u);\n"
                      "      const j = await r.json();")
_LABJS_BARS_PATCH = "const j = await window.__txBars(u);"

# lab.js 的 LabFeed.live 上游实现断线不重连(手机端切后台/锁屏
# 后 WS 被掐断,回前台价格永远不动):整段替换为带自动重连、
# 回前台唤醒与断线补喂的实现。锚点是上游 live 函数全文,
# 上游改版对不上时自动跳过、保持原行为。
_LABJS_LIVE_ANCHOR = '  // Live candle updates. onBar(bar) gets {time(sec),open,high,low,close,volume}.\n  function live(symbol, tf, onBar, source) {\n    source = source || window.srcOf(symbol);\n    const ws = new WebSocket(wsUrl());\n    ws.onopen = () => ws.send(JSON.stringify({ source, symbol, tf }));\n    ws.onmessage = (e) => {\n      const m = JSON.parse(e.data);\n      if (m.type === "error") { stats.errors.push(m.msg); hud(`Feed error: ${m.msg}`); return; }\n      if (m.type === "status") { stats.status = m.msg; return; }\n      if (m.lag_ms != null) { stats.srcLag.push(m.lag_ms); if (stats.srcLag.length > 500) stats.srcLag.shift(); }\n      if (m.type !== "bar") return;\n      stats.status = "";  // data flows again: drop any old reconnect message\n      const now = Date.now();\n      stats.updates++; stats.lastAt = now;\n      if (!stats.firstBarAt) stats.firstBarAt = now;\n      stats.delays.push(now - m.sent);\n      if (m.trade_ms) stats.exch.push(now - m.trade_ms);\n      if (stats.delays.length > 500) { stats.delays.shift(); stats.exch.shift(); }\n      onBar(m.bar);\n    };\n    ws.onerror = () => hud("Feed offline: start server.py");\n    return () => { try { ws.close(); } catch (_) {} };\n  }'
_LABJS_LIVE_PATCH = '  // Live candle updates. onBar(bar) gets {time(sec),open,high,low,close,volume}.\n  // OpenOrders: 上游实现断线不重连——手机端切后台/锁屏久了浏览器\n  // 掐断 WebSocket,回前台后价格永远不动。这里补:断线自动重连\n  // (退避 1s 起、封顶 30s)、回到前台/网络恢复立即重连、连接假死\n  // (页面可见时 60 秒无任何消息)强制重连;重连后 hub 会重发\n  // history,把断线期间错过、且比最后见过的更新的 K 线按时间\n  // 顺序补喂 onBar,避免图上留洞。首次连接的 history 仍按上游\n  // 口径忽略(图表引擎自己会先拉 history)。\n  function live(symbol, tf, onBar, source) {\n    source = source || window.srcOf(symbol);\n    let ws = null, closed = false, attempt = 0, timer = null;\n    let lastMsgAt = 0, lastBarTime = 0, connectedOnce = false;\n    function feedBar(bar) {\n      if (bar && bar.time) lastBarTime = Math.max(lastBarTime, bar.time);\n      onBar(bar);\n    }\n    function connect() {\n      if (closed) return;\n      try { ws = new WebSocket(wsUrl()); } catch (e) { schedule(); return; }\n      ws.onopen = () => {\n        attempt = 0; lastMsgAt = Date.now();\n        try { ws.send(JSON.stringify({ source, symbol, tf })); } catch (e) {}\n      };\n      ws.onmessage = (e) => {\n        lastMsgAt = Date.now();\n        const m = JSON.parse(e.data);\n        if (m.type === "history") {\n          if (connectedOnce && Array.isArray(m.bars)) {\n            const missed = m.bars\n              .filter((b) => b && b.time > lastBarTime)\n              .sort((a, b) => a.time - b.time);\n            for (const b of missed) feedBar(b);\n          }\n          connectedOnce = true;\n          return;\n        }\n        if (m.type === "error") { stats.errors.push(m.msg); hud(`Feed error: ${m.msg}`); return; }\n        if (m.type === "status") { stats.status = m.msg; return; }\n        if (m.lag_ms != null) { stats.srcLag.push(m.lag_ms); if (stats.srcLag.length > 500) stats.srcLag.shift(); }\n        if (m.type !== "bar") return;\n        stats.status = "";  // data flows again: drop any old reconnect message\n        const now = Date.now();\n        stats.updates++; stats.lastAt = now;\n        if (!stats.firstBarAt) stats.firstBarAt = now;\n        stats.delays.push(now - m.sent);\n        if (m.trade_ms) stats.exch.push(now - m.trade_ms);\n        if (stats.delays.length > 500) { stats.delays.shift(); stats.exch.shift(); }\n        feedBar(m.bar);\n      };\n      ws.onerror = () => { try { ws.close(); } catch (_) {} };\n      ws.onclose = () => { ws = null; schedule(); };\n    }\n    function schedule() {\n      if (closed || timer) return;\n      const delay = Math.min(1000 * Math.pow(2, attempt++), 30000);\n      timer = setTimeout(() => { timer = null; connect(); }, delay);\n    }\n    function wake() {\n      if (closed) return;\n      if (!ws || ws.readyState > 1) {\n        if (timer) { clearTimeout(timer); timer = null; }\n        attempt = 0; connect();\n      } else if (lastMsgAt && Date.now() - lastMsgAt > 15000) {\n        try { ws.close(); } catch (_) {}  // 假死连接:关掉,onclose 里重连\n      }\n    }\n    const onVis = () => { if (!document.hidden) wake(); };\n    document.addEventListener("visibilitychange", onVis);\n    window.addEventListener("online", wake);\n    window.addEventListener("pageshow", wake);\n    const watchdog = setInterval(() => {\n      if (closed || document.hidden) return;\n      if (ws && ws.readyState === 1 && lastMsgAt\n          && Date.now() - lastMsgAt > 60000) {\n        try { ws.close(); } catch (_) {}\n      }\n    }, 10000);\n    connect();\n    return () => {\n      closed = true;\n      if (timer) clearTimeout(timer);\n      clearInterval(watchdog);\n      document.removeEventListener("visibilitychange", onVis);\n      window.removeEventListener("online", wake);\n      window.removeEventListener("pageshow", wake);\n      try { if (ws) ws.close(); } catch (_) {}\n    };\n  }'
_TRADEX_BARS_WS_JS = """// OpenOrders: LabFeed.history 改走本站 WebSocket /ws/bars 取 K 线,
// 协议与口径见服务端 web/app.py 的 bars_ws/_serve_bars;WS 连不上、
// 超时或服务端报错时自动回退原来的 HTTP fetch,行为不差于改前。
window.__txBars = (function () {
  var ws = null, seq = 0, pending = {};
  function take(id) { var p = pending[id]; if (p) { delete pending[id]; clearTimeout(p.timer); } return p; }
  function open() {
    if (ws && (ws.readyState === 0 || ws.readyState === 1)) return ws;
    var proto = location.protocol === "https:" ? "wss:" : "ws:";
    ws = new WebSocket(proto + "//" + location.host + "/ws/bars");
    ws.onmessage = function (ev) {
      var m; try { m = JSON.parse(ev.data); } catch (e) { return; }
      var p = take(m.id); if (!p) return;
      if (m.error) p.fallback(); else p.res(m.bars);
    };
    ws.onclose = function () {
      ws = null;
      var all = pending; pending = {};
      for (var k in all) { clearTimeout(all[k].timer); all[k].fallback(); }
    };
    ws.onerror = function () { try { ws.close(); } catch (e) {} };
    return ws;
  }
  return function (u) {
    return new Promise(function (res, rej) {
      var fallback = function () { fetch(u).then(function (r) { return r.json(); }).then(res, rej); };
      var sock; try { sock = open(); } catch (e) { fallback(); return; }
      var id = ++seq;
      var p = { res: res, fallback: fallback, timer: setTimeout(function () { if (take(id)) fallback(); }, 30000) };
      pending[id] = p;
      var send = function () {
        try {
          var q = {};
          new URLSearchParams(u.split("?")[1] || "").forEach(function (v, k) { q[k] = v; });
          q.id = id;
          sock.send(JSON.stringify(q));
        } catch (e) { if (take(id)) fallback(); }
      };
      if (sock.readyState === 1) send();
      else sock.addEventListener("open", send, { once: true });
    });
  };
})();

"""


# vela.html 建工作区时不传 layoutMode,引擎按宽度自动判定:
# 窄屏(手机)切 mobile 布局,而 mobile 下画线工具栏被整条
# 隐藏——手机端看不到工具的根源。补上 layoutMode: "desktop"
# 强制桌面布局;锚点对不上时自动跳过、保持原行为。
_VELAHTML_LAYOUT_ANCHOR = '    layout: layout || "1", symbol: "lab:" + LabDefaultSymbol, timeframe: VELA_TF[LabDefaultTF], live: true,'
_VELAHTML_LAYOUT_PATCH = '    layout: layout || "1", symbol: "lab:" + LabDefaultSymbol, timeframe: VELA_TF[LabDefaultTF], live: true,\n    // OpenOrders: 强制桌面布局。上游按宽度自动切布局(窄于 640、\n    // 或触屏窄于 920 即 mobile),而 mobile 布局下 Vela 把画线\n    // 工具栏整条隐藏,手机上永远用不了画线工具;桌面布局在窄屏\n    // 只是左侧多一条窄工具栏,可以接受。\n    layoutMode: "desktop",'


# 左侧画线工具栏(.vela-dtb)的图标默认色是主题的 fg-muted
# (#868a96,偏暗的灰),用户要求加亮:提到 fg-bright(#f0f3fa,
# 近白,即悬停时的亮度)。工具栏根节点的 color 是 JS 写的内联
# 样式,样式表规则必须带 !important 才压得过;--vela-fg-bright
# 变量由引擎 applyChromeTokens 写在同一根节点上,可直接引用。
_VELAHTML_BRIGHTEN_CSS = (
    '<style id="oo-dtb-brighten">'
    '.vela-dtb{color:var(--vela-fg-bright)!important}'
    '</style>'
)


# 成交量柱太暗的根源是两层透明度相乘:vela.html 的 colorChart 给
# 成交量定的默认不透明度只有 42%(十六进制 "6b"),引擎 paintVolume
# 绘制时又叠加 VOLUME_FILL_ALPHA=0.5 的 globalAlpha,实际只剩约
# 21%。补丁口径(2026-12-05 用户定版 95%):vela.html 侧强制全
# 不透明("ff"),总不透明度只由 bundle 侧一层控制,定为 95%。
_VELAHTML_VOL_ANCHOR = (
    'const own = (c) => (c && !/^#(089981|f23645)$/i.test(c) '
    '? volAlpha(c) : "6b");'
)
_VELAHTML_VOL_PATCH = (
    'const own = (c) => "ff"; /* oo-vol-brighten */'
)


_VELAHTML_HIDE_ATTR_CSS = (
    '<style id="oo-hide-attribution">'
    '.vela-attribution,.vela-attribution-custom{display:none!important}'
    '</style> <!-- OO_HIDE_ATTRIBUTION -->'
)


# Agent 画线桥:vela.html 的 labChart 只暴露了 drawingCount/
# drawingsNow,ws 在闭包里够不着——补 addDrawing/removeDrawing
# 直调 Vela 原生 drawings.add/remove(hline 带 style/text 标注),
# 注入脚本(_TRADEX_AGENT_JS)靠它把 MCP 画线真画到图表上。
# 上一轮画线没效果的根源:命令脚本只注入了 hub.html,真正的
# 图表页 vela.html 里根本没有轮询与渲染,hub 侧只弹了提示。
_VELAHTML_DRAW_BRIDGE_ANCHOR = "  drawingCount: () => {"
_VELAHTML_DRAW_BRIDGE_PATCH = (
    "  // OpenOrders Agent 画线桥(内置 MCP 画线落到原生 drawings)\n"
    "  addDrawing: (type, opts) => { try { const d = ws.chart.drawings.add(type, opts); return d ? { ok: true, id: d.id || d } : { ok: false }; } catch (e) { return { ok: false, error: String(e && e.message || e) }; } },\n"
    "  removeDrawing: (id) => { try { ws.chart.drawings.remove(id); return true; } catch (_) { return false; } },\n"
    # 手动画线持久化桥:drawBook(品种->画线文档)只在页面内存,
    # 刷新即丢——暴露整表读写,注入脚本存服务端/打开时恢复。
    "  drawBookNow: () => { try { const b = { ...drawBook }; cellsList().forEach((c) => { try { if (c && c.chart) b[cellSym.get(c.chart) || cellSymbol(c.chart)] = c.chart.drawings.toJSON(); } catch (_) {} }); return b; } catch (_) { return {}; } },\n"
    "  restoreDrawBook: (book) => { try { for (const k in drawBook) delete drawBook[k]; Object.assign(drawBook, book || {}); cellsList().forEach((c) => { if (c && c.chart) { const sym = cellSymbol(c.chart); cellSym.set(c.chart, sym); try { c.chart.drawings.fromJSON(drawBook[sym] || EMPTY_DRAWINGS); } catch (_) {} } }); return true; } catch (_) { return false; } },\n"
    # 残留线清理桥:drawingsNow 上游只回 id/type/anchors,认不出
    # AI 支撑/阻力线副本(布局文档/手动存储里混入的);drawingsFull
    # 回完整文档(style/text),symbolNow 回图表 cell 的真实品种
    # (LabDefaultSymbol 在图表内切品种时可能滞后)。
    "  drawingsFull: () => { try { return ws.chart.drawings.toJSON().drawings; } catch (_) { return []; } },\n"
    "  symbolNow: () => { try { return cellSymbol(ws.chart); } catch (_) { return ''; } },\n"
    "  drawingCount: () => {"
)


def _tradex_patch_velahtml(text: str) -> str:
    if _VELAHTML_LAYOUT_ANCHOR in text:
        text = text.replace(_VELAHTML_LAYOUT_ANCHOR,
                            _VELAHTML_LAYOUT_PATCH, 1)
    if "addDrawing:" not in text and \
            _VELAHTML_DRAW_BRIDGE_ANCHOR in text:
        text = text.replace(_VELAHTML_DRAW_BRIDGE_ANCHOR,
                            _VELAHTML_DRAW_BRIDGE_PATCH, 1)
    if "oo-agent-commands" not in text and "</body>" in text:
        text = text.replace("</body>",
                            _TRADEX_AGENT_JS + "</body>", 1)
    if "oo-vol-brighten" not in text and _VELAHTML_VOL_ANCHOR in text:
        text = text.replace(_VELAHTML_VOL_ANCHOR,
                            _VELAHTML_VOL_PATCH, 1)
    if "OO_HIDE_ATTRIBUTION" not in text and "</head>" in text:
        text = text.replace("</head>",
                            _VELAHTML_HIDE_ATTR_CSS + "</head>", 1)
    if "oo-dtb-brighten" not in text and "</head>" in text:
        text = text.replace("</head>",
                            _VELAHTML_BRIGHTEN_CSS + "</head>", 1)
    return text


# hub 顶栏(#bar)本身就是 overflow-x:auto 的可滑动横条。把主站的
# 「服务在线 / 重新检测 / 新窗口打开」三个控件以脚本形式追加到顶栏
# 末尾(引擎切换 seg 之后),随顶栏一起滑动,不再悬浮遮挡顶栏;
# 主站 Market.vue 侧只保留离线时的重新检测。状态走主站
# /api/tradex/status(同源,cookie 自动带),与主站口径一致。
# 本补丁在 _tradex_rewrite 的通用改写之后执行,注入文本里的
# "/api/..." 不会被二次改写成 /tradex/api/...。
_TRADEX_HUB_TOOLS = (
    '<style id="oo-bar-tools-style">'
    '#ooBarTools{display:flex;align-items:center;gap:8px;flex:none}'
    '#ooBarTools .oo-pill{border:1px solid var(--line);border-radius:3px;'
    'padding:4px 8px;font-size:12px;color:var(--bad)}'
    '#ooBarTools .oo-pill.ok{color:var(--ok)}'
    '#ooBarTools button{background:transparent;color:var(--dim);'
    'border:1px solid var(--line);border-radius:3px;padding:4px 8px;'
    'font:inherit;font-size:12px;cursor:pointer}'
    '#ooBarTools button:hover{background:var(--raised);color:var(--text)}'
    '</style>'
    '<script id="oo-bar-tools">(function(){'
    'var bar=document.getElementById("bar");'
    'if(!bar||document.getElementById("ooBarTools"))return;'
    'var wrap=document.createElement("span");wrap.id="ooBarTools";'
    "wrap.innerHTML='<span class=\"oo-pill\" id=\"ooPill\">检测中</span>'"
    "+'<button type=\"button\" id=\"ooRecheck\">重新检测</button>'"
    "+'<button type=\"button\" id=\"ooOpen\">新窗口打开</button>';"
    'bar.appendChild(wrap);'
    'var pill=document.getElementById("ooPill");'
    'function check(){'
    'return fetch("/api/tradex/status")'
    '.then(function(r){return r.json();})'
    '.then(function(d){var on=!!d.online;'
    'pill.textContent=on?"服务在线":"服务未启动";'
    'pill.className="oo-pill"+(on?" ok":"");return on;})'
    '.catch(function(){pill.textContent="服务未启动";'
    'pill.className="oo-pill";return false;});}'
    'document.getElementById("ooRecheck")'
    '.addEventListener("click",function(){'
    'check().then(function(on){if(on)location.reload();});});'
    'document.getElementById("ooOpen")'
    '.addEventListener("click",function(){'
    'window.open(location.href,"_blank");});'
    'check();setInterval(check,20000);'
    '})();</script>'
)


# Pine 脚本数据库同步补丁(配合 /api/tradex/pine-scripts* 数据库表):
# 必须赶在 hub.html 的 pine_convert.js / ind_core.js / pine_editor.js
# 之前执行,所以锚定在 pine_convert.js 的 script 标签前注入。
# 工作流:
#   1. 首次升级若浏览器 localStorage 里还存着旧脚本,一次性调用
#      POST /api/tradex/pine-scripts/import 无损导入 pine_scripts 表;
#   2. 随后每次打开直接从 GET /api/tradex/pine-scripts 拉取数据库权威列表,
#      覆盖 localStorage 缓存(删掉的脚本不会再被旧缓存复活);
#   3. 暴露 window.__ooPineDb 给 pine_editor.js 补丁直接做保存/删除/草稿入库
#      (大脚本不走 64KB keepalive 限制,1000+ 行 Pine 脚本也能可靠落库)。
_TRADEX_PINE_SYNC = (
    '<script id="oo-pine-sync">(function(){'
    '"use strict";'
    'var API_SCRIPTS="/api/tradex/pine-scripts";'
    'var API_IMPORT="/api/tradex/pine-scripts/import";'
    'var API_DRAFT="/api/tradex/pine-draft";'
    'var MIG_KEY="ooPineDbMigratedV1";'
    'function parse(s,d){try{var v=JSON.parse(s||"");'
    'return v==null?d:v;}catch(_){return d;}}'
    'function syncXhr(method,url,body){'
    'try{var x=new XMLHttpRequest();x.open(method,url,false);'
    'if(body!=null)x.setRequestHeader("Content-Type","application/json");'
    'x.send(body==null?null:body);'
    'return{status:x.status,text:x.responseText};}'
    'catch(_){return{status:0,text:""};}}'
    'if(!localStorage.getItem(MIG_KEY)){'
    'var locScripts=parse(localStorage.getItem("chartHubScripts"),[]);'
    'var locDraft=parse(localStorage.getItem("chartHubDraft"),null);'
    'var locTs=+(localStorage.getItem("ooPineDraftTs")||0);'
    'var hasLoc=(Array.isArray(locScripts)&&locScripts.length>0)||!!locDraft;'
    'if(hasLoc){'
    'var imp=syncXhr("POST",API_IMPORT,JSON.stringify({'
    'scripts:Array.isArray(locScripts)?locScripts:[],'
    'draft:locDraft,draftTs:locTs}));'
    'if(imp.status===200){try{localStorage.setItem(MIG_KEY,"1");}catch(_){}}'
    '}else{try{localStorage.setItem(MIG_KEY,"1");}catch(_){}}}'
    'var initRes=syncXhr("GET",API_SCRIPTS,null);'
    'if(initRes.status===200){'
    'var srv=parse(initRes.text,null);'
    'if(srv&&Array.isArray(srv.scripts)){'
    'try{localStorage.setItem("chartHubScripts",JSON.stringify(srv.scripts));}catch(_){}'
    'if(srv.draft){try{localStorage.setItem("chartHubDraft",JSON.stringify(srv.draft));}catch(_){}}}}'
    'var draftTimer=null,pendingDraft=null;'
    'function flushDraft(useKeepalive){'
    'if(draftTimer){clearTimeout(draftTimer);draftTimer=null;}'
    'if(!pendingDraft)return;'
    'var body=JSON.stringify({draft:pendingDraft,draftTs:Date.now()});'
    'pendingDraft=null;'
    'var opts={method:"PUT",headers:{"Content-Type":"application/json"},body:body};'
    'if(useKeepalive&&body.length<=50000)opts.keepalive=true;'
    'try{fetch(API_DRAFT,opts);}catch(_){}}'
    'window.addEventListener("pagehide",function(){flushDraft(true);});'
    'window.addEventListener("beforeunload",function(){flushDraft(true);});'
    'window.__ooPineDb={'
    'saveScript:function(m){'
    'var body=JSON.stringify({id:m.id,name:m.name,source:m.source,'
    'pine:m.pine,updated:m.updated});'
    'return fetch(API_SCRIPTS+"/"+encodeURIComponent(m.id),{'
    'method:"PUT",headers:{"Content-Type":"application/json"},body:body})'
    '.then(function(r){if(!r.ok)return r.text().then(function(t){'
    'throw new Error(t||("HTTP "+r.status));});return r.json();});},'
    'deleteScript:function(id){'
    'return fetch(API_SCRIPTS+"/"+encodeURIComponent(id),{method:"DELETE"})'
    '.then(function(r){if(!r.ok)return r.text().then(function(t){'
    'throw new Error(t||("HTTP "+r.status));});return r.json();});},'
    'saveDraft:function(draft){'
    'pendingDraft=draft;'
    'if(draftTimer)clearTimeout(draftTimer);'
    'draftTimer=setTimeout(function(){flushDraft(false);},400);}'
    '};'
    '})();</script>'
)


# pine_editor.js 数据库直连补丁:
#   1. saveDraft 同步落库到 pine_script_drafts 表;
#   2. 工具栏增加 Delete 按钮,可直接从 pine_scripts 表删除脚本;
#   3. edSave 立即调用 PUT /api/tradex/pine-scripts/{id} 落库并在控制台回显结果。
_PINE_ED_DRAFT_ANCHOR = (
    'const saveDraft = () => keep("chartHubDraft", '
    '{ id: ED.id, name: ED.name, source: ED.source });'
)
_PINE_ED_DRAFT_PATCH = (
    'const saveDraft = () => { const _d = { id: ED.id, name: ED.name, '
    'source: ED.source }; keep("chartHubDraft", _d); '
    'if (window.__ooPineDb) window.__ooPineDb.saveDraft(_d); };'
)
_PINE_ED_BAR_ANCHOR = (
    '<button class="btn" data-a="save">Save</button>'
    '<button class="btn primary" data-a="add">Add to chart</button>'
)
_PINE_ED_BAR_PATCH = (
    '<button class="btn" data-a="save">Save</button>'
    '<button class="btn" data-a="del" title="Delete from database">Delete</button>'
    '<button class="btn primary" data-a="add">Add to chart</button>'
)
_PINE_ED_WIRE_ANCHOR = (
    '  d.querySelector(\'[data-a="save"]\').onclick = edSave;\n'
    '  d.querySelector(\'[data-a="add"]\').onclick = edAdd;'
)
_PINE_ED_WIRE_PATCH = (
    '  d.querySelector(\'[data-a="save"]\').onclick = edSave;\n'
    '  const delBtn = d.querySelector(\'[data-a="del"]\');\n'
    '  if (delBtn) {\n'
    '    delBtn.disabled = !ED.id;\n'
    '    delBtn.onclick = edDelete;\n'
    '  }\n'
    '  d.querySelector(\'[data-a="add"]\').onclick = edAdd;'
)
_PINE_ED_SAVE_ANCHOR = (
    'function edSave() {\n'
    '  const name = (ED.name || "").trim() || "Untitled script", v = +((ED.source.match(/@version\\s*=\\s*(\\d+)/) || [])[1] || 1);\n'
    '  let m = ED.id && MINE.find((x) => x.id === ED.id);\n'
    '  if (!m) { m = { id: Date.now().toString(36) }; MINE.push(m); ED.id = m.id; }\n'
    '  Object.assign(m, { name, source: ED.source, pine: v, updated: Date.now() }); keep("chartHubScripts", MINE); saveDraft();\n'
    '  edLog(`Saved "${name}" in My scripts.`); if (openPanel === "pine") renderPine();\n'
    '}'
)
_PINE_ED_SAVE_PATCH = (
    'function edSave() {\n'
    '  const name = (ED.name || "").trim() || "Untitled script", v = +((ED.source.match(/@version\\s*=\\s*(\\d+)/) || [])[1] || 1);\n'
    '  let m = ED.id && MINE.find((x) => x.id === ED.id);\n'
    '  if (!m) { m = { id: Date.now().toString(36) }; MINE.push(m); ED.id = m.id; }\n'
    '  Object.assign(m, { name, source: ED.source, pine: v, updated: Date.now() }); keep("chartHubScripts", MINE); saveDraft();\n'
    '  if (typeof indChanged === "function") indChanged();\n'
    '  if (window.__ooPineDb) {\n'
    '    edLog(`Saving "${name}" to database...`);\n'
    '    window.__ooPineDb.saveScript(m)\n'
    '      .then(() => { edLog(`Saved "${name}" to database.`); })\n'
    '      .catch((err) => { edLog(`Database save failed: ${err && err.message || err}`, true); });\n'
    '  } else {\n'
    '    edLog(`Saved "${name}" in My scripts.`);\n'
    '  }\n'
    '  if (openPanel === "pine") renderPine();\n'
    '}\n'
    'function edDelete() {\n'
    '  if (!ED.id) return;\n'
    '  const m = MINE.find((x) => x.id === ED.id);\n'
    '  const label = (m && m.name) || ED.name || ED.id;\n'
    '  if (!confirm(`确定从数据库删除脚本 "${label}" 吗？`)) return;\n'
    '  const delId = ED.id;\n'
    '  const finish = () => {\n'
    '    MINE = MINE.filter((x) => x.id !== delId);\n'
    '    keep("chartHubScripts", MINE);\n'
    '    Object.assign(ED, { id: null, name: "Untitled script", source: "//@version=6\\nindicator(\\"My script\\")\\nplot(close)\\n", key: null });\n'
    '    saveDraft();\n'
    '    if (typeof indChanged === "function") indChanged();\n'
    '    edLog(`Deleted "${label}" from database.`);\n'
    '    if (openPanel === "pine") renderPine();\n'
    '  };\n'
    '  if (window.__ooPineDb) {\n'
    '    window.__ooPineDb.deleteScript(delId)\n'
    '      .then(finish)\n'
    '      .catch((err) => { edLog(`Database delete failed: ${err && err.message || err}`, true); });\n'
    '  } else {\n'
    '    finish();\n'
    '  }\n'
    '}'
)


def _tradex_patch_pine_editorjs(text: str) -> str:
    if _PINE_ED_DRAFT_ANCHOR in text:
        text = text.replace(_PINE_ED_DRAFT_ANCHOR, _PINE_ED_DRAFT_PATCH, 1)
    if _PINE_ED_BAR_ANCHOR in text:
        text = text.replace(_PINE_ED_BAR_ANCHOR, _PINE_ED_BAR_PATCH, 1)
    if _PINE_ED_WIRE_ANCHOR in text:
        text = text.replace(_PINE_ED_WIRE_ANCHOR, _PINE_ED_WIRE_PATCH, 1)
    if _PINE_ED_SAVE_ANCHOR in text:
        text = text.replace(_PINE_ED_SAVE_ANCHOR, _PINE_ED_SAVE_PATCH, 1)
    return text


# Agent 命令通道注入(hub.html 与 vela.html 都注入):轮询本站
# /api/tradex/agent-commands,把 Agent 经内置 MCP 下发的命令真落到
# 图表——切换品种/周期走 labChart.setMarket/setTF,加指标走
# labChart.addNative,画线走 Vela 原生 drawings.add(hline 等,
# 带颜色与文字标注),不再只是弹提示。画线以服务端 state.drawings
# 为准每轮对账(幂等):页面刷新/切品种回来/命令被另一页面先 ack
# 都能补画;只删自己画的线,不碰用户手动画线。用户手动删除 AI 线
# 会被判定(本页见过+连续两轮缺失)并上报服务端移除状态,不再复现
# (2026-12-19 用户实测删了又浮现后修复)。vela.html 侧另有
# labChart.addDrawing/removeDrawing 桥补丁(见 _tradex_patch_velahtml)。
_TRADEX_AGENT_JS = """<script id="oo-agent-commands">
(function(){
  var seqKey='ooTradexCmdSeq:'+location.pathname;
  var since=+(localStorage.getItem(seqKey)||0);
  var embedded=false;
  try{embedded=window.self!==window.top;}catch(_){embedded=true;}
  function toast(msg){
    if(embedded)return;  // hub 外壳会弹,iframe 里不重复
    var d=document.createElement('div');
    d.textContent=msg;
    d.style.cssText='position:fixed;right:16px;bottom:16px;z-index:99999;'
      +'background:#1f2d3d;color:#fff;padding:10px 14px;border-radius:8px;'
      +'font-size:13px;box-shadow:0 4px 16px rgba(0,0,0,.35);max-width:80vw';
    document.body.appendChild(d);
    setTimeout(function(){d.remove();},5000);
  }
  function describe(c){
    var p=c.payload||{};
    if(c.type==='switch')return 'Agent 已切换图表:'+p.symbol+' '+p.timeframe;
    if(c.type==='add_indicator')return 'Agent 已加指标:'+p.name;
    if(c.type==='remove_indicator')return 'Agent 已移除指标:'+p.name;
    if(c.type==='add_drawing')return 'Agent 已添加画线:'
      +(p.text||p.type)+(p.price!=null?' @ '+p.price:'');
    if(c.type==='draw_support_resistance')
      return 'Agent 已画支撑/阻力:'+p.symbol+' '+p.timeframe
        +' 支撑'+(p.support||[]).map(function(x){return x.price;}).join('/')
        +' 阻力'+(p.resistance||[]).map(function(x){return x.price;}).join('/');
    if(c.type==='clear_drawings')return 'Agent 已清空画线';
    if(c.type==='pine_run')return 'Agent 已打开 Pine 脚本:'+(p.name||p.id);
    return 'Agent 命令:'+c.type;
  }
  function chart(){return window.labChart||null;}
  function curSymbol(){
    var lc=chart(),real='';
    try{real=lc&&lc.symbolNow?lc.symbolNow():'';}catch(_){}
    return String(real||window.LabDefaultSymbol||'')
      .replace(/^lab:/,'').toUpperCase();
  }
  // AI 支撑/阻力线签名:hline+虚线+支撑绿/阻力红+文字「支撑 3657.40」。
  // 布局文档 autosave 与手动存储都可能混入 AI 线副本(第三/第二存储),
  // 只靠 localStorage 的 id 映射认不全——签名是副本的统一身份:
  // 对账认领同价位副本不重复画、清掉状态里已没有的孤儿副本,
  // 手动存储保存/恢复时一律剔除签名线,存量副本自愈。
  function isSrLine(d){
    if(!d||d.type!=='hline')return false;
    var st=d.style||{},tx=(d.text&&d.text.value)||'';
    var col=String(st.lineColor||'').toLowerCase();
    return st.lineStyle==='dashed'
      &&(col==='#26a69a'||col==='#ef5350')
      &&/^(支撑|阻力|压力)\\s*-?\\d/.test(tx);
  }
  function priceOf(d){
    var a=(d&&d.anchors&&d.anchors[0])||{};
    return a.price!=null?+a.price:null;
  }
  // ---- 画线对账:state.drawings -> Vela 原生 drawings ----
  function loadMap(){
    try{return JSON.parse(localStorage.getItem('ooAgentDrawn')||'{}');}
    catch(_){return {};}
  }
  function saveMap(m){
    try{localStorage.setItem('ooAgentDrawn',JSON.stringify(m));}catch(_){}
  }
  function colorOf(d){
    if(d.kind==='support')return '#26a69a';
    if(d.kind==='resistance')return '#ef5350';
    if(d.text&&d.text.indexOf('支撑')>=0)return '#26a69a';
    if(d.text&&(d.text.indexOf('阻力')>=0||d.text.indexOf('压力')>=0))
      return '#ef5350';
    return '#f5a623';
  }
  function anchorsOf(d){
    function t(v){return v==null?Date.now():(v<1e12?v*1000:v);}
    if(d.type==='trendline'||d.type==='hray')
      return [{time:t(d.time),price:d.price},
              {time:t(d.time2),price:d.price2!=null?d.price2:d.price}];
    return [{time:t(d.time),price:d.price}];
  }
  // 手动删除判定:本页面确认画出过(seenAlive)的当前品种 AI 线
  // 连续两轮对账都缺失 -> 判定用户手动删除,上报服务端移除状态,
  // 且本页 suppressed 不再补画。页面刚打开还没画完/切品种过滤
  // 不算删除:seenAlive 只在本页亲眼见过线在图上时才置位,
  // 切走品种的线不在 desired 里、不会进入判定。
  var seenAlive={},missingStreak={},suppressed={};
  function reportRemoved(ids){
    if(!ids.length)return;
    fetch('/api/tradex/agent-drawings/remove',{method:'POST',
      credentials:'same-origin',
      headers:{'Content-Type':'application/json'},
      body:JSON.stringify({ids:ids})}).catch(function(){});
  }
  var lastSym='';
  function reconcileDrawings(state){
    var lc=chart();
    if(!lc||!lc.addDrawing||!state)return;
    var sym=curSymbol();
    if(sym!==lastSym){
      // 切品种:旧判定作废,线在本品种亲眼见过才重新计删除判定,
      // 避免切品种加载瞬间把新品种的线误判成手动删除。
      lastSym=sym;seenAlive={};missingStreak={};
    }
    var desired=(state.drawings||[]).filter(function(d){
      return d.price!=null&&(!d.symbol||!sym
        ||String(d.symbol).toUpperCase()===sym);
    });
    var want={};
    desired.forEach(function(d){want[d.id]=d;});
    var existing={},existingList=[];
    try{existingList=(lc.drawingsFull?lc.drawingsFull()
      :(lc.drawingsNow?lc.drawingsNow():[]))||[];}catch(_){}
    existingList.forEach(function(x){existing[x.id]=x;});
    var map=loadMap(),changed=false,removedIds=[];
    Object.keys(map).forEach(function(agentId){
      if(!want[agentId]){
        // 状态里没了:若线还在当前图表上就删掉(切品种被 drawBook
        // 收走的线不在当前图表,等切回来对账时再删)
        if(existing[map[agentId].velaId]&&lc.removeDrawing)
          lc.removeDrawing(map[agentId].velaId);
        if(!existing[map[agentId].velaId]
            &&map[agentId].symbol===sym){
          delete map[agentId];changed=true;
        }else if(existing[map[agentId].velaId]){
          delete map[agentId];changed=true;
        }
        delete seenAlive[agentId];delete missingStreak[agentId];
      }
    });
    // 认领副本:状态里要的线若图上已有同签名同价位的线(布局/手动
    // 存储恢复的副本,或别的浏览器画的),直接认领不重复画——重叠
    // 双线正是「删了还有一条」的来源。每个副本只认领给一条。
    var claimed={};
    desired.forEach(function(d){
      var rec=map[d.id];
      if(rec&&existing[rec.velaId])claimed[rec.velaId]=d.id;
    });
    desired.forEach(function(d){
      if(suppressed[d.id])return;
      var rec=map[d.id];
      if(rec&&existing[rec.velaId])return;
      if(d.kind!=='support'&&d.kind!=='resistance')return;
      for(var i=0;i<existingList.length;i++){
        var x=existingList[i];
        if(claimed[x.id]||!isSrLine(x))continue;
        var xp=priceOf(x);
        if(xp!=null&&Math.abs(xp-(+d.price))<0.011){
          map[d.id]={velaId:x.id,symbol:sym};changed=true;
          claimed[x.id]=d.id;break;
        }
      }
    });
    // 孤儿清理:图上有签名线但状态里没有对应条目(已手动删除/已
    // 清除,副本却被布局或手动存储恢复回来)——直接删掉,不等用户
    // 再删一次。用户手画的同签名线无法与 AI 线区分,同等对待。
    existingList.forEach(function(x){
      if(isSrLine(x)&&!claimed[x.id]&&lc.removeDrawing){
        lc.removeDrawing(x.id);delete existing[x.id];
      }
    });
    // 删除上报兜底:已判定删除但服务端状态里还在(上报失败/被覆盖),
    // 每 3 轮重报一次,直到状态里消失——否则刷新后又从状态画回来。
    desired.forEach(function(d){
      if(!suppressed[d.id])return;
      suppressed[d.id]++;
      if(suppressed[d.id]%3===0)removedIds.push(d.id);
    });
    var anyPresent=desired.some(function(d){
      var r=map[d.id];return r&&existing[r.velaId];});
    desired.forEach(function(d){
      if(suppressed[d.id])return;  // 已判定手动删除,等服务端状态更新
      var rec=map[d.id];
      if(rec&&existing[rec.velaId]){
        seenAlive[d.id]=1;missingStreak[d.id]=0;return;
      }
      if(rec&&seenAlive[d.id]&&rec.symbol===sym){
        // 本页画出过、当前品种、现在不见了:防抖后判定手动删除。
        // 全部线同时缺失可能是图表重载未恢复,多等一轮(3 轮)。
        missingStreak[d.id]=(missingStreak[d.id]||0)+1;
        if(missingStreak[d.id]>=(anyPresent?2:3)){
          suppressed[d.id]=1;removedIds.push(d.id);
          delete map[d.id];changed=true;
          delete seenAlive[d.id];delete missingStreak[d.id];
        }
        return;  // 判定期间不补画,避免删了又闪回来
      }
      var color=colorOf(d);
      var opts={paneId:'price',anchors:anchorsOf(d),
        style:{lineColor:color,lineWidth:2,
               lineStyle:(d.kind==='support'||d.kind==='resistance')
                 ?'dashed':'solid'}};
      if(d.text)opts.text={value:d.text,color:color,size:12};
      var r=null;
      try{r=lc.addDrawing(d.type||'hline',opts);}catch(_){}
      var vid=r&&(r.id||(typeof r==='string'?r:null));
      if(vid){map[d.id]={velaId:vid,symbol:sym};changed=true;
        claimed[vid]=d.id;}
    });
    if(changed)saveMap(map);
    reportRemoved(removedIds);
  }
  // ---- 指标:名字 -> Vela native type ----
  var nativeCache=null;
  function addIndicator(name,params){
    var lc=chart();
    if(!lc||!lc.addNative)return;
    var want=String(name||'').toUpperCase();
    var aliases={MA:['ma','sma','movingaverage'],EMA:['ema'],
      RSI:['rsi'],MACD:['macd'],BOLL:['boll','bb','bollinger'],
      ATR:['atr']};
    function go(list){
      var hit=null;
      (list||[]).forEach(function(n){
        var ty=String(n.type||'').toLowerCase();
        var title=String(n.title||'').toUpperCase();
        if(!hit&&((aliases[want]||[want.toLowerCase()]).indexOf(ty)>=0
            ||title===want))hit=n;
      });
      if(hit)lc.addNative(hit.type,params&&params.period
        ?{length:params.period}:undefined);
      else toast('TradeX 没有可加的 '+want+' 指标');
    }
    if(nativeCache){go(nativeCache);return;}
    if(lc.natives)lc.natives().then(function(list){
      nativeCache=list;go(list);}).catch(function(){go([]);});
  }
  function removeIndicator(name){
    var lc=chart();
    if(!lc||!lc.onChart)return;
    var want=String(name||'').toUpperCase();
    (lc.onChart()||[]).forEach(function(h){
      if(String(h.title||'').toUpperCase().indexOf(want)>=0
          ||String(h.native||'').toUpperCase()===want){
        if(lc.removePine)lc.removePine(h.id);
      }
    });
  }
  function runPine(p){
    var lc=chart();
    if(!lc||!lc.addPine)return;
    fetch('/api/tradex/pine-scripts',{credentials:'same-origin'})
      .then(function(r){return r.ok?r.json():null;})
      .then(function(j){
        if(!j)return;
        var sc=(j.scripts||[]).filter(function(x){
          return x.id===p.id||x.name===p.name;})[0];
        if(sc&&sc.source)lc.addPine(sc.source);
      }).catch(function(){});
  }
  function apply(c,state){
    var p=c.payload||{},lc=chart();
    try{
      if(c.type==='switch'&&lc&&lc.setMarket&&p.symbol
          &&p.symbol.toUpperCase()!==curSymbol())
        lc.setMarket(p.symbol,p.timeframe);
      else if(c.type==='switch'&&lc&&lc.setTF&&p.timeframe)
        lc.setTF(p.timeframe);
      else if(c.type==='add_indicator')addIndicator(p.name,p.params);
      else if(c.type==='remove_indicator')removeIndicator(p.name);
      else if(c.type==='pine_run')runPine(p);
    }catch(_){}
    reconcileDrawings(state);
    try{window.dispatchEvent(new CustomEvent('oo-tradex-command',
      {detail:{command:c,state:state}}));}catch(_){}
    if(typeof window.__ooTradexApply==='function'){
      try{window.__ooTradexApply(c,state);}catch(_){}
    }
    toast(describe(c));
  }
  // ---- 手动画线持久化(与 AI 线独立存储,互不干扰) ----
  // drawBook 只在页面内存,刷新即丢:把手动线(剔除 AI 线)整表
  // 存服务端,打开时先恢复再开始 AI 对账。恢复成功前不保存,
  // 避免空表覆盖服务端;恢复超时则本页不保存,防误删。
  var manualReady=false,lastManualJson='',manualSaveTimer=null;
  function aiVelaIdsBySymbol(){
    var m=loadMap(),out={};
    Object.keys(m).forEach(function(id){
      var s=m[id].symbol||'';(out[s]=out[s]||{})[m[id].velaId]=1;});
    return out;
  }
  function manualSnapshot(){
    var lc=chart();
    if(!lc||!lc.drawBookNow)return null;
    var book=lc.drawBookNow()||{},ai=aiVelaIdsBySymbol(),clean={};
    Object.keys(book).forEach(function(sym){
      var doc=book[sym]||{};
      var ds=(doc.drawings||[]).filter(function(d){
        return !isSrLine(d)&&!(ai[sym]&&ai[sym][d.id]);});
      if(ds.length)clean[sym]={version:doc.version||1,drawings:ds};
    });
    return clean;
  }
  function saveManual(){
    if(!manualReady)return;
    var snap=manualSnapshot();if(!snap)return;
    var j=JSON.stringify(snap);
    if(j===lastManualJson)return;
    clearTimeout(manualSaveTimer);
    manualSaveTimer=setTimeout(function(){
      lastManualJson=j;
      fetch('/api/tradex/manual-drawings',{method:'POST',
        credentials:'same-origin',keepalive:true,
        headers:{'Content-Type':'application/json'},
        body:JSON.stringify({book:JSON.parse(j)})}).catch(function(){});
    },800);
  }
  function restoreManual(done){
    var lc=chart();
    if(!lc||!lc.restoreDrawBook){done();return;}
    var finished=false;
    function fin(){if(!finished){finished=true;done();}}
    setTimeout(fin,3000);
    fetch('/api/tradex/manual-drawings',{credentials:'same-origin'})
      .then(function(r){return r.ok?r.json():null;})
      .then(function(j){
        if(finished)return;  // 已超时:不恢复不保存,防覆盖
        if(j&&j.book){
          var cur=manualSnapshot()||{},merged={},stripped=false;
          Object.keys(j.book).forEach(function(s){
            var doc=j.book[s]||{};
            var ds=(doc.drawings||[]).filter(function(d){
              if(isSrLine(d)){stripped=true;return false;}
              return true;});
            merged[s]={version:doc.version||1,drawings:ds};});
          Object.keys(cur).forEach(function(s){
            var ids={};
            ((merged[s]||{}).drawings||[]).forEach(function(d){
              ids[d.id]=1;});
            var extra=cur[s].drawings.filter(function(d){
              return !ids[d.id];});
            merged[s]={version:1,drawings:
              ((merged[s]||{}).drawings||[]).concat(extra)};
          });
          lc.restoreDrawBook(merged);
          manualReady=true;
          lastManualJson=JSON.stringify(manualSnapshot()||{});
          if(stripped){lastManualJson='';saveManual();}
        }
        fin();
      }).catch(fin);
  }
  function poll(){
    fetch('/api/tradex/agent-commands?since='+since,
      {credentials:'same-origin'})
      .then(function(r){return r.ok?r.json():null;})
      .then(function(j){
        if(!j)return;
        try{localStorage.setItem('ooTradexAgentState',
          JSON.stringify(j.state));}catch(_){}
        (j.commands||[]).forEach(function(c){apply(c,j.state);});
        reconcileDrawings(j.state);
        saveManual();
        if(j.seq&&j.seq>since){
          since=j.seq;
          try{localStorage.setItem(seqKey,String(since));}catch(_){}
          fetch('/api/tradex/agent-commands/ack',{method:'POST',
            credentials:'same-origin',
            headers:{'Content-Type':'application/json'},
            body:JSON.stringify({seq:since})}).catch(function(){});
        }
      }).catch(function(){});
  }
  restoreManual(function(){poll();setInterval(poll,3000);});
})();
</script>"""


# TradeX 图表布局数据库同步补丁(配合 /api/tradex/active-layout):
# 必须赶在 hub.html 的 theme.js / ind_core.js / 内联脚本 / layouts.js
# 之前执行,所以锚定在 theme.js 的 script 标签前注入。
# 解决两个跨设备/刷新痛点:
#   1. 换设备/清缓存时 localStorage 无 chartHubLayoutId,上游只按
#      saved_at 盲选最新一条(容易误加载空图 "My layout" 且触发二次
#      location.reload() 与 60 秒冷却);现在首屏前直接同步拉取服务端
#      权威激活布局(未显式切过时优先名为 default 的布局),一次渲染到位;
#   2. 同设备/多设备刷新时,上游 layoutsBeforeReapply 只恢复 Vela
#      画线/图表设置,不恢复 doc.hub / doc.theme / doc.inds,导致旧
#      localStorage 指标残留甚至 2.5 秒后反向覆盖数据库。启动前统一
#      用数据库权威快照覆盖本地缓存,保证刷新与换设备永远一致。
_TRADEX_LAYOUT_SYNC = (
    '<script id="oo-layout-sync">(function(){'
    '"use strict";'
    'try{'
    'var x=new XMLHttpRequest();'
    'x.open("GET","/api/tradex/active-layout",false);'
    'x.send(null);'
    'if(x.status!==200||!x.responseText)return;'
    'var srv=JSON.parse(x.responseText);'
    'if(!srv||!srv.id||!srv.doc||typeof srv.doc!=="object")return;'
    'var doc=srv.doc;'
    'localStorage.setItem("chartHubLayoutId",String(srv.id));'
    'if(doc.hub&&typeof doc.hub==="object")'
    'localStorage.setItem("chartHub",JSON.stringify(doc.hub));'
    'if(doc.theme&&typeof doc.theme==="object")'
    'localStorage.setItem("chartHubTheme",JSON.stringify(doc.theme));'
    'localStorage.setItem("chartHubIndicators",'
    'JSON.stringify(Array.isArray(doc.inds)?doc.inds:[]));'
    '}catch(_){}'
    '})();</script>'
)


_LAYOUTS_JS_LOAD_ANCHOR = '      lsSet(LS_ID, id); location.reload();'
_LAYOUTS_JS_LOAD_PATCH = (
    '      lsSet(LS_ID, id);\n'
    '      try { await fetch("/api/tradex/active-layout", {'
    ' method: "PUT", credentials: "same-origin",'
    ' headers: { "Content-Type": "application/json" },'
    ' body: JSON.stringify({ id }) }); } catch (_) {}\n'
    '      location.reload();'
)


def _tradex_patch_layoutsjs(text: str) -> str:
    if _LAYOUTS_JS_LOAD_ANCHOR in text:
        text = text.replace(
            _LAYOUTS_JS_LOAD_ANCHOR, _LAYOUTS_JS_LOAD_PATCH, 1)
    return text


def _tradex_patch_hubhtml(text: str) -> str:
    if "oo-layout-sync" not in text and \
            '<script src="theme.js"></script>' in text:
        text = text.replace('<script src="theme.js"></script>',
                            _TRADEX_LAYOUT_SYNC
                            + '<script src="theme.js"></script>', 1)
    if "oo-pine-sync" not in text and \
            '<script src="pine_convert.js">' in text:
        text = text.replace('<script src="pine_convert.js">',
                            _TRADEX_PINE_SYNC
                            + '<script src="pine_convert.js">', 1)
    if "oo-bar-tools" not in text and "</body>" in text:
        text = text.replace("</body>",
                            _TRADEX_HUB_TOOLS + "</body>", 1)
    if "oo-agent-commands" not in text and "</body>" in text:
        text = text.replace("</body>",
                            _TRADEX_AGENT_JS + "</body>", 1)
    return text


def _tradex_patch_labjs(text: str) -> str:
    if _LABJS_WSURL_ANCHOR in text:
        text = text.replace(_LABJS_WSURL_ANCHOR, _LABJS_WSURL_PATCH, 1)
    if _LABJS_BARS_ANCHOR in text:
        text = _TRADEX_BARS_WS_JS + text.replace(
            _LABJS_BARS_ANCHOR, _LABJS_BARS_PATCH, 1)
    if _LABJS_LIVE_ANCHOR in text:
        text = text.replace(_LABJS_LIVE_ANCHOR, _LABJS_LIVE_PATCH, 1)
    return text


def _tradex_rewrite(content: bytes, path: str = "") -> bytes:
    text = content.decode("utf-8", errors="ignore")
    for quote in ('"', "'", "`"):
        text = text.replace(f"{quote}/api/", f"{quote}/tradex/api/")
        text = text.replace(f"{quote}/api{quote}",
                            f"{quote}/tradex/api{quote}")
    text = text.replace('src="/', 'src="/tradex/')
    text = text.replace("src='/", "src='/tradex/")
    text = text.replace('href="/', 'href="/tradex/')
    text = text.replace("href='/", "href='/tradex/")
    if path.rstrip("/").lower().endswith("lab.js"):
        text = _tradex_patch_labjs(text)
    if path.rstrip("/").lower().endswith("pine_editor.js"):
        text = _tradex_patch_pine_editorjs(text)
    if path.rstrip("/").lower().endswith("layouts.js"):
        text = _tradex_patch_layoutsjs(text)
    if path.rstrip("/").lower().endswith("vela.html"):
        text = _tradex_patch_velahtml(text)
    if path.rstrip("/").lower().endswith("hub.html"):
        text = _tradex_patch_hubhtml(text)
    # 引擎 bundle 里成交量绘制的第二层透明度(见 _VELAHTML_VOL_ANCHOR
    # 注释):0.5 -> 0.95(2026-12-05 用户定版:总不透明度 95%)。
    # 锚点只在 vela.bundle.js 里出现,其他文件不含该串、自动跳过;
    # 上游若改了数值,补丁失效但无副作用。
    if "VOLUME_FILL_ALPHA = 0.5" in text:
        text = text.replace("VOLUME_FILL_ALPHA = 0.5",
                            "VOLUME_FILL_ALPHA = 0.95")
    # 其他引擎(Lightweight/KLineChart)的成交量色在 theme.js 里写死
    # 42% 不透明度,同样提到 95%,与 Vela 口径对齐。
    if path.rstrip("/").lower().endswith("theme.js"):
        text = text.replace(
            "t.upVol = hexA(t.up, 0.42); t.downVol = hexA(t.down, 0.42);",
            "t.upVol = hexA(t.up, 0.95); t.downVol = hexA(t.down, 0.95);")
    return text.encode("utf-8")


def _tradex_check(request: Request) -> str:
    username = _users.validate_token(
        request.cookies.get("openorders_session") or "") or ""
    if not username:
        raise HTTPException(401, "未登录")
    if _license_gate_blocks("/api/"):
        raise HTTPException(403, "授权无效或已过期")
    return username


@app.get("/api/tradex/status")
async def tradex_status():
    if _tradex.is_ready:
        return {"online": True, "embedded": True}
    if _TRADEX_HTTP_ENV:
        try:
            async with httpx.AsyncClient(timeout=3,
                                         trust_env=False) as client:
                resp = await client.get(f"{_TRADEX_HTTP_ENV}/api/status")
            return {"online": resp.status_code == 200,
                    "embedded": False, "upstream": _TRADEX_HTTP_ENV}
        except Exception:
            return {"online": False, "embedded": False,
                    "upstream": _TRADEX_HTTP_ENV}
    return {"online": False, "embedded": True, "error": _tradex.error}


# TradeX Pine Script 数据库存储（pine_scripts / pine_script_drafts 表）:
# 每个 Pine 脚本独立落库一行（支持增/改/查/删），编辑草稿按用户存入
# pine_script_drafts 表；旧 local_settings['tradex_pine_storage'] 数据
# 会在 sidecar.connect() 首次建表时自动无损迁移。
# 同时保留 /api/tradex/pine-storage 兼容旧前端缓存。
_PINE_SCRIPT_MAX_BYTES = 2_000_000
_PINE_IMPORT_MAX_BYTES = 10_000_000


def _validate_pine_script_payload(payload: dict, default_id: str = "") -> dict:
    sid = str(payload.get("id") or default_id or "").strip()
    if not sid:
        sid = _uuid.uuid4().hex[:12]
    if len(sid) > 80:
        raise HTTPException(400, "脚本 id 过长")
    name = str(payload.get("name") or "").strip() or "Untitled script"
    if len(name) > 200:
        name = name[:200]
    source = payload.get("source")
    if source is None:
        source = ""
    if not isinstance(source, str):
        raise HTTPException(400, "source 必须是字符串")
    if len(source.encode("utf-8")) > _PINE_SCRIPT_MAX_BYTES:
        raise HTTPException(400, "单个脚本大小超过 2 MB 上限")
    pine_ver = None
    if payload.get("pine") is not None:
        try:
            pine_ver = int(payload["pine"])
        except (TypeError, ValueError):
            pine_ver = None
    updated_at = None
    if payload.get("updated") is not None:
        try:
            updated_at = int(payload["updated"])
        except (TypeError, ValueError):
            updated_at = None
    return {
        "id": sid,
        "name": name,
        "source": source,
        "pine": pine_ver,
        "updated": updated_at,
    }


@app.get("/api/tradex/active-layout")
async def tradex_active_layout_get(request: Request):
    username = _tradex_check(request)
    item = sidecar.resolve_active_tradex_layout(username)
    return JSONResponse(
        item or {"id": "", "doc": None},
        headers=dict(_NO_CACHE_HEADERS),
    )


@app.put("/api/tradex/active-layout")
async def tradex_active_layout_put(request: Request, payload: dict):
    username = _tradex_check(request)
    layout_id = str(payload.get("id") or "").strip()
    ok = sidecar.set_active_tradex_layout_id(username, layout_id)
    if layout_id and not ok:
        raise HTTPException(404, "布局不存在")
    return JSONResponse(
        {"ok": True, "id": layout_id},
        headers={"Cache-Control": "no-store"},
    )


@app.get("/api/tradex/pine-scripts")
async def tradex_pine_scripts_list(request: Request):
    username = _tradex_check(request)
    scripts = sidecar.list_pine_scripts()
    draft, draft_ts = sidecar.get_pine_draft(username)
    return {"scripts": scripts, "draft": draft, "draftTs": draft_ts}


@app.post("/api/tradex/pine-scripts/import")
async def tradex_pine_scripts_import(request: Request, payload: dict):
    username = _tradex_check(request)
    scripts = payload.get("scripts")
    if not isinstance(scripts, list):
        raise HTTPException(400, "scripts 必须是数组")
    draft = payload.get("draft")
    if draft is not None and not isinstance(draft, dict):
        raise HTTPException(400, "draft 必须是对象或 null")
    raw_size = len(json.dumps(payload, ensure_ascii=False).encode("utf-8"))
    if raw_size > _PINE_IMPORT_MAX_BYTES:
        raise HTTPException(400, "导入脚本总大小超限")
    imported = sidecar.import_pine_scripts(scripts)
    if draft is not None:
        cur_draft, cur_ts = sidecar.get_pine_draft(username)
        try:
            in_ts = int(payload.get("draftTs") or 0)
        except (TypeError, ValueError):
            in_ts = 0
        if cur_draft is None or in_ts > cur_ts:
            sidecar.save_pine_draft(username, draft, in_ts or None)
    all_scripts = sidecar.list_pine_scripts()
    final_draft, final_ts = sidecar.get_pine_draft(username)
    return {
        "ok": True,
        "imported": imported,
        "count": len(all_scripts),
        "scripts": all_scripts,
        "draft": final_draft,
        "draftTs": final_ts,
    }


@app.post("/api/tradex/pine-scripts")
async def tradex_pine_script_create(request: Request, payload: dict):
    _tradex_check(request)
    parsed = _validate_pine_script_payload(payload)
    saved = sidecar.upsert_pine_script(
        parsed["id"], parsed["name"], parsed["source"],
        pine_version=parsed["pine"], updated_at=parsed["updated"],
    )
    return {"ok": True, "script": saved}


@app.put("/api/tradex/pine-scripts/{script_id}")
async def tradex_pine_script_upsert(
    request: Request, script_id: str, payload: dict
):
    _tradex_check(request)
    parsed = _validate_pine_script_payload(payload, default_id=script_id)
    saved = sidecar.upsert_pine_script(
        script_id, parsed["name"], parsed["source"],
        pine_version=parsed["pine"], updated_at=parsed["updated"],
    )
    return {"ok": True, "script": saved}


@app.delete("/api/tradex/pine-scripts/{script_id}")
async def tradex_pine_script_delete(request: Request, script_id: str):
    _tradex_check(request)
    deleted = sidecar.delete_pine_script(script_id)
    return {"ok": True, "id": script_id, "deleted": deleted}


@app.put("/api/tradex/pine-draft")
async def tradex_pine_draft_put(request: Request, payload: dict):
    username = _tradex_check(request)
    draft = payload.get("draft")
    if draft is not None and not isinstance(draft, dict):
        raise HTTPException(400, "draft 必须是对象或 null")
    if isinstance(draft, dict):
        src = str(draft.get("source") or "")
        if len(src.encode("utf-8")) > _PINE_SCRIPT_MAX_BYTES:
            raise HTTPException(400, "草稿大小超过 2 MB 上限")
    try:
        draft_ts = int(payload.get("draftTs") or 0) or None
    except (TypeError, ValueError):
        draft_ts = None
    saved_ts = sidecar.save_pine_draft(username, draft, draft_ts)
    return {"ok": True, "draftTs": saved_ts}


@app.get("/api/tradex/pine-storage")
async def tradex_pine_storage_get(request: Request):
    username = _tradex_check(request)
    scripts = sidecar.list_pine_scripts()
    draft, draft_ts = sidecar.get_pine_draft(username)
    return {"scripts": scripts, "draft": draft, "draftTs": draft_ts}


@app.put("/api/tradex/pine-storage")
async def tradex_pine_storage_put(request: Request, payload: dict):
    username = _tradex_check(request)
    scripts = payload.get("scripts")
    if not isinstance(scripts, list):
        raise HTTPException(400, "scripts 必须是数组")
    draft = payload.get("draft")
    if draft is not None and not isinstance(draft, dict):
        raise HTTPException(400, "draft 必须是对象或 null")
    raw_size = len(json.dumps(payload, ensure_ascii=False).encode("utf-8"))
    if raw_size > _PINE_IMPORT_MAX_BYTES:
        raise HTTPException(400, "脚本总大小超限")
    try:
        draft_ts = int(payload.get("draftTs") or 0) or None
    except (TypeError, ValueError):
        draft_ts = None
    count = sidecar.replace_all_pine_scripts(scripts)
    sidecar.save_pine_draft(username, draft, draft_ts)
    return {"ok": True, "count": count}


# 内置 MCP Streamable HTTP 通用分发:端点鉴权=登录 cookie
# 或回环或日志 MCP 令牌(已启用时),公网裸奔不允许。
async def _dispatch_builtin_mcp(request: Request, rpc_handler):
    try:
        payload = await request.json()
    except Exception:
        return JSONResponse(
            {"jsonrpc": "2.0", "id": None,
             "error": {"code": -32700,
                       "message": "请求体不是合法 JSON"}},
            status_code=400)
    client_host = request.client.host if request.client else ""
    is_loopback = client_host in ("127.0.0.1", "::1", "localhost")
    username = _users.validate_token(
        request.cookies.get("openorders" "_session") or "") or ""
    auth = request.headers.get("Authorization", "")
    bearer = auth[7:] if auth.lower().startswith("bearer ") else ""
    authorized = bool(username) or is_loopback
    if not authorized and bearer:
        try:
            authorized = _log_mcp.authorize(False, bearer)
        except Exception:
            authorized = False
    if not authorized:
        return JSONResponse(
            {"jsonrpc": "2.0", "id": payload.get("id"),
             "error": {"code": -32001,
                       "message": "未授权:请带登录 cookie 或 Bearer 令牌"}},
            status_code=401)
    if _license_gate_blocks("/api/"):
        return JSONResponse(
            {"jsonrpc": "2.0", "id": payload.get("id"),
             "error": {"code": -32003, "message": "授权无效或已过期"}},
            status_code=403)
    import asyncio as _aio
    status, body = await _aio.to_thread(rpc_handler, payload)
    if body is None:
        return JSONResponse(None, status_code=status)
    return JSONResponse(body, status_code=status)


# TradeX 内置 MCP 端点与 Agent 命令通道;命令通道
# 走 /api/ 登录态,供注入 TradeX 页面的脚本轮询应用。
@app.post("/mcp/tradex")
async def mcp_tradex_endpoint(request: Request):
    return await _dispatch_builtin_mcp(request, _tradex_mcp.handle_rpc)


@app.get("/api/tradex/agent-state")
async def tradex_agent_state(request: Request):
    _tradex_check(request)
    return _tradex_mcp.chart_state()


@app.get("/api/tradex/agent-commands")
async def tradex_agent_commands(request: Request, since: int = 0):
    _tradex_check(request)
    return _tradex_mcp.commands_since(since)


@app.post("/api/tradex/agent-commands/ack")
async def tradex_agent_commands_ack(request: Request, payload: dict):
    _tradex_check(request)
    return _tradex_mcp.ack_commands(int(payload.get("seq") or 0))


@app.post("/api/tradex/agent-drawings/remove")
async def tradex_agent_drawings_remove(request: Request, payload: dict):
    # 用户手动删除 AI 画线后由注入脚本上报:服务端状态同步移除,
    # 对账不再补画,手动删除被尊重。
    _tradex_check(request)
    return _tradex_mcp.remove_drawings(payload.get("ids") or [])


@app.get("/api/tradex/manual-drawings")
async def tradex_manual_drawings(request: Request):
    # 用户手动画线(drawBook 文档,按品种)持久化:刷新/重开恢复。
    _tradex_check(request)
    return _tradex_mcp.manual_drawings()


@app.post("/api/tradex/manual-drawings")
async def tradex_manual_drawings_save(request: Request, payload: dict):
    _tradex_check(request)
    return _tradex_mcp.save_manual_drawings(payload.get("book"))


# TradeX 静态资源进程内缓存:整页加载要拉若干 JS/CSS,此前每次都经
# httpx 回源 hub 并重做路径改写;改写后的字节缓存 1 小时,回源只剩首次。
# 条目上限防止异常路径把内存撑大;hub 发新版后最迟 1 小时自动换新。
_TRADEX_STATIC_EXTS = (".js", ".css", ".png", ".jpg", ".jpeg", ".gif",
                       ".svg", ".ico", ".webp", ".map", ".woff", ".woff2",
                       ".ttf")
_TRADEX_CACHE: dict = {}
_TRADEX_CACHE_TTL = 3600.0
_TRADEX_CACHE_MAX = 128


def _tradex_browser_cache(path: str) -> str:
    """浏览器侧缓存口径:2026-12-03 用户拍板 TradeX 前端一律不缓存。
    旧口径静态资源缓存 1 小时、hub.html 靠上游/浏览器启发式缓存,
    补丁上线后用户浏览器长时间拿着旧 hub.html(顶栏新控件看不到,
    无痕窗口却正常)。进程内缓存仍保留(见 _TRADEX_CACHE),浏览器
    每次请求都回本进程拿当前内容。"""
    return "no-cache, no-store, must-revalidate"

# TradeX K 线(/api/bars)进程内缓存:切周期时图表只发这一个请求,而
# hub 每次都现调终端 copy_rates 拉 1000 根,终端侧要数秒。改为后台
# 预热线程每 10 秒把 XAUUSD 五个周期的最新数据刷进这里(见预热段),
# 用户请求命中 45 秒内的缓存直接返回,等待留给后台、不留给用户;
# 带 to 的回滚历史基本不变,缓存 10 分钟;hub 故障时用 10 分钟内的
# 旧数据兜底而不是报错。
_BARS_CACHE: dict = {}
_BARS_LIMIT = 300
_BARS_TTL = 45.0
_BARS_TTL_SCROLL = 600.0
_BARS_STALE_MAX = 600.0


def _bars_cache_key(query: str) -> str:
    pairs = sorted(_parse_qsl(query, keep_blank_values=True))
    return "api/bars?" + "&".join(f"{k}={v}" for k, v in pairs)


def _bars_has_to(query: str) -> bool:
    return any(k == "to" for k, _ in _parse_qsl(query))


async def _serve_bars(raw_query: str):
    """K 线取数(HTTP /tradex/api/bars 与 WebSocket /ws/bars 共用):
    limit 封顶 _BARS_LIMIT、进程内缓存(45 秒,带 to 的 10 分钟)、
    异常或非 200 时用 10 分钟内的旧数据兜底。返回
    (status, content, content_type);无兜底可用时抛 HTTPException。"""
    pairs = _parse_qsl(raw_query, keep_blank_values=True)
    seen_limit = False
    clamped = []
    for k, v in pairs:
        if k == "limit":
            seen_limit = True
            try:
                v = str(min(int(v), _BARS_LIMIT))
            except ValueError:
                v = str(_BARS_LIMIT)
        clamped.append((k, v))
    if not seen_limit:
        clamped.append(("limit", str(_BARS_LIMIT)))
    query = _urlencode(clamped)
    key = _bars_cache_key(query)
    hit = _BARS_CACHE.get(key)
    stale = None
    if hit:
        age = time.time() - hit[0]
        ttl = _BARS_TTL_SCROLL if _bars_has_to(query) else _BARS_TTL
        if age < ttl:
            return 200, hit[1], hit[2]
        if age < _BARS_STALE_MAX:
            stale = hit
    if _tradex.is_ready:
        q = dict(clamped)
        try:
            status, content, content_type = await asyncio.to_thread(
                _tradex.get_bars,
                q.get("source"),
                q.get("symbol", "BTCUSD"),
                q.get("tf", "M1"),
                q.get("limit", _BARS_LIMIT),
                q.get("to"),
            )
        except Exception as exc:
            if stale is not None:
                return 200, stale[1], stale[2]
            raise HTTPException(502, f"TradeX 拉取 K 线失败:{exc}")
    elif _TRADEX_HTTP_ENV:
        try:
            async with httpx.AsyncClient(timeout=30,
                                         trust_env=False) as client:
                resp = await client.get(
                    f"{_TRADEX_HTTP_ENV}/api/bars?{query}",
                    headers={"Origin": _TRADEX_ORIGIN})
            status = resp.status_code
            content = resp.content
            content_type = resp.headers.get("content-type", "")
        except Exception:
            if stale is not None:
                return 200, stale[1], stale[2]
            raise HTTPException(
                502, f"TradeX 外部服务无响应({_TRADEX_HTTP_ENV})")
    else:
        if stale is not None:
            return 200, stale[1], stale[2]
        raise HTTPException(
            503, _tradex.error or "内嵌 TradeX 引擎未就绪")
    if status == 200 and "json" in content_type:
        if len(_BARS_CACHE) >= 256:
            _BARS_CACHE.clear()
        _BARS_CACHE[key] = (time.time(), content, content_type)
    if stale is not None and status != 200:
        return 200, stale[1], stale[2]
    return status, content, content_type


async def _tradex_embedded_dispatch(
    request: Request, path: str, username: str = ""
):
    """进程内直接分发 TradeX 的 /tradex/api/* 与静态资源请求。"""
    clean = path.lstrip("/")
    trimmed = clean.rstrip("/")
    method = request.method.upper()
    query = request.url.query or ""

    if trimmed.startswith("api/") or trimmed == "api":
        q = dict(_parse_qsl(query, keep_blank_values=True))
        if method == "GET":
            if trimmed == "api/bars":
                status, content, ctype = await _serve_bars(query)
                headers = dict(_NO_CACHE_HEADERS) if status == 200 else {}
                return Response(content=content, status_code=status,
                                headers=headers, media_type=ctype)
            if trimmed == "api/symbols":
                data = await asyncio.to_thread(
                    _tradex.get_symbols, _request_public_port(request))
                return JSONResponse(data, headers=dict(_NO_CACHE_HEADERS))
            if trimmed == "api/status":
                data = await asyncio.to_thread(_tradex.get_status)
                return JSONResponse(data, headers=dict(_NO_CACHE_HEADERS))
            if trimmed == "api/sources":
                return JSONResponse(_tradex.get_sources(),
                                    headers=dict(_NO_CACHE_HEADERS))
            if trimmed == "api/instruments/search":
                code, data = await asyncio.to_thread(
                    _tradex.search_instruments,
                    q.get("q", ""), q.get("cat", ""), q.get("broker", ""),
                    q.get("offset", "0"), q.get("limit", "50"),
                )
                headers = dict(_NO_CACHE_HEADERS) if code == 200 else {}
                return JSONResponse(data, status_code=code, headers=headers)
            if trimmed == "api/instruments":
                data = await asyncio.to_thread(_tradex.get_instruments)
                return JSONResponse(data, headers=dict(_NO_CACHE_HEADERS))
            if trimmed == "api/health":
                return JSONResponse(_tradex.get_health(),
                                    headers=dict(_NO_CACHE_HEADERS))
            if trimmed == "api/logs":
                data = _tradex.get_logs(q.get("since", "0"),
                                        brief="brief" in q)
                return JSONResponse(data, headers=dict(_NO_CACHE_HEADERS))
            if trimmed == "api/layouts":
                code, data = _tradex.get_layouts(
                    q.get("kind", "layouts"), q.get("id"))
                headers = dict(_NO_CACHE_HEADERS) if code == 200 else {}
                return JSONResponse(data, status_code=code, headers=headers)
            if trimmed == "api/restart":
                return JSONResponse(_tradex.get_restart(),
                                    headers=dict(_NO_CACHE_HEADERS))
            if trimmed == "api/orderflow/delta":
                code, data = await asyncio.to_thread(
                    _tradex.get_orderflow_delta, q)
                headers = dict(_NO_CACHE_HEADERS) if code == 200 else {}
                return JSONResponse(data, status_code=code, headers=headers)
            if trimmed == "api/orderflow/footprint":
                code, data = await asyncio.to_thread(
                    _tradex.get_orderflow_footprint, q)
                headers = dict(_NO_CACHE_HEADERS) if code == 200 else {}
                return JSONResponse(data, status_code=code, headers=headers)
            if trimmed == "api/orderflow/profile":
                code, data = await asyncio.to_thread(
                    _tradex.get_orderflow_profile, q)
                headers = dict(_NO_CACHE_HEADERS) if code == 200 else {}
                return JSONResponse(data, status_code=code, headers=headers)
            return JSONResponse({"error": "not found"}, status_code=404)

        if method == "POST":
            body = await request.body()
            if trimmed.startswith("api/layouts/"):
                sub = trimmed[len("api/layouts/"):]
                code, data = _tradex.post_layouts(sub, body)
                if code == 200 and sub.rstrip("/") == "save" and data.get("id"):
                    try:
                        req_kind = str(
                            (json.loads(body or b"{}") or {}).get("kind")
                            or "layouts"
                        )
                    except ValueError:
                        req_kind = "layouts"
                    if req_kind == "layouts":
                        sidecar.set_active_tradex_layout_id(
                            username, str(data["id"])
                        )
                return JSONResponse(data, status_code=code,
                                    headers={"Cache-Control": "no-store"})
            if trimmed == "api/restart":
                return JSONResponse(_tradex.post_restart(),
                                    headers={"Cache-Control": "no-store"})
            return JSONResponse({"error": "not found"}, status_code=404)

        return JSONResponse({"error": "not found"}, status_code=404)

    # 静态文件（html / js / css / vendor 等）
    if method not in ("GET", "HEAD"):
        return JSONResponse({"error": "method not allowed"}, status_code=405)

    cache_key = None
    if method == "GET" and clean.lower().endswith(_TRADEX_STATIC_EXTS):
        cache_key = clean + "?" + query
        hit = _TRADEX_CACHE.get(cache_key)
        if hit and time.time() - hit[0] < _TRADEX_CACHE_TTL:
            return Response(content=hit[1], status_code=200,
                            headers=dict(_NO_CACHE_HEADERS),
                            media_type=hit[2])

    resolved = _tradex.static_file(clean)
    if resolved is None:
        return JSONResponse({"error": "not found"}, status_code=404)
    file_path, content_type = resolved
    if method == "HEAD":
        return Response(content=b"", status_code=200,
                        headers=dict(_NO_CACHE_HEADERS),
                        media_type=content_type)
    content = file_path.read_bytes()
    if any(t in content_type for t in _REWRITE_TYPES):
        content = _tradex_rewrite(content, clean or file_path.name)
    if cache_key is not None:
        if len(_TRADEX_CACHE) >= _TRADEX_CACHE_MAX:
            _TRADEX_CACHE.clear()
        _TRADEX_CACHE[cache_key] = (time.time(), content, content_type)
    return Response(content=content, status_code=200,
                    headers=dict(_NO_CACHE_HEADERS),
                    media_type=content_type)


@app.api_route("/tradex", methods=["GET", "HEAD", "POST", "PUT", "DELETE",
                                   "PATCH"])
@app.api_route("/tradex/{path:path}", methods=["GET", "HEAD", "POST", "PUT",
                                               "DELETE", "PATCH"])
async def tradex_proxy(request: Request, path: str = ""):
    username = _tradex_check(request)
    if request.url.path == "/tradex" and request.method in ("GET", "HEAD"):
        return RedirectResponse("/tradex/", status_code=307)
    if _tradex.is_ready:
        return await _tradex_embedded_dispatch(request, path, username)
    if not _TRADEX_HTTP_ENV:
        raise HTTPException(
            503, _tradex.error or "内嵌 TradeX 引擎未就绪")

    # 仅在显式设置 OPENORDERS_TRADEX_HTTP 且本地无内嵌资源时走外部代理回退。
    effective_query = request.url.query or ""
    if request.method == "GET" and path.rstrip("/") == "api/bars":
        status, content, ctype = await _serve_bars(effective_query)
        headers = dict(_NO_CACHE_HEADERS) if status == 200 else {}
        return Response(content=content, status_code=status,
                        headers=headers, media_type=ctype)
    cache_key = None
    if request.method == "GET" and \
            path.lower().endswith(_TRADEX_STATIC_EXTS):
        cache_key = path + "?" + effective_query
        hit = _TRADEX_CACHE.get(cache_key)
        if hit and time.time() - hit[0] < _TRADEX_CACHE_TTL:
            return Response(content=hit[1], status_code=200,
                            headers=dict(_NO_CACHE_HEADERS),
                            media_type=hit[2])
    upstream = f"{_TRADEX_HTTP_ENV}/{path}"
    if effective_query:
        upstream += f"?{effective_query}"
    headers = {k: v for k, v in request.headers.items()
               if k.lower() not in ("host", "cookie", "origin",
                                    "referer", "connection",
                                    "content-length")}
    headers["Origin"] = _TRADEX_ORIGIN
    headers["Referer"] = _TRADEX_ORIGIN + "/"
    body = await request.body()
    try:
        async with httpx.AsyncClient(timeout=30,
                                     trust_env=False) as client:
            resp = await client.request(
                request.method, upstream, headers=headers,
                content=body or None)
    except httpx.ConnectError:
        raise HTTPException(
            502, f"TradeX 外部服务未启动({_TRADEX_HTTP_ENV} 无响应)")
    except Exception as e:
        raise HTTPException(502, f"TradeX 代理失败:{e}")
    content = resp.content
    content_type = resp.headers.get("content-type", "")
    if path.rstrip("/") == "api/symbols" and "json" in content_type:
        try:
            data = json.loads(content)
            if isinstance(data, dict) and data.get("ws_port"):
                data["ws_port"] = _request_public_port(request)
                content = json.dumps(data).encode("utf-8")
        except ValueError:
            pass
    elif any(t in content_type for t in _REWRITE_TYPES):
        content = _tradex_rewrite(content, path)
    out_headers = {k: v for k, v in resp.headers.items()
                   if k.lower() not in ("content-length",
                                        "content-encoding",
                                        "transfer-encoding",
                                        "connection")}
    if request.method == "GET" and resp.status_code == 200:
        out_headers.update(_NO_CACHE_HEADERS)
    if cache_key is not None and resp.status_code == 200:
        if len(_TRADEX_CACHE) >= _TRADEX_CACHE_MAX:
            _TRADEX_CACHE.clear()
        _TRADEX_CACHE[cache_key] = (
            time.time(), content, resp.headers.get("content-type"))
    return Response(content=content, status_code=resp.status_code,
                    headers=out_headers,
                    media_type=resp.headers.get("content-type"))


def _request_public_port(request: Request) -> int:
    if request.url.port:
        return request.url.port
    host = request.headers.get("host", "")
    if ":" in host:
        try:
            return int(host.rsplit(":", 1)[1])
        except ValueError:
            pass
    return 443 if request.url.scheme == "https" else 80


# ---------------- TradeX 历史预热 ----------------
# 终端没缓存过的品种/周期要先向经纪商同步历史,是冷开图时最主要的等待。
# 合并为单进程后直接在进程内调 MT5 预热并刷新 _BARS_CACHE,不再走本机
# 8765/8770 回环网络。
_TRADEX_WARM_PAIRS = (("XAUUSD", "M15"), ("XAUUSD", "M30"),
                      ("XAUUSD", "H1"), ("XAUUSD", "H4"),
                      ("XAUUSD", "D1"))


async def _tradex_warm_once() -> bool:
    if _tradex.is_ready:
        ok = True
        for symbol, tf in _TRADEX_WARM_PAIRS:
            if not _tradex.warm_mt5_pair(symbol, tf, 1000):
                ok = False
        return ok
    if not _TRADEX_WS_ENV:
        return False
    ok = True
    for symbol, tf in _TRADEX_WARM_PAIRS:
        try:
            async with _ws_client.connect(
                    _TRADEX_WS_ENV, origin=_TRADEX_ORIGIN,
                    max_size=16 * 1024 * 1024) as ws:
                await ws.send(json.dumps(
                    {"source": "mt5", "symbol": symbol, "tf": tf}))
                msg = await asyncio.wait_for(ws.recv(), timeout=45)
                if json.loads(msg).get("type") != "history":
                    ok = False
        except Exception:
            ok = False
    return ok


def _tradex_bars_refresh_once() -> None:
    # 把五个主力周期的最新 300 根 K 线刷进 _BARS_CACHE,
    # 与图表经 /tradex/api/bars、/ws/bars 封顶后的请求口径完全一致。
    for symbol, tf in _TRADEX_WARM_PAIRS:
        query = f"symbol={symbol}&tf={tf}&limit={_BARS_LIMIT}&source=mt5"
        try:
            if _tradex.is_ready:
                code, content, ctype = _tradex.get_bars(
                    "mt5", symbol, tf, _BARS_LIMIT)
                if code == 200 and "json" in ctype:
                    if len(_BARS_CACHE) >= 256:
                        _BARS_CACHE.clear()
                    _BARS_CACHE[_bars_cache_key(query)] = (
                        time.time(), content, ctype)
            elif _TRADEX_HTTP_ENV:
                with httpx.Client(timeout=30, trust_env=False) as client:
                    resp = client.get(f"{_TRADEX_HTTP_ENV}/api/bars?{query}",
                                      headers={"Origin": _TRADEX_ORIGIN})
                if resp.status_code == 200 and \
                        "json" in resp.headers.get("content-type", ""):
                    if len(_BARS_CACHE) >= 256:
                        _BARS_CACHE.clear()
                    _BARS_CACHE[_bars_cache_key(query)] = (
                        time.time(), resp.content,
                        resp.headers.get("content-type"))
        except Exception:
            pass


def _tradex_warmup_loop() -> None:
    if not _tradex.is_ready and not _TRADEX_HTTP_ENV:
        return
    # 先把终端历史预热出来(逼终端向经纪商同步并缓存),失败每分钟重试;
    # 成功后转入每 10 秒一轮的 bars 缓存刷新:切周期请求直接命中
    # 45 秒内的新鲜缓存,终端现拉的等待留在后台。
    while True:
        try:
            if asyncio.run(_tradex_warm_once()):
                db.log("TradeX 预热完成:XAUUSD M15/M30/H1/H4/D1 历史已就绪")
                break
            time.sleep(60)
        except Exception:
            time.sleep(60)
    while True:
        try:
            _tradex_bars_refresh_once()
        except Exception:
            pass
        time.sleep(10)


@app.websocket("/ws/bars")
async def bars_ws(websocket: WebSocket):
    """图表 K 线 WebSocket 通道:页面经 lab.js 补丁把 history
    请求发到这里——{"id", "symbol", "tf", "limit", "to",
    "source"};服务端按 /tradex/api/bars 同口径取数(见
    _serve_bars),回 {"id", "bars": [...]} 或 {"id", "error"}。
    鉴权同 /ws/positions:会话 cookie 无效或授权闸门拦截时
    直接关闭。同一连接内串行处理,页面侧可多连接并行。"""
    token = websocket.cookies.get("openorders_session") or ""
    if not _users.validate_token(token) or _license_gate_blocks("/api/"):
        await websocket.close(code=4403)
        return
    await websocket.accept()
    try:
        while True:
            raw = await websocket.receive_text()
            try:
                req = json.loads(raw)
            except ValueError:
                continue
            if not isinstance(req, dict):
                continue
            rid = req.get("id")
            pairs = []
            for k in ("symbol", "tf", "limit", "source", "to"):
                v = req.get(k)
                if v is not None and str(v) != "":
                    pairs.append((k, str(v)))
            try:
                status, content, _ct = await _serve_bars(
                    _urlencode(pairs))
                data = json.loads(content)
                if status == 200 and isinstance(data, list):
                    out = {"id": rid, "bars": data}
                elif isinstance(data, dict) and data.get("error"):
                    out = {"id": rid, "error": str(data["error"])}
                else:
                    out = {"id": rid,
                           "error": f"K 线上游返回 {status}"}
            except HTTPException as e:
                out = {"id": rid, "error": str(e.detail)}
            except Exception as e:
                out = {"id": rid,
                       "error": str(e) or e.__class__.__name__}
            await websocket.send_text(
                json.dumps(out, ensure_ascii=False))
    except Exception:
        return


@app.websocket("/")
async def tradex_ws_relay(websocket: WebSocket):
    token = websocket.cookies.get("openorders_session") or ""
    if not _users.validate_token(token) or _license_gate_blocks("/api/"):
        await websocket.close(code=4403)
        return
    await websocket.accept()
    if _tradex.is_ready:
        try:
            await _tradex.handle_websocket(websocket)
        except Exception:
            try:
                await websocket.close()
            except Exception:
                pass
        return
    if not _TRADEX_WS_ENV:
        await websocket.close(code=1011)
        return
    try:
        async with _ws_client.connect(
                _TRADEX_WS_ENV, origin=_TRADEX_ORIGIN,
                max_size=16 * 1024 * 1024) as upstream:
            async def to_upstream():
                while True:
                    message = await websocket.receive()
                    if message.get("type") == "websocket.disconnect":
                        return
                    if message.get("text") is not None:
                        await upstream.send(message["text"])
                    elif message.get("bytes") is not None:
                        await upstream.send(message["bytes"])

            async def to_client():
                async for message in upstream:
                    if isinstance(message, bytes):
                        await websocket.send_bytes(message)
                    else:
                        await websocket.send_text(message)

            tasks = [asyncio.ensure_future(to_upstream()),
                     asyncio.ensure_future(to_client())]
            _, pending = await asyncio.wait(
                tasks, return_when=asyncio.FIRST_COMPLETED)
            for task in pending:
                task.cancel()
    except Exception:
        try:
            await websocket.close()
        except Exception:
            pass


@app.websocket("/ws/positions")
async def positions_ws(websocket: WebSocket):
    """持仓实时推送:每 2 秒把账户+持仓+全部挂单快照推给页面(老订单
    管理页 2 秒自动刷新的等价物,改为 WebSocket 服务端推送;快照
    未变化时不重复发送,终端异常时推 error 并持续重试)。鉴权同
    TradeX 中继:会话 cookie 无效或授权闸门拦截时直接关闭。"""
    token = websocket.cookies.get("openorders_session") or ""
    if not _users.validate_token(token) or _license_gate_blocks("/api/"):
        await websocket.close(code=4403)
        return
    await websocket.accept()
    import asyncio

    symbol = (websocket.query_params.get("symbol") or "XAUUSD").upper()
    last_sent = ""
    last_error = ""
    try:
        while True:
            try:
                gw = gateway(symbol)
                snapshot = {
                    "account": gw.account(),
                    "positions": gw.positions(),
                    "pending_orders": gw.pending_orders(),
                }
                text = json.dumps(snapshot, ensure_ascii=False,
                                  default=str)
                if text != last_sent:
                    await websocket.send_text(text)
                    last_sent = text
                last_error = ""
            except Exception as e:
                message = str(e) or e.__class__.__name__
                if message != last_error:
                    await websocket.send_text(json.dumps(
                        {"error": message}, ensure_ascii=False))
                    last_error = message
            await asyncio.sleep(2)
    except Exception:
        return


@app.websocket("/ws/configs")
async def configs_ws(websocket: WebSocket):
    """SuperEa 策略配置状态实时推送:建连先推一份当前列表快照，随后监听
    本地配置变更与 SuperEa 经 WebSocket 发回的一次性策略触发停用事件，
    有变化立即把最新列表与事件推给浏览器，前端无需手动刷新。"""
    token = websocket.cookies.get("openorders_session") or ""
    if not _users.validate_token(token) or _license_gate_blocks("/api/"):
        await websocket.close(code=4403)
        return
    await websocket.accept()
    import asyncio
    from fastapi import WebSocketDisconnect

    def _load_list() -> list[dict]:
        conn = db.connect()
        try:
            return configs_repo.list_symbols(conn)
        finally:
            conn.close()

    last_ver, _ = _configs_state_snapshot()
    try:
        await websocket.send_text(json.dumps({
            "type": "snapshot",
            "version": last_ver,
            "configs": _load_list(),
        }, ensure_ascii=False, default=str))
        while True:
            try:
                await asyncio.wait_for(websocket.receive_text(), timeout=0.5)
            except asyncio.TimeoutError:
                pass
            cur_ver, cur_event = _configs_state_snapshot()
            if cur_ver != last_ver:
                last_ver = cur_ver
                await websocket.send_text(json.dumps({
                    "type": "configs_updated",
                    "version": cur_ver,
                    "event": cur_event,
                    "configs": _load_list(),
                }, ensure_ascii=False, default=str))
    except (WebSocketDisconnect, Exception):
        return



# ---------------- 自动交易（大模型，迁移自 .NET AutoTrade） ----------------
# 与前面 /api/autotrade 的本地策略 runner 是两个功能:runner 按
# SuperEa 配置跑本地引擎;这里是老系统的大模型自动交易配置体系——
# 配置直连旧库 AutoTradeConfigs/AutoTradeRunLogs,按周期把行情交给
# 绑定 Skill 的大模型决策。交易开关已去掉(一直开启),决策可经
# EA 通道实盘执行且过对账闸门,口径见
# application/autotrade_llm.py。调度由 _scheduler_loop 周期 tick。

from ..application.autotrade_llm import AutoTradeLlmService


def _ea_send_or_error(request: str) -> str:
    try:
        return ea_send(request)
    except HTTPException as e:
        raise ServiceError(str(e.detail), e.status_code)


def _autotrade_record_writer(conn, *, operation, symbol, lot, sl, tp,
                             reason, ea_request, ea_response):
    """自动交易下单留档:复用手动下单同一写档函数(策略快照为空,
    老 AutoTrade 保存记录时 StrategyIdsJson 恒为 []）。"""
    return _insert_order_record(
        conn, operation=operation, symbol=symbol, lot=lot, sl=sl,
        tp=tp, pending_price=0, profit_point=0, reason=reason, news="",
        ea_request=ea_request, ea_response=ea_response,
        screenshot_paths=_extract_screenshot_paths(ea_response),
        strategy_names=[])


def _autotrade_license_ok() -> bool:
    return not license_svc.gate_enabled() \
        or _license_gate_state() == "Valid"


def _autotrade_approval_creator(**kwargs):
    # _trade_approvals 在本模块后部组装,运行时晚绑定。
    return _trade_approvals.create_from_autotrade(**kwargs)


_autotrade_llm = AutoTradeLlmService(
    db.connect, _gateway_or_error, _ea_send_or_error,
    lambda: True,  # 交易开关已去掉:一直开启(2026-12-01)
    _autotrade_license_ok, _notify_channels, _autotrade_record_writer,
    _validate_market_direction, db.log,
    approval_creator=_autotrade_approval_creator)

from ..application.autotrade_mcp import (
    TOOLS as _AUTOTRADE_MCP_TOOLS,
    AutoTradeMcpService,
)

_autotrade_mcp = AutoTradeMcpService(
    _autotrade_llm, default_provider_lookup=_default_provider_id)
_assistant.autotrade_mcp = _autotrade_mcp


@app.post("/mcp/autotrade")
async def mcp_autotrade_endpoint(request: Request):
    return await _dispatch_builtin_mcp(request, _autotrade_mcp.handle_rpc)


@app.get("/api/auto-trade/mcp/info")
async def autotrade_mcp_info(request: Request):
    username = getattr(request.state, "username", "")
    pub = _log_mcp.get_settings_public()
    base = str(request.base_url).rstrip("/")
    client_json = ""
    if _users.is_admin(username):
        row = _log_mcp.get_settings()
        if row and row.get("access_token"):
            client_json = json.dumps(
                {
                    "mcpServers": {
                        "openorders-autotrade": {
                            "url": base + "/mcp/autotrade",
                            "headers": {
                                "Authorization": f"Bearer {row['access_token']}",
                            },
                        },
                    },
                },
                ensure_ascii=False,
                indent=2,
            )
    return {
        "builtin_assistant": True,
        "endpoint": "/mcp/autotrade",
        "remote_enabled": bool(pub.get("enabled")),
        "has_token": bool(pub.get("has_token")),
        "token_masked": pub.get("token_masked") or "",
        "client_json": client_json,
        "tools": [
            {"name": t["name"], "description": t["description"]}
            for t in _AUTOTRADE_MCP_TOOLS
        ],
    }


@app.post("/api/auto-trade/mcp/test")
async def autotrade_mcp_test():
    _st1, init_body = _autotrade_mcp.handle_rpc({
        "jsonrpc": "2.0", "id": 1, "method": "initialize",
        "params": {"protocolVersion": "2025-03-26", "capabilities": {},
                   "clientInfo": {"name": "openorders-ui-test", "version": "1.0"}},
    })
    _st2, list_body = _autotrade_mcp.handle_rpc({
        "jsonrpc": "2.0", "id": 2, "method": "tools/list",
    })
    tools = [
        t.get("name")
        for t in ((list_body or {}).get("result") or {}).get("tools", [])
    ]
    server = ((init_body or {}).get("result") or {}).get("serverInfo") or {}
    return {
        "ok": bool(tools),
        "server": server,
        "tool_count": len(tools),
        "tools": tools,
    }


def _operation_response(success: bool, message: str,
                        config_id=None, status: int = 200):
    """老 AutoTradeOperationDto 形状:{success, message, id}。"""
    return JSONResponse(
        {"success": success, "message": message, "id": config_id},
        status_code=status)


@app.get("/api/auto-trade")
async def autotrade_llm_list():
    return _autotrade_llm.list_configs()


@app.get("/api/auto-trade/options")
async def autotrade_llm_options():
    return _autotrade_llm.get_options()


@app.post("/api/auto-trade")
async def autotrade_llm_create(request: Request, payload: dict):
    username = getattr(request.state, "username", "")
    try:
        config = _autotrade_llm.create_config(username, payload)
    except ServiceError as e:
        return _operation_response(False, e.message, status=e.status)
    return _operation_response(
        True, f"自动交易配置「{config['name']}」已创建。", config["id"])


@app.put("/api/auto-trade/{config_id}")
async def autotrade_llm_update(config_id: int, payload: dict):
    try:
        config = _autotrade_llm.update_config(config_id, payload)
    except ServiceError as e:
        return _operation_response(False, e.message, status=e.status)
    return _operation_response(
        True, f"自动交易配置「{config['name']}」已保存。", config["id"])


@app.delete("/api/auto-trade/{config_id}")
async def autotrade_llm_delete(config_id: int):
    if not _autotrade_llm.delete_config(config_id):
        return _operation_response(
            False, "配置不存在或没有访问权限。", status=404)
    return _operation_response(True, "自动交易配置已删除。", config_id)


@app.post("/api/auto-trade/{config_id}/resume")
async def autotrade_llm_resume(config_id: int):
    if not _autotrade_llm.resume(config_id):
        return _operation_response(
            False, "配置不存在或没有访问权限。", status=404)
    return _operation_response(
        True, "已恢复，调度将按原周期继续运行。", config_id)


@app.post("/api/auto-trade/{config_id}/run-now")
async def autotrade_llm_run_now(config_id: int):
    if not _autotrade_llm.config_exists(config_id):
        return _operation_response(
            False, "配置不存在或没有访问权限。", status=404)
    ran = _autotrade_llm.run_now(config_id)
    if not ran:
        return _operation_response(
            True, "该配置正在运行中，本次手动触发已跳过。", config_id)
    latest = _autotrade_llm.latest_log(config_id)
    if latest is None:
        return _operation_response(True, "本轮已执行。", config_id)
    detail = latest["error"] or latest["risk_note"] or ""
    return _operation_response(
        latest["outcome"] != "failed",
        f"本轮结果：{latest['outcome']}。{detail}", config_id)


@app.get("/api/auto-trade/{config_id}/logs")
async def autotrade_llm_logs(config_id: int, page: int = 1,
                             page_size: int = 20):
    return _autotrade_llm.list_logs(config_id, page, page_size)


# ---------------- 条件触发推送与人工审批开仓 ----------------

from ..application.trade_approvals import TradeApprovalService


def _approval_weixin_sender(text: str) -> tuple[bool, str]:
    conn = db.connect()
    try:
        row = conn.execute(
            "SELECT UserName, AllowedUserId FROM WeixinAccounts"
            " WHERE Enabled=1 ORDER BY UserName LIMIT 1").fetchone()
    finally:
        conn.close()
    if row is None or not row["AllowedUserId"]:
        return False, "未绑定启用的微信机器人"
    return _weixin.send_direct(row["UserName"], row["AllowedUserId"], text)


def _approval_email_sender(subject: str, text: str) -> tuple[bool, str]:
    config = email_client.load_email_config(db.connect, sidecar.connect)
    if not config or not config.get("host"):
        return False, "未配置邮件(SMTP)"
    return email_client.send_email(config, subject, text)


_trade_approvals = TradeApprovalService(
    sidecar_connect=sidecar.connect,
    main_connect=db.connect,
    gateway_factory=_gateway_or_error,
    ea_send=_ea_send_or_error,
    record_writer=_autotrade_record_writer,
    direction_validator=_validate_market_direction,
    weixin_sender=_approval_weixin_sender,
    email_sender=_approval_email_sender,
    gate_checker=_gate_block_reason,
    log=db.log,
)


def _trade_approval_loop() -> None:
    while True:
        try:
            _trade_approvals.scan_once()
        except Exception as e:
            db.log(f"开仓条件监控异常:{e}", "error")
        time.sleep(20)


def _approval_http(fn, *args, **kwargs):
    try:
        return fn(*args, **kwargs)
    except ServiceError as e:
        raise HTTPException(e.status, e.message)


def _approval_channel_status() -> dict:
    wx_ready = False
    wx_detail = "未绑定或未启用微信机器人"
    try:
        conn = db.connect()
        try:
            row = conn.execute(
                "SELECT BotId, AllowedUserId, Status FROM WeixinAccounts"
                " WHERE Enabled=1 ORDER BY UserName LIMIT 1"
            ).fetchone()
        finally:
            conn.close()
        if row is not None and row["AllowedUserId"]:
            wx_ready = row["Status"] == "connected"
            wx_detail = (
                f"机器人 {row['BotId']}（{row['Status']}），接收人 {row['AllowedUserId']}"
            )
    except Exception as e:
        wx_detail = f"检查异常：{e}"

    email_ready = False
    email_detail = "未配置邮件（SMTP）"
    try:
        cfg = email_client.load_email_config(db.connect, sidecar.connect)
        if cfg and cfg.get("host") and cfg.get("from_addr") and cfg.get("to_addr"):
            email_ready = True
            email_detail = f"{cfg['host']}:{cfg.get('port', 465)} -> {cfg['to_addr']}"
    except Exception as e:
        email_detail = f"检查异常：{e}"

    return {
        "weixin": {"ready": wx_ready, "detail": wx_detail},
        "email": {"ready": email_ready, "detail": email_detail},
    }


@app.get("/api/trade-approvals/settings")
async def trade_approval_settings():
    data = _trade_approvals.get_settings()
    data["channels"] = _approval_channel_status()
    return data


@app.put("/api/trade-approvals/settings")
async def trade_approval_save_settings(payload: dict):
    data = _approval_http(
        _trade_approvals.save_settings,
        str(payload.get("public_base_url", "")),
        default_notify_weixin=payload.get("default_notify_weixin"),
        default_notify_email=payload.get("default_notify_email"),
        default_expire_minutes=payload.get("default_expire_minutes"),
    )
    data["channels"] = _approval_channel_status()
    return data


@app.get("/api/trade-approvals/rules")
async def trade_approval_list_rules():
    return _trade_approvals.list_rules()


@app.post("/api/trade-approvals/rules")
async def trade_approval_create_rule(payload: dict):
    return _approval_http(_trade_approvals.create_rule, payload)


@app.put("/api/trade-approvals/rules/{rule_id}")
async def trade_approval_update_rule(rule_id: int, payload: dict):
    return _approval_http(_trade_approvals.update_rule, rule_id, payload)


@app.delete("/api/trade-approvals/rules/{rule_id}")
async def trade_approval_delete_rule(rule_id: int):
    _approval_http(_trade_approvals.delete_rule, rule_id)
    return {"ok": True}


@app.post("/api/trade-approvals/rules/{rule_id}/scan")
async def trade_approval_scan_rule(rule_id: int, request: Request):
    return _approval_http(
        _trade_approvals.scan_rule,
        rule_id,
        manual=True,
        fallback_base_url=str(request.base_url).rstrip("/"),
    )


@app.post("/api/trade-approvals/simulate")
async def trade_approval_simulate(request: Request, payload: dict):
    return _approval_http(
        _trade_approvals.simulate_trigger,
        rule_id=payload.get("rule_id"),
        symbol=str(payload.get("symbol", "XAUUSD")),
        timeframe=str(payload.get("timeframe", "H1")),
        pattern=str(payload.get("pattern", "pinbar")),
        direction=str(payload.get("direction", "buy")),
        lot=float(payload.get("lot", 0.01) or 0.01),
        expire_minutes=int(payload.get("expire_minutes", 60) or 60),
        notify_weixin=bool(payload.get("notify_weixin", True)),
        notify_email=bool(payload.get("notify_email", True)),
        fallback_base_url=str(request.base_url).rstrip("/"),
    )


@app.get("/api/trade-approvals")
async def trade_approval_list(status: str = "", limit: int = 100):
    return _trade_approvals.list_approvals(status=status, limit=limit)


@app.get("/api/trade-approvals/{approval_id}")
async def trade_approval_detail(approval_id: int, uid: str = ""):
    return _approval_http(_trade_approvals.get_approval, approval_id, uid)


@app.post("/api/trade-approvals/{approval_id}/approve")
async def trade_approval_approve(
    approval_id: int, request: Request, payload: dict
):
    operator = getattr(request.state, "username", "") or ""
    return _approval_http(
        _trade_approvals.approve, approval_id, operator, payload
    )


@app.post("/api/trade-approvals/{approval_id}/reject")
async def trade_approval_reject(
    approval_id: int, request: Request, payload: dict
):
    operator = getattr(request.state, "username", "") or ""
    note = str((payload or {}).get("note", ""))
    return _approval_http(
        _trade_approvals.reject, approval_id, operator, note
    )


# ---------------- Chanlun-Engine 缠论引擎 ----------------
# 内嵌 Apache-2.0 Chanlun-Engine 21 模块原生 Python 核心 + 研判台静态资源：
#   - /api/chanlun/status                查看引擎与校验状态
#   - /api/chanlun/engine                原生 CPython 执行全量协议（替代浏览器 Pyodide）
#   - /api/chanlun/engine/trace-pattern  流式 NDJSON 首次记录核验
#   - /api/chanlun/mt5/dataset           拉取 MT5 已收盘 K 线（单周期/四周期）供研判台导入
#   - /api/chanlun/mt5/analyze           直接对 MT5 实盘已收盘 K 线做缠论结构研判摘要
#   - /chanlun/{path}                    鉴权托管研判台前端并注入同源原生桥接脚本

_CHANLUN_MAX_BODY_BYTES = 20 * 1024 * 1024
_CHANLUN_MULTI_ORDER = ("30m", "60m", "1d", "1w")


def _chanlun_fetch_mt5_bars(
    symbol: str, tf_spec: dict, count: int
) -> tuple[str, list[dict]]:
    gw = gateway(symbol)
    bars = gw.closed_bars(tf_spec["mt5_tf_code"], count)
    resolved_sym = (getattr(gw, "symbol", "") or symbol).strip()
    return resolved_sym, bars


@app.get("/api/chanlun/status")
async def chanlun_status():
    if not _chanlun.is_ready:
        _chanlun.load()
    return JSONResponse(_chanlun.status(), headers={"Cache-Control": "no-store"})


@app.post("/api/chanlun/engine")
async def chanlun_engine_exec(request: Request):
    if not _chanlun.is_ready and not _chanlun.load():
        return JSONResponse(
            {"ok": False, "error": _chanlun.error or "内嵌 Chanlun-Engine 未就绪"},
            status_code=503,
        )
    raw = await request.body()
    if len(raw) > _CHANLUN_MAX_BODY_BYTES:
        return JSONResponse(
            {"ok": False, "error": "请求体积超过 20 MB 上限"},
            status_code=413,
        )
    try:
        body_text = raw.decode("utf-8")
    except UnicodeDecodeError:
        return JSONResponse(
            {"ok": False, "error": "请求体必须为 UTF-8 编码 JSON"},
            status_code=400,
        )
    session_id = (
        request.headers.get("x-chanlun-session")
        or request.cookies.get("openorders_session")
        or "default"
    )
    try:
        result = await asyncio.to_thread(
            _chanlun.execute_request, body_text, session_id
        )
    except ValueError as exc:
        return JSONResponse({"ok": False, "error": str(exc)}, status_code=400)
    except RuntimeError as exc:
        return JSONResponse({"ok": False, "error": str(exc)}, status_code=503)
    return JSONResponse(result, headers={"Cache-Control": "no-store"})


@app.post("/api/chanlun/engine/trace-pattern")
async def chanlun_engine_trace_pattern(request: Request):
    if not _chanlun.is_ready and not _chanlun.load():
        return JSONResponse(
            {"ok": False, "error": _chanlun.error or "内嵌 Chanlun-Engine 未就绪"},
            status_code=503,
        )
    raw = await request.body()
    if len(raw) > _CHANLUN_MAX_BODY_BYTES:
        return JSONResponse(
            {"ok": False, "error": "请求体积超过 20 MB 上限"},
            status_code=413,
        )
    try:
        body_text = raw.decode("utf-8")
    except UnicodeDecodeError:
        return JSONResponse(
            {"ok": False, "error": "请求体必须为 UTF-8 编码 JSON"},
            status_code=400,
        )
    return StreamingResponse(
        _chanlun.stream_pattern_trace(body_text),
        media_type="application/x-ndjson",
        headers={
            "Cache-Control": "no-store",
            "X-Accel-Buffering": "no",
        },
    )


@app.get("/api/chanlun/mt5/dataset")
async def chanlun_mt5_dataset(
    symbol: str = "XAUUSD",
    timeframe: str = "60m",
    count: int = 500,
    multi: bool = False,
):
    clean_sym = (symbol or "XAUUSD").strip() or "XAUUSD"
    try:
        primary_spec = normalize_chanlun_timeframe(timeframe)
    except ValueError as exc:
        raise HTTPException(400, str(exc))
    clamped = max(50, min(5000, int(count)))

    def _load_bundle():
        resolved_sym, primary_bars = _chanlun_fetch_mt5_bars(
            clean_sym, primary_spec, clamped
        )
        dataset = build_mt5_dataset(
            resolved_sym, primary_spec["chanlun_tf"], primary_bars
        )
        sources: list[dict] = []
        warnings: list[str] = []
        if multi:
            for tf_key in _CHANLUN_MULTI_ORDER:
                if tf_key == primary_spec["chanlun_tf"]:
                    continue
                other_spec = CHANLUN_TF_SPECS[tf_key]
                try:
                    _, other_bars = _chanlun_fetch_mt5_bars(
                        resolved_sym, other_spec, clamped
                    )
                    sources.append(
                        build_mt5_dataset(
                            resolved_sym, other_spec["chanlun_tf"], other_bars
                        )
                    )
                except Exception as exc:
                    warnings.append(f"{other_spec['mt5_tf_name']}({tf_key}): {exc}")
        return resolved_sym, dataset, sources, warnings

    try:
        resolved_sym, dataset, sources, warnings = await asyncio.to_thread(_load_bundle)
    except HTTPException:
        raise
    except ValueError as exc:
        raise HTTPException(400, str(exc))
    except Exception as exc:
        raise HTTPException(503, f"读取 MT5 K 线失败: {exc}")

    return JSONResponse(
        {
            "ok": True,
            "symbol": resolved_sym,
            "timeframe": primary_spec["chanlun_tf"],
            "mt5_timeframe": primary_spec["mt5_tf_name"],
            "bars": len(dataset["bars"]),
            "dataset": dataset,
            "sources": sources,
            "warnings": warnings,
        },
        headers={"Cache-Control": "no-store"},
    )


@app.get("/api/chanlun/mt5/analyze")
async def chanlun_mt5_analyze(
    symbol: str = "XAUUSD",
    timeframe: str = "60m",
    count: int = 500,
    center_level: int = 0,
):
    if not _chanlun.is_ready and not _chanlun.load():
        raise HTTPException(
            503, _chanlun.error or "内嵌 Chanlun-Engine 未就绪"
        )
    clean_sym = (symbol or "XAUUSD").strip() or "XAUUSD"
    try:
        tf_spec = normalize_chanlun_timeframe(timeframe)
    except ValueError as exc:
        raise HTTPException(400, str(exc))
    clamped = max(50, min(5000, int(count)))
    level = max(0, min(8, int(center_level)))

    def _run_analyze():
        resolved_sym, bars = _chanlun_fetch_mt5_bars(clean_sym, tf_spec, clamped)
        return _chanlun.analyze_mt5_bars(
            resolved_sym, tf_spec["chanlun_tf"], bars, center_level=level
        )

    try:
        summary = await asyncio.to_thread(_run_analyze)
    except HTTPException:
        raise
    except ValueError as exc:
        raise HTTPException(400, str(exc))
    except Exception as exc:
        raise HTTPException(503, f"缠论 MT5 研判失败: {exc}")

    return JSONResponse(summary, headers={"Cache-Control": "no-store"})


@app.api_route("/chanlun-app", methods=["GET", "HEAD"])
@app.api_route("/chanlun-app/{path:path}", methods=["GET", "HEAD"])
async def chanlun_static(request: Request, path: str = ""):
    _tradex_check(request)
    if request.url.path == "/chanlun-app":
        return RedirectResponse("/chanlun-app/", status_code=307)
    if not _chanlun.is_ready and not _chanlun.load():
        raise HTTPException(
            503, _chanlun.error or "内嵌 Chanlun-Engine 未就绪"
        )
    method = request.method.upper()
    headers = {**_NO_CACHE_HEADERS, "X-Content-Type-Options": "nosniff"}

    vscript = _chanlun.virtual_script(path)
    if vscript is not None:
        raw_bytes, content_type = vscript
        return Response(
            content=b"" if method == "HEAD" else raw_bytes,
            status_code=200,
            headers=headers,
            media_type=content_type,
        )

    resolved = _chanlun.static_file(path)
    if resolved is None:
        raise HTTPException(404, "not found")
    file_path, content_type = resolved
    if method == "HEAD":
        return Response(
            content=b"", status_code=200, headers=headers, media_type=content_type
        )
    content = file_path.read_bytes()
    clean = path.lstrip("/")
    if clean in ("", "index.html") and file_path.name == "index.html":
        content = _chanlun.patch_index_html(content)
    return Response(
        content=content,
        status_code=200,
        headers=headers,
        media_type=content_type,
    )


# ---------------- Vue 前端托管(可选) ----------------
# 设置 OPENORDERS_FRONTEND_DIR 指向 frontend 的构建产物目录(dist)后,
# 根路径与 SPA 路由由 Vue 接管;未设置时保持原静态管理端不变。

_FRONTEND_DIR = (Path(os.environ["OPENORDERS_FRONTEND_DIR"])
                 if os.environ.get("OPENORDERS_FRONTEND_DIR") else None)


@app.get("/{full_path:path}")
async def spa_fallback(full_path: str):
    if _FRONTEND_DIR is None or full_path.startswith("api/"):
        raise HTTPException(404, "not found")
    candidate = _FRONTEND_DIR / full_path
    if full_path and candidate.is_file():
        return FileResponse(candidate)
    return FileResponse(
        _FRONTEND_DIR / "index.html",
        headers={"Cache-Control": "no-cache, no-store, must-revalidate"})


def main() -> None:
    import uvicorn

    host = os.environ.get("OPENORDERS_HOST", "127.0.0.1")
    port = int(os.environ.get("OPENORDERS_PORT", "8899"))
    uvicorn.run(app, host=host, port=port)


if __name__ == "__main__":
    main()
