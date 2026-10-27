const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 用轻量 DOM 替身执行真实订单管理页脚本，覆盖渲染、2 秒轮询节奏与写操作提交形状（全程假数据）。
function createElementStub() {
    const classes = new Set();
    return {
        value: '', textContent: '', className: '', disabled: false,
        checked: false, hidden: false, type: '', children: [], dataset: {},
        classList: {
            add(...names) { names.forEach(name => classes.add(name)); },
            remove(...names) { names.forEach(name => classes.delete(name)); },
            toggle(name) { classes.has(name) ? classes.delete(name) : classes.add(name); },
            contains(name) { return classes.has(name); }
        },
        listeners: new Map(),
        setAttribute() {},
        replaceChildren() { this.children = []; },
        append(...items) { this.children.push(...items); },
        addEventListener(name, callback) { this.listeners.set(name, callback); }
    };
}

const sampleOverview = {
    account: { server: 'Exness-MT5Real5', login: '12345678', balance: 10000.5, equity: 10035.75, margin: 512.3, marginFree: 9523.45, profit: 35.25, currency: 'USD' },
    positions: [
        { ticket: '123456', symbol: 'XAUUSDm', type: 'buy', volume: 0.10, openPrice: 4100.5, currentPrice: 4105.25, stopLoss: 4090, takeProfit: 4130, profit: 47.5, openTime: '2026-10-26 09:15:30', magic: '10', comment: 'superea' },
        { ticket: '123457', symbol: 'XAUUSDm', type: 'sell', volume: 0.30, openPrice: 4102, currentPrice: 4105.25, stopLoss: 4115, takeProfit: 4070, profit: -12.25, openTime: '2026-10-26 09:20:00', magic: '10', comment: '' }
    ],
    orders: [
        { ticket: '123458', symbol: 'XAUUSDm', type: 'buy_limit', volume: 0.20, price: 4080, currentPrice: 4105.25, stopLoss: 0, takeProfit: 0, setupTime: '2026-10-26 10:00:00', magic: '0', comment: '' }
    ],
    totalVolume: 0.40, buyVolume: 0.10, sellVolume: 0.30, positionsProfit: 35.25,
    fetchedAtUtc: '2026-10-27T02:00:00.000Z'
};

function createPage(mode = 'immediate') {
    const elements = new Map();
    function element(id) {
        if (!elements.has(id)) elements.set(id, createElementStub());
        return elements.get(id);
    }
    const state = { mode, fetchCount: 0, pending: [], requests: [] };
    const docListeners = new Map();
    let intervalCallback = null;
    let intervalDelay = null;
    const document = {
        hidden: false,
        getElementById: element,
        querySelector: () => ({ value: 'anti-forgery-token' }),
        querySelectorAll: () => [],
        createElement: () => createElementStub(),
        addEventListener(name, callback) { docListeners.set(name, callback); }
    };
    const context = vm.createContext({
        document,
        setInterval(callback, delay) { intervalCallback = callback; intervalDelay = delay; return 1; },
        setTimeout() { return 0; },
        clearTimeout() {},
        fetch(url, options) {
            if (url.includes('handler=Overview')) {
                state.fetchCount++;
                if (state.mode === 'pending') {
                    return new Promise(resolve => state.pending.push(resolve));
                }
                return Promise.resolve({ ok: true, redirected: false, json: async () => sampleOverview });
            }
            return new Promise(resolve => state.requests.push({ url, options, resolve }));
        }
    });
    const source = path.resolve(__dirname, '../../OpenOrders/wwwroot/js/trade-management.js');
    vm.runInContext(fs.readFileSync(source, 'utf8'), context);
    return {
        element, state, docListeners,
        get intervalCallback() { return intervalCallback; },
        get intervalDelay() { return intervalDelay; },
        setDocumentHidden(value) { document.hidden = value; }
    };
}

function overviewResponse() {
    return { ok: true, redirected: false, json: async () => sampleOverview };
}

function respond(request, value) {
    request.resolve({ ok: true, redirected: false, json: async () => value });
}

async function flush() {
    await new Promise(resolve => setImmediate(resolve));
    await new Promise(resolve => setImmediate(resolve));
}

