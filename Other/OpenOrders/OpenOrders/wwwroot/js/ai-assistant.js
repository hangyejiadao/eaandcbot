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
        // 浏览器禁止本地存储时，仍允许正常选择和发送消息。
        try {
            localStorage.setItem(defaultProviderKey, $('chatProvider').value);
        } catch {
            // 当前页面继续保留选择，重新打开时回退到第一个启用模型。
        }
    };
    let state = { configurations: [], conversations: [] }, kind = 'provider', editing = 0, conversation = 0, busy = false;
    async function api(handler, body, query = '') {
        const response = await fetch(`/AiAssistant?handler=${handler}${query}`, body === undefined ? {} : {
            method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('#aiApp input[name="__RequestVerificationToken"]').value }, body: JSON.stringify(body)
        });
        if (response.redirected) throw new Error('登录已过期，请刷新页面重新登录。');
        const data = await response.json().catch(() => ({}));
        if (!response.ok) { const ex = new Error(data.error || '操作失败，请重试。'); ex.conversationId = data.conversationId || 0; throw ex; }
        return data;
    }
    function error(ex) { $('aiError').textContent = ex.message; $('aiError').classList.remove('d-none'); }
    function option(select, value, label) { select.add(new Option(label, value)); }
    function configLabel(x) {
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
    }
    function renderList() {
        $('configList').replaceChildren();
        state.configurations.filter(x => x.kind === kind).forEach(x => {
            const button = document.createElement('button'); button.type = 'button'; button.className = 'list-group-item list-group-item-action';
            button.textContent = configLabel(x) + (x.enabled ? '' : '（已停用）'); button.title = x.url || x.name; button.onclick = () => edit(x); $('configList').append(button);
        });
    }
    function edit(x = {}) {
        editing = x.id || 0; $('configName').value = x.name || ''; $('configUrl').value = x.url || ''; $('configModel').value = x.model || ''; $('mcpType').value = x.type || 'http';
        $('mcpTestResult').textContent = ''; $('testMcp').disabled = !editing;
        $('configKey').value = x.secret || ''; $('configKey').type = 'password'; $('toggleKeyVisibility').textContent = '显示'; $('toggleKeyVisibility').setAttribute('aria-pressed', 'false'); $('clearKey').checked = false; $('configContent').value = x.content || ''; $('configEnabled').checked = x.enabled ?? true;
        $('keyStatus').textContent = x.hasSecret ? '已保存密钥（加密存储）' : '未保存密钥'; $('deleteConfig').disabled = !editing; $('saveStatus').textContent = '';
    }
    function tab(next) {
        kind = next;
        $('mcpTestPanel').hidden = kind !== 'mcp';
        document.querySelectorAll('[data-kind]').forEach(x => x.classList.toggle('active', x.dataset.kind === kind));
        document.querySelectorAll('[data-field]').forEach(x => x.hidden = x.dataset.field === 'content' ? kind === 'provider' : x.dataset.field === 'model' ? kind !== 'provider' : kind === 'skill');
        $('configUrl').required = kind !== 'skill' && $('mcpType').value !== 'stdio'; $('configModel').required = kind === 'provider';
        $('mcpType').parentElement.hidden = kind !== 'mcp';
        $('contentLabel').textContent = kind === 'skill' ? 'Skill 提示词（作为系统消息发送）' : 'MCP 配置说明';
        $('configHelp').textContent = kind === 'provider' ? '支持兼容 Chat Completions 的接口：填写根地址、/v1 地址或完整 /chat/completions 地址。' : kind === 'mcp' ? 'MCP 默认使用 http；sse 填写 SSE 地址；stdio 不需要 URL，配置内容填写 JSON：{"command":"程序","args":[],"env":{}}。' : '管理可在聊天中选用的提示词 Skill。';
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
    $('configForm').onsubmit = async e => {
        e.preventDefault(); $('aiError').classList.add('d-none');
        const submit = e.submitter; submit.disabled = true;
        try {
            const result = await api('Save', { id: editing, kind, type: $('mcpType').value, name: $('configName').value, url: $('configUrl').value, model: $('configModel').value, content: $('configContent').value, apiKey: $('configKey').value, clearSecret: $('clearKey').checked, enabled: $('configEnabled').checked });
            await load(); edit(state.configurations.find(x => x.id === result.id)); $('saveStatus').textContent = '已保存';
        } catch (ex) { error(ex); } finally { submit.disabled = false; }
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
    function message(role, content) {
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
        item.scrollIntoView({ block: 'nearest' });
    }
    $('newChat').onclick = () => { if (busy) return; conversation = 0; $('chatHistory').value = '0'; $('chatMessages').replaceChildren(); $('chatError').textContent = ''; };
    $('chatHistory').onchange = async () => {
        if (busy) return;
        conversation = Number($('chatHistory').value); $('chatMessages').replaceChildren();
        try { if (conversation) (await api('Messages', undefined, `&id=${conversation}`)).forEach(x => message(x.role, x.content)); }
        catch (ex) { $('chatError').textContent = ex.message; }
    };
    $('deleteChat').onclick = async () => {
        if (busy || !conversation || !confirm('删除该对话及全部消息？')) return;
        try { await api('Delete', { id: conversation, kind: 'conversation' }); $('newChat').click(); await load(); } catch (ex) { $('chatError').textContent = ex.message; }
    };
    $('chatForm').onsubmit = async e => {
        e.preventDefault(); if (busy) return;
        const text = $('chatInput').value.trim(); if (!text) return;
        busy = true; ['sendChat', 'chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill'].forEach(id => $(id).disabled = true);
        $('chatError').textContent = ''; $('chatStatus').textContent = '正在等待模型回复…';
        try {
            const result = await api('Chat', { conversationId: conversation, providerId: Number($('chatProvider').value), skillId: Number($('chatSkill').value) || null, message: text });
            conversation = result.conversationId; message('user', text); message('assistant', result.reply); $('chatInput').value = ''; await load();
        } catch (ex) { if (ex.conversationId) { conversation = ex.conversationId; await load(); $('chatHistory').value = String(conversation); } $('chatError').textContent = ex.message; }
        finally { busy = false; $('chatStatus').textContent = ''; ['sendChat', 'chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill'].forEach(id => $(id).disabled = false); }
    };
    tab('provider');
    load().catch(error);
})();
