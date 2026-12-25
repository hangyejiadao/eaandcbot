# -*- coding: utf-8 -*-
"""
大模型自动交易配置内置 MCP（应用服务）：
- 无需用户在「MCP 配置」手动添加，自动挂载到站内 AI 助手与悬浮 Agent；
- 同时经 POST /mcp/autotrade 暴露标准 Streamable HTTP JSON-RPC 2.0
  （initialize / ping / tools/list / tools/call），供外部 MCP 客户端直连。

所有配置校验、执行方式持久化、调度恢复与运行触发均直接复用 AutoTradeLlmService，
保证与页面操作完全同口径，不绕过任何风控与对账闸门。
"""

from __future__ import annotations

import json
from typing import Any

from .autotrade_llm import (
    ALLOWED_CYCLE_MINUTES,
    ALLOWED_TIMEFRAMES,
    EXECUTION_MODES,
    AutoTradeLlmService,
)
from .errors import ServiceError

_COMMON_SYMBOLS = (
    "XAUUSD", "XAGUSD", "EURUSD", "GBPUSD", "USDJPY", "USDCHF",
    "AUDUSD", "USDCAD", "NZDUSD", "EURGBP", "GBPJPY", "EURJPY",
    "US30", "NAS100", "SPX500", "USOIL", "UKOIL", "BTCUSD", "ETHUSD",
)


def _tool(name: str, desc: str, props: dict | None = None,
          required: list[str] | None = None) -> dict:
    return {
        "name": name,
        "description": desc,
        "inputSchema": {
            "type": "object",
            "properties": props or {},
            "required": required or [],
        },
    }


_S = {"type": "string"}
_I = {"type": "integer"}
_N = {"type": "number"}
_B = {"type": "boolean"}
_SA = {"type": "array", "items": {"type": "string"}}