test('渲染账户条、服务端汇总与持仓挂单，并注册 2 秒轮询', async () => {
    const page = createPage();
    await flush();
    assert.equal(page.intervalDelay, 2000);
    assert.equal(page.element('accountInfo').children.length, 5);
    assert.equal(page.element('sumTotalVolume').textContent, '0.40 手');
    assert.equal(page.element('sumDirection').textContent, '多 0.10 手 · 空 0.30 手');
    const positionsProfit = page.element('sumPositionsProfit');
    assert.equal(positionsProfit.textContent, '+35.25 USD');
    assert.match(positionsProfit.className, /text-danger/);
    assert.equal(page.element('sumCounts').textContent, '2 / 1');
    const rows = page.element('positionsBody').children;
    assert.equal(rows.length, 2);
    assert.equal(rows[0].children[0].textContent, '123456');
    const badge = rows[0].children[2].children[0];
    assert.equal(badge.textContent, '多');
    assert.match(badge.className, /text-bg-danger/);
    assert.equal(rows[0].children[8].textContent, '+47.50');
    assert.equal(rows[0].children[8].className, 'text-danger');
    assert.equal(rows[1].children[8].textContent, '-12.25');
    assert.equal(rows[1].children[8].className, 'text-success');
    assert.equal(page.element('positionsEmpty').hidden, true);
    const orderRows = page.element('ordersBody').children;
    assert.equal(orderRows.length, 1);
    assert.equal(orderRows[0].children[2].textContent, '买入限价');
    assert.equal(orderRows[0].children[6].textContent, '—');
});

test('轮询在请求未回、页面隐藏时跳过，恢复可见立即刷新', async () => {
    const page = createPage('pending');
    assert.equal(page.state.fetchCount, 1);
    page.intervalCallback();
    assert.equal(page.state.fetchCount, 1);
    page.state.pending.shift()(overviewResponse());
    await flush();
    page.setDocumentHidden(true);
    page.intervalCallback();
    assert.equal(page.state.fetchCount, 1);
    page.setDocumentHidden(false);
    page.docListeners.get('visibilitychange')();
    assert.equal(page.state.fetchCount, 2);
    page.intervalCallback();
    assert.equal(page.state.fetchCount, 2);
    page.state.pending.shift()(overviewResponse());
    await flush();
    page.intervalCallback();
    assert.equal(page.state.fetchCount, 3);
    page.state.pending.shift()(overviewResponse());
    await flush();
});

test('止盈止损预填当前值、清空表示不变，并拦截两项全空', async () => {
    const page = createPage();
    await flush();
    const openDialog = () => {
        const row = page.element('positionsBody').children[0];
        row.children[12].children[0].onclick();
    };
    openDialog();
    assert.match(page.element('sltpContext').textContent, /123456/);
    assert.equal(page.element('sltpSl').value, '4090');
    assert.equal(page.element('sltpTp').value, '4130');
    const fetchesBefore = page.state.fetchCount;
    page.intervalCallback();
    assert.equal(page.state.fetchCount, fetchesBefore);
    page.element('sltpSl').value = '';
    const running = page.element('sltpForm').onsubmit({ preventDefault() {}, submitter: page.element('sltpSubmit') });
    assert.equal(page.state.requests.length, 1);
    const request = page.state.requests[0];
    assert.match(request.url, /handler=ModifySlTp/);
    assert.equal(request.options.headers.RequestVerificationToken, 'anti-forgery-token');
    assert.deepEqual(JSON.parse(request.options.body), {
        symbol: 'XAUUSDm', ticket: '123456', ticketKind: 'position', sl: null, tp: 4130
    });
    respond(request, { success: true, message: '止盈止损已设置。' });
    await running;
    await flush();
    assert.equal(page.element('tradeToast').textContent, '止盈止损已设置。');
    openDialog();
    page.element('sltpSl').value = '';
    page.element('sltpTp').value = '';
    await page.element('sltpForm').onsubmit({ preventDefault() {}, submitter: page.element('sltpSubmit') });
    assert.equal(page.state.requests.length, 1);
    assert.match(page.element('sltpStatus').textContent, /至少填写一项/);
});

test('平仓确认弹窗带票号与盈亏，确认后提交平仓', async () => {
    const page = createPage();
    await flush();
    const row = page.element('positionsBody').children[0];
    row.children[12].children[1].onclick();
    assert.equal(page.element('confirmDialogTitle').textContent, '确认平仓');
    assert.match(page.element('confirmText').textContent, /123456/);
    assert.match(page.element('confirmText').textContent, /\+47\.50/);
    const running = page.element('confirmYes').onclick();
    assert.equal(page.state.requests.length, 1);
    const request = page.state.requests[0];
    assert.match(request.url, /handler=Close/);
    assert.deepEqual(JSON.parse(request.options.body), { symbol: 'XAUUSDm', positionTicket: '123456' });
    respond(request, { success: true, message: '平仓指令已发送。' });
    await running;
    await flush();
    assert.equal(page.element('tradeToast').textContent, '平仓指令已发送。');
});
