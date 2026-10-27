(() => {
    "use strict";

    const categorySelect = document.getElementById("SymbolCategory");
    const symbolSelect = document.getElementById("Symbol");
    const favoriteButton = document.getElementById("symbolFavoriteToggle");
    const loadError = document.getElementById("symbolLoadError");
    if (!categorySelect || !symbolSelect || !favoriteButton) {
        return;
    }

    const favoritesCategoryValue = "__favorites__";
    const storageKey = "openOrders.openSymbol";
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
    let isLoading = false;

    function handlerUrl(handler, params) {
        const url = new URL(window.location.href);
        url.search = "";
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
        const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? "";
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

    function readStoredSymbol() {
        try {
            return (window.localStorage.getItem(storageKey) ?? "").trim();
        } catch {
            return "";
        }
    }

    function storeSymbol(symbol) {
        try {
            if (symbol) {
                window.localStorage.setItem(storageKey, symbol);
            }
        } catch {
            // 存储不可用时忽略，品种选择本身不受影响。
        }
    }

    function updateFavoriteButton() {
        const symbol = symbolSelect.value.trim();
        const isFavorite = symbol !== "" && favoriteLookup.has(symbol.toLowerCase());
        favoriteButton.textContent = isFavorite ? "★" : "☆";
        favoriteButton.setAttribute("aria-pressed", String(isFavorite));
        favoriteButton.title = isFavorite ? "取消收藏当前品种" : "收藏当前品种";
        favoriteButton.disabled = symbol === "" || isLoading;
    }

    function setLoading(loading) {
        isLoading = loading;
        categorySelect.disabled = loading;
        symbolSelect.disabled = loading;
        updateFavoriteButton();
    }

    function showLoadError(message) {
        if (!loadError) {
            return;
        }

        loadError.textContent = message;
        loadError.hidden = false;
    }

    function hideLoadError() {
        if (!loadError) {
            return;
        }

        loadError.textContent = "";
        loadError.hidden = true;
    }

    async function loadSymbols(category, preferredSymbol) {
        setLoading(true);
        try {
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

            hideLoadError();
        } finally {
            setLoading(false);
            updateFavoriteButton();
            storeSymbol(symbolSelect.value.trim());
        }
    }

    async function initPicker() {
        const initialSymbol = (symbolSelect.dataset.initialSymbol ?? "").trim() || readStoredSymbol();
        setLoading(true);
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
            fillOptions(categorySelect, [""], ["品种加载失败"]);
            fillOptions(symbolSelect, [""], ["无法加载品种"]);
            symbolSelect.value = "";
            setLoading(false);
            updateFavoriteButton();
            showLoadError(`开仓品种加载失败：${error.message}`);
        }
    }

    async function toggleFavorite() {
        const symbol = symbolSelect.value.trim();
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

            hideLoadError();
            updateFavoriteButton();
            if (categorySelect.value === favoritesCategoryValue) {
                await loadSymbols(favoritesCategoryValue, symbol);
            }
        } catch (error) {
            showLoadError(`收藏操作失败：${error.message}`);
        } finally {
            updateFavoriteButton();
        }
    }

    categorySelect.addEventListener("change", async () => {
        try {
            await loadSymbols(categorySelect.value, null);
        } catch (error) {
            showLoadError(`品种加载失败：${error.message}`);
        }
    });
    symbolSelect.addEventListener("change", () => {
        updateFavoriteButton();
        storeSymbol(symbolSelect.value.trim());
    });
    favoriteButton.addEventListener("click", toggleFavorite);

    const form = symbolSelect.closest("form");
    form?.addEventListener("submit", (event) => {
        const submitterAction = event.submitter?.getAttribute("formaction") ?? "";
        if (submitterAction.includes("SaveStudies")) {
            return;
        }

        if (!symbolSelect.value.trim()) {
            event.preventDefault();
            window.alert("请先选择开仓品种！");
            symbolSelect.focus();
        }
    });

    initPicker();
})();
