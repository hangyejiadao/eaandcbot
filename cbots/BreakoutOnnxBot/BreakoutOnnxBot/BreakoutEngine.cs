using System;
using System.Collections.Generic;

namespace BreakoutOnnxBot
{
    /// <summary>
    /// 突破引擎：与训练端（features.py / labels.py）逐值对齐的指标、特征与突破事件状态机。
    /// 只消费已收盘K线。内部使用滚动缓冲 + Wilder 递推状态，避免每根K线全量重算；
    /// 递推公式与 pandas ewm(adjust=False) 从序列起点递推完全等价。
    /// </summary>
    public sealed class BreakoutEngine
    {
        // ---- 冻结契约常量（与 Research/breakout_ml/config.py 保持一致） ----

        /// <summary>通道回溯K线数 N（冻结）。</summary>
        public const int BreakoutLookback = 20;

        /// <summary>突破成立后的冷却期（通道重置，防同一区间重复开仓）。</summary>
        public const int CooldownBars = 20;

        /// <summary>最小突破幅度（ATR 倍数，过滤影线毛刺）。</summary>
        public const double MinBreakoutAtr = 0.20;

        /// <summary>特征 EMA 快线周期（契约冻结）。</summary>
        public const int EmaFast = 20;

        /// <summary>特征 EMA 慢线周期（契约冻结）。</summary>
        public const int EmaSlow = 50;

        /// <summary>特征 ADX 周期（契约冻结）。</summary>
        public const int AdxPeriod = 14;

        /// <summary>回归斜率窗口（契约冻结）。</summary>
        public const int LinregWindow = 10;

        /// <summary>收益标准差窗口（契约冻结）。</summary>
        public const int RetStdWindow = 10;

        /// <summary>区间均值窗口（契约冻结）。</summary>
        public const int RangeAvgWindow = 10;

        /// <summary>ATR 变化率滞后（契约冻结）。</summary>
        public const int AtrSlopeLag = 5;

        /// <summary>震荡时长截断上限（契约冻结）。</summary>
        public const int ConsolidationClip = 100;

        /// <summary>周五收盘小时（UTC，契约冻结）。</summary>
        public const int FridayCloseHourUtc = 21;

        /// <summary>防止除零的最小正数。</summary>
        public const double Eps = 1e-9;

        /// <summary>实体突破模式常量（契约冻结为实体模式）。</summary>
        public const double EntityBreakValue = 1.0;

        /// <summary>滚动缓冲最大长度（20 通道 + 事件特征 + 10 回归/收益窗口 + 余量）。</summary>
        private const int BufferCapacity = 80;

        /// <summary>K线快照：只存 OHLC 与时间，特征全部按需计算。</summary>
        private struct BarSnap
        {
            public DateTime Time;
            public double O;
            public double H;
            public double L;
            public double C;
        }

        private readonly List<BarSnap> _bars = new List<BarSnap>(BufferCapacity);
        private readonly List<double> _atrHistory = new List<double>(AtrSlopeLag + 2);
        // 冷却期索引必须用绝对已喂入计数：缓冲裁剪后行号会漂移，用相对行号会导致冷却判定错乱
        // 注意：不能用 int.MinValue，否则 t - _lastEventIndex 溢出变负，所有K线都会被误判为冷却期
        private long _fedCount;
        private long _lastEventIndex = -1000000;

        // ---- Wilder 递推状态（等价于 pandas 从序列起点 ewm(adjust=False)） ----
        private double _prevHigh = double.NaN;
        private double _prevLow = double.NaN;
        private double _prevClose = double.NaN;
        private double _atr = double.NaN;
        private double _plusDmSmooth = double.NaN;
        private double _minusDmSmooth = double.NaN;
        private double _pdi = double.NaN;
        private double _mdi = double.NaN;
        private double _adx = double.NaN;
        private double _ema20 = double.NaN;
        private double _ema50 = double.NaN;

        // ---- 规则过滤用指标（参数可调，与特征契约解耦） ----
        private double _emaFilter = double.NaN;
        private double _adxFilter = double.NaN;
        private double _pdiFilter = double.NaN;
        private double _mdiFilter = double.NaN;
        private double _plusDmFilter = double.NaN;
        private double _minusDmFilter = double.NaN;
        private readonly int _filterEmaPeriod;
        private readonly int _filterAdxPeriod;
        private readonly double _adxMinTrend;
        private readonly bool _entityMode;
        private readonly int _lookback;

