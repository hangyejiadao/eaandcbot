// 黄金因子看板：经页面 handler 取服务端算好的看板 JSON 并渲染；口径全部在服务端，本文件只负责展示。
(function () {
    'use strict';

    const params = new URLSearchParams(window.location.search);
    const symbol = (params.get('symbol') || 'XAUUSD').toUpperCase();
    let icChart = null;
    let icSeries = null;
    let equityChart = null;
    let equityStrategy = null;
    let equityBenchmark = null;

    const codeByName = {
        '美元指数': 'F1',
        '实际利率': 'F2',
        '通胀预期 BEI': 'F4',
        '地缘政治风险': 'F5',
        '黄金波动率 GVZ': 'F6',
        '实际利率-通胀利差': 'F10',
        '美元动量 20D': 'F11',
        '均线偏离 50D': 'F12',
        '金价动量 20/60D': 'F13',
        '波动率动量': 'F14'
    };

    function fmt(value, digits) {
        if (value === null || value === undefined || Number.isNaN(value)) {
            return '—';
        }
        return Number(value).toFixed(digits === undefined ? 2 : digits);
    }

    function fmtSigned(value, digits) {
        if (value === null || value === undefined || Number.isNaN(value)) {
            return '—';
        }
        const number = Number(value);
        return (number > 0 ? '+' : '') + number.toFixed(digits === undefined ? 2 : digits);
    }

    function showError(message) {
        const box = document.getElementById('gm-error');
        box.textContent = '黄金看板暂时不可用：' + message;
        box.classList.remove('d-none');
        document.getElementById('gm-loading').classList.add('d-none');
    }

    async function loadDashboard() {
        const loading = document.getElementById('gm-loading');
        const error = document.getElementById('gm-error');
        const content = document.getElementById('gm-content');
        loading.classList.remove('d-none');
        error.classList.add('d-none');
        const controller = new AbortController();
        const timer = window.setTimeout(() => controller.abort(), 120000);
        try {
            const url = window.location.pathname + '?handler=Dashboard&symbol=' + encodeURIComponent(symbol);
            const response = await fetch(url, { signal: controller.signal });
            if (response.status === 401) {
                window.location.href = '/Login';
                return;
            }
            const payload = await response.json().catch(() => null);
            if (!response.ok) {
                showError((payload && (payload.error || payload.detail || payload.title)) || ('读取失败（HTTP ' + response.status + '）'));
                return;
            }
            if (!payload || payload.error) {
                showError((payload && payload.error) || '服务端未返回数据。');
                return;
            }
            render(payload);
            loading.classList.add('d-none');
            content.classList.remove('d-none');
        } catch (exception) {
            showError(exception && exception.name === 'AbortError' ? '加载超时（120 秒），请稍后重试。' : '网络异常，请稍后重试。');
        } finally {
            window.clearTimeout(timer);
        }
    }

    function render(payload) {
        document.getElementById('gm-updated').textContent =
            '更新 ' + new Date(payload.generatedAt).toLocaleString('zh-CN', { hour12: false });
        document.getElementById('gm-symbol').textContent = payload.symbol + ' · 日线收盘';
        document.getElementById('gm-price').textContent = fmt(payload.price);
        const change = document.getElementById('gm-price-change');
        change.textContent = fmtSigned(payload.priceChangePercent) + '%';
        change.className = 'fw-semibold ' + (payload.priceChangePercent >= 0 ? 'text-success' : 'text-danger');
        document.getElementById('gm-regime-badge').textContent = '体制 · ' + payload.regime.currentRegime;
        document.getElementById('gm-factor-badge').textContent = '模型因子 ' + payload.activeFactorCount + ' 个';
        document.getElementById('gm-verdict').textContent = payload.regime.verdict;
        document.getElementById('gm-baseline').textContent = fmtSigned(payload.baseline) + '%';
        const prediction = document.getElementById('gm-prediction');
        prediction.textContent = fmtSigned(payload.prediction) + '%';
        prediction.className = 'fw-bold fs-4 ' + (payload.prediction >= 0 ? 'text-success' : 'text-danger');
        document.getElementById('gm-bullish').textContent = fmtSigned(payload.bullishTotal) + '%';
        document.getElementById('gm-bearish').textContent = fmtSigned(payload.bearishTotal) + '%';
        document.getElementById('gm-train-note').textContent =
            '训练样本 ' + payload.trainSamples + ' 天（岭回归，只用已实现未来收益的历史，当前预测严格样本外）。'
            + (payload.note ? ' ' + payload.note : '');
        renderFactors(payload.factors);
        renderWaterfall(payload.waterfall);
        renderIc(payload.ic);
        renderRegime(payload.regime);
        renderHeatmap(payload.heatmap);
        renderCorrelation(payload.correlation);
        renderBacktest(payload.backtest);
    }

    function renderFactors(factors) {
        const grid = document.getElementById('gm-factors');
        grid.innerHTML = '';
        factors.forEach(function (factor) {
            const card = document.createElement('div');
            card.className = 'gm-factor-card' + (factor.active ? '' : ' gm-factor-off');
            const zClass = factor.z === null ? '' : factor.z >= 0 ? 'text-success' : 'text-danger';
            const percentile = factor.percentile52W === null
                ? ''
                : '<div class="gm-pct"><div class="gm-pct-fill" style="width:' + Math.min(100, Math.max(0, factor.percentile52W)).toFixed(0) + '%"></div></div>'
                    + '<div class="text-muted small">52W 百分位 ' + fmt(factor.percentile52W, 0) + '%</div>';
            card.innerHTML =
                '<div class="d-flex justify-content-between small text-muted"><span>' + factor.code + '</span>'
                + '<span>IC ' + fmt(factor.ic, 3) + '</span></div>'
                + '<div class="fw-semibold">' + factor.name + '</div>'
                + '<div class="gm-factor-z ' + zClass + '">' + (factor.z === null ? '—' : fmtSigned(factor.z)) + '</div>'
                + '<div class="small">' + factor.rawText
                + (factor.changeText ? ' <span class="text-muted">(' + factor.changeText + ')</span>' : '') + '</div>'
                + percentile
                + '<div class="text-muted small mt-1">' + factor.note + '</div>';
            grid.appendChild(card);
        });
    }

    function renderWaterfall(items) {
        const box = document.getElementById('gm-waterfall');
        box.innerHTML = '';
        if (!items.length) {
            box.innerHTML = '<div class="text-muted">无可用因子。</div>';
            return;
        }
        const max = Math.max.apply(null, items.map(function (item) { return Math.abs(item.contribution); }).concat([0.01]));
        items.forEach(function (item) {
            const row = document.createElement('div');
            row.className = 'gm-wf-row';
            const width = Math.abs(item.contribution) / max * 50;
            const bar = item.contribution >= 0
                ? '<div class="gm-wf-bar pos" style="left:50%;width:' + width + '%"></div>'
                : '<div class="gm-wf-bar neg" style="right:50%;width:' + width + '%"></div>';
            row.innerHTML =
                '<div class="gm-wf-name">' + item.name + ' <span class="text-muted">Z ' + fmtSigned(item.z, 1) + '</span></div>'
                + '<div class="gm-wf-track">' + bar + '<div class="gm-wf-zero"></div></div>'
                + '<div class="gm-wf-value ' + (item.contribution >= 0 ? 'text-success' : 'text-danger') + '">'
                + fmtSigned(item.contribution) + '%</div>';
            box.appendChild(row);
        });
    }

    function makeChart(containerId) {
        const container = document.getElementById(containerId);
        return LightweightCharts.createChart(container, {
            layout: { background: { color: 'transparent' }, textColor: '#495057' },
            grid: { vertLines: { color: 'rgba(0,0,0,0.06)' }, horzLines: { color: 'rgba(0,0,0,0.06)' } },
            timeScale: { borderColor: 'rgba(0,0,0,0.15)' },
            rightPriceScale: { borderColor: 'rgba(0,0,0,0.15)' },
            height: 220,
            autoSize: true
        });
    }

    function renderIc(ic) {
        const mean = document.getElementById('gm-ic-mean');
        const icir = document.getElementById('gm-ic-icir');
        const latest = document.getElementById('gm-ic-latest');
        const list = document.getElementById('gm-factor-ics');
        list.innerHTML = '';
        if (!ic) {
            mean.textContent = icir.textContent = latest.textContent = '—';
            list.innerHTML = '<div class="text-muted small">IC 数据不足。</div>';
            return;
        }
        mean.textContent = fmt(ic.meanIc, 3);
        icir.textContent = fmt(ic.icir, 2);
        latest.textContent = fmt(ic.latestIc, 3);
        if (window.LightweightCharts) {
            if (!icChart) {
                icChart = makeChart('gm-ic-chart');
                icSeries = icChart.addSeries(LightweightCharts.LineSeries, { color: '#b8860b', lineWidth: 2 });
            }
            icSeries.setData(ic.points.map(function (point) { return { time: point.date, value: point.value }; }));
            icChart.timeScale().fitContent();
        }
        if (!ic.factorIcs.length) {
            list.innerHTML = '<div class="text-muted small">无单因子 IC。</div>';
            return;
        }
        const max = Math.max.apply(null, ic.factorIcs.map(function (item) { return Math.abs(item.ic); }).concat([0.01]));
        ic.factorIcs.forEach(function (item) {
            const row = document.createElement('div');
            row.className = 'gm-wf-row';
            const width = Math.abs(item.ic) / max * 50;
            const bar = item.ic >= 0
                ? '<div class="gm-wf-bar pos" style="left:50%;width:' + width + '%"></div>'
                : '<div class="gm-wf-bar neg" style="right:50%;width:' + width + '%"></div>';
            row.innerHTML =
                '<div class="gm-wf-name">' + item.name + '</div>'
                + '<div class="gm-wf-track">' + bar + '<div class="gm-wf-zero"></div></div>'
                + '<div class="gm-wf-value">' + fmt(item.ic, 3) + '</div>';
            list.appendChild(row);
        });
    }

    function renderRegime(regime) {
        const forecast = document.getElementById('gm-regime-forecast');
        forecast.innerHTML = '';
        regime.forecast.forEach(function (item) {
            const row = document.createElement('div');
            row.className = 'gm-prob-row' + (item.regime === regime.currentRegime ? ' gm-prob-current' : '');
            row.innerHTML =
                '<span class="gm-prob-name">' + item.regime + '</span>'
                + '<span class="gm-prob-track"><span class="gm-prob-fill" style="width:' + (item.probability * 100).toFixed(0) + '%"></span></span>'
                + '<span class="gm-prob-value">' + (item.probability * 100).toFixed(0) + '%</span>';
            forecast.appendChild(row);
        });
        document.getElementById('gm-regime-note').textContent =
            '当前 ' + regime.currentRegime + ' 已持续 ' + regime.currentDays + ' 天；置信度 ' + (regime.confidence * 100).toFixed(0) + '%（转移概率由历史标签计数估计）。';
        document.querySelectorAll('#gm-quadrant > div').forEach(function (cell) {
            cell.classList.toggle('active', regime.quadrant !== null && cell.getAttribute('data-q') === regime.quadrant);
        });
        document.getElementById('gm-quadrant-detail').textContent =
            regime.quadrantDetail || '宏观序列不可用，四象限暂缺。';
        const marker = document.getElementById('gm-overlay-marker');
        marker.style.left = ((regime.overlayDelta + 2) / 4 * 100).toFixed(1) + '%';
        document.getElementById('gm-overlay-value').textContent = 'Δ ' + fmtSigned(regime.overlayDelta);
        const flags = document.getElementById('gm-overlay-flags');
        flags.innerHTML = '';
        regime.overlayFlags.forEach(function (flag) {
            const badge = document.createElement('span');
            badge.className = 'badge text-bg-danger me-1';
            badge.textContent = flag;
            flags.appendChild(badge);
        });
        if (!regime.overlayFlags.length) {
            flags.innerHTML = '<span class="text-muted small">无事件标记</span>';
        }
    }

    function renderHeatmap(heatmap) {
        const table = document.getElementById('gm-heatmap');
        table.innerHTML = '';
        if (!heatmap.months.length) {
            table.innerHTML = '<tbody><tr><td class="text-muted">热力图数据不足。</td></tr></tbody>';
            return;
        }
        let html = '<thead><tr><th></th>' + heatmap.months.map(function (month) {
            return '<th>' + month + '</th>';
        }).join('') + '</tr></thead><tbody>';
        heatmap.rows.forEach(function (row) {
            html += '<tr><th>' + row.factorName + '</th>';
            row.cells.forEach(function (cell) {
                if (cell.z === null) {
                    html += '<td>—</td>';
                    return;
                }
                const alpha = Math.min(0.8, Math.abs(cell.z) / 3 * 0.75 + 0.07).toFixed(2);
                const color = cell.bullish ? 'rgba(25,135,84,' + alpha + ')' : 'rgba(220,53,69,' + alpha + ')';
                html += '<td style="background:' + color + '">' + fmt(cell.z, 1) + '</td>';
            });
            html += '</tr>';
        });
        table.innerHTML = html + '</tbody>';
    }

    function renderCorrelation(correlation) {
        const table = document.getElementById('gm-corr');
        const warnings = document.getElementById('gm-corr-warnings');
        table.innerHTML = '';
        warnings.innerHTML = '';
        if (!correlation) {
            table.innerHTML = '<tbody><tr><td class="text-muted">可用因子不足，相关矩阵暂缺。</td></tr></tbody>';
            return;
        }
        const short = correlation.names.map(function (name) { return codeByName[name] || name.slice(0, 4); });
        let html = '<thead><tr><th></th>' + short.map(function (name) {
            return '<th>' + name + '</th>';
        }).join('') + '</tr></thead><tbody>';
        correlation.matrix.forEach(function (row, i) {
            html += '<tr><th>' + short[i] + '</th>';
            row.forEach(function (value) {
                const hot = Math.abs(value) > 0.7 && value !== 1;
                html += '<td class="' + (hot ? 'gm-corr-hot' : '') + '">' + fmt(value) + '</td>';
            });
            html += '</tr>';
        });
        table.innerHTML = html + '</tbody>';
        if (correlation.warnings.length) {
            warnings.innerHTML = '<div class="alert alert-warning py-2 small">高相关预警（重复押注）：'
                + correlation.warnings.join('；') + '</div>';
        }
    }

    function renderBacktest(backtest) {
        const note = document.getElementById('gm-backtest-note');
        const stats = document.getElementById('gm-backtest-stats');
        stats.innerHTML = '';
        if (!backtest) {
            note.textContent = '样本外天数不足，回测暂缺。';
            return;
        }
        note.textContent = '样本外 ' + backtest.days + ' 天 · 前 60% 样本拟合 · 信号符号持仓 · 单边成本 0.03%（回测不构成投资建议）';
        if (window.LightweightCharts && backtest.curve.length) {
            if (!equityChart) {
                equityChart = makeChart('gm-equity-chart');
                equityStrategy = equityChart.addSeries(LightweightCharts.LineSeries, { color: '#b8860b', lineWidth: 2 });
                equityBenchmark = equityChart.addSeries(LightweightCharts.LineSeries, { color: '#868e96', lineWidth: 1 });
            }
            equityStrategy.setData(backtest.curve.map(function (point) { return { time: point.date, value: point.strategy }; }));
            equityBenchmark.setData(backtest.curve.map(function (point) { return { time: point.date, value: point.benchmark }; }));
            equityChart.timeScale().fitContent();
        }
        const items = [
            ['策略收益', fmtSigned(backtest.strategyReturn) + '%'],
            ['买入持有', fmtSigned(backtest.benchmarkReturn) + '%'],
            ['超额', fmtSigned(backtest.strategyReturn - backtest.benchmarkReturn) + '%'],
            ['Sharpe', fmt(backtest.sharpe)],
            ['最大回撤', fmt(backtest.maxDrawdown) + '%'],
            ['胜率（段）', fmt(backtest.winRate, 1) + '%'],
            ['Calmar', fmt(backtest.calmar)],
            ['盈亏比', fmt(backtest.profitFactor)],
            ['交易段', String(backtest.trades)],
            ['当前回撤', fmt(backtest.currentDrawdown) + '%'],
            ['风险乘数', fmt(backtest.riskMultiplier, 1) + '×'],
            ['样本外天数', String(backtest.days)]
        ];
        items.forEach(function (item) {
            const cell = document.createElement('div');
            cell.className = 'gm-stat';
            cell.innerHTML = '<div class="text-muted small">' + item[0] + '</div><div class="fw-bold">' + item[1] + '</div>';
            stats.appendChild(cell);
        });
    }

    document.getElementById('gm-refresh').addEventListener('click', loadDashboard);
    document.addEventListener('DOMContentLoaded', loadDashboard);
})();
