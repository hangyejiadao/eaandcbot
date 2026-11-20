import unittest
import numpy as np
import pandas as pd
import research_m15_quotes as lab


class TestResearch(unittest.TestCase):
    def test_signals_use_only_closed_history(self):
        rng=np.random.default_rng(18); o=100+np.cumsum(rng.normal(0,.3,48)); c=o+rng.normal(0,.3,48)
        d=pd.DataFrame(dict(open=o, close=c, high=np.maximum(c,o)+.1, low=np.minimum(c,o)-.2, tick_volume=50+rng.integers(0,100,48)))
        pd.testing.assert_frame_equal(lab.features(d.iloc[:32]),lab.features(d).iloc[:32])
        self.assertTrue(lab.features(d).activity.iloc[:19].isna().all())
        r=d.high-d.low
        self.assertAlmostEqual(lab.features(d).activity.iloc[19],r.iloc[16:20].mean()/r.iloc[:16].median())

    def test_dates_and_gaps_reset(self):
        t=pd.Series([0,900,2700,86400-900,86400,86400+900]); self.assertEqual(lab.segment(t).tolist(),[1,1,2,3,4,4])

    def test_entries_exits_and_costs(self):
        start=1767225600+20*3600
        t=start+np.array([0,900,1800,2700,3600,4500,5400]); bid=np.arange(7,dtype=float)+100
        d=pd.DataFrame(dict(time=t,dt=pd.to_datetime(t,unit='s'),bid=bid,ask=bid+.2,delay=1.,period='holdout',test=[1,1,-1,1,0,0,0]))
        ex=lab.executions(d,2); g=lab.trades(d,'test',2,ex)
        self.assertEqual(g.side.tolist(),[1,-1]); self.assertEqual(g.time.tolist(),d.dt.iloc[[1,3]].tolist())
        np.testing.assert_allclose(g.net,[2-.2-.17,-2-.2-.17]); np.testing.assert_allclose(g.all_cost,.37)
        d.loc[3,['bid','ask']]=np.nan; d.loc[2,'delay']=11.
        e,x,ok=lab.executions(d,2); self.assertFalse(ok[1]); self.assertFalse(ok[2]); self.assertEqual(x[0],4)


if __name__=='__main__':
    unittest.main()