TOOLS: list[dict] = [
    _tool(
        "autotrade_options",
        "获取「大模型自动交易配置」的可选参数：可用大模型供应方（含模型列表）、"
        "已启用 Skill、允许的运行周期分钟数、K 线周期与执行方式（direct/approval）。",
    ),
    _tool(
        "autotrade_list",
        "列出全部「大模型自动交易配置」，可按名称或品种关键字过滤。",
        {"keyword": {**_S, "description": "可选，按配置名称或品种过滤关键字"}},
    ),
    _tool(
        "autotrade_get",
        "按配置 id 或名称获取单条「大模型自动交易配置」详情及最近一条运行日志摘要。",
        {
            "id": {**_I, "description": "配置 id（与 name 二选一）"},
            "name": {**_S, "description": "配置名称（与 id 二选一）"},
        },
    ),
    _tool(
        "autotrade_create",
        "新建一条「大模型自动交易配置」。支持传 provider_id/skill_id，"
        "也支持传 provider_name/skill_name 按名称匹配。",
        {
            "name": {**_S, "description": "配置名称（1~100 字符，不能与现有重名）"},
            "symbol": {**_S, "description": "交易品种（如 XAUUSD、EURUSD）"},
            "provider_id": {**_I, "description": "大模型供应方 ID"},
            "provider_name": {**_S, "description": "大模型供应方名称（与 provider_id 二选一）"},
            "model_name": {**_S, "description": "指定模型名，留空使用该供应方默认模型"},
            "skill_id": {**_I, "description": "决策 Skill ID"},
            "skill_name": {**_S, "description": "决策 Skill 名称（与 skill_id 二选一）"},
            "cycle_minutes": {
                **_I,
                "description": "运行周期（分钟）：5/15/30/60/120/240/360/720/1440，默认 60",
            },
            "timeframes": {
                **_SA,
                "description": "K 线数据周期数组，可选 M1/M5/M15/M30/H1/H4/D1/W1，默认 [\"H1\"]",
            },
            "lot": {**_N, "description": "手数（0 < lot <= 10），默认 0.01"},
            "stop_loss_distance": {**_N, "description": "止损距离（价格单位，> 0），默认 5"},
            "take_profit_distance": {**_N, "description": "止盈距离（价格单位，0 表示不设），默认 0"},
            "confidence_threshold": {**_N, "description": "置信度阈值（0~1），默认 0.6"},
            "execution_mode": {
                **_S,
                "description": "执行方式：direct（直接交易，默认）或 approval（发审批）",
            },
            "enabled": {**_B, "description": "是否立即启用定时调度，默认 false"},
        },
        required=["name", "symbol"],
    ),
    _tool(
        "autotrade_update",
        "修改已有的「大模型自动交易配置」（局部更新：未传入的字段保留原值）。"
        "可通过 id 或 name 定位；重命名请传 new_name（或传 id 同时传 name）。",
        {
            "id": {**_I, "description": "要修改的配置 id"},
            "name": {**_S, "description": "当前配置名称（未传 id 时用于定位；传了 id 时作为新名称）"},
            "new_name": {**_S, "description": "新的配置名称（重命名时使用）"},
            "symbol": {**_S, "description": "交易品种"},
            "provider_id": {**_I, "description": "大模型供应方 ID"},
            "provider_name": {**_S, "description": "大模型供应方名称"},
            "model_name": {**_S, "description": "模型名（传空字符串表示使用供应方默认模型）"},
            "skill_id": {**_I, "description": "决策 Skill ID"},
            "skill_name": {**_S, "description": "决策 Skill 名称"},
            "cycle_minutes": {**_I, "description": "运行周期（分钟）"},
            "timeframes": {**_SA, "description": "K 线数据周期数组"},
            "lot": {**_N, "description": "手数"},
            "stop_loss_distance": {**_N, "description": "止损距离（价格单位）"},
            "take_profit_distance": {**_N, "description": "止盈距离（价格单位，0 表示不设）"},
            "confidence_threshold": {**_N, "description": "置信度阈值（0~1）"},
            "execution_mode": {**_S, "description": "执行方式：direct 或 approval"},
            "enabled": {**_B, "description": "是否启用调度"},
        },
    ),
    _tool(
        "autotrade_toggle",
        "启用或停用指定「大模型自动交易配置」的定时调度，不改动其他参数。",
        {
            "id": {**_I, "description": "配置 id（与 name 二选一）"},
            "name": {**_S, "description": "配置名称（与 id 二选一）"},
            "enabled": {**_B, "description": "true 启用调度，false 停用调度"},
        },
        required=["enabled"],
    ),
    _tool(
        "autotrade_resume",
        "恢复因连续失败自动暂停（auto_paused）的「大模型自动交易配置」，清零连续失败计数。",
        {
            "id": {**_I, "description": "配置 id（与 name 二选一）"},
            "name": {**_S, "description": "配置名称（与 id 二选一）"},
        },
    ),
    _tool(
        "autotrade_delete",
        "删除指定的「大模型自动交易配置」（历史运行日志保留）。",
        {
            "id": {**_I, "description": "配置 id（与 name 二选一）"},
            "name": {**_S, "description": "配置名称（与 id 二选一）"},
        },
    ),
    _tool(
        "autotrade_run_now",
        "立即手动运行一轮指定的「大模型自动交易配置」（会真实调用决策大模型并按风控与执行方式执行）。",
        {
            "id": {**_I, "description": "配置 id（与 name 二选一）"},
            "name": {**_S, "description": "配置名称（与 id 二选一）"},
        },
    ),
    _tool(
        "autotrade_logs",
        "查看指定「大模型自动交易配置」的最近运行日志（结果、动作、置信度、理由、风控说明与错误）。",
        {
            "id": {**_I, "description": "配置 id（与 name 二选一）"},
            "name": {**_S, "description": "配置名称（与 id 二选一）"},
            "page": {**_I, "description": "页码，从 1 开始，默认 1"},
            "page_size": {**_I, "description": "每页条数（1~20），默认 10"},
        },
    ),
]