        /// <summary>
        /// 初始化引擎。
        /// </summary>
        /// <param name="filterEmaPeriod">趋势过滤用 EMA 周期（参数可调，默认 50 与契约一致）。</param>
        /// <param name="filterAdxPeriod">趋势过滤用 ADX 周期（参数可调，默认 14 与契约一致）。</param>
        /// <param name="adxMinTrend">趋势过滤 ADX 门槛（参数可调，默认 25）。</param>
        /// <param name="entityMode">突破模式：true=实体突破（契约默认），false=收盘突破（实验用）。</param>
        /// <param name="breakoutLookback">通道回溯K线数 N（契约默认 20，改动会破坏与训练模型的一致性）。</param>
        public BreakoutEngine(int filterEmaPeriod = EmaSlow, int filterAdxPeriod = AdxPeriod, double adxMinTrend = 25.0, bool entityMode = true, int breakoutLookback = BreakoutLookback)
        {
            _filterEmaPeriod = filterEmaPeriod;
            _filterAdxPeriod = filterAdxPeriod;
            _adxMinTrend = adxMinTrend;
            _entityMode = entityMode;
            _lookback = breakoutLookback;
        }

        /// <summary>已喂入的已收盘K线总数（绝对计数，用于持仓时长与冷却期等跨时间统计）。</summary>
        public int BarCount
        {
            get { return (int)_fedCount; }
        }

        /// <summary>最近一次突破事件的绝对序号（无事件为 -1000000）。</summary>
        public long LastEventIndex
        {
            get { return _lastEventIndex; }
        }

        /// <summary>契约 ATR14（最新已收盘K线口径）。</summary>
        public double Atr14
        {
            get { return _atr; }
        }

        /// <summary>契约 EMA50（特征口径，冻结周期）。</summary>
        public double Ema50
        {
            get { return _ema50; }
        }

        /// <summary>契约 ADX14（特征口径，冻结周期）。</summary>
        public double Adx14
        {
            get { return _adx; }
        }

        /// <summary>规则过滤用 EMA（周期由参数决定）。</summary>
        public double FilterEma
        {
            get { return _emaFilter; }
        }

        /// <summary>规则过滤用 ADX（周期由参数决定）。</summary>
        public double FilterAdx
        {
            get { return _adxFilter; }
        }

