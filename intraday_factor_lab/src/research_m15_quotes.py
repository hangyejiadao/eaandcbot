"""Frozen XAUUSD M15 experiment. Read the snapshot, never connect to a trading account."""
import argparse
import hashlib
import json
from pathlib import Path
import numpy as np
import pandas as pd

ROOT = Path(__file__).resolve().parents[1]
SNAP = ROOT / 'data' / 'decode_xau_m15_20261117.npz'
OUT = ROOT / 'output' / 'm15_quotes_20261117'
STEP, FEE_SLIP = 900, .17  # $/oz: .07 round-trip commission + .05 slippage on each leg
NAMES = ['sweep8', 'channel12', 'vwap_fade16', 'trend_pullback', 'shock_fade', 'squeeze4']
PERIODS = ['train', 'validation', 'holdout']


def features(g):
    o, h, l, c, v = (g[k] for k in ['open', 'high', 'low', 'close', 'tick_volume'])
    # Reset all lookbacks at a date boundary or a missing 15-minute bar (caller).
    r = h-l
    tr = pd.concat([r, (h-c.shift()).abs(), (l-c.shift()).abs()], axis=1).max(axis=1)
    atr = tr.rolling(16).mean().shift(); loc = (c-l)/r.replace(0, np.nan)
    hi = lambda k: h.rolling(k).max().shift()
    lo = lambda k: l.rolling(k).min().shift()
    def side(b, s):
        return b.astype(int)-s.astype(int)
    f = pd.DataFrame(index=g.index)
    f['sweep8'] = side((l<lo(8)) & (h<=hi(8)) & (c>lo(8)) & (loc>=.65),
                       (h>hi(8)) & (l>=lo(8)) & (c<hi(8)) & (loc<=.35))
    f['channel12'] = side(c>hi(12), c<lo(12))
    twap = (((h+l+c)/3*v).rolling(16).sum()/v.rolling(16).sum().replace(0, np.nan)).shift()
    f['vwap_fade16'] = side((c<twap-1.5*atr) & (c>o), (c>twap+1.5*atr) & (c<o))
    ma = c.rolling(5).mean().shift(); trend = c.shift()-c.shift(13)
    f['trend_pullback'] = side((trend>=1.5*atr) & (l<=ma) & (c>ma) & (c>o),
                              (trend<=-1.5*atr) & (h>=ma) & (c<ma) & (c<o))
    busy = v>=1.5*v.rolling(16).median().shift()
    f['shock_fade'] = side(busy & (o-c>=1.25*atr), busy & (c-o>=1.25*atr))
    squeeze = r.rolling(4).mean().shift() < .8*r.rolling(16).mean().shift()
    f['squeeze4'] = side(squeeze & (c>hi(4)), squeeze & (c<lo(4)))
    # Four recent completed ranges versus the preceding, disjoint 16 ranges.
    f['activity'] = r.rolling(4).mean()/r.rolling(16).median().shift(4).replace(0, np.nan)
    return f


def segment(t):
    return ((t.diff() != STEP) | (t.floordiv(86400) != t.shift().floordiv(86400))).cumsum()


def panel():
    with np.load(SNAP) as z:
        d = pd.DataFrame(z['rates']); t = d.time.to_numpy(); hist = t < 1735689600
        bid = np.where(hist, d.open, z['bid']); ask = np.where(hist, d.open+.25, z['ask'])
        delay = np.where(hist, 1., z['delay'])
    d['period'] = np.where(hist, 'train', np.where(t < 1767225600, 'validation', 'holdout'))
    # Adding an integer timestamp avoids local-time and DST conversions.
    d['dt'] = pd.to_datetime(t, unit='s'); d['bid'], d['ask'], d['delay'] = bid, ask, delay
    fs = pd.concat([features(g) for _, g in d.groupby(segment(d.time), sort=False)])
    return d.join(fs)


def executions(d, hold):
    t, b, a, lag = (d[k].to_numpy() for k in ('time','bid','ask','delay'))
    i = np.arange(len(t)); entry = np.minimum(i+1,len(t)-1); sec = t[entry]%86400
    ok = (t[entry]==t+STEP) & (sec>=3*3600) & (sec<21*3600) & np.isfinite(b[entry]) & (lag[entry]<=10.)
    quoted = i[np.isfinite(b) & np.isfinite(a)]
    pos = np.searchsorted(t[quoted], t[entry]+hold*STEP)
    ext = quoted[np.minimum(pos,len(quoted)-1)]
    # Do not silently discard early closes, gaps or adverse moves; use the next quote.
    if np.any(ok & ((pos >= len(quoted)) | (d.period.to_numpy()[ext] != d.period.to_numpy()[entry]))):
        raise ValueError('Unliquidated position or split-crossing label; inspect dataset boundaries')
    return entry, ext, ok


def trades(d, name, hold, ex):
    e, x, ok = ex; sig = d[name].to_numpy(); idx = np.flatnonzero(ok & (sig!=0)); take = []; flat = -1
    for i in idx:
        if e[i] >= flat:
            take.append(i); flat = x[i]
    i = np.asarray(take, dtype=int); e, x, s = e[i], x[i], sig[i]
    b,a,t = (d[k].to_numpy() for k in ['bid','ask','time']); mid=(a+b)/2
    gross=s*(mid[x]-mid[e]); quoted=np.where(s>0,b[x]-a[e],b[e]-a[x]); net=quoted-FEE_SLIP
    return pd.DataFrame(dict(factor=name, minutes=hold*15, period=d.period.to_numpy()[e],
                       time=d.dt.to_numpy()[e], exit=d.dt.to_numpy()[x], side=s, gross=gross,
                       all_cost=gross-net, net=net, bps=1e4*net/mid[e], overnight=t[e]//86400!=t[x]//86400,
                       late=(t[x]-t[e]>hold*STEP) | (d.delay.to_numpy()[x]>10)))


