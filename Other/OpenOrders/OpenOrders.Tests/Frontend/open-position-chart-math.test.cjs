const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 加载真实的图表指标计算文件（无 DOM 依赖），验证 SMA、布林带、RSI 与 MACD 的数值口径。
const mathPath = path.join(__dirname, '..', '..', 'OpenOrders', 'wwwroot', 'js', 'open-position-chart-math.js');
const context = { window: {} };
vm.createContext(context);
vm.runInContext(fs.readFileSync(mathPath, 'utf8'), context);
const math = context.window.OpenOrdersChartMath;

function makeBars(closes) {
    return closes.map((close, index) => ({
        time: 1700000000 + index * 3600,
        open: close,
        high: close,
        low: close,
        close,
        volume: 0
    }));
}

test('SMA 在窗口满后给出正确的均值且时间对齐', () => {
    const bars = makeBars([1, 2, 3, 4, 5, 6]);
    const data = math.smaSeries(bars, 3);
    assert.equal(data.length, 4);
    assert.equal(data[0].time, bars[2].time);
    assert.equal(data[0].value, 2);
    assert.equal(data[3].value, 5);
});

test('数据不足一个窗口时 SMA 为空', () => {
    assert.equal(math.smaSeries(makeBars([1, 2]), 20).length, 0);
});

test('布林带中轨等于 SMA，上下轨关于中轨对称', () => {
    const bars = makeBars([2, 2, 2, 2, 2, 4, 4, 4, 4, 4]);
    const bands = math.bollingerSeries(bars, 5, 2);
    const sma = math.smaSeries(bars, 5);
    assert.equal(bands.middle.length, sma.length);
    bands.middle.forEach((point, index) => {
        assert.equal(point.value, sma[index].value);
        const upperGap = bands.upper[index].value - point.value;
        const lowerGap = point.value - bands.lower[index].value;
        assert.ok(Math.abs(upperGap - lowerGap) < 1e-9);
        assert.ok(upperGap >= 0);
    });
});

test('RSI 在连续上涨时为 100，连续下跌时为 0', () => {
    const rising = makeBars(Array.from({ length: 30 }, (_, i) => 100 + i));
    const rsiUp = math.rsiSeries(rising, 14);
    assert.ok(rsiUp.length > 0);
    assert.equal(rsiUp[rsiUp.length - 1].value, 100);

    const falling = makeBars(Array.from({ length: 30 }, (_, i) => 100 - i));
    const rsiDown = math.rsiSeries(falling, 14);
    assert.ok(rsiDown.length > 0);
    assert.equal(rsiDown[rsiDown.length - 1].value, 0);
});

test('MACD 三条线时间对齐且柱等于 MACD 减信号线', () => {
    const bars = makeBars(Array.from({ length: 60 }, (_, i) => 100 + Math.sin(i / 5) * 3 + i * 0.1));
    const result = math.macdSeries(bars, 12, 26, 9);
    assert.ok(result.macd.length > 0);
    assert.ok(result.signal.length > 0);
    assert.ok(result.histogram.length > 0);
    const macdByTime = new Map(result.macd.map((point) => [point.time, point.value]));
    const signalByTime = new Map(result.signal.map((point) => [point.time, point.value]));
    result.histogram.forEach((point) => {
        const expected = macdByTime.get(point.time) - signalByTime.get(point.time);
        assert.ok(Math.abs(point.value - expected) < 1e-9);
    });
});

test('WMA 按线性权重加权，最新值权重最大', () => {
    const bars = makeBars([1, 2, 3]);
    const data = math.wmaSeries(bars, 3);
    assert.equal(data.length, 1);
    assert.ok(Math.abs(data[0].value - 14 / 6) < 1e-9);
});

test('Heikin Ashi 首根开盘为开收均值，收盘恒为 OHLC 均值', () => {
    const bars = [
        { time: 1700000000, open: 10, high: 14, low: 8, close: 12, volume: 5 },
        { time: 1700003600, open: 12, high: 16, low: 11, close: 15, volume: 6 }
    ];
    const ha = math.heikinAshiBars(bars);
    assert.equal(ha.length, 2);
    assert.equal(ha[0].open, 11);
    assert.equal(ha[0].close, 11);
    assert.equal(ha[1].open, 11);
    assert.equal(ha[1].close, 13.5);
    assert.ok(ha[1].high >= Math.max(ha[1].open, ha[1].close));
    assert.ok(ha[1].low <= Math.min(ha[1].open, ha[1].close));
});

test('日线聚合为周线：同周合并、量求和、时间为周一零点', () => {
    // 2026-11-02 是周一，11-03 周二同周，11-09 为下周一（UTC 时间戳）。
    const day = 86400;
    const monday = Date.UTC(2026, 10, 2) / 1000;
    const bars = [
        { time: monday, open: 1, high: 3, low: 0.5, close: 2, volume: 10 },
        { time: monday + day, open: 2, high: 4, low: 1.5, close: 3, volume: 20 },
        { time: monday + 7 * day, open: 3, high: 5, low: 2.5, close: 4, volume: 30 }
    ];
    const weekly = math.aggregateBars(bars, 'W1');
    assert.equal(weekly.length, 2);
    assert.equal(weekly[0].time, monday);
    assert.equal(weekly[0].open, 1);
    assert.equal(weekly[0].high, 4);
    assert.equal(weekly[0].low, 0.5);
    assert.equal(weekly[0].close, 3);
    assert.equal(weekly[0].volume, 30);
    const monthly = math.aggregateBars(bars, 'MN');
    assert.equal(monthly.length, 1);
    assert.equal(monthly[0].close, 4);
});