        /// <summary>
        /// 喂入一根已收盘K线：更新 Wilder 递推状态并追加滚动缓冲。
        /// </summary>
        /// <param name="time">K线开盘时间（UTC）。</param>
        /// <param name="open">开盘价。</param>
        /// <param name="high">最高价。</param>
        /// <param name="low">最低价。</param>
        /// <param name="close">收盘价。</param>
        public void FeedBar(DateTime time, double open, double high, double low, double close)
        {
            // TR（真实波幅）= max(高-低, |高-昨收|, |低-昨收|)；首根无昨收时退化为区间
            double tr = double.IsNaN(_prevClose)
                ? high - low
                : Math.Max(high - low, Math.Max(Math.Abs(high - _prevClose), Math.Abs(low - _prevClose)));

            // Wilder ATR：首值 = TR，之后 ATR += (TR - ATR) / 周期
            _atr = double.IsNaN(_atr) ? tr : _atr + (tr - _atr) / AdxPeriod;

            // +DM/-DM（Wilder 定义）：up = 高-昨高，dn = 昨低-低，同向且大于反向才计入
            double upMove = double.IsNaN(_prevHigh) ? double.NaN : high - _prevHigh;
            double downMove = double.IsNaN(_prevLow) ? double.NaN : _prevLow - low;
            double plusDm = (!double.IsNaN(upMove) && upMove > downMove && upMove > 0) ? upMove : 0.0;
            double minusDm = (!double.IsNaN(downMove) && downMove > upMove && downMove > 0) ? downMove : 0.0;

            if (double.IsNaN(_plusDmSmooth))
            {
                _plusDmSmooth = plusDm;
                _minusDmSmooth = minusDm;
            }
            else
            {
                _plusDmSmooth += (plusDm - _plusDmSmooth) / AdxPeriod;
                _minusDmSmooth += (minusDm - _minusDmSmooth) / AdxPeriod;
            }

            _pdi = 100.0 * _plusDmSmooth / (_atr + Eps);
            _mdi = 100.0 * _minusDmSmooth / (_atr + Eps);
            double dx = 100.0 * Math.Abs(_pdi - _mdi) / (_pdi + _mdi + Eps);
            _adx = double.IsNaN(_adx) ? dx : _adx + (dx - _adx) / AdxPeriod;

            // EMA（ewm span, adjust=False）：首值 = 价格，之后 (x - ema) * 2/(span+1) + ema
            _ema20 = double.IsNaN(_ema20) ? close : (close - _ema20) * (2.0 / (EmaFast + 1)) + _ema20;
            _ema50 = double.IsNaN(_ema50) ? close : (close - _ema50) * (2.0 / (EmaSlow + 1)) + _ema50;

            // 规则过滤口径指标（参数周期，与特征契约互相独立）
            _emaFilter = double.IsNaN(_emaFilter)
                ? close
                : (close - _emaFilter) * (2.0 / (_filterEmaPeriod + 1)) + _emaFilter;

            if (double.IsNaN(_plusDmFilter))
            {
                _plusDmFilter = plusDm;
                _minusDmFilter = minusDm;
            }
            else
            {
                _plusDmFilter += (plusDm - _plusDmFilter) / _filterAdxPeriod;
                _minusDmFilter += (minusDm - _minusDmFilter) / _filterAdxPeriod;
            }

            _pdiFilter = 100.0 * _plusDmFilter / (_atr + Eps);
            _mdiFilter = 100.0 * _minusDmFilter / (_atr + Eps);
            double dxFilter = 100.0 * Math.Abs(_pdiFilter - _mdiFilter) / (_pdiFilter + _mdiFilter + Eps);
            _adxFilter = double.IsNaN(_adxFilter)
                ? dxFilter
                : _adxFilter + (dxFilter - _adxFilter) / _filterAdxPeriod;

            // 追加滚动缓冲并裁剪
            _bars.Add(new BarSnap { Time = time, O = open, H = high, L = low, C = close });
            if (_bars.Count > BufferCapacity)
            {
                _bars.RemoveAt(0);
            }

            _atrHistory.Add(_atr);
            if (_atrHistory.Count > AtrSlopeLag + 2)
            {
                _atrHistory.RemoveAt(0);
            }

            _prevHigh = high;
            _prevLow = low;
            _prevClose = close;
            _fedCount++;
        }

