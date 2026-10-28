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