def stats(g):
    v = g.net; agg = g.groupby(g.time.dt.to_period('W-SUN')).net.agg(['sum','size'])
    rng=np.random.default_rng(71); ix=rng.integers(0,len(agg),size=(3000,len(agg)))
    ci=np.quantile(agg['sum'].to_numpy()[ix].sum(axis=1)/agg['size'].to_numpy()[ix].sum(axis=1),[.025,.975])
    return dict(n=len(g), mean_net=v.mean(), mean_bps=g.bps.mean(), gross=g.gross.mean(),
                cost=g.all_cost.mean(), stress_net=v.mean()-.20, win=(v>0).mean(),
                long_n=(g.side>0).sum(), long_net=v[g.side>0].mean(),short_net=v[g.side<0].mean(),
                lo95=ci[0], hi95=ci[1], pf=v[v>0].sum()/-v[v<0].sum(),
                late=g.late.sum(), overnight=g.overnight.sum())


def activity(d, ex):
    e, x, ok = ex; mid=((d.bid+d.ask)/2).to_numpy(); a=d.activity.to_numpy()
    # Fixed 30-minute grid prevents overlapping labels; only exact 30-minute endpoints.
    ok = ok & (d.time.to_numpy()[e]%1800==0) & np.isfinite(a) & (d.time.to_numpy()[x]-d.time.to_numpy()[e]==1800) & (d.delay.to_numpy()[x]<=10)
    dt=d.dt.iloc[e[ok]].reset_index(drop=True); y=1e4*np.abs(mid[x[ok]]/mid[e[ok]]-1)
    g=pd.DataFrame(dict(period=d.period.to_numpy()[e[ok]], cell=dt.dt.strftime('%Y-%m-%H'),
                        wk=dt.dt.to_period('W-SUN').astype(str), active=a[ok]>=1.5,y=y))
    result={}
    for period,p in g.groupby('period'):
        # Weight quiet observations to the active observations' month/hour mix.
        def estimate(weights):
            q=base.mul(weights,axis=0).groupby(level='cell').sum()
            q=q[(q.hn>=5)&(q.cn>=5)]; nh=q.hn.sum()
            high=q.hs.sum()/nh; control=(q.cs/q.cn*q.hn).sum()/nh
            return high, control, high/control, int(nh), int(q.cn.sum())
        base=p.assign(hn=p.active.astype(int),cn=(~p.active).astype(int),hs=p.y*p.active,cs=p.y*~p.active).groupby(['wk','cell'])[['hn','cn','hs','cs']].sum()
        hi,ctrl,ratio,nh,nc=estimate(np.ones(len(base)))
        # Resample weeks and refit matched control averages for each draw.
        weeks,codes=np.unique(base.index.get_level_values('wk'),return_inverse=True)
        rng=np.random.default_rng(97); sims=[]
        for w in rng.multinomial(len(weeks),np.full(len(weeks),1/len(weeks)),size=500):
            sims.append(estimate(w[codes])[2])
        result[period]=dict(active_n=nh,control_n=nc,active_bps=hi,control_bps=ctrl,ratio=ratio,
                            ci95=np.quantile(sims,[.025,.975]).tolist())
    return result


def main():
    parser=argparse.ArgumentParser(description=__doc__); parser.add_argument('--holdout',action='store_true'); args=parser.parse_args()
    d=panel(); OUT.mkdir(parents=True, exist_ok=True)
    if not args.holdout:
        d=d[d.period!='holdout'].copy()
    ex={h:executions(d,h) for h in (2,4)}
    alltr=pd.concat([trades(d,n,h,ex[h]) for n in NAMES for h in (2,4)],ignore_index=True)
    table=pd.DataFrame([dict(factor=n,minutes=h,period=p,**stats(g)) for (n,h,p),g in alltr.groupby(['factor','minutes','period'])])
    by=table.pivot(index=['factor','minutes'],columns='period',values=['n','mean_bps'])
    valid=(by['n']['train']>=100)&(by['n']['validation']>=60)&(by['mean_bps']['train']>0)&(by['mean_bps']['validation']>0)
    ranked=by['mean_bps'].loc[valid,['train','validation']].min(axis=1).sort_values(ascending=False)
    lock=dict(snapshot_sha256=hashlib.sha256(SNAP.read_bytes()).hexdigest(), trials=len(by),
              passed=[[n,int(h)] for n,h in ranked.index], selected=None if ranked.empty else [ranked.index[0][0],int(ranked.index[0][1])])
    lockfile=OUT/'selection.json'
    if args.holdout:
        if not lockfile.exists() or json.loads(lockfile.read_text())!=lock:
            raise ValueError('Run training/validation first and verify frozen selection')
    elif lockfile.exists() and json.loads(lockfile.read_text())!=lock:
        raise ValueError('Refusing to overwrite an incompatible selection')
    else:
        lockfile.write_text(json.dumps(lock,indent=2),encoding='utf-8')
    label='all' if args.holdout else 'discovery'
    table.to_csv(OUT/f'{label}_scores.csv',index=False); alltr.to_csv(OUT/f'{label}_trades.csv.gz',index=False,compression={'method':'gzip','mtime':0})
    vol=activity(d,ex[2]); (OUT/f'{label}_activity.json').write_text(json.dumps(vol,indent=2),encoding='utf-8')
    print(json.dumps(lock)); print(table.pivot(index=['factor','minutes'],columns='period',values='mean_net').round(3)); print(json.dumps(vol))


if __name__=='__main__':
    main()
