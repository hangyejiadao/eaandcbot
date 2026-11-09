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

    // 加权移动平均的数值版（权重线性递增，最新值权重最大）：返回等长、不足窗口为 null 的数组。
    function wmaValues(values, period) {
        const result = new Array(values.length).fill(null);
        if (period <= 0 || values.length < period) {
            return result;
        }

        const weightSum = period * (period + 1) / 2;
        for (let i = period - 1; i < values.length; i += 1) {
            let sum = 0;
            for (let j = 0; j < period; j += 1) {
                sum += values[i - period + 1 + j] * (j + 1);
            }

            result[i] = sum / weightSum;
        }

        return result;
    }

    // 简单移动平均的数值版：返回等长、不足窗口为 null 的数组。
    function smaValues(values, period) {
        const result = new Array(values.length).fill(null);
        let windowSum = 0;
        values.forEach((value, index) => {
            windowSum += value;
            if (index >= period) {
                windowSum -= values[index - period];
            }

            if (index >= period - 1) {
                result[index] = windowSum / period;
            }
        });
        return result;
    }

    // 加权移动平均线 WMA。
    function wmaSeries(bars, period) {
        return toLineData(bars, wmaValues(closesOf(bars), period));
    }

    // 双重指数移动平均 DEMA：2*EMA − EMA(EMA)，比单 EMA 更贴近价格。
    function demaSeries(bars, period) {
        const closes = closesOf(bars);
        const ema1 = emaValues(closes, period);
        const ema2 = emaValues(ema1.map((value) => value ?? 0), period);
        const values = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (index >= 2 * period - 2 && ema1[index] !== null) {
                values[index] = 2 * ema1[index] - ema2[index];
            }
        });
        return toLineData(bars, values);
    }

    // 三重指数移动平均 TEMA：3*EMA − 3*EMA(EMA) + EMA(EMA(EMA))。
    function temaSeries(bars, period) {
        const closes = closesOf(bars);
        const ema1 = emaValues(closes, period);
        const ema2 = emaValues(ema1.map((value) => value ?? 0), period);
        const ema3 = emaValues(ema2.map((value) => value ?? 0), period);
        const values = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (index >= 3 * period - 3 && ema1[index] !== null) {
                values[index] = 3 * ema1[index] - 3 * ema2[index] + ema3[index];
            }
        });
        return toLineData(bars, values);
    }

    // 船体移动平均 HMA：WMA(2*WMA(n/2) − WMA(n)) 再按 sqrt(n) 加权平滑，滞后小。
    function hmaSeries(bars, period) {
        const closes = closesOf(bars);
        const half = Math.max(1, Math.floor(period / 2));
        const root = Math.max(1, Math.floor(Math.sqrt(period)));
        const wmaHalf = wmaValues(closes, half);
        const wmaFull = wmaValues(closes, period);
        const raw = closes.map((close, index) => (wmaHalf[index] !== null && wmaFull[index] !== null)
            ? 2 * wmaHalf[index] - wmaFull[index]
            : null);
        const firstValid = raw.findIndex((value) => value !== null);
        if (firstValid < 0) {
            return [];
        }

        const smoothed = wmaValues(raw.map((value) => value ?? 0), root);
        const values = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (index >= firstValid + root - 1) {
                values[index] = smoothed[index];
            }
        });
        return toLineData(bars, values);
    }

    // 窗口内的最高价与最低价（供一目均衡表等复用）。
    function windowHighLow(bars, index, period) {
        let highest = -Infinity;
        let lowest = Infinity;
        for (let j = Math.max(0, index - period + 1); j <= index; j += 1) {
            highest = Math.max(highest, bars[j].high);
            lowest = Math.min(lowest, bars[j].low);
        }

        return { highest, lowest };
    }

    // 一目均衡表：转换线/基准线为窗口高低中点；先行带 A/B 按 displacement 向后位移；
    // 迟行线为收盘价向前位移。位移通过把点写到目标下标的时间实现。
    function ichimokuSeries(bars, tenkanPeriod, kijunPeriod, senkouBPeriod, displacement) {
        const tenkan = new Array(bars.length).fill(null);
        const kijun = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (index >= tenkanPeriod - 1) {
                const range = windowHighLow(bars, index, tenkanPeriod);
                tenkan[index] = (range.highest + range.lowest) / 2;
            }

            if (index >= kijunPeriod - 1) {
                const range = windowHighLow(bars, index, kijunPeriod);
                kijun[index] = (range.highest + range.lowest) / 2;
            }
        });

        const senkouA = [];
        const senkouB = [];
        bars.forEach((bar, index) => {
            const target = index + displacement;
            if (target >= bars.length) {
                return;
            }

            if (tenkan[index] !== null && kijun[index] !== null) {
                senkouA.push({ time: bars[target].time, value: (tenkan[index] + kijun[index]) / 2 });
            }

            if (index >= senkouBPeriod - 1) {
                const range = windowHighLow(bars, index, senkouBPeriod);
                senkouB.push({ time: bars[target].time, value: (range.highest + range.lowest) / 2 });
            }
        });

        const chikou = [];
        bars.forEach((bar, index) => {
            const target = index - displacement;
            if (target >= 0) {
                chikou.push({ time: bars[target].time, value: bar.close });
            }
        });

        return {
            tenkan: toLineData(bars, tenkan),
            kijun: toLineData(bars, kijun),
            senkouA,
            senkouB,
            chikou
        };
    }

    // 肯特纳通道：中轨为收盘 EMA，上下轨为中轨加减 mult 倍 ATR。
    function keltnerSeries(bars, emaPeriod, atrPeriod, mult) {
        const middle = emaValues(closesOf(bars), emaPeriod);
        const atr = atrValues(bars, atrPeriod);
        const upper = new Array(bars.length).fill(null);
        const lower = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (middle[index] !== null && atr[index] !== null) {
                upper[index] = middle[index] + mult * atr[index];
                lower[index] = middle[index] - mult * atr[index];
            }
        });
        return {
            middle: toLineData(bars, middle),
            upper: toLineData(bars, upper),
            lower: toLineData(bars, lower)
        };
    }

    // 包络线：均线上下按固定百分比偏移。
    function envelopesSeries(bars, period, deviationPct) {
        const middle = smaValues(closesOf(bars), period);
        const factor = deviationPct / 100;
        const upper = middle.map((value) => value === null ? null : value * (1 + factor));
        const lower = middle.map((value) => value === null ? null : value * (1 - factor));
        return {
            middle: toLineData(bars, middle),
            upper: toLineData(bars, upper),
            lower: toLineData(bars, lower)
        };
    }

    // 经典枢轴点：按 UTC 自然日分组，当日各档位由前一日的高、低、收计算，全天恒定（阶梯线）。
    function pivotSeries(bars) {
        const keys = ["p", "r1", "s1", "r2", "s2", "r3", "s3"];
        const result = {};
        keys.forEach((key) => {
            result[key] = [];
        });
        if (bars.length === 0) {
            return result;
        }

        const dayOf = (time) => {
            const date = new Date(time * 1000);
            return Date.UTC(date.getUTCFullYear(), date.getUTCMonth(), date.getUTCDate());
        };

        let previousDay = null;
        let previous = null;
        let current = null;
        let currentLevels = null;
        const flushDay = () => {
            if (previous && current) {
                const pivot = (previous.high + previous.low + previous.close) / 3;
                currentLevels = {
                    p: pivot,
                    r1: 2 * pivot - previous.low,
                    s1: 2 * pivot - previous.high,
                    r2: pivot + (previous.high - previous.low),
                    s2: pivot - (previous.high - previous.low),
                    r3: previous.high + 2 * (pivot - previous.low),
                    s3: previous.low - 2 * (previous.high - pivot)
                };
            } else {
                currentLevels = null;
            }
        };

        bars.forEach((bar) => {
            const day = dayOf(bar.time);
            if (day !== current?.day) {
                previous = current;
                current = { day, high: bar.high, low: bar.low, close: bar.close };
                flushDay();
            } else {
                current.high = Math.max(current.high, bar.high);
                current.low = Math.min(current.low, bar.low);
                current.close = bar.close;
            }

            if (currentLevels) {
                keys.forEach((key) => result[key].push({ time: bar.time, value: currentLevels[key] }));
            }
        });
        return result;
    }

    // 之字形 ZigZag：价格自最近极值反向 movement 达到 deviationPct% 后确认新的拐点，
    // 输出拐点序列（折线连接相邻拐点）；末端附上当前未确认的最新极值。
    function zigzagSeries(bars, deviationPct) {
        const points = [];
        if (bars.length === 0) {
            return points;
        }

        let direction = 0;
        let extremeIndex = 0;
        let extremePrice = bars[0].close;
        const threshold = deviationPct / 100;
        for (let i = 1; i < bars.length; i += 1) {
            const high = bars[i].high;
            const low = bars[i].low;
            if (direction >= 0 && high > extremePrice) {
                extremePrice = high;
                extremeIndex = i;
                direction = 1;
            } else if (direction <= 0 && low < extremePrice) {
                extremePrice = low;
                extremeIndex = i;
                direction = -1;
            }

            if (direction === 1 && low <= extremePrice * (1 - threshold)) {
                points.push({ time: bars[extremeIndex].time, value: bars[extremeIndex].high });
                direction = -1;
                extremePrice = low;
                extremeIndex = i;
            } else if (direction === -1 && high >= extremePrice * (1 + threshold)) {
                points.push({ time: bars[extremeIndex].time, value: bars[extremeIndex].low });
                direction = 1;
                extremePrice = high;
                extremeIndex = i;
            } else if (direction === 0) {
                if (high >= extremePrice * (1 + threshold)) {
                    direction = 1;
                    extremePrice = high;
                    extremeIndex = i;
                } else if (low <= extremePrice * (1 - threshold)) {
                    direction = -1;
                    extremePrice = low;
                    extremeIndex = i;
                }
            }
        }

        const lastPoint = { time: bars[extremeIndex].time, value: extremePrice };
        if (points.length === 0 || points[points.length - 1].time !== lastPoint.time) {
            points.push(lastPoint);
        }

        return points;
    }

    // 自动支撑/阻力：三分形拐点收集候选价位，按容差聚类计触碰次数，
    // 取现价上下各最强的若干档（返回 { price, kind, touches }）。
    function autoLevels(bars, maxLevels = 6) {
        if (bars.length < 5) {
            return [];
        }

        const candidates = [];
        for (let i = 2; i < bars.length - 2; i += 1) {
            if (bars[i].high > bars[i - 1].high && bars[i].high > bars[i - 2].high
                && bars[i].high > bars[i + 1].high && bars[i].high > bars[i + 2].high) {
                candidates.push(bars[i].high);
            }

            if (bars[i].low < bars[i - 1].low && bars[i].low < bars[i - 2].low
                && bars[i].low < bars[i + 1].low && bars[i].low < bars[i + 2].low) {
                candidates.push(bars[i].low);
            }
        }

        const lastClose = bars[bars.length - 1].close;
        const tolerance = lastClose * 0.0015;
        const clusters = [];
        candidates.forEach((price) => {
            const found = clusters.find((cluster) => Math.abs(cluster.price - price) <= tolerance);
            if (found) {
                found.price = (found.price * found.touches + price) / (found.touches + 1);
                found.touches += 1;
            } else {
                clusters.push({ price, touches: 1 });
            }
        });

        const strong = clusters.filter((cluster) => cluster.touches >= 2);
        const pool = strong.length >= 2 ? strong : clusters;
        const resistances = pool.filter((c) => c.price > lastClose).sort((a, b) => b.touches - a.touches || a.price - b.price);
        const supports = pool.filter((c) => c.price <= lastClose).sort((a, b) => b.touches - a.touches || b.price - a.price);
        const perSide = Math.max(1, Math.floor(maxLevels / 2));
        return [
            ...resistances.slice(0, perSide).map((c) => ({ price: c.price, kind: "resistance", touches: c.touches })),
            ...supports.slice(0, perSide).map((c) => ({ price: c.price, kind: "support", touches: c.touches }))
        ];
    }

    // 平均 K 线（Heikin Ashi）：开盘为上一根平均开收的中点，收盘为当根 OHLC 均值，高低取极值。
    function heikinAshiBars(bars) {
        const result = [];
        let previousOpen = null;
        let previousClose = null;
        bars.forEach((bar) => {
            const close = (bar.open + bar.high + bar.low + bar.close) / 4;
            const open = previousOpen === null ? (bar.open + bar.close) / 2 : (previousOpen + previousClose) / 2;
            result.push({
                time: bar.time,
                open,
                high: Math.max(bar.high, open, close),
                low: Math.min(bar.low, open, close),
                close,
                volume: bar.volume
            });
            previousOpen = open;
            previousClose = close;
        });
        return result;
    }

    // 把日线聚合为周线（W1，按 UTC 周一为周首）或月线（MN，自然月）：组内首开、极值高低、末收、量和。
    function aggregateBars(bars, mode) {
        const result = [];
        let current = null;
        let currentKey = null;
        const keyOf = (time) => {
            const date = new Date(time * 1000);
            if (mode === "MN") {
                return Date.UTC(date.getUTCFullYear(), date.getUTCMonth(), 1);
            }

            const dayStart = Date.UTC(date.getUTCFullYear(), date.getUTCMonth(), date.getUTCDate());
            const weekday = new Date(dayStart).getUTCDay();
            const mondayOffset = (weekday + 6) % 7;
            return dayStart - mondayOffset * 86400000;
        };

        bars.forEach((bar) => {
            const key = keyOf(bar.time);
            if (key !== currentKey) {
                current = {
                    time: key / 1000,
                    open: bar.open,
                    high: bar.high,
                    low: bar.low,
                    close: bar.close,
                    volume: bar.volume || 0
                };
                result.push(current);
                currentKey = key;
            } else {
                current.high = Math.max(current.high, bar.high);
                current.low = Math.min(current.low, bar.low);
                current.close = bar.close;
                current.volume += bar.volume || 0;
            }
        });
        return result;
    }

    // 累积/派发线 A/D 的数值版（供蔡金震荡复用）：量价位置乘成交量后累计。
    function adlValues(bars) {
        const values = new Array(bars.length).fill(0);
        let cumulative = 0;
        bars.forEach((bar, index) => {
            const range = bar.high - bar.low;
            const volume = Number.isFinite(bar.volume) ? bar.volume : 0;
            if (range > 0) {
                const multiplier = ((bar.close - bar.low) - (bar.high - bar.close)) / range;
                cumulative += multiplier * volume;
            }

            values[index] = cumulative;
        });
        return values;
    }

    // 累积/派发线 A/D（副图）。
    function adlSeries(bars) {
        return toLineData(bars, adlValues(bars));
    }

    // 资金流量指标 MFI：典型价资金流的正负比映射到 0–100（RSI 的量能版）。
    function mfiSeries(bars, period) {
        const values = new Array(bars.length).fill(null);
        const flows = bars.map((bar, index) => {
            if (index === 0) {
                return 0;
            }

            const typical = (bar.high + bar.low + bar.close) / 3;
            const previousTypical = (bars[index - 1].high + bars[index - 1].low + bars[index - 1].close) / 3;
            const volume = Number.isFinite(bar.volume) ? bar.volume : 0;
            const flow = typical * volume;
            return typical > previousTypical ? flow : typical < previousTypical ? -flow : 0;
        });
        for (let i = period; i < bars.length; i += 1) {
            let positive = 0;
            let negative = 0;
            for (let j = i - period + 1; j <= i; j += 1) {
                if (flows[j] > 0) {
                    positive += flows[j];
                } else {
                    negative -= flows[j];
                }
            }

            values[i] = negative === 0 ? 100 : 100 - 100 / (1 + positive / negative);
        }

        return toLineData(bars, values);
    }

    // 动量 Momentum：当前收盘与 period 根前收盘之差。
    function momentumSeries(bars, period) {
        const values = new Array(bars.length).fill(null);
        for (let i = period; i < bars.length; i += 1) {
            values[i] = bars[i].close - bars[i - period].close;
        }

        return toLineData(bars, values);
    }

    // 动量震荡 AO：中间价 5 期与 34 期简单均线之差。
    function aoSeries(bars, fastPeriod, slowPeriod) {
        const medians = bars.map((bar) => (bar.high + bar.low) / 2);
        const fast = smaValues(medians, fastPeriod);
        const slow = smaValues(medians, slowPeriod);
        const values = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (fast[index] !== null && slow[index] !== null) {
                values[index] = fast[index] - slow[index];
            }
        });
        return toLineData(bars, values);
    }

    // TRIX：三重 EMA 的单期变化率（百分数）。
    function trixSeries(bars, period) {
        const closes = closesOf(bars);
        const ema1 = emaValues(closes, period);
        const ema2 = emaValues(ema1.map((value) => value ?? 0), period);
        const ema3 = emaValues(ema2.map((value) => value ?? 0), period);
        const values = new Array(bars.length).fill(null);
        for (let i = 1; i < bars.length; i += 1) {
            if (i >= 3 * period - 2 && ema3[i - 1]) {
                values[i] = (ema3[i] - ema3[i - 1]) / ema3[i - 1] * 100;
            }
        }

        return toLineData(bars, values);
    }

    // 去势价格震荡 DPO：移位收盘减均线，剔除趋势成分。
    function dpoSeries(bars, period) {
        const closes = closesOf(bars);
        const sma = smaValues(closes, period);
        const shift = Math.floor(period / 2) + 1;
        const values = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            const sourceIndex = index - shift;
            if (sourceIndex >= 0 && sma[index] !== null) {
                values[index] = closes[sourceIndex] - sma[index];
            }
        });
        return toLineData(bars, values);
    }

    // 终极震荡指标 UO：三个周期的买压占比按 4:2:1 加权。
    function ultimateOscillatorSeries(bars, fastPeriod, midPeriod, slowPeriod) {
        const values = new Array(bars.length).fill(null);
        const buyingPressure = bars.map((bar, index) => {
            if (index === 0) {
                return 0;
            }

            return bar.close - Math.min(bar.low, bars[index - 1].close);
        });
        const trueRange = bars.map((bar, index) => {
            if (index === 0) {
                return bar.high - bar.low;
            }

            const previousClose = bars[index - 1].close;
            return Math.max(bar.high, previousClose) - Math.min(bar.low, previousClose);
        });
        const average = (period, index) => {
            let bp = 0;
            let tr = 0;
            for (let j = index - period + 1; j <= index; j += 1) {
                bp += buyingPressure[j];
                tr += trueRange[j];
            }

            return tr === 0 ? 0 : bp / tr;
        };
        for (let i = slowPeriod; i < bars.length; i += 1) {
            values[i] = 100 * (4 * average(fastPeriod, i) + 2 * average(midPeriod, i) + average(slowPeriod, i)) / 7;
        }

        return toLineData(bars, values);
    }

    // 蔡金资金流 CMF：period 内资金流乘子与成交量乘积之和除以成交量之和。
    function cmfSeries(bars, period) {
        const values = new Array(bars.length).fill(null);
        for (let i = period - 1; i < bars.length; i += 1) {
            let flowSum = 0;
            let volumeSum = 0;
            for (let j = i - period + 1; j <= i; j += 1) {
                const range = bars[j].high - bars[j].low;
                const volume = Number.isFinite(bars[j].volume) ? bars[j].volume : 0;
                if (range > 0) {
                    flowSum += ((bars[j].close - bars[j].low) - (bars[j].high - bars[j].close)) / range * volume;
                }

                volumeSum += volume;
            }

            values[i] = volumeSum === 0 ? 0 : flowSum / volumeSum;
        }

        return toLineData(bars, values);
    }

    // 蔡金震荡：A/D 线的快慢 EMA 之差。
    function chaikinOscSeries(bars, fastPeriod, slowPeriod) {
        const adl = adlValues(bars);
        const fast = emaValues(adl, fastPeriod);
        const slow = emaValues(adl, slowPeriod);
        const values = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (fast[index] !== null && slow[index] !== null) {
                values[index] = fast[index] - slow[index];
            }
        });
        return toLineData(bars, values);
    }

    // 强力指数 Force Index：收盘涨跌乘成交量后按 period 做 EMA 平滑。
    function forceIndexSeries(bars, period) {
        const raw = bars.map((bar, index) => {
            if (index === 0) {
                return 0;
            }

            const volume = Number.isFinite(bar.volume) ? bar.volume : 0;
            return (bar.close - bars[index - 1].close) * volume;
        });
        return toLineData(bars, emaValues(raw, period));
    }

    // 价格震荡 PPO：MACD 的百分比版，附信号线与柱。
    function ppoSeries(bars, fastPeriod, slowPeriod, signalPeriod) {
        const closes = closesOf(bars);
        const fast = emaValues(closes, fastPeriod);
        const slow = emaValues(closes, slowPeriod);
        const ppoValues = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (fast[index] !== null && slow[index] !== null && slow[index] !== 0) {
                ppoValues[index] = (fast[index] - slow[index]) / slow[index] * 100;
            }
        });

        const points = [];
        const pointIndexes = [];
        ppoValues.forEach((value, index) => {
            if (value !== null) {
                points.push({ time: bars[index].time, value });
                pointIndexes.push(index);
            }
        });

        const signalValues = new Array(bars.length).fill(null);
        if (points.length >= signalPeriod) {
            const signalOnly = emaValues(points.map((point) => point.value), signalPeriod);
            pointIndexes.forEach((barIndex, index) => {
                signalValues[barIndex] = signalOnly[index];
            });
        }

        const histogram = [];
        bars.forEach((bar, index) => {
            if (ppoValues[index] !== null && signalValues[index] !== null) {
                histogram.push({ time: bar.time, value: ppoValues[index] - signalValues[index] });
            }
        });

        return { ppo: points, signal: toLineData(bars, signalValues), histogram };
    }

    // 随机 RSI：先算 RSI，再对 RSI 序列做随机指标并双重平滑（%K / %D）。
    function stochRsiSeries(bars, rsiPeriod, stochPeriod, smoothK, smoothD) {
        const rsiLine = rsiSeries(bars, rsiPeriod);
        const values = new Array(bars.length).fill(null);
        rsiLine.forEach((point) => {
            const index = bars.findIndex((bar) => bar.time === point.time);
            if (index >= 0) {
                values[index] = point.value;
            }
        });

        const rawK = new Array(bars.length).fill(null);
        for (let i = stochPeriod - 1; i < bars.length; i += 1) {
            let highest = -Infinity;
            let lowest = Infinity;
            let valid = true;
            for (let j = i - stochPeriod + 1; j <= i; j += 1) {
                if (values[j] === null) {
                    valid = false;
                    break;
                }

                highest = Math.max(highest, values[j]);
                lowest = Math.min(lowest, values[j]);
            }

            if (valid) {
                rawK[i] = highest === lowest ? 50 : (values[i] - lowest) / (highest - lowest) * 100;
            }
        }

        const smooth = (source, period) => {
            const result = new Array(bars.length).fill(null);
            for (let i = period - 1; i < bars.length; i += 1) {
                let sum = 0;
                let valid = true;
                for (let j = i - period + 1; j <= i; j += 1) {
                    if (source[j] === null) {
                        valid = false;
                        break;
                    }

                    sum += source[j];
                }

                if (valid) {
                    result[i] = sum / period;
                }
            }

            return result;
        };
        const k = smooth(rawK, smoothK);
        const d = smooth(k, smoothD);
        return { k: toLineData(bars, k), d: toLineData(bars, d) };
    }

    // 科波克曲线 Coppock：长短 ROC 之和的加权均线。
    function coppockSeries(bars, longPeriod, shortPeriod, wmaPeriod) {
        const closes = closesOf(bars);
        const sums = new Array(bars.length).fill(null);
        for (let i = longPeriod; i < bars.length; i += 1) {
            if (i >= shortPeriod && closes[i - longPeriod] !== 0 && closes[i - shortPeriod] !== 0) {
                sums[i] = (closes[i] - closes[i - longPeriod]) / closes[i - longPeriod] * 100
                    + (closes[i] - closes[i - shortPeriod]) / closes[i - shortPeriod] * 100;
            }
        }

        const firstValid = sums.findIndex((value) => value !== null);
        if (firstValid < 0) {
            return [];
        }

        const smoothed = wmaValues(sums.map((value) => value ?? 0), wmaPeriod);
        const values = new Array(bars.length).fill(null);
        bars.forEach((bar, index) => {
            if (index >= firstValid + wmaPeriod - 1) {
                values[index] = smoothed[index];
            }
        });
        return toLineData(bars, values);
    }

    // 阿隆指标 Aroon：距窗口内最高/最低的根数折算为 0–100 的上下线。
    function aroonSeries(bars, period) {
        const up = new Array(bars.length).fill(null);
        const down = new Array(bars.length).fill(null);
        for (let i = period; i < bars.length; i += 1) {
            let highestIndex = i - period;
            let lowestIndex = i - period;
            for (let j = i - period; j <= i; j += 1) {
                if (bars[j].high >= bars[highestIndex].high) {
                    highestIndex = j;
                }

                if (bars[j].low <= bars[lowestIndex].low) {
                    lowestIndex = j;
                }
            }

            up[i] = (period - (i - highestIndex)) / period * 100;
            down[i] = (period - (i - lowestIndex)) / period * 100;
        }

        return { up: toLineData(bars, up), down: toLineData(bars, down) };
    }

    // 涡旋指标 Vortex：正负涡旋移动相对真实波幅的 period 累计比。
    function vortexSeries(bars, period) {
        const plus = new Array(bars.length).fill(null);
        const minus = new Array(bars.length).fill(null);
        for (let i = period; i < bars.length; i += 1) {
            let vmPlus = 0;
            let vmMinus = 0;
            let trSum = 0;
            for (let j = i - period + 1; j <= i; j += 1) {
                vmPlus += Math.abs(bars[j].high - bars[j - 1].low);
                vmMinus += Math.abs(bars[j].low - bars[j - 1].high);
                const previousClose = bars[j - 1].close;
                trSum += Math.max(
                    bars[j].high - bars[j].low,
                    Math.abs(bars[j].high - previousClose),
                    Math.abs(bars[j].low - previousClose));
            }

            if (trSum > 0) {
                plus[i] = vmPlus / trSum;
                minus[i] = vmMinus / trSum;
            }
        }

        return { plus: toLineData(bars, plus), minus: toLineData(bars, minus) };
    }

    // 线性回归通道：对给定 K 线段的收盘价按序号做最小二乘拟合，
    // 返回首末拟合价与残差标准差（通道半宽取 2σ）；不足 2 根返回 null。
    function regressionChannel(bars) {
        if (!bars || bars.length < 2) {
            return null;
        }

        const count = bars.length;
        const meanX = (count - 1) / 2;
        let meanY = 0;
        bars.forEach((bar) => {
            meanY += bar.close;
        });

        meanY /= count;
        let numerator = 0;
        let denominator = 0;
        bars.forEach((bar, index) => {
            numerator += (index - meanX) * (bar.close - meanY);
            denominator += (index - meanX) ** 2;
        });

        const slope = denominator === 0 ? 0 : numerator / denominator;
        const startPrice = meanY - slope * meanX;
        let squared = 0;
        bars.forEach((bar, index) => {
            squared += (bar.close - (startPrice + slope * index)) ** 2;
        });

        return {
            firstTime: bars[0].time,
            lastTime: bars[count - 1].time,
            startPrice,
            endPrice: startPrice + slope * (count - 1),
            sigma: Math.sqrt(squared / count)
        };
    }

    // 均线交叉信号：快 EMA 上穿慢 EMA 为金叉（golden）、下穿为死叉（dead），
    // 返回 [{ time, kind }]，供图表在对应 K 线处打标记。
    function emaCrossSignals(bars, fastPeriod, slowPeriod) {
        const closes = closesOf(bars);
        const fast = emaValues(closes, fastPeriod);
        const slow = emaValues(closes, slowPeriod);
        const signals = [];
        for (let i = 1; i < bars.length; i += 1) {
            if (fast[i] === null || slow[i] === null || fast[i - 1] === null || slow[i - 1] === null) {
                continue;
            }

            if (fast[i - 1] <= slow[i - 1] && fast[i] > slow[i]) {
                signals.push({ time: bars[i].time, kind: "golden" });
            } else if (fast[i - 1] >= slow[i - 1] && fast[i] < slow[i]) {
                signals.push({ time: bars[i].time, kind: "dead" });
            }
        }

        return signals;
    }

    // K 线形态识别（只认强形态）：吞没、锤子、射击之星、早晨之星、黄昏之星。
    // 返回 [{ time, name, direction }]，direction 为 bullish / bearish。
    function patternSignals(bars) {
        const results = [];
        const body = (bar) => Math.abs(bar.close - bar.open);
        const range = (bar) => bar.high - bar.low;
        for (let i = 1; i < bars.length; i += 1) {
            const bar = bars[i];
            const previous = bars[i - 1];
            const barRange = range(bar);
            if (barRange <= 0) {
                continue;
            }

            // 吞没：当根实体完全覆盖前一根实体且方向相反。
            if (previous.close < previous.open && bar.close > bar.open
                && bar.close >= previous.open && bar.open <= previous.close && body(bar) > body(previous)) {
                results.push({ time: bar.time, name: "看涨吞没", direction: "bullish" });
                continue;
            }

            if (previous.close > previous.open && bar.close < bar.open
                && bar.open >= previous.close && bar.close <= previous.open && body(bar) > body(previous)) {
                results.push({ time: bar.time, name: "看跌吞没", direction: "bearish" });
                continue;
            }

            const upperShadow = bar.high - Math.max(bar.open, bar.close);
            const lowerShadow = Math.min(bar.open, bar.close) - bar.low;
            // 锤子：下影至少为实体两倍、上影短，出现在下跌后更可靠（此处不判前置趋势）。
            if (body(bar) > 0 && lowerShadow >= 2 * body(bar) && upperShadow <= 0.3 * barRange) {
                results.push({ time: bar.time, name: "锤子线", direction: "bullish" });
                continue;
            }

            // 射击之星：上影至少为实体两倍、下影短。
            if (body(bar) > 0 && upperShadow >= 2 * body(bar) && lowerShadow <= 0.3 * barRange) {
                results.push({ time: bar.time, name: "射击之星", direction: "bearish" });
                continue;
            }

            // 三连形态：早晨之星 / 黄昏之星（中间一根为小实体或十字星）。
            if (i >= 2) {
                const first = bars[i - 2];
                const middle = bars[i - 1];
                if (body(first) > 0 && range(middle) > 0 && body(middle) <= 0.3 * body(first)) {
                    if (first.close < first.open && bar.close > bar.open
                        && bar.close >= (first.open + first.close) / 2 && middle.close < first.close) {
                        results.push({ time: bar.time, name: "早晨之星", direction: "bullish" });
                        continue;
                    }

                    if (first.close > first.open && bar.close < bar.open
                        && bar.close <= (first.open + first.close) / 2 && middle.close > first.close) {
                        results.push({ time: bar.time, name: "黄昏之星", direction: "bearish" });
                        continue;
                    }
                }
            }
        }

        return results;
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
        rocSeries,
        wmaSeries,
        demaSeries,
        temaSeries,
        hmaSeries,
        ichimokuSeries,
        keltnerSeries,
        envelopesSeries,
        pivotSeries,
        zigzagSeries,
        autoLevels,
        heikinAshiBars,
        aggregateBars,
        adlSeries,
        mfiSeries,
        momentumSeries,
        aoSeries,
        trixSeries,
        dpoSeries,
        ultimateOscillatorSeries,
        cmfSeries,
        chaikinOscSeries,
        forceIndexSeries,
        ppoSeries,
        stochRsiSeries,
        coppockSeries,
        aroonSeries,
        vortexSeries,
        regressionChannel,
        emaCrossSignals,
        patternSignals
    };
})();
