(() => {
    const $ = id => document.getElementById(id);
    let strategies = [], editing = 0;
    let listPage = 1;
    const pageSize = 10;
    async function api(handler, body) {
        const options = body === undefined ? { cache: 'no-store' } : {
            method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('#strategyApp input[name="__RequestVerificationToken"]').value }, body: JSON.stringify(body)
        };
        const response = await fetch(`/TradingStrategies?handler=${handler}`, options);
        if (response.redirected) throw new Error('登录已过期，请刷新页面重新登录。');
        const data = await response.json().catch(() => ({}));
        if (!response.ok) throw new Error(data.error || data.message || '操作失败，请重试。');
        return data;
    }
    function error(ex) { $('strategyError').textContent = ex.message; $('strategyError').classList.remove('d-none'); }
    async function load() {
        strategies = await api('State');
        renderList();
    }
    function updatePager(total) {
        const pages = Math.max(1, Math.ceil(total / pageSize));
        if (listPage > pages) listPage = pages;
        $('strategyPager').hidden = pages <= 1;
        $('strategyPagerPrev').disabled = listPage <= 1;
        $('strategyPagerNext').disabled = listPage >= pages;
        $('strategyPagerInfo').textContent = `第 ${listPage} / ${pages} 页，共 ${total} 条`;
    }
    function renderList() {
        $('strategyList').replaceChildren();
        updatePager(strategies.length);
        if (strategies.length === 0) {
            const empty = document.createElement('div');
            empty.className = 'list-group-item text-muted';
            empty.textContent = '暂无策略，点击下方“新增策略”添加。';
            $('strategyList').append(empty);
            return;
        }
        const start = (listPage - 1) * pageSize;
        strategies.slice(start, start + pageSize).forEach(x => {
            const button = document.createElement('button'); button.type = 'button';
            button.className = 'list-group-item list-group-item-action' + (x.id === editing ? ' active' : '') + (x.enabled ? '' : ' strategy-item-disabled');
            const head = document.createElement('div');
            head.className = 'd-flex flex-wrap align-items-center gap-2';
            const name = document.createElement('strong');
            name.textContent = x.name;
            const badge = document.createElement('span');
            badge.className = `badge ${x.enabled ? 'text-bg-success' : 'text-bg-secondary'}`;
            badge.textContent = x.enabled ? '已启用' : '已停用';
            head.append(name, badge);
            button.append(head);
            if (x.description) {
                const detail = document.createElement('div');
                detail.className = 'text-muted small';
                detail.textContent = x.description;
                button.append(detail);
            }
            button.onclick = () => edit(x);
            $('strategyList').append(button);
        });
    }
    // 弹出框在测试沙箱等没有 Bootstrap 的环境中静默跳过。
    function showDialog() {
        if (typeof bootstrap !== 'undefined') bootstrap.Modal.getOrCreateInstance($('strategyDialog')).show();
    }
    function hideDialog() {
        if (typeof bootstrap !== 'undefined') bootstrap.Modal.getOrCreateInstance($('strategyDialog')).hide();
    }
    function edit(x = {}) {
        fillForm(x);
        showDialog();
    }
    function fillForm(x = {}) {
        editing = x.id || 0;
        $('strategyDialogTitle').textContent = editing ? '编辑策略' : '新增策略';
        $('strategyName').value = x.name || '';
        $('strategyDescription').value = x.description || '';
        $('strategyEnabled').checked = x.enabled ?? true;
        $('deleteStrategy').disabled = !editing;
        $('strategySaveStatus').textContent = '';
        renderList();
    }
    $('strategyPagerPrev').onclick = () => { if (listPage > 1) { listPage--; renderList(); } };
    $('strategyPagerNext').onclick = () => { listPage++; renderList(); };
    $('addStrategy').onclick = () => edit();
    $('strategyForm').onsubmit = async e => {
        e.preventDefault(); $('strategyError').classList.add('d-none');
        const submit = e.submitter; submit.disabled = true;
        try {
            await api('Save', {
                id: editing,
                name: $('strategyName').value,
                description: $('strategyDescription').value,
                enabled: $('strategyEnabled').checked
            });
            await load(); hideDialog(); fillForm({});
        } catch (ex) { error(ex); } finally { submit.disabled = false; }
    };
    $('deleteStrategy').onclick = async () => {
        if (!editing || !confirm('删除此策略？历史交易记录中已保存的策略名称不受影响。')) return;
        try { await api('Delete', { id: editing }); await load(); hideDialog(); fillForm({}); } catch (ex) { error(ex); }
    };
    fillForm({});
    load().catch(error);
})();