        /// <summary>
        /// 评估缓冲内最后一根已收盘K线是否构成突破事件（实体模式，含冷却期）。
        /// 与训练端 labels.py 的 _evaluate_bar 逐值对齐。
        /// </summary>
        /// <returns>事件对象；通道未形成、幅度不足或冷却期内返回 null。</returns>
        public BreakoutEvent EvaluateLastBar()
        {
            int t = _bars.Count - 1;
            if (t < _lookback)
            {
                return null;
            }

            // 冷却期用绝对计数判断（缓冲行号在裁剪后漂移，不可用于跨时间比较）
            if ((_fedCount - 1) - _lastEventIndex < _lookback)
            {
                return null;
            }

            var bar = _bars[t];
            double atr = _atr;
            if (!IsFinite(atr) || atr <= 0)
            {
                return null;
            }

            double priorHigh = WindowMaxHigh(t - _lookback, t - 1);
            double priorLow = WindowMinLow(t - _lookback, t - 1);
            if (!(IsFinite(priorHigh) && IsFinite(priorLow)) || priorHigh <= priorLow)
            {
                return null;
            }

            // 突破价按模式取实体（契约默认）或收盘价；穿透深度必须达标
            double upLevel, dnLevel;
            if (_entityMode)
            {
                upLevel = Math.Max(bar.O, bar.C);
                dnLevel = Math.Min(bar.O, bar.C);
            }
            else
            {
                upLevel = dnLevel = bar.C;
            }

            bool up = upLevel > priorHigh && (upLevel - priorHigh) >= MinBreakoutAtr * atr;
            bool dn = dnLevel < priorLow && (priorLow - dnLevel) >= MinBreakoutAtr * atr;
            if (!up && !dn)
            {
                return null;
            }

            // 同根K线理论上不会双向触发；若出现取穿透更深的方向（与训练端一致）
            double marginUp = up ? (upLevel - priorHigh) / atr : double.NegativeInfinity;
            double marginDn = dn ? (priorLow - dnLevel) / atr : double.NegativeInfinity;
            int direction = marginUp >= marginDn ? 1 : -1;
            double breakLevel = direction == 1 ? upLevel : dnLevel;
            double margin = Math.Max(marginUp, marginDn);

            var evt = new BreakoutEvent
            {
                Time = bar.Time,
                Index = t,
                Direction = direction,
                BreakLevel = breakLevel,
                PriorExtreme = direction == 1 ? priorHigh : priorLow,
                BreakoutAtrMargin = margin,
                AtrRef = atr,
                EntityBreak = _entityMode ? 1.0 : 0.0,
            };

            // 通道窗口内的事件级结构特征（与训练端逐项一致）
            int wStart = t - _lookback;
            if (direction == 1)
            {
                int argmax = 0;
                for (int j = wStart + 1; j <= t - 1; j++)
                {
                    if (_bars[j].H > _bars[wStart + argmax].H)
                    {
                        argmax = j - wStart;
                    }
                }

                evt.ConsolidationLen = Math.Max(1, Math.Min(_lookback - argmax, ConsolidationClip));
                evt.TouchCount = 0;
                for (int j = wStart; j < t; j++)
                {
                    if (_bars[j].H >= priorHigh * (1 - 1e-9) && _bars[j].C < priorHigh)
                    {
                        evt.TouchCount++;
                    }
                }

                evt.BreakStreak = ComputeUpStreak(t, priorHigh);
            }
            else
            {
                int argmin = 0;
                for (int j = wStart + 1; j <= t - 1; j++)
                {
                    if (_bars[j].L < _bars[wStart + argmin].L)
                    {
                        argmin = j - wStart;
                    }
                }

                evt.ConsolidationLen = Math.Max(1, Math.Min(_lookback - argmin, ConsolidationClip));
                evt.TouchCount = 0;
                for (int j = wStart; j < t; j++)
                {
                    if (_bars[j].L <= priorLow * (1 + 1e-9) && _bars[j].C > priorLow)
                    {
                        evt.TouchCount++;
                    }
                }

                evt.BreakStreak = ComputeDownStreak(t, priorLow);
            }

            evt.BreakCloseLoc = (bar.C - bar.L) / (bar.H - bar.L + Eps);
            evt.Ema50Up = IsFinite(_emaFilter) && bar.C > _emaFilter;
            evt.AdxOk = IsFinite(_adxFilter) && _adxFilter >= _adxMinTrend;
            evt.PassesTrendFilter = evt.AdxOk
                && ((direction == 1 && evt.Ema50Up) || (direction == -1 && !evt.Ema50Up));

            _lastEventIndex = _fedCount - 1;
            return evt;
        }

