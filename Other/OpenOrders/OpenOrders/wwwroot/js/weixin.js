(() => {
    const $ = id => document.getElementById(id);
    let state = null, login = null, busy = false, polling = false, timer = null, dirty = false, stopped = false;
    const terminal = new Set(['confirmed', 'expired', 'verify_code_blocked', 'binded_redirect']);
    const labels = { connected: '已连接', paused: '已暂停', retrying: '正在重连', expired: '登录已失效，请重新扫码', processing: '处理中或上次处理被中断', replied: '已回复', failed: 'AI 执行失败', unconfirmed: '处理或回复未确认' };
    async function api(handler, body, timeout = 45000) {
        const controller = new AbortController();
        const cancel = setTimeout(() => controller.abort(), timeout);
        try {
            const response = await fetch(`/Weixin?handler=${handler}`, {
                method: body === undefined ? 'GET' : 'POST', cache: 'no-store', signal: controller.signal,
                headers: body === undefined ? {} : { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('#weixinApp input[name="__RequestVerificationToken"]').value },
                body: body === undefined ? undefined : JSON.stringify(body)
            });
            if (response.redirected) throw new Error('登录已过期，请刷新页面重新登录。');
            const data = await response.json();
            if (!response.ok) throw new Error((data.error || '操作未成功，请稍后重试。') + (data.traceId ? `（请求标识：${data.traceId}）` : ''));
            return data;
        } catch (error) {
            if (error.name === 'AbortError') throw new Error('连接等待超时，请稍后重试。');
            throw error;
        } finally { clearTimeout(cancel); }
    }
    function showError(error) { $('weixinError').textContent = error.message; $('weixinError').hidden = false; }
    function providerSelection() {
        try {
            const value = JSON.parse($('weixinProvider').value);
            return Array.isArray(value) && value.length === 2
                ? { providerId: Number(value[0]), model: String(value[1]) }
                : { providerId: 0, model: '' };
        } catch {
            return { providerId: 0, model: '' };
        }
    }
    function providerModels(item) {
        if (Array.isArray(item?.models) && item.models.length > 0) return item.models;
        return item?.model ? [item.model] : [];
    }
    function settings() {
        const provider = providerSelection();
        return { providerId: provider.providerId, model: provider.model, skillId: Number($('weixinSkill').value) || null, enabled: $('weixinEnabled').checked };
    }
    function buttons() {
        const account = state?.account;
        const canTest = !!account && account.status !== 'expired';
        $('weixinBegin').disabled = busy || !providerSelection().providerId;
        $('weixinSave').disabled = busy || !account;
        $('weixinTest').hidden = !account;
        $('weixinTestBlock').hidden = !account;
        $('weixinTest').disabled = busy || !canTest || !state?.hasContext;
        $('weixinTestText').disabled = busy || !canTest;
        $('weixinTest').title = state?.hasContext
            ? '向最近一次微信私聊发送一条测试消息'
            : '请先在微信中向机器人发送一条消息，建立会话上下文后即可测试';
        $('weixinDisconnect').disabled = busy || (!account && !login);
    }
    function renderLogin(value) {
        login = value;
        $('weixinQr').hidden = !value?.image;
        if (value?.image?.startsWith('data:image/png;base64,')) $('weixinQr').src = value.image;
        else $('weixinQr').removeAttribute('src');
        $('weixinQrPlaceholder').hidden = !!value;
        $('weixinLoginStatus').textContent = value?.message || '';
        $('weixinVerifyForm').hidden = value?.status !== 'need_verifycode';
        buttons();
    }
    async function load(initial = false) {
        state = await api('State');
        const account = state.account;
        const provider = initial
            ? JSON.stringify([account?.providerId || 0, account?.model || ''])
            : $('weixinProvider').value;
        const skill = initial ? String(account?.skillId || '') : $('weixinSkill').value;
        $('weixinProvider').replaceChildren();
        $('weixinSkill').replaceChildren(new Option('不使用 Skill', ''));
        state.configurations.forEach(item => {
            if (item.kind === 'provider') {
                providerModels(item).forEach(model => $('weixinProvider').add(new Option(
                    `${model} · ${item.name}`,
                    JSON.stringify([item.id, model]))));
            }
            if (item.kind === 'skill') $('weixinSkill').add(new Option(item.name, item.id));
        });
        if ($('weixinProvider').options.length === 0) $('weixinProvider').add(new Option('请先配置并启用大模型项目', ''));
        if ([...$('weixinProvider').options].some(item => item.value === provider)) $('weixinProvider').value = provider;
        else if ($('weixinProvider').options.length > 0) $('weixinProvider').selectedIndex = 0;
        if ([...$('weixinSkill').options].some(item => item.value === skill)) $('weixinSkill').value = skill;
        if (initial || !dirty) $('weixinEnabled').checked = account?.enabled ?? true;
        $('weixinStatus').textContent = account ? `${labels[account.status] || account.status}${account.lastError ? '：' + account.lastError : ''}` : '尚未绑定个人微信';
        $('weixinStatus').className = `alert ${account?.enabled && account.status === 'connected' ? 'alert-success' : 'alert-secondary'}`;
        $('weixinLastPoll').textContent = account?.lastPollUtc ? `最近连接：${new Date(account.lastPollUtc + (account.lastPollUtc.endsWith('Z') ? '' : 'Z')).toLocaleString('zh-CN', { timeZone: 'Asia/Shanghai' })}（北京时间）` : '';
        const contextInfo = $('weixinContextInfo');
        if (state?.hasContext && state?.contextUpdatedUtc) {
            const refreshed = new Date(state.contextUpdatedUtc + (state.contextUpdatedUtc.endsWith('Z') ? '' : 'Z'));
            const hours = Math.max(0, Math.round((Date.now() - refreshed.getTime()) / 3600000));
            const age = hours < 1 ? '不到 1 小时' : hours < 48 ? `约 ${hours} 小时` : `约 ${Math.round(hours / 24)} 天`;
            const refreshedText = refreshed.toLocaleString('zh-CN', { timeZone: 'Asia/Shanghai' });
            const expires = state.contextExpiresUtc
                ? new Date(state.contextExpiresUtc + (state.contextExpiresUtc.endsWith('Z') ? '' : 'Z'))
                : null;
            const remainingMs = expires ? expires.getTime() - Date.now() : null;
            if (remainingMs != null && remainingMs <= 0) {
                contextInfo.className = 'small text-danger mb-3';
                contextInfo.textContent = `上下文最后刷新：${refreshedText}（${age}前，北京时间）。已超过预计的 24 小时有效期，可能随时失效，请尽快在微信中向机器人发送一条消息刷新。`;
            } else {
                contextInfo.className = 'small text-muted mb-3';
                const remainingHours = remainingMs == null ? null : remainingMs / 3600000;
                const remaining = remainingHours == null
                    ? ''
                    : remainingHours < 1
                        ? `约 ${Math.max(1, Math.round(remainingMs / 60000))} 分钟`
                        : remainingHours < 48
                            ? `约 ${Math.round(remainingHours)} 小时`
                            : `约 ${Math.round(remainingHours / 24)} 天`;
                contextInfo.textContent = `上下文最后刷新：${refreshedText}（${age}前，北京时间）${remaining ? `，预计还剩 ${remaining}（按 24 小时有效期估算）` : ''}。`;
            }
        } else if (state?.hasContext) {
            contextInfo.className = 'small text-muted mb-3';
            contextInfo.textContent = '上下文最后刷新：暂无记录，下次收到微信消息后开始记录。';
        } else {
            contextInfo.className = 'small text-muted mb-3';
            contextInfo.textContent = '';
        }
        $('weixinRecent').replaceChildren();
        (state.recent || []).forEach(item => {
            const row = document.createElement('li');
            row.className = 'list-group-item text-break';
            row.textContent = `${labels[item.status] || item.status}${item.error ? '：' + item.error : ''} · ${item.id}`;
            $('weixinRecent').append(row);
        });
        if (!state.recent?.length) {
            const row = document.createElement('li'); row.className = 'list-group-item text-muted'; row.textContent = '暂无消息。'; $('weixinRecent').append(row);
        }
        if (initial && state.login) renderLogin(state.login);
        buttons();
    }
    function schedulePoll(delay = 1500) {
        clearTimeout(timer);
        if (stopped || !login || terminal.has(login.status) || login.status === 'need_verifycode') return;
        timer = setTimeout(() => poll().catch(showError), delay);
    }
    async function poll(verifyCode = null) {
        if (stopped || !login || polling) return;
        if (Date.now() >= Date.parse(login.expiresUtc.endsWith('Z') ? login.expiresUtc : login.expiresUtc + 'Z')) {
            renderLogin({ ...login, status: 'expired', image: null, message: '二维码已过期，请重新生成。' });
            return;
        }
        const sessionId = login.sessionId;
        polling = true;
        try {
            const result = await api('Poll', { sessionId, verifyCode });
            if (login?.sessionId !== sessionId) return;
            renderLogin(result);
            if (result.status === 'confirmed') { dirty = false; await load(true); }
        } catch (error) {
            if (login?.sessionId === sessionId) showError(error);
        } finally { polling = false; schedulePoll(2500); }
    }
    async function action(operation) {
        if (busy) return;
        busy = true; buttons(); $('weixinError').hidden = true; $('weixinActionStatus').textContent = '';
        try { await operation(); }
        catch (error) { showError(error); }
        finally { busy = false; buttons(); }
    }
    $('weixinSettings').addEventListener('input', () => { dirty = true; buttons(); });
    $('weixinBegin').onclick = () => action(async () => {
        if (!providerSelection().providerId) throw new Error('请先在 AI 助手中保存并启用大模型请求地址。');
        clearTimeout(timer); renderLogin(null);
        $('weixinLoginStatus').textContent = '正在获取微信登录二维码…';
        try {
            renderLogin(await api('Begin', settings()));
            schedulePoll();
        } catch (error) {
            await load(true).catch(() => {});
            throw error;
        }
    });
    $('weixinSettings').onsubmit = event => {
        event.preventDefault();
        action(async () => {
            await api('Save', settings());
            clearTimeout(timer); renderLogin(null); dirty = false;
            await load(true);
            $('weixinActionStatus').textContent = '设置已保存，未完成的旧扫码流程已取消。';
        });
    };
    $('weixinTestText').addEventListener('keydown', event => {
        if (event.key === 'Enter') {
            event.preventDefault();
            if (!$('weixinTest').hidden && !$('weixinTest').disabled) $('weixinTest').click();
        }
    });
    $('weixinTest').onclick = () => action(async () => {
        if (!state?.hasContext) throw new Error('请先在微信中向机器人发送一条消息，建立会话上下文后再测试。');
        const result = await api('TestMessage', { text: $('weixinTestText').value });
        const parts = Number(result.parts) || 1;
        $('weixinActionStatus').textContent = `测试消息已由微信接口确认接收（${parts} 段），请查看微信。`;
    });
    $('weixinDisconnect').onclick = () => action(async () => {
        if (!confirm('解除本地微信绑定并停止接收消息？已有 AI 历史会保留。')) return;
        clearTimeout(timer); renderLogin(null);
        await api('Disconnect', {}); dirty = false; await load(true); $('weixinActionStatus').textContent = '本地绑定已解除。';
    });
    $('weixinVerifyForm').onsubmit = event => {
        event.preventDefault();
        const code = $('weixinVerifyCode').value.trim(); $('weixinVerifyCode').value = '';
        if (!/^[0-9]{1,16}$/.test(code)) return showError(new Error('请输入手机微信显示的数字配对码。'));
        poll(code).catch(showError);
    };
    load(true).then(() => schedulePoll()).catch(showError);
    setInterval(() => { if (document.visibilityState === 'visible' && !busy) load().catch(showError); }, 10000);
    window.addEventListener('pagehide', () => { stopped = true; clearTimeout(timer); });
    window.addEventListener('pageshow', () => { stopped = false; schedulePoll(); });
})();
