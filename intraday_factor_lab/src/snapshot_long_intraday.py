"""Freeze read-only DecodeGlobal H2 history and the additional pre-2023 M15 history."""
from datetime import datetime, timezone
from pathlib import Path
import numpy as np
import MetaTrader5 as mt5

ROOT = Path(__file__).resolve().parents[1]
SNAP = ROOT / 'data' / 'decode_xau_long_20261117.npz'


def collect():
    if SNAP.exists():
        raise FileExistsError(SNAP)
    if not mt5.initialize(path=r'D:\mt5\terminal64.exe', timeout=12000):
        raise RuntimeError(mt5.last_error())
    try:
        if mt5.account_info().server != 'DecodeGlobal-Server' or mt5.symbol_info('XAUUSD').chart_mode != 0:
            raise ValueError('Unexpected server or chart type')
        end = datetime(2026, 11, 17, 23, 59, tzinfo=timezone.utc)
        arrays = {}
        for key, tf, count, step in [('h2', mt5.TIMEFRAME_H2, 99000, 7200), ('m15', mt5.TIMEFRAME_M15, 99000, 900)]:
            a = mt5.copy_rates_from('XAUUSD', tf, end, count)
            if a is None or len(a) < 65000 or not np.all(np.diff(a['time']) > 0):
                raise ValueError((key, mt5.last_error()))
            if key == 'm15':
                a = a[a['time'] < 1672531200]
            if not len(a) or np.any(a['time'] % step) or np.any(a['low'] <= 0) or np.any(a['high'] < np.maximum(a['open'], a['close'])) or np.any(a['low'] > np.minimum(a['open'], a['close'])):
                raise ValueError(f'Bad OHLC/time in {key}')
            arrays[key] = a
            print(key, len(a), *(datetime.fromtimestamp(int(x), timezone.utc).date() for x in a['time'][[0,-1]]))
        if arrays['h2']['time'][0] > 1104537600 or arrays['h2']['time'][-1] < int(end.timestamp())-86400:
            raise ValueError('Required multi-decade coverage unavailable')
        np.savez_compressed(SNAP, **arrays)
    finally:
        mt5.shutdown()


if __name__ == '__main__':
    collect()