def _trim_text(value: str | None, limit: int = 1200) -> str:
    text = str(value or "")
    if len(text) <= limit:
        return text
    return text[:limit] + "…(已截断)"


def _summarize_log(item: dict | None) -> dict | None:
    if item is None:
        return None
    return {
        "id": item.get("id"),
        "started_at": item.get("started_at"),
        "finished_at": item.get("finished_at"),
        "outcome": item.get("outcome"),
        "action": item.get("action"),
        "confidence": item.get("confidence"),
        "reason": item.get("reason"),
        "risk_note": item.get("risk_note"),
        "skill_name": item.get("skill_name"),
        "model_info": item.get("model_info"),
        "model_output": _trim_text(item.get("model_output"), 800),
        "ea_request": item.get("ea_request"),
        "ea_response": _trim_text(item.get("ea_response"), 500),
        "trade_order_record_id": item.get("trade_order_record_id"),
        "error": item.get("error"),
    }


def _match_named(items: list[dict], target_name: str, kind_label: str) -> dict:
    ref = str(target_name or "").strip()
    if not ref:
        raise ServiceError(f"请指定{kind_label}名称或 ID。", 400)
    low = ref.lower()
    exact = [x for x in items if str(x.get("name") or "").strip().lower() == low]
    if len(exact) == 1:
        return exact[0]
    partial = [
        x for x in items
        if low in str(x.get("name") or "").strip().lower()
    ]
    if len(partial) == 1:
        return partial[0]
    available = "、".join(
        f"{x.get('name')}(id={x.get('id')})" for x in items
    ) or "无"
    if len(partial) > 1:
        matched = "、".join(
            f"{x.get('name')}(id={x.get('id')})" for x in partial
        )
        raise ServiceError(
            f"「{ref}」匹配到多个{kind_label}（{matched}），请提供更精确的名称或 id。",
            400,
        )
    raise ServiceError(
        f"未找到名为「{ref}」的{kind_label}。当前可用：{available}", 404
    )


