"""cTrader Open API 历史 M5 行情获取。

该模块只在执行 Open API 命令时加载 Twisted SDK；模型训练与合成数据冒烟测试
不需要网络依赖。所有价格输出统一为 UTC 开盘时间与报价价格，原始 CSV 会先经过
data.audit_m5 检查再落盘。
"""
from __future__ import annotations

from datetime import datetime, timedelta, timezone
from pathlib import Path
import time
from typing import Any

from .credentials import OpenApiCredentials, load_credentials, save_token_response

PRICE_SCALE = 100_000.0
MAX_CHUNK_DAYS = 7


def _sdk_modules():
    """延迟加载 cTrader Open API SDK，避免训练环境因缺少 Twisted 而失败。"""
    try:
        from ctrader_open_api import Auth, Client, EndPoints, Protobuf, TcpProtocol
        from ctrader_open_api.messages.OpenApiMessages_pb2 import (
            ProtoOAApplicationAuthReq,
            ProtoOAAccountAuthReq,
            ProtoOAGetAccountListByAccessTokenReq,
            ProtoOAGetTrendbarsReq,
            ProtoOASymbolsListReq,
        )
        from ctrader_open_api.messages.OpenApiModelMessages_pb2 import ProtoOATrendbarPeriod
        from twisted.internet import defer, task
    except ImportError as exc:
        raise RuntimeError(
            "缺少 cTrader Open API 运行依赖。请安装 Research/requirements-openapi.txt 后重试。"
        ) from exc
    return locals()


def decode_trendbar(trendbar: Any, price_scale: float = PRICE_SCALE) -> dict[str, Any]:
    """把 ProtoOATrendbar 的增量价格字段解码为普通 OHLCV 行。

    Args:
        trendbar: cTrader ProtoOATrendbar 对象。
        price_scale: cTrader Open API 固定价格缩放，默认 1/100000。

    Returns:
        含 UTC time/open/high/low/close/volume 的字典。

    Raises:
        ValueError: 价格缩放非法或 OHLC 关系不成立。
    """
    if price_scale <= 0:
        raise ValueError("price_scale 必须为正数")
    low = float(trendbar.low) / price_scale
    open_ = (float(trendbar.low) + float(trendbar.deltaOpen)) / price_scale
    close = (float(trendbar.low) + float(trendbar.deltaClose)) / price_scale
    high = (float(trendbar.low) + float(trendbar.deltaHigh)) / price_scale
    timestamp = datetime.fromtimestamp(int(trendbar.utcTimestampInMinutes) * 60, tz=timezone.utc)
    row = {
        "time": timestamp,
        "open": open_,
        "high": high,
        "low": low,
        "close": close,
        "volume": float(trendbar.volume),
    }
    if high < max(open_, close, low) or low > min(open_, close, high):
        raise ValueError(f"{timestamp.isoformat()} 的 Open API OHLC 关系非法")
    return row


def _require_success(message: Any) -> Any:
    """检查 Open API 响应是否为错误消息，成功时原样返回。

    Args:
        message: Protobuf.extract 得到的响应对象。

    Returns:
        成功响应对象。

    Raises:
        RuntimeError: 服务端返回 ProtoErrorRes 或 ProtoOAErrorRes。
    """
    name = message.__class__.__name__
    if name in {"ProtoErrorRes", "ProtoOAErrorRes"}:
        error_code = getattr(message, "errorCode", "UNKNOWN")
        description = getattr(message, "description", "")
        raise RuntimeError(f"cTrader Open API 错误 {error_code}: {description}")
    return message


