(() => {
    "use strict";

    const root = document.getElementById("marketAnalysis");
    if (!root) {
        return;
    }

    const endpoint = root.dataset.endpoint;
    const refreshDelay = Number(root.dataset.refreshDelay) || 30000;
    const symbolSelect = document.getElementById("analysisSymbol");
    const refreshButton = document.getElementById("refreshAnalysis");
    const connectionState = document.getElementById("connectionState");
    const connectionText = document.getElementById("connectionText");
    const lastUpdated = document.getElementById("lastUpdated");
    const analysisAlert = document.getElementById("analysisAlert");
    const summaryContainer = document.getElementById("timeframeSummaries");
    const indicatorRows = document.getElementById("indicatorRows");
    const overallSignal = document.getElementById("overallSignal");
    const overallDirection = document.getElementById("overallDirection");
    const overallCounts = document.getElementById("overallCounts");

    const timeframes = [
        { property: "ThirtyMinuteValue", code: "M30", title: "30 分钟", bullIndex: 0 },
        { property: "HourValue", code: "H1", title: "1 小时", bullIndex: 1 },
        { property: "FourHourValue", code: "H4", title: "4 小时", bullIndex: 2 },
        { property: "DayValue", code: "D1", title: "日线", bullIndex: 3 }
    ];

    const indicatorDefinitions = new Map([
        ["macd0轴", { key: "macd-zero", name: "MACD 零轴", category: "趋势基准", order: 0 }],
        ["macd关系", { key: "macd-relation", name: "MACD 关系", category: "动能方向", order: 1 }],
        ["均线关系", { key: "ma-relation", name: "均线关系", category: "趋势方向", order: 2 }],
        ["均线排列", { key: "ma-arrangement", name: "均线排列", category: "趋势确认", order: 3 }],
        ["rsivalue", { key: "rsi", name: "RSI", category: "强弱动能", order: 4 }],
        ["形态", { key: "candle-pattern", name: "K 线形态", category: "价格行为", order: 5 }],
        ["adxwilder", { key: "adx-wilder", name: "Wilder ADX", category: "趋势强弱", order: 6 }],
        ["枢轴点", { key: "pivot-points", name: "经典枢轴点", category: "支撑与阻力", order: 7, nonVoting: true }]
    ]);

    let refreshTimer = 0;
    let requestController = null;
    let isLoading = false;
    let hasData = false;
    let isDisposed = false;

    function normalizeLabel(value) {
        return String(value ?? "").replace(/\s+/g, "").toLowerCase();
    }

    function normalizeFlag(value) {
        if (value === true || String(value).toLowerCase() === "true") {
            return true;
        }

        if (value === false || String(value).toLowerCase() === "false") {
            return false;
        }

        return null;
    }

    function normalizeValue(value) {
        if (value === null || value === undefined) {
            return "";
        }

        return String(value).trim();
    }

    function normalizeIndicators(payload) {
        if (!Array.isArray(payload)) {
            throw new Error("EA 返回的数据不是指标数组。");
        }

        return payload
            .filter((item) => item && typeof item === "object")
            .map((item, sourceIndex) => {
                const label = normalizeValue(item.Label);
                const definition = indicatorDefinitions.get(normalizeLabel(label)) ?? {
                    key: `unknown-${sourceIndex}`,
                    name: label || "未命名指标",
                    category: "其他指标",
                    order: 100 + sourceIndex
                };
                const bulls = Array.isArray(item.Bulls) ? item.Bulls : [];

                return {
                    ...definition,
                    cells: timeframes.map((timeframe) => ({
                        value: normalizeValue(item[timeframe.property]),
                        direction: normalizeFlag(bulls[timeframe.bullIndex])
                    }))
                };
            })
            .sort((left, right) => left.order - right.order);
    }

    function isUnavailable(cell) {
        return normalizeLabel(cell?.value) === "数据不可用";
    }

    function getDirectionKey(cell) {
        if (isUnavailable(cell)) {
            return "unavailable";
        }

        if (cell.direction === true) {
            return "bullish";
        }

        if (cell.direction === false) {
            return "bearish";
        }

        return "neutral";
    }

    function getDirectionLabel(indicator, cell) {
        if (isUnavailable(cell)) {
            return "不可用";
        }

        if (indicator.key === "rsi") {
            const rsi = Number(cell.value);
            if (Number.isFinite(rsi) && rsi >= 70) {
                return "偏多 · 超买";
            }

            if (Number.isFinite(rsi) && rsi <= 30) {
                return "偏空 · 超卖";
            }
        }

        if (cell.direction === true) {
            return "偏多";
        }

        if (cell.direction === false) {
            return "偏空";
        }

        return "中性";
    }

    function formatValue(indicator, value) {
        if (!value) {
            return "暂无数据";
        }

        if (indicator.key === "rsi") {
            const numericValue = Number(value);
            if (Number.isFinite(numericValue)) {
                return numericValue.toLocaleString("zh-CN", {
                    minimumFractionDigits: 1,
                    maximumFractionDigits: 1
                });
            }
        }

        if (indicator.key === "adx-wilder") {
            const values = parseKeyValues(value);
            return `ADX ${values.ADX || "--"} · ${values["强度"] || "未知"} · +DI ${values["+DI"] || "--"} / -DI ${values["-DI"] || "--"}`;
        }

        return value;
    }

    function parseKeyValues(value) {
        return normalizeValue(value)
            .split(";")
            .map((part) => part.split("="))
            .filter((parts) => parts.length === 2)
            .reduce((result, parts) => {
                result[parts[0]] = parts[1];
                return result;
            }, {});
    }

    function countSignals(indicators, timeframeIndex) {
        return indicators.reduce(
            (counts, indicator) => {
                if (indicator.nonVoting) {
                    return counts;
                }

                const cell = indicator.cells[timeframeIndex];
                if (!cell || isUnavailable(cell)) {
                    counts.unavailable += 1;
                } else if (cell.direction === true) {
                    counts.bullish += 1;
                } else if (cell.direction === false) {
                    counts.bearish += 1;
                } else {
                    counts.neutral += 1;
                }

                return counts;
            },
            { bullish: 0, bearish: 0, neutral: 0, unavailable: 0 }
        );
    }

    function deriveConsensus(counts) {
        if (counts.bullish + counts.bearish + counts.neutral === 0) {
            return { key: "unavailable", label: "数据不可用" };
        }

        if (counts.bullish > counts.bearish) {
            return { key: "bullish", label: "偏多共振" };
        }

        if (counts.bearish > counts.bullish) {
            return { key: "bearish", label: "偏空共振" };
        }

        return { key: "neutral", label: "多空均衡" };
    }

    function createSummaryCard(timeframe, counts) {
        const consensus = deriveConsensus(counts);
        const card = document.createElement("article");
        const heading = document.createElement("div");
        const code = document.createElement("span");
        const direction = document.createElement("span");
        const votes = document.createElement("div");

        card.className = "summary-card";
        card.dataset.direction = consensus.key;
        card.setAttribute("aria-label", `${timeframe.title}${consensus.label}`);
        heading.className = "summary-card-heading";
        code.className = "summary-timeframe";
        code.textContent = timeframe.code;
        direction.className = "summary-direction";
        direction.textContent = consensus.label;
        votes.className = "summary-votes";
        votes.textContent = `多 ${counts.bullish} · 空 ${counts.bearish} · 中性 ${counts.neutral} · 缺失 ${counts.unavailable}`;

        heading.append(code, direction);
        card.append(heading, votes);
        return card;
    }

    function renderSummaries(indicators) {
        const fragment = document.createDocumentFragment();
        const totalCounts = { bullish: 0, bearish: 0, neutral: 0, unavailable: 0 };

        timeframes.forEach((timeframe, index) => {
            const counts = countSignals(indicators, index);
            totalCounts.bullish += counts.bullish;
            totalCounts.bearish += counts.bearish;
            totalCounts.neutral += counts.neutral;
            totalCounts.unavailable += counts.unavailable;
            fragment.append(createSummaryCard(timeframe, counts));
        });

        summaryContainer.replaceChildren(fragment);

        const consensus = deriveConsensus(totalCounts);
        overallSignal.dataset.direction = consensus.key;
        overallDirection.textContent = consensus.label;
        overallCounts.textContent = `多 ${totalCounts.bullish} · 空 ${totalCounts.bearish} · 缺失 ${totalCounts.unavailable}`;
    }

    function createSignalCell(indicator, cell) {
        const tableCell = document.createElement("td");
        const signal = document.createElement("div");
        const direction = document.createElement("span");
        const value = document.createElement("span");

        signal.className = "signal-cell";
        signal.dataset.direction = getDirectionKey(cell);
        direction.className = "signal-direction";
        direction.textContent = getDirectionLabel(indicator, cell);
        value.className = "signal-value";
        value.textContent = formatValue(indicator, cell.value);

        signal.append(direction, value);
        tableCell.append(signal);
        return tableCell;
    }

    function createPivotCell(cell) {
        const tableCell = document.createElement("td");
        if (isUnavailable(cell)) {
            const unavailable = document.createElement("div");
            unavailable.className = "signal-cell";
            unavailable.dataset.direction = "unavailable";
            const label = document.createElement("span");
            label.className = "signal-direction";
            label.textContent = "不可用";
            unavailable.append(label);
            tableCell.append(unavailable);
            return tableCell;
        }

        const levels = parseKeyValues(cell.value);
        const list = document.createElement("div");
        list.className = "pivot-levels";
        ["R3", "R2", "R1", "P", "S1", "S2", "S3"].forEach((level) => {
            const item = document.createElement("div");
            const name = document.createElement("span");
            const price = document.createElement("strong");
            item.className = level === "P"
                ? "pivot-level pivot-center"
                : level.startsWith("R")
                    ? "pivot-level pivot-resistance"
                    : "pivot-level pivot-support";
            name.textContent = level;
            price.textContent = levels[level] || "--";
            item.append(name, price);
            list.append(item);
        });
        tableCell.append(list);
        return tableCell;
    }

    function renderIndicatorRows(indicators) {
        const fragment = document.createDocumentFragment();

        indicators.forEach((indicator) => {
            const row = document.createElement("tr");
            const heading = document.createElement("th");
            const name = document.createElement("span");
            const category = document.createElement("span");

            heading.scope = "row";
            name.className = "indicator-name";
            name.textContent = indicator.name;
            category.className = "indicator-category";
            category.textContent = indicator.category;
            heading.append(name, category);
            row.append(heading);

            indicator.cells.forEach((cell) => row.append(
                indicator.key === "pivot-points"
                    ? createPivotCell(cell)
                    : createSignalCell(indicator, cell)));
            fragment.append(row);
        });

        indicatorRows.replaceChildren(fragment);
    }

    function renderEmptyState(message) {
        const row = document.createElement("tr");
        const cell = document.createElement("td");
        row.className = "empty-row";
        cell.colSpan = 5;
        cell.textContent = message;
        row.append(cell);
        indicatorRows.replaceChildren(row);
    }

    function setConnectionState(state, message) {
        connectionState.dataset.state = state;
        connectionText.textContent = message;
    }

    function showError(message) {
        setConnectionState("error", "EA 数据不可用");
        analysisAlert.textContent = hasData
            ? `${message} 当前保留上一次成功结果。`
            : message;
        analysisAlert.classList.remove("d-none");

        if (!hasData) {
            renderEmptyState("暂时没有可显示的指标数据");
        }
    }

    function scheduleRefresh() {
        window.clearTimeout(refreshTimer);
        if (!isDisposed) {
            refreshTimer = window.setTimeout(loadData, refreshDelay);
        }
    }

    async function loadData() {
        if (isLoading || isDisposed) {
            return;
        }

        const symbol = symbolSelect?.value.trim();
        if (!symbol) {
            showError("请选择需要分析的交易品种。");
            return;
        }

        isLoading = true;
        window.clearTimeout(refreshTimer);
        symbolSelect.disabled = true;
        refreshButton.disabled = true;
        refreshButton.setAttribute("aria-busy", "true");
        setConnectionState(
            "loading",
            hasData ? `正在刷新 ${symbol}` : `正在读取 ${symbol}`);

        requestController = new AbortController();
        const requestTimeout = window.setTimeout(() => requestController?.abort(), 7000);
        const requestUrl = new URL(endpoint, window.location.href);
        requestUrl.searchParams.set("symbol", symbol);

        try {
            const response = await fetch(requestUrl, {
                cache: "no-store",
                credentials: "same-origin",
                headers: { Accept: "application/json" },
                signal: requestController.signal
            });

            if (response.redirected && response.url.includes("/Account/Login")) {
                window.location.assign(response.url);
                return;
            }

            if (!response.ok) {
                const errorPayload = await response.json().catch(() => null);
                throw new Error(errorPayload?.error || `读取指标失败（HTTP ${response.status}）`);
            }

            const payload = await response.json();
            const indicators = normalizeIndicators(payload);
            if (indicators.length === 0) {
                throw new Error("EA 暂未返回任何指标。");
            }

            renderSummaries(indicators);
            renderIndicatorRows(indicators);
            hasData = true;
            analysisAlert.classList.add("d-none");
            analysisAlert.textContent = "";
            setConnectionState("connected", `${symbol} · EA 已连接`);

            const updatedAt = new Date();
            lastUpdated.dateTime = updatedAt.toISOString();
            lastUpdated.textContent = updatedAt.toLocaleString("zh-CN", { timeZone: "Asia/Shanghai", hour12: false });
        } catch (error) {
            if (error.name !== "AbortError" || !isDisposed) {
                const message = error.name === "AbortError"
                    ? "读取 EA 指标数据超时，请检查 EA 连接。"
                    : error.message;
                showError(message);
            }
        } finally {
            window.clearTimeout(requestTimeout);
            requestController = null;
            isLoading = false;
            symbolSelect.disabled = false;
            refreshButton.disabled = false;
            refreshButton.removeAttribute("aria-busy");
            scheduleRefresh();
        }
    }

    symbolSelect?.addEventListener("change", () => {
        const pageUrl = new URL(window.location.href);
        pageUrl.searchParams.set("symbol", symbolSelect.value);
        window.location.assign(pageUrl);
    });
    refreshButton.addEventListener("click", loadData);
    window.addEventListener("beforeunload", () => {
        isDisposed = true;
        window.clearTimeout(refreshTimer);
        requestController?.abort();
    });

    loadData();
})();