class AutoTradeMcpService:
    """大模型自动交易配置的 MCP 工具与 Streamable HTTP JSON-RPC 服务。"""

    def __init__(
        self,
        autotrade: AutoTradeLlmService,
        *,
        default_provider_lookup=None,
        owner_name: str = "mcp",
    ):
        self._autotrade = autotrade
        self._default_provider_lookup = default_provider_lookup
        self._owner_name = owner_name

    # ---------- 参数解析辅助 ----------

    def _find_config(self, args: dict) -> dict:
        configs = self._autotrade.list_configs()
        raw_id = args.get("id")
        if raw_id is not None and str(raw_id).strip() != "":
            try:
                cid = int(raw_id)
            except (TypeError, ValueError):
                raise ServiceError("配置 id 必须是整数。", 400)
            for c in configs:
                if int(c["id"]) == cid:
                    return c
            raise ServiceError(f"未找到 id={cid} 的大模型自动交易配置。", 404)
        name = str(args.get("name") or "").strip()
        if not name:
            raise ServiceError("请提供配置 id 或配置 name。", 400)
        return _match_named(configs, name, "自动交易配置")

    def _resolve_provider_id(self, args: dict, options: dict,
                             *, fallback_id: int | None = None) -> int:
        raw_id = args.get("provider_id")
        if raw_id is not None and str(raw_id).strip() != "":
            try:
                return int(raw_id)
            except (TypeError, ValueError):
                raise ServiceError("provider_id 必须是整数。", 400)
        pname = str(args.get("provider_name") or "").strip()
        providers = options.get("providers") or []
        if pname:
            return int(_match_named(providers, pname, "大模型供应方")["id"])
        if fallback_id is not None:
            return int(fallback_id)
        if self._default_provider_lookup is not None:
            try:
                def_id = self._default_provider_lookup()
            except Exception:
                def_id = None
            if def_id and any(int(p["id"]) == int(def_id) for p in providers):
                return int(def_id)
        if len(providers) == 1:
            return int(providers[0]["id"])
        available = "、".join(
            f"{p['name']}(id={p['id']})" for p in providers
        ) or "无"
        raise ServiceError(
            f"请指定大模型供应方（provider_id 或 provider_name）。当前可用：{available}",
            400,
        )

    def _resolve_skill_id(self, args: dict, options: dict,
                          *, fallback_id: int | None = None) -> int:
        raw_id = args.get("skill_id")
        if raw_id is not None and str(raw_id).strip() != "":
            try:
                return int(raw_id)
            except (TypeError, ValueError):
                raise ServiceError("skill_id 必须是整数。", 400)
        sname = str(args.get("skill_name") or "").strip()
        skills = options.get("skills") or []
        if sname:
            return int(_match_named(skills, sname, "已启用 Skill")["id"])
        if fallback_id is not None:
            return int(fallback_id)
        if len(skills) == 1:
            return int(skills[0]["id"])
        available = "、".join(
            f"{s['name']}(id={s['id']})" for s in skills
        ) or "无"
        raise ServiceError(
            f"请指定已启用的 Skill（skill_id 或 skill_name）。当前可用：{available}",
            400,
        )

    # ---------- 工具执行 ----------

    def call_tool(self, name: str, arguments: dict | None = None) -> Any:
        args = arguments if isinstance(arguments, dict) else {}
        handler = {
            "autotrade_options": self._tool_options,
            "autotrade_list": self._tool_list,
            "autotrade_get": self._tool_get,
            "autotrade_create": self._tool_create,
            "autotrade_update": self._tool_update,
            "autotrade_toggle": self._tool_toggle,
            "autotrade_resume": self._tool_resume,
            "autotrade_delete": self._tool_delete,
            "autotrade_run_now": self._tool_run_now,
            "autotrade_logs": self._tool_logs,
        }.get(name)
        if handler is None:
            raise ServiceError(f"未知的大模型自动交易 MCP 工具：{name}", 400)
        return handler(args)

    def _tool_options(self, _args: dict) -> dict:
        options = self._autotrade.get_options()
        default_pid = None
        if self._default_provider_lookup is not None:
            try:
                default_pid = self._default_provider_lookup()
            except Exception:
                default_pid = None
        return {
            "providers": options.get("providers") or [],
            "default_provider_id": default_pid,
            "skills": options.get("skills") or [],
            "allowed_cycle_minutes": list(ALLOWED_CYCLE_MINUTES),
            "allowed_timeframes": list(ALLOWED_TIMEFRAMES),
            "execution_modes": [
                {"value": "direct", "label": "直接交易"},
                {"value": "approval", "label": "发审批"},
            ],
            "common_symbols": list(_COMMON_SYMBOLS),
        }

    def _tool_list(self, args: dict) -> dict:
        items = self._autotrade.list_configs()
        kw = str(args.get("keyword") or "").strip().lower()
        if kw:
            items = [
                c for c in items
                if kw in str(c.get("name") or "").lower()
                or kw in str(c.get("symbol") or "").lower()
            ]
        return {"count": len(items), "configs": items}

    def _tool_get(self, args: dict) -> dict:
        cfg = self._find_config(args)
        latest = self._autotrade.latest_log(int(cfg["id"]))
        return {
            "config": cfg,
            "latest_log": _summarize_log(latest),
        }

    def _tool_create(self, args: dict) -> dict:
        options = self._autotrade.get_options()
        provider_id = self._resolve_provider_id(args, options)
        skill_id = self._resolve_skill_id(args, options)
        payload = {
            "name": str(args.get("name") or "").strip(),
            "symbol": str(args.get("symbol") or "").strip(),
            "provider_id": provider_id,
            "model_name": str(args.get("model_name") or "").strip(),
            "skill_id": skill_id,
            "cycle_minutes": args.get("cycle_minutes", 60),
            "timeframes": args.get("timeframes") or ["H1"],
            "lot": args.get("lot", 0.01),
            "stop_loss_distance": args.get("stop_loss_distance", 5),
            "take_profit_distance": args.get("take_profit_distance", 0),
            "confidence_threshold": args.get("confidence_threshold", 0.6),
            "execution_mode": str(
                args.get("execution_mode") or "direct"
            ).strip().lower(),
            "enabled": 1 if args.get("enabled") else 0,
        }
        created = self._autotrade.create_config(self._owner_name, payload)
        return {"created": True, "config": created}

    def _apply_update(self, existing: dict, args: dict) -> dict:
        options = self._autotrade.get_options()
        has_id = args.get("id") is not None and str(args.get("id")).strip() != ""

        if args.get("new_name") is not None and str(args["new_name"]).strip():
            next_name = str(args["new_name"]).strip()
        elif has_id and args.get("name") is not None and str(args["name"]).strip():
            next_name = str(args["name"]).strip()
        else:
            next_name = existing["name"]

        provider_id = self._resolve_provider_id(
            args, options, fallback_id=existing["provider_id"]
        )
        skill_id = self._resolve_skill_id(
            args, options, fallback_id=existing["skill_id"]
        )

        if "model_name" in args:
            model_name = str(args.get("model_name") or "").strip()
        elif provider_id != existing["provider_id"]:
            # 切换了供应方但未显式指定模型时，若原模型不在新供应方下则回退默认模型
            target_provider = next(
                (p for p in options.get("providers") or []
                 if int(p["id"]) == provider_id),
                None,
            )
            old_model = existing.get("model_name") or ""
            if target_provider and old_model and (
                old_model.lower() == (target_provider.get("default_model") or "").lower()
                or old_model in (target_provider.get("models") or [])
            ):
                model_name = old_model
            else:
                model_name = ""
        else:
            model_name = existing.get("model_name") or ""

        payload = {
            "name": next_name,
            "symbol": (
                str(args["symbol"]).strip()
                if "symbol" in args and args["symbol"] is not None
                else existing["symbol"]
            ),
            "provider_id": provider_id,
            "model_name": model_name,
            "skill_id": skill_id,
            "cycle_minutes": (
                args["cycle_minutes"]
                if "cycle_minutes" in args and args["cycle_minutes"] is not None
                else existing["cycle_minutes"]
            ),
            "timeframes": (
                args["timeframes"]
                if "timeframes" in args and args["timeframes"] is not None
                else existing["timeframes"]
            ),
            "lot": (
                args["lot"]
                if "lot" in args and args["lot"] is not None
                else existing["lot"]
            ),
            "stop_loss_distance": (
                args["stop_loss_distance"]
                if "stop_loss_distance" in args and args["stop_loss_distance"] is not None
                else existing["stop_loss_distance"]
            ),
            "take_profit_distance": (
                args["take_profit_distance"]
                if "take_profit_distance" in args and args["take_profit_distance"] is not None
                else existing["take_profit_distance"]
            ),
            "confidence_threshold": (
                args["confidence_threshold"]
                if "confidence_threshold" in args and args["confidence_threshold"] is not None
                else existing["confidence_threshold"]
            ),
            "execution_mode": (
                str(args["execution_mode"]).strip().lower()
                if "execution_mode" in args and args["execution_mode"] is not None
                else existing.get("execution_mode", "direct")
            ),
            "enabled": (
                (1 if args["enabled"] else 0)
                if "enabled" in args and args["enabled"] is not None
                else existing["enabled"]
            ),
        }
        return self._autotrade.update_config(int(existing["id"]), payload)

    def _tool_update(self, args: dict) -> dict:
        existing = self._find_config(args)
        updated = self._apply_update(existing, args)
        return {"updated": True, "config": updated}

    def _tool_toggle(self, args: dict) -> dict:
        if "enabled" not in args or args["enabled"] is None:
            raise ServiceError("请提供 enabled（true/false）。", 400)
        existing = self._find_config(args)
        updated = self._apply_update(
            existing, {"enabled": bool(args["enabled"])}
        )
        return {
            "updated": True,
            "enabled": bool(updated["enabled"]),
            "config": updated,
        }

    def _tool_resume(self, args: dict) -> dict:
        existing = self._find_config(args)
        cid = int(existing["id"])
        ok = self._autotrade.resume(cid)
        if not ok:
            raise ServiceError("配置不存在或已删除。", 404)
        fresh = next(
            (c for c in self._autotrade.list_configs() if int(c["id"]) == cid),
            existing,
        )
        return {"resumed": True, "config": fresh}

    def _tool_delete(self, args: dict) -> dict:
        existing = self._find_config(args)
        cid = int(existing["id"])
        ok = self._autotrade.delete_config(cid)
        if not ok:
            raise ServiceError("配置不存在或已删除。", 404)
        return {"deleted": True, "id": cid, "name": existing["name"]}

    def _tool_run_now(self, args: dict) -> dict:
        existing = self._find_config(args)
        cid = int(existing["id"])
        ran = self._autotrade.run_now(cid)
        if not ran:
            return {
                "ran": False,
                "id": cid,
                "name": existing["name"],
                "message": "该配置当前正在运行中，本次触发已跳过。",
            }
        latest = self._autotrade.latest_log(cid)
        return {
            "ran": True,
            "id": cid,
            "name": existing["name"],
            "latest_log": _summarize_log(latest),
        }

    def _tool_logs(self, args: dict) -> dict:
        existing = self._find_config(args)
        cid = int(existing["id"])
        try:
            page = max(1, int(args.get("page") or 1))
        except (TypeError, ValueError):
            page = 1
        try:
            page_size = max(1, min(20, int(args.get("page_size") or 10)))
        except (TypeError, ValueError):
            page_size = 10
        res = self._autotrade.list_logs(cid, page, page_size)
        return {
            "id": cid,
            "name": existing["name"],
            "total": res["total"],
            "page": page,
            "page_size": page_size,
            "items": [_summarize_log(it) for it in res["items"]],
        }

    # ---------- JSON-RPC 2.0 (Streamable HTTP) ----------

    def handle_rpc(self, payload: dict) -> tuple[int, dict | None]:
        method = payload.get("method", "")
        if "id" not in payload:
            return 202, None
        rid = payload.get("id")
        try:
            if method == "initialize":
                result = {
                    "protocolVersion": (payload.get("params") or {}).get(
                        "protocolVersion", "2025-03-26"
                    ),
                    "capabilities": {"tools": {}},
                    "serverInfo": {
                        "name": "OpenOrders.AutoTradeLlm",
                        "version": "1.0",
                    },
                }
            elif method == "ping":
                result = {}
            elif method == "tools/list":
                result = {"tools": TOOLS}
            elif method == "tools/call":
                params = payload.get("params") or {}
                data = self.call_tool(
                    params.get("name", ""),
                    params.get("arguments") or {},
                )
                result = {
                    "content": [
                        {
                            "type": "text",
                            "text": json.dumps(
                                data, ensure_ascii=False, default=str
                            ),
                        }
                    ],
                    "isError": False,
                }
            else:
                return 200, {
                    "jsonrpc": "2.0",
                    "id": rid,
                    "error": {"code": -32601, "message": f"未知方法:{method}"},
                }
        except ServiceError as e:
            return 200, {
                "jsonrpc": "2.0",
                "id": rid,
                "result": {
                    "content": [{"type": "text", "text": e.message}],
                    "isError": True,
                },
            }
        except Exception as e:
            return 200, {
                "jsonrpc": "2.0",
                "id": rid,
                "result": {
                    "content": [
                        {"type": "text", "text": f"大模型自动交易 MCP 调用失败:{e}"}
                    ],
                    "isError": True,
                },
            }
        return 200, {"jsonrpc": "2.0", "id": rid, "result": result}
