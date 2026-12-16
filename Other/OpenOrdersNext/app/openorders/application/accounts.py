# -*- coding: utf-8 -*-
"""
MT5 账号服务(应用服务,对应 .NET 版 Mt5AccountService,提交 9392b22):

  - 同一个终端在 MT5 层面换号,然后等 EA 随账号变更重新初始化;
  - 档案只存登录号+服务器+绑定的 MCP 配置,密码不落库——切换时临时
    输入、只用于当次 login 调用、不写日志;
  - 切换经档案绑定的 MCP 配置发现 login 工具并按其 inputSchema 组参,
    轮询账户信息(30 秒)登录号+服务器精确对上才置为当前档案,错密码
    或未确认时中止、当前档案不变;
  - 置为当前后等 EA 重连(25 秒),再把已保存的全部策略配置逐品种重推;
  - 对账状态 30 秒缓存,登录号级精确核对;其余 MT5 消费方钉当前档案
    的 MCP 配置(对应 ResolvePinnedMcpAsync),无档案时退到第一个
    启用的配置。
"""

from __future__ import annotations

import time
from urllib.parse import quote

from ..infrastructure.mcp_client import (McpClient, McpError, find_tool,
                                         parse_json_text)
from ..infrastructure.persistence import ai_configs, ef
from ..infrastructure.persistence import strategy_configs as configs_repo
from .errors import ServiceError


def _profile_public(row) -> dict:
    return {"id": row["Id"], "name": row["Name"],
            "login": row["Login"], "server": row["Server"],
            "mcp_configuration_id": row["McpConfigurationId"],
            "is_active": bool(row["IsActive"]),
            "updated_at": ef.utc_text(
                ef.parse_dt(row["UpdatedUtc"]) or ef.utc_now())}


