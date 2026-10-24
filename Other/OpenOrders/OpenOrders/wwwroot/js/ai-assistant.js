(() => {
    const $ = id => document.getElementById(id);
    // 禁止原始 HTML，保留解析器默认的危险链接协议校验。
    const markdown = window.markdownit({ html: false, breaks: true });
    const defaultProviderKey = 'aiAssistant.defaultProvider';
    function readDefaultProvider() {
        try {
            return localStorage.getItem(defaultProviderKey) || '';
        } catch {
            return '';
        }
    }
    $('chatProvider').onchange = () => {
        updateChatAvailability();
        // 浏览器禁止本地存储时，仍允许正常选择和发送消息。
        try {
            localStorage.setItem(defaultProviderKey, $('chatProvider').value);
        } catch {
            // 当前页面继续保留选择，重新打开时回退到第一个启用模型。
        }
    };
    let state = { configurations: [], conversations: [] }, kind = 'provider', editing = 0, conversation = 0, busy = false;
    let stateReady = false;
    let emailConfigDirty = false, emailTestBusy = false;
    let providerTestRequest = null, modelListRequest = null;
    let displayedMessages = [];
    let messageRevision = 0;
    let messageRequest = null;
    function providerModels(configuration) {
        if (Array.isArray(configuration?.models) && configuration.models.length > 0) return configuration.models;
        return configuration?.model ? [configuration.model] : [];
    }
    function chatSelection() {
        try {
            const value = JSON.parse($('chatProvider').value);
            return Array.isArray(value) && value.length === 2
                ? { providerId: Number(value[0]), model: String(value[1]) }
                : { providerId: 0, model: '' };
        } catch {
            return { providerId: 0, model: '' };
        }
    }
    function hasSelectedProvider() {
        const selection = chatSelection();
        const provider = state.configurations.find(item =>
            item.id === selection.providerId && item.kind === 'provider' && item.enabled);
        return stateReady && provider && providerModels(provider).includes(selection.model);
    }
    function updateChatAvailability() {
        $('sendChat').disabled = busy || !hasSelectedProvider();
    }
    async function api(handler, body, query = '', signal) {
        const options = body === undefined ? { cache: 'no-store' } : {
            method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('#aiApp input[name="__RequestVerificationToken"]').value }, body: JSON.stringify(body)
        };
        options.signal = signal;
        const response = await fetch(`/AiAssistant?handler=${handler}${query}`, options);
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
        const provider = $('chatProvider').value || readDefaultProvider(), skill = $('chatSkill').value;
        $('chatProvider').replaceChildren(); $('chatSkill').replaceChildren(); $('chatHistory').replaceChildren();
        option($('chatSkill'), '', '不使用 Skill'); option($('chatHistory'), '0', '新对话');
        const enabledMcp = state.configurations.filter(x => x.enabled && x.kind === 'mcp');
        $('mcpStatus').textContent = enabledMcp.length ? `MCP：已启用 ${enabledMcp.length} 个服务，聊天发送时会自动发现并调用工具` : 'MCP：没有已启用的服务';
        const enabledEmail = state.configurations.filter(x => x.enabled && x.kind === 'email' && x.hasSecret);
        $('emailStatus').textContent = enabledEmail.length ? `邮件：已启用 ${enabledEmail.length} 个配置，AI 可读取并向已保存的收件邮箱发送邮件` : '邮件：请在配置管理中保存并测试 SMTP 配置';
        let defaultChatSelection = '';
        state.configurations.filter(x => x.enabled).forEach(x => {
            if (x.kind === 'provider') {
                providerModels(x).forEach(model => {
                    const value = JSON.stringify([x.id, model]);
                    option($('chatProvider'), value, `${model} · ${x.name}`);
                    if (!defaultChatSelection && model === x.model) defaultChatSelection = value;
                });
            }
            if (x.kind === 'skill') option($('chatSkill'), x.id, x.name);
        });
        state.conversations.forEach(x => option($('chatHistory'), x.id, x.title));
        const providers = Array.from($('chatProvider').options);
        if (providers.length === 0) {
            option($('chatProvider'), '', '请先配置并启用模型');
        } else {
            $('chatProvider').value = providers.some(x => x.value === provider)
                ? provider
                : defaultChatSelection || providers[0].value;
        }
        if (skill) $('chatSkill').value = skill;
        $('chatHistory').value = String(conversation);
        stateReady = true;
        updateChatAvailability();
    }
    function renderList() {
        $('configList').replaceChildren();
        state.configurations.filter(x => x.kind === kind).forEach(x => {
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
    }
    function resetModelList(message = '填写服务地址和密钥后，点击“加载模型”获取该地址可用的模型。') {
        modelListRequest?.controller.abort();
        modelListRequest = null;
        $('loadModels').disabled = false;
        $('loadModels').textContent = '加载模型';
        $('modelLoadStatus').textContent = message;
        $('modelLoadStatus').className = 'form-text';
    }
    function edit(x = {}) {
        resetProviderTest();
        resetModelList();
        editing = x.id || 0; $('configName').value = x.name || ''; $('configUrl').value = x.url || ''; $('mcpType').value = x.type || 'http';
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
    function tab(next) {
        kind = next;
        $('providerTestPanel').hidden = kind !== 'provider';
        $('mcpTestPanel').hidden = kind !== 'mcp';
        $('emailFields').hidden = kind !== 'email';
        $('emailFields').disabled = kind !== 'email';
        $('emailTestPanel').hidden = kind !== 'email';
        document.querySelectorAll('[data-kind]').forEach(x => x.classList.toggle('active', x.dataset.kind === kind));
        document.querySelectorAll('[data-field]').forEach(x => {
            const field = x.dataset.field;
            x.hidden = field === 'secret' ? kind === 'skill'
                : field === 'content' ? !['mcp', 'skill'].includes(kind)
                : field === 'model' ? kind !== 'provider'
                : !['provider', 'mcp'].includes(kind);
        });
        $('configUrl').required = ['provider', 'mcp'].includes(kind) && $('mcpType').value !== 'stdio'; $('configModel').required = kind === 'provider';
        $('configKeyLabel').textContent = kind === 'email' ? 'SMTP 密码 / 授权码' : 'API Key / Bearer Token';
        $('configEnabledLabel').textContent = kind === 'provider' ? '启用此大模型请求地址（整项目）' : '启用配置';
        $('mcpType').parentElement.hidden = kind !== 'mcp';
        $('contentLabel').textContent = kind === 'skill' ? 'Skill 提示词（作为系统消息发送）' : 'MCP 配置说明';
        $('configHelp').textContent = kind === 'provider' ? '同一请求地址只保留一个项目，项目内可保存多个模型；启用状态作用于整个请求地址，并且只能同时启用一个项目。' : kind === 'mcp' ? 'MCP 默认使用 http；sse 填写 SSE 地址；stdio 不需要 URL，配置内容填写 JSON：{"command":"程序","args":[],"env":{}}。' : '管理可在聊天中选用的提示词 Skill。';
        if (kind === 'email') $('configHelp').textContent = '填写发件邮箱的 SMTP 参数和授权码，保存后点击“发送测试邮件”。AI 聊天和定时任务均可使用已启用配置。QQ 邮箱通常需要在邮箱设置中开启 SMTP 并生成授权码。';
        renderList(); edit();
    }
    $('configTabs').onclick = e => { if (e.target.dataset.kind) tab(e.target.dataset.kind); };
    // 从主页左侧菜单的配置入口进入时（?config=provider|mcp|skill|email），自动打开配置弹窗并定位到对应分类。
    if (typeof bootstrap !== 'undefined' && typeof URLSearchParams !== 'undefined') {
        const entryKind = new URLSearchParams(location.search).get('config');
        if (['provider', 'mcp', 'skill', 'email'].includes(entryKind)) {
            tab(entryKind);
            bootstrap.Modal.getOrCreateInstance($('configDialog')).show();
        }
    }
    $('configModel').addEventListener('change', () => {
        if (kind === 'provider') setDefaultModelOptions(selectedModels(), $('configDefaultModel').value);
        updateModelSelectionInfo();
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
            }) : await api('Save', { id: editing, kind, type: $('mcpType').value, name: $('configName').value, url: $('configUrl').value, model: defaultModel, models, defaultModel, content: $('configContent').value, apiKey: $('configKey').value, clearSecret: $('clearKey').checked, enabled: $('configEnabled').checked });
            await load(); edit(state.configurations.find(x => x.id === result.id)); $('saveStatus').textContent = '已保存';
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
        try { await api('Delete', { id: editing, kind }); await load(); edit(); } catch (ex) { error(ex); }
    };
    // 优先使用剪贴板 API；普通 HTTP 页面或权限不可用时回退到选中文本复制。
    async function copyReply(content) {
        if (window.isSecureContext && navigator.clipboard?.writeText) {
            try {
                await navigator.clipboard.writeText(content);
                return;
            } catch {
                // 剪贴板权限被拒绝时，继续尝试浏览器的兼容复制方式。
            }
        }
        const activeElement = document.activeElement;
        const input = document.createElement('textarea');
        input.value = content;
        input.readOnly = true;
        input.tabIndex = -1;
        input.setAttribute('aria-hidden', 'true');
        input.style.position = 'fixed';
        input.style.left = '-9999px';
        input.style.top = '0';
        document.body.append(input);
        try {
            input.select();
            if (!document.execCommand('copy')) {
                throw new Error('复制失败');
            }
        } finally {
            input.remove();
            if (activeElement?.isConnected && !activeElement.disabled) {
                activeElement.focus({ preventScroll: true });
            }
        }
    }
    let chatSocket = null, chatSocketReadyPromise = null, activeChatRequest = null;
    function websocketChatUrl() {
        const scheme = location.protocol === 'https:' ? 'wss:' : 'ws:';
        return `${scheme}//${location.host}/api/ai-assistant/chat/ws`;
    }
    function rejectActiveChatRequest(message) {
        const request = activeChatRequest;
        activeChatRequest = null;
        request?.reject(new Error(message));
    }
    function handleChatSocketMessage(payload) {
        const request = activeChatRequest;
        if (!request) return;
        if (payload.type === 'activity' || payload.type === 'delta') {
            request.onEvent(payload);
            return;
        }
        if (payload.type === 'done') {
            activeChatRequest = null;
            request.onEvent(payload);
            request.resolve(payload);
            return;
        }
        if (payload.type === 'error') {
            const ex = new Error(payload.message || '对话失败，请重试。');
            ex.conversationId = payload.conversationId || 0;
            activeChatRequest = null;
            request.reject(ex);
        }
    }
    // 页面生命周期内复用同一条 WebSocket；服务端通过每 30 秒 Ping 保持连接。
    function ensureChatSocket() {
        if (chatSocket?.readyState === WebSocket.OPEN) return Promise.resolve(chatSocket);
        if (chatSocketReadyPromise) return chatSocketReadyPromise;
        const socket = new WebSocket(websocketChatUrl());
        chatSocket = socket;
        chatSocketReadyPromise = new Promise((resolve, reject) => {
            let ready = false;
            let settled = false;
            const timeout = setTimeout(() => {
                if (settled) return;
                settled = true;
                socket.close();
                reject(new Error('实时通道连接超时，请检查网络后重试。'));
            }, 10000);
            socket.onmessage = event => {
                let payload;
                try {
                    payload = JSON.parse(event.data);
                } catch {
                    rejectActiveChatRequest('服务器返回了无法解析的实时消息。');
                    return;
                }
                if (payload.type === 'ready') {
                    ready = true;
                    if (!settled) {
                        settled = true;
                        clearTimeout(timeout);
                        resolve(socket);
                    }
                    return;
                }
                handleChatSocketMessage(payload);
            };
            socket.onerror = () => {
                if (!settled) {
                    settled = true;
                    clearTimeout(timeout);
                    reject(new Error('实时连接失败，请检查网络后重试。'));
                }
                rejectActiveChatRequest('实时连接发生错误，请重试。');
            };
            socket.onclose = event => {
                clearTimeout(timeout);
                if (chatSocket === socket) {
                    chatSocket = null;
                    chatSocketReadyPromise = null;
                }
                if (!ready && !settled) {
                    settled = true;
                    reject(new Error('无法建立实时连接，请确认已登录后重试。'));
                }
                rejectActiveChatRequest(`实时连接已断开（代码 ${event.code}），请重试。`);
            };
        });
        return chatSocketReadyPromise;
    }
    async function chatOverWebSocket(body, onEvent) {
        const socket = await ensureChatSocket();
        return new Promise((resolve, reject) => {
            if (activeChatRequest) {
                reject(new Error('上一条消息仍在执行，请稍候。'));
                return;
            }
            activeChatRequest = { onEvent, resolve, reject };
            try {
                socket.send(JSON.stringify(body));
            } catch {
                activeChatRequest = null;
                reject(new Error('实时消息发送失败，请重试。'));
            }
        });
    }
    window.addEventListener('pagehide', () => chatSocket?.close(1000, 'page hidden'));

    function streamingAssistantMessage() {
        const item = document.createElement('div');
        item.className = 'p-3 mb-2 rounded border';
        const label = document.createElement('strong');
        label.textContent = '助手';
        const details = document.createElement('details');
        details.className = 'ai-activity-details my-2';
        details.open = true;
        const summary = document.createElement('summary');
        summary.textContent = '执行过程';
        const list = document.createElement('div');
        list.className = 'ai-activity-list';
        details.append(summary, list);
        const text = document.createElement('div');
        text.className = 'ai-markdown';
        text.style.overflowWrap = 'anywhere';
        const actions = document.createElement('div');
        actions.className = 'd-flex align-items-center gap-2 mt-2';
        const copy = document.createElement('button');
        copy.type = 'button';
        copy.className = 'btn btn-sm btn-outline-secondary';
        copy.textContent = '复制';
        copy.title = '复制这条回复的全部内容';
        const copyStatus = document.createElement('span');
        copyStatus.className = 'small text-muted';
        copyStatus.setAttribute('role', 'status');
        let content = '', renderFrame = 0;
        const render = () => {
            renderFrame = 0;
            text.innerHTML = markdown.render(content || '');
            item.scrollIntoView({ block: 'nearest' });
        };
        const scheduleRender = () => {
            if (!renderFrame) renderFrame = requestAnimationFrame(render);
        };
        copy.onclick = async () => {
            const restoreFocus = document.activeElement === copy;
            copy.disabled = true;
            copyStatus.textContent = '';
            try {
                await copyReply(content);
                copyStatus.className = 'small text-muted';
                copyStatus.textContent = '已复制';
            } catch {
                copyStatus.className = 'small text-danger';
                copyStatus.textContent = '复制失败，请选中文本手动复制';
            } finally {
                copy.disabled = false;
                if (restoreFocus && copy.isConnected) copy.focus({ preventScroll: true });
            }
        };
        actions.append(copy, copyStatus);
        item.append(label, details, text, actions);
        $('chatMessages').append(item);
        item.scrollIntoView({ block: 'nearest' });

        function updateActivity(progress) {
            let entry = Array.from(list.children).find(child => child.dataset.activityId === progress.id);
            if (!entry) {
                entry = document.createElement('div');
                entry.className = 'ai-activity-item';
                entry.dataset.activityId = progress.id || '';
                const icon = document.createElement('span');
                icon.className = 'ai-activity-icon';
                const body = document.createElement('div');
                body.className = 'ai-activity-body';
                const title = document.createElement('div');
                title.className = 'ai-activity-title';
                const detail = document.createElement('div');
                detail.className = 'ai-activity-detail';
                body.append(title, detail);
                entry.append(icon, body);
                list.append(entry);
            }
            entry.dataset.status = progress.status || 'running';
            const icon = entry.querySelector('.ai-activity-icon');
            icon.className = 'ai-activity-icon';
            if (progress.status === 'running') {
                icon.classList.add('spinner-border', 'spinner-border-sm');
                icon.textContent = '';
            } else if (progress.status === 'failed') {
                icon.classList.add('text-danger');
                icon.textContent = '!';
            } else {
                icon.classList.add('text-success');
                icon.textContent = '✓';
            }
            entry.querySelector('.ai-activity-title').textContent = progress.title || '';
            entry.querySelector('.ai-activity-detail').textContent = progress.detail || '';
            summary.textContent = `执行过程 · ${list.children.length} 步`;
            if (progress.status === 'running' && progress.title) {
                $('chatStatus').textContent = progress.title;
            }
        }
        function appendDelta(delta) {
            content += delta || '';
            scheduleRender();
        }
        function finish(reply) {
            content = reply || content;
            if (renderFrame) cancelAnimationFrame(renderFrame);
            render();
            details.open = false;
            summary.textContent = `执行过程 · ${list.children.length} 步（已完成）`;
            displayedMessages.push({ role: 'assistant', content });
        }
        function fail(message) {
            Array.from(list.children).forEach(entry => {
                if (entry.dataset.status === 'running') {
                    entry.dataset.status = 'failed';
                    const icon = entry.querySelector('.ai-activity-icon');
                    icon.className = 'ai-activity-icon text-danger';
                    icon.textContent = '!';
                }
            });
            details.open = false;
            const errorText = document.createElement('p');
            errorText.className = 'text-danger mt-2 mb-0';
            errorText.textContent = message;
            item.append(errorText);
        }
        return { updateActivity, appendDelta, finish, fail };
    }
    function message(role, content, { scroll = true } = {}) {
        const item = document.createElement('div'); item.className = 'p-3 mb-2 rounded ' + (role === 'user' ? 'bg-light' : role === 'error' ? 'border border-danger text-danger' : 'border');
        const label = document.createElement('strong'); label.textContent = role === 'user' ? '你' : role === 'error' ? '异常' : '助手';
        const text = document.createElement('div');
        text.style.overflowWrap = 'anywhere';
        if (role === 'assistant') {
            text.className = 'ai-markdown';
            text.innerHTML = markdown.render(content || '');
        } else {
            text.style.whiteSpace = 'pre-wrap';
            text.textContent = content;
        }
        item.append(label, text);
        if (role === 'assistant') {
            const actions = document.createElement('div');
            actions.className = 'd-flex align-items-center gap-2 mt-2';
            const copy = document.createElement('button');
            copy.type = 'button';
            copy.className = 'btn btn-sm btn-outline-secondary';
            copy.textContent = '复制';
            copy.title = '复制这条回复的全部内容';
            const status = document.createElement('span');
            status.className = 'small text-muted';
            status.setAttribute('role', 'status');
            copy.onclick = async () => {
                const restoreFocus = document.activeElement === copy;
                copy.disabled = true;
                status.textContent = '';
                try {
                    // 复制完整 Markdown 原文，保留换行、表格和代码块。
                    await copyReply(content || '');
                    status.className = 'small text-muted';
                    status.textContent = '已复制';
                } catch {
                    status.className = 'small text-danger';
                    status.textContent = '复制失败，请选中文本手动复制';
                } finally {
                    copy.disabled = false;
                    if (restoreFocus && copy.isConnected) {
                        copy.focus({ preventScroll: true });
                    }
                }
            };
            actions.append(copy, status);
            item.append(actions);
        }
        $('chatMessages').append(item);
        displayedMessages.push({ role, content: content || '' });
        if (scroll) item.scrollIntoView({ block: 'nearest' });
    }
    // 会话切换或开始发送时作废旧读取，避免慢请求覆盖当前会话和本轮回复。
    function invalidateMessageRequest() {
        messageRevision++;
        messageRequest?.controller.abort();
    }
    function clearMessages() {
        invalidateMessageRequest();
        displayedMessages = [];
        $('chatMessages').replaceChildren();
    }
    async function refreshMessages({ scroll = false, allowBusy = false, replace = false } = {}) {
        if (!conversation || (busy && !allowBusy)) return false;
        if (messageRequest) {
            if (!replace) return false;
            messageRequest.controller.abort();
        }
        const request = {
            conversation,
            revision: messageRevision,
            controller: new AbortController()
        };
        messageRequest = request;
        const timeout = setTimeout(() => request.controller.abort(), 15000);
        try {
            const messages = await api('Messages', undefined, `&id=${request.conversation}`, request.controller.signal);
            if (messageRequest !== request || conversation !== request.conversation
                || messageRevision !== request.revision || (busy && !allowBusy)) return false;
            if (!Array.isArray(messages) || messages.some(x => !x || typeof x.role !== 'string' || typeof x.content !== 'string')) {
                throw new Error('对话记录读取失败，请重试。');
            }
            const normalized = messages.map(x => ({ role: x.role, content: x.content }));
            if (JSON.stringify(normalized) === JSON.stringify(displayedMessages)) return true;
            const container = $('chatMessages');
            const scrollTop = container.scrollTop;
            displayedMessages = [];
            container.replaceChildren();
            normalized.forEach(x => message(x.role, x.content, { scroll: false }));
            if (scroll) {
                container.lastElementChild?.scrollIntoView({ block: 'nearest' });
            } else {
                // 后台结果自动到达时保持用户正在阅读的位置，不强制滚动到底部。
                container.scrollTop = scrollTop;
            }
            return true;
        } catch (ex) {
            if (messageRequest !== request || conversation !== request.conversation
                || messageRevision !== request.revision) return false;
            if (ex.name === 'AbortError') throw new Error('对话记录读取超时，请重试。');
            throw ex;
        } finally {
            clearTimeout(timeout);
            if (messageRequest === request) messageRequest = null;
        }
    }
    $('newChat').onclick = () => { if (busy) return; conversation = 0; $('chatHistory').value = '0'; clearMessages(); $('chatError').textContent = ''; };
    $('chatHistory').onchange = async () => {
        if (busy) return;
        conversation = Number($('chatHistory').value); clearMessages(); $('chatError').textContent = '';
        try { await refreshMessages({ scroll: true, replace: true }); }
        catch (ex) { $('chatError').textContent = ex.message; }
    };
    $('deleteChat').onclick = async () => {
        if (busy || !conversation || !confirm('删除该对话及全部消息？')) return;
        try { await api('Delete', { id: conversation, kind: 'conversation' }); $('newChat').click(); await load(); } catch (ex) { $('chatError').textContent = ex.message; }
    };
    $('chatForm').onsubmit = async e => {
        e.preventDefault(); if (busy) return;
        if (!hasSelectedProvider()) {
            $('chatError').textContent = '请等待配置加载完成，并选择已启用的大模型服务。';
            return;
        }
        const text = $('chatInput').value.trim(); if (!text) return;
        const selection = chatSelection();
        const request = { conversationId: conversation, providerId: selection.providerId, model: selection.model, skillId: Number($('chatSkill').value) || null, message: text };
        busy = true; invalidateMessageRequest(); ['sendChat', 'chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill'].forEach(id => $(id).disabled = true);
        $('chatError').textContent = ''; $('chatStatus').textContent = '正在连接实时通道…';
        message('user', text);
        const assistant = streamingAssistantMessage();
        assistant.updateActivity({ id: 'socket', kind: 'system', status: 'running', title: '正在连接实时通道', detail: '建立 WebSocket 对话连接' });
        try {
            const result = await chatOverWebSocket(request, event => {
                if (event.type === 'activity') {
                    assistant.updateActivity(event);
                } else if (event.type === 'delta') {
                    assistant.appendDelta(event.text);
                }
            });
            conversation = result.conversationId;
            assistant.finish(result.reply);
            $('chatInput').value = '';
            await load().catch(() => {});
        } catch (ex) {
            assistant.fail(ex.message);
            if (ex.conversationId) conversation = ex.conversationId;
            $('chatError').textContent = ex.message;
        }
        finally {
            busy = false;
            $('chatStatus').textContent = '';
            ['chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill'].forEach(id => $(id).disabled = false);
            updateChatAvailability();
        }
    };

    // 仅在页面可见、未发送且没有在途读取时刷新当前会话，执行结果无需手动重开对话。
    setInterval(() => {
        if (document.visibilityState === 'visible' && !busy && conversation && !messageRequest) {
            refreshMessages().catch(() => {});
        }
    }, 10000);
    tab('provider');
    load().catch(error);
})();