test('枢轴点在同一 UTC 日内恒定，次日切换为按前日高低收计算', () => {
    const dayStart = Date.UTC(2026, 10, 2) / 1000;
    const bars = [];
    for (let h = 0; h < 24; h += 1) {
        bars.push({ time: dayStart + h * 3600, open: 100, high: 110, low: 90, close: 100, volume: 1 });
    }
    for (let h = 0; h < 24; h += 1) {
        bars.push({ time: dayStart + 86400 + h * 3600, open: 100, high: 108, low: 92, close: 104, volume: 1 });
    }
    const pivots = math.pivotSeries(bars);
    assert.equal(pivots.p.length, 24);
    assert.ok(pivots.p.every((point) => Math.abs(point.value - 100) < 1e-9));
    assert.equal(pivots.p[0].time, bars[24].time);
    assert.ok(Math.abs(pivots.r1[0].value - 110) < 1e-9);
    assert.ok(Math.abs(pivots.s1[0].value - 90) < 1e-9);
});

test('一目均衡表先行带按位移期写到未来下标时间', () => {
    const bars = makeBars(Array.from({ length: 120 }, (_, i) => 100 + Math.sin(i / 6) * 5));
    const result = math.ichimokuSeries(bars, 9, 26, 52, 26);
    assert.ok(result.tenkan.length > 0);
    assert.ok(result.senkouA.length > 0);
    assert.equal(result.senkouA[0].time, bars[25 + 26].time);
    assert.ok(result.chikou.length > 0);
    assert.equal(result.chikou[0].time, bars[0].time);
});

test('肯特纳通道上轨恒高于中轨、下轨恒低于中轨', () => {
    const bars = makeBars(Array.from({ length: 80 }, (_, i) => 100 + Math.sin(i / 4) * 6 + i * 0.05));
    bars.forEach((bar, i) => { bar.high = bar.close + 1; bar.low = bar.close - 1; });
    const result = math.keltnerSeries(bars, 20, 10, 2);
    assert.ok(result.middle.length > 0);
    result.middle.forEach((point, index) => {
        assert.ok(result.upper[index].value > point.value);
        assert.ok(result.lower[index].value < point.value);
    });
});

test('ZigZag 拐点高低交替且偏离达到阈值', () => {
    const closes = [100, 103, 106, 103, 100, 97, 100, 104, 108];
    const bars = closes.map((close, index) => ({
        time: 1700000000 + index * 3600, open: close, high: close, low: close, close, volume: 0
    }));
    const points = math.zigzagSeries(bars, 3);
    assert.ok(points.length >= 2);
    assert.equal(points[0].value, 106);
});

test('MFI 恒在 0 到 100 之间，自动支撑阻力返回现价两侧档位', () => {
    const bars = makeBars(Array.from({ length: 80 }, (_, i) => 100 + Math.sin(i / 5) * 8));
    bars.forEach((bar, i) => { bar.high = bar.close + 1.5; bar.low = bar.close - 1.5; bar.volume = 10 + i; });
    const mfi = math.mfiSeries(bars, 14);
    assert.ok(mfi.length > 0);
    mfi.forEach((point) => assert.ok(point.value >= 0 && point.value <= 100));
    const levels = math.autoLevels(bars, 6);
    assert.ok(levels.length > 0);
    levels.forEach((level) => assert.ok(level.touches >= 1 && (level.kind === 'support' || level.kind === 'resistance')));
});

test('线性回归通道对完美线性收盘拟合精确且 sigma 为 0', () => {
    const bars = makeBars([1, 2, 3, 4]);
    const result = math.regressionChannel(bars);
    assert.ok(result);
    assert.equal(result.startPrice, 1);
    assert.equal(result.endPrice, 4);
    assert.equal(result.sigma, 0);
    assert.equal(result.firstTime, bars[0].time);
    assert.equal(math.regressionChannel(makeBars([5])), null);
});

test('EMA 交叉信号在单调转折数据上恰好产生一次金叉', () => {
    const closes = [];
    for (let i = 0; i < 40; i += 1) closes.push(100 - i);
    for (let i = 1; i <= 40; i += 1) closes.push(60 + i * 2);
    const signals = math.emaCrossSignals(makeBars(closes), 5, 10);
    assert.equal(signals.filter((item) => item.kind === 'golden').length, 1);
    assert.equal(signals.filter((item) => item.kind === 'dead').length, 0);
});

test('K 线形态能识别看涨吞没与锤子线', () => {
    const t = 1700000000;
    const engulf = [
        { time: t, open: 100, high: 101, low: 94, close: 95, volume: 1 },
        { time: t + 3600, open: 94, high: 103, low: 93, close: 102, volume: 1 }
    ];
    const found1 = math.patternSignals(engulf);
    assert.ok(found1.some((item) => item.name === '看涨吞没'));
    const hammer = [
        { time: t, open: 100, high: 101, low: 99, close: 100.5, volume: 1 },
        { time: t + 3600, open: 100, high: 100.6, low: 96, close: 100.4, volume: 1 }
    ];
    const found2 = math.patternSignals(hammer);
    assert.ok(found2.some((item) => item.name === '锤子线'));
});
