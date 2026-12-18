# -*- coding: utf-8 -*-
"""
自检脚本(无 pytest 依赖,直接 python3 tests/test_openorders.py 运行)。
覆盖:指标口径、配置 JSON 往返、引擎触发、仓位计算、模拟器冒烟。
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from openorders.domain import indicators as ind
from openorders.domain.engine import Engine, compute_lots
from openorders.domain.models import PositionSet, StrategySummary
from openorders.simulator import run_simulation


def test_indicators():
    values = [float(i) for i in range(1, 101)]
    s = ind.sma(values, 10)
    assert s[9] == 5.5 and s[-1] == 95.5, s[-1]
    r = ind.rsi(values, 14)
    assert r[-1] == 100.0, r[-1]  # 单调上涨 RSI=100
    down = [float(200 - i) for i in range(100)]
    assert ind.rsi(down, 14)[-1] == 0.0
    main, sig = ind.macd(values, 12, 26, 9)
    assert main[-1] is not None and main[-1] > 0  # 上涨趋势主线为正
    print("indicators OK")


def test_models_roundtrip():
    src = Path(__file__).resolve().parent.parent / "examples" / "XAUUSDConfig.json"
    summary = StrategySummary.load(str(src))
    assert summary.stop_loss_point == 800 and summary.profit_point == 1500
    assert len(summary.strategies) == 2
    s1 = summary.strategies[0]
    assert s1.order_type == 1 and s1.macd_cross[0].fast == 12
    again = StrategySummary.from_dict(summary.to_dict())
    assert again.strategies[1].order_type == 2
    assert again.strategies[0].macd_cross[0].timeframe == 16388
    print("models roundtrip OK")


def _bars_from_closes(closes):
    return [{"time": i, "open": c, "high": c + 0.3, "low": c - 0.3, "close": c}
            for i, c in enumerate(closes)]


def test_engine_fires_on_cross():
    summary = StrategySummary.load(
        str(Path(__file__).resolve().parent.parent / "examples" / "XAUUSDConfig.json"))
    engine = Engine(summary)
    # 先涨、再跌、再涨:MACD 应先后出现死叉(策略2)与金叉(策略1)
    closes = [100.0 + 0.4 * i for i in range(60)] + \
             [123.6 - 0.8 * (i + 1) for i in range(40)] + \
             [92.4 + 0.8 * (i + 1) for i in range(40)]
    bars = _bars_from_closes(closes)
    fired = set()
    for end in range(40, len(bars) + 1):
        for sig in engine.evaluate({16388: bars[:end]}):
            fired.add(sig.strategy_id)
    assert 1 in fired, "MACD 金叉做多未触发"
    assert 2 in fired, "MACD 死叉做空未触发"
    # 平盘不应触发任何信号
    flat = _bars_from_closes([100.0] * 120)
    assert engine.evaluate({16388: flat}) == []
    print("engine OK")


def test_compute_lots():
    fixed = PositionSet(is_fixed=True, is_percentage=False, fixed_value=0.05)
    assert compute_lots(fixed, 10000.0, 8.0, 100.0) == 0.05
    pct = PositionSet(is_fixed=False, is_percentage=True, percentage_value=1)
    # 余额 10000,风险 1% = $100,止损距离 $8,合约 100 -> 100/(8*100)=0.125 -> 0.12
    assert compute_lots(pct, 10000.0, 8.0, 100.0) == 0.12
    print("compute_lots OK")


def test_simulator_smoke():
    summary = StrategySummary.load(
        str(Path(__file__).resolve().parent.parent / "examples" / "XAUUSDConfig.json"))
    closes = []
    price = 2000.0
    for i in range(600):
        price += 6.0 if (i // 50) % 2 == 0 else -6.0
        closes.append(price)
    bars = _bars_from_closes(closes)
    result = run_simulation(summary, bars, 10000.0, use_trailing=False)
    s = result.summary()
    assert s["trades"] > 0, "模拟未产生任何交易"
    result2 = run_simulation(summary, bars, 10000.0, use_trailing=True)
    assert result2.summary()["trades"] > 0
    print("simulator OK", s)


def test_order_record_pnl_matching():
    """订单记录开仓价/盈亏匹配:已平仓/持仓中/挂单中/失败/无匹配,
    以及同品种同手数连开两单不串单。"""
    from openorders.application.order_record_pnl import match_records

    offset = 3 * 3600  # 服务器 UTC+3
    base = 1_800_000_000  # 记录 CreatedUtc epoch

    def deal(pid, entry, type_, price, t, volume=0.1, profit=0.0,
             commission=0.0, swap=0.0, fee=0.0, symbol="XAUUSD"):
        return {"ticket": pid * 10 + entry, "order": pid,
                "position_id": pid, "symbol": symbol, "type": type_,
                "entry": entry, "volume": volume, "price": price,
                "profit": profit, "swap": swap,
                "commission": commission, "fee": fee,
                "time": t, "magic": 10, "comment": ""}

    records = [
        # 1: Sell 已平仓(开 3680 平 3670,0.1 手赚 100,佣金开仓侧 -7)
        {"id": 1, "created_epoch": base, "operation": "Sell",
         "symbol": "XAUUSD", "lot": 0.1, "pending_price": None,
         "ea_response": "开空单成功;SCREENSHOTPATH=C:/x.png"},
        # 2: Buy 持仓中
        {"id": 2, "created_epoch": base + 3600, "operation": "Buy",
         "symbol": "XAUUSD", "lot": 0.1, "pending_price": None,
         "ea_response": "开多单成功"},
        # 3: PendingSell 未成交挂单
        {"id": 3, "created_epoch": base + 7200,
         "operation": "PendingSell", "symbol": "XAUUSD", "lot": 0.1,
         "pending_price": 3698.0, "ea_response": "挂空单成功"},
        # 4: EA 失败
        {"id": 4, "created_epoch": base + 7300, "operation": "Sell",
         "symbol": "XAUUSD", "lot": 0.1, "pending_price": None,
         "ea_response": "开空单失败:10019"},
        # 5: 无对应成交
        {"id": 5, "created_epoch": base + 7400, "operation": "Sell",
         "symbol": "EURUSD", "lot": 0.1, "pending_price": None,
         "ea_response": "开空单成功"},
        # 6/7: 同品种同手数同方向连开两单,靠时间差分配不串单
        {"id": 6, "created_epoch": base + 10000, "operation": "Sell",
         "symbol": "XAUUSD", "lot": 0.1, "pending_price": None,
         "ea_response": "开空单成功"},
        {"id": 7, "created_epoch": base + 10600, "operation": "Sell",
         "symbol": "XAUUSD", "lot": 0.1, "pending_price": None,
         "ea_response": "开空单成功"},
    ]
    deals = [
        deal(101, 0, 1, 3680.0, base + offset - 60, commission=-7.0),
        deal(101, 1, 0, 3670.0, base + offset + 1800, profit=100.0,
             swap=-1.5),
        deal(102, 0, 0, 3671.0, base + 3600 + offset - 30),
        deal(106, 0, 1, 3690.0, base + 10000 + offset - 45),
        deal(106, 1, 0, 3695.0, base + 10000 + offset + 900,
             profit=-50.0),
        deal(107, 0, 1, 3685.0, base + 10600 + offset - 45),
        deal(107, 1, 0, 3680.0, base + 10600 + offset + 900,
             profit=50.0),
    ]
    positions = [{"ticket": 102, "symbol": "XAUUSD", "type": 0,
                  "volume": 0.1, "price_open": 3671.0,
                  "price_current": 3678.0, "sl": 3660.0, "tp": 0.0,
                  "profit": 70.0, "swap": -0.5,
                  "time": base + 3600 + offset - 30, "magic": 10,
                  "comment": ""}]
    orders = [{"ticket": 201, "symbol": "XAUUSD", "type": 5,
               "volume_initial": 0.1, "volume_current": 0.1,
               "price_open": 3698.0, "sl": 3720.0, "tp": 0.0,
               "time_setup": base + 7200 + offset - 20, "magic": 10,
               "comment": ""}]
    out = match_records(records, deals, positions, orders, offset, {})

    assert out[1]["status"] == "closed", out[1]
    assert out[1]["open_price"] == 3680.0
    assert out[1]["close_price"] == 3670.0
    assert out[1]["pnl"] == 91.5, out[1]  # 100 -1.5 swap -7 佣金
    assert out[2]["status"] == "open" and out[2]["open_price"] == 3671.0
    assert out[2]["pnl"] == 69.5, out[2]
    assert out[3]["status"] == "pending"
    assert out[3]["open_price"] == 3698.0 and out[3]["pnl"] is None
    assert out[4]["status"] == "failed" and out[4]["pnl"] is None
    assert out[5]["status"] == "unknown" and out[5]["open_price"] is None
    assert out[6]["position_id"] == 106 and out[6]["pnl"] == -50.0
    assert out[7]["position_id"] == 107 and out[7]["pnl"] == 50.0

    # 已存关联按 position_id 直取,不再靠时间窗
    out2 = match_records(records[:1], deals, positions, orders, offset,
                         {1: {"position_id": 101}})
    assert out2[1]["status"] == "closed" and out2[1]["pnl"] == 91.5
    print("order record pnl matching OK")


if __name__ == "__main__":
    test_indicators()
    test_models_roundtrip()
    test_engine_fires_on_cross()
    test_compute_lots()
    test_simulator_smoke()
    test_order_record_pnl_matching()
    print("ALL TESTS PASSED")
