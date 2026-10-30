// 开仓页行情图表：用 Lightweight Charts 绘制当前用户 MT5 的真实 K 线，
// 品种跟随开仓表单的选择，周期可切换，最新 K 线经 WebSocket 收到应答后立即续发请求、不断循环刷新；
// 向左拖动接近已加载范围左边缘时，自动向前补载更早一批历史 K 线。
// 工具栏「十字光标」开启后，触摸拖动不再平移图表，改为十字光标实时跟随手指（或鼠标）移动，方便在手机上读价。
// 工具栏「指标」可在图上实时开关本地计算的 SMA、布林带、RSI 与 MACD（选择记在浏览器里）；
// 工具栏「画线」提供趋势线与水平线两种基础画线，按品种和周期保存在浏览器里。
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

    // 当前开启的指标集合（sma / bollinger / rsi / macd），由工具栏「指标」菜单实时开关，
    // 选择保存在浏览器本地存储里，下次打开页面保持。
    const studyStorageKey = "openorders.chartStudies";
    const knownStudies = ["sma", "bollinger", "rsi", "macd"];
    const activeStudies = new Set();
    try {
        const savedStudies = JSON.parse(window.localStorage.getItem(studyStorageKey) ?? "[]");
        if (Array.isArray(savedStudies)) {
            savedStudies.forEach((item) => {
                if (knownStudies.includes(item)) {
                    activeStudies.add(item);
                }
            });
        }
    } catch {
        // 本地存储不可用时默认不开指标，仅本次会话内可切换。
    }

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
        timeScale: { borderColor: "#343a40", timeVisible: true, secondsVisible: false },
        // 十字光标用 Normal 模式：交点精确落在指针位置并实时跟随，不吸附到最近的 K 线。
        crosshair: { mode: LightweightCharts.CrosshairMode.Normal }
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
    let rsiSeries = null;
    let macdSeriesSet = null;
    let rsiPaneIndex = -1;
    let macdPaneIndex = -1;

    // 移除一个指标序列并清掉它的增量应用记录。
    function removeSeriesTracked(series) {
        if (!series) {
            return;
        }

        chart.removeSeries(series);
        lastAppliedTime.delete(series);
    }

    // 按当前开启集合同步指标序列：主图指标直接增删序列；副图窗格（RSI、MACD）
    // 按固定顺序整体重建，保证窗格序号稳定、开关任意组合都不会错位。
    function syncStudySeries() {
        if (activeStudies.has("sma")) {
            if (!smaSeries) {
                smaSeries = chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#f7b924" }, 0);
            }
        } else {
            removeSeriesTracked(smaSeries);
            smaSeries = null;
        }

        if (activeStudies.has("bollinger")) {
            if (!bollingerSeriesSet) {
                bollingerSeriesSet = {
                    upper: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "rgba(110, 168, 254, 0.7)" }, 0),
                    middle: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "rgba(110, 168, 254, 0.95)" }, 0),
                    lower: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "rgba(110, 168, 254, 0.7)" }, 0)
                };
            }
        } else if (bollingerSeriesSet) {
            removeSeriesTracked(bollingerSeriesSet.upper);
            removeSeriesTracked(bollingerSeriesSet.middle);
            removeSeriesTracked(bollingerSeriesSet.lower);
            bollingerSeriesSet = null;
        }

        if (rsiSeries) {
            removeSeriesTracked(rsiSeries);
            rsiSeries = null;
        }

        if (macdSeriesSet) {
            removeSeriesTracked(macdSeriesSet.histogram);
            removeSeriesTracked(macdSeriesSet.macd);
            removeSeriesTracked(macdSeriesSet.signal);
            macdSeriesSet = null;
        }

        [rsiPaneIndex, macdPaneIndex]
            .filter((paneIndex) => paneIndex > 0)
            .sort((a, b) => b - a)
            .forEach((paneIndex) => chart.removePane(paneIndex));
        rsiPaneIndex = -1;
        macdPaneIndex = -1;

        if (activeStudies.has("rsi")) {
            chart.addPane();
            rsiPaneIndex = chart.panes().length - 1;
            chart.panes()[rsiPaneIndex].setStretchFactor(0.32);
            rsiSeries = chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#b39ddb", lastValueVisible: true }, rsiPaneIndex);
            rsiSeries.createPriceLine({ price: 70, color: "rgba(239, 83, 80, 0.6)", lineWidth: 1, lineStyle: 2, axisLabelVisible: true, title: "70" });
            rsiSeries.createPriceLine({ price: 30, color: "rgba(38, 166, 154, 0.6)", lineWidth: 1, lineStyle: 2, axisLabelVisible: true, title: "30" });
        }

        if (activeStudies.has("macd")) {
            chart.addPane();
            macdPaneIndex = chart.panes().length - 1;
            chart.panes()[macdPaneIndex].setStretchFactor(0.32);
            macdSeriesSet = {
                histogram: chart.addSeries(LightweightCharts.HistogramSeries, { priceLineVisible: false, lastValueVisible: false }, macdPaneIndex),
                macd: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#6ea8fe" }, macdPaneIndex),
                signal: chart.addSeries(LightweightCharts.LineSeries, { ...lineOptions, color: "#f7b924" }, macdPaneIndex)
            };
        }
    }

    syncStudySeries();

    const state = {
        symbol: "",
        timeframe: "H1",
        bars: [],
        loading: false,
        generation: 0,
        // 向左翻页补载更早历史的状态：正在补载、已确认没有更早数据、上次整表加载完成时间。
        loadingHistory: false,
        historyExhausted: false,
        lastFullLoadAt: 0,
        // 尾根增量刷新正在进行（与整表加载的 loading 分开，避免两者互相误挡）。
        tailRunning: false
    };

    // 记录每个线序列已应用的最后时间，增量 update 时只补该时间之后的点，
    // 避免向 Lightweight Charts 传入早于现有数据的时间而报错。
    const lastAppliedTime = new Map();

    // 画线层（脚本后段）初始化完成后置真；品种切换在画线层就绪前只加载数据、不碰画线集。
    let drawingsReady = false;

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
            sma: activeStudies.has("sma") ? math.smaSeries(bars, 20) : null,
            bollinger: activeStudies.has("bollinger") ? math.bollingerSeries(bars, 20, 2) : null,
            rsi: activeStudies.has("rsi") ? math.rsiSeries(bars, 14) : null,
            macd: activeStudies.has("macd") ? math.macdSeries(bars, 12, 26, 9) : null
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

    function applyAllSeries() {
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

        redrawDrawings();
    }

    function applyFull() {
        applyAllSeries();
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

        redrawDrawings();
    }

    async function fetchBarsHttp(count, before = null) {
        let url = `/api/market/chart-history?symbol=${encodeURIComponent(state.symbol)}&timeframe=${encodeURIComponent(state.timeframe)}&count=${count}`;
        if (before) {
            url += `&before=${before}`;
        }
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

    // K 线主通道：浏览器连站点的 /eawebsocket 中转端点，把 EA 的成帧协议直发给 EA
    // （站点经它与 EA 的唯一连接转发），应答按请求编号回帧。通道不可用时退回 HTTP 接口。
    const chartChannel = {
        socket: null,
        connecting: null,
        pending: null,
        sequence: 0
    };

    function chartSocketUrl() {
        const scheme = window.location.protocol === "https:" ? "wss:" : "ws:";
        return `${scheme}//${window.location.host}/eawebsocket`;
    }

    function rejectChartPending(error) {
        if (!chartChannel.pending) {
            return;
        }

        const pending = chartChannel.pending;
        chartChannel.pending = null;
        window.clearTimeout(pending.timer);
        pending.reject(error);
    }

    function ensureChartSocket() {
        if (chartChannel.socket && chartChannel.socket.readyState === WebSocket.OPEN) {
            return Promise.resolve(chartChannel.socket);
        }

        if (chartChannel.connecting) {
            return chartChannel.connecting;
        }

        chartChannel.connecting = new Promise((resolve, reject) => {
            let socket;
            try {
                socket = new WebSocket(chartSocketUrl());
            } catch (error) {
                chartChannel.connecting = null;
                reject(error);
                return;
            }

            chartChannel.socket = socket;
            socket.addEventListener("open", () => {
                chartChannel.connecting = null;
                resolve(socket);
            });
            socket.addEventListener("message", (event) => {
                const text = typeof event.data === "string" ? event.data : "";
                const newline = text.indexOf("\n");
                if (newline <= 0 || !chartChannel.pending) {
                    return;
                }

                const id = text.slice(0, newline);
                if (id !== chartChannel.pending.id) {
                    return;
                }

                const pending = chartChannel.pending;
                chartChannel.pending = null;
                window.clearTimeout(pending.timer);
                let payload = null;
                try {
                    payload = JSON.parse(text.slice(newline + 1));
                } catch {
                    payload = null;
                }

                if (Array.isArray(payload)) {
                    pending.resolve(payload);
                } else if (payload && typeof payload.error === "string") {
                    pending.reject(new Error(payload.error));
                } else if (payload && typeof payload.Error === "string") {
                    pending.reject(new Error(`EA 返回错误：${payload.Error}`));
                } else {
                    pending.reject(new Error("EA 返回了无法识别的图表数据。"));
                }
            });
            const onDown = () => {
                if (chartChannel.socket === socket) {
                    chartChannel.socket = null;
                }

                chartChannel.connecting = null;
                rejectChartPending(new Error("EA WebSocket 连接已断开"));
                reject(new Error("EA WebSocket 连接失败"));
            };
            socket.addEventListener("close", onDown);
            socket.addEventListener("error", onDown);
        });
        return chartChannel.connecting;
    }

    // 图表通道同一时刻只允许一个在途请求：成帧协议按编号匹配应答，
    // 尾根循环、整表加载与历史补载若并发会互相顶替等待方，故串行排队。
    let chartRequestTail = Promise.resolve();

    function withChartRequestLock(task) {
        const run = chartRequestTail.then(task, task);
        chartRequestTail = run.then(
            () => undefined,
            () => undefined);
        return run;
    }

    async function fetchBarsWebSocket(count, startPos = 0) {
        return await withChartRequestLock(() => fetchBarsWebSocketLocked(count, startPos));
    }

    async function fetchBarsWebSocketLocked(count, startPos) {
        const socket = await ensureChartSocket();
        const id = `chart-${++chartChannel.sequence}`;
        let request = `/api/GetChartHistory?Symbol=${encodeURIComponent(state.symbol)}&Period=${encodeURIComponent(state.timeframe)}&Count=${count}`;
        if (startPos > 0) {
            request += `&StartPos=${startPos}`;
        }
        return await new Promise((resolve, reject) => {
            const timer = window.setTimeout(() => {
                if (chartChannel.pending && chartChannel.pending.id === id) {
                    chartChannel.pending = null;
                }

                reject(new Error("EA WebSocket 响应超时"));
            }, 10000);
            chartChannel.pending = { id, resolve, reject, timer };
            try {
                socket.send(`${id}\n${request}`);
            } catch (error) {
                window.clearTimeout(timer);
                chartChannel.pending = null;
                reject(error);
            }
        });
    }

    async function fetchBars(count) {
        try {
            return await fetchBarsWebSocket(count);
        } catch {
            // EA 通道不可用时退回站点 HTTP 接口（数据经 MT5 MCP），保证图表仍可加载。
            return await fetchBarsHttp(count);
        }
    }

    // 取更早的一批 K 线：WebSocket 通道按已加载根数往回数（StartPos），
    // HTTP 兜底按当前最早一根的时间锚点（before）取其之前的一批。
    async function fetchOlderBars(count) {
        try {
            return await fetchBarsWebSocket(count, state.bars.length);
        } catch {
            return await fetchBarsHttp(count, state.bars[0].time);
        }
    }

    // 把新补载的更早 K 线拼到最前面，并按新增根数平移可见区，保证画面不跳。
    function applyHistoryPrepend(addedCount) {
        const range = chart.timeScale().getVisibleLogicalRange();
        applyAllSeries();
        if (range) {
            chart.timeScale().setVisibleLogicalRange({
                from: range.from + addedCount,
                to: range.to + addedCount
            });
        }
    }

    async function loadOlderHistory() {
        if (!state.symbol || state.loading || state.loadingHistory || state.historyExhausted || state.bars.length === 0) {
            return;
        }

        // 整表加载刚完成时的 fitContent 也会触发可见区事件，短暂冷却避免误触发补载。
        if (Date.now() - state.lastFullLoadAt < 1200) {
            return;
        }

        state.loadingHistory = true;
        const generation = state.generation;
        const earliest = state.bars[0].time;
        try {
            let older = await fetchOlderBars(300);
            if (generation !== state.generation) {
                return;
            }

            let fresh = older.filter((bar) => bar.time < earliest);
            if (fresh.length === 0) {
                // WS 通道若因 EA 尚未升级而忽略 StartPos，会返回最新一批、过滤后为零；
                // 再用 HTTP 锚点方式确认一次，仍无更早数据才判定到头。
                try {
                    older = await fetchBarsHttp(300, earliest);
                } catch {
                    older = [];
                }

                if (generation !== state.generation) {
                    return;
                }

                fresh = older.filter((bar) => bar.time < earliest);
            }

            if (fresh.length === 0) {
                state.historyExhausted = true;
                return;
            }

            state.bars = fresh.concat(state.bars);
            applyHistoryPrepend(fresh.length);
            if (fresh.length < 300 && older.length === fresh.length) {
                // 返回不足一整批且没有与已有数据重叠，说明更早的历史已经到头。
                state.historyExhausted = true;
            }
        } catch {
            // 补载失败不打扰用户，也不标记到头；下次再滚到左边缘时会重试。
        } finally {
            state.loadingHistory = false;
        }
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
            state.historyExhausted = false;
            state.loadingHistory = false;
            if (bars.length === 0) {
                applyFull();
                setStatus(`${state.symbol} · ${state.timeframe} · 暂无 K 线数据`);
                return;
            }

            state.lastFullLoadAt = Date.now();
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
        if (!state.symbol || state.loading || state.tailRunning || document.hidden) {
            return false;
        }

        state.tailRunning = true;
        const generation = state.generation;
        try {
            const tail = await fetchBars(5);
            if (generation !== state.generation || tail.length === 0 || state.bars.length === 0) {
                return true;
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

            return true;
        } catch {
            // 增量刷新失败不打扰用户，循环会退避后重试；整表加载失败才提示。
            return false;
        } finally {
            state.tailRunning = false;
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
            // 画线层在本函数首次同步执行时尚未初始化（脚本后面的画线段会自行加载一次），
            // 故只在画线层就绪后才在这里切换画线集。
            if (drawingsReady) {
                loadDrawings();
            }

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
            document.querySelectorAll(".chart-tf-btn[data-tf]").forEach((item) => {
                item.classList.toggle("active", item === button);
            });
            chart.timeScale().applyOptions({ timeVisible: timeframe !== "D1" });
            loadDrawings();
            loadFull();
        });
    });

    // 「十字光标」模式：开启后关闭触摸拖动的图表平移，单指拖动改为移动十字光标；
    // 光标本身恒为 Normal 模式（建图时设置），交点精确跟随指针/手指、不吸附 K 线；双指捏合缩放不受影响。
    // 选择记在 localStorage 里，下次打开页面保持上次状态。
    const cursorButton = document.getElementById("chartCursorBtn");
    let cursorMode = false;
    try {
        cursorMode = window.localStorage.getItem("openorders.chartCursorMode") === "1";
    } catch {
        cursorMode = false;
    }

    // 当前画线工具（trend / hline），null 表示不在画线模式；drawPending 是趋势线已点下的第一点；
    // drawPreview 是预览线自由端的原始像素位置（不经时间/价格换算，保证与光标严丝合缝重叠），
    // 跨重绘一直保留，直到定线、取消或切换工具才清掉，避免尾根刷新等重绘把预览冲掉。
    let drawTool = null;
    let drawPending = null;
    let drawPreview = null;

    // 统一计算图表的拖动行为：十字光标模式下触摸拖动让给光标；画线模式下鼠标拖动也要让给点选，
    // 避免点选画线时图表跟着平移。
    function applyInteractionOptions() {
        chart.applyOptions({
            handleScroll: {
                mouseWheel: true,
                pressedMouseMove: drawTool === null,
                horzTouchDrag: !cursorMode && drawTool === null,
                vertTouchDrag: !cursorMode && drawTool === null
            }
        });
    }

    function applyCursorMode() {
        applyInteractionOptions();
        cursorButton?.classList.toggle("active", cursorMode);
        cursorButton?.setAttribute("aria-pressed", cursorMode ? "true" : "false");
    }

    cursorButton?.addEventListener("click", () => {
        cursorMode = !cursorMode;
        try {
            window.localStorage.setItem("openorders.chartCursorMode", cursorMode ? "1" : "0");
        } catch {
            // 浏览器禁用本地存储时仅本次会话内生效，不报错。
        }

        applyCursorMode();
    });
    applyCursorMode();

    // 向左拖动接近已加载数据的左边缘时，自动补载更早一批 K 线；可见区变化时画线层也要跟着重绘。
    chart.timeScale().subscribeVisibleLogicalRangeChange((range) => {
        redrawDrawings();
        if (range && range.from < 10) {
            loadOlderHistory();
        }
    });

    function delay(milliseconds) {
        return new Promise((resolve) => window.setTimeout(resolve, milliseconds));
    }

    // ===== 工具栏菜单（指标 / 画线）=====
    // 点按钮展开对应菜单，点页面其它区域收起；两个菜单互斥。
    function setupChartMenu(buttonId, menuId) {
        const button = document.getElementById(buttonId);
        const menu = document.getElementById(menuId);
        if (!button || !menu) {
            return;
        }

        button.addEventListener("click", (event) => {
            event.stopPropagation();
            const willOpen = menu.hidden;
            document.querySelectorAll(".chart-menu").forEach((item) => {
                item.hidden = true;
            });
            document.querySelectorAll("[aria-haspopup='true']").forEach((item) => {
                item.setAttribute("aria-expanded", "false");
            });
            menu.hidden = !willOpen;
            button.setAttribute("aria-expanded", willOpen ? "true" : "false");
        });
        menu.addEventListener("click", (event) => event.stopPropagation());
    }

    setupChartMenu("chartStudiesBtn", "chartStudiesMenu");
    document.addEventListener("click", () => {
        document.querySelectorAll(".chart-menu").forEach((item) => {
            item.hidden = true;
        });
        document.querySelectorAll("[aria-haspopup='true']").forEach((item) => {
            item.setAttribute("aria-expanded", "false");
        });
    });

    // ===== 指标开关 =====
    document.querySelectorAll("[data-study]").forEach((checkbox) => {
        checkbox.checked = activeStudies.has(checkbox.dataset.study);
        checkbox.addEventListener("change", () => {
            if (checkbox.checked) {
                activeStudies.add(checkbox.dataset.study);
            } else {
                activeStudies.delete(checkbox.dataset.study);
            }

            try {
                window.localStorage.setItem(studyStorageKey, JSON.stringify([...activeStudies]));
            } catch {
                // 本地存储不可用时仅本次会话内生效。
            }

            syncStudySeries();
            applyAllSeries();
        });
    });

    // ===== 画线（趋势线 / 水平线）=====
    // 画线按「品种 + 周期」存 localStorage；用一块覆盖在图表上的透明 canvas 绘制，
    // 坐标经图表的时间轴/价格轴换算，缩放、平移和新数据到达时都会重绘。
    const drawLayer = document.createElement("canvas");
    drawLayer.className = "chart-draw-layer";
    container.appendChild(drawLayer);
    const drawContext = drawLayer.getContext("2d");
    let drawings = [];
    drawingsReady = true;

    function drawingsStorageKey() {
        return `openorders.drawings.${state.symbol}.${state.timeframe}`;
    }

    function loadDrawings() {
        drawings = [];
        drawPending = null;
        drawPreview = null;
        try {
            const parsed = JSON.parse(window.localStorage.getItem(drawingsStorageKey()) ?? "[]");
            if (Array.isArray(parsed)) {
                drawings = parsed.filter((item) => item && (item.type === "hline" || item.type === "trend"));
            }
        } catch {
            drawings = [];
        }

        redrawDrawings();
    }

    function saveDrawings() {
        try {
            window.localStorage.setItem(drawingsStorageKey(), JSON.stringify(drawings));
        } catch {
            // 本地存储不可用时画线仅本次会话内保留。
        }
    }

    function formatPrice(price) {
        return Math.abs(price) >= 10 ? price.toFixed(2) : price.toFixed(5);
    }

    function redrawDrawings() {
        const width = container.clientWidth;
        const height = container.clientHeight;
        if (!width || !height || !drawContext) {
            return;
        }

        const ratio = window.devicePixelRatio || 1;
        if (drawLayer.width !== Math.round(width * ratio) || drawLayer.height !== Math.round(height * ratio)) {
            drawLayer.width = Math.round(width * ratio);
            drawLayer.height = Math.round(height * ratio);
        }

        drawContext.setTransform(ratio, 0, 0, ratio, 0, 0);
        drawContext.clearRect(0, 0, width, height);
        const timeScale = chart.timeScale();

        const drawHline = (price) => {
            const y = candleSeries.priceToCoordinate(price);
            if (y === null) {
                return;
            }

            drawContext.strokeStyle = "#6ea8fe";
            drawContext.lineWidth = 2;
            drawContext.beginPath();
            drawContext.moveTo(0, y);
            drawContext.lineTo(width, y);
            drawContext.stroke();
            drawContext.fillStyle = "#6ea8fe";
            drawContext.font = "11px sans-serif";
            drawContext.fillText(formatPrice(price), 6, Math.max(11, y - 5));
        };
        const drawTrend = (first, second, dashed) => {
            const x1 = timeScale.timeToCoordinate(first.time);
            const y1 = candleSeries.priceToCoordinate(first.price);
            const x2 = timeScale.timeToCoordinate(second.time);
            const y2 = candleSeries.priceToCoordinate(second.price);
            if (x1 === null || y1 === null || x2 === null || y2 === null) {
                return;
            }

            drawContext.strokeStyle = "#f7b924";
            drawContext.lineWidth = 2;
            drawContext.setLineDash(dashed ? [6, 4] : []);
            drawContext.beginPath();
            drawContext.moveTo(x1, y1);
            drawContext.lineTo(x2, y2);
            drawContext.stroke();
            drawContext.setLineDash([]);
            drawContext.fillStyle = "#f7b924";
            [ [x1, y1], [x2, y2] ].forEach(([x, y]) => {
                drawContext.beginPath();
                drawContext.arc(x, y, 3, 0, Math.PI * 2);
                drawContext.fill();
            });
        };

        drawings.forEach((item) => {
            if (item.type === "hline") {
                drawHline(item.price);
            } else if (item.type === "trend" && item.p1 && item.p2) {
                drawTrend(item.p1, item.p2, false);
            }
        });
        if (drawPending) {
            const pendingX = timeScale.timeToCoordinate(drawPending.time);
            const pendingY = candleSeries.priceToCoordinate(drawPending.price);
            if (pendingX !== null && pendingY !== null) {
                drawContext.fillStyle = "#f7b924";
                drawContext.beginPath();
                drawContext.arc(pendingX, pendingY, 3.5, 0, Math.PI * 2);
                drawContext.fill();
            }

            if (drawPreview && pendingX !== null && pendingY !== null) {
                // 预览线：固定点连到光标的原始像素位置，末端与光标精确重叠，不做时间吸附。
                drawContext.strokeStyle = "#f7b924";
                drawContext.lineWidth = 2;
                drawContext.setLineDash([6, 4]);
                drawContext.beginPath();
                drawContext.moveTo(pendingX, pendingY);
                drawContext.lineTo(drawPreview.x, drawPreview.y);
                drawContext.stroke();
                drawContext.setLineDash([]);
                drawContext.fillStyle = "#f7b924";
                drawContext.beginPath();
                drawContext.arc(drawPreview.x, drawPreview.y, 3, 0, Math.PI * 2);
                drawContext.fill();
            }
        }
    }

    function setDrawTool(tool) {
        drawTool = drawTool === tool ? null : tool;
        drawPending = null;
        drawPreview = null;
        container.style.cursor = drawTool ? "crosshair" : "";
        document.querySelectorAll("[data-draw-tool]").forEach((button) => {
            button.classList.toggle("active", button.dataset.drawTool === drawTool);
        });
        applyInteractionOptions();
        redrawDrawings();
    }

    document.querySelectorAll("[data-draw-tool]").forEach((button) => {
        button.addEventListener("click", () => {
            setDrawTool(button.dataset.drawTool);
            document.querySelectorAll(".chart-menu").forEach((item) => {
                item.hidden = true;
            });
        });
    });
    document.querySelectorAll("[data-draw-action]").forEach((button) => {
        button.addEventListener("click", () => {
            if (button.dataset.drawAction === "undo") {
                drawings.pop();
            } else if (button.dataset.drawAction === "clear") {
                drawings = [];
            }

            saveDrawings();
            redrawDrawings();
        });
    });

    container.addEventListener("click", (event) => {
        if (!drawTool || !state.symbol) {
            return;
        }

        const rect = container.getBoundingClientRect();
        const time = chart.timeScale().coordinateToTime(event.clientX - rect.left);
        const price = candleSeries.coordinateToPrice(event.clientY - rect.top);
        if (time === null || time === undefined || price === null) {
            return;
        }

        if (drawTool === "hline") {
            drawings.push({ type: "hline", price });
            saveDrawings();
            redrawDrawings();
            return;
        }

        if (!drawPending) {
            drawPending = { time, price };
            redrawDrawings();
            return;
        }

        drawings.push({ type: "trend", p1: drawPending, p2: { time, price } });
        drawPending = null;
        drawPreview = null;
        saveDrawings();
        redrawDrawings();
    });

    chart.subscribeCrosshairMove((param) => {
        if (!drawPending || !param || !param.point) {
            return;
        }

        // 只记录光标的原始像素位置供预览线使用；不带坐标的事件（数据刷新等）不清除它，
        // 保证追踪过程中预览线不闪烁、不消失。
        drawPreview = { x: param.point.x, y: param.point.y };
        redrawDrawings();
    });

    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && drawTool) {
            setDrawTool(null);
        }
    });

    if (window.ResizeObserver) {
        new ResizeObserver(() => redrawDrawings()).observe(container);
    }

    loadDrawings();

    // 尾根刷新循环：一次应答回来立即发下一次请求，不断循环，节奏由往返耗时自然决定；
    // 整表加载中、页面不可见或暂无品种时短暂等待，请求失败时退避 1 秒避免空转。
    async function tailLoop() {
        for (; ;) {
            if (!state.symbol || state.loading || document.hidden) {
                await delay(300);
                continue;
            }

            const succeeded = await refreshTail();
            if (!succeeded) {
                await delay(1000);
            }
        }
    }

    tailLoop();
})();
