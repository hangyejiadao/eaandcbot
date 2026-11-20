"""Read-only MT5 snapshot: closed M15 bars and first bid/ask >=1s into each M15 slot."""
from datetime import datetime, timezone
from pathlib import Path
import argparse
import numpy as np
import MetaTrader5 as mt5

ROOT = Path(__file__).resolve().parents[1]
SNAP = ROOT / 'data' / 'decode_xau_m15_20261117.npz'
START, TICKS, END = (int(datetime(y, m, d, tzinfo=timezone.utc).timestamp())
                     for y, m, d in [(2023, 1, 1), (2025, 1, 1), (2026, 11, 18)])
STEP = 900


def collect(terminal):
    if SNAP.exists():
        raise FileExistsError(f'Frozen snapshot already exists: {SNAP}')
    if not mt5.initialize(path=str(terminal), timeout=15000):
        raise RuntimeError(mt5.last_error())
    try:
        info = mt5.symbol_info('XAUUSD')
        if mt5.account_info().server != 'DecodeGlobal-Server' or info.chart_mode != 0 or info.point != .01:
            raise ValueError('Expected DecodeGlobal-Server, XAUUSD bid bars, point=0.01')
        rates = mt5.copy_rates_from('XAUUSD', mt5.TIMEFRAME_M15,
                                    datetime.fromtimestamp(END - 1, timezone.utc), 94500)
        if rates is not None:
            rates = rates[(rates['time'] >= START) & (rates['time'] < END)]
        if rates is None or len(rates) < 85000:
            raise ValueError(f'Incomplete history: {mt5.last_error()}')
        t = rates['time']; assert t[0] < START + 7*86400 and END-86400 < t[-1] < END
        assert np.all(np.diff(t) > 0) and np.all(t % STEP == 0)
        days = np.unique(t[t >= TICKS] // 86400)
        bid, ask, delay = (np.full(len(t), np.nan) for _ in range(3))
        for k, day in enumerate(days):
            begin = int(day * 86400)
            ticks = mt5.copy_ticks_range('XAUUSD', begin, begin+86399, mt5.COPY_TICKS_ALL)
            if ticks is None:
                raise RuntimeError(f'tick history failed for {day}: {mt5.last_error()}')
            if not len(ticks):
                continue
            good = (ticks['bid'] > 0) & (ticks['ask'] >= ticks['bid'])
            ticks = ticks[good]; ms = ticks['time_msc']
            if not len(ms):
                continue
            assert np.all(np.diff(ms) >= 0)
            ix = np.arange(np.searchsorted(t, begin), np.searchsorted(t, begin+86400))
            pos = np.searchsorted(ms, t[ix]*1000 + 1000)
            ix, pos = ix[pos < len(ms)], pos[pos < len(ms)]
            lag = ms[pos] - t[ix]*1000
            inside = lag < STEP*1000
            ix, pos = ix[inside], pos[inside]
            bid[ix], ask[ix], delay[ix] = ticks['bid'][pos], ticks['ask'][pos], lag[inside]/1000
            if (k+1) % 100 == 0:
                print(f'{k+1}/{len(days)} quote days', flush=True)
        mask = (t >= TICKS) & ((t % 86400) >= 3*3600) & ((t % 86400) < 22*3600)
        if np.isfinite(bid[mask]).mean() < .98:
            raise ValueError('Insufficient quote coverage during research hours')
        SNAP.parent.mkdir(exist_ok=True)
        np.savez_compressed(SNAP, rates=rates, bid=bid, ask=ask, delay=delay, point=info.point,
                            server=mt5.account_info().server, symbol=info.name)
        print(SNAP, len(t), len(days), 'quote coverage', np.isfinite(bid[mask]).mean())
    finally:
        mt5.shutdown()


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--terminal', default=r'D:\mt5\terminal64.exe')
    collect(p.parse_args().terminal)
