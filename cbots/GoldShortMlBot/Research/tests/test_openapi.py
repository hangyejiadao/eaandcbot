"""Open API trendbar 解码与 CSV 审计的离线单元测试。"""
from __future__ import annotations

from datetime import datetime, timezone
from pathlib import Path
import sys
from types import SimpleNamespace
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from gold_short_ml.data import load_m5_csv  # noqa: E402
from gold_short_ml.openapi import decode_trendbar, write_m5_csv  # noqa: E402


class OpenApiDecodeTests(unittest.TestCase):
    """验证不依赖网络和 token 的 core 转换逻辑。"""

    def test_decode_trendbar_uses_incremental_prices(self) -> None:
        """Open API 增量价格应恢复为普通 OHLC，且保留 UTC 时间。"""
        trendbar = SimpleNamespace(
            low=200_000_000,
            deltaOpen=1_000,
            deltaClose=2_000,
            deltaHigh=3_000,
            volume=120,
            utcTimestampInMinutes=29_000_000,
        )
        row = decode_trendbar(trendbar)
        self.assertEqual(row["open"], 2000.01)
        self.assertEqual(row["high"], 2000.03)
        self.assertEqual(row["low"], 2000.0)
        self.assertEqual(row["close"], 2000.02)
        self.assertEqual(row["volume"], 120.0)
        self.assertEqual(row["time"].tzinfo, timezone.utc)
        self.assertEqual(row["time"], datetime.fromtimestamp(29_000_000 * 60, tz=timezone.utc))

    def test_write_m5_csv_round_trip(self) -> None:
        """写出的 Open API CSV 必须能被训练入口重新读取并通过审计。"""
        rows = [
            {
                "time": datetime(2024, 1, 1, tzinfo=timezone.utc),
                "open": 2000.0,
                "high": 2001.0,
                "low": 1999.0,
                "close": 2000.5,
                "volume": 100.0,
            },
            {
                "time": datetime(2024, 1, 1, 0, 5, tzinfo=timezone.utc),
                "open": 2000.5,
                "high": 2002.0,
                "low": 2000.0,
                "close": 2001.5,
                "volume": 120.0,
            },
        ]
        with tempfile.TemporaryDirectory() as directory:
            output = Path(directory) / "GOLD_M5.csv"
            write_m5_csv(rows, output, "GOLD")
            loaded = load_m5_csv(output)
        self.assertEqual(len(loaded), 2)
        self.assertEqual(list(loaded.columns), ["time", "open", "high", "low", "close", "volume"])
        self.assertEqual(float(loaded.iloc[1]["close"]), 2001.5)


if __name__ == "__main__":
    unittest.main()
