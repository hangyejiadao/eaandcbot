# -*- coding: utf-8 -*-
"""
EA 通信协议规则(领域层,纯函数,无 IO)。

复刻 .NET 版 EaCommunicationSettingsService 的校验规则、
EaWebSocketClientService 的成帧约定、EaOrderClient 的变更判定与
SuperEaCommands 的命令白名单:

  - EA 在 MT5 终端内做 WebSocket 服务端(默认 127.0.0.1:5556,路径
    /ws/ea),站点做客户端连入,请求头 X-Ea-Token 携带共享令牌。
  - 帧格式:「请求编号(32 位十六进制) + 换行 + 请求文本」;EA 以相同
    编号回帧。请求文本形如 /api/Buy?Symbol=XAUUSD&Lot=0.01,配置推送
    为 /api/SetStrategyConfig?Symbol=... 换行 + 配置 JSON。
  - 单次请求超时 30 秒(同 EaOrderClient.RequestTimeout)。

客户端实现在 infrastructure/ea_ws_client.py。
"""

from __future__ import annotations

import json
import re
import secrets

DEFAULT_WS_HOST = "127.0.0.1"
DEFAULT_WS_PORT = 5556
EA_SERVICE_PATH = "/ws/ea"
REQUEST_TIMEOUT = 30.0
EVENT_FRAME_ID = "EVENT"

_TOKEN_RE = re.compile(r"^[A-Za-z0-9_-]*$")
_HOST_RE = re.compile(r"^[A-Za-z0-9.-]+$")
_SYMBOL_RE = re.compile(r"^[A-Za-z0-9._+\-]+$")


def validate_ws_token(token: str | None) -> str:
    """校验共享令牌:仅字母/数字/连字符/下划线,最长 128;允许空串(未设置)。"""
    candidate = (token or "").strip()
    if len(candidate) > 128:
        raise ValueError("WebSocket 令牌过长,最多 128 个字符。")
    if not _TOKEN_RE.match(candidate):
        raise ValueError("WebSocket 令牌只能包含字母、数字、连字符与下划线。")
    return candidate


def validate_ws_host(host: str | None) -> str:
    """校验 EA 主机:允许为空(用默认回环);非空须为 IP 或主机名,最长 255。"""
    candidate = (host or "").strip()
    if not candidate:
        return ""
    if len(candidate) > 255:
        raise ValueError("EA 主机过长,最多 255 个字符。")
    if not _HOST_RE.match(candidate):
        raise ValueError("EA 主机只能填写 IP 地址或主机名,不要带协议、端口或路径。")
    if candidate[0] in ".-" or candidate.endswith("."):
        raise ValueError("EA 主机格式不正确,请填写 IP 地址或主机名。")
    return candidate


def validate_ws_port(port) -> int:
    """校验端口:空/0 表示用默认端口;否则须为 1-65535 的整数。"""
    if port is None or port == "":
        return 0
    try:
        value = int(port)
    except (TypeError, ValueError):
        raise ValueError("EA 端口必须是 1–65535 之间的整数。")
    if str(port).strip() != str(value) or value < 1 or value > 65535:
        raise ValueError("EA 端口必须是 1–65535 之间的整数。")
    return value


def generate_ws_token() -> str:
    """生成新的共享令牌(32 位十六进制,密码学随机,同 .NET 版)。"""
    return secrets.token_hex(16)


def encode_frame(request_id: str, payload: str) -> str:
    return f"{request_id}\n{payload}"


def decode_frame(text: str) -> tuple[str, str] | None:
    """拆帧:首个换行前为请求编号,其后为正文;无换行视为未成帧。"""
    idx = text.find("\n")
    if idx < 0:
        return None
    return text[:idx], text[idx + 1:]


def is_mutating_request(request: str) -> bool:
    """会改变交易状态的请求判定(同 EaOrderClient):除图表历史与指标数据
    两个只读路由外,其余一律视为会改变状态,要过账号对账闸门。"""
    path = request.split("?", 1)[0]
    return path.lower() not in ("/api/getcharthistory", "/api/getindicatordata")


def mask_token(token: str) -> str:
    """令牌掩码展示:只露首尾各 2 位(设置页状态展示用)。"""
    if not token:
        return ""
    if len(token) <= 4:
        return "****"
    return token[:2] + "****" + token[-2:]


# ---------------- EA 命令白名单(复刻 SuperEaCommands) ----------------

