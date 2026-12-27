(function () {
  'use strict';
  const browser = typeof window === 'undefined' ? null : window;
  const tools = () => browser?.ChanTools || (typeof require === 'function' ? require('./chan-tools-core.js') : null);
  const core = () => browser?.ChanCore || (typeof require === 'function' ? require('./workspace-core.js') : null);
  const DEFAULT_GROUP = 'default', KEY = 'product-workspace-v2';
  const VISUAL = Object.freeze({moves: true, signals: true, divergence: true, pivotLevels: false, volume: true, macd: true});
  const DISPLAY = Object.freeze({precision: 'auto', detail: 'professional', paneRatios: Object.freeze({price: 0.68, volume: 0.12, macd: 0.20})});
  const LIMITS = Object.freeze({watchlist: 300, groups: 30, presets: 20, label: 40, name: 100});
  const clone = value => typeof structuredClone === 'function' ? structuredClone(value) : JSON.parse(JSON.stringify(value));
  const own = (value, key, fallback) => Object.hasOwn(value, key) ? value[key] : fallback;
  function object(value, fields, label) {
    if (!value || typeof value !== 'object' || Array.isArray(value) || Object.keys(value).some(key => !fields.includes(key))) throw new TypeError(label + '格式或字段无效。');
    return value;
  }
  function label(value, max = LIMITS.label, name = '名称') {
    if (typeof value !== 'string' || !value.trim() || value.length > max || /[<>\x00-\x1f\x7f-\x9f\u202a-\u202e\u2066-\u2069]/.test(value)) throw new TypeError(name + '须为1—' + max + '字的普通文本。');
    return value.trim();
  }
  function id(value, name) {
    if (typeof value !== 'string' || !/^[\w-]{1,64}$/.test(value) || ['__proto__', 'constructor', 'prototype'].includes(value)) throw new TypeError(name + '标识无效。');
    return value;
  }
  function stock(value, legacy = false) {
    if (legacy) {
      if (!value || typeof value !== 'object' || Array.isArray(value)) throw new TypeError('自选记录格式无效。');
    } else object(value, ['symbol', 'name', 'dataset_id', 'group_id', 'pinned', 'order'], '自选记录');
    const symbol = label(own(value, 'symbol', legacy ? value.instrument_id : ''), 64, '证券代码');
    const result = {symbol, name: label(own(value, 'name', legacy ? value.display_name || symbol : symbol), LIMITS.name, '证券名称')};
    const datasetId = value.dataset_id ?? (legacy ? value.id : undefined);
    if (datasetId !== undefined && datasetId !== '') {
      // IDs are opaque source identities. Dots, colons and Unicode are valid
      // historical values; never reinterpret them as paths or CSS selectors.
      if (typeof datasetId !== 'string' || !datasetId.trim() || datasetId.length > 90 || /[<>\x00-\x1f\x7f-\x9f\u202a-\u202e\u2066-\u2069]/.test(datasetId)) throw new TypeError('自选数据集标识须为1—90字的安全文本。');
      result.dataset_id = datasetId;
    }
    return result;
  }
  function normalizeGroups(value = [{id: DEFAULT_GROUP, name: '未分组'}]) {
    if (!Array.isArray(value) || value.length > LIMITS.groups) throw new TypeError('分组最多30个。');
    const seen = new Set(), names = new Set(), result = value.map(row => {
      object(row, ['id', 'name'], '分组');
      const result = {id: id(row.id, '分组'), name: label(row.name, LIMITS.label, '分组名称')};
      if (seen.has(result.id) || names.has(result.name)) throw new TypeError('分组标识或名称不能重复。');
      seen.add(result.id); names.add(result.name); return result;
    });
    if (!seen.has(DEFAULT_GROUP)) {
      if (result.length === LIMITS.groups || names.has('未分组')) throw new TypeError('分组须保留“未分组”的默认分组。');
      result.unshift({id: DEFAULT_GROUP, name: '未分组'});
    }
    return result;
  }
  function normalizeWatchlist(value = [], groups = normalizeGroups(), options = {}) {
    if (!Array.isArray(value) || value.length > LIMITS.watchlist) throw new TypeError('自选清单最多300条。');
    const seen = new Set(), positions = new Set(), groupIds = new Set(groups.map(group => group.id)), result = [];
    value.forEach((row, index) => {
      const base = stock(row, options.legacy === true);
      if (seen.has(base.symbol)) {
        if (options.legacy === true) return;
        throw new TypeError('自选证券代码不能重复。');
      }
      seen.add(base.symbol);
      const groupId = options.legacy ? DEFAULT_GROUP : own(row, 'group_id', DEFAULT_GROUP), pinned = options.legacy ? false : own(row, 'pinned', false), order = options.legacy ? index : own(row, 'order', index);
      if (!groupIds.has(groupId)) throw new TypeError('自选证券的分组不存在。');
      if (typeof pinned !== 'boolean') throw new TypeError('置顶设置须为布尔值。');
      if (!Number.isInteger(order) || order < 0 || order >= LIMITS.watchlist || positions.has(order)) throw new TypeError('自选顺序须为0—299且不重复的整数。');
      positions.add(order); result.push({...base, group_id: groupId, pinned, order});
    });
    return result.sort((a, b) => a.order - b.order).map((row, index) => ({...row, order: index}));
  }
  function normalizeDisplay(value = {}) {
    object(value, ['precision', 'detail', 'paneRatios'], '图表显示');
    if (browser?.ChanDisplay?.normalize) return browser.ChanDisplay.normalize(value);
    const precision = own(value, 'precision', DISPLAY.precision), detail = own(value, 'detail', DISPLAY.detail);
    if (precision !== 'auto' && (!Number.isInteger(precision) || precision < 0 || precision > 8)) throw new TypeError('价格精度须为自动或0—8位。');
    if (!['simple', 'professional'].includes(detail)) throw new TypeError('详情模式须为简明或专业。');
    const ratio = own(value, 'paneRatios', DISPLAY.paneRatios); object(ratio, ['price', 'volume', 'macd'], '面板比例');
    const values = ['price', 'volume', 'macd'].map(key => own(ratio, key, DISPLAY.paneRatios[key]));
    if (values.some(value => typeof value !== 'number' || !Number.isFinite(value) || value <= 0 || value > 1e6)) throw new TypeError('面板比例须为大于0的有限数值。');
    const sum = values.reduce((a, b) => a + b, 0);
    return {precision, detail, paneRatios: Object.fromEntries(['price', 'volume', 'macd'].map((key, index) => [key, values[index] / sum]))};
  }
  function normalizePreferences(value = {}) {
    object(value, ['visual', 'indicators', 'display'], '偏好');
    const source = own(value, 'visual', {}); object(source, Object.keys(VISUAL), '图层');
    const visual = {...VISUAL};
    for (const key of Object.keys(source)) {
      if (typeof source[key] !== 'boolean') throw new TypeError('图层开关须为布尔值。');
      visual[key] = source[key];
    }
    const defaults = {ema: [{period: 12, enabled: false}, {period: 26, enabled: false}], boll: {enabled: false}};
    if (!tools()?.normalizeSettings) throw new Error('指标设置校验组件尚未就绪。');
    return {visual, indicators: tools().normalizeSettings(own(value, 'indicators', defaults)), display: normalizeDisplay(own(value, 'display', {}))};
  }
  function normalizePresets(value = []) {
    if (!Array.isArray(value) || value.length > LIMITS.presets) throw new TypeError('最多保存20个显示方案。');
    const seen = new Set(), names = new Set();
    return value.map(row => {
      object(row, ['id', 'name', 'preferences'], '显示方案');
      if (!Object.hasOwn(row, 'preferences')) throw new TypeError('显示方案缺少偏好内容。');
      const result = {id: id(row.id, '方案'), name: label(row.name, LIMITS.label, '方案名称'), preferences: normalizePreferences(row.preferences)};
      if (seen.has(result.id) || names.has(result.name)) throw new TypeError('方案标识或名称不能重复。');
      seen.add(result.id); names.add(result.name); return result;
    });
  }
  function normalizeWorkspace(value = {}, options = {}) {
    object(value, ['watchlist', 'groups', 'preferences', 'presets', 'learning'], '工作区');
    const groups = normalizeGroups(own(value, 'groups', undefined));
    const learning = own(value, 'learning', null);
    if (learning !== null && typeof options.validateLearning !== 'function') throw new TypeError('学习记录校验组件尚未就绪。');
    return {watchlist: normalizeWatchlist(own(value, 'watchlist', []), groups), groups,
      preferences: normalizePreferences(own(value, 'preferences', {})), presets: normalizePresets(own(value, 'presets', [])),
      learning: learning === null ? null : clone(options.validateLearning(learning))};
  }
  function migrate(watchlist, settings, options = {}) {
    const groups = normalizeGroups(), value = settings == null ? {} : object(settings, ['visual', 'indicators', 'display'], '旧偏好');
    return normalizeWorkspace({watchlist: normalizeWatchlist(watchlist == null ? [] : watchlist, groups, {legacy: true}), groups, preferences: value}, options);
  }
  function baseWatchlist(value) { return value.map(row => stock(row)); }
  function sortedWatchlist(value, groupId = null) {
    return value.filter(row => !groupId || row.group_id === groupId).slice().sort((a, b) => Number(b.pinned) - Number(a.pinned) || a.order - b.order);
  }
  function mergeWatchlist(value, incoming, groups = normalizeGroups()) {
    const rows = normalizeWatchlist(incoming, normalizeGroups(), {legacy: true}), known = new Map(value.map(row => [row.symbol, row]));
    const existing = value.filter(row => rows.some(item => item.symbol === row.symbol)).sort((a, b) => a.order - b.order);
    const order = new Map(existing.map((row, index) => [row.symbol, index]));
    return normalizeWatchlist(rows.map(row => ({...row, group_id: known.get(row.symbol)?.group_id || DEFAULT_GROUP,
      pinned: known.get(row.symbol)?.pinned || false, order: order.has(row.symbol) ? order.get(row.symbol) : order.size + rows.filter(item => !known.has(item.symbol)).findIndex(item => item.symbol === row.symbol)})), groups);
  }
  function adjacent(value, symbol, delta, options = {}) {
    if (![-1, 1].includes(delta)) throw new TypeError('相邻方向须为-1或1。');
    const rows = sortedWatchlist(value, options.group_id || null), index = rows.findIndex(row => row.symbol === symbol);
    if (!rows.length || rows.length < 2 || index < 0) return null;
    const next = index + delta;
    if (options.wrap === false && (next < 0 || next >= rows.length)) return null;
    return clone(rows[(next + rows.length) % rows.length]);
  }
  function assertSize(value, max = core()?.MAX_FILE || 20 * 1024 * 1024) {
    let text;
    try { text = JSON.stringify(value); } catch { throw new TypeError('备份包含无法序列化的内容。'); }
    if (typeof text !== 'string' || new TextEncoder().encode(text).length > max) throw new RangeError('完整工作区超过20MB导入上限，请先分开备份数据。');
    return value;
  }
  function exportMetadata(value) {
    const result = {};
    if (Object.hasOwn(value, 'required_features')) {
      const features=value.required_features;
      if(!Array.isArray(features)||features.some(name=>!['local_note_anchors_v1','observation_scopes_v1'].includes(name))||new Set(features).size!==features.length)throw new TypeError('此备份需要当前工作台尚未支持的功能，原工作区未修改。');
      result.required_features=features.slice();
    }
    if (Object.hasOwn(value, 'product_version')) {
      const text = value.product_version;
      const version = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-((?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9]\d*|\d*[A-Za-z-][0-9A-Za-z-]*))*))?(?:\+([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$/;
      if (typeof text !== 'string' || text.length > 100 || !version.test(text)) throw new TypeError('备份产品版本须为有效的SemVer文本。');
      result.product_version = text;
    }
    if (Object.hasOwn(value, 'exported_at')) {
      const text = value.exported_at, match = typeof text === 'string' && /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})(?:\.\d{1,6})?(Z|[+-]\d{2}:\d{2})$/.exec(text);
      if (!match) throw new TypeError('备份导出时间须为含时区的有效ISO日期时间。');
      const [year, month, day, hour, minute, second] = match.slice(1, 7).map(Number), calendar = new Date(0);
      calendar.setUTCFullYear(year, month - 1, day); calendar.setUTCHours(0, 0, 0, 0);
      const zone = match[7];
      if (year < 1 || calendar.getUTCFullYear() !== year || calendar.getUTCMonth() !== month - 1 || calendar.getUTCDate() !== day || hour > 23 || minute > 59 || second > 59 || zone !== 'Z' && (Number(zone.slice(1, 3)) > 23 || Number(zone.slice(4)) > 59) || !Number.isFinite(Date.parse(text))) throw new TypeError('备份导出时间包含无效日期、时间或时区。');
      result.exported_at = text;
    }
    return result;
  }
  function prepareImport(value, options = {}) {
    assertSize(value); const C = options.core || core();
    if (!C?.sanitizeProject) throw new Error('项目校验组件尚未就绪。');
    if (value && Object.hasOwn(value, 'format')) {
      object(value, ['format', 'version', 'project', 'workspace', 'product_version', 'exported_at', 'required_features'], '工作区备份');
      if (value.format !== 'chanlun.workspace' || value.version !== 2) throw new TypeError('不支持此工作区备份格式或版本。原工作区未修改。');
      const metadata = exportMetadata(value);
      const workspace = normalizeWorkspace(value.workspace, options);
      return {legacy: false, project: C.sanitizeProject(value.project), workspace, ...metadata,
        scope: '数据、图表笔记与看图位置、自选分组和顺序、显示及指标偏好、显示方案' + (workspace.learning === null ? '；此文件未包含学习记录，保留当前学习记录' : '、学习进度与笔记')};
    }
    return {legacy: true, project: C.sanitizeProject(value), workspace: null, scope: '旧项目：数据、图表笔记与看图位置；自选、偏好和学习记录保留当前值'};
  }
  function createEnvelope(project, workspace, options = {}) {
    const prepared = prepareImport({format: 'chanlun.workspace', version: 2, project, workspace}, options);
    return assertSize({format: 'chanlun.workspace', version: 2, project: prepared.project, workspace: prepared.workspace,
      ...((prepared.project.notes.some(note=>note.anchor)||prepared.project.view.structure_scope==='primary_model')?{required_features:[...(prepared.project.notes.some(note=>note.anchor)?['local_note_anchors_v1']:[]),...(prepared.project.view.structure_scope==='primary_model'?['observation_scopes_v1']:[])]}:{})});
  }
  const API = {KEY, DEFAULT_GROUP, VISUAL, DISPLAY, LIMITS, clone, label, stock, normalizeGroups, normalizeWatchlist, normalizeDisplay, normalizePreferences, normalizePresets, normalizeWorkspace,
    migrate, baseWatchlist, sortedWatchlist, mergeWatchlist, adjacent, assertSize, exportMetadata, prepareImport, createEnvelope};
  if (typeof module !== 'undefined' && module.exports) module.exports = API;
  if (browser) browser.ChanWorkspaceCore = API;
})();