class OpenApiSession:
    """封装 cTrader Open API 的应用认证、账户认证与历史 K 线请求。"""

    def __init__(self, credentials: OpenApiCredentials):
        """保存连接配置；实际连接在 connect() 中建立。

        Args:
            credentials: 已加载的应用、账户和 token 配置。
        """
        self.credentials = credentials
        self._sdk = _sdk_modules()
        endpoints = self._sdk["EndPoints"]
        host = endpoints.PROTOBUF_LIVE_HOST if credentials.host == "live" else endpoints.PROTOBUF_DEMO_HOST
        self._client = self._sdk["Client"](host, endpoints.PROTOBUF_PORT, self._sdk["TcpProtocol"])
        self._client.startService()

    @property
    def _defer(self):
        """返回 Twisted defer 模块，调用方通过它在同一事件循环内组合异步请求。"""
        return self._sdk["defer"]

    def _send(self, request: Any, timeout: int = 30):
        """发送请求并把底层 ProtoMessage 解包为具体响应类型。"""
        deferred = self._client.send(request, responseTimeoutInSeconds=timeout)
        deferred.addCallback(self._sdk["Protobuf"].extract)
        deferred.addCallback(_require_success)
        return deferred

    def connect(self):
        """执行应用级认证并返回 Twisted Deferred。"""
        req = self._sdk["ProtoOAApplicationAuthReq"]()
        req.clientId = self.credentials.client_id
        req.clientSecret = self.credentials.client_secret
        return self._send(req)

    def list_accounts(self):
        """使用 access token 拉取当前授权账号列表。"""
        req = self._sdk["ProtoOAGetAccountListByAccessTokenReq"]()
        req.accessToken = self.credentials.access_token or ""
        return self._send(req)

    def authenticate_account(self, account_id: int):
        """对指定 ctidTraderAccountId 执行账户认证。"""
        req = self._sdk["ProtoOAAccountAuthReq"]()
        req.ctidTraderAccountId = int(account_id)
        req.accessToken = self.credentials.access_token or ""
        return self._send(req)

    def list_symbols(self, account_id: int):
        """拉取指定账号可用品种列表。"""
        req = self._sdk["ProtoOASymbolsListReq"]()
        req.ctidTraderAccountId = int(account_id)
        req.includeArchivedSymbols = False
        return self._send(req)

    def get_trendbars(self, account_id: int, symbol_id: int, start: datetime, end: datetime):
        """按时间块请求 M5 trendbars，逐块返回解码后的普通字典列表。

        Args:
            account_id: 已认证账号 ID。
            symbol_id: cTrader 品种 ID。
            start: UTC 起始时间（含）。
            end: UTC 结束时间（含）。

        Returns:
            Twisted Deferred；最终值为按时间升序去重后的行列表。
        """
        if start.tzinfo is None or end.tzinfo is None:
            raise ValueError("start/end 必须带时区")
        start = start.astimezone(timezone.utc)
        end = end.astimezone(timezone.utc)
        state = {"rows": [], "cursor": start}

        def request_chunk():
            """请求当前时间块，并在响应后决定是否继续下一页。"""
            cursor = state["cursor"]
            chunk_end = min(cursor + timedelta(days=MAX_CHUNK_DAYS), end)
            req = self._sdk["ProtoOAGetTrendbarsReq"]()
            req.ctidTraderAccountId = int(account_id)
            req.symbolId = int(symbol_id)
            req.period = self._sdk["ProtoOATrendbarPeriod"].M5
            req.fromTimestamp = int(cursor.timestamp() * 1000)
            req.toTimestamp = int(chunk_end.timestamp() * 1000)
            deferred = self._send(req, timeout=60)
            deferred.addCallback(lambda response: on_response(response, chunk_end))
            return deferred

        def on_response(response, chunk_end):
            """累计当前页并递归请求下一页，避免阻塞 Twisted 事件循环。"""
            if bool(getattr(response, "hasMore", False)):
                raise RuntimeError(f"时间块 {chunk_end.isoformat()} 返回 hasMore=true，分页窗口过大")
            state["rows"].extend(decode_trendbar(item) for item in response.trendbar)
            state["cursor"] = chunk_end + timedelta(milliseconds=1)
            if state["cursor"] <= end:
                return request_chunk()
            deduped = {row["time"]: row for row in state["rows"]}
            return [deduped[key] for key in sorted(deduped)]

        return request_chunk()

    def close(self):
        """停止 Twisted 客户端服务；重复调用保持安全。"""
        try:
            self._client.stopService()
        except Exception:
            pass


