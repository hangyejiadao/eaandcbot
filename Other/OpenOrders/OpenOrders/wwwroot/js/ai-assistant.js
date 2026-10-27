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
    let state = { configurations: [], conversations: [] }, conversation = 0, busy = false;
    let stateReady = false;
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
    async function load() {
        state = await api('State');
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
        updateAttachmentAvailability();
        maybeAutoProbeMultimodal();
    }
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
    let activeRunId = null, cancelRequested = false, runSequence = 0;
    function newRunId() {
        return `run-${Date.now().toString(36)}-${++runSequence}-${Math.random().toString(36).slice(2, 8)}`;
    }
    function updateCancelButton() {
        const button = $('cancelChat');
        if (!button) return;
        button.classList.toggle('d-none', !busy);
        button.disabled = cancelRequested;
        button.textContent = cancelRequested ? '正在取消…' : '取消';
    }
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
        if (payload.type === 'cancelled') {
            activeChatRequest = null;
            request.resolve({ ...payload, cancelled: true });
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
            displayedMessages.push({ role: 'assistant', content, attachments: [] });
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
        function cancel() {
            if (renderFrame) cancelAnimationFrame(renderFrame);
            renderFrame = 0;
            Array.from(list.children).forEach(entry => {
                if (entry.dataset.status === 'running') {
                    entry.dataset.status = 'cancelled';
                    const icon = entry.querySelector('.ai-activity-icon');
                    icon.className = 'ai-activity-icon text-secondary';
                    icon.textContent = '■';
                }
            });
            details.open = false;
            summary.textContent = `执行过程 · ${list.children.length} 步（已取消）`;
            const note = document.createElement('p');
            note.className = 'text-muted mt-2 mb-0';
            note.textContent = '已取消生成。';
            item.append(note);
            displayedMessages.push({ role: 'assistant', content: '已取消生成。', attachments: [] });
        }
        return { updateActivity, appendDelta, finish, fail, cancel };
    }
    function normalizeAttachments(list) {
        return (Array.isArray(list) ? list : []).map(item => ({
            id: Number(item?.id) || 0,
            fileName: String(item?.fileName || ''),
            contentType: String(item?.contentType || ''),
            size: Number(item?.size) || 0,
            isImage: Boolean(item?.isImage)
        }));
    }
    function message(role, content, { scroll = true, attachments = [] } = {}) {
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
        const normalizedAttachments = normalizeAttachments(attachments);
        if (normalizedAttachments.length > 0) {
            const strip = document.createElement('div');
            strip.className = 'message-attachments';
            normalizedAttachments.forEach(attachment => {
                if (attachment.isImage && attachment.id) {
                    const img = document.createElement('img');
                    img.className = 'message-attachment-image';
                    img.src = `/api/ai-assistant/attachments/${attachment.id}`;
                    img.alt = attachment.fileName || '附件图片';
                    strip.append(img);
                } else {
                    const chip = document.createElement('span');
                    chip.className = 'attachment-chip';
                    chip.textContent = attachment.fileName || '附件';
                    strip.append(chip);
                }
            });
            item.append(strip);
        }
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
        displayedMessages.push({ role, content: content || '', attachments: normalizedAttachments });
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
            const normalized = messages.map(x => ({ role: x.role, content: x.content, attachments: normalizeAttachments(x.attachments) }));
            if (JSON.stringify(normalized) === JSON.stringify(displayedMessages)) return true;
            const container = $('chatMessages');
            const scrollTop = container.scrollTop;
            displayedMessages = [];
            container.replaceChildren();
            normalized.forEach(x => message(x.role, x.content, { scroll: false, attachments: x.attachments }));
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
    // 取消当前轮：同时走 WebSocket 消息与取消接口两条通道，哪条先到服务端都触发同一登记的取消。
    $('cancelChat').onclick = async () => {
        if (!busy || cancelRequested) return;
        cancelRequested = true;
        updateCancelButton();
        $('chatStatus').textContent = '正在取消…';
        try {
            if (chatSocket?.readyState === WebSocket.OPEN) {
                chatSocket.send(JSON.stringify({ type: 'cancel', conversationId: conversation, runId: activeRunId }));
            }
        } catch { }
        try {
            await fetch('/api/ai-assistant/chat/cancel', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ conversationId: conversation, runId: activeRunId }) });
        } catch { }
    };
    // ===== 多模态附件：文件选择、粘贴、拖放，发送前先暂存再随消息提交 =====
    const maxAttachmentBytes = 500 * 1024 * 1024;
    const maxAttachmentsPerMessage = 5;
    const supportedAttachmentExtensions = ['.pdf', '.txt', '.md', '.markdown'];
    const supportedAttachmentTypes = ['image/png', 'image/jpeg', 'image/gif', 'image/webp', 'application/pdf', 'text/plain', 'text/markdown'];
    let pendingAttachments = [];
    function selectedModelIsMultimodal() {
        const selection = chatSelection();
        const provider = state.configurations.find(item => item.id === selection.providerId && item.kind === 'provider');
        return Array.isArray(provider?.multimodalModels) && provider.multimodalModels.includes(selection.model);
    }
    // 自动检测只对从未检测也从未人工设置的模型触发一次，结果以服务端持久化为准并合并回本地状态。
    const multimodalProbeAttempts = new Set();
    const multimodalProbeFailures = new Map();
    function selectedModelMultimodalEntry() {
        const selection = chatSelection();
        const provider = state.configurations.find(item => item.id === selection.providerId && item.kind === 'provider');
        if (!provider || !selection.model) return null;
        const entries = Array.isArray(provider.modelMultimodal) ? provider.modelMultimodal : [];
        return entries.find(entry => entry.name === selection.model) || null;
    }
    function mergeMultimodalProbeResult(provider, model, result) {
        if (!Array.isArray(provider.modelMultimodal)) provider.modelMultimodal = [];
        let entry = provider.modelMultimodal.find(item => item.name === model);
        if (!entry) {
            entry = { name: model, multimodal: false, checkedUtc: null };
            provider.modelMultimodal.push(entry);
        }
        entry.multimodal = Boolean(result?.supported);
        entry.checkedUtc = result?.checkedUtc || new Date().toISOString();
        provider.multimodalModels = provider.modelMultimodal
            .filter(item => item.multimodal)
            .map(item => item.name);
    }
    async function maybeAutoProbeMultimodal() {
        try {
            if (busy) return;
            const selection = chatSelection();
            if (!selection.providerId || !selection.model) return;
            const provider = state.configurations.find(item =>
                item.id === selection.providerId && item.kind === 'provider' && item.enabled);
            if (!provider) return;
            if (selectedModelIsMultimodal()) return;
            const entry = selectedModelMultimodalEntry();
            if (entry && entry.checkedUtc) return;
            const key = `${selection.providerId}:${selection.model}`;
            if (multimodalProbeAttempts.has(key)) return;
            multimodalProbeAttempts.add(key);
            $('attachmentHint').textContent = '附件：正在自动检测当前模型是否支持多模态…';
            try {
                const result = await api('ProbeMultimodal', { providerId: selection.providerId, model: selection.model });
                mergeMultimodalProbeResult(provider, selection.model, result);
                multimodalProbeFailures.delete(key);
            } catch (ex) {
                multimodalProbeFailures.set(key, ex.message || '检测失败');
            }
            updateAttachmentAvailability();
        } catch {
            // 自动检测是尽力而为，异常不影响正常对话。
        }
    }
    function updateAttachmentAvailability() {
        const enabled = selectedModelIsMultimodal();
        // 附件按钮始终可点：未开启多模态时点击或添加文件会走 addFiles 的提示；仅发送中禁用。
        $('attachFile').disabled = busy;
        if (enabled) {
            $('attachmentHint').textContent = '附件：当前模型支持多模态，可点“附件”选文件、把文件拖进对话区，或在输入框按 Ctrl+V 粘贴截图/文件（图片 png/jpg/gif/webp、PDF、txt、md，单个 ≤ 500 MB，每条 ≤ 5 个）。';
            return;
        }
        const selection = chatSelection();
        const failure = multimodalProbeFailures.get(`${selection.providerId}:${selection.model}`);
        $('attachmentHint').textContent = failure
            ? `附件：当前模型未开启多模态，自动检测失败（${failure}）；可在配置管理中对该模型点“自动检测”重试，或手动勾选“支持多模态”。`
            : '附件：当前模型未开启多模态，无法添加附件；可在配置管理中对该模型点“自动检测”，或手动勾选“支持多模态”。';
    }
    function isSupportedAttachment(file) {
        if (supportedAttachmentTypes.includes(file.type)) return true;
        const name = (file.name || '').toLowerCase();
        return supportedAttachmentExtensions.some(extension => name.endsWith(extension));
    }
    function addFiles(fileList) {
        const files = [...(fileList || [])];
        if (files.length === 0 || busy) return;
        if (!selectedModelIsMultimodal()) {
            $('chatError').textContent = '当前模型未开启多模态支持，无法添加附件。请在配置管理中对该模型点“自动检测”或勾选“支持多模态”，或改选多模态模型。';
            return;
        }
        for (const file of files) {
            if (pendingAttachments.length >= maxAttachmentsPerMessage) {
                $('chatError').textContent = `每条消息最多添加 ${maxAttachmentsPerMessage} 个附件。`;
                break;
            }
            if (file.size > maxAttachmentBytes) {
                $('chatError').textContent = `附件“${file.name || '粘贴的文件'}”超过 500 MB 上限。`;
                continue;
            }
            if (!isSupportedAttachment(file)) {
                $('chatError').textContent = `不支持的文件类型：${file.name || file.type || '未知文件'}，仅支持图片（png/jpg/gif/webp）、PDF、txt、md。`;
                continue;
            }
            const item = { file, name: file.name || '粘贴的图片', size: file.size, isImage: file.type.startsWith('image/'), objectUrl: null };
            if (item.isImage && typeof URL.createObjectURL === 'function') {
                item.objectUrl = URL.createObjectURL(file);
            }
            pendingAttachments.push(item);
        }
        renderAttachmentTray();
    }
    function renderAttachmentTray() {
        const tray = $('attachmentTray');
        tray.replaceChildren();
        tray.hidden = pendingAttachments.length === 0;
        pendingAttachments.forEach((item, index) => {
            const chip = document.createElement('span');
            chip.className = 'attachment-chip';
            if (item.isImage && item.objectUrl) {
                const img = document.createElement('img');
                img.className = 'attachment-thumb';
                img.src = item.objectUrl;
                img.alt = item.name;
                chip.append(img);
            }
            const label = document.createElement('span');
            label.textContent = item.name;
            const remove = document.createElement('button');
            remove.type = 'button';
            remove.className = 'btn-close attachment-remove';
            remove.setAttribute('aria-label', `移除附件 ${item.name}`);
            remove.onclick = () => removePendingAttachment(index);
            chip.append(label, remove);
            tray.append(chip);
        });
    }
    function removePendingAttachment(index) {
        const [removed] = pendingAttachments.splice(index, 1);
        if (removed?.objectUrl && typeof URL.revokeObjectURL === 'function') URL.revokeObjectURL(removed.objectUrl);
        renderAttachmentTray();
    }
    function clearPendingAttachments() {
        pendingAttachments.forEach(item => {
            if (item.objectUrl && typeof URL.revokeObjectURL === 'function') URL.revokeObjectURL(item.objectUrl);
        });
        pendingAttachments = [];
        renderAttachmentTray();
    }
    async function uploadPendingAttachments() {
        const uploaded = [];
        for (const item of pendingAttachments) {
            const form = new FormData();
            form.append('file', item.file, item.name);
            const response = await fetch('/api/ai-assistant/attachments', { method: 'POST', body: form });
            const data = await response.json().catch(() => ({}));
            if (!response.ok) throw new Error(data.error || data.message || '附件上传失败，请重试。');
            uploaded.push(data);
        }
        return uploaded;
    }
    $('attachFile').onclick = () => $('chatFileInput').click();
    $('chatFileInput').addEventListener('change', () => {
        addFiles($('chatFileInput').files);
        $('chatFileInput').value = '';
    });
    $('chatInput').addEventListener('paste', event => {
        const files = event.clipboardData?.files;
        if (files && files.length > 0) {
            event.preventDefault();
            addFiles(files);
        }
    });
    const chatDialogElement = $('chatDialog');
    chatDialogElement.addEventListener('dragover', event => {
        event.preventDefault();
        chatDialogElement.classList.add('attachment-drop-active');
    });
    chatDialogElement.addEventListener('dragleave', () => chatDialogElement.classList.remove('attachment-drop-active'));
    chatDialogElement.addEventListener('drop', event => {
        event.preventDefault();
        chatDialogElement.classList.remove('attachment-drop-active');
        addFiles(event.dataTransfer?.files);
    });
    $('chatProvider').addEventListener('change', () => {
        updateAttachmentAvailability();
        maybeAutoProbeMultimodal();
    });

    $('chatForm').onsubmit = async e => {
        e.preventDefault(); if (busy) return;
        if (!hasSelectedProvider()) {
            $('chatError').textContent = '请等待配置加载完成，并选择已启用的大模型服务。';
            return;
        }
        const text = $('chatInput').value.trim();
        if (!text && pendingAttachments.length === 0) return;
        const selection = chatSelection();
        busy = true; invalidateMessageRequest(); ['sendChat', 'chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill', 'attachFile'].forEach(id => $(id).disabled = true);
        activeRunId = newRunId(); cancelRequested = false; updateCancelButton();
        $('chatError').textContent = '';
        let uploadedAttachments = [];
        if (pendingAttachments.length > 0) {
            $('chatStatus').textContent = '正在上传附件…';
            try {
                uploadedAttachments = await uploadPendingAttachments();
                clearPendingAttachments();
            } catch (ex) {
                $('chatError').textContent = ex.message;
                busy = false;
                $('chatStatus').textContent = '';
                ['chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill'].forEach(id => $(id).disabled = false);
                updateChatAvailability();
                updateAttachmentAvailability();
                updateCancelButton();
                return;
            }
        }
        if (cancelRequested) {
            // 上传附件期间点了取消：附件已暂存但消息不再发送，界面直接恢复。
            busy = false;
            $('chatStatus').textContent = '';
            $('chatError').textContent = '已取消发送。';
            ['chatHistory', 'newChat', 'deleteChat', 'chatProvider', 'chatSkill'].forEach(id => $(id).disabled = false);
            updateChatAvailability();
            updateAttachmentAvailability();
            updateCancelButton();
            return;
        }
        const request = { conversationId: conversation, providerId: selection.providerId, model: selection.model, skillId: Number($('chatSkill').value) || null, message: text, attachmentIds: uploadedAttachments.map(item => item.id), runId: activeRunId };
        $('chatStatus').textContent = '正在连接实时通道…';
        message('user', text, { attachments: uploadedAttachments });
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
            if (result.cancelled) {
                assistant.cancel();
            } else {
                assistant.finish(result.reply);
            }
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
            updateAttachmentAvailability();
            updateCancelButton();
        }
    };

    // 仅在页面可见、未发送且没有在途读取时刷新当前会话，执行结果无需手动重开对话。
    setInterval(() => {
        if (document.visibilityState === 'visible' && !busy && conversation && !messageRequest) {
            refreshMessages().catch(() => {});
        }
    }, 10000);
    load().catch(error);
})();
