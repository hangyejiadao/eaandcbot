"use strict";

// 多图布局（批次4）：在主图旁增加 1~3 个轻量副图（仅蜡烛 + 成交量），
// 副图数据走站点 HTTP 行情接口低频刷新，不占用主图的 EA WebSocket 成帧通道。
// 布局（单图/双图/四图）与每个副图的品种、周期都存 localStorage。
(function () {
    const math = window.OpenOrdersChartMath;
    const column = document.querySelector(".market-column");
    const mainPanel = column?.querySelector(".chart-panel");
    const symbolSelect = document.getElementById("Symbol");
    if (!column || !mainPanel || !symbolSelect || !math) {
        return;
    }

    const layoutStorageKey = "openorders.chartLayout";
    const cellsStorageKey = "openorders.miniChartCells";
    const timeframes = ["M1", "M5", "M15", "M30", "H1", "H4", "D1", "W1", "MN"];
    let layout = 1;
    try {
        layout = Number.parseInt(window.localStorage.getItem(layoutStorageKey) ?? "1", 10) || 1;
    } catch {
        layout = 1;
    }

    let cellConfigs = [];
    try {
        const parsed = JSON.parse(window.localStorage.getItem(cellsStorageKey) ?? "[]");
        if (Array.isArray(parsed)) {
            cellConfigs = parsed;
        }
    } catch {
        cellConfigs = [];
    }

    const cells = [];

    function persistCells() {
        try {
            window.localStorage.setItem(cellsStorageKey, JSON.stringify(cellConfigs));
        } catch {
            // 本地存储不可用时仅本次会话内生效。
        }
    }

    // 副图取数：聚合周期先取日线再前端聚合，与主图口径一致；失败时抛出供表头提示。
    async function fetchMiniBars(symbol, timeframe) {
        const sourceTimeframe = timeframe === "W1" || timeframe === "MN" ? "D1" : timeframe;
        const count = sourceTimeframe === "D1" && timeframe !== "D1" ? 1000 : 300;
        const url = `/api/market/chart-history?symbol=${encodeURIComponent(symbol)}&timeframe=${sourceTimeframe}&count=${count}`;
        const response = await fetch(url, {
            cache: "no-store",
            credentials: "same-origin",
            headers: { Accept: "application/json" }
        });
        if (!response.ok) {
            throw new Error(`HTTP ${response.status}`);
        }

        const payload = await response.json().catch(() => null);
        const bars = Array.isArray(payload) ? payload : [];
        return sourceTimeframe === "D1" && timeframe !== "D1" ? math.aggregateBars(bars, timeframe) : bars;
    }

    function createCell(index) {
        const config = cellConfigs[index] ?? {
            symbol: symbolSelect.options[Math.min(index + 1, symbolSelect.options.length - 1)]?.value ?? symbolSelect.value,
            timeframe: "H1"
        };
        cellConfigs[index] = config;
        const section = document.createElement("section");
        section.className = "chart-panel mini-chart-cell";
        section.setAttribute("aria-label", `副图 ${index + 1}`);
        const head = document.createElement("div");
        head.className = "mini-chart-head";
        const symbolPicker = document.createElement("select");
        symbolPicker.className = "mini-chart-select";
        [...symbolSelect.options].forEach((option) => {
            const cloned = document.createElement("option");
            cloned.value = option.value;
            cloned.textContent = option.textContent;
            symbolPicker.appendChild(cloned);
        });
        symbolPicker.value = config.symbol;
        const timeframePicker = document.createElement("select");
        timeframePicker.className = "mini-chart-select";
        timeframes.forEach((timeframe) => {
            const option = document.createElement("option");
            option.value = timeframe;
            option.textContent = timeframe;
            timeframePicker.appendChild(option);
        });
        timeframePicker.value = config.timeframe;
        const status = document.createElement("span");
        status.className = "mini-chart-status";
        head.append(symbolPicker, timeframePicker, status);
        const body = document.createElement("div");
        body.className = "mini-chart-body";
        section.append(head, body);
        column.appendChild(section);

        const chart = LightweightCharts.createChart(body, {
            autoSize: true,
            layout: {
                background: { type: "solid", color: "#131722" },
                textColor: "#d1d4dc"
            },
            grid: {
                vertLines: { color: "rgba(42, 46, 57, 0.6)" },
                horzLines: { color: "rgba(42, 46, 57, 0.6)" }
            },
            timeScale: { timeVisible: true, secondsVisible: false, borderColor: "#2a2e39" },
            rightPriceScale: { borderColor: "#2a2e39" }
        });
        const candleSeries = chart.addSeries(LightweightCharts.CandlestickSeries, {
            upColor: "#26a69a",
            downColor: "#ef5350",
            borderVisible: false,
            wickUpColor: "#26a69a",
            wickDownColor: "#ef5350"
        });
        chart.priceScale("volume").applyOptions({ scaleMargins: { top: 0.82, bottom: 0 } });
        const volumeSeries = chart.addSeries(LightweightCharts.HistogramSeries, {
            priceScaleId: "volume",
            priceFormat: { type: "volume" },
            lastValueVisible: false,
            priceLineVisible: false
        });
        candleSeries.priceScale().applyOptions({ scaleMargins: { top: 0.05, bottom: 0.2 } });

        const cell = { section, chart, candleSeries, volumeSeries, status, timer: null, disposed: false };

        async function refresh() {
            if (cell.disposed) {
                return;
            }

            try {
                const bars = await fetchMiniBars(config.symbol, config.timeframe);
                if (cell.disposed) {
                    return;
                }

                candleSeries.setData(bars);
                volumeSeries.setData(bars.map((bar) => ({
                    time: bar.time,
                    value: bar.volume ?? 0,
                    color: bar.close >= bar.open ? "rgba(38, 166, 154, 0.5)" : "rgba(239, 83, 80, 0.5)"
                })));
                status.textContent = bars.length > 0 ? `${bars[bars.length - 1].close}` : "暂无数据";
            } catch (error) {
                status.textContent = `加载失败：${error.message}`;
            }
        }

        symbolPicker.addEventListener("change", () => {
            config.symbol = symbolPicker.value;
            persistCells();
            void refresh();
        });
        timeframePicker.addEventListener("change", () => {
            config.timeframe = timeframePicker.value;
            persistCells();
            void refresh();
        });
        void refresh();
        cell.timer = window.setInterval(() => {
            if (!document.hidden) {
                void refresh();
            }
        }, 5000);
        cells.push(cell);
        return cell;
    }

    function disposeCells() {
        cells.splice(0).forEach((cell) => {
            cell.disposed = true;
            if (cell.timer !== null) {
                window.clearInterval(cell.timer);
            }

            cell.chart.remove();
            cell.section.remove();
        });
    }

    function applyLayout(next) {
        layout = next === 2 || next === 4 ? next : 1;
        try {
            window.localStorage.setItem(layoutStorageKey, String(layout));
        } catch {
            // 本地存储不可用时仅本次会话内生效。
        }

        disposeCells();
        column.classList.remove("layout-multi", "layout-2", "layout-4");
        if (layout > 1) {
            column.classList.add("layout-multi", `layout-${layout}`);
            for (let index = 0; index < layout - 1; index += 1) {
                createCell(index);
            }
        }

        document.querySelectorAll("[data-chart-layout]").forEach((button) => {
            button.classList.toggle("active", Number(button.dataset.chartLayout) === layout);
        });
    }

    document.querySelectorAll("[data-chart-layout]").forEach((button) => {
        button.addEventListener("click", () => applyLayout(Number(button.dataset.chartLayout)));
    });
    if (layout > 1) {
        applyLayout(layout);
    }
})();
