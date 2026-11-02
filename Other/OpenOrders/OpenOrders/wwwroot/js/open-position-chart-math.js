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

    // 真实波幅的 Wilder 平滑值：返回与 bars 等长、首个有效值在第 period 根的数组。
    function atrValues(bars, period) {
        const result = new Array(bars.length).fill(null);
        if (bars.length <= period) {
            return result;
        }

        const trueRanges = bars.map((bar, index) => {
            if (index === 0) {
                return bar.high - bar.low;
            }

            const previousClose = bars[index - 1].close;
            return Math.max(
                bar.high - bar.low,
                Math.abs(bar.high - previousClose),
                Math.abs(bar.low - previousClose));
        });

        let sum = 0;
        for (let i = 1; i <= period; i += 1) {
            sum += trueRanges[i];
        }

        result[period] = sum / period;
        for (let i = period + 1; i < bars.length; i += 1) {
            result[i] = (result[i - 1] * (period - 1) + trueRanges[i]) / period;
        }

        return result;
    }

    // 指数移动平均线。
    function emaSeries(bars, period) {
        return toLineData(bars, emaValues(closesOf(bars), period));
    }

    // 成交量加权平均价（VWAP）：以已加载数据的起点为锚累计，典型价按成交量加权。
    function vwapSeries(bars) {
        const values = new Array(bars.length).fill(null);
        let priceVolumeSum = 0;
        let volumeSum = 0;
        bars.forEach((bar, index) => {
            const volume = Number.isFinite(bar.volume) ? bar.volume : 0;
            const typical = (bar.high + bar.low + bar.close) / 3;
            priceVolumeSum += typical * volume;
            volumeSum += volume;
            if (volumeSum > 0) {
                values[index] = priceVolumeSum / volumeSum;
            }
        });
        return toLineData(bars, values);
    }

    // 唐奇安通道：最近 period 根的最高价、最低价与中线。
    function donchianSeries(bars, period) {
        const upper = new Array(bars.length).fill(null);
        const lower = new Array(bars.length).fill(null);
        const middle = new Array(bars.length).fill(null);
        for (let i = period - 1; i < bars.length; i += 1) {
            let highest = -Infinity;
            let lowest = Infinity;
            for (let j = i - period + 1; j <= i; j += 1) {
                highest = Math.max(highest, bars[j].high);
                lowest = Math.min(lowest, bars[j].low);
            }

            upper[i] = highest;
            lower[i] = lowest;
            middle[i] = (highest + lowest) / 2;
        }

        return {
            middle: toLineData(bars, middle),
            upper: toLineData(bars, upper),
            lower: toLineData(bars, lower)
        };
    }

    // 平均真实波幅 ATR（副图）。
    function atrSeries(bars, period) {
        return toLineData(bars, atrValues(bars, period));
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

    // 抛物线转向（PSAR）：Wilder 算法，图表侧以圆点样式呈现。
    function sarSeries(bars, step, maxStep) {
        const values = new Array(bars.length).fill(null);
        if (bars.length < 2) {
            return toLineData(bars, values);
        }

        let isLong = bars[1].close >= bars[0].close;
        let extreme = isLong ? bars[0].high : bars[0].low;
        let sar = isLong ? bars[0].low : bars[0].high;
        let acceleration = step;
        values[0] = sar;
        for (let i = 1; i < bars.length; i += 1) {
            sar += acceleration * (extreme - sar);
            const priorLow = i >= 2 ? Math.min(bars[i - 1].low, bars[i - 2].low) : bars[i - 1].low;
            const priorHigh = i >= 2 ? Math.max(bars[i - 1].high, bars[i - 2].high) : bars[i - 1].high;
            if (isLong) {
                sar = Math.min(sar, priorLow);
                if (bars[i].low < sar) {
                    isLong = false;
                    sar = extreme;
                    extreme = bars[i].low;
                    acceleration = step;
                } else if (bars[i].high > extreme) {
                    extreme = bars[i].high;
                    acceleration = Math.min(acceleration + step, maxStep);
                }
            } else {
                sar = Math.max(sar, priorHigh);
                if (bars[i].high > sar) {
                    isLong = true;
                    sar = extreme;
                    extreme = bars[i].high;
                    acceleration = step;
                } else if (bars[i].low < extreme) {
                    extreme = bars[i].low;
                    acceleration = Math.min(acceleration + step, maxStep);
                }
            }

            values[i] = sar;
        }

        return toLineData(bars, values);
    }

    // 超级趋势（SuperTrend）：基于 ATR 的趋势跟踪线，逐点带颜色（下行红/上行绿）。
    function supertrendSeries(bars, period, multiplier) {
        const atr = atrValues(bars, period);
        const data = [];
        let prevUpper = null;
        let prevLower = null;
        let prevOnUpper = null;
        bars.forEach((bar, index) => {
            if (atr[index] === null) {
                return;
            }

            const mid = (bar.high + bar.low) / 2;
            const basicUpper = mid + multiplier * atr[index];
            const basicLower = mid - multiplier * atr[index];
            let finalUpper = basicUpper;
            let finalLower = basicLower;
            if (prevUpper !== null) {
                finalUpper = basicUpper < prevUpper || bars[index - 1].close > prevUpper ? basicUpper : prevUpper;
                finalLower = basicLower > prevLower || bars[index - 1].close < prevLower ? basicLower : prevLower;
            }

            let onUpper;
            if (prevOnUpper === null || prevOnUpper) {
                onUpper = bar.close <= finalUpper;
            } else {
                onUpper = bar.close < finalLower;
            }

            data.push({
                time: bar.time,
                value: onUpper ? finalUpper : finalLower,
                color: onUpper ? "#f23645" : "#089981"
            });
            prevUpper = finalUpper;
            prevLower = finalLower;
            prevOnUpper = onUpper;
        });
        return data;
    }

    // 随机指标（Stochastic）：%K 为窗口内收盘的相对位置，%D 为 %K 的简单平均。
    function stochasticSeries(bars, kPeriod, dPeriod) {
        const kValues = new Array(bars.length).fill(null);
        for (let i = kPeriod - 1; i < bars.length; i += 1) {
            let highest = -Infinity;
            let lowest = Infinity;
            for (let j = i - kPeriod + 1; j <= i; j += 1) {
                highest = Math.max(highest, bars[j].high);
                lowest = Math.min(lowest, bars[j].low);
            }

            kValues[i] = highest === lowest ? 50 : (bars[i].close - lowest) / (highest - lowest) * 100;
        }

        const dValues = new Array(bars.length).fill(null);
        let windowSum = 0;
        let windowCount = 0;
        kValues.forEach((value, index) => {
            if (value === null) {
                return;
            }

            windowSum += value;
            windowCount += 1;
            if (windowCount > dPeriod) {
                windowSum -= kValues[index - dPeriod];
                windowCount = dPeriod;
            }

            if (windowCount === dPeriod) {
                dValues[index] = windowSum / dPeriod;
            }
        });

        return { k: toLineData(bars, kValues), d: toLineData(bars, dValues) };
    }

    // 顺势指标 CCI：典型价相对其均值的偏离，按 0.015 倍平均绝对偏差归一。
    function cciSeries(bars, period) {
        const typical = bars.map((bar) => (bar.high + bar.low + bar.close) / 3);
        const values = new Array(bars.length).fill(null);
        for (let i = period - 1; i < bars.length; i += 1) {
            let sum = 0;
            for (let j = i - period + 1; j <= i; j += 1) {
                sum += typical[j];
            }

            const mean = sum / period;
            let deviation = 0;
            for (let j = i - period + 1; j <= i; j += 1) {
                deviation += Math.abs(typical[j] - mean);
            }

            deviation /= period;
            values[i] = deviation === 0 ? 0 : (typical[i] - mean) / (0.015 * deviation);
        }

        return toLineData(bars, values);
    }

    // 平均趋向指标 ADX（附 +DI 与 −DI）：Wilder 平滑。
    function adxSeries(bars, period) {
        const plusDi = new Array(bars.length).fill(null);
        const minusDi = new Array(bars.length).fill(null);
        const adx = new Array(bars.length).fill(null);
        const dxValues = new Array(bars.length).fill(null);
        let smoothTr = 0;
        let smoothPlus = 0;
        let smoothMinus = 0;
        for (let i = 1; i < bars.length; i += 1) {
            const upMove = bars[i].high - bars[i - 1].high;
            const downMove = bars[i - 1].low - bars[i].low;
            const plusDm = upMove > downMove && upMove > 0 ? upMove : 0;
            const minusDm = downMove > upMove && downMove > 0 ? downMove : 0;
            const previousClose = bars[i - 1].close;
            const trueRange = Math.max(
                bars[i].high - bars[i].low,
                Math.abs(bars[i].high - previousClose),
                Math.abs(bars[i].low - previousClose));
            if (i <= period) {
                smoothTr += trueRange;
                smoothPlus += plusDm;
                smoothMinus += minusDm;
                if (i < period) {
                    continue;
                }
            } else {
                smoothTr = smoothTr - smoothTr / period + trueRange;
                smoothPlus = smoothPlus - smoothPlus / period + plusDm;
                smoothMinus = smoothMinus - smoothMinus / period + minusDm;
            }

            if (smoothTr === 0) {
                continue;
            }

            const pDi = 100 * smoothPlus / smoothTr;
            const mDi = 100 * smoothMinus / smoothTr;
            plusDi[i] = pDi;
            minusDi[i] = mDi;
            const diSum = pDi + mDi;
            dxValues[i] = diSum === 0 ? 0 : 100 * Math.abs(pDi - mDi) / diSum;
        }

        let seedSum = 0;
        let seedCount = 0;
        let lastAdx = null;
        for (let i = period; i < bars.length; i += 1) {
            if (dxValues[i] === null) {
                continue;
            }

            if (lastAdx === null) {
                seedSum += dxValues[i];
                seedCount += 1;
                if (seedCount === period) {
                    lastAdx = seedSum / period;
                    adx[i] = lastAdx;
                }

                continue;
            }

            lastAdx = (lastAdx * (period - 1) + dxValues[i]) / period;
            adx[i] = lastAdx;
        }

        return {
            adx: toLineData(bars, adx),
            plusDi: toLineData(bars, plusDi),
            minusDi: toLineData(bars, minusDi)
        };
    }

    // 威廉指标 %R：收盘在最近 period 根高低区间中的相对位置（负值）。
    function williamsRSeries(bars, period) {
        const values = new Array(bars.length).fill(null);
        for (let i = period - 1; i < bars.length; i += 1) {
            let highest = -Infinity;
            let lowest = Infinity;
            for (let j = i - period + 1; j <= i; j += 1) {
                highest = Math.max(highest, bars[j].high);
                lowest = Math.min(lowest, bars[j].low);
            }

            values[i] = highest === lowest ? -50 : (highest - bars[i].close) / (highest - lowest) * -100;
        }

        return toLineData(bars, values);
    }

    // 能量潮 OBV：收盘涨则累加当日成交量，跌则累减。
    function obvSeries(bars) {
        const values = new Array(bars.length).fill(null);
        let obv = 0;
        bars.forEach((bar, index) => {
            if (index > 0) {
                const volume = Number.isFinite(bar.volume) ? bar.volume : 0;
                if (bar.close > bars[index - 1].close) {
                    obv += volume;
                } else if (bar.close < bars[index - 1].close) {
                    obv -= volume;
                }
            }

            values[index] = obv;
        });
        return toLineData(bars, values);
    }

    // 变动率 ROC：当前收盘相对 period 根前收盘的百分比变化。
    function rocSeries(bars, period) {
        const values = new Array(bars.length).fill(null);
        for (let i = period; i < bars.length; i += 1) {
            const previous = bars[i - period].close;
            values[i] = previous === 0 ? null : (bars[i].close - previous) / previous * 100;
        }

        return toLineData(bars, values);
    }

    return {
        smaSeries,
        emaSeries,
        vwapSeries,
        bollingerSeries,
        donchianSeries,
        sarSeries,
        supertrendSeries,
        atrSeries,
        rsiSeries,
        macdSeries,
        stochasticSeries,
        cciSeries,
        adxSeries,
        williamsRSeries,
        obvSeries,
        rocSeries
    };
})();
