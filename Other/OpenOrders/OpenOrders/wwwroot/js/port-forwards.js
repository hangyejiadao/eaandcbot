(() => {
    const $ = id => document.getElementById(id);
    let rules = [], editing = 0;
    let listPage = 1;
    const pageSize = 10;
    async function api(handler, body) {
        const options = body === undefined ? { cache: 'no-store' } : {
            method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('#forwardApp input[name="__RequestVerificationToken"]').value }, body: JSON.stringify(body)
        };
        const response = await fetch(`/PortForwards?handler=${handler}`, options);
        if (response.redirected) throw new Error('登录已过期，请刷新页面重新登录。');
        const data = await response.json().catch(() => ({}));
        if (!response.ok) throw new Error(data.error || data.message || '操作失败，请重试。');
        return data;
    }
    function error(ex) { $('forwardError').textContent = ex.message; $('forwardError').classList.remove('d-none'); }
    function formatBytes(bytes) {
        if (!bytes) return '0 B';
        const units = ['B', 'KB', 'MB', 'GB', 'TB'];
        let value = bytes, unit = 0;
        while (value >= 1024 && unit < units.length - 1) { value /= 1024; unit++; }
        return `${unit === 0 ? value : value.toFixed(1)} ${units[unit]}`;
    }
    function statusOf(x) {
        if (!x.enabled) return { text: '已停用', badge: 'text-bg-secondary' };
        if (x.isListening) return { text: '监听中', badge: 'text-bg-success' };
        return { text: '启动失败', badge: 'text-bg-danger' };
    }
    async function load() {
        rules = await api('State');
        renderList();
    }
    function updatePager(total) {
        const pages = Math.max(1, Math.ceil(total / pageSize));
        if (listPage > pages) listPage = pages;
        $('forwardPager').hidden = pages <= 1;
        $('pagerPrev').disabled = listPage <= 1;
        $('pagerNext').disabled = listPage >= pages;
        $('pagerInfo').textContent = `第 ${listPage} / ${pages} 页，共 ${total} 条`;
    }
    function renderList() {
        $('forwardList').replaceChildren();
        updatePager(rules.length);
        if (rules.length === 0) {
            const empty = document.createElement('div');
            empty.className = 'list-group-item text-muted';
            empty.textContent = '暂无转发规则，点击下方“新增转发”添加。';
            $('forwardList').append(empty);
            return;
        }
        const start = (listPage - 1) * pageSize;
        rules.slice(start, start + pageSize).forEach(x => {
            const button = document.createElement('button'); button.type = 'button';
            button.className = 'list-group-item list-group-item-action' + (x.id === editing ? ' active' : '') + (x.enabled ? '' : ' forward-item-disabled');
            const head = document.createElement('div');
            head.className = 'd-flex flex-wrap align-items-center gap-2';
            const name = document.createElement('strong');
            name.textContent = x.name;
            const badge = document.createElement('span');
            const status = statusOf(x);
            badge.className = `badge ${status.badge}`;
            badge.textContent = status.text;
            head.append(name, badge);
            const detail = document.createElement('div');
            detail.className = 'text-muted small';
            detail.textContent = `监听 :${x.listenPort} → ${x.targetHost}:${x.targetPort} · 活跃连接 ${x.activeConnections} · 累计 ${x.totalConnections} 个连接 · 已转发 ${formatBytes(x.bytesTransferred)}${x.remark ? ` · ${x.remark}` : ''}`;
            button.append(head, detail);
            if (x.lastError) {
                const err = document.createElement('div');
                err.className = 'text-danger small';
                err.textContent = x.lastError;
                button.append(err);
            }
            button.onclick = () => edit(x);
            $('forwardList').append(button);
        });
    }
    // 弹出框在测试沙箱等没有 Bootstrap 的环境中静默跳过。
    function showDialog() {
        if (typeof bootstrap !== 'undefined') bootstrap.Modal.getOrCreateInstance($('forwardDialog')).show();
    }
    function hideDialog() {
        if (typeof bootstrap !== 'undefined') bootstrap.Modal.getOrCreateInstance($('forwardDialog')).hide();
    }
    function edit(x = {}) {
        fillForm(x);
        showDialog();
    }
    function fillForm(x = {}) {
        editing = x.id || 0;
        $('forwardDialogTitle').textContent = editing ? '编辑转发' : '新增转发';
        $('forwardName').value = x.name || '';
        $('forwardListenPort').value = x.listenPort || '';
        $('forwardTargetHost').value = x.targetHost || '';
        $('forwardTargetPort').value = x.targetPort || '';
        $('forwardRemark').value = x.remark || '';
        $('forwardEnabled').checked = x.enabled ?? true;
        $('deleteForward').disabled = !editing;
        $('saveStatus').textContent = '';
        renderList();
    }
    $('pagerPrev').onclick = () => { if (listPage > 1) { listPage--; renderList(); } };
    $('pagerNext').onclick = () => { listPage++; renderList(); };
    $('addForward').onclick = () => edit();
    $('forwardForm').onsubmit = async e => {
        e.preventDefault(); $('forwardError').classList.add('d-none');
        const submit = e.submitter; submit.disabled = true;
        try {
            await api('Save', {
                id: editing,
                name: $('forwardName').value,
                listenPort: Number($('forwardListenPort').value),
                targetHost: $('forwardTargetHost').value,
                targetPort: Number($('forwardTargetPort').value),
                enabled: $('forwardEnabled').checked,
                remark: $('forwardRemark').value
            });
            await load(); hideDialog(); fillForm({});
        } catch (ex) { error(ex); } finally { submit.disabled = false; }
    };
    $('deleteForward').onclick = async () => {
        if (!editing || !confirm('删除此转发规则？对应监听会立即停止。')) return;
        try { await api('Delete', { id: editing }); await load(); hideDialog(); fillForm({}); } catch (ex) { error(ex); }
    };
    fillForm({});
    load().catch(error);
    // 每 10 秒静默刷新一次状态与连接计数；刷新失败时保留当前列表不打扰用户。
    if (typeof setInterval !== 'undefined') {
        setInterval(() => { load().catch(() => {}); }, 10000);
    }
})();