class Mt5AccountService:
    def __init__(self, connect, ea_status, log):
        """connect: sqlite 连接工厂(基础设施 persistence.db.connect);
        ea_status: 无参可调用,返回 EA 通道状态字典(含 connected);
        log: 日志函数 (message, level)。"""
        self._connect = connect
        self._ea_status = ea_status
        self._log = log
        self._ea_orders = None
        self._cache_at = 0.0
        self._cache_status: dict | None = None

    def bind_ea_orders(self, ea_orders) -> None:
        """注入 EA 订单通道(切换成功后的配置重推经它发送,过闸门)。"""
        self._ea_orders = ea_orders

    def invalidate_cache(self) -> None:
        self._cache_at = 0.0

    # ---------- 配置与档案读取 ----------

    def get_mcp_config(self, config_id: int):
        conn = self._connect()
        try:
            return ai_configs.get_mcp_config(conn, config_id)
        finally:
            conn.close()

    def _active_profile_row(self):
        conn = self._connect()
        try:
            return conn.execute(
                "SELECT * FROM Mt5AccountProfiles WHERE IsActive=1"
                " ORDER BY Id LIMIT 1").fetchone()
        finally:
            conn.close()

    def active_profile(self):
        row = self._active_profile_row()
        return _profile_public(row) if row is not None else None

    def list_profiles(self) -> list[dict]:
        conn = self._connect()
        try:
            rows = conn.execute(
                "SELECT * FROM Mt5AccountProfiles ORDER BY Id").fetchall()
            return [_profile_public(r) for r in rows]
        finally:
            conn.close()

    def create_profile(self, name: str, login: str, server: str,
                       config_id: int) -> int:
        conn = self._connect()
        try:
            cur = conn.execute(
                "INSERT INTO Mt5AccountProfiles (Name,"
                " McpConfigurationId, Login, Server, IsActive,"
                " UpdatedBy, UpdatedUtc) VALUES (?, ?, ?, ?, 0,"
                " 'python', ?)",
                (name, config_id, login, server, ef.utc_text()))
            conn.commit()
            return int(cur.lastrowid)
        finally:
            conn.close()

    def update_profile(self, profile_id: int, payload: dict) -> None:
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM Mt5AccountProfiles WHERE Id=?",
                (profile_id,)).fetchone()
            if row is None:
                raise ServiceError("账号档案不存在", 404)
            conn.execute(
                "UPDATE Mt5AccountProfiles SET Name=?, Login=?,"
                " Server=?, McpConfigurationId=?, UpdatedBy='python',"
                " UpdatedUtc=? WHERE Id=?",
                (str(payload.get("name", row["Name"])),
                 str(payload.get("login", row["Login"])),
                 str(payload.get("server", row["Server"])),
                 int(payload.get("mcp_configuration_id",
                                 row["McpConfigurationId"])),
                 ef.utc_text(), profile_id))
            conn.commit()
        finally:
            conn.close()

    def delete_profile(self, profile_id: int) -> None:
        conn = self._connect()
        try:
            conn.execute(
                "DELETE FROM Mt5AccountProfiles WHERE Id=?",
                (profile_id,))
            conn.commit()
        finally:
            conn.close()

    def resolve_mcp_config(self):
        """钉当前档案的 MCP 配置;无档案时用第一个启用的配置。"""
        profile = self._active_profile_row()
        if profile is not None:
            config = self.get_mcp_config(profile["McpConfigurationId"])
            if config is not None:
                return config
        conn = self._connect()
        try:
            return ai_configs.first_enabled_mcp(conn)
        finally:
            conn.close()

    # ---------- 对账 ----------

    def fetch_terminal_account(self, config) -> tuple[dict | None, str]:
        """经 MCP 读终端当前账号;返回 (账号|None, 错误说明)。"""
        if config["token"] is None:
            return None, "MCP 令牌是 .NET 加密存储,请先重录"
        try:
            client = McpClient(config["url"], config["token"])
            tools = client.list_tools()
            tool = find_tool(tools, "get_trading_account_info",
                             "trading_account_info", "account_info")
            if tool is None:
                return None, "MCP 未提供账户信息工具"
            text, is_error = client.call_tool(tool["name"], {})
            if is_error:
                return None, f"账户信息工具返回错误:{text[:120]}"
            data = parse_json_text(text)
            if isinstance(data, dict):
                # MT5 build 6308+ MCP returns {"account": {"login": ..., "server": ...}, "terminal": ...}
                candidates = ([data["account"], data]
                              if isinstance(data.get("account"), dict)
                              else [data])
                for src in candidates:
                    login = (src.get("login") or src.get("account_login")
                             or src.get("Login"))
                    server = (src.get("server") or src.get("Server")
                              or data.get("server") or data.get("Server") or "")
                    if login is not None and str(login).strip():
                        return {"login": str(login).strip(),
                                "server": str(server)}, ""
            return None, "账户信息格式无法识别"
        except McpError as e:
            return None, str(e)

    def account_status(self, force: bool = False) -> dict:
        """当前档案 vs 终端实际账号的对账状态(30 秒缓存,同 .NET)。"""
        now = time.time()
        if (not force and self._cache_status is not None
                and now - self._cache_at < 30):
            return self._cache_status
        from ..infrastructure.persistence.db import now_str
        profile = self.active_profile()
        status: dict = {
            "active_profile": profile,
            "terminal": None,
            "matched": None,
            "error": "",
            "checked_at": now_str(),
        }
        config = self.resolve_mcp_config()
        if config is None:
            status["error"] = "尚未配置 MT5 MCP"
        else:
            terminal, error = self.fetch_terminal_account(config)
            status["terminal"] = terminal
            status["error"] = error
            if profile is not None and terminal is not None:
                status["matched"] = (
                    terminal["login"] == str(profile["login"])
                    and terminal["server"] == profile["server"])
        self._cache_at = now
        self._cache_status = status
        return status

    def block_reason(self) -> str | None:
        """EA 对账闸门(对应 CheckEaTradingBlockAsync):无当前档案不拦;
        有档案时终端账号必须精确对上,否则返回拦截原因。"""
        status = self.account_status()
        profile = status["active_profile"]
        if profile is None:
            return None
        if status["matched"]:
            return None
        terminal = status["terminal"]
        if terminal is None:
            return ("MT5 账号对账未通过:无法读取终端当前账号"
                    f"({status.get('error') or 'MCP 无应答'}),"
                    "已拦截下单类请求。")
        return (f"MT5 账号对账未通过:终端当前为 {terminal['login']}@"
                f"{terminal['server']},与当前档案 {profile['login']}@"
                f"{profile['server']} 不一致,已拦截下单类请求。")

    # ---------- 切换 ----------

    @staticmethod
    def _build_login_args(tool: dict, login: str, password: str,
                          server: str) -> dict:
        """按 login 工具的 inputSchema 属性名组装参数(同 .NET 的做法)。"""
        props = ((tool.get("inputSchema") or {}).get("properties") or {})
        args: dict = {}
        for key in props:
            lk = key.lower()
            if "pass" in lk:
                args[key] = password
            elif "login" in lk or "user" in lk or "account" in lk:
                ptype = (props.get(key) or {}).get("type")
                args[key] = (int(login) if ptype == "integer"
                             and login.isdigit() else login)
            elif "server" in lk:
                args[key] = server
        if not args:
            args = {"login": int(login) if login.isdigit() else login,
                    "password": password, "server": server}
        return args

    def switch(self, profile_id: int, password: str) -> dict:
        """切换当前终端账号:密码只用于当次 login 调用,不落库不写日志。"""
        from ..infrastructure.persistence.db import now_str
        conn = self._connect()
        try:
            row = conn.execute(
                "SELECT * FROM Mt5AccountProfiles WHERE Id=?",
                (profile_id,)).fetchone()
        finally:
            conn.close()
        if row is None:
            raise ServiceError("账号档案不存在", 404)
        profile = _profile_public(row)
        config = self.get_mcp_config(profile["mcp_configuration_id"])
        if config is None:
            raise ServiceError("档案绑定的 MCP 配置不存在", 400)
        if config["token"] is None:
            raise ServiceError(
                "档案绑定的 MCP 令牌是 .NET 加密存储,请先重录", 400)
        if config["token"] is None:
            return None, "MCP 令牌是 .NET 加密存储,请先重录"
        try:
            client = McpClient(config["url"], config["token"])
            tools = client.list_tools()
        except McpError as e:
            raise ServiceError(f"连接 MCP 失败:{e}", 502)
        login_tool = find_tool(tools, "login")
        if login_tool is None:
            raise ServiceError("该 MCP 未提供 login 工具,无法切换账号", 400)
        args = self._build_login_args(login_tool, str(profile["login"]),
                                      password, profile["server"])
        try:
            text, is_error = client.call_tool(login_tool["name"], args)
        except McpError as e:
            raise ServiceError(f"调用 login 工具失败:{e}", 502)
        if is_error:
            raise ServiceError(f"终端登录失败:{text[:200]}(档案未变更)", 400)
        # 轮询账户信息,登录号+服务器都精确对上才算切换成功(30 秒)。
        terminal = None
        deadline = time.time() + 30
        while time.time() < deadline:
            terminal, _ = self.fetch_terminal_account(config)
            if (terminal is not None
                    and terminal["login"] == str(profile["login"])
                    and terminal["server"] == profile["server"]):
                break
            time.sleep(2)
        else:
            raise ServiceError(
                "切换未在 30 秒内确认:终端当前账号与目标不一致,"
                "当前档案未变更。", 409)
        conn = self._connect()
        try:
            conn.execute("UPDATE Mt5AccountProfiles SET IsActive=0")
            conn.execute(
                "UPDATE Mt5AccountProfiles SET IsActive=1,"
                " UpdatedBy='python', UpdatedUtc=? WHERE Id=?",
                (ef.utc_text(), profile_id))
            conn.commit()
        finally:
            conn.close()
        self.invalidate_cache()
        # 等 EA 随账号变更重新初始化并重连(最多 25 秒,未连上不算失败)。
        ea_deadline = time.time() + 25
        ea_connected = bool(self._ea_status()["connected"])
        while not ea_connected and time.time() < ea_deadline:
            time.sleep(2)
            ea_connected = bool(self._ea_status()["connected"])
        # 把已保存的全部 SuperEa 策略配置逐品种重推。
        pushed: list[dict] = []
        if ea_connected and self._ea_orders is not None:
            conn = self._connect()
            try:
                payloads = configs_repo.list_payloads(conn)
            finally:
                conn.close()
            for symbol, config_json in payloads:
                request = (f"/api/SetStrategyConfig"
                           f"?Symbol={quote(symbol)}\n"
                           f"{config_json}")
                try:
                    resp = self._ea_orders.send(request)
                    pushed.append({
                        "symbol": symbol,
                        "ok": '"Success":true' in resp.replace(" ", ""),
                        "response": resp[:120]})
                except ServiceError as e:
                    pushed.append({"symbol": symbol, "ok": False,
                                   "response": e.message[:120]})
        self._log(f"MT5 账号已切换为档案 #{profile_id}"
                  f"({profile['login']}@{profile['server']}),"
                  f"EA 已连接={ea_connected},重推配置 {len(pushed)} 个")
        return {"ok": True, "terminal": terminal,
                "ea_connected": ea_connected, "pushed": pushed}
