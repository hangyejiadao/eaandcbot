const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 用轻量 DOM 替身执行真实开仓页品种选择脚本，覆盖类型→品种两级联动、收藏增删、上次品种记忆与提交守卫（全程假数据）。
function createElementStub() {
    const stub = {
        value: '',
        textContent: '',
        disabled: false,
        hidden: false,
        children: [],
        dataset: {},
        attrs: {},
        listeners: new Map(),
        setAttribute(name, value) { stub.attrs[name] = String(value); },
        getAttribute(name) { return stub.attrs[name] ?? null; },
        removeAttribute(name) { delete stub.attrs[name]; },
        replaceChildren(...items) { stub.children = [...items]; },
        append(...items) { stub.children.push(...items); },
        addEventListener(name, callback) { stub.listeners.set(name, callback); },
        focus() {},
        closest() { return stub.formElement; },
        formElement: null
    };
    return stub;
}

const symbolsByCategory = {
    Commodities: ['XAGUSD', 'XAUUSD'],
    Currency: ['EURUSD', 'USDJPY']
};

const categoryBySymbol = {
    XAUUSD: 'Commodities',
    XAGUSD: 'Commodities',
    EURUSD: 'Currency',
    USDJPY: 'Currency'
};

function createPage({ initialSymbol = '', storedSymbol = '', favorites = ['XAUUSD'], failCategories = false } = {}) {
    const elements = new Map();
    const formElement = createElementStub();
    function element(id) {
        if (!elements.has(id)) {
            const created = createElementStub();
            created.formElement = formElement;
            elements.set(id, created);
        }
        return elements.get(id);
    }

    const state = {
        favorites: [...favorites],
        fetchLog: [],
        alerts: [],
        assignedUrls: [],
        storage: new Map()
    };
    if (storedSymbol) {
        state.storage.set('openOrders.openSymbol', storedSymbol);
    }

    const symbolSelect = element('Symbol');
    symbolSelect.dataset = { initialSymbol };
    element('symbolLoadError').hidden = true;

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
                    symbolCategory: categoryBySymbol[symbol] ?? null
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

    const context = {
        document: {
            getElementById: id => element(id),
            createElement: () => createElementStub(),
            querySelector: () => ({ value: 'test-token' })
        },
        fetch: fetchStub,
        URL,
        AbortController,
        console,
        setTimeout,
        clearTimeout,
        alert(message) { state.alerts.push(String(message)); },
        location: {
            href: 'http://localhost/OpenPosition',
            pathname: '/OpenPosition',
            search: '',
            assign(url) { state.assignedUrls.push(String(url)); }
        },
        localStorage: {
            getItem(key) { return state.storage.has(key) ? state.storage.get(key) : null; },
            setItem(key, value) { state.storage.set(key, String(value)); }
        },
        addEventListener() {}
    };
    context.window = context;
    vm.createContext(context);
    const script = fs.readFileSync(path.join(__dirname, '..', '..', 'OpenOrders', 'wwwroot', 'js', 'open-position-symbols.js'), 'utf8');
    vm.runInContext(script, context);

    async function fire(el, name, event = {}) {
        const listener = el.listeners.get(name);
        assert.ok(listener, `元素应已注册 ${name} 事件`);
        await listener(event);
        await flush();
    }

    return { element, formElement, state, fire, flush };
}

function optionValues(select) {
    return select.children.map(option => option.value);
}

test('初始化先加载类型与收藏，有收藏时默认停在我的收藏并记住所选品种', async () => {
    const created = createPage();
    await created.flush();
    const categorySelect = created.element('SymbolCategory');
    const symbolSelect = created.element('Symbol');

    assert.deepEqual(optionValues(categorySelect), ['__favorites__', 'Commodities', 'Currency']);
    assert.equal(categorySelect.children[0].textContent, '我的收藏');
    assert.equal(categorySelect.value, '__favorites__');
    assert.deepEqual(optionValues(symbolSelect), ['XAUUSD']);
    assert.equal(symbolSelect.value, 'XAUUSD');
    assert.equal(created.element('symbolFavoriteToggle').textContent, '★');
    assert.equal(created.state.storage.get('openOrders.openSymbol'), 'XAUUSD');
    assert.equal(created.element('symbolLoadError').hidden, true);
});

test('切换类型按类型加载品种并更新记忆，星标可收藏当前品种', async () => {
    const created = createPage();
    await created.flush();
    const categorySelect = created.element('SymbolCategory');
    const symbolSelect = created.element('Symbol');
    const favoriteButton = created.element('symbolFavoriteToggle');

    categorySelect.value = 'Currency';
    await created.fire(categorySelect, 'change');
    assert.deepEqual(optionValues(symbolSelect), ['EURUSD', 'USDJPY']);
    assert.equal(symbolSelect.value, 'EURUSD');
    assert.equal(created.state.storage.get('openOrders.openSymbol'), 'EURUSD');
    assert.equal(favoriteButton.textContent, '☆');

    await created.fire(favoriteButton, 'click');
    const addCall = created.state.fetchLog.find(entry => entry.handler === 'AddFavorite');
    assert.ok(addCall);
    assert.deepEqual(addCall.body, { symbol: 'EURUSD' });
    assert.equal(addCall.headers.RequestVerificationToken, 'test-token');
    assert.deepEqual(created.state.favorites, ['XAUUSD', 'EURUSD']);
    assert.equal(favoriteButton.textContent, '★');
});

test('提交后回显的品种按其所属类型恢复选中', async () => {
    const created = createPage({ initialSymbol: 'XAUUSD', favorites: [] });
    await created.flush();
    const categorySelect = created.element('SymbolCategory');
    const symbolSelect = created.element('Symbol');

    assert.equal(categorySelect.value, 'Commodities');
    assert.deepEqual(optionValues(symbolSelect), ['XAGUSD', 'XAUUSD']);
    assert.equal(symbolSelect.value, 'XAUUSD');
});

test('没有回显品种时恢复上次使用的品种', async () => {
    const created = createPage({ storedSymbol: 'EURUSD', favorites: [] });
    await created.flush();

    assert.equal(created.element('SymbolCategory').value, 'Currency');
    assert.equal(created.element('Symbol').value, 'EURUSD');
});

test('目录加载失败时显示原因，且未选品种时拦截下单提交但不拦截保存指标', async () => {
    const created = createPage({ failCategories: true });
    await created.flush();
    const symbolSelect = created.element('Symbol');
    const loadError = created.element('symbolLoadError');

    assert.equal(loadError.hidden, false);
    assert.ok(loadError.textContent.includes('MT5 MCP'));
    assert.equal(symbolSelect.value, '');

    let prevented = 0;
    const submitListener = created.formElement.listeners.get('submit');
    assert.ok(submitListener, '表单应已注册 submit 守卫');
    submitListener({ submitter: null, preventDefault() { prevented += 1; } });
    assert.equal(prevented, 1);
    assert.deepEqual(created.state.alerts, ['请先选择开仓品种！']);

    const studiesSubmitter = createElementStub();
    studiesSubmitter.setAttribute('formaction', '/OpenPosition?handler=SaveStudies');
    submitListener({ submitter: studiesSubmitter, preventDefault() { prevented += 1; } });
    assert.equal(prevented, 1);
});
