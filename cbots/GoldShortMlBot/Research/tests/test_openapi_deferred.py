"""Open API 分页 Deferred 的异步边界测试（无网络、无真实 token）。"""
from __future__ import annotations

from datetime import datetime, timezone
from pathlib import Path
import sys
from types import SimpleNamespace
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

try:
    from twisted.internet import defer  # type: ignore

    HAS_TWISTED = True
except ImportError:
    defer = None  # type: ignore
    HAS_TWISTED = False

from gold_short_ml.openapi import OpenApiSession  # noqa: E402


@unittest.skipUnless(HAS_TWISTED, "需要 Open API 专用 Twisted 环境")
class OpenApiDeferredTests(unittest.TestCase):
    """验证跨 7 天分页时 Deferred 链不会阻塞或丢失页。"""

    def test_get_trendbars_paginates_two_chunks(self) -> None:
        """8 天区间应产生两次请求，并按时间排序返回两根样本。"""
        session = object.__new__(OpenApiSession)
        calls: list[int] = []
        session._sdk = {
            "defer": defer,
            "ProtoOAGetTrendbarsReq": lambda: SimpleNamespace(),
            "ProtoOATrendbarPeriod": SimpleNamespace(M5=5),
        }

        def fake_send(req, timeout=30):
            calls.append(int(req.fromTimestamp))
            bar = SimpleNamespace(
                low=200_000_000,
                deltaOpen=0,
                deltaClose=1_000,
                deltaHigh=2_000,
                volume=10,
                utcTimestampInMinutes=req.fromTimestamp // 60_000,
            )
            return defer.succeed(SimpleNamespace(trendbar=[bar]))

        session._send = fake_send
        result = session.get_trendbars(
            1,
            2,
            datetime(2024, 1, 1, tzinfo=timezone.utc),
            datetime(2024, 1, 9, tzinfo=timezone.utc),
        ).result
        self.assertEqual(len(calls), 2)
        self.assertEqual(len(result), 2)
        self.assertLess(result[0]["time"], result[1]["time"])


if __name__ == "__main__":
    unittest.main()