def create_auth(credentials: OpenApiCredentials):
    """创建 cTrader OAuth 客户端，用于生成授权 URL、换码和刷新 token。

    Args:
        credentials: 应用凭据与 redirect URI。

    Returns:
        ctrader_open_api.Auth 实例。
    """
    sdk = _sdk_modules()
    return sdk["Auth"](credentials.client_id, credentials.client_secret, credentials.redirect_uri)

def refresh_access_token(credentials: OpenApiCredentials) -> OpenApiCredentials:
    """使用 refresh token 换取新的 access token 并保存到凭据管理器。

    Args:
        credentials: 当前凭据。

    Returns:
        带新 access token 的凭据对象。

    Raises:
        RuntimeError: 没有 refresh token 或刷新失败。
    """
    if not credentials.refresh_token:
        raise RuntimeError("没有 refresh token，无法刷新 access token")
    sdk = _sdk_modules()
    auth = sdk["Auth"](credentials.client_id, credentials.client_secret, credentials.redirect_uri)
    token = auth.refreshToken(credentials.refresh_token)
    if not token.get("accessToken") and not token.get("access_token"):
        raise RuntimeError(f"刷新 token 失败: {token.get('error') or token.get('error_description') or '未知错误'}")
    save_token_response(token)
    return load_credentials(require_access_token=True)


def ensure_access_token(credentials: OpenApiCredentials) -> OpenApiCredentials:
    """确保拿到未过期的 access token，必要时使用 refresh token 更新。

    Args:
        credentials: 当前凭据。

    Returns:
        可用于账户认证的凭据。

    Raises:
        RuntimeError: 缺少 token 或刷新失败。
    """
    if credentials.access_token and (
        not credentials.token_expires_at or credentials.token_expires_at > int(time.time())
    ):
        return credentials
    if credentials.refresh_token:
        return refresh_access_token(credentials)
    raise RuntimeError("缺少有效 access token，请先完成 OAuth 授权")


def write_m5_csv(rows: list[dict[str, Any]], output: str | Path, expected_symbol: str) -> Path:
    """校验并写出固定列顺序的 UTC M5 CSV。

    Args:
        rows: Open API trendbar 解码行。
        output: 目标 CSV 路径。
        expected_symbol: 写入审计元数据的品种名。

    Returns:
        输出路径。

    Raises:
        ValueError: 无数据、数值非法、时间重复或 OHLC 关系失败。
    """
    import csv
    import math
    from datetime import timezone as _timezone

    if not rows:
        raise ValueError("Open API 未返回任何 M5 K 线")

    normalized: dict[datetime, dict[str, Any]] = {}
    for row in rows:
        timestamp = row.get("time")
        if not isinstance(timestamp, datetime) or timestamp.tzinfo is None:
            raise ValueError("Open API 行缺少带时区的 time")
        timestamp = timestamp.astimezone(_timezone.utc)
        values = [row.get(name) for name in ("open", "high", "low", "close", "volume")]
        if not all(isinstance(value, (int, float)) and math.isfinite(float(value)) for value in values):
            raise ValueError(f"{timestamp.isoformat()} 存在 NaN/无穷值")
        open_, high, low, close, volume = (float(value) for value in values)
        if min(open_, high, low, close) <= 0 or volume < 0:
            raise ValueError(f"{timestamp.isoformat()} 价格必须为正且 volume 不得为负")
        if high < max(open_, close, low) or low > min(open_, close, high):
            raise ValueError(f"{timestamp.isoformat()} 的 OHLC 关系非法")
        normalized[timestamp] = {
            "time": timestamp,
            "open": open_,
            "high": high,
            "low": low,
            "close": close,
            "volume": volume,
        }

    path = Path(output)
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=["time", "open", "high", "low", "close", "volume"], lineterminator="\n")
        writer.writeheader()
        for timestamp in sorted(normalized):
            row = normalized[timestamp].copy()
            row["time"] = timestamp.strftime("%Y-%m-%dT%H:%M:%SZ")
            writer.writerow(row)
    print(f"已写入 {len(normalized)} 根 {expected_symbol} M5 K 线: {path}")
    return path
