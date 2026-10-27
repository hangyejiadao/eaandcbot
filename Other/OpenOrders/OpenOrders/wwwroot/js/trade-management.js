(() => {
    const $ = id => document.getElementById(id);
    let inFlight = false;
    let dialogOpen = false;
    let sltpState = { kind: 'position', ticket: '', symbol: '' };
    let confirmAction = null;

    async function api(handler, body) {
        const options = body === undefined ? { cache: 'no-store' } : {
            method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('#tradeApp input[name="__RequestVerificationToken"]').value }, body: JSON.stringify(body)
        };
        const response = await fetch(`/TradeManagement?handler=${handler}`, options);
        if (response.redirected) throw new Error('登录已过期，请刷新页面重新登录。');
        const data = await response.json().catch(() => ({}));
        if (!response.ok) throw new Error(data.error || data.message || '操作失败，请重试。');
        return data;
    }

    function showError(ex) {
        const banner = $('tradeError');
        banner.textContent = ex.message;
        banner.hidden = false;
    }
    function hideError() {
        $('tradeError').hidden = true;
    }
    function toast(message) {
        const el = $('tradeToast');
        el.textContent = message;
        el.hidden = false;
        if (typeof setTimeout !== 'undefined') {
            setTimeout(() => { el.hidden = true; }, 3000);
        }
    }

    function fmtNum(value, digits = 2) {
        const n = Number(value);
        return Number.isFinite(n) ? n.toFixed(digits) : '—';
    }
    function fmtPrice(value) {
        if (value === null || value === undefined) return '—';
        const n = Number(value);
        return Number.isFinite(n) ? String(Number(n.toFixed(5))) : '—';
    }
    function fmtLevel(value) {
        const n = Number(value);
        return !Number.isFinite(n) || n === 0 ? '—' : fmtPrice(n);
    }
    function fmtProfit(value) {
        const n = Number(value);
        if (!Number.isFinite(n)) return '—';
        return `${n >= 0 ? '+' : '-'}${Math.abs(n).toFixed(2)}`;
    }
    function profitClass(value) {
        return Number(value) >= 0 ? 'text-danger' : 'text-success';
    }
    function orderTypeText(type) {
        const map = {
            buy_limit: '买入限价', sell_limit: '卖出限价',
            buy_stop: '买入止损', sell_stop: '卖出止损',
            buy_stop_limit: '买入止损限价', sell_stop_limit: '卖出止损限价'
        };
        return map[type] || type || '—';
    }
    function directionText(type) {
        if (type === 'buy') return '多';
        if (type === 'sell') return '空';
        return type || '—';
    }

    function cell(text, className) {
        const td = document.createElement('td');
        td.textContent = text === null || text === undefined ? '' : String(text);
        if (className) td.className = className;
        return td;
    }
    function actionButton(text, className, handler) {
        const button = document.createElement('button');
        button.type = 'button';
        button.className = className;
        button.textContent = text;
        button.onclick = handler;
        return button;
    }

    function renderAccount(account) {
        const bar = $('accountInfo');
        bar.replaceChildren();
        const currency = account.currency || '';
        const items = [
            ['服务器 / 账号', `${account.server || '—'} / ${account.login || '—'}`],
            ['余额', `${fmtNum(account.balance)} ${currency}`.trim()],
            ['净值', `${fmtNum(account.equity)} ${currency}`.trim()],
            ['占用保证金', `${fmtNum(account.margin)} ${currency}`.trim()],
            ['可用保证金', `${fmtNum(account.marginFree)} ${currency}`.trim()]
        ];
        items.forEach(([label, value]) => {
            const wrap = document.createElement('div');
            const name = document.createElement('div');
            name.className = 'text-muted small';
            name.textContent = label;
            const val = document.createElement('div');
            val.className = 'fw-semibold';
            val.textContent = value;
            wrap.append(name, val);
            bar.append(wrap);
        });
    }

    function renderSummary(data) {
        const currency = (data.account && data.account.currency) || '';
        $('sumTotalVolume').textContent = `${fmtNum(data.totalVolume)} 手`;
        $('sumDirection').textContent = `多 ${fmtNum(data.buyVolume)} 手 · 空 ${fmtNum(data.sellVolume)} 手`;
        const positionsProfit = $('sumPositionsProfit');
        positionsProfit.textContent = `${fmtProfit(data.positionsProfit)} ${currency}`.trim();
        positionsProfit.className = `fs-4 fw-semibold ${profitClass(data.positionsProfit)}`;
        const accountProfit = $('sumAccountProfit');
        const accountProfitValue = data.account ? data.account.profit : null;
        accountProfit.textContent = accountProfitValue === null ? '—' : `${fmtProfit(accountProfitValue)} ${currency}`.trim();
        accountProfit.className = `fs-4 fw-semibold ${accountProfitValue === null ? '' : profitClass(accountProfitValue)}`;
        $('sumCounts').textContent = `${(data.positions || []).length} / ${(data.orders || []).length}`;
        if (data.fetchedAtUtc) {
            const time = new Date(data.fetchedAtUtc).toLocaleTimeString('zh-CN', { hour12: false });
            $('refreshState').textContent = `每 2 秒自动刷新 · 上次 ${time}`;
        }
    }

    function renderPositions(positions) {
        const body = $('positionsBody');
        body.replaceChildren();
        $('positionsEmpty').hidden = positions.length > 0;
        positions.forEach(x => {
            const tr = document.createElement('tr');
            const direction = cell('');
            const badge = document.createElement('span');
            badge.className = `badge ${x.type === 'buy' ? 'text-bg-danger' : x.type === 'sell' ? 'text-bg-success' : 'text-bg-secondary'}`;
            badge.textContent = directionText(x.type);
            direction.append(badge);
            const actions = cell('');
            actions.append(
                actionButton('止盈止损', 'btn btn-sm btn-outline-primary me-1', () => openSlTp('position', x)),
                actionButton('平仓', 'btn btn-sm btn-outline-danger', () => askClose(x)));
            tr.append(
                cell(x.ticket), cell(x.symbol), direction,
                cell(fmtNum(x.volume)), cell(fmtPrice(x.openPrice)), cell(fmtPrice(x.currentPrice)),
                cell(fmtLevel(x.stopLoss)), cell(fmtLevel(x.takeProfit)),
                cell(fmtProfit(x.profit), profitClass(x.profit)),
                cell(x.openTime || '—'), cell(x.magic || '—'), cell(x.comment || ''),
                actions);
            body.append(tr);
        });
    }

    function renderOrders(orders) {
        const body = $('ordersBody');
        body.replaceChildren();
        $('ordersEmpty').hidden = orders.length > 0;
        orders.forEach(x => {
            const tr = document.createElement('tr');
            const actions = cell('');
            actions.append(
                actionButton('止盈止损', 'btn btn-sm btn-outline-primary me-1', () => openSlTp('order', x)),
                actionButton('删除', 'btn btn-sm btn-outline-danger', () => askDelete(x)));
            tr.append(
                cell(x.ticket), cell(x.symbol), cell(orderTypeText(x.type)),
                cell(fmtNum(x.volume)), cell(fmtPrice(x.price)), cell(fmtPrice(x.currentPrice)),
                cell(fmtLevel(x.stopLoss)), cell(fmtLevel(x.takeProfit)),
                cell(x.setupTime || '—'), cell(x.magic || '—'), cell(x.comment || ''),
                actions);
            body.append(tr);
        });
    }

    function renderAll(data) {
        renderAccount(data.account || {});
        renderSummary(data);
        renderPositions(data.positions || []);
        renderOrders(data.orders || []);
    }

    // 弹出框在测试沙箱等没有 Bootstrap 的环境中只维护打开状态，不做视觉展示。
    function showDialog(id) {
        dialogOpen = true;
        if (typeof bootstrap !== 'undefined') bootstrap.Modal.getOrCreateInstance($(id)).show();
    }
    function hideDialog(id) {
        dialogOpen = false;
        if (typeof bootstrap !== 'undefined') bootstrap.Modal.getOrCreateInstance($(id)).hide();
    }

    function openSlTp(kind, item) {
        sltpState = { kind, ticket: item.ticket, symbol: item.symbol };
        $('sltpContext').textContent = `${kind === 'position' ? '持仓' : '挂单'} · 票号 ${item.ticket} · ${item.symbol}`;
        $('sltpSl').value = item.stopLoss ? String(item.stopLoss) : '';
        $('sltpTp').value = item.takeProfit ? String(item.takeProfit) : '';
        $('sltpStatus').textContent = '';
        showDialog('sltpDialog');
    }

    function askConfirm(title, text, action) {
        $('confirmDialogTitle').textContent = title;
        $('confirmText').textContent = text;
        $('confirmStatus').textContent = '';
        confirmAction = action;
        showDialog('confirmDialog');
    }
    function askClose(x) {
        askConfirm(
            '确认平仓',
            `平仓 ${x.symbol} ${directionText(x.type)} ${fmtNum(x.volume)} 手（票号 ${x.ticket}），当前盈亏 ${fmtProfit(x.profit)}，确认平仓？`,
            async () => {
                await api('Close', { symbol: x.symbol, positionTicket: x.ticket });
                toast('平仓指令已发送。');
                refresh();
            });
    }
    function askDelete(x) {
        askConfirm(
            '确认删除挂单',
            `删除挂单 ${x.symbol} ${orderTypeText(x.type)} ${fmtNum(x.volume)} 手（票号 ${x.ticket}），确认删除？`,
            async () => {
                await api('DeleteOrder', { symbol: x.symbol, orderTicket: x.ticket });
                toast('挂单已删除。');
                refresh();
            });
    }

    $('sltpForm').onsubmit = async e => {
        e.preventDefault();
        const slRaw = $('sltpSl').value.trim();
        const tpRaw = $('sltpTp').value.trim();
        const sl = slRaw === '' ? null : Number(slRaw);
        const tp = tpRaw === '' ? null : Number(tpRaw);
        if (sl === null && tp === null) {
            $('sltpStatus').textContent = '止盈和止损至少填写一项（留空表示保持不变，填 0 表示清除）。';
            return;
        }
        if ((sl !== null && (!Number.isFinite(sl) || sl < 0)) || (tp !== null && (!Number.isFinite(tp) || tp < 0))) {
            $('sltpStatus').textContent = '止盈止损必须是大于等于 0 的数字。';
            return;
        }
        const submit = e.submitter || $('sltpSubmit');
        if (submit) submit.disabled = true;
        try {
            await api('ModifySlTp', { symbol: sltpState.symbol, ticket: sltpState.ticket, ticketKind: sltpState.kind, sl, tp });
            hideDialog('sltpDialog');
            toast('止盈止损已设置。');
            refresh();
        } catch (ex) {
            $('sltpStatus').textContent = ex.message;
        } finally {
            if (submit) submit.disabled = false;
        }
    };
    $('confirmYes').onclick = async () => {
        if (!confirmAction) return;
        const action = confirmAction;
        confirmAction = null;
        $('confirmYes').disabled = true;
        try {
            await action();
        } catch (ex) {
            showError(ex);
        } finally {
            hideDialog('confirmDialog');
            $('confirmYes').disabled = false;
        }
    };
    $('confirmNo').onclick = () => hideDialog('confirmDialog');
    $('refreshNow').onclick = () => refresh();

    async function refresh() {
        // 上一拍请求未回来、弹窗打开或页面不可见时跳过这一拍，避免并发叠加与无谓拉取。
        if (inFlight || dialogOpen) return;
        if (typeof document !== 'undefined' && document.hidden) return;
        inFlight = true;
        try {
            const data = await api('Overview');
            renderAll(data);
            hideError();
        } catch (ex) {
            showError(ex);
        } finally {
            inFlight = false;
        }
    }

    // Bootstrap 自行关闭弹窗（点 × 或遮罩）时同步打开状态并立即补刷一次。
    if (typeof bootstrap !== 'undefined') {
        ['sltpDialog', 'confirmDialog'].forEach(id => {
            $(id).addEventListener('hidden.bs.modal', () => {
                dialogOpen = false;
                refresh();
            });
        });
    }
    if (typeof document !== 'undefined' && document.addEventListener) {
        document.addEventListener('visibilitychange', () => {
            if (!document.hidden) refresh();
        });
    }
    refresh();
    // MT5 MCP 是拉取式接口，2 秒轮询是这条链路能做到的最实时方式。
    if (typeof setInterval !== 'undefined') {
        setInterval(refresh, 2000);
    }
})();
