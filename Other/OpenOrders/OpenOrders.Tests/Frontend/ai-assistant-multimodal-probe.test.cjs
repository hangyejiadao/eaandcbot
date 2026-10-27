const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 用轻量 DOM 替身执行真实 ai-assistant.js，覆盖未检测模型的自动探针、结果合并和失败提示，不连接后端。
function makeElement() {
    return {
        value: '', textContent: '', className: '', disabled: false, hidden: false,
        checked: false, options: [], children: [], dataset: {}, style: {},
        classList: { add() {}, remove() {}, toggle() {} },
        listeners: new Map(),
        setAttribute() {},
        scrollIntoView() {},
        querySelector() { return makeElement(); },
        querySelectorAll() { return []; },
        replaceChildren() { this.children = []; this.options = []; },
        add(option) { this.options.push(option); },
        append(...items) { this.children.push(...items); },
        addEventListener(name, callback) {
            const list = this.listeners.get(name) || [];
            list.push(callback);
            this.listeners.set(name, list);
        },
        fire(name, event) {
            (this.listeners.get(name) || []).forEach(callback => callback(event));
            const handler = this[`on${name}`];
            if (typeof handler === 'function') handler(event);
        }
    };
}

function createPage({ modelMultimodal, probeOk, probeBody }) {
    const elements = new Map();
    const probeCalls = [];
    const state = {
        configurations: [{
            id: 1, kind: 'provider', name: '测试模型', enabled: true,
            model: 'vision-model', models: ['vision-model', 'unknown-model'],
            multimodalModels: [],
            modelMultimodal
        }],
        conversations: []
    };
    const document = {
        getElementById(id) {
            if (!elements.has(id)) elements.set(id, makeElement());
            return elements.get(id);
        },
        querySelector: () => ({ value: 'anti-forgery-token' }),
        querySelectorAll: () => [],
        visibilityState: 'hidden',
        createElement: () => makeElement()
    };
    const context = vm.createContext({
        document,
        window: { markdownit: () => ({ render: value => value || '' }), addEventListener() {}, isSecureContext: false },
        localStorage: { getItem: () => JSON.stringify([1, 'unknown-model']), setItem() {} },
        Option: function (label, value) { this.label = label; this.value = String(value); this.selected = false; },
        AbortController,
        WebSocket: class { static OPEN = 1; },
        URL: { createObjectURL: () => 'blob:fake', revokeObjectURL() {} },
        FormData: class { append() {} },
        requestAnimationFrame: () => 0,
        cancelAnimationFrame() {},
        location: { protocol: 'http:', host: 'localhost' },
        setInterval() {},
        setTimeout,
        clearTimeout,
        fetch(url, options) {
            if (url.includes('handler=State')) {
                return Promise.resolve({ ok: true, redirected: false, json: async () => state });
            }
            if (url.includes('handler=ProbeMultimodal')) {
                probeCalls.push(JSON.parse(options.body));
                return Promise.resolve({ ok: probeOk, redirected: false, json: async () => probeBody });
            }
            throw new Error(`未预期的请求：${url}`);
        }
    });
    const source = path.resolve(__dirname, '../../OpenOrders/wwwroot/js/ai-assistant.js');
    vm.runInContext(fs.readFileSync(source, 'utf8'), context);
    return { element: id => document.getElementById(id), probeCalls };
}

async function settle() {
    for (let index = 0; index < 12; index++) {
        await new Promise(resolve => setImmediate(resolve));
    }
}

function pasteEvent(files) {
    return {
        clipboardData: { files },
        prevented: false,
        preventDefault() { this.prevented = true; }
    };
}

test('从未检测的模型自动探针一次，判定支持后可直接粘贴附件', async () => {
    const page = createPage({
        modelMultimodal: [
            { name: 'vision-model', multimodal: false, checkedUtc: '2026-10-20T00:00:00.000Z' },
            { name: 'unknown-model', multimodal: false, checkedUtc: null }
        ],
        probeOk: true,
        probeBody: { supported: true, checkedUtc: '2026-10-27T00:00:00.000Z' }
    });
    await settle();
    assert.equal(page.probeCalls.length, 1);
    assert.deepEqual(page.probeCalls[0], { providerId: 1, model: 'unknown-model' });
    assert.equal(page.element('attachFile').disabled, false);
    assert.match(page.element('attachmentHint').textContent, /支持多模态/);
    const event = pasteEvent([{ name: '截图.png', type: 'image/png', size: 1024 }]);
    page.element('chatInput').fire('paste', event);
    assert.equal(event.prevented, true);
    assert.equal(page.element('attachmentTray').children.length, 1);
});

test('已检测过的模型不重复探针，附件按钮仍可点但粘贴被提示拦截', async () => {
    const page = createPage({
        modelMultimodal: [
            { name: 'vision-model', multimodal: false, checkedUtc: '2026-10-20T00:00:00.000Z' },
            { name: 'unknown-model', multimodal: false, checkedUtc: '2026-10-21T00:00:00.000Z' }
        ],
        probeOk: true,
        probeBody: { supported: true, checkedUtc: '2026-10-27T00:00:00.000Z' }
    });
    await settle();
    assert.equal(page.probeCalls.length, 0);
    assert.equal(page.element('attachFile').disabled, false);
    assert.match(page.element('attachmentHint').textContent, /自动检测/);
    page.element('chatInput').fire('paste', pasteEvent([{ name: '截图.png', type: 'image/png', size: 1024 }]));
    assert.equal(page.element('attachmentTray').children.length, 0);
    assert.match(page.element('chatError').textContent, /自动检测/);
});

test('自动探针失败只提示一次，显示失败原因且不禁用附件按钮', async () => {
    const page = createPage({
        modelMultimodal: [
            { name: 'vision-model', multimodal: false, checkedUtc: '2026-10-20T00:00:00.000Z' },
            { name: 'unknown-model', multimodal: false, checkedUtc: null }
        ],
        probeOk: false,
        probeBody: { error: '模型服务返回 HTTP 500，模型服务异常，无法检测。' }
    });
    await settle();
    assert.equal(page.probeCalls.length, 1);
    assert.equal(page.element('attachFile').disabled, false);
    assert.match(page.element('attachmentHint').textContent, /自动检测失败/);
    assert.match(page.element('attachmentHint').textContent, /HTTP 500/);
});
