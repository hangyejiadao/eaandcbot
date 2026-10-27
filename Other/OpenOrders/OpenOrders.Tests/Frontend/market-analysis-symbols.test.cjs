const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 用轻量 DOM 替身执行真实行情分析页脚本，覆盖品种两级联动（类型 → 品种）、我的收藏增删与初始化定位（全程假数据）。
function createElementStub(tagName = 'div') {
    const classes = new Set(['d-none']);
    const stub = {
        tagName,
        value: '',
        textContent: '',
        className: '',
        disabled: false,
        hidden: false,
        colSpan: 0,
        dateTime: '',
        children: [],
        dataset: {},
        attrs: {},
        listeners: new Map(),
        classList: {
            add(...names) { names.forEach(name => classes.add(name)); },
            remove(...names) { names.forEach(name => classes.delete(name)); },
            contains(name) { return classes.has(name); }
        },
        setAttribute(name, value) { stub.attrs[name] = String(value); },
        getAttribute(name) { return stub.attrs[name] ?? null; },
        removeAttribute(name) { delete stub.attrs[name]; },
        replaceChildren(...items) { stub.children = [...items]; },
        append(...items) { stub.children.push(...items); },
        addEventListener(name, callback) { stub.listeners.set(name, callback); },
        querySelector() { return { value: 'test-token' }; }
    };
    return stub;
}

const indicatorPayload = [
    { Label: 'MACD关系', Bulls: [true, true, false, true], ThirtyMinuteValue: '0.12', HourValue: '0.08', FourHourValue: '-0.03', DayValue: '0.21' },
    { Label: 'RSIValue', Bulls: [true, false, false, true], ThirtyMinuteValue: '55.2', HourValue: '48.1', FourHourValue: '44.0', DayValue: '58.9' }
];

const symbolsByCategory = {
    Commodities: ['XAGUSD', 'XAUUSD'],
    Currency: ['EURUSD', 'USDJPY']
};

function createPage({ initialSymbol = 'XAUUSD', favorites = ['XAUUSD'], failCategories = false } = {}) {
    const elements = new Map();
    function element(id) {
        if (!elements.has(id)) elements.set(id, createElementStub());
        return elements.get(id);
    }

    const state = {
        favorites: [...favorites],
        fetchLog: [],
        dataRequests: [],
        assignedUrls: [],
        replacedUrls: []
    };

    const root = element('marketAnalysis');
    root.dataset = { endpoint: '/MarketAnalysis?handler=Data', refreshDelay: '30000', initialSymbol };
    element('analysisAlert').classList.add('d-none');

    async function flush() {
        for (let i = 0; i < 5; i += 1) {
            await new Promise(resolve => setTimeout(resolve, 0));
        }
    }

    async function fetchStub(url, options = {}) {
        const parsed = new URL(String(url), 'http://localhost');
        const handler = parsed.searchParams.get('handler');
        const method = options.method ?? 'GET';
        const body = options.body ? JSON.parse(options.body) : null;
        state.fetchLog.push({ handler, method, body, headers: options.headers ?? {} });

        let payload;
        let ok = true;
        let status = 200;
        if (handler === 'Favorites') {
            payload = [...state.favorites];
        } else if (handler === 'Categories') {
            if (failCategories) {
                ok = false;
                status = 502;
                payload = { error: '尚未配置 MT5 MCP：请先在「MCP 管理」中保存并启用 MT5 的 MCP 配置。' };
            } else {
                const symbol = parsed.searchParams.get('symbol') ?? '';
                payload = {
                    categories: ['Commodities', 'Currency'],
                    symbolCategory: symbol === 'XAUUSD' ? 'Commodities' : null
                };
            }
        } else if (handler === 'Symbols') {
            payload = symbolsByCategory[parsed.searchParams.get('category')] ?? [];
        } else if (handler === 'AddFavorite') {
            if (!state.favorites.some(item => item.toLowerCase() === body.symbol.toLowerCase())) {
                state.favorites.push(body.symbol);
            }
            payload = [...state.favorites];
        } else if (handler === 'RemoveFavorite') {
            state.favorites = state.favorites.filter(item => item.toLowerCase() !== body.symbol.toLowerCase());
            payload = [...state.favorites];
        } else if (handler === 'Data') {
            state.dataRequests.push(parsed.searchParams.get('symbol'));
            payload = indicatorPayload;
        } else {
            ok = false;
            status = 404;
            payload = { error: 'unknown handler' };
        }

        return {
            ok,
            status,
            redirected: false,
            url: String(url),
            json: async () => payload
        };
    }

    const locationStub = {
        href: 'http://localhost/MarketAnalysis',
        pathname: '/MarketAnalysis',
        search: '',
        assign(url) { state.assignedUrls.push(String(url)); }
    };
    const context = {
        document: {
            getElementById: id => element(id),
            createElement: tag => createElementStub(tag),
            createDocumentFragment: () => createElementStub('fragment')
        },
        fetch: fetchStub,
        URL,
        AbortController,
        console,
        setTimeout: (callback, delay, ...args) => (delay >= 1000 ? 1 : setTimeout(callback, delay, ...args)),
        clearTimeout: id => { if (id !== 1) clearTimeout(id); },
        location: locationStub,
        history: {
            replaceState(_state, _title, url) { state.replacedUrls.push(String(url)); }
        },
        addEventListener() {}
    };
    context.window = context;
    vm.createContext(context);
    const script = fs.readFileSync(path.join(__dirname, '..', '..', 'OpenOrders', 'wwwroot', 'js', 'market-analysis.js'), 'utf8');
    vm.runInContext(script, context);

    async function fire(el, name) {
        const listener = el.listeners.get(name);
        assert.ok(listener, `元素应已注册 ${name} 事件`);
        await listener({});
        await flush();
    }

    return { element, state, fire, flush };
}

