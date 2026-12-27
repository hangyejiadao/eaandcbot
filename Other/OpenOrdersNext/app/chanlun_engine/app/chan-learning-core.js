(function (root, factory) {
  'use strict';
  const content = typeof module === 'object' && module.exports ? require('./chan-learning-content.js') : root.ChanLearningContent;
  const book = typeof module === 'object' && module.exports ? require('./chan-book-index.js') : root.ChanBookIndex;
  const value = factory(content, book);
  if (typeof module === 'object' && module.exports) module.exports = value;
  if (root) root.ChanLearningCore = value;
})(typeof window !== 'undefined' ? window : null, function (content, book) {
  'use strict';
  const KEY = 'chanlun-product-learning-v1';
  const topicIds = new Set(content.topics.map(row => row.id));
  const caseMap = new Map(content.cases.map(row => [row.id, row]));
  const plain = value => value !== null && typeof value === 'object' && !Array.isArray(value) && [Object.prototype, null].includes(Object.getPrototypeOf(value));
  const fail = message => { throw new Error('学习记录无效：' + message); };
  function object(value, label, fields) {
    if (!plain(value)) fail(label + '须为对象。');
    if (fields && Object.keys(value).some(key => !fields.includes(key))) fail(label + '含未知字段。');
    return value;
  }
  function text(value, max, label) {
    if (typeof value !== 'string' || value.length > max || /[\x00-\x08\x0b\x0c\x0e-\x1f\x7f]/.test(value)) fail(label + '类型或长度不正确。');
    return value;
  }
  function time(value) {
    const parts = typeof value === 'string' && value.match(/^(\d{4})-(\d\d)-(\d\d)T(\d\d):(\d\d):(\d\d)(?:\.\d{1,3})?(Z|[+-]\d\d:\d\d)$/);
    if (!parts || value.length > 40 || +parts[2] < 1 || +parts[2] > 12 || +parts[3] < 1 || +parts[3] > new Date(Date.UTC(+parts[1], +parts[2], 0)).getUTCDate() || +parts[4] > 23 || +parts[5] > 59 || +parts[6] > 59 || !Number.isFinite(Date.parse(value))) fail('保存时间格式不正确。');
    return new Date(value).toISOString();
  }
  function emptyState() { return {version: 2, completed: {}, notes: {}, reviews: {}}; }
  function validateState(input) {
    object(input, '记录', ['version', 'completed', 'notes', 'reviews']);
    if (input.version !== undefined && input.version !== 1 && input.version !== 2) fail('不支持此版本。');
    const value = emptyState();
    const completed = object(input.completed === undefined ? {} : input.completed, '学习进度');
    for (const [id, at] of Object.entries(completed)) {
      if (!topicIds.has(id)) fail('进度包含未知主题。');
      if (at === true) value.completed[id] = true;
      else if (at !== false) value.completed[id] = time(at);
    }
    const notes = object(input.notes === undefined ? {} : input.notes, '笔记');
    for (const [id, note] of Object.entries(notes)) {
      if (!topicIds.has(id)) fail('笔记包含未知主题。');
      if (typeof note === 'string') value.notes[id] = {text: text(note, 4000, '笔记')};
      else {
        object(note, '笔记', ['text', 'updated_at']);
        value.notes[id] = {text: text(note.text, 4000, '笔记')};
        if (note.updated_at !== undefined) value.notes[id].updated_at = time(note.updated_at);
      }
    }
    const reviews = object(input.reviews === undefined ? {} : input.reviews, '案例自评');
    for (const [id, review] of Object.entries(reviews)) {
      const item = caseMap.get(id); if (!item) fail('自评包含未知案例。');
      object(review, '案例自评', ['checks', 'text', 'updated_at']);
      if (!Array.isArray(review.checks) || review.checks.length > item.checks.length || review.checks.some(i => !Number.isInteger(i) || i < 0 || i >= item.checks.length) || new Set(review.checks).size !== review.checks.length) fail('观察清单项无效。');
      value.reviews[id] = {checks: [...review.checks].sort((a, b) => a - b), text: text(review.text, 4000, '复盘笔记')};
      if (review.updated_at !== undefined) value.reviews[id].updated_at = time(review.updated_at);
    }
    return value;
  }
  function topicFor(value) {
    if (topicIds.has(value)) return value;
    const aliases = {confirmation: 'signals', first: 'signals', second: 'signals', third: 'signals', formed: 'signals', forming: 'signals', not_formed: 'signals', price_followup: 'signals', force: 'divergence', nesting: 'timeframe', structural_nesting: 'timeframe'};
    return aliases[value] || content.evidenceTerms?.find(row => row.id === value)?.topic || content.glossary.find(row => row.id === value)?.topic || 'inclusion';
  }
  function search(section, query) {
    if (section === 'book') return book ? book.search(query) : [];
    const rows = section === 'themes' ? content.topics : section === 'courses' ? content.courses || content.topics : section === 'glossary' ? content.glossary : section === 'evidence' ? content.evidenceTerms || [] : section === 'cases' ? content.cases : section === 'reading' ? content.readingPaths || [] : content.guides;
    const needle = String(query || '').trim().toLocaleLowerCase();
    return rows.filter(row => !needle || JSON.stringify(row).toLocaleLowerCase().includes(needle));
  }
  function chapter(number) {
    if (!Number.isInteger(number) || number < 1 || number > 108) throw new Error('请选择1至108讲。');
    const entry = book?.get(number);
    return {number, title: entry?.title || '', summary: entry?.summary || '', boundary: entry?.boundary || '', topics: [...(entry?.topics || content.chapterTopics[number] || [])]};
  }
  function captureReturn(context, viewport, {scrollY = 0, object: sourceObject = null} = {}) {
    if (!context?.dataset || !viewport || !context.snapshot?.input_sha256) return null;
    const selected = viewport.selected;
    return {
      datasetId: context.dataset.id, instrument: context.dataset.instrument_id, name: context.dataset.display_name,
      timeframe: context.dataset.timeframe, asOf: viewport.as_of, clock: context.clock, replayOpen: context.replayOpen===true,
      inputSha: context.snapshot.input_sha256, centerLevel: viewport.centerLevel,
      ...(viewport.structureScope?{structureScope:viewport.structureScope}:{}),
      viewport: {dataset_id: viewport.dataset_id, as_of: viewport.as_of, centerLevel: viewport.centerLevel,
        ...(viewport.structureScope?{structureScope:viewport.structureScope}:{}),
        range: viewport.range ? {...viewport.range} : null,
        selected: selected ? {kind: selected.kind, id: selected.id, geometryKey: selected.geometryKey || null} : null},
      scrollY: Number.isFinite(scrollY) ? Math.max(0, scrollY) : 0,
      object: sourceObject && typeof sourceObject === 'object' ? {kind: String(sourceObject.kind || '').slice(0, 40), id: String(sourceObject.id || '').slice(0, 600), label: String(sourceObject.label || '').slice(0, 120)} : null
    };
  }
  function returnMatches(saved, context) {
    return !!saved && context?.dataset?.id === saved.datasetId && context.step?.as_of === saved.asOf && context.centerLevel === saved.centerLevel && (context.structureScope||'base30m')===(saved.structureScope||'base30m') && context.snapshot?.input_sha256 === saved.inputSha;
  }
  return Object.freeze({KEY, emptyState, validateState, topicFor, search, chapter, captureReturn, returnMatches});
});
