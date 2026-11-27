# -*- coding: utf-8 -*-
"""应用层统一异常:携带建议的 HTTP 状态码,表现层据此映射为 HTTP 错误,
应用服务本身不依赖任何 Web 框架。"""

from __future__ import annotations


class ServiceError(Exception):
    def __init__(self, message: str, status: int = 400):
        super().__init__(message)
        self.message = message
        self.status = status