function optionValues(select) {
    return select.children.map(option => option.value);
}

test('初始化时先加载类型与收藏，地址品种在收藏中时从我的收藏打开并加载指标', async () => {
    const page = await createAndFlush();
    async function createAndFlush() {
        const created = createPage();
        await created.flush();
        return created;
    }

    const categorySelect = page.element('analysisCategory');
    const symbolSelect = page.element('analysisSymbol');
    const favoriteButton = page.element('favoriteToggle');

    assert.deepEqual(optionValues(categorySelect), ['__favorites__', 'Commodities', 'Currency']);
    assert.equal(categorySelect.children[0].textContent, '我的收藏');
    assert.equal(categorySelect.children[1].textContent, '商品');
    assert.equal(categorySelect.value, '__favorites__');
    assert.deepEqual(optionValues(symbolSelect), ['XAUUSD']);
    assert.equal(symbolSelect.value, 'XAUUSD');
    assert.equal(favoriteButton.textContent, '★');
    assert.equal(favoriteButton.getAttribute('aria-pressed'), 'true');
    assert.deepEqual(page.state.dataRequests, ['XAUUSD']);
    assert.equal(page.state.assignedUrls.length, 0);

    const rowsFragment = page.element('indicatorRows').children[0];
    assert.equal(rowsFragment.children.length, 2);
    const summariesFragment = page.element('timeframeSummaries').children[0];
    assert.equal(summariesFragment.children.length, 4);
});

test('切换类型后按类型加载品种，切换品种直接刷新指标且不整页跳转', async () => {
    const created = createPage();
    await created.flush();
    const categorySelect = created.element('analysisCategory');
    const symbolSelect = created.element('analysisSymbol');

    categorySelect.value = 'Currency';
    await created.fire(categorySelect, 'change');

    assert.deepEqual(optionValues(symbolSelect), ['EURUSD', 'USDJPY']);
    assert.equal(symbolSelect.value, 'EURUSD');
    assert.deepEqual(created.state.dataRequests, ['XAUUSD', 'EURUSD']);
    assert.equal(created.element('favoriteToggle').textContent, '☆');
    assert.equal(created.state.assignedUrls.length, 0);
    assert.ok(created.state.replacedUrls.some(url => url.includes('symbol=EURUSD')));
});

test('星标可收藏与取消收藏，在收藏类型里取消后列表立即刷新', async () => {
    const created = createPage();
    await created.flush();
    const categorySelect = created.element('analysisCategory');
    const symbolSelect = created.element('analysisSymbol');
    const favoriteButton = created.element('favoriteToggle');

    categorySelect.value = 'Currency';
    await created.fire(categorySelect, 'change');
    assert.equal(symbolSelect.value, 'EURUSD');

    await created.fire(favoriteButton, 'click');
    const addCall = created.state.fetchLog.find(entry => entry.handler === 'AddFavorite');
    assert.ok(addCall);
    assert.equal(addCall.method, 'POST');
    assert.deepEqual(addCall.body, { symbol: 'EURUSD' });
    assert.equal(addCall.headers.RequestVerificationToken, 'test-token');
    assert.deepEqual(created.state.favorites, ['XAUUSD', 'EURUSD']);
    assert.equal(favoriteButton.textContent, '★');

    categorySelect.value = '__favorites__';
    await created.fire(categorySelect, 'change');
    assert.deepEqual(optionValues(symbolSelect), ['XAUUSD', 'EURUSD']);
    assert.equal(symbolSelect.value, 'XAUUSD');

    await created.fire(favoriteButton, 'click');
    const removeCall = created.state.fetchLog.find(entry => entry.handler === 'RemoveFavorite');
    assert.ok(removeCall);
    assert.deepEqual(removeCall.body, { symbol: 'XAUUSD' });
    assert.deepEqual(created.state.favorites, ['EURUSD']);
    assert.deepEqual(optionValues(symbolSelect), ['EURUSD']);
    assert.equal(symbolSelect.value, 'EURUSD');
});

test('无收藏无地址品种时默认打开第一个类型，无需整页跳转', async () => {
    const created = createPage({ initialSymbol: '', favorites: [] });
    await created.flush();
    const categorySelect = created.element('analysisCategory');
    const symbolSelect = created.element('analysisSymbol');

    assert.equal(categorySelect.value, 'Commodities');
    assert.deepEqual(optionValues(symbolSelect), ['XAGUSD', 'XAUUSD']);
    assert.equal(symbolSelect.value, 'XAGUSD');
    assert.deepEqual(created.state.dataRequests, ['XAGUSD']);
    assert.equal(created.element('favoriteToggle').textContent, '☆');
});

test('类型加载失败时给出可操作提示而不是空白页', async () => {
    const created = createPage({ failCategories: true });
    await created.flush();

    const alert = created.element('analysisAlert');
    assert.equal(alert.classList.contains('d-none'), false);
    assert.ok(alert.textContent.includes('MT5 MCP'));
    assert.equal(created.element('connectionText').textContent, '品种目录不可用');
    assert.equal(created.state.dataRequests.length, 0);
});