        /// <summary>
        /// 计算事件K线的 22 维特征（与训练端 features.py / labels.py 逐值对齐）。
        /// </summary>
        /// <param name="evt">刚判定的事件（由 EvaluateLastBar 返回）。</param>
        /// <returns>长度 22 的原始特征数组（未标准化）。</returns>
        public double[] ComputeFeatures(BreakoutEvent evt)
        {
            int t = evt.Index;
            var bar = _bars[t];
            double atr = _atr;
            double priorHigh = WindowMaxHigh(t - _lookback, t - 1);
            double priorLow = WindowMinLow(t - _lookback, t - 1);

            var f = new double[FeatureContract.Count];
            f[0] = (bar.C - _ema50) / (atr + Eps);
            f[1] = (_ema20 - _ema50) / (atr + Eps);
            f[2] = _adx;
            f[3] = (_pdi - _mdi) / 100.0;
            f[4] = (bar.C - priorLow) / (priorHigh - priorLow + Eps);
            f[5] = LinregSlope(t) / (atr + Eps);
            f[6] = atr / (bar.C + Eps);
            f[7] = RetStd(t);
            f[8] = (bar.H - bar.L) / (MeanRange(t) + Eps);
            f[9] = _atrHistory.Count >= AtrSlopeLag + 1
                ? atr / _atrHistory[_atrHistory.Count - 1 - AtrSlopeLag] - 1.0
                : double.NaN;
            f[10] = Math.Abs(bar.C - bar.O) / (bar.H - bar.L + Eps);
            f[11] = evt.BreakoutAtrMargin;
            f[12] = evt.ConsolidationLen;
            f[13] = (priorHigh - priorLow) / (atr + Eps);
            f[14] = evt.Direction;
            f[15] = evt.EntityBreak;
            f[16] = evt.TouchCount;
            f[17] = evt.BreakStreak;
            f[18] = evt.BreakCloseLoc;
            f[19] = bar.Time.Hour;
            f[20] = DayOfWeekPandas(bar.Time.DayOfWeek);
            f[21] = HoursToFridayClose(bar.Time);
            return f;
        }

        /// <summary>取缓冲内 [from, to] 区间的最高价（闭区间，from/to 为缓冲行号）。</summary>
        private double WindowMaxHigh(int from, int to)
        {
            double v = double.NegativeInfinity;
            for (int j = from; j <= to; j++)
            {
                v = Math.Max(v, _bars[j].H);
            }

            return v;
        }

        /// <summary>取缓冲内 [from, to] 区间的最低价（闭区间，from/to 为缓冲行号）。</summary>
        private double WindowMinLow(int from, int to)
        {
            double v = double.PositiveInfinity;
            for (int j = from; j <= to; j++)
            {
                v = Math.Min(v, _bars[j].L);
            }

            return v;
        }

        /// <summary>上破方向：统计连续刷新窗口新高的根数（含事件K线，与训练端一致）。</summary>
        private double ComputeUpStreak(int t, double priorHigh)
        {
            int streak = 0;
            for (int k = 0; k < _lookback; k++)
            {
                double cur = k == 0 ? _bars[t].H : _bars[t - k].H;
                double refVal = k == 0 ? priorHigh : WindowMaxHigh(t - _lookback, t - k - 1);
                if (cur > refVal)
                {
                    streak++;
                }
                else
                {
                    break;
                }
            }

            return streak;
        }

        /// <summary>下破方向：统计连续刷新窗口新低的根数（含事件K线，与训练端一致）。</summary>
        private double ComputeDownStreak(int t, double priorLow)
        {
            int streak = 0;
            for (int k = 0; k < _lookback; k++)
            {
                double cur = k == 0 ? _bars[t].L : _bars[t - k].L;
                double refVal = k == 0 ? priorLow : WindowMinLow(t - _lookback, t - k - 1);
                if (cur < refVal)
                {
                    streak++;
                }
                else
                {
                    break;
                }
            }

            return streak;
        }

        /// <summary>近 LinregWindow 根收盘的最小二乘斜率（x 去均值口径，与训练端一致）。</summary>
        private double LinregSlope(int t)
        {
            double xMean = (LinregWindow - 1) / 2.0;
            double xVar = 0.0;
            for (int i = 0; i < LinregWindow; i++)
            {
                double dx = i - xMean;
                xVar += dx * dx;
            }

            double yMean = 0.0;
            for (int i = 0; i < LinregWindow; i++)
            {
                yMean += _bars[t - LinregWindow + 1 + i].C;
            }

            yMean /= LinregWindow;

            double num = 0.0;
            for (int i = 0; i < LinregWindow; i++)
            {
                num += (i - xMean) * (_bars[t - LinregWindow + 1 + i].C - yMean);
            }

            return num / xVar;
        }

        /// <summary>近 RetStdWindow 根对数收益的样本标准差（ddof=1，与 pandas rolling.std 一致）。</summary>
        private double RetStd(int t)
        {
            var rets = new double[RetStdWindow];
            for (int i = 0; i < RetStdWindow; i++)
            {
                int idxA = t - RetStdWindow + i;       // 区间起点
                int idxB = idxA + 1;
                rets[i] = Math.Log(_bars[idxB].C / _bars[idxA].C);
            }

            return SampleStd(rets);
        }

