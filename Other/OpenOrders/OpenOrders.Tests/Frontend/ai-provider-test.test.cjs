const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 用轻量 DOM 替身执行真实页面脚本，覆盖测试按钮的异步状态，避免外部模型调用。
function createPage(configKind) {
    const elements = new Map();
    function element(id) {
        if (!elements.has(id)) {
            elements.set(id, {
                value: '', textContent: '', className: '', disabled: false,
                checked: false, hidden: false, options: [], dataset: {}, parentElement: {},
                get selectedOptions() { return this.options.filter(item => item.selected); },
                classList: { add() {}, remove() {}, toggle() {} },
                listeners: new Map(),
                setAttribute() {},
                reportValidity() { return true; },
                replaceChildren() { this.options = []; },
                add(value) { this.options.push(value); },
                append() {},
                addEventListener(name, callback) { this.listeners.set(name, callback); }
            });
        }
        return elements.get(id);
    }
    const requests = [];
    const timers = new Map();
    let nextTimer = 0;
    const document = {
        getElementById: element,
        querySelector: () => ({ value: 'anti-forgery-token' }),
        querySelectorAll: () => [],
        visibilityState: 'hidden',
        createElement: () => element('created')
    };
    const context = vm.createContext({
        document,
        window: { markdownit: () => ({ render: value => value }), addEventListener() {} },
        localStorage: { getItem: () => null },
        Option: function (label, value) { this.label = label; this.value = String(value); this.selected = false; this.hidden = false; },
        AbortController,
        setInterval() {},
        setTimeout(callback) { timers.set(++nextTimer, callback); return nextTimer; },
        clearTimeout(id) { timers.delete(id); },
        fetch(url, options) {
            if (url.includes('handler=State')) {
                return Promise.resolve({
                    ok: true,
                    json: async () => ({ configurations: [], conversations: [] })
                });
            }
            return new Promise(resolve => requests.push({ url, options, resolve }));
        }
    });
    if (configKind) element('aiApp').dataset.configKind = configKind;
    const source = path.resolve(__dirname, '../../OpenOrders/wwwroot/js/ai-config.js');
    vm.runInContext(fs.readFileSync(source, 'utf8'), context);
    return { element, requests, timers };
}

function respond(request, value, ok = true) {
    request.resolve({ ok, json: async () => value });
}

test('测试当前未保存表单，携带防伪令牌且重复点击只发送一次', async () => {
    const page = createPage();
    page.element('configUrl').value = 'https://model.example/v1';
    page.element('configModel').options.push({ label: 'draft-model', value: 'draft-model', selected: true, hidden: false });
    page.element('configKey').value = 'draft-secret';
    const running = page.element('testProvider').onclick();
    await page.element('testProvider').onclick();
    assert.equal(page.requests.length, 1);
    const request = page.requests[0];
    assert.match(request.url, /handler=TestProvider/);
    assert.equal(request.options.headers.RequestVerificationToken, 'anti-forgery-token');
    assert.deepEqual(JSON.parse(request.options.body), {
        id: 0, url: 'https://model.example/v1', model: 'draft-model',
        apiKey: 'draft-secret', clearSecret: false
    });
    assert.equal(page.element('testProvider').disabled, true);
    respond(request, { success: true, message: '连接成功', elapsedMilliseconds: 123 });
    await running;
    assert.match(page.element('providerTestResult').textContent, /123/);
    assert.match(page.element('providerTestResult').className, /text-success/);
    assert.equal(page.element('testProvider').disabled, false);
    assert.equal(page.timers.size, 0);
});

test('输入变化作废旧请求，晚到的成功响应不能覆盖新配置', async () => {
    const page = createPage();
    const running = page.element('testProvider').onclick();
    page.element('configForm').listeners.get('input')({ target: { id: 'configName' } });
    assert.equal(page.requests[0].options.signal.aborted, true);
    respond(page.requests[0], { success: true, message: '旧模型成功', elapsedMilliseconds: 1 });
    await running;
    assert.equal(page.element('providerTestResult').textContent, '');
    assert.equal(page.element('testProvider').disabled, false);
});

test('切换配置作废旧测试，不把失败写入新配置面板', async () => {
    const page = createPage();
    const running = page.element('testProvider').onclick();
    page.element('addConfig').onclick();
    respond(page.requests[0], { error: '旧请求失败' }, false);
    await running;
    assert.equal(page.element('providerTestResult').textContent, '');
});

test('失败显示服务端安全错误并恢复测试按钮', async () => {
    const page = createPage();
    const running = page.element('testProvider').onclick();
    respond(page.requests[0], { error: '模型服务返回 HTTP 401，请检查密钥。' }, false);
    await running;
    assert.match(page.element('providerTestResult').textContent, /401/);
    assert.match(page.element('providerTestResult').className, /text-danger/);
    assert.equal(page.element('testProvider').disabled, false);
});

test('非模型分类不要求默认模型，避免隐藏的必填控件拦截提交', () => {
    const mcpPage = createPage('mcp');
    assert.equal(mcpPage.element('configDefaultModel').required, false);
    assert.equal(mcpPage.element('configModel').required, false);
    const providerPage = createPage();
    assert.equal(providerPage.element('configDefaultModel').required, true);
    assert.equal(providerPage.element('configModel').required, true);
});

test('不是模型分类时隐藏测试按钮且不能发起测试', async () => {
    const page = createPage('skill');
    assert.equal(page.element('providerTestPanel').hidden, true);
    await page.element('testProvider').onclick();
    assert.equal(page.requests.length, 0);
});
