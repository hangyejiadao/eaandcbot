// 开仓页行情图表：用 Lightweight Charts 绘制当前用户 MT5 的真实 K 线，
// 品种跟随开仓表单的选择，周期可切换，最新 K 线每 5 秒增量刷新。
// 指标按页面保存的默认指标设置（原 TradingView 指标编号）映射为本地计算的
// SMA、布林带、RSI 与 MACD。
(() => {
    "use strict";

    const container = document.getElementById("mt5Chart");
    const statusEl = document.getElementById("chartStatus");
    const symbolSelect = document.getElementById("Symbol");
    if (!container) {
        return;
    }

    function setStatus(text) {
        if (statusEl) {
            statusEl.textContent = text;
        }
    }

    if (!window.LightweightCharts || !window.OpenOrdersChartMath) {
        setStatus("图表库加载失败，请刷新页面重试。");
        return;
    }

    const math = window.OpenOrdersChartMath;
    const upColor = "#26a69a";
    const downColor = "#ef5350";

    let savedStudies = [];
    try {
        savedStudies = JSON.parse(container.dataset.studies ?? "[]");
    } catch {
        savedStudies = [];
    }

    const studySet = new Set(Array.isArray(savedStudies) ? savedStudies : []);
    const showSma = studySet.has("STD;SMA");
    const showBollinger = studySet.has("STD;Bollinger%20Bands");
    const showRsi = studySet.has("STD;RSI");
    const showMacd = studySet.has("STD;MACD");

    const chart = LightweightCharts.createChart(container, {
        autoSize: true,
        layout: {
            background: { type: "solid", color: "#0f0f0f" },
            textColor: "#d1d4dc",
            fontSize: 12,
            attributionLogo: false
        },
        grid: {
            vertLines: { color: "rgba(242, 242, 242, 0.08)" },
            horzLines: { color: "rgba(242, 242, 242, 0.08)" }
        },
        rightPriceScale: { borderColor: "#343a40" },
        timeScale: { borderColor: "#343a40", timeVisible: true, secondsVisible: false }
    });

    const candleSeries = chart.addSeries(LightweightCharts.CandlestickSeries, {
        upColor,
        downColor,
        borderVisible: false,
        wickUpColor: upColor,
        wickDownColor: downColor
    }, 0);
    chart.priceScale("right").applyOptions({ scaleMargins: { top: 0.06, bottom: 0.18 } });

    const volumeSeries = chart.addSeries(LightweightCharts.HistogramSeries, {
        priceFormat: { type: "volume" },
        priceScaleId: ""
    }, 0);
    chart.priceScale("").applyOptions({ scaleMargins: { top: 0.84, bottom: 0 } });

    const lineOptions = {
        lineWidth: 1,
        priceLineVisible: false,
        lastValueVisible: false,
        crosshairMarkerVisible: false
    };

    let smaSeries = null;
    let bollingerSeriesSet = null;
    if (showSma) {
        smaSeries = chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#f7b924" }, 0);
    }

    if (showBollinger) {
        bollingerSeriesSet = {
            upper: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "rgba(110, 168, 254, 0.7)" }, 0),
            middle: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "rgba(110, 168, 254, 0.95)" }, 0),
            lower: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "rgba(110, 168, 254, 0.7)" }, 0)
        };
    }

    let nextPaneIndex = 1;
    let rsiSeries = null;
    if (showRsi) {
        chart.addPane();
        rsiSeries = chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#b39ddb", lastValueVisible: true }, nextPaneIndex);
        nextPaneIndex += 1;
        rsiSeries.createPriceLine({ price: 70, color: "rgba(239, 83, 80, 0.6)", lineWidth: 1, lineStyle: 2, axisLabelVisible: true, title: "70" });
        rsiSeries.createPriceLine({ price: 30, color: "rgba(38, 166, 154, 0.6)", lineWidth: 1, lineStyle: 2, axisLabelVisible: true, title: "30" });
    }

    let macdSeriesSet = null;
    if (showMacd) {
        chart.addPane();
        macdSeriesSet = {
            histogram: chart.addSeries(LightweightCharts.HistogramSeries, { priceLineVisible: false, lastValueVisible: false }, nextPaneIndex),
            macd: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#6ea8fe" }, nextPaneIndex),
            signal: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#f7b924" }, nextPaneIndex)
        };
        nextPaneIndex += 1;
    }

    const state = {
        symbol: "",
        timeframe: "H1",
        bars: [],
        loading: false,
        generation: 0
    };

    // 记录每个线序列已应用的最后时间，增量 update 时只补该时间之后的点，
    // 避免向 Lightweight Charts 传入早于现有数据的时间而报错。
    const lastAppliedTime = new Map();

    function volumePoint(bar) {
        return {
            time: bar.time,
            value: bar.volume,
            color: bar.close >= bar.open ? "rgba(38, 166, 154, 0.5)" : "rgba(239, 83, 80, 0.5)"
        };
    }

    function hasVolume() {
        return state.bars.some((bar) => bar.volume > 0);
    }

    function computeIndicators() {
        const bars = state.bars;
        return {
            sma: showSma ? math.smaSeries(bars, 20) : null,
            bollinger: showBollinger ? math.bollingerSeries(bars, 20, 2) : null,
            rsi: showRsi ? math.rsiSeries(bars, 14) : null,
            macd: showMacd ? math.macdSeries(bars, 12, 26, 9) : null
        };
    }

    function setLineData(series, data) {
        if (!series || !data) {
            return;
        }

        series.setData(data);
        lastAppliedTime.set(series, data.length > 0 ? data[data.length - 1].time : 0);
    }

    function updateLineData(series, data, fromTime) {
        if (!series || !data) {
            return;
        }

        const lastTime = lastAppliedTime.get(series) ?? 0;
        data.forEach((point) => {
            if (point.time >= fromTime && point.time >= lastTime) {
                series.update(point);
                lastAppliedTime.set(series, point.time);
            }
        });
    }

    function applyFull() {
        const bars = state.bars;
        candleSeries.setData(bars);
        volumeSeries.setData(hasVolume() ? bars.map(volumePoint) : []);
        const indicators = computeIndicators();
        setLineData(smaSeries, indicators.sma);
        if (bollingerSeriesSet && indicators.bollinger) {
            setLineData(bollingerSeriesSet.upper, indicators.bollinger.upper);
            setLineData(bollingerSeriesSet.middle, indicators.bollinger.middle);
            setLineData(bollingerSeriesSet.lower, indicators.bollinger.lower);
        }

        setLineData(rsiSeries, indicators.rsi);
        if (macdSeriesSet && indicators.macd) {
            setLineData(macdSeriesSet.macd, indicators.macd.macd);
            setLineData(macdSeriesSet.signal, indicators.macd.signal);
            setLineData(macdSeriesSet.histogram, indicators.macd.histogram.map((point) => ({
                ...point,
                color: point.value >= 0 ? "rgba(38, 166, 154, 0.5)" : "rgba(239, 83, 80, 0.5)"
            })));
        }

        chart.timeScale().fitContent();
    }

    function applyIncremental(changedBars, fromTime) {
        changedBars.forEach((bar) => {
            candleSeries.update(bar);
            if (hasVolume()) {
                volumeSeries.update(volumePoint(bar));
            }
        });

        const indicators = computeIndicators();
        updateLineData(smaSeries, indicators.sma, fromTime);
        if (bollingerSeriesSet && indicators.bollinger) {
            updateLineData(bollingerSeriesSet.upper, indicators.bollinger.upper, fromTime);
            updateLineData(bollingerSeriesSet.middle, indicators.bollinger.middle, fromTime);
            updateLineData(bollingerSeriesSet.lower, indicators.bollinger.lower, fromTime);
        }

        updateLineData(rsiSeries, indicators.rsi, fromTime);
        if (macdSeriesSet && indicators.macd) {
            updateLineData(macdSeriesSet.macd, indicators.macd.macd, fromTime);
            updateLineData(macdSeriesSet.signal, indicators.macd.signal, fromTime);
            updateLineData(macdSeriesSet.histogram, indicators.macd.histogram.map((point) => ({
                ...point,
                color: point.value >= 0 ? "rgba(38, 166, 154, 0.5)" : "rgba(239, 83, 80, 0.5)"
            })), fromTime);
        }
    }

    async function fetchBars(count) {
        const url = `/api/market/chart-history?symbol=${encodeURIComponent(state.symbol)}&timeframe=${encodeURIComponent(state.timeframe)}&count=${count}`;
        const response = await fetch(url, {
            cache: "no-store",
            credentials: "same-origin",
            headers: { Accept: "application/json" }
        });
        if (response.status === 401) {
            const returnUrl = `${window.location.pathname}${window.location.search}`;
            window.location.assign(`/Account/Login?ReturnUrl=${encodeURIComponent(returnUrl)}`);
            throw new Error("登录已过期，正在跳转到登录页。");
        }

        const payload = await response.json().catch(() => null);
        if (!response.ok) {
            throw new Error(payload?.error || `读取失败（HTTP ${response.status}）`);
        }

        return Array.isArray(payload) ? payload : [];
    }

    async function loadFull() {
        if (!state.symbol || state.loading) {
            return;
        }

        state.loading = true;
        const generation = state.generation + 1;
        state.generation = generation;
        setStatus(`${state.symbol} · ${state.timeframe} · 正在加载 K 线…`);
        try {
            const bars = await fetchBars(300);
            if (generation !== state.generation) {
                return;
            }

            state.bars = bars;
            if (bars.length === 0) {
                applyFull();
                setStatus(`${state.symbol} · ${state.timeframe} · 暂无 K 线数据`);
                return;
            }

            applyFull();
            setStatus(`${state.symbol} · ${state.timeframe} · MT5 行情`);
        } catch (error) {
            if (generation === state.generation) {
                setStatus(`K 线加载失败：${error.message}`);
            }
        } finally {
            if (generation === state.generation) {
                state.loading = false;
            }
        }
    }

    async function refreshTail() {
        if (!state.symbol || state.loading || document.hidden) {
            return;
        }

        state.loading = true;
        const generation = state.generation;
        try {
            const tail = await fetchBars(5);
            if (generation !== state.generation || tail.length === 0 || state.bars.length === 0) {
                return;
            }

            const lastTime = state.bars[state.bars.length - 1].time;
            const changed = [];
            tail.forEach((bar) => {
                if (bar.time > lastTime) {
                    state.bars.push(bar);
                    changed.push(bar);
                } else if (bar.time === lastTime) {
                    state.bars[state.bars.length - 1] = bar;
                    changed.push(bar);
                }
            });

            if (changed.length > 0) {
                applyIncremental(changed, changed[0].time);
            }
        } catch {
            // 增量刷新失败不打扰用户，下一个周期会重试；整表加载失败才提示。
        } finally {
            if (generation === state.generation) {
                state.loading = false;
            }
        }
    }

    function currentSymbol() {
        return (symbolSelect?.value ?? "").trim();
    }

    function maybeSwitchSymbol() {
        const symbol = currentSymbol();
        if (symbol && symbol !== state.symbol) {
            state.symbol = symbol;
            state.bars = [];
            loadFull();
        }
    }

    symbolSelect?.addEventListener("change", maybeSwitchSymbol);
    window.setInterval(maybeSwitchSymbol, 1500);
    maybeSwitchSymbol();

    document.querySelectorAll(".chart-tf-btn").forEach((button) => {
        button.addEventListener("click", () => {
            const timeframe = button.dataset.tf ?? "H1";
            if (timeframe === state.timeframe) {
                return;
            }

            state.timeframe = timeframe;
            document.querySelectorAll(".chart-tf-btn").forEach((item) => {
                item.classList.toggle("active", item === button);
            });
            chart.timeScale().applyOptions({ timeVisible: timeframe !== "D1" });
            loadFull();
        });
    });

    window.setInterval(refreshTail, 5000);
})();
