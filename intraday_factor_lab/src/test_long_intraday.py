import unittest
import numpy as np
import pandas as pd
import research_long_intraday as lab
from crosscheck_long_activity import aggregate


class LongIntradayTest(unittest.TestCase):
    def bars(self):
        times=pd.date_range('2017-04-03',periods=35,freq='2h'); t=(times-pd.Timestamp('1970-01-01'))//pd.Timedelta(seconds=1)
        b=np.linspace(100,125,len(t)); return pd.DataFrame(dict(time=t,open=b,high=b+1,low=b-1,close=b+.5,bid=b,ask=b+.25,lag=1.))

    def test_causality_and_disjoint_scale(self):
        d=self.bars(); f=lab.signals(d); pd.testing.assert_frame_equal(lab.signals(d.iloc[:20]),f.iloc[:20]); self.assertTrue(f.activity.iloc[:12].isna().all())
        self.assertEqual(f.activity.iat[12],1.); d.loc[12,'high']+=2; self.assertEqual(lab.signals(d).activity.iat[12],2.)

    def test_quote_sides_and_clock(self):
        d=self.bars(); g=lab.samples(d,4); r=g.iloc[0]; self.assertEqual(r.hour,4); self.assertEqual(r.exit-r.time,pd.Timedelta(hours=4))
        i=d.index[d.time==(r.time-pd.Timestamp('1970-01-01')).total_seconds()][0]
        self.assertAlmostEqual((r.ret-r.cost)*r.entry_mid/1e4,d.bid.iat[i+2]-d.ask.iat[i]-.17)
        self.assertAlmostEqual((-r.ret-r.cost)*r.entry_mid/1e4,d.bid.iat[i]-d.ask.iat[i+2]-.17)
        d.loc[i,'lag']=20; self.assertNotIn(r.time,lab.samples(d,4).time.tolist())

    def test_lock_and_buckets(self):
        d=self.bars(); g=lab.samples(d,2); g['stage']='discovery'; signs=lab.clock_fit(g)
        b=g.copy(); b['stage']='validation'; b['ret']=-1e6; self.assertEqual(signs,lab.clock_fit(pd.concat([g,b])))
        self.assertEqual(lab.stage(np.array([2012,2013,2018,2023,2025])).tolist(),lab.STAGES)

    def test_requires_both_hourly_bars(self):
        d=pd.DataFrame(dict(time=pd.to_datetime(['2022-01-01 08:00','2022-01-01 09:00','2022-01-01 10:00']),open=[1,2,3],high=[3,4,5],low=[0,1,2],close=[2,3,4])); h=aggregate(d)
        self.assertEqual(len(h),1); self.assertEqual(h.iloc[0][['open','high','low','close']].tolist(),[1,4,0,3])


if __name__=='__main__':
    unittest.main()
