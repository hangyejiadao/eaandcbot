// 开仓页图表的指标计算：纯函数集合，不依赖 DOM，供图表脚本与前端测试共同使用。
// 输入 bars 为按时间升序的 K 线数组（{ time, open, high, low, close, volume }），
// 输出为 Lightweight Charts 的线数据（{ time, value }），数据不足的位置直接跳过。
window.OpenOrdersChartMath = (() => {
    "use strict";

    function closesOf(bars) {
        return bars.map((bar) => bar.close);
    }

    // 指数移动平均：以最初 period 个值的简单平均播种，返回与 values 等长、
    // 播种前为 null 的数组。
    function emaValues(values, period) {
        const result = new Array(values.length).fill(null);
        if (period <= 0 || values.length < period) {
            return result;
        }

        let seed = 0;
        for (let i = 0; i < period; i += 1) {
            seed += values[i];
        }

        seed /= period;
        result[period - 1] = seed;
        const k = 2 / (period + 1);
        for (let i = period; i < values.length; i += 1) {
            result[i] = values[i] * k + result[i - 1] * (1 - k);
        }

        return result;
    }

    function toLineData(bars, values) {
        const data = [];
        values.forEach((value, index) => {
            if (value !== null && Number.isFinite(value)) {
                data.push({ time: bars[index].time, value });
            }
        });
        return data;
    }

    // 简单移动平均线。
    function smaSeries(bars, period) {
        const closes = closesOf(bars);
        const values = new Array(bars.length).fill(null);
        let windowSum = 0;
        closes.forEach((close, index) => {
            windowSum += close;
            if (index >= period) {
                windowSum -= closes[index - period];
            }

            if (index >= period - 1) {
                values[index] = windowSum / period;
            }
        });
        return toLineData(bars, values);
    }

    // 布林带：中轨为 SMA，上下轨为中轨加减 mult 倍总体标准差。
    function bollingerSeries(bars, period, mult) {
        const closes = closesOf(bars);
        const middle = new Array(bars.length).fill(null);
        const upper = new Array(bars.length).fill(null);
        const lower = new Array(bars.length).fill(null);
        for (let i = period - 1; i < bars.length; i += 1) {
            let sum = 0;
            for (let j = i - period + 1; j <= i; j += 1) {
                sum += closes[j];
            }

            const mean = sum / period;
            let squared = 0;
            for (let j = i - period + 1; j <= i; j += 1) {
                squared += (closes[j] - mean) ** 2;
            }

            const deviation = Math.sqrt(squared / period);
            middle[i] = mean;
            upper[i] = mean + mult * deviation;
            lower[i] = mean - mult * deviation;
        }

        return {
            middle: toLineData(bars, middle),
            upper: toLineData(bars, upper),
            lower: toLineData(bars, lower)
        };
    }

    // RSI：Wilder 平滑法。
    function rsiSeries(bars, period) {
        const closes = closesOf(bars);
        const values = new Array(bars.length).fill(null);
        if (closes.length <= period) {
            return toLineData(bars, values);
        }

        let gain = 0;
        let loss = 0;
        for (let i = 1; i <= period; i += 1) {
            const change = closes[i] - closes[i - 1];
            gain += Math.max(change, 0);
            loss += Math.max(-change, 0);
        }

        gain /= period;
        loss /= period;
        values[period] = loss === 0 ? 100 : 100 - 100 / (1 + gain / loss);
        for (let i = period + 1; i < closes.length; i += 1) {
            const change = closes[i] - closes[i - 1];
            gain = (gain * (period - 1) + Math.max(change, 0)) / period;
            loss = (loss * (period - 1) + Math.max(-change, 0)) / period;
            values[i] = loss === 0 ? 100 : 100 - 100 / (1 + gain / loss);
        }

        return toLineData(bars, values);
    }

    // MACD：快慢 EMA 之差为 MACD 线，其 EMA 为信号线，两者之差为柱。
    function macdSeries(bars, fastPeriod, slowPeriod, signalPeriod) {
        const closes = closesOf(bars);
        const fast = emaValues(closes, fastPeriod);
        const slow = emaValues(closes, slowPeriod);
        const macdValues = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (fast[index] !== null && slow[index] !== null) {
                macdValues[index] = fast[index] - slow[index];
            }
        });

        const macdPoints = [];
        const macdBarIndexes = [];
        macdValues.forEach((value, index) => {
            if (value !== null) {
                macdPoints.push({ time: bars[index].time, value });
                macdBarIndexes.push(index);
            }
        });

        const signalValues = new Array(bars.length).fill(null);
        if (macdPoints.length >= signalPeriod) {
            const signalOnly = emaValues(macdPoints.map((point) => point.value), signalPeriod);
            macdBarIndexes.forEach((barIndex, index) => {
                signalValues[barIndex] = signalOnly[index];
            });
        }

        const histogram = [];
        bars.forEach((bar, index) => {
            if (macdValues[index] !== null && signalValues[index] !== null) {
                histogram.push({ time: bar.time, value: macdValues[index] - signalValues[index] });
            }
        });

        return {
            macd: macdPoints,
            signal: toLineData(bars, signalValues),
            histogram
        };
    }

    return {
        smaSeries,
        bollingerSeries,
        rsiSeries,
        macdSeries
    };
})();
