const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 用轻量 DOM 替身执行真实 ai-assistant.js，覆盖多模态附件的粘贴、校验和移除，不连接后端。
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

function createPage() {
    const elements = new Map();
    const state = {
        configurations: [{
            id: 1, kind: 'provider', name: '测试模型', enabled: true,
            model: 'vision-model', models: ['vision-model', 'text-model'],
            multimodalModels: ['vision-model']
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
        localStorage: { getItem: () => null, setItem() {} },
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
        fetch(url) {
            assert.match(url, /handler=State/);
            return Promise.resolve({ ok: true, redirected: false, json: async () => state });
        }
    });
    const source = path.resolve(__dirname, '../../OpenOrders/wwwroot/js/ai-assistant.js');
    vm.runInContext(fs.readFileSync(source, 'utf8'), context);
    return { element: id => document.getElementById(id) };
}

async function settle() {
    for (let index = 0; index < 5; index++) {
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

test('多模态模型可粘贴截图并在发送前移除', async () => {
    const page = createPage();
    await settle();
    assert.equal(page.element('attachFile').disabled, false);
    const event = pasteEvent([{ name: '截图.png', type: 'image/png', size: 1024 }]);
    page.element('chatInput').fire('paste', event);
    assert.equal(event.prevented, true);
    const tray = page.element('attachmentTray');
    assert.equal(tray.hidden, false);
    assert.equal(tray.children.length, 1);
    const chip = tray.children[0];
    const remove = chip.children.find(child => typeof child.onclick === 'function');
    assert.ok(remove, '附件芯片应带移除按钮');
    remove.onclick();
    assert.equal(tray.children.length, 0);
    assert.equal(tray.hidden, true);
});

test('非多模态模型粘贴被拒绝并给出中文提示', async () => {
    const page = createPage();
    await settle();
    page.element('chatProvider').value = JSON.stringify([1, 'text-model']);
    page.element('chatProvider').fire('change', {});
    // 附件按钮改为始终可点，未开启多模态时由 addFiles 给出提示而不是禁用按钮。
    assert.equal(page.element('attachFile').disabled, false);
    page.element('chatInput').fire('paste', pasteEvent([{ name: '截图.png', type: 'image/png', size: 1024 }]));
    assert.equal(page.element('attachmentTray').children.length, 0);
    assert.match(page.element('chatError').textContent, /多模态/);
});

test('不支持的文件类型被拒绝', async () => {
    const page = createPage();
    await settle();
    page.element('chatInput').fire('paste', pasteEvent([{ name: '程序.exe', type: 'application/octet-stream', size: 10 }]));
    assert.equal(page.element('attachmentTray').children.length, 0);
    assert.match(page.element('chatError').textContent, /不支持的文件类型/);
});