        /// <summary>近 RangeAvgWindow 根K线区间的均值（含当前K线，与训练端一致）。</summary>
        private double MeanRange(int t)
        {
            double sum = 0.0;
            for (int i = 0; i < RangeAvgWindow; i++)
            {
                var b = _bars[t - RangeAvgWindow + 1 + i];
                sum += b.H - b.L;
            }

            return sum / RangeAvgWindow;
        }

        /// <summary>样本标准差（ddof=1）。</summary>
        private static double SampleStd(double[] xs)
        {
            double mean = 0.0;
            for (int i = 0; i < xs.Length; i++)
            {
                mean += xs[i];
            }

            mean /= xs.Length;
            double ss = 0.0;
            for (int i = 0; i < xs.Length; i++)
            {
                double d = xs[i] - mean;
                ss += d * d;
            }

            return Math.Sqrt(ss / (xs.Length - 1));
        }

        /// <summary>把 System.DayOfWeek 转成 pandas 口径（周一=0 ... 周日=6）。</summary>
        private static double DayOfWeekPandas(DayOfWeek dow)
        {
            return (((int)dow + 6) % 7);
        }

        /// <summary>距下一个周五 21:00 UTC 的小时数，截断到 [0, 120]（与训练端一致）。</summary>
        public static double HoursToFridayClose(DateTime time)
        {
            double pandasDow = DayOfWeekPandas(time.DayOfWeek);
            int dow = (int)Math.Round(pandasDow);
            int daysToFriday = ((4 - dow) % 7 + 7) % 7;
            var fridayClose = time.Date.AddDays(daysToFriday).AddHours(FridayCloseHourUtc);
            double hours = (fridayClose - time).TotalHours;
            return Math.Max(0.0, Math.Min(hours, 120.0));
        }

        /// <summary>浮点有限性检查（NaN 防护，与训练端一致：异常特征跳过推理）。</summary>
        public static bool IsFinite(double x)
        {
            return !double.IsNaN(x) && !double.IsInfinity(x);
        }
    }

    /// <summary>突破事件：由 BreakoutEngine.EvaluateLastBar 产出，供过滤、推理与下单使用。</summary>
    public sealed class BreakoutEvent
    {
        /// <summary>突破方向：+1 上破 / -1 下破。</summary>
        public int Direction { get; set; }

        /// <summary>突破价（实体模式：实体高/低）。</summary>
        public double BreakLevel { get; set; }

        /// <summary>被突破的通道极值（前 N 根高点/低点）。</summary>
        public double PriorExtreme { get; set; }

        /// <summary>突破穿透深度（ATR 单位，方向归一化恒为正）。</summary>
        public double BreakoutAtrMargin { get; set; }

        /// <summary>突破前震荡时长（K线数，截断 [1,100]）。</summary>
        public double ConsolidationLen { get; set; }

        /// <summary>假突破前科计数（影线触及极值但收盘未破的K线数）。</summary>
        public double TouchCount { get; set; }

        /// <summary>连续刷新极值根数（含事件K线）。</summary>
        public double BreakStreak { get; set; }

        /// <summary>突破K线收盘在自身区间的位置。</summary>
        public double BreakCloseLoc { get; set; }

        /// <summary>突破模式编码（契约冻结：实体=1）。</summary>
        public double EntityBreak { get; set; }

        /// <summary>事件时点的 ATR14（标注基准，用于止损等换算）。</summary>
        public double AtrRef { get; set; }

        /// <summary>事件K线时间（UTC）。</summary>
        public DateTime Time { get; set; }

        /// <summary>事件在引擎缓冲内的行号。</summary>
        public int Index { get; set; }

        /// <summary>收盘价是否站上过滤 EMA（规则层）。</summary>
        public bool Ema50Up { get; set; }

        /// <summary>过滤 ADX 是否达标（规则层）。</summary>
        public bool AdxOk { get; set; }

        /// <summary>趋势过滤综合结论：方向与 EMA 对齐且 ADX 达标。</summary>
        public bool PassesTrendFilter { get; set; }
    }
}