PLAIN_ROUTES = {
    "buy": "/api/Buy",
    "sell": "/api/Sell",
    "closeallbuy": "/api/CloseAllBuyOrder",
    "closeallsell": "/api/CloseAllSellOrder",
    "closeall": "/api/CloseAllOrder",
}

NUMERIC_ROUTES = {
    "guabuy": "/api/GuaBuy",
    "guasell": "/api/GuaSell",
    "setalltp": "/api/SetAllTp",
}

LINE_ROUTES = {
    "upbreak": "/api/UpBreak",
    "downbreaksell": "/api/DownBreakSell",
    "upvirtualbreaksell": "/api/UpVirtualBreakSell",
    "downvirtualbreakbuy": "/api/DownVirtualBreakBuy",
    "uprealtrendbuy": "/api/UpRealBeakTrendLineBuy",
    "downrealtrendsell": "/api/DownRealBreakTrendLineSell",
    "upvirtualtrendsell": "/api/UpVirtualBreakTrendLineSell",
    "downvirtualtrendbuy": "/api/DownVirtualBreakTrendLineBuy",
}

BATCH_TPSL_ROUTE = "/api/SetBatchTpSl"


def build_command_request(command: str | None,
                          argument: str | None) -> tuple[str, str]:
    """把页面命令名 + 可选数值参数构造为 EA 请求文本;返回 (请求, 错误)。"""
    key = (command or "").strip().lower()
    if key in PLAIN_ROUTES:
        return PLAIN_ROUTES[key], ""
    if key in NUMERIC_ROUTES:
        text = (argument or "").strip()
        if not text:
            return "", "该命令需要填写数值参数。"
        try:
            value = float(text)
        except ValueError:
            return "", "数值参数格式不正确。"
        if value != value or value in (float("inf"), float("-inf")):
            return "", "数值参数必须是有限数值。"
        return f"{NUMERIC_ROUTES[key]}?{value:g}", ""
    return "", "不支持的命令。"


def build_line_request(line: str | None,
                       strategy_id: int) -> tuple[str, str]:
    """画线类请求:路由 + ? + {"StrategyId": "<id>"} JSON(同 .NET)。"""
    if not strategy_id or strategy_id <= 0:
        return "", "策略编号不合法。"
    key = (line or "").strip().lower()
    if key not in LINE_ROUTES:
        return "", "不支持的画线获取类型。"
    return f"{LINE_ROUTES[key]}?{json.dumps({'StrategyId': str(strategy_id)})}", ""


def build_batch_tpsl_request(symbol: str | None, direction: str | None,
                             stop_loss_price, take_profit_price
                             ) -> tuple[str, str]:
    """批量止盈止损请求:路由 + ? + JSON(未填的价格不出现,EA 保持原值)。"""
    normalized = (symbol or "").strip()
    if not normalized:
        return "", "请填写交易品种。"
    if len(normalized) > 64:
        return "", "交易品种不能超过 64 个字符。"
    if not _SYMBOL_RE.match(normalized):
        return "", "交易品种只能包含字母、数字与 . _ - + 字符。"
    dir_norm = (direction or "").strip().lower()
    if dir_norm not in ("buy", "sell"):
        return "", "方向只能是 buy 或 sell。"
    if stop_loss_price is None and take_profit_price is None:
        return "", "止损价与止盈价至少填写一个。"
    for value in (stop_loss_price, take_profit_price):
        if value is not None and (value <= 0 or value != value
                                  or value == float("inf")):
            return "", "止损价与止盈价必须为大于 0 的有限数值。"
    payload: dict = {"Symbol": normalized, "Direction": dir_norm}
    if stop_loss_price is not None:
        payload["StopLossPrice"] = stop_loss_price
    if take_profit_price is not None:
        payload["TakeProfitPrice"] = take_profit_price
    return f"{BATCH_TPSL_ROUTE}?{json.dumps(payload)}", ""


if __name__ == "__main__":
    assert decode_frame(encode_frame("ab12", "/api/Buy?x=1")) == ("ab12", "/api/Buy?x=1")
    assert decode_frame("no-newline") is None
    assert validate_ws_token("abc-DEF_123") == "abc-DEF_123"
    assert validate_ws_port("") == 0 and validate_ws_port("5556") == 5556
    assert is_mutating_request("/api/GetChartHistory?Symbol=XAUUSD") is False
    assert is_mutating_request("/api/Buy?Symbol=XAUUSD") is True
    assert build_command_request("setAllTp", "300") == ("/api/SetAllTp?300", "")
    print("ea_protocol self-check ok")
