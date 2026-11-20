"""Two-stage, long-history intraday research; all clock labels are broker bar time."""
import argparse
import hashlib
import json
from pathlib import Path
import numpy as np
import pandas as pd
import research_m15_quotes as original

ROOT = Path(__file__).resolve().parents[1]
SNAP = ROOT/'data/decode_xau_long_20261117.npz'
QUOTES = original.SNAP
OUT = ROOT/'output/long_intraday_20261117'
HOURS = [4, 8, 12, 16]
EVENTS = ['channel3', 'sweep3', 'shock_fade', 'trend_pullback']
STAGES = ['discovery', 'validation', 'new_test', 'seen_bars', 'seen_quotes']
BLOCK = 7200


def stage(year):
    return np.select([year<=2012, year<=2017, year<=2022, year<=2024], STAGES[:4], default=STAGES[4])


def load():
    with np.load(SNAP) as z:
        d=pd.DataFrame(z['h2'])
    t=d.time.to_numpy(); d['bid']=d.open; d['ask']=d.open+.25; d['lag']=1.
    with np.load(QUOTES) as z:
        q=pd.DataFrame(dict(time=z['rates']['time'],bid=z['bid'],ask=z['ask'],lag=z['delay'])).set_index('time')
        use=t>=1735689600
        d.loc[use,['bid','ask','lag']]=q.reindex(t[use]).to_numpy()
    return d


