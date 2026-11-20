"""Check the frozen H2 volatility rule on an existing XAUUSDm H1 bid-price export."""
import hashlib
import json
import numpy as np
import pandas as pd
import research_long_intraday as lab

SOURCE=lab.ROOT.parent/'gold_factor_lab/data/XAUUSDm_H1.csv'


def aggregate(h1):
    if h1.time.duplicated().any() or not h1.time.is_monotonic_increasing:
        raise ValueError('Unsorted or duplicate hourly bars')
    if not h1.time.dt.minute.eq(0).all() or not h1.time.dt.second.eq(0).all():
        raise ValueError('Unexpected hourly timestamps')
    d=h1.groupby(h1.time.dt.floor('2h')).agg(open=('open','first'),high=('high','max'),low=('low','min'),
                                          close=('close','last'),n=('close','size'))
    d=d[d.n==2].reset_index(); d['time']=(d.time-pd.Timestamp('1970-01-01'))//pd.Timedelta(seconds=1)
    # Pure volatility study: measure changes in bid open prices, do not simulate fills.
    return d.assign(bid=d.open,ask=d.open,lag=1.)


def main():
    h1=pd.read_csv(SOURCE,parse_dates=['time']); h1=h1[(h1.time>='2021-01-01')&(h1.time<'2026-11-17')]
    d=aggregate(h1); rows=[]
    for hours in (2,4):
        g=lab.samples(d,hours); g['stage']=np.where(g.year<=2022,'2021-2022','2023-2026'); rows.extend(dict(hours=hours,**v) for v in lab.volatility(g))
    out=pd.DataFrame(rows); out.to_csv(lab.OUT/'xauusdm_activity.csv',index=False)
    meta=dict(source_sha256=hashlib.sha256(SOURCE.read_bytes()).hexdigest(),h1=len(h1),complete_h2=len(d),first=str(h1.time.min()),last=str(h1.time.max()))
    (lab.OUT/'xauusdm_source.json').write_text(json.dumps(meta,indent=2)); print(meta); print(out.round(3).to_string(index=False))


if __name__=='__main__':
    main()
