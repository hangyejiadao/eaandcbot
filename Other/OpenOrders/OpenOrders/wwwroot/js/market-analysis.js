(() => {
    "use strict";

    const root = document.getElementById("marketAnalysis");
    if (!root) {
        return;
    }

    const endpoint = root.dataset.endpoint;
    const refreshDelay = Number(root.dataset.refreshDelay) || 30000;
    const categorySelect = document.getElementById("analysisCategory");
    const symbolSelect = document.getElementById("analysisSymbol");
    const favoriteButton = document.getElementById("favoriteToggle");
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
    const factorRows = document.getElementById("factorRows");
    const fundamentalsBlock = document.getElementById("fundamentalsBlock");
    const fundamentalsList = document.getElementById("fundamentalsList");
    const factorsNote = document.getElementById("factorsNote");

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

    const favoritesCategoryValue = "__favorites__";
    const categoryLabels = new Map([
        ["Currency", "外汇"],
        ["Commodities", "商品"],
        ["Crypto Currency", "加密货币"],
        ["Indexes", "指数"],
        ["Financial", "金融"],
        ["Undefined", "其他"]
    ]);

    let favoriteSymbols = [];
    let favoriteLookup = new Set();

    function handlerUrl(handler, params) {
        const url = new URL(endpoint, window.location.href);
        url.searchParams.set("handler", handler);
        Object.entries(params ?? {}).forEach(([key, value]) => {
            url.searchParams.set(key, value ?? "");
        });
        return url;
    }

    function redirectToLogin() {
        const returnUrl = `${window.location.pathname}${window.location.search}`;
        window.location.assign(`/Account/Login?ReturnUrl=${encodeURIComponent(returnUrl)}`);
    }

    async function apiGet(handler, params) {
        const response = await fetch(handlerUrl(handler, params), {
            cache: "no-store",
            credentials: "same-origin",
            headers: { Accept: "application/json" }
        });
        if (response.status === 401) {
            redirectToLogin();
            throw new Error("登录已过期，正在跳转到登录页。");
        }

        const payload = await response.json().catch(() => null);
        if (!response.ok) {
            throw new Error(payload?.error || `读取失败（HTTP ${response.status}）`);
        }

        return payload;
    }

    async function apiPost(handler, body) {
        const token = root.querySelector('input[name="__RequestVerificationToken"]')?.value ?? "";
        const response = await fetch(handlerUrl(handler), {
            method: "POST",
            cache: "no-store",
            credentials: "same-origin",
            headers: {
                "Content-Type": "application/json",
                RequestVerificationToken: token
            },
            body: JSON.stringify(body ?? {})
        });
        if (response.status === 401) {
            redirectToLogin();
            throw new Error("登录已过期，正在跳转到登录页。");
        }

        const payload = await response.json().catch(() => null);
        if (!response.ok) {
            throw new Error(payload?.error || `操作失败（HTTP ${response.status}）`);
        }

        return payload;
    }

    function rebuildFavoriteLookup() {
        favoriteLookup = new Set(favoriteSymbols.map((symbol) => symbol.toLowerCase()));
    }

    function categoryLabel(category) {
        return categoryLabels.get(category) ?? category;
    }

    function fillOptions(select, values, labels) {
        select.replaceChildren();
        values.forEach((value, index) => {
            const option = document.createElement("option");
            option.value = value;
            option.textContent = labels ? labels[index] : value;
            select.append(option);
        });
    }

    function updateFavoriteButton() {
        const symbol = symbolSelect?.value.trim() ?? "";
        const isFavorite = symbol !== "" && favoriteLookup.has(symbol.toLowerCase());
        favoriteButton.textContent = isFavorite ? "★" : "☆";
        favoriteButton.setAttribute("aria-pressed", String(isFavorite));
        favoriteButton.title = isFavorite ? "取消收藏当前品种" : "收藏当前品种";
        favoriteButton.disabled = symbol === "" || isLoading;
    }

    function syncSymbolUrl(symbol) {
        const pageUrl = new URL(window.location.href);
        if (symbol) {
            pageUrl.searchParams.set("symbol", symbol);
        } else {
            pageUrl.searchParams.delete("symbol");
        }

        window.history.replaceState(null, "", pageUrl);
    }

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

    function createFactorCell(directionKey, label, valueText) {
        const tableCell = document.createElement("td");
        const signal = document.createElement("div");
        const direction = document.createElement("span");
        const value = document.createElement("span");

        signal.className = "signal-cell";
        signal.dataset.direction = directionKey;
        direction.className = "signal-direction";
        direction.textContent = label;
        value.className = "signal-value";
        value.textContent = valueText ?? "";
        signal.append(direction, value);
        tableCell.append(signal);
        return tableCell;
    }

    function unavailableFactorCell() {
        return createFactorCell("unavailable", "不可用", "");
    }

    function percentFactorCell(value) {
        if (value === null || value === undefined) {
            return unavailableFactorCell();
        }

        const directionKey = value > 0 ? "bullish" : value < 0 ? "bearish" : "neutral";
        const label = value > 0 ? "偏多" : value < 0 ? "偏空" : "中性";
        const text = `${value > 0 ? "+" : ""}${value.toFixed(2)}%`;
        return createFactorCell(directionKey, label, text);
    }

    function regimeFactorCell(regime) {
        switch (regime) {
            case "uptrend":
                return createFactorCell("bullish", "上行", "");
            case "downtrend":
                return createFactorCell("bearish", "下行", "");
            case "mixed":
                return createFactorCell("neutral", "混合", "");
            default:
                return createFactorCell("unavailable", "未知", "");
        }
    }

    const factorRowDefinitions = [
        { name: "ROC24 动量", category: "短中期动量", cell: (snapshot) => percentFactorCell(snapshot.roc24Percent) },
        { name: "ROC168 动量", category: "长周期动量", cell: (snapshot) => percentFactorCell(snapshot.roc168Percent) },
        { name: "MA200 偏离", category: "趋势背景", cell: (snapshot) => percentFactorCell(snapshot.ma200DeviationPercent) },
        { name: "ATR14", category: "波动尺度", cell: (snapshot) => snapshot.atr14 == null ? unavailableFactorCell() : createFactorCell("neutral", "波动", snapshot.atr14.toFixed(2)) },
        { name: "RSI14", category: "背景读数", cell: (snapshot) => snapshot.rsi14 == null ? unavailableFactorCell() : createFactorCell("neutral", "背景", snapshot.rsi14.toFixed(1)) },
        { name: "趋势状态", category: "动量与均线综合", cell: (snapshot) => regimeFactorCell(snapshot.regime) }
    ];

    function renderFactors(payload) {
        const snapshots = new Map();
        (payload.timeframes ?? []).forEach((item) => snapshots.set(item.timeframe, item.snapshot));

        const fragment = document.createDocumentFragment();
        factorRowDefinitions.forEach((definition) => {
            const row = document.createElement("tr");
            const heading = document.createElement("th");
            const name = document.createElement("span");
            const category = document.createElement("span");

            heading.scope = "row";
            name.className = "indicator-name";
            name.textContent = definition.name;
            category.className = "indicator-category";
            category.textContent = definition.category;
            heading.append(name, category);
            row.append(heading);

            timeframes.forEach((timeframe) => {
                const snapshot = snapshots.get(timeframe.code);
                row.append(snapshot ? definition.cell(snapshot) : unavailableFactorCell());
            });
            fragment.append(row);
        });
        factorRows.replaceChildren(fragment);

        if (payload.isGold) {
            fundamentalsBlock.hidden = false;
            const lines = payload.fundamentals ?? [];
            if (lines.length === 0) {
                const item = document.createElement("li");
                item.textContent = "基本面暂时不可用（FRED 拉取失败）。";
                fundamentalsList.replaceChildren(item);
            } else {
                const items = lines.map((line) => {
                    const item = document.createElement("li");
                    item.textContent = line;
                    return item;
                });
                fundamentalsList.replaceChildren(...items);
            }
        } else {
            fundamentalsBlock.hidden = true;
            fundamentalsList.replaceChildren();
        }

        if (payload.error) {
            factorsNote.textContent = payload.error;
        } else if (payload.generatedAt) {
            const generated = new Date(payload.generatedAt);
            factorsNote.textContent = `多因子更新于 ${generated.toLocaleString("zh-CN", { timeZone: "Asia/Shanghai", hour12: false })}（5 分钟缓存）`;
        } else {
            factorsNote.textContent = "";
        }
    }

    async function loadFactors(symbol) {
        factorsNote.textContent = "多因子加载中…";
        const controller = new AbortController();
        const timeout = window.setTimeout(() => controller.abort(), 90000);
        try {
            const response = await fetch(handlerUrl("Factors", { symbol }), {
                cache: "no-store",
                credentials: "same-origin",
                headers: { Accept: "application/json" },
                signal: controller.signal
            });
            if (response.status === 401) {
                redirectToLogin();
                throw new Error("登录已过期，正在跳转到登录页。");
            }

            const payload = await response.json().catch(() => null);
            if (!response.ok) {
                throw new Error(payload?.error || payload?.detail || payload?.title || `读取失败（HTTP ${response.status}）`);
            }

            renderFactors(payload);
        } catch (error) {
            factorsNote.textContent = error.name === "AbortError"
                ? "多因子加载超时（服务端拉取较慢），点「刷新数据」重试；服务端缓存生成后会很快。"
                : `多因子面板暂时不可用：${error.message || "未知错误"}`;
        } finally {
            window.clearTimeout(timeout);
        }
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
        if (categorySelect) {
            categorySelect.disabled = true;
        }

        updateFavoriteButton();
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
            loadFactors(symbol);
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
            if (categorySelect) {
                categorySelect.disabled = false;
            }

            updateFavoriteButton();
            refreshButton.disabled = false;
            refreshButton.removeAttribute("aria-busy");
            scheduleRefresh();
        }
    }

    async function loadSymbols(category, preferredSymbol) {
        let symbols;
        if (category === favoritesCategoryValue) {
            symbols = [...favoriteSymbols];
        } else {
            const payload = await apiGet("Symbols", { category });
            symbols = Array.isArray(payload) ? payload : [];
        }

        if (symbols.length === 0) {
            fillOptions(symbolSelect, [""], [category === favoritesCategoryValue ? "暂无收藏品种" : "该类型暂无品种"]);
            symbolSelect.value = "";
        } else {
            fillOptions(symbolSelect, symbols);
            const preferred = preferredSymbol
                ? symbols.find((symbol) => symbol.toLowerCase() === preferredSymbol.toLowerCase())
                : undefined;
            symbolSelect.value = preferred ?? symbols[0];
        }

        updateFavoriteButton();
        syncSymbolUrl(symbolSelect.value.trim());
        await loadData();
    }

    async function initPicker() {
        const initialSymbol = (root.dataset.initialSymbol ?? "").trim();
        try {
            const [favoritesPayload, categoriesPayload] = await Promise.all([
                apiGet("Favorites"),
                apiGet("Categories", { symbol: initialSymbol })
            ]);
            favoriteSymbols = Array.isArray(favoritesPayload) ? favoritesPayload : [];
            rebuildFavoriteLookup();

            const categories = Array.isArray(categoriesPayload?.categories) ? categoriesPayload.categories : [];
            fillOptions(
                categorySelect,
                [favoritesCategoryValue, ...categories],
                ["我的收藏", ...categories.map(categoryLabel)]);

            let startCategory = categories[0] ?? favoritesCategoryValue;
            if (favoriteSymbols.length > 0) {
                startCategory = favoritesCategoryValue;
            }

            if (categoriesPayload?.symbolCategory) {
                startCategory = categoriesPayload.symbolCategory;
            }

            if (initialSymbol && favoriteLookup.has(initialSymbol.toLowerCase())) {
                startCategory = favoritesCategoryValue;
            }

            categorySelect.value = startCategory;
            await loadSymbols(startCategory, initialSymbol || null);
        } catch (error) {
            setConnectionState("error", "品种目录不可用");
            analysisAlert.textContent = error.message;
            analysisAlert.classList.remove("d-none");
            renderEmptyState("暂时没有可显示的指标数据");
        }
    }

    async function toggleFavorite() {
        const symbol = symbolSelect?.value.trim() ?? "";
        if (!symbol) {
            return;
        }

        const isFavorite = favoriteLookup.has(symbol.toLowerCase());
        favoriteButton.disabled = true;
        try {
            const payload = await apiPost(isFavorite ? "RemoveFavorite" : "AddFavorite", { symbol });
            if (Array.isArray(payload)) {
                favoriteSymbols = payload;
                rebuildFavoriteLookup();
            }

            updateFavoriteButton();
            if (categorySelect.value === favoritesCategoryValue) {
                await loadSymbols(favoritesCategoryValue, symbol);
            }
        } catch (error) {
            analysisAlert.textContent = error.message;
            analysisAlert.classList.remove("d-none");
        } finally {
            updateFavoriteButton();
        }
    }

    categorySelect?.addEventListener("change", async () => {
        try {
            await loadSymbols(categorySelect.value, null);
        } catch (error) {
            showError(error.message);
        }
    });
    symbolSelect?.addEventListener("change", () => {
        updateFavoriteButton();
        syncSymbolUrl(symbolSelect.value.trim());
        loadData();
    });
    favoriteButton?.addEventListener("click", toggleFavorite);
    refreshButton.addEventListener("click", loadData);
    window.addEventListener("beforeunload", () => {
        isDisposed = true;
        window.clearTimeout(refreshTimer);
        requestController?.abort();
    });

    initPicker();
})();