def signals(d):
    o,h,l,c = (d[k] for k in ['open','high','low','close']); r=h-l
    # Scale can cross sessions; price-pattern lookbacks require contiguous same-day bars.
    scale=r.rolling(12).median().shift().replace(0,np.nan); hi=h.shift().rolling(3).max(); lo=l.shift().rolling(3).min()
    loc=(c-l)/r.replace(0,np.nan); same=(d.time-d.time.shift(3)==3*BLOCK)&(d.time//86400==d.time.shift(3)//86400)
    def direction(up,down):
        return up.astype(int)-down.astype(int)
    f=pd.DataFrame(index=d.index)
    f['channel3']=direction(c>hi,c<lo).where(same,0)
    f['sweep3']=direction((l<lo)&(h<=hi)&(c>lo)&(loc>=.65),(h>hi)&(l>=lo)&(c<hi)&(loc<=.35)).where(same,0)
    f['shock_fade']=direction(o-c>=1.25*scale,c-o>=1.25*scale)
    ma=c.shift().rolling(3).mean(); trend=c.shift()-o.shift(3)
    f['trend_pullback']=direction((trend>=scale)&(l<=ma)&(c>ma)&(c>o),
                                  (trend<=-scale)&(h>=ma)&(c<ma)&(c<o)).where(same,0)
    f['activity']=r/scale
    return f


def samples(d, hours):
    f=signals(d); t,b,a,lag=(d[k].to_numpy() for k in ['time','bid','ask','lag']); mid=(a+b)/2
    e=np.flatnonzero(np.isin(t//3600%24,HOURS) & np.isfinite(mid) & (lag<=10) & (np.r_[False,np.diff(t)==BLOCK]))
    quoted=np.flatnonzero(np.isfinite(mid)); pos=np.searchsorted(t[quoted],t[e]+hours*3600)
    if np.any(pos>=len(quoted)):
        raise ValueError('Unobservable exit')
    x=quoted[pos]; dt=pd.DatetimeIndex(pd.to_datetime(t[e],unit='s')); dx=pd.DatetimeIndex(pd.to_datetime(t[x],unit='s'))
    g=f.iloc[e-1].reset_index(drop=True).copy(); g['time']=dt; g['exit']=dx; g['year']=dt.year; g['hour']=dt.hour
    g['stage']=stage(dt.year); g['entry_mid']=mid[e]; g['ret']=1e4*(mid[x]-mid[e])/mid[e]
    g['cost']=1e4*((a[e]-b[e]+a[x]-b[x])/2+.17)/mid[e]; g['extra']=1e4*.20/mid[e]
    g['late']=(t[x]!=t[e]+hours*3600)|(lag[x]>10); g['overnight']=dt.normalize()!=dx.normalize()
    if (g.stage!=stage(dx.year)).any():
        raise ValueError('Position crosses research boundary')
    return g


def clock_fit(g):
    d=g[g.stage=='discovery']; z=d.groupby('hour').ret.mean(); return {str(h):int(np.sign(z.loc[h]) or 1) for h in HOURS}


def rule_trades(g, name, signs):
    clock=name.startswith('clock_')
    if clock:
        h=int(name.split('_')[1]); s=np.where(g.hour==h,signs[str(h)],0)
    else:
        s=g[name].to_numpy()
    # Slots are four hours apart. In the rare case of a delayed exit, do not double-enter.
    keep=[]; flat=pd.Timestamp.min
    for i in np.flatnonzero(s):
        if g.time.iat[i]>=flat:
            keep.append(i); flat=g.exit.iat[i]
    a=g.iloc[keep].copy(); a['side']=s[keep]; a['gross']=a.ret*a.side; a['net']=a.gross-a.cost
    # Same side and one round trip in both arms. The reference is not an entry signal:
    # time rules use other clock slots in the same year, event rules use their year/hour.
    ctrl=g[g.hour!=h] if clock else g; keys=['year'] if clock else ['year','hour']
    means=ctrl.groupby(keys)[['ret','cost']].mean().rename(columns={'ret':'ref_ret','cost':'ref_cost'})
    a=a.join(means,on=keys); a['excess']=a.net-(a.side*a.ref_ret-a.ref_cost)
    return a


def summary(g):
    # Resample months in adjacent calendar-quarter blocks; don't treat individual trades as independent.
    q=g.groupby(g.time.dt.to_period('Q')).net.agg(['sum','count']); rng=np.random.default_rng(427)
    idx=rng.integers(len(q),size=(4000,len(q))); sim=q['sum'].to_numpy()[idx].sum(axis=1)/q['count'].to_numpy()[idx].sum(axis=1)
    return dict(n=len(g),net_bp=g.net.mean(),gross_bp=g.gross.mean(),cost_bp=g.cost.mean(),excess_bp=g.excess.mean(),
                stress_bp=(g.net-g.extra).mean(),ci_lo=np.quantile(sim,.025),ci_hi=np.quantile(sim,.975),
                win=(g.net>0).mean(),long_n=int((g.side==1).sum()),overnight=int(g.overnight.sum()),late=int(g.late.sum()),
                positive_years=int((g.groupby('year').net.mean()>0).sum()),years=g.year.nunique())


def volatility(g):
    p=g[np.isfinite(g.activity)&~g.late].copy(); p['month']=p.time.dt.to_period('M'); p['qtr']=p.time.dt.to_period('Q')
    p['active']=p.activity>=1.5; p['absret']=p.ret.abs(); rows=[]
    for st,b in p.groupby('stage'):
        cell=b.groupby(['qtr','month','hour','active']).absret.agg(['sum','size']).unstack('active').fillna(0)
        cell=cell[(cell['size'][True]>=5)&(cell['size'][False]>=5)]
        a=pd.DataFrame(dict(high=cell['sum'][True],low=cell['sum'][False]/cell['size'][False]*cell['size'][True],
                            n=cell['size'][True],nc=cell['size'][False])).groupby(level=0).sum()
        rng=np.random.default_rng(541); ix=rng.integers(len(a),size=(4000,len(a))); totals=a.sum()
        boot=a.high.to_numpy()[ix].sum(axis=1)/a.low.to_numpy()[ix].sum(axis=1)
        rows.append(dict(stage=st,n=int(totals.n),control_n=int(totals.nc),active_bp=totals.high/totals.n,control_bp=totals.low/totals.n,
                         ratio=totals.high/totals.low,lo=np.quantile(boot,.025),hi=np.quantile(boot,.975)))
    return rows


def old_m15():
    with np.load(SNAP) as z:
        d=pd.DataFrame(z['m15'])
    # Only new history, same activity formula/sampling/matching/bootstrap as in round one.
    d['period']='new_2022'; d['dt']=pd.to_datetime(d.time,unit='s'); d['bid']=d.open; d['ask']=d.open+.25; d['delay']=1.
    d=d.join(pd.concat([original.features(g)[['activity']] for _,g in d.groupby(original.segment(d.time),sort=False)]))
    return original.activity(d,original.executions(d,2))


def main():
    p=argparse.ArgumentParser(description=__doc__); p.add_argument('--test',action='store_true'); discover=not p.parse_args().test
    d=load(); OUT.mkdir(parents=True,exist_ok=True)
    if discover:
        d=d[d.time<1514764800].reset_index(drop=True) # through 2017 only
    names=[f'clock_{h:02}' for h in HOURS]+EVENTS; rows=[]; alltr=[]; vol=[]; sides={}
    for hold in [2,4]:
        g=samples(d,hold); sides[str(hold)]=clock_fit(g)
        for name in names:
            a=rule_trades(g,name,sides[str(hold)]); a['factor']=name; a['hours']=hold; alltr.append(a)
            for st,b in a.groupby('stage'):
                rows.append(dict(factor=name,hours=hold,stage=st,**summary(b)))
        vol.extend(dict(hours=hold,**v) for v in volatility(g))
    tbl=pd.DataFrame(rows); pivot=tbl.pivot(index=['factor','hours'],columns='stage'); good=pd.Series(True,index=pivot.index)
    for st,minimum in [('discovery',100),('validation',60)]:
        good &= (pivot['net_bp'][st]>0)&(pivot['excess_bp'][st]>0)&(pivot['n'][st]>=minimum)
    rank=pivot['net_bp'].loc[good,['discovery','validation']].min(axis=1).sort_values(ascending=False)
    lock=dict(data_sha256=hashlib.sha256(SNAP.read_bytes()).hexdigest(),quotes_sha256=hashlib.sha256(QUOTES.read_bytes()).hexdigest(),clock_sides=sides,
              eligible=[[n,int(h)] for n,h in rank.index],pick=None if rank.empty else [rank.index[0][0],int(rank.index[0][1])])
    lf=OUT/'lock.json'; label='fit' if discover else 'all'
    if lf.exists() and json.loads(lf.read_text())!=lock:
        raise ValueError('Data or locked selection changed')
    if not discover and not lf.exists():
        raise ValueError('Fit and lock selection first')
    if discover and not lf.exists():
        lf.write_text(json.dumps(lock,indent=2))
    else:
        assert lf.exists()
    tbl.to_csv(OUT/f'{label}_scores.csv',index=False); pd.DataFrame(vol).to_csv(OUT/f'{label}_activity.csv',index=False)
    if not discover:
        tape=pd.concat(alltr,ignore_index=True)
        tape[['time','exit','year','stage','factor','hours','side','gross','cost','net','extra','excess','late','overnight']].to_csv(OUT/'trades.csv.gz',index=False,compression={'method':'gzip','mtime':0})
        (OUT/'m15_new_2022.json').write_text(json.dumps(old_m15(),indent=2))
    print(json.dumps(lock)); print(tbl.pivot(index=['factor','hours'],columns='stage',values='net_bp').round(2)); print(pd.DataFrame(vol).round(3).to_string(index=False))


if __name__=='__main__':
    main()
