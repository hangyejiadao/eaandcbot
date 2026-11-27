# -*- coding: utf-8 -*-
"""
EA 订单通道(应用服务,对应 .NET 版 EaOrderClient):
经 EA WebSocket 通道发送请求并等待应答;会改变交易状态的请求先过
MT5 账号对账闸门(闸门原因由注入的 block_reason_provider 给出,
无档案/对账一致时返回 None)。通道本身是基础设施(EaWsClient),
本服务只做编排与错误翻译。
"""

from __future__ import annotations

from ..domain import ea_protocol as proto
from .errors import ServiceError


class EaOrderService:
    def __init__(self, channel, block_reason_provider):
        """channel:具备 send_request(request) 的 EA 通道(基础设施)。
        block_reason_provider:无参可调用,返回拦截原因或 None。"""
        self._channel = channel
        self._block_reason = block_reason_provider

    def send(self, request: str) -> str:
        if proto.is_mutating_request(request):
            reason = self._block_reason()
            if reason:
                raise ServiceError(reason, 409)
        try:
            return self._channel.send_request(request)
        except TimeoutError as e:
            raise ServiceError(str(e), 504)
        except RuntimeError as e:
            raise ServiceError(str(e), 503)
