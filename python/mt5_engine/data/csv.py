from __future__ import annotations
import csv
from datetime import datetime, timezone
from pathlib import Path
from ..models import Bar, Tick

class CsvDataFeed:
    def __init__(self, root: str | Path): self.root = Path(root); self._bars: dict[tuple[str,str], list[Bar]] = {}
    def load_bars(self, symbol: str, timeframe: str, path: str | Path) -> list[Bar]:
        rows=[]
        with Path(path).open("r", encoding="utf-8-sig", newline="") as f:
            for r in csv.DictReader(f):
                t=datetime.fromisoformat(r["time"].replace("Z", "+00:00")); t=t if t.tzinfo else t.replace(tzinfo=timezone.utc)
                rows.append(Bar(t,symbol,timeframe,float(r["open"]),float(r["high"]),float(r["low"]),float(r["close"]),float(r.get("volume",0) or 0),float(r.get("spread",0) or 0)))
        rows.sort(key=lambda x:x.time); self._bars[(symbol,timeframe)]=rows; return rows
    def history(self, symbol, timeframe, count): return self._bars.get((symbol,timeframe), [])[-count:]
    def latest_bar(self, symbol, timeframe):
        rows=self._bars.get((symbol,timeframe), []); return rows[-1] if rows else None
    def iter_bars(self, symbol, timeframe, start=None, end=None):
        for b in self._bars.get((symbol,timeframe), []):
            if start and b.time < start: continue
            if end and b.time > end: continue
            yield b

    def load_mt5_bars(self, symbol: str, timeframe: str, count: int = 5000) -> list[Bar]:
        """Load bars from the running MT5 terminal and cache them like CSV bars."""
        try:
            import MetaTrader5 as mt5
        except ImportError as exc:
            raise RuntimeError("MT5 数据源需要安装 MetaTrader5：pip install MetaTrader5") from exc
        requested_symbol = symbol
        if not mt5.initialize():
            raise RuntimeError(f"MT5 初始化失败: {mt5.last_error()}")
        info = mt5.symbol_info(symbol)
        if info is None:
            symbols = mt5.symbols_get() or []
            wanted = symbol.upper()
            matches = [s.name for s in symbols if s.name.upper() == wanted or s.name.upper().startswith(wanted)]
            if not matches:
                raise RuntimeError(f"MT5 找不到品种 {symbol}。请在 MT5 市场报价中显示该品种，或填写经纪商实际名称（例如 EURUSDm）")
            symbol = matches[0]
            info = mt5.symbol_info(symbol)
        if not mt5.symbol_select(symbol, True):
            raise RuntimeError(f"MT5 无法选择品种 {symbol}: {mt5.last_error()}")
        tf = getattr(mt5, f"TIMEFRAME_{timeframe}", None)
        if tf is None:
            raise ValueError(f"MT5 不支持周期: {timeframe}")
        rows = mt5.copy_rates_from_pos(symbol, tf, 0, int(count))
        if rows is None:
            raise RuntimeError(f"读取 {symbol} {timeframe} K线失败: {mt5.last_error()}。请确认 MT5 已登录、品种已显示，并在图表中加载过历史数据")
        bars = [Bar(datetime.fromtimestamp(float(r["time"]), timezone.utc), symbol, timeframe, float(r["open"]), float(r["high"]), float(r["low"]), float(r["close"]), float(r["tick_volume"]), float(r["spread"])) for r in rows]
        bars.sort(key=lambda x: x.time); self._bars[(symbol, timeframe)] = bars; self._bars[(requested_symbol, timeframe)] = bars; return bars
