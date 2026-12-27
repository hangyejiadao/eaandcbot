(function () {
  'use strict';
  // Presentation only. None of these values are fed back into engine inputs.
  const DEFAULTS = Object.freeze({precision: 1, detail: 'professional', paneRatios: Object.freeze({price: .68, volume: .12, macd: .20})});
  const own = (value, key, fallback) => Object.hasOwn(value, key) ? value[key] : fallback;
  const finite = value => typeof value === 'number' && Number.isFinite(value);
  function object(value, keys, label) {
    if (!value || typeof value !== 'object' || Array.isArray(value) || Object.keys(value).some(key => !keys.includes(key))) throw new TypeError(label + '格式或字段无效。');
    return value;
  }
  function precision(value) {
    if (value !== 'auto' && (!Number.isInteger(value) || value < 0 || value > 8)) throw new RangeError('价格显示精度须为自动或0—8位小数。');
    return value;
  }
  function normalizePaneRatios(value = {}, base = DEFAULTS.paneRatios) {
    object(value, ['price', 'volume', 'macd'], '图表面板比例');
    const result = {};
    for (const key of ['price', 'volume', 'macd']) {
      const ratio = own(value, key, base[key]);
      if (!finite(ratio) || ratio <= 0 || ratio > 1e6) throw new RangeError('图表面板比例须为不大于1000000的正数。');
      result[key] = ratio;
    }
    const total = result.price + result.volume + result.macd;
    for (const key of Object.keys(result)) result[key] /= total;
    return result;
  }
  function normalize(value = {}, base = DEFAULTS) {
    object(value, ['precision', 'paneRatios', 'detail'], '图表显示设置');
    const detail = own(value, 'detail', base.detail);
    if (!['simple', 'professional'].includes(detail)) throw new RangeError('图表详情模式无效。');
    return {precision: precision(own(value, 'precision', base.precision)), paneRatios: normalizePaneRatios(own(value, 'paneRatios', {}), base.paneRatios), detail};
  }
  function priceSpec(input = [], settings = {}, metadata = {}) {
    const requested = precision(typeof settings === 'number' || settings === 'auto' ? settings : settings?.precision ?? DEFAULTS.precision);
    const places = requested === 'auto' ? 1 : requested;
    const minMove = 10 ** -places;
    return {precision: places, minMove, pricescale: 10 ** places, minmov: 1, source: requested === 'auto' ? 'default_display' : 'explicit_display'};
  }
  function formatPrice(value, specOrMetadata, settings) {
    if (!finite(value)) return '—';
    const spec = specOrMetadata && typeof specOrMetadata === 'object' && Number.isInteger(specOrMetadata.precision) ? specOrMetadata : priceSpec(specOrMetadata || [], settings || (typeof specOrMetadata === 'number' || specOrMetadata === 'auto' ? specOrMetadata : {}));
    const places = precision(spec.precision);
    // toFixed is the same decimal formatting used by the chart series. Avoid
    // displaying a negative zero after a small negative price difference.
    const result = value.toFixed(places);
    return /^-0(?:\.0+)?$/.test(result) ? result.slice(1) : result;
  }
  function presets(id) {
    const values = [
      {id: 'balanced', name: '均衡观察', settings: normalize()},
      {id: 'focus', name: '主图专注', settings: normalize({paneRatios: {price: .8, volume: .08, macd: .12}, detail: 'simple'})},
      {id: 'review', name: '力度复核', settings: normalize({paneRatios: {price: .55, volume: .15, macd: .3}})}
    ];
    if (id === undefined) return values;
    const found = values.find(value => value.id === id);
    if (!found) throw new RangeError('显示方案不存在。');
    return found.settings;
  }
  const api = Object.freeze({DEFAULTS, normalize, priceSpec, formatPrice, normalizePaneRatios, presets});
  if (typeof module === 'object' && module.exports) module.exports = api;
  if (typeof window !== 'undefined') window.ChanDisplay = api;
})();
