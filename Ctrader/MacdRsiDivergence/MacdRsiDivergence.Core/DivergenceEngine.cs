using System;

namespace MacdRsiDivergence.Core
{
    /// <summary>
    /// 核心层·扫描引擎：有状态地推进摆动点确认，把新确认的摆动点与上一个同类摆动点配对，
    /// 构成背离时通过回调发出 DivergenceSignal。每个摆动点只判定一次，确认后不重绘。
    /// 调用方（指标/机器人）每根新 K 线调用 Advance 并传入当前可确认的最新摆动点下标：
    /// 摆动点 p 需要 p + RightBars 根已收盘 K 线，因此 newestConfirmable 应为
    /// 「最后一根已收盘 K 线下标 - RightBars」。
    /// </summary>
    public sealed class DivergenceEngine
    {
        private readonly DivergenceSettings _settings;
        // 下一个待确认的摆动点下标，保证每个摆动点只判定一次
        private int _nextPivotIndex;
        // 上一个已确认的摆动低点下标，-1 表示还没有
        private int _previousLowPivot = -1;
        // 上一个已确认的摆动高点下标，-1 表示还没有
        private int _previousHighPivot = -1;

        /// <summary>用背离检测参数构造引擎，扫描从第 LeftBars 根开始。</summary>
        /// <param name="settings">背离检测参数。</param>
        public DivergenceEngine(DivergenceSettings settings)
        {
            _settings = settings;
            _nextPivotIndex = settings.LeftBars;
        }

        /// <summary>下一个待确认的摆动点下标（用于日志与状态展示）。</summary>
        public int NextPivotIndex
        {
            get { return _nextPivotIndex; }
        }

        /// <summary>推进扫描：依次确认下标不超过 newestConfirmable 的全部摆动点。</summary>
        /// <param name="data">数据源。</param>
        /// <param name="newestConfirmable">当前可确认的最新摆动点下标（其右侧 RightBars 根均已收盘）。</param>
        /// <param name="onSignal">每确认一个背离信号时回调一次。</param>
        public void Advance(IDivergenceDataSource data, int newestConfirmable, Action<DivergenceSignal> onSignal)
        {
            while (_nextPivotIndex <= newestConfirmable)
            {
                CheckPivot(data, _nextPivotIndex, onSignal);
                _nextPivotIndex++;
            }
        }

        /// <summary>检查指定下标是否为摆动高点或低点，并与上一个同类摆动点配对评估。</summary>
        /// <param name="data">数据源。</param>
        /// <param name="pivotIndex">待确认的摆动点下标，其左右邻域均已收盘。</param>
        /// <param name="onSignal">信号回调。</param>
        private void CheckPivot(IDivergenceDataSource data, int pivotIndex, Action<DivergenceSignal> onSignal)
        {
            if (PivotDetector.IsPivotLow(data, pivotIndex, _settings.LeftBars, _settings.RightBars))
            {
                if (_previousLowPivot >= 0 && pivotIndex - _previousLowPivot >= _settings.MinPivotDistance)
                {
                    int code = DivergenceEvaluator.EvaluatePair(data, true, pivotIndex, _previousLowPivot, _settings);
                    if (code > 0 && onSignal != null)
                    {
                        onSignal(new DivergenceSignal
                        {
                            Bullish = true,
                            NewerIndex = pivotIndex,
                            OlderIndex = _previousLowPivot,
                            Code = code
                        });
                    }
                }
                _previousLowPivot = pivotIndex;
            }

            if (PivotDetector.IsPivotHigh(data, pivotIndex, _settings.LeftBars, _settings.RightBars))
            {
                if (_previousHighPivot >= 0 && pivotIndex - _previousHighPivot >= _settings.MinPivotDistance)
                {
                    int code = DivergenceEvaluator.EvaluatePair(data, false, pivotIndex, _previousHighPivot, _settings);
                    if (code > 0 && onSignal != null)
                    {
                        onSignal(new DivergenceSignal
                        {
                            Bullish = false,
                            NewerIndex = pivotIndex,
                            OlderIndex = _previousHighPivot,
                            Code = code
                        });
                    }
                }
                _previousHighPivot = pivotIndex;
            }
        }
    }
}
