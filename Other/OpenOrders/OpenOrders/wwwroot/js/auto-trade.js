(() => {
const $ = id => document.getElementById(id);
let configs = [], options = { providers: [], skills: [], strategies: []}, editing = 0;
let listPage = 1;
const pageSize = 10;
let logsConfigId = 0, logsPage = 1;
const logsPageSize = 10;
async function api(handler, body) {
const request = body === undefined? { cache: 'no-store'}: {
method: 'POST', headers: { 'Content-Type': 'application/json', RequestVerificationToken: document.querySelector('#autoTradeApp input[name="__RequestVerificationToken"]').value}, body: JSON.stringify(body)
};
const response = await fetch(`/AutoTrade?handler=${handler}`, request);
if (response.redirected) throw new Error('登录已过期，请刷新页面重新登录。');
const data = await response.json().catch(() => ({}));
if (!response.ok) throw new Error(data.error || data.message || '操作失败，请重试。');
return data;
}
function error(ex) { $('autoTradeError').textContent = ex.message; $('autoTradeError').classList.remove('d-none');}
function notice(text) { $('autoTradeNotice').textContent = text; $('autoTradeNotice').classList.remove('d-none');}
function formatTime(utc) {
if (!utc) return '—';
const date = new Date(utc);
return date.toLocaleString('zh-CN', { hour12: false});
}
function outcomeBadge(outcome) {
const map = {
executed: ['text-bg-success', '已下单'],
hold: ['text-bg-secondary', '观望'],
rejected: ['text-bg-warning', '风控拒绝'],
failed: ['text-bg-danger', '失败']
};
const found = map[outcome] || ['text-bg-secondary', outcome];
return `<span class="badge ${found[0]}">${found[1]}</span>`;
}
async function load() {
configs = await api('State');
options = await api('Options');
renderList();
}
function updatePager(total) {
const pages = Math.max(1, Math.ceil(total / pageSize));
if (listPage > pages) listPage = pages;
$('autoTradePager').hidden = pages <= 1;
$('autoTradePagerPrev').disabled = listPage <= 1;
$('autoTradePagerNext').disabled = listPage >= pages;
$('autoTradePagerInfo').textContent = `第 ${listPage} / ${pages} 页，共 ${total} 条`;
}
function renderList() {
$('autoTradeList').replaceChildren();
updatePager(configs.length);
if (configs.length === 0) {
const empty = document.createElement('div');
empty.className = 'list-group-item text-muted';
empty.textContent = '暂无自动交易配置，点击下方“新增自动交易”添加。新增前请先在配置管理里准备好大模型配置与 Skill，并在策略管理里建好交易策略。';
$('autoTradeList').append(empty);
return;
}
const start = (listPage - 1) * pageSize;
configs.slice(start, start + pageSize).forEach(x => {
const item = document.createElement('div');
item.className = 'list-group-item' + (x.enabled? '': ' auto-trade-item-disabled');
const head = document.createElement('div');
head.className = 'd-flex flex-wrap align-items-center gap-2';
const name = document.createElement('strong');
name.textContent = x.name;
const state = document.createElement('span');
if (x.autoPaused) { state.className = 'badge text-bg-danger'; state.textContent = '已自动暂停';}
else if (x.enabled) { state.className = 'badge text-bg-success'; state.textContent = '调度中';}
else { state.className = 'badge text-bg-secondary'; state.textContent = '未启用';}
head.append(name, state);
const meta = document.createElement('div');
meta.className = 'text-muted small mt-1';
meta.textContent = `${x.symbol} · 每 ${x.cycleMinutes} 分钟 · K线 ${(x.timeframes || []).join('/') || 'H1'} · ${x.lot} 手 · 止损 ${x.stopLossDistance} / 止盈 ${x.takeProfitDistance || '不设'} · Skill：${x.skillName || '（已失效）'} · 模型：${x.modelName || '默认'}（${x.providerName || '已失效'}） · 策略：${(x.strategyNames || []).join('、') || '—'}`;
const status = document.createElement('div');
status.className = 'text-muted small';
status.textContent = `上次运行：${formatTime(x.lastRunUtc)} · 下次约：${x.enabled &&!x.autoPaused? formatTime(x.nextRunUtc): '—'} · 连续失败：${x.consecutiveFailures}`;
const actions = document.createElement('div');
actions.className = 'd-flex flex-wrap gap-2 mt-2';
const editButton = document.createElement('button');
editButton.type = 'button'; editButton.className = 'btn btn-sm btn-outline-primary'; editButton.textContent = '编辑';
editButton.onclick = () => edit(x);
const runButton = document.createElement('button');
runButton.type = 'button'; runButton.className = 'btn btn-sm btn-outline-success'; runButton.textContent = '立即运行';
runButton.onclick = () => runNow(x, runButton);
const logsButton = document.createElement('button');
logsButton.type = 'button'; logsButton.className = 'btn btn-sm btn-outline-secondary'; logsButton.textContent = '运行日志';
logsButton.onclick = () => showLogs(x);
actions.append(editButton, runButton, logsButton);
if (x.autoPaused) {
const resumeButton = document.createElement('button');
resumeButton.type = 'button'; resumeButton.className = 'btn btn-sm btn-outline-danger'; resumeButton.textContent = '恢复调度';
resumeButton.onclick = async () => {
try { const result = await api('Resume', { id: x.id}); notice(result.message); await load();} catch (ex) { error(ex);}
};
actions.append(resumeButton);
}
item.append(head, meta, status, actions);
$('autoTradeList').append(item);
});
}
async function runNow(x, button) {
if (!confirm(`立即运行「${x.name}」一轮？若模型决定开仓，会真实下单（${x.symbol} ${x.lot} 手）。`)) return;
button.disabled = true;
button.textContent = '运行中…';
$('autoTradeError').classList.add('d-none');
try {
const result = await api('RunNow', { id: x.id});
notice(result.message);
await load();
await showLogs(x);
} catch (ex) { error(ex);}
finally { button.disabled = false; button.textContent = '立即运行';}
}
async function showLogs(x) {
logsConfigId = x.id;
logsPage = 1;
$('autoTradeLogsSection').hidden = false;
$('autoTradeLogsTitle').textContent = `运行日志 · ${x.name}`;
await loadLogs();
$('autoTradeLogsSection').scrollIntoView({ behavior: 'smooth', block: 'start'});
}
async function loadLogs() {
const data = await api('Logs', { id: logsConfigId, page: logsPage, pageSize: logsPageSize});
const total = data.total || 0;
const pages = Math.max(1, Math.ceil(total / logsPageSize));
if (logsPage > pages) logsPage = pages;
$('autoTradeLogsPager').hidden = pages <= 1;
$('autoTradeLogsPagerPrev').disabled = logsPage <= 1;
$('autoTradeLogsPagerNext').disabled = logsPage >= pages;
$('autoTradeLogsPagerInfo').textContent = `第 ${logsPage} / ${pages} 页，共 ${total} 条`;
$('autoTradeLogs').replaceChildren();
if (!data.items || data.items.length === 0) {
const empty = document.createElement('div');
empty.className = 'list-group-item text-muted';
empty.textContent = '暂无运行记录。';
$('autoTradeLogs').append(empty);
return;
}
data.items.forEach(log => {
const item = document.createElement('div');
item.className = 'list-group-item';
const head = document.createElement('div');
head.className = 'd-flex flex-wrap align-items-center gap-2';
const time = document.createElement('strong');
time.textContent = formatTime(log.startedUtc);
head.innerHTML = '';
head.append(time);
const badge = document.createElement('span');
badge.innerHTML = outcomeBadge(log.outcome);
head.append(badge.firstChild);
if (log.action) {
const action = document.createElement('span');
action.className = 'small';
action.textContent = `动作 ${log.action}${log.confidence!= null? ` · 置信度 ${Number(log.confidence).toFixed(2)}`: ''}`;
head.append(action);
}
const detail = document.createElement('div');
detail.className = 'small mt-1';
detail.textContent = log.error || log.reason || '';
const risk = document.createElement('div');
risk.className = 'text-muted small';
risk.textContent = log.riskNote || '';
const toggle = document.createElement('button');
toggle.type = 'button'; toggle.className = 'btn btn-sm btn-link p-0 mt-1'; toggle.textContent = '查看上下文与原始输出';
const pre = document.createElement('pre');
pre.className = 'auto-trade-log-detail d-none';
pre.textContent = `\n${log.contextText || ''}\n\n\n${log.modelOutput || ''}\n\n\n${log.eaRequest || '—'}\n\n\n${log.eaResponse || '—'}`;
toggle.onclick = () => pre.classList.toggle('d-none');
item.append(head, detail, risk, toggle, pre);
$('autoTradeLogs').append(item);
});
}
function showDialog() {
if (typeof bootstrap!== 'undefined') bootstrap.Modal.getOrCreateInstance($('autoTradeDialog')).show();
}
function hideDialog() {
if (typeof bootstrap!== 'undefined') bootstrap.Modal.getOrCreateInstance($('autoTradeDialog')).hide();
}
function fillProviderModels(providerId, selectedModel) {
const select = $('atModel');
select.replaceChildren();
const provider = options.providers.find(item => item.id === Number(providerId));
const names = new Set();
if (provider) {
if (provider.defaultModel) names.add(provider.defaultModel);
(provider.models || []).forEach(name => names.add(name));
}
const fallback = document.createElement('option');
fallback.value = '';
fallback.textContent = provider && provider.defaultModel? `默认（${provider.defaultModel}）`: '默认';
select.append(fallback);
names.forEach(name => {
const option = document.createElement('option');
option.value = name; option.textContent = name;
select.append(option);
});
select.value = selectedModel || '';
}
function fillForm(x = {}) {
editing = x.id || 0;
$('autoTradeDialogTitle').textContent = editing? '编辑自动交易': '新增自动交易';
$('atName').value = x.name || '';
$('atSymbol').value = x.symbol || 'XAUUSD';
const providerSelect = $('atProvider');
providerSelect.replaceChildren();
options.providers.forEach(provider => {
const option = document.createElement('option');
option.value = provider.id; option.textContent = provider.name;
providerSelect.append(option);
});
if (x.providerId) providerSelect.value = x.providerId;
fillProviderModels(providerSelect.value, x.modelName || '');
const skillSelect = $('atSkill');
skillSelect.replaceChildren();
options.skills.forEach(skill => {
const option = document.createElement('option');
option.value = skill.id; option.textContent = skill.name;
skillSelect.append(option);
});
if (x.skillId) skillSelect.value = x.skillId;
$('atCycle').value = String(x.cycleMinutes || 60);
const timeframeBox = $('atTimeframes');
timeframeBox.replaceChildren();
const selectedTimeframes = new Set((x.timeframes && x.timeframes.length? x.timeframes: ['H1']));
['M1', 'M5', 'M15', 'M30', 'H1', 'H4', 'D1', 'W1'].forEach(timeframe => {
const label = document.createElement('label');
const checkbox = document.createElement('input');
checkbox.type = 'checkbox'; checkbox.value = timeframe; checkbox.checked = selectedTimeframes.has(timeframe);
checkbox.className = 'at-tf-checkbox me-1';
label.append(checkbox, document.createTextNode(timeframe));
timeframeBox.append(label);
});
$('atLot').value = x.lot?? 0.01;
$('atStopLoss').value = x.stopLossDistance?? 5;
$('atTakeProfit').value = x.takeProfitDistance?? 0;
$('atConfidence').value = x.confidenceThreshold?? 0.6;
const strategyBox = $('atStrategies');
strategyBox.replaceChildren();
const selected = new Set(x.strategyIds || []);
options.strategies.forEach(strategy => {
const label = document.createElement('label');
const checkbox = document.createElement('input');
checkbox.type = 'checkbox'; checkbox.value = strategy.id; checkbox.checked = selected.has(strategy.id);
checkbox.className = 'at-strategy-checkbox me-2';
label.append(checkbox, document.createTextNode(strategy.name));
strategyBox.append(label);
});
if (options.strategies.length === 0) {
const hint = document.createElement('span');
hint.className = 'text-danger small';
hint.textContent = '尚无已启用的交易策略，请先到「策略管理」新增并启用至少一个。';
strategyBox.append(hint);
}
$('atEnabled').checked = x.enabled?? false;
$('deleteAutoTrade').disabled =!editing;
$('autoTradeSaveStatus').textContent = '';
}
function edit(x = {}) {
if (options.providers.length === 0) { error(new Error('尚无大模型配置，请先在「配置管理」中添加大模型地址项目。')); return;}
if (options.skills.length === 0) { error(new Error('尚无已启用的 Skill，请先创建一个 Skill 作为决策策略指令。')); return;}
fillForm(x);
showDialog();
}
$('atProvider').onchange = () => fillProviderModels($('atProvider').value, '');
$('autoTradePagerPrev').onclick = () => { if (listPage > 1) { listPage--; renderList();}};
$('autoTradePagerNext').onclick = () => { listPage++; renderList();};
$('autoTradeLogsPagerPrev').onclick = async () => { if (logsPage > 1) { logsPage--; await loadLogs();}};
$('autoTradeLogsPagerNext').onclick = async () => { logsPage++; await loadLogs();};
$('addAutoTrade').onclick = () => edit();
$('autoTradeForm').onsubmit = async e => {
e.preventDefault(); $('autoTradeError').classList.add('d-none');
const submit = e.submitter; submit.disabled = true;
try {
const strategyIds = [...document.querySelectorAll('.at-strategy-checkbox:checked')].map(item => Number(item.value));
const timeframes = [...document.querySelectorAll('.at-tf-checkbox:checked')].map(item => item.value);
const result = await api('Save', {
id: editing,
name: $('atName').value,
symbol: $('atSymbol').value,
providerId: Number($('atProvider').value),
modelName: $('atModel').value,
skillId: Number($('atSkill').value),
cycleMinutes: Number($('atCycle').value),
timeframes,
lot: Number($('atLot').value),
stopLossDistance: Number($('atStopLoss').value),
takeProfitDistance: Number($('atTakeProfit').value),
confidenceThreshold: Number($('atConfidence').value),
strategyIds,
enabled: $('atEnabled').checked
});
notice(result.message);
await load(); hideDialog();
} catch (ex) { error(ex);} finally { submit.disabled = false;}
};
$('deleteAutoTrade').onclick = async () => {
if (!editing ||!confirm('删除此自动交易配置？历史运行记录会保留，调度将立即停止。')) return;
try { const result = await api('Delete', { id: editing}); notice(result.message); await load(); hideDialog();} catch (ex) { error(ex);}
};
load().catch(error);
})();
