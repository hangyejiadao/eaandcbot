const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 用带状态 classList 的轻量 DOM 替身执行真实 ai-assistant.js，覆盖生成中取消按钮的显隐、双通道取消与收到 cancelled 后的界面恢复。
function makeElement() {
    const classes = new Set();
    const element = {
        value: '', textContent: '', className: '', disabled: false, hidden: false,
        checked: false, options: [], children: [], dataset: {}, style: {},
        classList: {
            add(...names) { names.forEach(name => classes.add(name)); },
            remove(...names) { names.forEach(name => classes.delete(name)); },
            toggle(name, force) {
                const on = force === undefined ? !classes.has(name) : !!force;
                if (on) classes.add(name); else classes.delete(name);
                return on;
            },
            contains(name) { return classes.has(name); }
        },
        listeners: new Map(),
        setAttribute() {},
        scrollIntoView() {},
        querySelector() {
            if (!element._query) element._query = makeElement();
            return element._query;
        },
        querySelectorAll() { return []; },
        replaceChildren() { element.children = []; element.options = []; },
        add(option) { element.options.push(option); },
        append(...items) { element.children.push(...items); },
        addEventListener(name, callback) {
            const list = element.listeners.get(name) || [];
            list.push(callback);
            element.listeners.set(name, list);
        },
        fire(name, event) {
            (element.listeners.get(name) || []).forEach(callback => callback(event));
            const handler = element[`on${name}`];
            if (typeof handler === 'function') handler(event);
        }
    };
    return element;
}

class FakeWebSocket {
    static OPEN = 1;
    static instances = [];
    constructor(url) {
        this.url = url;
        this.readyState = 1;
        this.sent = [];
        FakeWebSocket.instances.push(this);
    }
    send(data) { this.sent.push(JSON.parse(data)); }
    close() { this.readyState = 3; }
    emit(payload) { this.onmessage?.({ data: JSON.stringify(payload) }); }
}

function createPage() {
    FakeWebSocket.instances = [];
    const elements = new Map();
    const cancelCalls = [];
    const state = {
        configurations: [{
            id: 1, kind: 'provider', name: '测试模型', enabled: true,
            model: 'test-model', models: ['test-model'],
            multimodalModels: [],
            modelMultimodal: [{ name: 'test-model', multimodal: true, checkedUtc: '2026-10-20T00:00:00.000Z' }]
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
        localStorage: { getItem: () => JSON.stringify([1, 'test-model']), setItem() {} },
        Option: function (label, value) { this.label = label; this.value = String(value); this.selected = false; },
        AbortController,
        WebSocket: FakeWebSocket,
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
            if (url.includes('handler=Messages')) {
                return Promise.resolve({
                    ok: true, redirected: false,
                    json: async () => ([
                        { role: 'user', content: '帮我做一个很长的分析', attachments: [] },
                        { role: 'assistant', content: '已取消生成。', attachments: [] }
                    ])
                });
            }
            if (url === '/api/ai-assistant/chat/cancel') {
                cancelCalls.push(JSON.parse(options.body));
                return Promise.resolve({ ok: true, redirected: false, json: async () => ({ cancelled: true }) });
            }
            throw new Error(`未预期的请求：${url}`);
        }
    });
    const source = path.resolve(__dirname, '../../OpenOrders/wwwroot/js/ai-assistant.js');
    vm.runInContext(fs.readFileSync(source, 'utf8'), context);
    return { element: id => document.getElementById(id), cancelCalls };
}

async function settle() {
    for (let index = 0; index < 12; index++) {
        await new Promise(resolve => setImmediate(resolve));
    }
}

function containsText(element, text) {
    if (element.textContent === text) return true;
    return (element.children || []).some(child => containsText(child, text));
}

test('生成中显示取消按钮，点击双通道取消，收到 cancelled 后恢复界面并留下取消记录', async () => {
    const page = createPage();
    await settle();
    const cancelButton = page.element('cancelChat');
    cancelButton.classList.add('d-none');
    assert.equal(cancelButton.classList.contains('d-none'), true);

    page.element('chatInput').value = '帮我做一个很长的分析';
    page.element('chatForm').fire('submit', { preventDefault() {} });
    await settle();
    const socket = FakeWebSocket.instances[0];
    assert.ok(socket, '发送后应建立 WebSocket');
    socket.emit({ type: 'ready' });
    await settle();
    const chatBody = socket.sent.find(item => item.message);
    assert.ok(chatBody, '应通过 WebSocket 发出对话请求');
    assert.equal(typeof chatBody.runId, 'string');
    assert.ok(chatBody.runId.length > 0);
    assert.equal(page.element('sendChat').disabled, true);
    assert.equal(cancelButton.classList.contains('d-none'), false);
    assert.equal(cancelButton.disabled, false);
    assert.equal(cancelButton.textContent, '取消');

    cancelButton.fire('click', {});
    await settle();
    assert.equal(page.cancelCalls.length, 1);
    assert.equal(page.cancelCalls[0].runId, chatBody.runId);
    assert.equal(page.cancelCalls[0].conversationId, 0);
    assert.ok(socket.sent.some(item => item.type === 'cancel' && item.runId === chatBody.runId));
    assert.equal(cancelButton.textContent, '正在取消…');
    assert.equal(cancelButton.disabled, true);

    socket.emit({ type: 'cancelled', conversationId: 42 });
    await settle();
    assert.equal(page.element('sendChat').disabled, false);
    assert.equal(cancelButton.classList.contains('d-none'), true);
    assert.equal(page.element('chatError').textContent, '');
    assert.ok(containsText(page.element('chatMessages'), '已取消生成。'));
});
