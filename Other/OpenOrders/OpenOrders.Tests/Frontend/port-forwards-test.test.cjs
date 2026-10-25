const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

// 用轻量 DOM 替身执行真实端口转发页脚本，覆盖列表渲染与保存提交的数据形状。
function createElementStub() {
    return {
        value: '', textContent: '', className: '', disabled: false,
        checked: false, hidden: false, type: '', children: [], dataset: {},
        classList: { add() {}, remove() {}, toggle() {} },
        listeners: new Map(),
        setAttribute() {},
        replaceChildren() { this.children = []; },
        append(...items) { this.children.push(...items); },
        addEventListener(name, callback) { this.listeners.set(name, callback); }
    };
}

function createPage(stateRules) {
    const elements = new Map();
    function element(id) {
        if (!elements.has(id)) elements.set(id, createElementStub());
        return elements.get(id);
    }
    const requests = [];
    const document = {
        getElementById: element,
        querySelector: () => ({ value: 'anti-forgery-token' }),
        querySelectorAll: () => [],
        createElement: () => createElementStub()
    };
    const context = vm.createContext({
        document,
        confirm: () => true,
        setInterval() {},
        setTimeout() { return 0; },
        clearTimeout() {},
        fetch(url, options) {
            if (url.includes('handler=State')) {
                return Promise.resolve({ ok: true, json: async () => stateRules });
            }
            return new Promise(resolve => requests.push({ url, options, resolve }));
        }
    });
    const source = path.resolve(__dirname, '../../OpenOrders/wwwroot/js/port-forwards.js');
    vm.runInContext(fs.readFileSync(source, 'utf8'), context);
    return { element, requests };
}

function respond(request, value, ok = true) {
    request.resolve({ ok, json: async () => value });
}

async function flush() {
    await new Promise(resolve => setImmediate(resolve));
    await new Promise(resolve => setImmediate(resolve));
}

const sampleRules = [
    { id: 1, name: '示例转发', listenPort: 88, targetHost: '::', targetPort: 808, enabled: true, remark: '', isListening: true, activeConnections: 2, totalConnections: 5, bytesTransferred: 2048, lastError: null },
    { id: 2, name: '停用规则', listenPort: 9000, targetHost: '127.0.0.1', targetPort: 9001, enabled: false, remark: '备用', isListening: false, activeConnections: 0, totalConnections: 0, bytesTransferred: 0, lastError: null }
];

test('列表渲染监听状态、转发路径与流量统计', async () => {
    const page = createPage(sampleRules);
    await flush();
    const list = page.element('forwardList');
    assert.equal(list.children.length, 2);
    const firstDetail = list.children[0].children[1];
    assert.match(firstDetail.textContent, /监听 :88/);
    assert.match(firstDetail.textContent, /→ :::808/);
    assert.match(firstDetail.textContent, /累计 5 个连接/);
    assert.match(firstDetail.textContent, /2\.0 KB/);
    const firstBadge = list.children[0].children[0].children[1];
    assert.equal(firstBadge.textContent, '监听中');
    const secondBadge = list.children[1].children[0].children[1];
    assert.equal(secondBadge.textContent, '已停用');
});

test('新增保存提交完整表单并携带防伪令牌', async () => {
    const page = createPage([]);
    await flush();
    page.element('forwardName').value = '新转发';
    page.element('forwardListenPort').value = '88';
    page.element('forwardTargetHost').value = '[::]';
    page.element('forwardTargetPort').value = '808';
    page.element('forwardEnabled').checked = true;
    page.element('forwardRemark').value = '';
    const submitter = page.element('saveForward');
    const running = page.element('forwardForm').onsubmit({ preventDefault() {}, submitter });
    assert.equal(page.requests.length, 1);
    const request = page.requests[0];
    assert.match(request.url, /handler=Save/);
    assert.equal(request.options.headers.RequestVerificationToken, 'anti-forgery-token');
    assert.deepEqual(JSON.parse(request.options.body), {
        id: 0, name: '新转发', listenPort: 88, targetHost: '[::]', targetPort: 808, enabled: true, remark: ''
    });
    respond(request, { success: true, message: '已创建', id: 3 });
    await running;
    assert.equal(page.element('forwardDialogTitle').textContent, '新增转发');
});
