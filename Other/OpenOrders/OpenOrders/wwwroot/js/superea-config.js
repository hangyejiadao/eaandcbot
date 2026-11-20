(() => {
    'use strict';

    const TIMEFRAMES = [
        [0, 'PERIOD_CURRENT'], [1, 'PERIOD_M1'], [2, 'PERIOD_M2'], [3, 'PERIOD_M3'], [4, 'PERIOD_M4'],
        [5, 'PERIOD_M5'], [6, 'PERIOD_M6'], [10, 'PERIOD_M10'], [12, 'PERIOD_M12'], [15, 'PERIOD_M15'],
        [20, 'PERIOD_M20'], [30, 'PERIOD_M30'], [16385, 'PERIOD_H1'], [16386, 'PERIOD_H2'],
        [16387, 'PERIOD_H3'], [16388, 'PERIOD_H4'], [16390, 'PERIOD_H6'], [16392, 'PERIOD_H8'],
        [16396, 'PERIOD_H12'], [16408, 'PERIOD_D1'], [32769, 'PERIOD_W1'], [49153, 'PERIOD_MN1']
    ];
    const APPLIED_PRICES = [
        [1, 'PRICE_CLOSE'], [2, 'PRICE_OPEN'], [3, 'PRICE_HIGH'], [4, 'PRICE_LOW'],
        [5, 'PRICE_MEDIAN'], [6, 'PRICE_TYPICAL'], [7, 'PRICE_WEIGHTED']
    ];
    const MA_METHODS = [
        [0, 'MODE_SMA'], [1, 'MODE_EMA'], [2, 'MODE_SMMA'], [3, 'MODE_LWMA']
    ];

    const app = document.getElementById('supereaApp');
    const errorBox = document.getElementById('seError');
    const noticeBox = document.getElementById('seNotice');
    const loadStatus = document.getElementById('seLoadStatus');
    const actionStatus = document.getElementById('seActionStatus');
    const pushResult = document.getElementById('sePushResult');
    const strategyList = document.getElementById('seStrategyList');
    const dialogElement = document.getElementById('seStrategyDialog');

    let currentSymbol = 'XAUUSD';
    let config = null;
    let editingIndex = -1;

    function newId() {
        return Date.now() * 1024 + Math.floor(Math.random() * 1024);
    }

    function newPositionSet() {
        return { IsFixedPosition: false, IsPercentage: true, FixedPositionValue: 0, PercentageValue: 10 };
    }

    function newAddAgainst() {
        return { AddPositionInterval: 600, MaxAddPositionCount: 1, StartPoint: 800, IsActive: false };
    }

    function newRsiBreak() {
        return { Period: 14, Time: 16385, Applied_Price: 1, IsActive: false, BreakBuyValue: 0, BreakSellValue: 0 };
    }

    function newMaArrange() {
        return { IsActive: false, ShortMaPeriod: 0, MiddleMaPeriod: 0, LongMaPeriod: 0, MaShift: 0, Time: 0, MaMethod: 0, AppliedPrice: 1 };
    }

    function newMaCross() {
        return { IsActive: false, ShortMaPeriod: 0, LongMaPeriod: 0, MaShift: 0, Time: 0, MaMethod: 0, AppliedPrice: 1 };
    }

    function newMacd() {
        return { Fast_EMA_PERIOD: 12, SLOW_EMA_PERIOD: 26, MACD_SMA: 9, Applied_Price: 1, Time: 16385, IsActive: false };
    }

    function newLine() {
        return {
            UpBreakBuy: null, DownBreakSell: null, UpVirtualBreakSell: null, DownVirtualBreakBuy: null,
            UpRealBeakTrendLineBuy: null, DownRealBreakTrendLineSell: null,
            UpVirtualBreakTrendLineSell: null, DownVirtualBreakTrendLineBuy: null
        };
    }

    function newStrategy() {
        return {
            IsActive: true, CloseReverseOrder: true, OrderType: 1, Id: newId(), StrategyName: '',
            PositionSet: newPositionSet(), IsCloseBuy: true, IsCloseSell: true,
            PositionAgainstTrend: newAddAgainst(),
            RsiBreakEntity: [newRsiBreak(), newRsiBreak()],
            MaArrangeEntity: [newMaArrange(), newMaArrange()],
            MaCrossEntity: [newMaCross(), newMaCross()],
            MacdCrossEntities: [newMacd(), newMacd()],
            MacdZeroEntities: [newMacd(), newMacd()],
            TradeFrequency: 0, CreateTime: new Date().toISOString(), CreateTimeDes: '',
            LineEntity: newLine()
        };
    }

    function fillMissing(target, factory) {
        const base = factory();
        const result = target && typeof target === 'object' ? target : {};
        for (const key of Object.keys(base)) {
            if (result[key] === undefined) {
                result[key] = base[key];
            }
        }
        return result;
    }

    function normalizeStrategy(strategy) {
        const result = fillMissing(strategy, newStrategy);
        result.PositionSet = fillMissing(result.PositionSet, newPositionSet);
        result.PositionAgainstTrend = fillMissing(result.PositionAgainstTrend, newAddAgainst);
        result.LineEntity = fillMissing(result.LineEntity, newLine);
        if (!Array.isArray(result.RsiBreakEntity) || result.RsiBreakEntity.length === 0) {
            result.RsiBreakEntity = [newRsiBreak(), newRsiBreak()];
        }
        result.RsiBreakEntity = result.RsiBreakEntity.map(item => fillMissing(item, newRsiBreak));
        result.MaArrangeEntity = (Array.isArray(result.MaArrangeEntity) ? result.MaArrangeEntity : []).map(item => fillMissing(item, newMaArrange));
        result.MaCrossEntity = (Array.isArray(result.MaCrossEntity) ? result.MaCrossEntity : []).map(item => fillMissing(item, newMaCross));
        result.MacdZeroEntities = (Array.isArray(result.MacdZeroEntities) ? result.MacdZeroEntities : []).map(item => fillMissing(item, newMacd));
        result.MacdCrossEntities = (Array.isArray(result.MacdCrossEntities) ? result.MacdCrossEntities : []).map(item => fillMissing(item, newMacd));
        return result;
    }

    function normalizeSummary(summary) {
        const result = summary && typeof summary === 'object' ? summary : {};
        if (!Array.isArray(result.Strategies)) {
            result.Strategies = [];
        }
        result.Strategies = result.Strategies.map(normalizeStrategy);
        result.PositionSet = fillMissing(result.PositionSet, newPositionSet);
        result.AddPositionAgainstTrend = fillMissing(result.AddPositionAgainstTrend, newAddAgainst);
        if (result.StopLossPoint === undefined) {
            result.StopLossPoint = 800;
        }
        if (result.ProfitPoint === undefined) {
            result.ProfitPoint = 1500;
        }
        return result;
    }

    function escapeHtml(text) {
        return String(text ?? '')
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    function showError(message) {
        errorBox.textContent = message;
        errorBox.classList.remove('d-none');
        noticeBox.classList.add('d-none');
    }

    function showNotice(message) {
        noticeBox.textContent = message;
        noticeBox.classList.remove('d-none');
        errorBox.classList.add('d-none');
    }

    function clearAlerts() {
        errorBox.classList.add('d-none');
        noticeBox.classList.add('d-none');
    }

    async function callHandler(handler, body, query) {
        const token = app.querySelector('input[name="__RequestVerificationToken"]').value;
        const url = '/SuperEaConfig?handler=' + handler + (query || '');
        const options = body === undefined
            ? { method: 'GET', headers: { RequestVerificationToken: token } }
            : { method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: token }, body: JSON.stringify(body) };
        const response = await fetch(url, options);
        const text = await response.text();
        let data = null;
        try {
            data = JSON.parse(text);
        } catch {
            data = null;
        }
        if (!response.ok) {
            throw new Error((data && data.message) || text || ('请求失败，状态码 ' + response.status));
        }
        return data;
    }

    function intValue(id, fallback) {
        const element = document.getElementById(id);
        const value = parseInt(element.value, 10);
        return Number.isNaN(value) ? (fallback ?? 0) : value;
    }

    function floatValue(id, fallback) {
        const element = document.getElementById(id);
        const value = parseFloat(element.value);
        return Number.isNaN(value) ? (fallback ?? 0) : value;
    }

    function setInt(id, value) {
        document.getElementById(id).value = value ?? 0;
    }

    function setChecked(id, value) {
        document.getElementById(id).checked = !!value;
    }

    function radioMode(name) {
        const checked = document.querySelector('input[name="' + name + '"]:checked');
        return checked ? checked.value : 'percentage';
    }

    function setRadioMode(name, isFixed) {
        const value = isFixed ? 'fixed' : 'percentage';
        const element = document.querySelector('input[name="' + name + '"][value="' + value + '"]');
        if (element) {
            element.checked = true;
        }
    }

    function renderGlobals() {
        setInt('gStopLoss', config.StopLossPoint);
        setInt('gProfit', config.ProfitPoint);
        setRadioMode('gPosMode', config.PositionSet.IsFixedPosition);
        setInt('gPercentageValue', config.PositionSet.PercentageValue);
        document.getElementById('gFixedValue').value = config.PositionSet.FixedPositionValue ?? 0;
        setChecked('gAddActive', config.AddPositionAgainstTrend.IsActive);
        setInt('gAddInterval', config.AddPositionAgainstTrend.AddPositionInterval);
        setInt('gAddMaxCount', config.AddPositionAgainstTrend.MaxAddPositionCount);
        setInt('gAddStartPoint', config.AddPositionAgainstTrend.StartPoint);
    }

    function collectGlobals() {
        config.StopLossPoint = intValue('gStopLoss', 800);
        config.ProfitPoint = intValue('gProfit', 1500);
        config.PositionSet.IsFixedPosition = radioMode('gPosMode') === 'fixed';
        config.PositionSet.IsPercentage = !config.PositionSet.IsFixedPosition;
        config.PositionSet.PercentageValue = intValue('gPercentageValue', 10);
        config.PositionSet.FixedPositionValue = floatValue('gFixedValue', 0);
        config.AddPositionAgainstTrend.IsActive = document.getElementById('gAddActive').checked;
        config.AddPositionAgainstTrend.AddPositionInterval = intValue('gAddInterval', 600);
        config.AddPositionAgainstTrend.MaxAddPositionCount = intValue('gAddMaxCount', 1);
        config.AddPositionAgainstTrend.StartPoint = intValue('gAddStartPoint', 800);
    }

    function activeConditionCount(strategy) {
        let count = 0;
        const groups = [strategy.RsiBreakEntity, strategy.MaArrangeEntity, strategy.MaCrossEntity, strategy.MacdZeroEntities, strategy.MacdCrossEntities];
        for (const group of groups) {
            for (const item of group) {
                if (item.IsActive) {
                    count++;
                }
            }
        }
        return count;
    }

    function renderStrategyList() {
        if (!config || config.Strategies.length === 0) {
            strategyList.innerHTML = '<div class="list-group-item text-muted">暂无策略，点「新增策略」添加。</div>';
            return;
        }
        strategyList.innerHTML = config.Strategies.map((strategy, index) => {
            const name = strategy.StrategyName ? escapeHtml(strategy.StrategyName) : '（未命名）';
            const direction = strategy.OrderType === 2 ? '做空' : '做多';
            const state = strategy.IsActive ? '<span class="badge bg-success">启用</span>' : '<span class="badge bg-secondary">停用</span>';
            const created = strategy.CreateTimeDes || String(strategy.CreateTime || '').replace('T', ' ').slice(0, 19);
            const conditions = activeConditionCount(strategy);
            return '<div class="list-group-item d-flex flex-wrap justify-content-between align-items-center gap-2">'
                + '<div><span class="fw-semibold">' + name + '</span> ' + state
                + ' <span class="badge bg-info text-dark">' + direction + '</span>'
                + '<div class="text-muted small">编号 ' + strategy.Id + ' · 创建 ' + escapeHtml(created) + ' · 已启用条件 ' + conditions + ' 条</div></div>'
                + '<div class="btn-group">'
                + '<button class="btn btn-sm btn-outline-primary" type="button" data-edit="' + index + '">编辑</button>'
                + '<button class="btn btn-sm btn-outline-danger" type="button" data-del="' + index + '">删除</button>'
                + '</div></div>';
        }).join('');
    }

    function selectHtml(cssClass, options, value) {
        return '<select class="form-select form-select-sm ' + cssClass + '">'
            + options.map(option => '<option value="' + option[0] + '"' + (String(option[0]) === String(value) ? ' selected' : '') + '>' + option[1] + '</option>').join('')
            + '</select>';
    }

    function numHtml(cssClass, value) {
        return '<input type="number" step="1" class="form-control form-control-sm ' + cssClass + '" value="' + (value ?? 0) + '" />';
    }

    function fieldHtml(label, controlHtml) {
        return '<div class="col-md-2"><label class="form-label small mb-1">' + label + '</label>' + controlHtml + '</div>';
    }

    function activeHtml(item) {
        return '<div class="col-md-2"><label class="form-label small mb-1 d-block">启用</label><input type="checkbox" class="f-active"' + (item.IsActive ? ' checked' : '') + ' /></div>';
    }

    function removeButtonHtml() {
        return '<div class="col-md-2 d-flex align-items-end"><button class="btn btn-sm btn-outline-danger f-remove" type="button">删除本条</button></div>';
    }

    function rsiBlockHtml(item, index) {
        return '<div class="border rounded p-2 mb-2 cond-block" data-kind="rsi"><div class="row g-2">'
            + '<div class="col-md-2"><span class="fw-semibold small">RSI 突破 ' + (index + 1) + '</span><label class="d-block small"><input type="checkbox" class="f-active"' + (item.IsActive ? ' checked' : '') + ' /> 启用</label></div>'
            + fieldHtml('周期', numHtml('f-period', item.Period))
            + fieldHtml('时间周期', selectHtml('f-time', TIMEFRAMES, item.Time))
            + fieldHtml('应用价格', selectHtml('f-applied', APPLIED_PRICES, item.Applied_Price))
            + fieldHtml('突破买入值', numHtml('f-buy', item.BreakBuyValue))
            + fieldHtml('突破卖出值', numHtml('f-sell', item.BreakSellValue))
            + '</div></div>';
    }

    function maArrangeBlockHtml(item) {
        return '<div class="border rounded p-2 mb-2 cond-block" data-kind="maArrange"><div class="row g-2">'
            + activeHtml(item)
            + fieldHtml('短周期', numHtml('f-short', item.ShortMaPeriod))
            + fieldHtml('中周期', numHtml('f-middle', item.MiddleMaPeriod))
            + fieldHtml('长周期', numHtml('f-long', item.LongMaPeriod))
            + fieldHtml('平移', numHtml('f-shift', item.MaShift))
            + fieldHtml('时间周期', selectHtml('f-time', TIMEFRAMES, item.Time))
            + fieldHtml('平滑方法', selectHtml('f-method', MA_METHODS, item.MaMethod))
            + fieldHtml('应用价格', selectHtml('f-applied', APPLIED_PRICES, item.AppliedPrice))
            + removeButtonHtml()
            + '</div></div>';
    }

    function maCrossBlockHtml(item) {
        return '<div class="border rounded p-2 mb-2 cond-block" data-kind="maCross"><div class="row g-2">'
            + activeHtml(item)
            + fieldHtml('短周期', numHtml('f-short', item.ShortMaPeriod))
            + fieldHtml('长周期', numHtml('f-long', item.LongMaPeriod))
            + fieldHtml('平移', numHtml('f-shift', item.MaShift))
            + fieldHtml('时间周期', selectHtml('f-time', TIMEFRAMES, item.Time))
            + fieldHtml('平滑方法', selectHtml('f-method', MA_METHODS, item.MaMethod))
            + fieldHtml('应用价格', selectHtml('f-applied', APPLIED_PRICES, item.AppliedPrice))
            + removeButtonHtml()
            + '</div></div>';
    }

    function macdBlockHtml(item, kind) {
        return '<div class="border rounded p-2 mb-2 cond-block" data-kind="' + kind + '"><div class="row g-2">'
            + activeHtml(item)
            + fieldHtml('快线周期', numHtml('f-fast', item.Fast_EMA_PERIOD))
            + fieldHtml('慢线周期', numHtml('f-slow', item.SLOW_EMA_PERIOD))
            + fieldHtml('信号周期', numHtml('f-sma', item.MACD_SMA))
            + fieldHtml('应用价格', selectHtml('f-applied', APPLIED_PRICES, item.Applied_Price))
            + fieldHtml('时间周期', selectHtml('f-time', TIMEFRAMES, item.Time))
            + removeButtonHtml()
            + '</div></div>';
    }

    function renderBlocks(containerId, items, builder) {
        const container = document.getElementById(containerId);
        container.innerHTML = items.map(builder).join('');
    }

    function blockInt(block, cssClass) {
        const element = block.querySelector('.' + cssClass);
        const value = parseInt(element.value, 10);
        return Number.isNaN(value) ? 0 : value;
    }

    function collectBlock(block) {
        const kind = block.dataset.kind;
        const active = block.querySelector('.f-active').checked;
        if (kind === 'rsi') {
            return {
                Period: blockInt(block, 'f-period'), Time: blockInt(block, 'f-time'), Applied_Price: blockInt(block, 'f-applied'),
                IsActive: active, BreakBuyValue: blockInt(block, 'f-buy'), BreakSellValue: blockInt(block, 'f-sell')
            };
        }
        if (kind === 'maArrange') {
            return {
                IsActive: active, ShortMaPeriod: blockInt(block, 'f-short'), MiddleMaPeriod: blockInt(block, 'f-middle'),
                LongMaPeriod: blockInt(block, 'f-long'), MaShift: blockInt(block, 'f-shift'), Time: blockInt(block, 'f-time'),
                MaMethod: blockInt(block, 'f-method'), AppliedPrice: blockInt(block, 'f-applied')
            };
        }
        if (kind === 'maCross') {
            return {
                IsActive: active, ShortMaPeriod: blockInt(block, 'f-short'), LongMaPeriod: blockInt(block, 'f-long'),
                MaShift: blockInt(block, 'f-shift'), Time: blockInt(block, 'f-time'),
                MaMethod: blockInt(block, 'f-method'), AppliedPrice: blockInt(block, 'f-applied')
            };
        }
        return {
            Fast_EMA_PERIOD: blockInt(block, 'f-fast'), SLOW_EMA_PERIOD: blockInt(block, 'f-slow'), MACD_SMA: blockInt(block, 'f-sma'),
            Applied_Price: blockInt(block, 'f-applied'), Time: blockInt(block, 'f-time'), IsActive: active
        };
    }

    function collectBlocks(containerId) {
        return Array.from(document.querySelectorAll('#' + containerId + ' .cond-block')).map(collectBlock);
    }

    const LINE_FIELDS = [
        ['lineUpBreakBuy', 'UpBreakBuy'], ['lineDownBreakSell', 'DownBreakSell'],
        ['lineUpVirtualBreakSell', 'UpVirtualBreakSell'], ['lineDownVirtualBreakBuy', 'DownVirtualBreakBuy'],
        ['lineUpRealBeakTrendLineBuy', 'UpRealBeakTrendLineBuy'], ['lineDownRealBreakTrendLineSell', 'DownRealBreakTrendLineSell'],
        ['lineUpVirtualBreakTrendLineSell', 'UpVirtualBreakTrendLineSell'], ['lineDownVirtualBreakTrendLineBuy', 'DownVirtualBreakTrendLineBuy']
    ];

    function openStrategyDialog(index) {
        editingIndex = index;
        const strategy = index >= 0 ? config.Strategies[index] : newStrategy();
        document.getElementById('seStrategyDialogTitle').textContent = index >= 0 ? '编辑策略' : '新增策略';
        document.getElementById('sName').value = strategy.StrategyName || '';
        document.getElementById('sIdText').textContent = strategy.Id;
        setChecked('sIsActive', strategy.IsActive);
        setChecked('sCloseReverse', strategy.CloseReverseOrder);
        setChecked('sIsCloseBuy', strategy.IsCloseBuy);
        setChecked('sIsCloseSell', strategy.IsCloseSell);
        document.getElementById('sOrderType').value = String(strategy.OrderType);
        document.getElementById('sTradeFrequency').value = String(strategy.TradeFrequency);
        setRadioMode('sPosMode', strategy.PositionSet.IsFixedPosition);
        setInt('sPercentageValue', strategy.PositionSet.PercentageValue);
        document.getElementById('sFixedValue').value = strategy.PositionSet.FixedPositionValue ?? 0;
        setChecked('sAddActive', strategy.PositionAgainstTrend.IsActive);
        setInt('sAddInterval', strategy.PositionAgainstTrend.AddPositionInterval);
        setInt('sAddMaxCount', strategy.PositionAgainstTrend.MaxAddPositionCount);
        setInt('sAddStartPoint', strategy.PositionAgainstTrend.StartPoint);
        renderBlocks('sRsiList', strategy.RsiBreakEntity, rsiBlockHtml);
        renderBlocks('sMaArrangeList', strategy.MaArrangeEntity, item => maArrangeBlockHtml(item));
        renderBlocks('sMaCrossList', strategy.MaCrossEntity, item => maCrossBlockHtml(item));
        renderBlocks('sMacdZeroList', strategy.MacdZeroEntities, item => macdBlockHtml(item, 'macdZero'));
        renderBlocks('sMacdCrossList', strategy.MacdCrossEntities, item => macdBlockHtml(item, 'macdCross'));
        for (const [elementId, key] of LINE_FIELDS) {
            document.getElementById(elementId).value = strategy.LineEntity[key] || '';
        }
        updateLineCaptureVisibility();
        document.getElementById('sDelete').style.display = index >= 0 ? '' : 'none';
        document.getElementById('sStatus').textContent = '';
        bootstrap.Modal.getOrCreateInstance(dialogElement).show();
    }

    function collectStrategyFromDialog() {
        const base = editingIndex >= 0 ? config.Strategies[editingIndex] : newStrategy();
        const strategy = normalizeStrategy(JSON.parse(JSON.stringify(base)));
        strategy.StrategyName = document.getElementById('sName').value;
        strategy.IsActive = document.getElementById('sIsActive').checked;
        strategy.CloseReverseOrder = document.getElementById('sCloseReverse').checked;
        strategy.IsCloseBuy = document.getElementById('sIsCloseBuy').checked;
        strategy.IsCloseSell = document.getElementById('sIsCloseSell').checked;
        strategy.OrderType = parseInt(document.getElementById('sOrderType').value, 10);
        strategy.TradeFrequency = parseInt(document.getElementById('sTradeFrequency').value, 10);
        strategy.PositionSet.IsFixedPosition = radioMode('sPosMode') === 'fixed';
        strategy.PositionSet.IsPercentage = !strategy.PositionSet.IsFixedPosition;
        strategy.PositionSet.PercentageValue = intValue('sPercentageValue', 10);
        strategy.PositionSet.FixedPositionValue = floatValue('sFixedValue', 0);
        strategy.PositionAgainstTrend.IsActive = document.getElementById('sAddActive').checked;
        strategy.PositionAgainstTrend.AddPositionInterval = intValue('sAddInterval', 600);
        strategy.PositionAgainstTrend.MaxAddPositionCount = intValue('sAddMaxCount', 1);
        strategy.PositionAgainstTrend.StartPoint = intValue('sAddStartPoint', 800);
        strategy.RsiBreakEntity = collectBlocks('sRsiList');
        strategy.MaArrangeEntity = collectBlocks('sMaArrangeList');
        strategy.MaCrossEntity = collectBlocks('sMaCrossList');
        strategy.MacdZeroEntities = collectBlocks('sMacdZeroList');
        strategy.MacdCrossEntities = collectBlocks('sMacdCrossList');
        for (const [elementId, key] of LINE_FIELDS) {
            const value = document.getElementById(elementId).value.trim();
            strategy.LineEntity[key] = value === '' ? null : value;
        }
        return strategy;
    }

    function updateExportLink() {
        const link = document.getElementById('seExport');
        link.href = '/api/superea-config/export?symbol=' + encodeURIComponent(currentSymbol);
    }

    async function loadConfig() {
        const symbolInput = document.getElementById('seSymbol').value.trim();
        if (!symbolInput) {
            showError('请先填写交易品种。');
            return;
        }
        currentSymbol = symbolInput;
        loadStatus.textContent = '正在加载…';
        try {
            const data = await callHandler('State', undefined, '&symbol=' + encodeURIComponent(currentSymbol));
            config = normalizeSummary(data);
            renderGlobals();
            renderStrategyList();
            updateExportLink();
            loadStatus.textContent = '已加载 ' + currentSymbol + ' 的配置（未保存过的品种显示默认配置）。';
            clearAlerts();
        } catch (exception) {
            loadStatus.textContent = '';
            showError(exception.message);
        }
    }

    async function saveConfig() {
        if (!config) {
            throw new Error('请先加载配置。');
        }
        collectGlobals();
        if (config.PositionSet.IsPercentage && config.PositionSet.PercentageValue > 10) {
            throw new Error('百分比仓位不能大于 10。');
        }
        if (config.StopLossPoint < 0) {
            throw new Error('止损点数不能小于 0。');
        }
        const data = await callHandler('Save', { symbol: currentSymbol, config: config });
        return data;
    }

    document.getElementById('seLoad').addEventListener('click', loadConfig);
    document.getElementById('seSymbol').addEventListener('change', updateExportLink);

    document.getElementById('seAddStrategy').addEventListener('click', () => {
        if (!config) {
            showError('请先加载配置。');
            return;
        }
        openStrategyDialog(-1);
    });

    strategyList.addEventListener('click', event => {
        const editButton = event.target.closest('[data-edit]');
        const deleteButton = event.target.closest('[data-del]');
        if (editButton) {
            openStrategyDialog(parseInt(editButton.dataset.edit, 10));
        }
        if (deleteButton) {
            const index = parseInt(deleteButton.dataset.del, 10);
            const name = config.Strategies[index].StrategyName || '（未命名）';
            if (window.confirm('确定删除策略「' + name + '」？')) {
                config.Strategies.splice(index, 1);
                renderStrategyList();
            }
        }
    });

    dialogElement.addEventListener('click', event => {
        const removeButton = event.target.closest('.f-remove');
        if (removeButton) {
            removeButton.closest('.cond-block').remove();
        }
    });

    document.getElementById('sAddMaArrange').addEventListener('click', () => {
        document.getElementById('sMaArrangeList').insertAdjacentHTML('beforeend', maArrangeBlockHtml(newMaArrange()));
    });
    document.getElementById('sAddMaCross').addEventListener('click', () => {
        document.getElementById('sMaCrossList').insertAdjacentHTML('beforeend', maCrossBlockHtml(newMaCross()));
    });
    document.getElementById('sAddMacdZero').addEventListener('click', () => {
        document.getElementById('sMacdZeroList').insertAdjacentHTML('beforeend', macdBlockHtml(newMacd(), 'macdZero'));
    });
    document.getElementById('sAddMacdCross').addEventListener('click', () => {
        document.getElementById('sMacdCrossList').insertAdjacentHTML('beforeend', macdBlockHtml(newMacd(), 'macdCross'));
    });

    document.getElementById('seStrategyForm').addEventListener('submit', event => {
        event.preventDefault();
        const strategy = collectStrategyFromDialog();
        const validationError = validateStrategy(strategy);
        if (validationError) {
            document.getElementById('sStatus').textContent = validationError;
            return;
        }
        if (editingIndex >= 0) {
            config.Strategies[editingIndex] = strategy;
        } else {
            config.Strategies.push(strategy);
        }
        bootstrap.Modal.getOrCreateInstance(dialogElement).hide();
        renderStrategyList();
        showNotice('策略已更新到列表，记得点「保存配置」写入数据库。');
    });

    document.getElementById('sDelete').addEventListener('click', () => {
        if (editingIndex < 0) {
            return;
        }
        if (window.confirm('确定删除当前策略？')) {
            config.Strategies.splice(editingIndex, 1);
            bootstrap.Modal.getOrCreateInstance(dialogElement).hide();
            renderStrategyList();
        }
    });

    document.getElementById('seSave').addEventListener('click', async () => {
        actionStatus.textContent = '正在保存…';
        try {
            const data = await saveConfig();
            actionStatus.textContent = '';
            showNotice(data.message || '配置已保存。');
        } catch (exception) {
            actionStatus.textContent = '';
            showError(exception.message);
        }
    });

    document.getElementById('sePush').addEventListener('click', async () => {
        actionStatus.textContent = '正在保存并发送到 EA…';
        pushResult.classList.add('d-none');
        try {
            await saveConfig();
            const data = await callHandler('Push', { symbol: currentSymbol });
            actionStatus.textContent = '';
            pushResult.classList.remove('d-none', 'alert-success', 'alert-warning', 'alert-secondary');
            pushResult.classList.add(data.success ? 'alert-success' : 'alert-warning');
            pushResult.textContent = data.message + (data.eaResponse ? ' EA 应答：' + data.eaResponse : '');
            if (data.success) {
                showNotice(data.message);
            } else {
                showError(data.message);
            }
        } catch (exception) {
            actionStatus.textContent = '';
            showError(exception.message);
        }
    });

    function validateStrategy(strategy) {
        if (strategy.PositionSet.IsPercentage && strategy.PositionSet.PercentageValue > 10) {
            return '百分比仓位不能大于 10。';
        }
        for (const item of strategy.MaArrangeEntity) {
            if (item.IsActive && (item.ShortMaPeriod >= item.MiddleMaPeriod || item.LongMaPeriod <= item.MiddleMaPeriod)) {
                return '均线排列：短周期必须小于中周期，长周期必须大于中周期。';
            }
        }
        for (const item of strategy.MaCrossEntity) {
            if (item.IsActive && item.ShortMaPeriod > item.LongMaPeriod) {
                return '均线交叉：短周期必须小于长周期。';
            }
        }
        return '';
    }

    function updateLineCaptureVisibility() {
        const isBuy = document.getElementById('sOrderType').value !== '2';
        document.querySelectorAll('.line-capture').forEach(button => {
            button.style.display = (button.dataset.side === 'buy') === isBuy ? '' : 'none';
        });
    }

    document.getElementById('sOrderType').addEventListener('change', updateLineCaptureVisibility);

    dialogElement.addEventListener('click', async event => {
        const button = event.target.closest('.line-capture');
        if (!button) {
            return;
        }
        const strategyId = parseInt(document.getElementById('sIdText').textContent, 10);
        const status = document.getElementById('sStatus');
        status.textContent = '正在向 EA 获取画线…';
        try {
            const data = await callHandler('Line', { line: button.dataset.line, strategyId: strategyId });
            if (data.success && data.eaResponse) {
                document.getElementById(button.dataset.target).value = data.eaResponse.trim();
                status.textContent = '已从 EA 获取画线值，记得保存策略并保存配置。';
            } else {
                status.textContent = data.message || '获取失败。';
            }
        } catch (exception) {
            status.textContent = exception.message;
        }
    });

    document.getElementById('seImport').addEventListener('click', () => {
        document.getElementById('seImportFile').click();
    });

    document.getElementById('seImportFile').addEventListener('change', async event => {
        const file = event.target.files[0];
        event.target.value = '';
        if (!file) {
            return;
        }
        try {
            const text = await file.text();
            config = normalizeSummary(JSON.parse(text));
            renderGlobals();
            renderStrategyList();
            showNotice('已导入 ' + file.name + '，请核对后点「保存配置」写入数据库。');
        } catch (exception) {
            showError('导入失败：文件不是合法的 SuperEa 配置 JSON。');
        }
    });

    function showCommandResult(box, data) {
        box.classList.remove('d-none', 'alert-success', 'alert-warning', 'alert-secondary');
        box.classList.add(data.success ? 'alert-success' : 'alert-warning');
        box.textContent = data.message + (data.eaResponse ? ' EA 应答：' + data.eaResponse : '');
    }

    async function sendCommand(command, argument, statusElement, resultBox) {
        statusElement.textContent = '正在发送到 EA…';
        try {
            const data = await callHandler('Command', { command: command, argument: argument ?? null });
            statusElement.textContent = '';
            showCommandResult(resultBox, data);
            return data;
        } catch (exception) {
            statusElement.textContent = '';
            showError(exception.message);
            return null;
        }
    }

    const manualStatus = document.getElementById('mStatus');
    const manualResult = document.getElementById('mResult');

    document.getElementById('gSetAllTp').addEventListener('click', async () => {
        const value = document.getElementById('gAllTp').value.trim();
        if (!value) {
            showError('请先填写统一止盈值。');
            return;
        }
        const status = document.getElementById('gAllTpStatus');
        const data = await sendCommand('setAllTp', value, status, pushResult);
        if (data) {
            status.textContent = data.success ? '统一止盈已发送。' : '';
        }
    });

    document.getElementById('bSymbol').value = document.getElementById('seSymbol').value;

    document.getElementById('bApply').addEventListener('click', async () => {
        const symbol = document.getElementById('bSymbol').value.trim();
        const direction = document.getElementById('bDirection').value;
        const tpText = document.getElementById('bTakeProfit').value.trim();
        const slText = document.getElementById('bStopLoss').value.trim();
        if (!symbol) {
            showError('请先填写品种。');
            return;
        }
        if (!tpText && !slText) {
            showError('止盈价与止损价至少填写一个。');
            return;
        }
        const dirText = direction === 'buy' ? '多单' : '空单';
        const parts = [];
        if (tpText) {
            parts.push('止盈 ' + tpText);
        }
        if (slText) {
            parts.push('止损 ' + slText);
        }
        if (!window.confirm('确定要把 ' + symbol + ' 全部' + dirText + '的' + parts.join('、') + '统一设置？')) {
            return;
        }
        const status = document.getElementById('bStatus');
        const box = document.getElementById('bResult');
        status.textContent = '正在发送到 EA…';
        try {
            const data = await callHandler('BatchTpSl', {
                symbol: symbol,
                direction: direction,
                stopLossPrice: slText ? Number(slText) : null,
                takeProfitPrice: tpText ? Number(tpText) : null
            });
            status.textContent = '';
            showCommandResult(box, data);
        } catch (exception) {
            status.textContent = '';
            showError(exception.message);
        }
    });

    document.getElementById('mCloseBuy').addEventListener('click', () => {
        if (window.confirm('确定要平全部多单？')) {
            sendCommand('closeAllBuy', null, manualStatus, manualResult);
        }
    });
    document.getElementById('mCloseSell').addEventListener('click', () => {
        if (window.confirm('确定要平全部空单？')) {
            sendCommand('closeAllSell', null, manualStatus, manualResult);
        }
    });
    document.getElementById('mCloseAll').addEventListener('click', () => {
        if (window.confirm('确定要平全部订单？')) {
            sendCommand('closeAll', null, manualStatus, manualResult);
        }
    });
    document.getElementById('mGuaBuy').addEventListener('click', () => {
        const price = document.getElementById('mGuaPrice').value.trim();
        if (!price) {
            showError('请先填写挂单起始价。');
            return;
        }
        sendCommand('guaBuy', price, manualStatus, manualResult);
    });
    document.getElementById('mGuaSell').addEventListener('click', () => {
        const price = document.getElementById('mGuaPrice').value.trim();
        if (!price) {
            showError('请先填写挂单起始价。');
            return;
        }
        sendCommand('guaSell', price, manualStatus, manualResult);
    });

    let calmTimer = null;
    let pendingDirection = null;

    function openCalm(direction) {
        pendingDirection = direction;
        const okButton = document.getElementById('mCalmOk');
        let remaining = 30;
        okButton.disabled = true;
        okButton.textContent = '确定（' + remaining + ' 秒）';
        bootstrap.Modal.getOrCreateInstance(document.getElementById('seCalmModal')).show();
        window.clearInterval(calmTimer);
        calmTimer = window.setInterval(() => {
            remaining--;
            if (remaining <= 0) {
                window.clearInterval(calmTimer);
                okButton.disabled = false;
                okButton.textContent = '确定';
            } else {
                okButton.textContent = '确定（' + remaining + ' 秒）';
            }
        }, 1000);
    }

    document.getElementById('seCalmModal').addEventListener('hidden.bs.modal', () => {
        window.clearInterval(calmTimer);
    });

    document.getElementById('mCalmOk').addEventListener('click', () => {
        bootstrap.Modal.getOrCreateInstance(document.getElementById('seCalmModal')).hide();
        if (pendingDirection) {
            submitManualOrder(pendingDirection);
        }
    });

    async function submitManualOrder(direction) {
        manualStatus.textContent = '正在发送到 EA…';
        const form = new FormData();
        form.append('direction', direction);
        form.append('analysis', document.getElementById('mAnalysis').value);
        form.append('riskText', document.getElementById('mRisk').value);
        form.append('backtest', document.getElementById('mBacktest').checked ? 'true' : 'false');
        const fileInput = document.getElementById('mFile');
        if (fileInput.files.length > 0) {
            form.append('file', fileInput.files[0]);
        }
        try {
            const token = app.querySelector('input[name="__RequestVerificationToken"]').value;
            const response = await fetch('/SuperEaConfig?handler=ManualOrder', {
                method: 'POST',
                headers: { RequestVerificationToken: token },
                body: form
            });
            const text = await response.text();
            let data = null;
            try {
                data = JSON.parse(text);
            } catch {
                data = null;
            }
            manualStatus.textContent = '';
            if (!data) {
                showError('手动开单请求失败，状态码 ' + response.status);
                return;
            }
            showCommandResult(manualResult, data);
            if (data.success) {
                document.getElementById('mAnalysis').value = '';
                document.getElementById('mRisk').value = '';
                fileInput.value = '';
            }
        } catch (exception) {
            manualStatus.textContent = '';
            showError(exception.message);
        }
    }

    function onManualDirection(direction) {
        if (document.getElementById('mBacktest').checked) {
            submitManualOrder(direction);
            return;
        }
        if (!document.getElementById('mAnalysis').value.trim()) {
            showError('行情分析不能为空');
            return;
        }
        if (!document.getElementById('mRisk').value.trim()) {
            showError('盈亏比分析不能为空');
            return;
        }
        if (document.getElementById('mFile').files.length === 0) {
            showError('请先上传分析文档');
            return;
        }
        openCalm(direction);
    }

    document.getElementById('mBuy').addEventListener('click', () => onManualDirection('buy'));
    document.getElementById('mSell').addEventListener('click', () => onManualDirection('sell'));

    updateExportLink();
    loadConfig();
})();
