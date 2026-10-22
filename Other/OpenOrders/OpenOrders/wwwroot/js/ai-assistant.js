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
    let providerTestRequest = null;
    let displayedMessages = [];
    let messageRevision = 0;
    let messageRequest = null;
    function hasSelectedProvider() {
        const id = Number($('chatProvider').value);
        return stateReady && id > 0 && state.configurations.some(item => item.id === id && item.kind === 'provider' && item.enabled);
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
        const address = x.url ? ` · ${x.url}` : '';
        return `${x.name}${x.model ? ` · ${x.model}` : ''}${address}`;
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
        state.configurations.filter(x => x.enabled).forEach(x => {
            if (x.kind === 'provider') option($('chatProvider'), x.id, x.model || x.name);
            if (x.kind === 'skill') option($('chatSkill'), x.id, x.name);
        });
        state.conversations.forEach(x => option($('chatHistory'), x.id, x.title));
        const providers = Array.from($('chatProvider').options);
        if (providers.length === 0) {
            option($('chatProvider'), '', '请先配置并启用模型');
        } else {
            $('chatProvider').value = providers.some(x => x.value === provider) ? provider : providers[0].value;
        }
        if (skill) $('chatSkill').value = skill;
        $('chatHistory').value = String(conversation);
        stateReady = true;
        updateChatAvailability();
    }
    function renderList() {
        $('configList').replaceChildren();
        state.configurations.filter(x => x.kind === kind).forEach(x => {
            const button = document.createElement('button'); button.type = 'button'; button.className = 'list-group-item list-group-item-action';
            button.textContent = configLabel(x) + (x.enabled ? '' : '（已停用）'); button.title = x.url || x.name; button.onclick = () => edit(x); $('configList').append(button);
        });
    }
    function emailSettings(x) {
        try { return JSON.parse(x.content || '{}') || {}; }
        catch { return {}; }
    }
    function edit(x = {}) {
        resetProviderTest();
        editing = x.id || 0; $('configName').value = x.name || ''; $('configUrl').value = x.url || ''; $('configModel').value = x.model || ''; $('mcpType').value = x.type || 'http';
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
        $('mcpType').parentElement.hidden = kind !== 'mcp';
        $('contentLabel').textContent = kind === 'skill' ? 'Skill 提示词（作为系统消息发送）' : 'MCP 配置说明';
        $('configHelp').textContent = kind === 'provider' ? '支持兼容 Chat Completions 的接口：填写根地址、/v1 地址或完整 /chat/completions 地址。' : kind === 'mcp' ? 'MCP 默认使用 http；sse 填写 SSE 地址；stdio 不需要 URL，配置内容填写 JSON：{"command":"程序","args":[],"env":{}}。' : '管理可在聊天中选用的提示词 Skill。';
        if (kind === 'email') $('configHelp').textContent = '填写发件邮箱的 SMTP 参数和授权码，保存后点击“发送测试邮件”。AI 聊天和定时任务均可使用已启用配置。QQ 邮箱通常需要在邮箱设置中开启 SMTP 并生成授权码。';
        renderList(); edit();
    }
    $('configTabs').onclick = e => { if (e.target.dataset.kind) tab(e.target.dataset.kind); };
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
                model: $('configModel').value,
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
            const result = kind === 'email' ? await api('SaveEmail', {
                id: editing, name: $('configName').value, password: $('configKey').value,
                clearPassword: $('clearKey').checked, enabled: $('configEnabled').checked,
                settings: {
                    host: $('emailHost').value, port: Number($('emailPort').value), security: $('emailSecurity').value,
                    userName: $('emailUser').value, fromAddress: $('emailFrom').value,
                    fromName: $('emailFromName').value, toAddress: $('emailTo').value
                }
            }) : await api('Save', { id: editing, kind, type: $('mcpType').value, name: $('configName').value, url: $('configUrl').value, model: $('configModel').value, content: $('configContent').value, apiKey: $('configKey').value, clearSecret: $('clearKey').checked, enabled: $('configEnabled').checked });
            await load(); edit(state.configurations.find(x => x.id === result.id)); $('saveStatus').textContent = '已保存';
        } catch (ex) { error(ex); } finally { submit.disabled = false; }
    };
    $('configForm').addEventListener('input', () => {
        if (kind === 'provider') resetProviderTest();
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
        busy = true; invalidateMessageRequest(); ['sendChat', 'chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill'].forEach(id => $(id).disabled = true);
        $('chatError').textContent = ''; $('chatStatus').textContent = '正在等待模型回复…';
        try {
            const result = await api('Chat', { conversationId: conversation, providerId: Number($('chatProvider').value), skillId: Number($('chatSkill').value) || null, message: text });
            conversation = result.conversationId; message('user', text); message('assistant', result.reply); $('chatInput').value = '';
            // 优先显示服务端持久化回执；列表或记录刷新失败仍保留已经收到的回复。
            await refreshMessages({ scroll: true, allowBusy: true, replace: true }).catch(() => {});
            await load().catch(() => {});
        } catch (ex) {
            if (ex.conversationId) {
                conversation = ex.conversationId;
                message('user', text);
                message('error', ex.message);
                await refreshMessages({ scroll: true, allowBusy: true, replace: true }).catch(() => {});
                await load().catch(() => {});
                $('chatHistory').value = String(conversation);
            }
            $('chatError').textContent = ex.message;
        }
        finally { busy = false; $('chatStatus').textContent = ''; ['chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill'].forEach(id => $(id).disabled = false); updateChatAvailability(); }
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
