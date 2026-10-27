(() => {
    const $ = id => document.getElementById(id);
    // 本页只管理一个分类：由页面按入口参数（?kind=）在 data-config-kind 中指定，不在页内切换。
    const kinds = ['provider', 'mcp', 'skill', 'email'];
    let kind = $('aiApp').dataset.configKind || 'provider';
    if (!kinds.includes(kind)) kind = 'provider';
    let state = { configurations: [], conversations: [] }, editing = 0;
    let listPage = 1;
    const pageSize = 10;
    let emailConfigDirty = false, emailTestBusy = false;
    let providerTestRequest = null, modelListRequest = null;
    let multimodalSelection = new Set();
    let multimodalProbeBusy = new Set();
    let multimodalProbeStatus = new Map();
    function providerModels(configuration) {
        if (Array.isArray(configuration?.models) && configuration.models.length > 0) return configuration.models;
        return configuration?.model ? [configuration.model] : [];
    }
    function providerMultimodalModels(configuration) {
        return Array.isArray(configuration?.multimodalModels) ? configuration.multimodalModels : [];
    }
    function selectedMultimodalModels() {
        return [...$('configMultimodalModel').selectedOptions].map(item => item.value).filter(Boolean);
    }
    // 多模态候选始终与已选模型保持一致，取消勾选的模型自动失去多模态标记。
    function refreshMultimodalOptions() {
        const models = selectedModels();
        multimodalSelection = new Set([...multimodalSelection].filter(name => models.includes(name)));
        const select = $('configMultimodalModel');
        select.replaceChildren();
        models.forEach(item => option(select, item, item));
        [...select.options].forEach(item => { item.selected = multimodalSelection.has(item.value); });
        renderMultimodalProbeList();
    }
    function editingConfiguration() {
        return state.configurations.find(item => item.id === editing && item.kind === 'provider') || null;
    }
    function modelMultimodalEntry(configuration, model) {
        const entries = Array.isArray(configuration?.modelMultimodal) ? configuration.modelMultimodal : [];
        return entries.find(entry => entry.name === model) || null;
    }
    function formatMultimodalCheckedTime(checkedUtc) {
        if (!checkedUtc) return '未检测';
        const date = new Date(checkedUtc);
        if (Number.isNaN(date.getTime())) return '未检测';
        return date.toLocaleString('zh-CN', { timeZone: 'Asia/Shanghai', hour12: false });
    }
    // 每个已选模型一行：当前开关状态、上次检测/确认时间（北京时间）和自动检测按钮。
    function renderMultimodalProbeList() {
        const list = $('multimodalProbeList');
        list.replaceChildren();
        if (kind !== 'provider') return;
        const configuration = editingConfiguration();
        selectedModels().forEach(model => {
            const entry = modelMultimodalEntry(configuration, model);
            const row = document.createElement('div');
            row.className = 'd-flex flex-wrap align-items-center gap-2 mb-1';
            const label = document.createElement('span');
            label.textContent = `${model}：${multimodalSelection.has(model) ? '已开启多模态' : '未开启多模态'} · 上次检测/确认 ${formatMultimodalCheckedTime(entry?.checkedUtc)}`;
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'btn btn-sm btn-outline-secondary';
            button.textContent = multimodalProbeBusy.has(model) ? '检测中…' : '自动检测';
            button.disabled = !editing || multimodalProbeBusy.has(model);
            button.title = editing ? '用已保存的地址和密钥发送一张 1×1 测试图检测' : '请先保存配置后再检测';
            button.onclick = () => probeMultimodal(model);
            const status = document.createElement('span');
            status.className = 'form-text mt-0';
            status.textContent = multimodalProbeStatus.get(model) || '';
            row.append(label, button, status);
            list.append(row);
        });
    }
    async function probeMultimodal(model) {
        if (kind !== 'provider' || !editing || multimodalProbeBusy.has(model)) return;
        multimodalProbeBusy.add(model);
        renderMultimodalProbeList();
        try {
            const result = await api('ProbeMultimodal', { providerId: editing, model });
            const configuration = editingConfiguration();
            if (configuration) {
                if (!Array.isArray(configuration.modelMultimodal)) configuration.modelMultimodal = [];
                let entry = configuration.modelMultimodal.find(item => item.name === model);
                if (!entry) {
                    entry = { name: model, multimodal: false, checkedUtc: null };
                    configuration.modelMultimodal.push(entry);
                }
                entry.multimodal = Boolean(result?.supported);
                entry.checkedUtc = result?.checkedUtc || new Date().toISOString();
                configuration.multimodalModels = configuration.modelMultimodal
                    .filter(item => item.multimodal)
                    .map(item => item.name);
            }
            if (result?.supported) multimodalSelection.add(model); else multimodalSelection.delete(model);
            multimodalProbeStatus.set(model, result?.supported ? '检测结果：支持多模态，已开启。' : '检测结果：不支持多模态，已关闭。');
        } catch (ex) {
            multimodalProbeStatus.set(model, `检测失败：${ex.message}`);
        } finally {
            multimodalProbeBusy.delete(model);
            refreshMultimodalOptions();
        }
    }
    async function api(handler, body, query = '', signal) {
        const options = body === undefined ? { cache: 'no-store' } : {
            method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('#aiApp input[name="__RequestVerificationToken"]').value }, body: JSON.stringify(body)
        };
        options.signal = signal;
        const response = await fetch(`/AiConfig?handler=${handler}${query}`, options);
        if (response.redirected) throw new Error('登录已过期，请刷新页面重新登录。');
        const data = await response.json().catch(() => ({}));
        if (!response.ok) { const ex = new Error(data.error || data.message || '操作失败，请重试。'); ex.conversationId = data.conversationId || 0; throw ex; }
        return data;
    }
    function error(ex) { $('aiError').textContent = ex.message; $('aiError').classList.remove('d-none'); }
    function option(select, value, label) { select.add(new Option(label, value)); }
    function configLabel(x) {
        if (x.kind === 'email') {
            const settings = emailSettings(x);
            return `${x.name} · ${settings.ToAddress || '未填写收件邮箱'}`;
        }
        if (x.kind === 'provider') {
            const models = providerModels(x);
            return `${x.name} · 默认 ${x.model || '未设置'}${models.length ? ` · ${models.length} 个模型` : ''}${x.url ? ` · ${x.url}` : ''}`;
        }
        return `${x.name}${x.url ? ` · ${x.url}` : ''}`;
    }
    async function load() {
        state = await api('State'); renderList();
    }
    function updatePager(total) {
        const pages = Math.max(1, Math.ceil(total / pageSize));
        if (listPage > pages) listPage = pages;
        $('configPager').hidden = pages <= 1;
        $('pagerPrev').disabled = listPage <= 1;
        $('pagerNext').disabled = listPage >= pages;
        $('pagerInfo').textContent = `第 ${listPage} / ${pages} 页，共 ${total} 条`;
    }
    function renderList() {
        $('configList').replaceChildren();
        const items = state.configurations.filter(x => x.kind === kind);
        updatePager(items.length);
        if (items.length === 0) {
            const empty = document.createElement('div');
            empty.className = 'list-group-item text-muted';
            empty.textContent = '暂无配置，点击下方“新增配置”添加。';
            $('configList').append(empty);
            return;
        }
        const start = (listPage - 1) * pageSize;
        items.slice(start, start + pageSize).forEach(x => {
            const button = document.createElement('button'); button.type = 'button';
            button.className = 'list-group-item list-group-item-action' + (x.id === editing ? ' active' : '') + (x.enabled ? '' : ' config-item-disabled');
            button.textContent = configLabel(x) + (x.enabled ? '' : '（整地址项目已停用）'); button.title = x.url || x.name; button.onclick = () => edit(x); $('configList').append(button);
        });
    }
    function emailSettings(x) {
        try { return JSON.parse(x.content || '{}') || {}; }
        catch { return {}; }
    }
    function selectedModels() {
        return [...$('configModel').selectedOptions].map(item => item.value).filter(Boolean);
    }
    function updateModelSelectionInfo() {
        const options = [...$('configModel').options].filter(item => item.value);
        const selected = options.filter(item => item.selected).length;
        $('modelSelectionInfo').textContent = options.length === 0 ? '未加载模型' : `已选 ${selected} / ${options.length} 个模型`;
    }
    function refreshModelSelection() {
        if (kind === 'provider') setDefaultModelOptions(selectedModels(), $('configDefaultModel').value);
        updateModelSelectionInfo();
    }
    function setDefaultModelOptions(models, selected = '') {
        $('configDefaultModel').replaceChildren();
        if (models.length === 0) {
            option($('configDefaultModel'), '', '请先选择模型');
            return;
        }
        models.forEach(item => option($('configDefaultModel'), item, item));
        $('configDefaultModel').value = models.includes(selected) ? selected : models[0];
    }
    function setModelOptions(models, selected = []) {
        const values = [...new Set((Array.isArray(models) ? models : []).filter(item => typeof item === 'string' && item.trim()).map(item => item.trim()))];
        const selectedValues = new Set(Array.isArray(selected) ? selected : selected ? [selected] : []);
        const previousDefault = $('configDefaultModel').value;
        $('modelSearch').value = '';
        $('configModel').replaceChildren();
        if (values.length === 0) {
            option($('configModel'), '', '请先加载模型');
            setDefaultModelOptions([], '');
            updateModelSelectionInfo();
            return;
        }
        values.forEach(item => option($('configModel'), item, item));
        let hasSelected = false;
        [...$('configModel').options].forEach(item => {
            item.selected = selectedValues.has(item.value);
            hasSelected ||= item.selected;
        });
        if (!hasSelected) $('configModel').options[0].selected = true;
        setDefaultModelOptions(selectedModels(), previousDefault);
        updateModelSelectionInfo();
        refreshMultimodalOptions();
    }
    function resetModelList(message = '填写服务地址和密钥后，点击“加载模型”获取该地址可用的模型。') {
        modelListRequest?.controller.abort();
        modelListRequest = null;
        $('loadModels').disabled = false;
        $('loadModels').textContent = '加载模型';
        $('modelLoadStatus').textContent = message;
        $('modelLoadStatus').className = 'form-text';
    }
    // 弹出框在测试沙箱等没有 Bootstrap 的环境中静默跳过。
    function showDialog() {
        if (typeof bootstrap !== 'undefined') bootstrap.Modal.getOrCreateInstance($('configDialog')).show();
    }
    function hideDialog() {
        if (typeof bootstrap !== 'undefined') bootstrap.Modal.getOrCreateInstance($('configDialog')).hide();
    }
    function edit(x = {}) {
        fillForm(x);
        showDialog();
    }
    function fillForm(x = {}) {
        resetProviderTest();
        resetModelList();
        editing = x.id || 0; $('configDialogTitle').textContent = editing ? '编辑配置' : '新增配置'; $('configName').value = x.name || ''; $('configUrl').value = x.url || ''; $('mcpType').value = x.type || 'http';
        multimodalSelection = new Set(providerMultimodalModels(x));
        multimodalProbeStatus.clear();
        const models = providerModels(x);
        setModelOptions(models, models);
        setDefaultModelOptions(models, x.model || '');
        if (x.model) $('modelLoadStatus').textContent = `该项目已保存 ${models.length} 个模型；修改地址或密钥后可重新加载模型列表。`;
        $('mcpTestResult').textContent = ''; $('testMcp').disabled = !editing;
        $('configKey').value = x.secret || ''; $('configKey').type = 'password'; $('toggleKeyVisibility').textContent = '显示'; $('toggleKeyVisibility').setAttribute('aria-pressed', 'false'); $('clearKey').checked = false; $('configContent').value = x.content || ''; $('configEnabled').checked = x.enabled ?? true;
        $('keyStatus').textContent = x.hasSecret ? '已保存密钥（加密存储）' : '未保存密钥'; $('deleteConfig').disabled = !editing; $('saveStatus').textContent = '';
        const settings = kind === 'email' ? emailSettings(x) : {};
        $('emailHost').value = settings.Host ?? 'smtp.qq.com';
        $('emailPort').value = settings.Port ?? 465;
        $('emailSecurity').value = settings.Security ?? 'ssl';
        $('emailUser').value = settings.UserName ?? '953917332@qq.com';
        $('emailFrom').value = settings.FromAddress ?? '953917332@qq.com';
        $('emailFromName').value = settings.FromName ?? 'OpenOrders AI 助手';
        $('emailTo').value = settings.ToAddress ?? '953917332@qq.com';
        $('emailTestResult').textContent = '';
        emailConfigDirty = false;
        $('testEmail').disabled = emailTestBusy || !editing || !x.enabled || !x.hasSecret;
        if (kind === 'email') {
            $('configName').value = x.name || '我的邮件';
            $('configKey').value = '';
            $('keyStatus').textContent = x.hasSecret ? '授权码已加密保存，留空保留；已保存值不会回显给浏览器或 AI。' : '请输入邮箱服务提供的 SMTP 授权码。';
        }
        renderList();
    }
    // 按本页分类设置字段可见性、标签与说明文字（只在页面初始化时执行一次）。
    function applyKind() {
        $('providerTestPanel').hidden = kind !== 'provider';
        $('mcpTestPanel').hidden = kind !== 'mcp';
        $('emailFields').hidden = kind !== 'email';
        $('emailFields').disabled = kind !== 'email';
        $('emailTestPanel').hidden = kind !== 'email';
        document.querySelectorAll('[data-field]').forEach(x => {
            const field = x.dataset.field;
            x.hidden = field === 'secret' ? kind === 'skill'
                : field === 'content' ? !['mcp', 'skill'].includes(kind)
                : field === 'model' ? kind !== 'provider'
                : field === 'multimodal' ? kind !== 'provider'
                : !['provider', 'mcp'].includes(kind);
        });
        $('configUrl').required = ['provider', 'mcp'].includes(kind) && $('mcpType').value !== 'stdio'; $('configModel').required = kind === 'provider'; $('configDefaultModel').required = kind === 'provider';
        $('configKeyLabel').textContent = kind === 'email' ? 'SMTP 密码 / 授权码' : 'API Key / Bearer Token';
        $('configEnabledLabel').textContent = kind === 'provider' ? '启用此大模型请求地址（整项目）' : '启用配置';
        $('mcpType').parentElement.hidden = kind !== 'mcp';
        $('contentLabel').textContent = kind === 'skill' ? 'Skill 提示词（作为系统消息发送）' : 'MCP 配置说明';
        $('configHelp').textContent = kind === 'provider' ? '同一请求地址只保留一个项目，项目内可保存多个模型；启用状态作用于整个请求地址，并且只能同时启用一个项目。' : kind === 'mcp' ? 'MCP 默认使用 http；sse 填写 SSE 地址；stdio 不需要 URL，配置内容填写 JSON：{"command":"程序","args":[],"env":{}}。' : '管理可在聊天中选用的提示词 Skill。';
        if (kind === 'email') $('configHelp').textContent = '填写发件邮箱的 SMTP 参数和授权码，保存后点击“发送测试邮件”。AI 聊天和定时任务均可使用已启用配置。QQ 邮箱通常需要在邮箱设置中开启 SMTP 并生成授权码。';
        renderList(); fillForm({});
    }
    $('configModel').addEventListener('change', () => {
        if (kind === 'provider') setDefaultModelOptions(selectedModels(), $('configDefaultModel').value);
        updateModelSelectionInfo();
        refreshMultimodalOptions();
    });
    $('configMultimodalModel').addEventListener('change', () => {
        multimodalSelection = new Set(selectedMultimodalModels());
    });
    $('modelSearch').addEventListener('input', () => {
        const query = $('modelSearch').value.trim().toLowerCase();
        [...$('configModel').options].forEach(item => {
            item.hidden = query !== '' && !item.value.toLowerCase().includes(query);
        });
    });
    $('modelSelectAll').onclick = () => {
        [...$('configModel').options].forEach(item => {
            if (item.value && !item.hidden) item.selected = true;
        });
        refreshModelSelection();
    };
    $('modelSelectNone').onclick = () => {
        [...$('configModel').options].forEach(item => { item.selected = false; });
        refreshModelSelection();
    };
    $('pagerPrev').onclick = () => { if (listPage > 1) { listPage--; renderList(); } };
    $('pagerNext').onclick = () => { listPage++; renderList(); };
    $('addConfig').onclick = () => edit();
    $('toggleKeyVisibility').onclick = () => {
        const input = $('configKey');
        const visible = input.type === 'text';
        input.type = visible ? 'password' : 'text';
        $('toggleKeyVisibility').textContent = visible ? '显示' : '隐藏';
        $('toggleKeyVisibility').setAttribute('aria-pressed', String(!visible));
    };
    $('testMcp').onclick = async () => {
        $('testMcp').disabled = true; $('mcpTestResult').textContent = '正在连接…';
        try {
            const result = await api('TestMcp', { id: editing, kind: 'mcp' });
            $('mcpTestResult').textContent = `连接成功 · 类型 ${result.type} · 协议 ${result.protocolVersion}\n` + result.tools.map(x => `${x.name}：${x.description || ''}`).join('\n') + (result.hasMore ? '\n（服务还有后续工具，此处显示第一页）' : '');
        } catch (ex) { $('mcpTestResult').textContent = ex.message; }
        finally { $('testMcp').disabled = !editing; }
    };
    // 配置切换或输入变化时作废旧结果，避免慢请求把旧模型标成新模型测试成功。
    function resetProviderTest() {
        providerTestRequest?.controller.abort();
        providerTestRequest = null;
        $('testProvider').disabled = false;
        $('testProvider').textContent = '测试连接';
        $('providerTestResult').textContent = '';
        $('providerTestResult').className = 'mt-2 text-break';
    }
    $('loadModels').onclick = async () => {
        if (kind !== 'provider' || modelListRequest || !$('configUrl').reportValidity()) return;
        const request = { controller: new AbortController() };
        modelListRequest = request;
        $('loadModels').disabled = true;
        $('loadModels').textContent = '加载中…';
        $('modelLoadStatus').className = 'form-text text-muted';
        $('modelLoadStatus').textContent = '正在请求模型列表，最多等待 20 秒…';
        const timeout = setTimeout(() => request.controller.abort(), 25000);
        try {
            const result = await api('LoadModels', {
                id: editing,
                url: $('configUrl').value,
                apiKey: $('configKey').value,
                clearSecret: $('clearKey').checked
            }, '', request.controller.signal);
            if (modelListRequest !== request) return;
            if (result.success !== true || !Array.isArray(result.models) || result.models.length === 0) {
                throw new Error('该地址没有返回可用模型。');
            }
            const previous = selectedModels();
            setModelOptions(result.models, previous);
            $('modelLoadStatus').className = 'form-text text-success';
            $('modelLoadStatus').textContent = `已加载 ${result.models.length} 个模型，勾选要保留的模型后保存；模型较多时可用上方搜索框过滤。`;
            if (!$('configName').value.trim()) $('configName').value = $('configModel').value;
            resetProviderTest();
        } catch (ex) {
            if (modelListRequest !== request) return;
            setModelOptions([], '');
            $('modelLoadStatus').className = 'form-text text-danger';
            $('modelLoadStatus').textContent = ex.name === 'AbortError'
                ? '模型列表加载超时或已取消，请重试。' : ex.message;
        } finally {
            clearTimeout(timeout);
            if (modelListRequest === request) {
                modelListRequest = null;
                $('loadModels').disabled = false;
                $('loadModels').textContent = '加载模型';
            }
        }
    };
    $('testProvider').onclick = async () => {
        if (kind !== 'provider' || providerTestRequest) return;
        if (!$('configUrl').reportValidity() || !$('configModel').reportValidity()) return;
        const request = { controller: new AbortController() };
        providerTestRequest = request;
        $('testProvider').disabled = true;
        $('testProvider').textContent = '测试中…';
        $('providerTestResult').className = 'mt-2 text-break text-muted';
        $('providerTestResult').textContent = '正在连接模型，最多等待 30 秒…';
        const timeout = setTimeout(() => request.controller.abort(), 35000);
        try {
            const result = await api('TestProvider', {
                id: editing,
                url: $('configUrl').value,
                model: selectedModels()[0] || '',
                apiKey: $('configKey').value,
                clearSecret: $('clearKey').checked
            }, '', request.controller.signal);
            if (providerTestRequest !== request) return;
            if (result.success !== true) throw new Error('模型测试未得到成功确认，请重试。');
            $('providerTestResult').className = 'mt-2 text-break text-success';
            $('providerTestResult').textContent = `${result.message} 耗时 ${result.elapsedMilliseconds} 毫秒。`;
        } catch (ex) {
            if (providerTestRequest !== request) return;
            $('providerTestResult').className = 'mt-2 text-break text-danger';
            $('providerTestResult').textContent = ex.name === 'AbortError'
                ? '模型测试超时或已取消，请重试。' : ex.message;
        } finally {
            clearTimeout(timeout);
            if (providerTestRequest === request) {
                providerTestRequest = null;
                $('testProvider').disabled = false;
                $('testProvider').textContent = '测试连接';
            }
        }
    };
    $('configForm').onsubmit = async e => {
        e.preventDefault(); $('aiError').classList.add('d-none');
        const submit = e.submitter; submit.disabled = true;
        try {
            const models = kind === 'provider' ? selectedModels() : [];
            const defaultModel = kind === 'provider' ? $('configDefaultModel').value : '';
            const result = kind === 'email' ? await api('SaveEmail', {
                id: editing, name: $('configName').value, password: $('configKey').value,
                clearPassword: $('clearKey').checked, enabled: $('configEnabled').checked,
                settings: {
                    host: $('emailHost').value, port: Number($('emailPort').value), security: $('emailSecurity').value,
                    userName: $('emailUser').value, fromAddress: $('emailFrom').value,
                    fromName: $('emailFromName').value, toAddress: $('emailTo').value
                }
            }) : await api('Save', { id: editing, kind, type: $('mcpType').value, name: $('configName').value, url: $('configUrl').value, model: defaultModel, models, defaultModel, multimodalModels: kind === 'provider' ? selectedMultimodalModels() : [], content: $('configContent').value, apiKey: $('configKey').value, clearSecret: $('clearKey').checked, enabled: $('configEnabled').checked });
            await load(); hideDialog(); fillForm({});
        } catch (ex) { error(ex); } finally { submit.disabled = false; }
    };
    $('configForm').addEventListener('input', event => {
        if (kind === 'provider') resetProviderTest();
        if (kind === 'provider' && ['configUrl', 'configKey', 'clearKey'].includes(event.target.id)) {
            resetModelList('服务地址或密钥已修改，请重新加载模型列表。');
            setModelOptions([], '');
        }
        if (kind === 'email') {
            emailConfigDirty = true;
            $('testEmail').disabled = true;
            $('emailTestResult').textContent = '配置已修改，请先保存后再测试。';
        }
    });
    $('testEmail').onclick = async () => {
        if (!editing || emailTestBusy || emailConfigDirty) return;
        const testedId = editing;
        emailTestBusy = true;
        $('testEmail').disabled = true;
        $('emailTestResult').textContent = '正在向已保存的收件邮箱发送测试邮件…';
        try {
            const result = await api('TestEmail', { id: testedId, kind: 'email' });
            if (kind === 'email' && editing === testedId) $('emailTestResult').textContent = `${result.message} 收件人：${result.toAddress}`;
        } catch (ex) {
            if (kind === 'email' && editing === testedId) $('emailTestResult').textContent = ex.message;
        } finally {
            emailTestBusy = false;
            const current = state.configurations.find(x => x.id === editing && x.kind === 'email');
            $('testEmail').disabled = kind !== 'email' || emailConfigDirty || !current?.enabled || !current?.hasSecret;
        }
    };
    $('deleteConfig').onclick = async () => {
        if (!editing || !confirm('删除此配置？')) return;
        try { await api('Delete', { id: editing, kind }); await load(); hideDialog(); fillForm({}); } catch (ex) { error(ex); }
    };
    applyKind();
    load().catch(error);
})();
