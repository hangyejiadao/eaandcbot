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
