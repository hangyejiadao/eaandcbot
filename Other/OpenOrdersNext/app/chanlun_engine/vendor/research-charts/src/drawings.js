/** Independent logical-coordinate drawing engine. No TradingView commercial code. */
const EPSILON = 1e-9;
const MAX_ANCHORS = 2048;
// Observed CL v33.0.0 API defaults, not executable vendor code.
const FIB_LEVELS = [0, 0.236, 0.382, 0.5, 0.618, 0.786, 1, 1.618, 2.618, 3.618, 4.236];
const TIME_LEVELS = [0, 1, 2, 3, 5, 8, 13, 21, 34, 55, 89];
const TREND_TIME_LEVELS = [0, 0.382, 0.618, 1, 1.382, 1.618, 2, 2.382, 2.618, 3];
const FAN_LEVELS = [0, 0.25, 0.382, 0.5, 0.618, 0.75, 1];
const RADIAL_LEVELS = [0.236, 0.382, 0.5, 0.618, 0.786, 1, 1.618, 2.618, 3.618, 4.236, 4.618];
const WEDGE_LEVELS = [0.236, 0.382, 0.5, 0.618, 0.786, 1];
const GANN_LEVELS = [0.125, 0.25, 1 / 3, 0.5, 1, 2, 3, 4, 8];
const VALUE_AREA_SOURCE = 'https://www.tradingview.com/support/solutions/43000502040-volume-profile-indicators-basic-concepts/';
/** These are local source-snapshot identifiers, not TradingView product release numbers. */
export const VALUE_AREA_ALGORITHM_VERSIONS = Object.freeze({
  documented_no_overshoot: 'tradingview-help-43000502040@2026-10-14',
  include_to_target: 'independent-include-to-target@1',
});
const OFFICIAL_ID_OVERRIDES = Object.freeze({
  trend_line: 'drawing.trendline', cross_line: 'drawing.crossline',
  fib_extension: 'drawing.trend-based-fib-extension',
  head_shoulders: 'drawing.head-and-shoulders',
  elliott_impulse: 'drawing.elliot-impulse-wave-12345',
  elliott_correction: 'drawing.elliot-correction-wave-abc',
  elliott_triangle: 'drawing.elliot-triangle-wave-abcde',
  elliott_double_combo: 'drawing.elliot-double-combo-wave-wxy',
  elliott_triple_combo: 'drawing.elliot-triple-combo-wave-wxyxz',
  forecast: 'drawing.position-forecast', date_price_range: 'drawing.date-and-price-range',
  icon: 'drawing_asset_family.icons', sticker: 'drawing_asset_family.stickers', emoji: 'drawing_asset_family.emojis',
  anchored_text: null,
});
const definition = (id, name, group, points, extra = {}) => Object.freeze({
  id, name, group, points,
  officialIds: Object.freeze(id === 'anchored_text' ? [] : [OFFICIAL_ID_OVERRIDES[id] ?? `drawing.${id.replaceAll('_', '-')}`]),
  equivalenceStatus: 'NOT_RUN', pointCountEvidence: 'LOCAL_CONTRACT', ...extra,
});

/** Only independently implemented geometry is registered here. */
export const DRAWING_TOOLS = Object.freeze([
  definition('trend_line', '趋势线', 'lines', 2),
  definition('extended_line', '延长线', 'lines', 2),
  definition('ray', '射线', 'lines', 2),
  definition('info_line', '信息线', 'lines', 2),
  definition('trend_angle', '趋势角', 'lines', 2),
  definition('horizontal_line', '水平线', 'lines', 1),
  definition('horizontal_ray', '水平射线', 'lines', 1),
  definition('vertical_line', '垂直线', 'lines', 1),
  definition('cross_line', '十字线', 'lines', 1),
  definition('arrow', '箭头', 'lines', 2),
  definition('parallel_channel', '平行通道', 'channels', 3),
  definition('regression_trend', '回归通道', 'channels', 2, { requiresData: 'bars' }),
  definition('flat_top_bottom', '平顶/平底', 'channels', 3),
  definition('disjoint_channel', '不相交通道', 'channels', 3, { legacyPointCounts: Object.freeze([4]), pointCountEvidence: 'OBSERVED_API_AND_SHIPPED_RENDERER' }),
  definition('anchored_vwap', '锚定 VWAP', 'channels', 1, { requiresData: 'bars_with_volume' }),
  definition('pitchfork', '安德鲁斯分叉线', 'pitchfork', 3),
  definition('schiff_pitchfork', 'Schiff 分叉线', 'pitchfork', 3),
  definition('modified_schiff_pitchfork', '改良 Schiff 分叉线', 'pitchfork', 3),
  definition('inside_pitchfork', '内部分叉线', 'pitchfork', 3),
  definition('pitchfan', '分叉扇', 'pitchfork', 3),
  definition('fib_retracement', 'Fibonacci 回撤', 'fibonacci', 2),
  definition('fib_extension', '基于趋势的 Fibonacci 扩展', 'fibonacci', 3),
  definition('fib_channel', 'Fibonacci 通道', 'fibonacci', 3),
  definition('fib_time_zone', 'Fibonacci 时间区间', 'fibonacci', 2),
  definition('trend_based_fib_time', '基于趋势的 Fibonacci 时间', 'fibonacci', 3),
  definition('fib_speed_resistance_fan', 'Fibonacci 速度阻力扇', 'fibonacci', 2),
  definition('fib_speed_resistance_arcs', 'Fibonacci 速度阻力弧', 'fibonacci', 2),
  definition('fib_circles', 'Fibonacci 圆', 'fibonacci', 2),
  definition('fib_spiral', 'Fibonacci 螺旋', 'fibonacci', 2),
  definition('fib_wedge', 'Fibonacci 楔形', 'fibonacci', 3),
  definition('gann_box', 'Gann 方框', 'gann', 2),
  definition('gann_square_fixed', '固定 Gann 方形', 'gann', 2),
  definition('gann_square', 'Gann 方形', 'gann', 2),
  definition('gann_fan', 'Gann 扇', 'gann', 2),
  definition('rectangle', '矩形', 'shapes', 2),
  definition('rotated_rectangle', '旋转矩形', 'shapes', 3),
  definition('triangle', '三角形', 'shapes', 3),
  definition('ellipse', '椭圆', 'shapes', 3, { legacyPointCounts: Object.freeze([2]), pointCountEvidence: 'OBSERVED_API_AND_SHIPPED_RENDERER', referenceEvidenceId: 'ev_47a70bda5b8c01936db247aceaf149ae2e5f66a6b2db26f4710f74be6ce6b2ee' }),
  definition('circle', '圆', 'shapes', 2),
  definition('arc', '圆弧', 'shapes', 3),
  definition('curve', '曲线', 'shapes', 3),
  definition('double_curve', '双曲线', 'shapes', 4),
  definition('polyline', '折线', 'shapes', null, { minPoints: 2, maxPoints: MAX_ANCHORS }),
  definition('path', '路径', 'shapes', null, { minPoints: 2, maxPoints: MAX_ANCHORS }),
  definition('brush', '画笔', 'shapes', null, { minPoints: 2, maxPoints: MAX_ANCHORS }),
  definition('highlighter', '荧光笔', 'shapes', null, { minPoints: 2, maxPoints: MAX_ANCHORS }),
  definition('text', '文字', 'annotations', 1),
  definition('anchored_text', '固定文字', 'annotations', 1),
  definition('note', '便签', 'annotations', 1),
  definition('anchored_note', '固定便签', 'annotations', 1),
  definition('signpost', '路标', 'annotations', 1),
  definition('comment', '本地评论标注', 'annotations', 1, { scopeNote: 'local_annotation_only' }),
  definition('callout', '气泡标注', 'annotations', 2),
  definition('price_label', '价格标签', 'annotations', 1),
  definition('price_note', '价格备注', 'annotations', 2),
  definition('arrow_marker', '箭头标记', 'annotations', 2, { legacyPointCounts: Object.freeze([1]), pointCountEvidence: 'OBSERVED_API_AND_SHIPPED_RENDERER' }),
  definition('arrow_mark_up', '向上箭头', 'annotations', 1),
  definition('arrow_mark_down', '向下箭头', 'annotations', 1),
  definition('arrow_mark_left', '向左箭头', 'annotations', 1),
  definition('arrow_mark_right', '向右箭头', 'annotations', 1),
  definition('flag_mark', '旗标', 'annotations', 1),
  definition('icon', '图标', 'assets', 1, { family: true }),
  definition('sticker', '贴纸', 'assets', 1, { family: true }),
  definition('emoji', '表情', 'assets', 1, { family: true }),
  definition('elliott_impulse', 'Elliott 推动浪 (12345)', 'elliott', 6),
  definition('elliott_correction', 'Elliott 调整浪 (ABC)', 'elliott', 4),
  definition('elliott_triangle', 'Elliott 三角浪 (ABCDE)', 'elliott', 6),
  definition('elliott_double_combo', 'Elliott 双重组合浪 (WXY)', 'elliott', 4),
  definition('elliott_triple_combo', 'Elliott 三重组合浪 (WXYXZ)', 'elliott', 6),
  definition('cyclic_lines', '周期线', 'cycles', 2),
  definition('time_cycles', '时间周期', 'cycles', 2),
  definition('sine_line', '正弦线', 'cycles', 2, { legacyPointCounts: Object.freeze([3]), pointCountEvidence: 'OBSERVED_API_AND_SHIPPED_RENDERER' }),
  definition('xabcd_pattern', 'XABCD 形态', 'patterns', 5),
  definition('cypher_pattern', 'Cypher 形态', 'patterns', 5),
  definition('abcd_pattern', 'ABCD 形态', 'patterns', 4),
  definition('triangle_pattern', '三角形态', 'patterns', 4),
  definition('three_drives_pattern', '三驱动形态', 'patterns', 7),
  definition('head_shoulders', '头肩形态', 'patterns', 7),
  definition('long_position', '多头仓位测量', 'measurement', 3),
  definition('short_position', '空头仓位测量', 'measurement', 3),
  definition('forecast', '预测', 'measurement', 2),
  definition('date_range', '时间范围', 'measurement', 2),
  definition('price_range', '价格范围', 'measurement', 2),
  definition('date_price_range', '时间与价格范围', 'measurement', 2),
  definition('bars_pattern', 'K 线形态片段', 'measurement', 2, { legacyPointCounts: Object.freeze([3]), pointCountEvidence: 'OBSERVED_API_AND_SHIPPED_RENDERER', requiresData: 'bars', scopeNote: 'frozen_source_template_and_target_endpoints' }),
  definition('ghost_feed', '未来 K 线模板', 'measurement', 2, { requiresData: 'explicit_future_bars' }),
  definition('sector', '扇形', 'measurement', 3, { pointCountEvidence: 'OBSERVED_API_AND_SHIPPED_RENDERER', apiToolIdentifier: 'projection', referenceEvidenceId: 'ev_2dfd39427ca0b0e0edd910071d77c15a6e0b1f8a9d60bb373174d93fcde6cb6d' }),
  definition('fixed_range_volume_profile', '固定范围成交量分布', 'measurement', 2, { requiresData: 'trades', scopeNote: 'trade_price_bins_no_OHLC_inference' }),
]);

const TOOL_MAP = new Map(DRAWING_TOOLS.map(tool => [tool.id, tool]));
const ALIASES = Object.freeze({
  trendline: 'trend_line', line: 'trend_line', fib: 'fib_retracement',
  trend_based_fib_extension: 'fib_extension', crossline: 'cross_line',
  fib_timezone: 'fib_time_zone', fib_fan: 'fib_speed_resistance_fan',
  fib_arcs: 'fib_speed_resistance_arcs', elliott_impulse_wave: 'elliott_impulse',
  elliott_correction_wave: 'elliott_correction',
});

export class DrawingValidationError extends TypeError {
  constructor(message) { super(message); this.name = 'DrawingValidationError'; }
}
export class DrawingLockedError extends Error {
  constructor(id) { super(`Drawing ${id} is locked; unlock it before changing anchors`); this.name = 'DrawingLockedError'; }
}

const fail = message => { throw new DrawingValidationError(message); };
const object = value => value !== null && typeof value === 'object' && !Array.isArray(value)
  && (Object.getPrototypeOf(value) === Object.prototype || Object.getPrototypeOf(value) === null);
const finite = value => typeof value === 'number' && Number.isFinite(value);
const clone = value => JSON.parse(JSON.stringify(value));
const checkKeys = (value, keys, path) => {
  for (const key of Object.keys(value)) if (!keys.includes(key)) fail(`${path}.${key}: unknown field`);
};
function checkText(value, path, max = 8192) {
  if (typeof value !== 'string' || value.length > max) fail(`${path}: expected a string of at most ${max} characters`);
  return value;
}
function checkAnchors(anchors, tool, path = 'anchors') {
  if (!Array.isArray(anchors)) fail(`${path}: expected an array`);
  const min = tool.points ?? tool.minPoints;
  const max = tool.points ?? tool.maxPoints;
  if ((anchors.length < min || anchors.length > max) && !tool.legacyPointCounts?.includes(anchors.length)) fail(`${path}: ${tool.id} requires ${min === max ? min : `${min}..${max}`} points${tool.legacyPointCounts ? ` (legacy counts ${tool.legacyPointCounts.join(', ')} also accepted)` : ''}`);
  return anchors.map((anchor, index) => {
    const name = `${path}[${index}]`;
    if (!object(anchor)) fail(`${name}: expected {time, price}`);
    checkKeys(anchor, ['time', 'price'], name);
    if (!finite(anchor.time) || Math.abs(anchor.time) >= 1e11) fail(`${name}.time: expected finite UTC seconds, not milliseconds`);
    if (!finite(anchor.price)) fail(`${name}.price: expected a finite number`);
    return { time: anchor.time, price: anchor.price };
  });
}

function checkStyle(input = {}) {
  if (!object(input)) fail('style: expected an object');
  checkKeys(input, ['stroke', 'color', 'lineWidth', 'lineStyle', 'fill', 'opacity', 'fontSize', 'fontFamily', 'bold', 'italic'], 'style');
  const style = { stroke: '#cc2936', color: '#cc2936', lineWidth: 2, lineStyle: 'solid', fill: 'none', opacity: 1, fontSize: 12, ...input };
  if (input.stroke !== undefined && input.color === undefined) style.color = input.stroke;
  if (input.color !== undefined && input.stroke === undefined) style.stroke = input.color;
  for (const field of ['stroke', 'color', 'fill']) checkText(style[field], `style.${field}`, 256);
  if (!['solid', 'dashed', 'dotted'].includes(style.lineStyle)) fail('style.lineStyle: expected solid, dashed or dotted');
  if (!finite(style.lineWidth) || style.lineWidth <= 0 || style.lineWidth > 64) fail('style.lineWidth: expected 0 < width <= 64');
  if (!finite(style.opacity) || style.opacity < 0 || style.opacity > 1) fail('style.opacity: expected 0..1');
  if (!finite(style.fontSize) || style.fontSize < 6 || style.fontSize > 128) fail('style.fontSize: expected 6..128');
  if (style.fontFamily !== undefined) checkText(style.fontFamily, 'style.fontFamily', 256);
  for (const field of ['bold', 'italic']) if (style[field] !== undefined && typeof style[field] !== 'boolean') fail(`style.${field}: expected boolean`);
  return style;
}

const COMMON_PARAMETERS = ['extendLeft', 'extendRight', 'showLabels'];
function parameterKeys(type) {
  const keys = [...COMMON_PARAMETERS];
  if (type.startsWith('fib_') || type === 'trend_based_fib_time' || type.includes('pitchfork') || type === 'pitchfan' || type.startsWith('gann_')) keys.push('levels');
  if (type.startsWith('fib_') || type === 'trend_based_fib_time') keys.push('coeffsAsPercents');
  if (type === 'fib_retracement' || type === 'fib_extension') keys.push('priceLabels');
  if (type === 'fib_speed_resistance_arcs' || type === 'fib_wedge') keys.push('fullCircle');
  if (type === 'fib_spiral' || type === 'fib_wedge') keys.push('clockwise');
  if (type === 'fib_spiral') keys.push('turns');
  if (type === 'fib_speed_resistance_fan') keys.push('includeTimeRays');
  if (type === 'gann_fan' || type === 'gann_square_fixed' || type === 'trend_angle') keys.push('timeUnit', 'priceUnit');
  if (type === 'parallel_channel') keys.push('showMedian');
  if (type === 'disjoint_channel') keys.push('fillBackground');
  if (type === 'anchored_text' || type === 'anchored_note') keys.push('position');
  if (['text', 'note', 'anchored_text', 'anchored_note', 'callout', 'price_note', 'signpost', 'comment'].includes(type)) keys.push('text', 'offsetX', 'offsetY');
  if (['icon', 'sticker', 'emoji'].includes(type)) keys.push('symbol');
  if (type === 'arrow_marker') keys.push('angle', 'text');
  if (type.startsWith('elliott_')) keys.push('degree');
  if (type === 'long_position' || type === 'short_position') keys.push('quantity', 'riskAmount', 'accountSize');
  if (type === 'date_range' || type === 'date_price_range' || type === 'info_line') keys.push('barSeconds');
  if (['regression_trend', 'anchored_vwap', 'bars_pattern', 'ghost_feed'].includes(type)) keys.push('bars');
  if (type === 'regression_trend' || type === 'anchored_vwap') keys.push('source');
  if (type === 'regression_trend') keys.push('sigma');
  if (type === 'anchored_vwap') keys.push('levels');
  if (type === 'bars_pattern') keys.push('invert', 'reverse', 'priceScale', 'mode', 'mirrored', 'flipped');
  if (type === 'ghost_feed') keys.push('invert');
  if (type === 'cyclic_lines' || type === 'time_cycles') keys.push('cycles');
  if (type === 'sine_line') keys.push('periods');
  if (type === 'sector') keys.push('clockwise', 'fillBackground', 'color1', 'color2', 'transparency');
  if (type === 'ellipse') keys.push('rotation');
  if (type === 'gann_square_fixed') keys.push('divisions');
  if (type === 'fixed_range_volume_profile') keys.push('trades', 'rows', 'valueArea', 'width', 'valueAreaMethod', 'algorithmVersion', 'pocTie');
  return keys;
}

function checkParameters(input = {}, type) {
  if (!object(input)) fail('parameters: expected an object');
  checkKeys(input, parameterKeys(type), 'parameters');
  const parameters = { showLabels: true, ...input };
  for (const key of ['extendLeft', 'extendRight', 'showLabels', 'showMedian', 'priceLabels', 'fullCircle', 'clockwise', 'includeTimeRays', 'invert', 'reverse', 'coeffsAsPercents', 'fillBackground', 'mirrored', 'flipped']) {
    if (parameters[key] !== undefined && typeof parameters[key] !== 'boolean') fail(`parameters.${key}: expected boolean`);
  }
  if (parameters.levels !== undefined) {
    if (!Array.isArray(parameters.levels) || parameters.levels.length === 0 || parameters.levels.length > 64
      || parameters.levels.some(level => !finite(level) || Math.abs(level) > 1000)) fail('parameters.levels: expected 1..64 finite ratios between -1000 and 1000');
    if (new Set(parameters.levels).size !== parameters.levels.length) fail('parameters.levels: duplicate levels');
    if (type === 'gann_fan' && parameters.levels.some(level => level <= 0)) fail('parameters.levels: Gann fan ratios must be positive');
    parameters.levels = [...parameters.levels];
  }
  for (const key of ['timeUnit', 'priceUnit', 'quantity', 'riskAmount', 'accountSize', 'barSeconds']) {
    if (parameters[key] !== undefined && (!finite(parameters[key]) || parameters[key] <= 0)) fail(`parameters.${key}: expected a positive finite number`);
  }
  for (const key of ['offsetX', 'offsetY', 'angle', 'rotation']) if (parameters[key] !== undefined && !finite(parameters[key])) fail(`parameters.${key}: expected a finite number`);
  if (parameters.rotation !== undefined) parameters.rotation %= 360;
  if (parameters.turns !== undefined && (!finite(parameters.turns) || parameters.turns <= 0 || parameters.turns > 12)) fail('parameters.turns: expected 0 < turns <= 12');
  for (const key of ['text', 'symbol']) if (parameters[key] !== undefined) checkText(parameters[key], `parameters.${key}`);
  for (const key of ['color1', 'color2']) if (parameters[key] !== undefined) checkText(parameters[key], `parameters.${key}`, 256);
  if (parameters.transparency !== undefined && (!finite(parameters.transparency) || parameters.transparency < 0 || parameters.transparency > 100)) fail('parameters.transparency: expected 0..100');
  if (parameters.position !== undefined) {
    const position = parameters.position;
    if (!object(position)) fail('parameters.position: expected {x, y} viewport fractions');
    checkKeys(position, ['x', 'y'], 'parameters.position');
    if (![position.x, position.y].every(value => finite(value) && value >= 0 && value <= 1)) fail('parameters.position: x and y must be viewport fractions 0..1');
    parameters.position = { x: position.x, y: position.y };
  }
  if (parameters.degree !== undefined && !['grand_supercycle', 'supercycle', 'cycle', 'primary', 'intermediate', 'minor', 'minute', 'minuette', 'subminuette'].includes(parameters.degree)) fail('parameters.degree: unknown Elliott wave degree');
  if (parameters.source !== undefined && !['open', 'high', 'low', 'close', 'hl2', 'hlc3', 'ohlc4'].includes(parameters.source)) fail('parameters.source: expected open/high/low/close/hl2/hlc3/ohlc4');
  if (parameters.bars !== undefined) parameters.bars = checkBars(parameters.bars, 'parameters.bars');
  if (parameters.mode !== undefined && (!Number.isInteger(parameters.mode) || parameters.mode < 0 || parameters.mode > 6)) fail('parameters.mode: expected Bars pattern mode 0..6');
  if (parameters.trades !== undefined) parameters.trades = checkTrades(parameters.trades);
  for (const [key, max] of [['cycles', 512], ['rows', 200], ['divisions', 32], ['periods', 64]]) if (parameters[key] !== undefined && (!Number.isInteger(parameters[key]) || parameters[key] < 1 || parameters[key] > max)) fail(`parameters.${key}: expected integer 1..${max}`);
  for (const [key, max] of [['priceScale', 1000], ['width', 2000]]) if (parameters[key] !== undefined && (!finite(parameters[key]) || parameters[key] <= 0 || parameters[key] > max)) fail(`parameters.${key}: expected 0 < value <= ${max}`);
  if (parameters.sigma !== undefined && (!finite(parameters.sigma) || parameters.sigma < 0 || parameters.sigma > 10)) fail('parameters.sigma: expected 0..10');
  if (parameters.valueArea !== undefined && (!finite(parameters.valueArea) || parameters.valueArea <= 0 || parameters.valueArea > 1)) fail('parameters.valueArea: expected 0 < fraction <= 1');
  if (type === 'fixed_range_volume_profile') {
    const method = parameters.valueAreaMethod ?? 'documented_no_overshoot';
    if (!Object.hasOwn(VALUE_AREA_ALGORITHM_VERSIONS, method)) fail('parameters.valueAreaMethod: expected documented_no_overshoot/include_to_target');
    const algorithmVersion = parameters.algorithmVersion ?? VALUE_AREA_ALGORITHM_VERSIONS[method];
    if (algorithmVersion !== VALUE_AREA_ALGORITHM_VERSIONS[method]) fail(`parameters.algorithmVersion: unsupported version for ${method}`);
    const pocTie = parameters.pocTie ?? 'lower';
    if (!['lower', 'higher'].includes(pocTie)) fail('parameters.pocTie: expected lower/higher (a declared local convention)');
    parameters.valueAreaMethod = method;
    parameters.algorithmVersion = algorithmVersion;
    parameters.pocTie = pocTie;
  }
  return parameters;
}

function checkBars(input, path = 'bars') {
  if (!Array.isArray(input) || input.length > 100000) fail(`${path}: expected an array of at most 100000 OHLCV bars`);
  let previous = -Infinity;
  return input.map((bar, index) => {
    const name = `${path}[${index}]`;
    if (!object(bar)) fail(`${name}: expected an OHLCV bar`);
    checkKeys(bar, ['time', 'open', 'high', 'low', 'close', 'volume'], name);
    if (!finite(bar.time) || Math.abs(bar.time) >= 1e11 || bar.time <= previous) fail(`${name}.time: expected strictly increasing UTC seconds`);
    if (!['open', 'high', 'low', 'close'].every(key => finite(bar[key]))) fail(`${name}: OHLC must be finite numbers`);
    if (bar.high < Math.max(bar.open, bar.close, bar.low) || bar.low > Math.min(bar.open, bar.close, bar.high)) fail(`${name}: inconsistent OHLC range`);
    if (bar.volume !== undefined && (!finite(bar.volume) || bar.volume < 0)) fail(`${name}.volume: expected a nonnegative finite number, or missing`);
    previous = bar.time;
    return { ...bar };
  });
}

function checkTrades(input) {
  if (!Array.isArray(input) || input.length > 100000) fail('parameters.trades: expected an array of at most 100000 trades');
  return input.map((trade, index) => {
    const path = `parameters.trades[${index}]`;
    if (!object(trade)) fail(`${path}: expected {time,price,volume,side?}`);
    checkKeys(trade, ['time', 'price', 'volume', 'side'], path);
    if (!finite(trade.time) || Math.abs(trade.time) >= 1e11 || !finite(trade.price) || !finite(trade.volume) || trade.volume < 0) fail(`${path}: expected finite UTC seconds, price, and nonnegative volume`);
    if (trade.side !== undefined && !['buy', 'sell', 'unknown'].includes(trade.side)) fail(`${path}.side: expected buy/sell/unknown or missing`);
    return { ...trade };
  });
}

const barPrice = (bar, source) => source === 'hl2' ? (bar.high + bar.low) / 2
  : source === 'hlc3' ? (bar.high + bar.low + bar.close) / 3
    : source === 'ohlc4' ? (bar.open + bar.high + bar.low + bar.close) / 4 : bar[source];

function barsPatternTemplate(bars, parameters) {
  const mode = parameters.mode ?? 0;
  const min = Math.min(...bars.map(bar => bar.low));
  const max = Math.max(...bars.map(bar => bar.high));
  const reflectionCenter = min / 2 + max / 2;
  const transform = value => parameters.mirrored ? reflectionCenter - (value - reflectionCenter) : value;
  const template = (parameters.flipped ? [...bars].reverse() : bars).map(bar => ({
    ...bar, open: transform(bar.open), high: transform(bar.high), low: transform(bar.low), close: transform(bar.close),
  }));
  // Field identity is retained during reflection, even when the raw high becomes lower.
  const linePrice = bar => mode === 6 ? (bar.high + bar.low) / 2 : bar[mode === 3 ? 'open' : mode === 4 ? 'high' : mode === 5 ? 'low' : 'close'];
  const firstPrice = mode === 0 ? template[0][parameters.flipped ? 'low' : 'high']
    : mode === 2 ? template[0][parameters.flipped ? 'close' : 'open'] : linePrice(template[0]);
  const lastPrice = mode === 0 ? template.at(-1)[parameters.flipped ? 'high' : 'low']
    : mode === 2 ? template.at(-1)[parameters.flipped ? 'open' : 'close'] : linePrice(template.at(-1));
  return { template, firstPrice, lastPrice, linePrice, mode, reflectionCenter };
}

/** Capture a selected source interval once; subsequent edits must keep this frozen snapshot. */
export function captureBarsPattern(anchors, inputBars, options = {}) {
  const points = checkAnchors(anchors, TOOL_MAP.get('bars_pattern'));
  if (points.length !== 2) fail('Bars pattern capture requires two selection points');
  if (!object(options)) fail('Bars pattern capture options must be an object');
  checkKeys(options, ['priceToY', 'yToPrice', 'height', 'mode'], 'Bars pattern capture options');
  const mode = checkParameters({ mode: options.mode ?? 0 }, 'bars_pattern').mode;
  const range = [...points].sort((a, b) => a.time - b.time);
  const bars = checkBars(inputBars).filter(bar => bar.time >= range[0].time && bar.time <= range[1].time);
  if (bars.length < 2) fail('Bars pattern capture requires at least two source bars in the selected interval');
  const mapped = options.priceToY !== undefined || options.yToPrice !== undefined || options.height !== undefined;
  let price = range[0].price;
  if (mapped) {
    if (typeof options.priceToY !== 'function' || typeof options.yToPrice !== 'function' || !finite(options.height) || options.height <= 0) fail('Bars pattern capture requires priceToY, yToPrice and positive height together');
    const sourcePrice = mode === 0 ? bars[0].high : bars[0].close;
    const y = options.priceToY(sourcePrice);
    if (!finite(y)) fail('Bars pattern capture source price cannot be mapped');
    price = options.yToPrice(y - options.height * 0.05);
    if (!finite(price)) fail('Bars pattern capture offset cannot be mapped to a price');
  }
  const reference = barsPatternTemplate(bars, { mode });
  return { anchors: [{ time: bars[0].time, price }, { time: bars.at(-1).time, price: price + reference.lastPrice - reference.firstPrice }], parameters: { bars, mode, mirrored: false, flipped: false } };
}

/** Return one atomic anchor/parameter patch for canonical mirror, flip or mode changes. */
export function barsPatternPropertyPatch(input, changes, coordinate = {}) {
  const drawing = validateDrawing(input);
  if (drawing.type !== 'bars_pattern' || drawing.anchors.length !== 2 || (drawing.parameters.bars?.length ?? 0) < 2) fail('Bars pattern property edits require a canonical two-point drawing with a frozen template');
  if (!object(changes)) fail('Bars pattern property changes must be an object');
  checkKeys(changes, ['mode', 'mirrored', 'flipped'], 'Bars pattern property changes');
  const parameters = checkParameters({ ...drawing.parameters, ...changes }, 'bars_pattern');
  const anchors = clone(drawing.anchors);
  const mirrorChanged = !!drawing.parameters.mirrored !== !!parameters.mirrored;
  const flipChanged = !!drawing.parameters.flipped !== !!parameters.flipped;
  if (mirrorChanged !== flipChanged) [anchors[0].price, anchors[1].price] = [anchors[1].price, anchors[0].price];
  if ((parameters.mode ?? 0) !== (drawing.parameters.mode ?? 0)) {
    if (!coordinate || typeof coordinate !== 'object') fail('Bars pattern mode coordinate must be an object');
    if ((coordinate.priceToY === undefined) !== (coordinate.yToPrice === undefined)) fail('Bars pattern mode changes require priceToY and yToPrice together');
    const priceToY = coordinate.priceToY ?? (price => price);
    const yToPrice = coordinate.yToPrice ?? (y => y);
    if (typeof priceToY !== 'function' || typeof yToPrice !== 'function') fail('Bars pattern property coordinate requires priceToY and yToPrice');
    const oldReference = barsPatternTemplate(parameters.bars, drawing.parameters);
    const nextReference = barsPatternTemplate(parameters.bars, parameters);
    const ys = [oldReference.firstPrice, oldReference.lastPrice, nextReference.firstPrice, nextReference.lastPrice, drawing.anchors[0].price, drawing.anchors[1].price, anchors[0].price].map(priceToY);
    if (!ys.every(finite)) fail('Bars pattern mode source or endpoint cannot be mapped');
    const oldDifference = ys[1] - ys[0];
    const anchorDifference = ys[5] - ys[4];
    const multiplier = oldDifference === 0 ? 1 : Number((anchorDifference / oldDifference).toFixed(8));
    anchors[1].price = yToPrice(ys[6] + multiplier * (ys[3] - ys[2]));
    if (!finite(anchors[1].price)) fail('Bars pattern mode endpoint cannot be mapped');
  }
  return { anchors, parameters };
}

let sequence = 0;
/** Validate and create one versioned object; anchors always use logical coordinates. */
export function createDrawing(type, anchors, options = {}) {
  type = ALIASES[type] ?? type;
  const tool = TOOL_MAP.get(type);
  if (!tool) fail(`type: unsupported drawing ${String(type)}`);
  if (!object(options)) fail('options: expected an object');
  checkKeys(options, ['id', 'style', 'label', 'locked', 'hidden', 'parameters', 'ownerStudyId'], 'options');
  const id = options.id ?? (globalThis.crypto?.randomUUID?.() ?? `drawing-${Date.now()}-${++sequence}`);
  if (typeof id !== 'string' || !id.length || id.length > 256) fail('id: expected a nonempty string of at most 256 characters');
  for (const key of ['locked', 'hidden']) if (options[key] !== undefined && typeof options[key] !== 'boolean') fail(`${key}: expected boolean`);
  if (options.ownerStudyId !== undefined) checkIdentifier(options.ownerStudyId, 'ownerStudyId');
  const logicalAnchors = checkAnchors(anchors, tool);
  const parameters = checkParameters(options.parameters, type);
  if (type === 'ellipse' && logicalAnchors.length === 3 && parameters.rotation !== undefined && parameters.rotation !== 0) fail('parameters.rotation: canonical three-point ellipse rotation is defined by its major-axis anchors; rotation is a two-point legacy setting');
  if (type === 'arrow_marker' && logicalAnchors.length === 2 && parameters.angle !== undefined && parameters.angle !== 0) fail('parameters.angle: canonical arrow direction is defined by its two endpoints; angle is a one-point legacy setting');
  if (type === 'sine_line' && logicalAnchors.length === 2 && parameters.periods !== undefined) fail('parameters.periods: canonical sine half-period is defined by its two endpoints; periods is a three-point legacy setting');
  if (type === 'bars_pattern') {
    const legacyKeys = ['invert', 'reverse', 'priceScale'];
    const canonicalKeys = ['mode', 'mirrored', 'flipped'];
    const incompatible = (logicalAnchors.length === 2 ? legacyKeys : canonicalKeys).find(key => parameters[key] !== undefined);
    if (incompatible) fail(`parameters.${incompatible}: incompatible with this Bars pattern point layout`);
    if (logicalAnchors.length === 2) Object.assign(parameters, { mode: parameters.mode ?? 0, mirrored: parameters.mirrored ?? false, flipped: parameters.flipped ?? false });
  }
  if (type === 'sector') Object.assign(parameters, { fillBackground: parameters.fillBackground ?? true, color1: parameters.color1 ?? 'rgba(41, 98, 255, 0.2)', color2: parameters.color2 ?? 'rgba(156, 39, 176, 0.2)', transparency: parameters.transparency ?? 80 });
  return {
    version: 1, id, type, anchors: logicalAnchors, style: checkStyle(options.style),
    label: checkText(options.label ?? '', 'label'), locked: options.locked ?? false,
    hidden: options.hidden ?? false, parameters,
    ...(options.ownerStudyId === undefined ? {} : { ownerStudyId: options.ownerStudyId }),
  };
}

function validateDrawing(drawing) {
  if (!object(drawing)) fail('drawing: expected an object');
  checkKeys(drawing, ['version', 'id', 'type', 'anchors', 'style', 'label', 'locked', 'hidden', 'parameters', 'ownerStudyId'], 'drawing');
  if (drawing.version !== 1) fail('drawing.version: expected 1');
  if (typeof drawing.id !== 'string') fail('drawing.id: required');
  return createDrawing(drawing.type, drawing.anchors, {
    id: drawing.id, style: drawing.style, label: drawing.label,
    locked: drawing.locked, hidden: drawing.hidden, parameters: drawing.parameters,
    ownerStudyId: drawing.ownerStudyId,
  });
}

const point = (x, y) => ({ x, y });
const add = (a, b) => point(a.x + b.x, a.y + b.y);
const subtract = (a, b) => point(a.x - b.x, a.y - b.y);
const scale = (a, value) => point(a.x * value, a.y * value);
const midpoint = (a, b) => scale(add(a, b), 0.5);
const length = a => Math.hypot(a.x, a.y);
const distance = (a, b) => length(subtract(a, b));
const interpolate = (a, b, t) => add(a, scale(subtract(b, a), t));
const clamp = (value, min, max) => Math.max(min, Math.min(max, value));
const round = (value, digits = 4) => Number(value.toFixed(digits)).toString();
const formatPrice = value => round(value, 6);
const formatTime = time => {
  const date = new Date(time * 1000);
  return Number.isNaN(date.valueOf()) ? `${time} s UTC` : date.toISOString().replace('T', ' ').replace('.000Z', ' UTC');
};

/** Clip finite/infinite lines to the visible viewport, without a magic far-away point. */
function clipLine(a, b, viewport, minT = 0, maxT = 1) {
  const direction = subtract(b, a);
  let lo = minT;
  let hi = maxT;
  for (const [origin, delta, limit] of [[a.x, direction.x, viewport.width], [a.y, direction.y, viewport.height]]) {
    if (Math.abs(delta) < EPSILON) {
      if (origin < 0 || origin > limit) return null;
      continue;
    }
    const t0 = -origin / delta;
    const t1 = (limit - origin) / delta;
    lo = Math.max(lo, Math.min(t0, t1));
    hi = Math.min(hi, Math.max(t0, t1));
    if (lo > hi) return null;
  }
  if (length(direction) < EPSILON) return a.x >= 0 && a.x <= viewport.width && a.y >= 0 && a.y <= viewport.height ? [a, b] : null;
  if (!finite(lo) || !finite(hi)) return null;
  return [interpolate(a, b, lo), interpolate(a, b, hi)];
}

// Independent half-plane clipping, used for the two visible lobes of a crossing channel.
function clipPolygon(points, signedDistance) {
  const result = [];
  if (!points.length) return result;
  let previous = points.at(-1);
  let previousValue = signedDistance(previous);
  for (const current of points) {
    const value = signedDistance(current);
    if ((value >= 0) !== (previousValue >= 0)) result.push(interpolate(previous, current, previousValue / (previousValue - value)));
    if (value >= 0) result.push(current);
    previous = current; previousValue = value;
  }
  return result;
}

function boundsOf(paths, labels, handles) {
  const points = [...handles];
  for (const path of paths) {
    if (path.points) points.push(...path.points);
    if (path.kind === 'rect') points.push(point(path.x, path.y), point(path.x + path.width, path.y + path.height));
    if (path.kind === 'ellipse') {
      const angle = (path.rotation ?? 0) * Math.PI / 180;
      const dx = Math.hypot(path.rx * Math.cos(angle), path.ry * Math.sin(angle));
      const dy = Math.hypot(path.rx * Math.sin(angle), path.ry * Math.cos(angle));
      points.push(point(path.cx - dx, path.cy - dy), point(path.cx + dx, path.cy + dy));
    }
  }
  for (const label of labels) {
    const lines = label.text.split('\n');
    const width = Math.max(...lines.map(line => [...line].length)) * label.fontSize * 0.65;
    points.push(point(label.x, label.y - label.fontSize), point(label.x + width, label.y + (lines.length - 1) * label.fontSize * 1.3));
  }
  if (!points.length) return null;
  const xs = points.map(p => p.x);
  const ys = points.map(p => p.y);
  return { x: Math.min(...xs), y: Math.min(...ys), width: Math.max(...xs) - Math.min(...xs), height: Math.max(...ys) - Math.min(...ys) };
}

/** Render-independent geometry. Paths are SVG-friendly, hit tests use sampled points. */
export function drawingGeometry(input, coordinate, viewport) {
  const drawing = validateDrawing(input);
  if (!coordinate || typeof coordinate.timeToX !== 'function' || typeof coordinate.priceToY !== 'function') fail('coordinate: timeToX and priceToY are required');
  if (!viewport || !finite(viewport.width) || !finite(viewport.height) || viewport.width <= 0 || viewport.height <= 0) fail('viewport: width and height must be positive finite numbers');
  const empty = warnings => ({ paths: [], labels: [], handles: [], bounds: null, warnings });
  if (drawing.hidden) return empty([]);
  const parameters = drawing.parameters;
  const { style, type, anchors } = drawing;
  const toScreen = anchor => point(coordinate.timeToX(anchor.time), coordinate.priceToY(anchor.price));
  const p = anchors.map(toScreen);
  // The third Disjoint control has a price role; its stored time is not a displayed x.
  if (type === 'disjoint_channel' && anchors.length === 3) p[2].x = p[1].x;
  if (type.startsWith('anchored_') && parameters.position) p[0] = point(parameters.position.x * viewport.width, parameters.position.y * viewport.height);
  // Coordinate adapters may return null outside their loaded time range. Never convert null to zero.
  if (p.some(a => !finite(a.x) || !finite(a.y))) return empty(['One or more anchors cannot be mapped by the current coordinate adapter']);
  const paths = [];
  const labels = [];
  const warnings = [];
  let dataStatus = 'READY';
  let metrics = null;
  const handles = p.map((a, index) => ({ ...a, index }));
  const primitive = (kind, fields, overrides = {}) => {
    const shape = { kind, stroke: style.stroke, color: style.color, lineWidth: style.lineWidth, lineStyle: style.lineStyle, opacity: style.opacity, fill: 'none', ...fields, ...overrides };
    paths.push(shape);
    return shape;
  };
  const line = (a, b, overrides = {}, extendLeft = false, extendRight = false) => {
    const points = clipLine(a, b, viewport, extendLeft ? -Infinity : 0, extendRight ? Infinity : 1);
    return points ? primitive('path', { points }, overrides) : null;
  };
  const polyline = (points, overrides = {}) => primitive('path', { points }, overrides);
  const polygon = (points, overrides = {}) => primitive('polygon', { points }, { fill: style.fill, ...overrides });
  const rect = (a, b, overrides = {}) => primitive('rect', { x: Math.min(a.x, b.x), y: Math.min(a.y, b.y), width: Math.abs(b.x - a.x), height: Math.abs(b.y - a.y) }, { fill: style.fill, ...overrides });
  const label = (a, text, overrides = {}) => {
    if (parameters.showLabels && text !== '') labels.push({ x: a.x, y: a.y, text: String(text), fontSize: style.fontSize, color: style.color, opacity: style.opacity, ...overrides });
  };
  const arrow = (a, b, overrides = {}) => {
    const clipped = line(a, b, overrides);
    if (!clipped || distance(a, b) < EPSILON) return;
    const end = clipped.points[1];
    const direction = scale(subtract(b, a), 1 / distance(a, b));
    const size = Math.max(7, style.lineWidth * 3);
    const base = subtract(end, scale(direction, size));
    const normal = point(-direction.y, direction.x);
    polygon([end, add(base, scale(normal, size * 0.45)), subtract(base, scale(normal, size * 0.45))], { ...overrides, fill: overrides.stroke ?? style.stroke });
  };
  const extension = [parameters.extendLeft ?? false, parameters.extendRight ?? false];
  const userText = drawing.label || parameters.text || '';
  const levelText = level => parameters.coeffsAsPercents ? `${round(level * 100, 3)}%` : round(level, 4);
  const valueDifference = () => {
    const change = anchors[1].price - anchors[0].price;
    const percent = Math.abs(anchors[0].price) < EPSILON ? '百分比不可计算（起点为 0）' : `${round(change / Math.abs(anchors[0].price) * 100, 2)}%`;
    return `${change >= 0 ? '+' : ''}${formatPrice(change)} (${percent})`;
  };
  const timeDifference = () => {
    const seconds = anchors[1].time - anchors[0].time;
    const absolute = Math.abs(seconds);
    const duration = absolute >= 86400 ? `${round(seconds / 86400, 2)} 天` : absolute >= 3600 ? `${round(seconds / 3600, 2)} 小时` : `${round(seconds, 2)} 秒`;
    return parameters.barSeconds ? `${duration} / ${round(seconds / parameters.barSeconds, 2)} bars` : duration;
  };
  const dataBars = () => {
    const inputBars = parameters.bars ?? viewport.bars ?? coordinate.bars;
    if (!inputBars) { dataStatus = 'DATA_REQUIRED'; warnings.push(`${type} requires explicit OHLCV bars`); return []; }
    return checkBars(inputBars);
  };
  const drawSeries = (values, overrides = {}) => {
    let part = [];
    const flush = () => { if (part.length > 1) polyline(part, overrides); else if (part.length === 1) primitive('ellipse', { cx: part[0].x, cy: part[0].y, rx: 2, ry: 2 }, { ...overrides, fill: overrides.stroke ?? style.stroke }); part = []; };
    for (const value of values) {
      if (value.price === null) { flush(); continue; }
      const a = toScreen(value);
      if (finite(a.x) && finite(a.y)) part.push(a); else flush();
    }
    flush();
  };
  const drawCandles = bars => {
    for (let index = 0; index < bars.length; index++) {
      const bar = bars[index];
      const x = coordinate.timeToX(bar.time);
      const ys = ['open', 'high', 'low', 'close'].map(key => coordinate.priceToY(bar[key]));
      if (!finite(x) || !ys.every(finite)) { warnings.push('One projected candle is outside the coordinate adapter domain'); continue; }
      const nextTime = bars[index + 1]?.time ?? bar.time + (bar.time - (bars[index - 1]?.time ?? bar.time - 1));
      const nextX = coordinate.timeToX(nextTime);
      const width = finite(nextX) ? clamp(Math.abs(nextX - x) * 0.65, 1, 14) : 6;
      const color = bar.close >= bar.open ? '#16a34a' : '#dc2626';
      line(point(x, ys[1]), point(x, ys[2]), { stroke: color, role: 'projected_wick', time: bar.time });
      if (Math.abs(ys[0] - ys[3]) < EPSILON) line(point(x - width / 2, ys[0]), point(x + width / 2, ys[0]), { stroke: color, role: 'projected_doji', time: bar.time });
      else rect(point(x - width / 2, ys[0]), point(x + width / 2, ys[3]), { stroke: color, fill: color, role: 'projected_body', time: bar.time });
    }
  };

  switch (type) {
    case 'trend_line': case 'extended_line': case 'ray': case 'info_line': case 'trend_angle': {
      const left = type === 'extended_line' || extension[0];
      const right = type === 'extended_line' || type === 'ray' || extension[1];
      line(p[0], p[1], {}, left, right);
      if (type === 'info_line') label(add(midpoint(p[0], p[1]), point(6, -8)), `${valueDifference()}\n${timeDifference()}`);
      if (type === 'trend_angle') {
        const dx = (anchors[1].time - anchors[0].time) / (parameters.timeUnit ?? 1);
        const dy = (anchors[1].price - anchors[0].price) / (parameters.priceUnit ?? 1);
        label(add(p[1], point(6, -6)), `${round(Math.atan2(dy, dx) * 180 / Math.PI, 2)}°`);
        if (!parameters.timeUnit || !parameters.priceUnit) warnings.push('Trend angle defaults to price units per UTC second; set timeUnit and priceUnit for a normalized angle');
      }
      break;
    }
    case 'horizontal_line': line(point(0, p[0].y), point(viewport.width, p[0].y)); label(add(p[0], point(6, -6)), formatPrice(anchors[0].price)); break;
    case 'horizontal_ray': line(p[0], add(p[0], point(1, 0)), {}, false, true); label(add(p[0], point(6, -6)), formatPrice(anchors[0].price)); break;
    case 'vertical_line': line(point(p[0].x, 0), point(p[0].x, viewport.height)); label(point(p[0].x + 6, viewport.height - 8), formatTime(anchors[0].time)); break;
    case 'cross_line': line(point(0, p[0].y), point(viewport.width, p[0].y)); line(point(p[0].x, 0), point(p[0].x, viewport.height)); break;
    case 'arrow': arrow(p[0], p[1]); break;
    case 'parallel_channel': case 'rotated_rectangle': {
      const direction = subtract(p[1], p[0]);
      const size = length(direction);
      if (size < EPSILON) { warnings.push('The first two channel anchors coincide'); break; }
      const normal = point(-direction.y / size, direction.x / size);
      const offset = scale(normal, subtract(p[2], p[0]).x * normal.x + subtract(p[2], p[0]).y * normal.y);
      const a = add(p[0], offset);
      const b = add(p[1], offset);
      if (type === 'rotated_rectangle') polygon([p[0], p[1], b, a]);
      else {
        polygon([p[0], p[1], b, a], { stroke: 'none' });
        line(p[0], p[1], {}, ...extension); line(a, b, {}, ...extension);
        if (parameters.showMedian !== false) line(midpoint(p[0], a), midpoint(p[1], b), { lineStyle: 'dashed', role: 'median' }, ...extension);
      }
      break;
    }
    case 'regression_trend': {
      const bars = dataBars().filter(bar => bar.time >= Math.min(anchors[0].time, anchors[1].time) && bar.time <= Math.max(anchors[0].time, anchors[1].time));
      if (bars.length < 2) { if (dataStatus === 'READY') dataStatus = 'INSUFFICIENT_DATA'; warnings.push('Regression trend requires at least two bars in the selected interval'); break; }
      const source = parameters.source ?? 'close';
      const values = bars.map(bar => barPrice(bar, source));
      const meanX = (bars.length - 1) / 2;
      const meanY = values.reduce((sum, value) => sum + value, 0) / bars.length;
      let covariance = 0;
      let varianceX = 0;
      for (let i = 0; i < values.length; i++) { covariance += (i - meanX) * (values[i] - meanY); varianceX += (i - meanX) ** 2; }
      const slope = covariance / varianceX;
      const intercept = meanY - slope * meanX;
      const fitted = bars.map((bar, index) => ({ time: bar.time, price: intercept + slope * index }));
      const deviation = Math.sqrt(values.reduce((sum, value, index) => sum + (value - fitted[index].price) ** 2, 0) / bars.length);
      const sigma = parameters.sigma ?? 2;
      drawSeries(fitted, { role: 'regression', lineStyle: 'solid' });
      for (const sign of [-1, 1]) drawSeries(fitted.map(value => ({ time: value.time, price: value.price + sign * sigma * deviation })), { role: 'regression_band', sigma: sign * sigma, lineStyle: 'dashed' });
      if (parameters.extendLeft || parameters.extendRight) for (const sign of [-1, 0, 1]) line(toScreen({ time: fitted[0].time, price: fitted[0].price + sign * sigma * deviation }), toScreen({ time: fitted.at(-1).time, price: fitted.at(-1).price + sign * sigma * deviation }), { role: 'regression_extension', lineStyle: sign ? 'dashed' : 'solid' }, ...extension);
      metrics = { source, samples: bars.length, slopePerBar: slope, intercept, residualStdDev: deviation, sigma, values: fitted };
      label(add(toScreen(fitted.at(-1)), point(6, -6)), `OLS n=${bars.length}, σ=${round(deviation, 6)}`);
      break;
    }
    case 'anchored_vwap': {
      const bars = dataBars().filter(bar => bar.time >= anchors[0].time);
      if (!bars.length) { if (dataStatus === 'READY') dataStatus = 'INSUFFICIENT_DATA'; warnings.push('Anchored VWAP has no bars at or after its anchor'); break; }
      if (bars.some(bar => bar.volume === undefined)) { dataStatus = 'MISSING_VOLUME'; warnings.push('Anchored VWAP cannot compute with missing volume; missing values were not filled with zero'); break; }
      const source = parameters.source ?? 'hlc3';
      let volume = 0;
      let weighted = 0;
      let mean = 0;
      let m2 = 0;
      const values = bars.map(bar => {
        const price = barPrice(bar, source);
        const previousVolume = volume;
        volume += bar.volume;
        weighted += price * bar.volume;
        if (volume > 0 && bar.volume > 0) { const delta = price - mean; mean += bar.volume / volume * delta; m2 += bar.volume * delta * (price - mean); }
        const vwap = volume > 0 ? weighted / volume : null;
        return { time: bar.time, price: vwap, stdDev: volume > 0 ? Math.sqrt(Math.max(0, m2 / volume)) : null, cumulativeVolume: volume, addedVolume: volume - previousVolume };
      });
      if (volume <= 0) { dataStatus = 'NO_VOLUME'; warnings.push('Anchored VWAP has zero cumulative volume; result remains undefined'); }
      drawSeries(values, { role: 'anchored_vwap' });
      for (const level of parameters.levels ?? []) for (const sign of [-1, 1]) drawSeries(values.map(value => ({ time: value.time, price: value.price === null ? null : value.price + sign * level * value.stdDev })), { role: 'vwap_band', level: sign * level, lineStyle: 'dashed' });
      metrics = { source, samples: bars.length, cumulativeVolume: volume, values };
      const last = values.at(-1);
      if (last.price !== null) label(add(toScreen(last), point(6, -6)), `VWAP ${formatPrice(last.price)}`);
      break;
    }
    case 'flat_top_bottom': {
      const a = point(p[0].x, p[2].y);
      const b = point(p[1].x, p[2].y);
      polygon([p[0], p[1], b, a], { stroke: 'none' });
      line(p[0], p[1], {}, ...extension); line(a, b, {}, ...extension);
      break;
    }
    case 'disjoint_channel': {
      if (p.length === 4) {
        polygon([p[0], p[1], p[3], p[2]], { stroke: 'none' });
        line(p[0], p[1], {}, ...extension); line(p[2], p[3], {}, ...extension);
        line(midpoint(p[0], p[2]), midpoint(p[1], p[3]), { lineStyle: 'dashed', role: 'median' }, ...extension);
        break;
      }
      const a = p[0]; const b = p[1]; const c = p[2];
      const d = point(a.x, c.y + b.y - a.y);
      handles.splice(0, handles.length, ...[a, b, c, d].map((handle, index) => ({ ...handle, index, editMode: 'disjoint_three_point' })));
      const dx = b.x - a.x;
      if (Math.abs(dx) >= EPSILON && parameters.fillBackground !== false) {
        const slope = (b.y - a.y) / dx;
        const firstY = x => a.y + slope * (x - a.x);
        const secondY = x => d.y - slope * (x - a.x);
        // Clipping each signed region avoids a self-intersecting bow-tie polygon.
        for (const sign of [-1, 1]) {
          let region = [point(0, 0), point(viewport.width, 0), point(viewport.width, viewport.height), point(0, viewport.height)];
          region = clipPolygon(region, value => sign * (value.y - firstY(value.x)));
          region = clipPolygon(region, value => sign * (secondY(value.x) - value.y));
          if (!extension[0]) region = clipPolygon(region, value => (value.x - a.x) * dx);
          if (!extension[1]) region = clipPolygon(region, value => (b.x - value.x) * dx);
          if (region.length > 2) polygon(region, { stroke: 'none', fill: style.fill === 'none' ? style.stroke : style.fill, opacity: style.opacity * 0.16, role: 'channel_fill', hitTest: viewport.isTouch === true });
        }
      }
      line(a, b, { role: 'first_boundary' }, ...extension);
      line(d, c, { role: 'second_boundary' }, ...extension);
      metrics = { controlMode: 'three_point', boundaryPoints: [a, b, c, d] };
      break;
    }
    case 'pitchfork': case 'schiff_pitchfork': case 'modified_schiff_pitchfork': case 'inside_pitchfork': case 'pitchfan': {
      let origin = p[0];
      let middle = midpoint(p[1], p[2]);
      if (type === 'schiff_pitchfork') origin = point(p[0].x, (p[0].y + p[1].y) / 2);
      if (type === 'modified_schiff_pitchfork' || type === 'inside_pitchfork') origin = midpoint(p[0], p[1]);
      if (type === 'inside_pitchfork') middle = p[2];
      const direction = subtract(middle, origin);
      line(origin, middle, { role: 'median' }, parameters.extendLeft ?? false, parameters.extendRight ?? true);
      const levels = parameters.levels ?? [0.5, 1];
      for (const level of levels) for (const sign of [-1, 1]) {
        const endpoint = add(middle, scale(subtract(p[1], p[2]), sign * level / 2));
        if (type === 'pitchfan') line(origin, endpoint, { level: level * sign }, parameters.extendLeft ?? false, parameters.extendRight ?? true);
        else line(endpoint, add(endpoint, direction), { level: level * sign }, parameters.extendLeft ?? false, parameters.extendRight ?? true);
      }
      line(p[1], p[2], { lineStyle: 'dotted', opacity: style.opacity * 0.6, role: 'fork_base' });
      break;
    }
    case 'fib_retracement': case 'fib_extension': {
      const levels = parameters.levels ?? FIB_LEVELS;
      const startTime = type === 'fib_extension' ? Math.min(anchors[1].time, anchors[2].time) : Math.min(anchors[0].time, anchors[1].time);
      const endTime = type === 'fib_extension' ? Math.max(anchors[1].time, anchors[2].time) : Math.max(anchors[0].time, anchors[1].time);
      const startX = coordinate.timeToX(startTime);
      const endX = coordinate.timeToX(endTime);
      line(p[0], p[1], { lineStyle: 'dashed', opacity: style.opacity * 0.6, role: 'baseline' });
      if (type === 'fib_extension') line(p[1], p[2], { lineStyle: 'dashed', opacity: style.opacity * 0.6, role: 'baseline' });
      for (const level of levels) {
        const price = type === 'fib_extension' ? anchors[2].price + (anchors[1].price - anchors[0].price) * level : anchors[1].price + (anchors[0].price - anchors[1].price) * level;
        const y = coordinate.priceToY(price);
        if (!finite(y) || !finite(startX) || !finite(endX)) { warnings.push(`Fibonacci level ${level} is outside the coordinate adapter domain`); continue; }
        // A zero-length time interval still needs a visible horizontal level.
        const endpoint = point(Math.abs(endX - startX) < EPSILON ? startX + 1 : endX, y);
        const shape = line(point(startX, y), endpoint, { role: 'level', level, price }, parameters.extendLeft ?? false, parameters.extendRight ?? false);
        if (shape) label(add(shape.points[0], point(4, -4)), `${levelText(level)}${parameters.priceLabels === false ? '' : ` (${formatPrice(price)})`}`, { level, price });
      }
      break;
    }
    case 'fib_channel': {
      const direction = subtract(p[1], p[0]);
      const size = length(direction);
      if (size < EPSILON) { warnings.push('Fibonacci channel requires a nonzero baseline'); break; }
      const normal = point(-direction.y / size, direction.x / size);
      const relative = subtract(p[2], p[0]);
      const offset = scale(normal, relative.x * normal.x + relative.y * normal.y);
      for (const level of parameters.levels ?? FIB_LEVELS) {
        const a = add(p[0], scale(offset, level));
        const b = add(p[1], scale(offset, level));
        const shape = line(a, b, { level, role: 'level' }, parameters.extendLeft ?? false, parameters.extendRight ?? false);
        if (shape) label(add(shape.points[0], point(4, -4)), levelText(level), { level });
      }
      break;
    }
    case 'fib_time_zone': case 'trend_based_fib_time': {
      const delta = anchors[1].time - anchors[0].time;
      const origin = type === 'trend_based_fib_time' ? anchors[2].time : anchors[0].time;
      for (const level of parameters.levels ?? (type === 'trend_based_fib_time' ? TREND_TIME_LEVELS : TIME_LEVELS)) {
        const time = origin + delta * level;
        const x = coordinate.timeToX(time);
        if (!finite(x)) { warnings.push(`Fibonacci time level ${level} cannot be mapped`); continue; }
        const shape = line(point(x, 0), point(x, viewport.height), { level, time, role: 'level' });
        if (shape) label(point(x + 4, viewport.height - 8), String(level), { level, time });
      }
      break;
    }
    case 'fib_speed_resistance_fan': {
      for (const level of parameters.levels ?? FAN_LEVELS) {
        const y = coordinate.priceToY(anchors[0].price + (anchors[1].price - anchors[0].price) * level);
        if (finite(y)) {
          line(p[0], point(p[1].x, y), { level, role: 'price_fan' }, parameters.extendLeft ?? false, parameters.extendRight ?? true);
          label(add(point(p[1].x, y), point(4, -4)), levelText(level));
        }
        if (parameters.includeTimeRays !== false) {
          const x = coordinate.timeToX(anchors[0].time + (anchors[1].time - anchors[0].time) * level);
          if (finite(x)) line(p[0], point(x, p[1].y), { level, role: 'time_fan', lineStyle: 'dotted' }, parameters.extendLeft ?? false, parameters.extendRight ?? true);
        }
      }
      break;
    }
    case 'fib_speed_resistance_arcs': case 'fib_circles': case 'fib_wedge': {
      const radius = distance(p[0], p[1]);
      const startAngle = Math.atan2(p[1].y - p[0].y, p[1].x - p[0].x);
      let sweep = Math.PI;
      if (type === 'fib_wedge') {
        const endAngle = Math.atan2(p[2].y - p[0].y, p[2].x - p[0].x);
        sweep = endAngle - startAngle;
        if (parameters.clockwise) { while (sweep < 0) sweep += Math.PI * 2; }
        else { while (sweep > 0) sweep -= Math.PI * 2; }
        line(p[0], p[1]); line(p[0], p[2]);
      }
      for (const level of parameters.levels ?? (type === 'fib_wedge' ? WEDGE_LEVELS : RADIAL_LEVELS)) {
        const r = Math.abs(radius * level);
        if (type === 'fib_circles' || parameters.fullCircle) primitive('ellipse', { cx: p[0].x, cy: p[0].y, rx: r, ry: r, level, role: 'level' });
        else {
          const points = Array.from({ length: 65 }, (_, index) => add(p[0], point(Math.cos(startAngle + sweep * index / 64) * r, Math.sin(startAngle + sweep * index / 64) * r)));
          polyline(points, { level, role: 'level' });
        }
        label(add(p[0], point(Math.cos(startAngle) * r + 4, Math.sin(startAngle) * r - 4)), levelText(level), { level });
      }
      break;
    }
    case 'fib_spiral': {
      const radius = distance(p[0], p[1]);
      const total = (parameters.turns ?? 3) * Math.PI * 2;
      const sign = parameters.clockwise === false ? -1 : 1;
      const endAngle = Math.atan2(p[1].y - p[0].y, p[1].x - p[0].x);
      const phi = (1 + Math.sqrt(5)) / 2;
      const points = Array.from({ length: 257 }, (_, index) => {
        const phase = total * index / 256;
        const r = radius * phi ** ((phase - total) / (Math.PI / 2));
        const angle = endAngle + sign * (phase - total);
        return add(p[0], point(Math.cos(angle) * r, Math.sin(angle) * r));
      });
      polyline(points, { role: 'golden_spiral' });
      break;
    }
    case 'gann_box': case 'gann_square': {
      rect(p[0], p[1]);
      const levels = parameters.levels ?? [0.125, 0.25, 1 / 3, 0.5, 2 / 3, 0.75, 0.875];
      for (const level of levels) {
        const x = p[0].x + (p[1].x - p[0].x) * level;
        const y = p[0].y + (p[1].y - p[0].y) * level;
        line(point(x, p[0].y), point(x, p[1].y), { level, role: 'time_grid', lineStyle: 'dotted' });
        line(point(p[0].x, y), point(p[1].x, y), { level, role: 'price_grid', lineStyle: 'dotted' });
        label(point(x + 3, Math.max(p[0].y, p[1].y) - 3), round(level, 3));
      }
      if (type === 'gann_square') {
        line(p[0], p[1], { role: 'diagonal' });
        line(point(p[0].x, p[1].y), point(p[1].x, p[0].y), { role: 'diagonal' });
        for (const ratio of [0.5, 2]) {
          line(p[0], point(p[1].x, p[0].y + (p[1].y - p[0].y) * ratio), { role: 'gann_ratio', ratio });
          line(point(p[0].x, p[1].y), point(p[1].x, p[1].y + (p[0].y - p[1].y) * ratio), { role: 'gann_ratio', ratio });
        }
      }
      break;
    }
    case 'gann_fan': {
      const deltaTime = parameters.timeUnit ?? Math.abs(anchors[1].time - anchors[0].time);
      const deltaPrice = parameters.priceUnit ?? Math.abs(anchors[1].price - anchors[0].price);
      const signTime = Math.sign(anchors[1].time - anchors[0].time) || 1;
      const signPrice = Math.sign(anchors[1].price - anchors[0].price) || 1;
      for (const ratio of parameters.levels ?? GANN_LEVELS) {
        const endpoint = toScreen({ time: anchors[0].time + signTime * deltaTime, price: anchors[0].price + signPrice * deltaPrice * ratio });
        if (!finite(endpoint.x) || !finite(endpoint.y)) continue;
        line(p[0], endpoint, { ratio, role: 'gann_ratio' }, parameters.extendLeft ?? false, parameters.extendRight ?? true);
        label(add(endpoint, point(4, -4)), ratio >= 1 ? `1:${round(ratio, 3)}` : `${round(1 / ratio, 3)}:1`);
      }
      if (!parameters.timeUnit || !parameters.priceUnit) warnings.push('Gann 1:1 uses the selected anchor span; specify timeUnit and priceUnit for a stable unit ratio');
      break;
    }
    case 'gann_square_fixed': {
      const timeUnit = parameters.timeUnit ?? Math.abs(anchors[1].time - anchors[0].time);
      const priceUnit = parameters.priceUnit ?? Math.abs(anchors[1].price - anchors[0].price);
      if (timeUnit < EPSILON || priceUnit < EPSILON) { dataStatus = 'SETTINGS_REQUIRED'; warnings.push('Fixed Gann square requires nonzero time and price unit spans'); break; }
      const signTime = Math.sign(anchors[1].time - anchors[0].time) || 1;
      const signPrice = Math.sign(anchors[1].price - anchors[0].price) || 1;
      const divisions = parameters.divisions ?? 4;
      const corner = toScreen({ time: anchors[0].time + signTime * timeUnit * divisions, price: anchors[0].price + signPrice * priceUnit * divisions });
      if (!finite(corner.x) || !finite(corner.y)) { warnings.push('Fixed Gann square cannot be mapped with the selected unit spans'); break; }
      rect(p[0], corner);
      for (let index = 1; index < divisions; index++) {
        const x = coordinate.timeToX(anchors[0].time + signTime * timeUnit * index);
        const y = coordinate.priceToY(anchors[0].price + signPrice * priceUnit * index);
        if (finite(x)) line(point(x, p[0].y), point(x, corner.y), { role: 'fixed_time_grid', unitIndex: index, lineStyle: 'dotted' });
        if (finite(y)) line(point(p[0].x, y), point(corner.x, y), { role: 'fixed_price_grid', unitIndex: index, lineStyle: 'dotted' });
      }
      line(p[0], corner, { role: 'fixed_diagonal' });
      line(point(p[0].x, corner.y), point(corner.x, p[0].y), { role: 'fixed_diagonal' });
      warnings.push('Fixed Gann square uses explicit logical time/price units; original fixed-square scaling behavior requires comparison');
      break;
    }
    case 'rectangle': rect(p[0], p[1]); break;
    case 'triangle': polygon(p); break;
    case 'ellipse': {
      if (p.length === 3) {
        const center = midpoint(p[0], p[1]);
        const axis = subtract(p[1], p[0]);
        const axisLength = length(axis);
        if (axisLength < EPSILON) { warnings.push('Three-point ellipse requires a nonzero major axis'); break; }
        const normal = point(-axis.y / axisLength, axis.x / axisLength);
        const relative = subtract(p[2], p[0]);
        const radius = Math.abs(relative.x * normal.x + relative.y * normal.y);
        const rotation = Math.atan2(axis.y, axis.x) * 180 / Math.PI;
        const control = { cx: center.x, cy: center.y, rx: axisLength / 2, ry: radius, rotation, controlMode: 'axis_minor', controlPoints: p.map(a => ({ ...a })) };
        if (radius < 1) line(p[0], p[1], { ...control, role: 'ellipse_degenerate_minor' });
        else primitive('ellipse', { ...control, role: 'ellipse', hitBackground: true }, { fill: style.fill });
        handles.splice(0, handles.length,
          { ...p[0], index: 0, editMode: 'ellipse_axis_minor' },
          { ...p[1], index: 1, editMode: 'ellipse_axis_minor' },
          { ...add(center, scale(normal, radius)), index: 2, displayIndex: 2, editMode: 'ellipse_axis_minor' },
          { ...subtract(center, scale(normal, radius)), index: 2, displayIndex: 3, editMode: 'ellipse_axis_minor' });
        break;
      }
      const center = midpoint(p[0], p[1]);
      const rotation = parameters.rotation ?? 0;
      primitive('ellipse', { cx: center.x, cy: center.y, rx: Math.abs(p[1].x - p[0].x) / 2, ry: Math.abs(p[1].y - p[0].y) / 2, rotation, role: 'ellipse', controlMode: 'legacy_bbox' }, { fill: style.fill });
      if (rotation !== 0) {
        const angle = rotation * Math.PI / 180;
        for (let index = 0; index < handles.length; index++) {
          const relative = subtract(p[index], center);
          handles[index] = { ...add(center, point(relative.x * Math.cos(angle) - relative.y * Math.sin(angle), relative.x * Math.sin(angle) + relative.y * Math.cos(angle))), index, editMode: 'rotated_ellipse_bbox' };
        }
      }
      break;
    }
    case 'circle': { const r = distance(p[0], p[1]); primitive('ellipse', { cx: p[0].x, cy: p[0].y, rx: r, ry: r }, { fill: style.fill }); break; }
    case 'curve': case 'double_curve': {
      const sample = index => {
        const t = index / 64;
        const u = 1 - t;
        return type === 'curve' ? add(add(scale(p[0], u * u), scale(p[2], 2 * u * t)), scale(p[1], t * t))
          : add(add(scale(p[0], u ** 3), scale(p[2], 3 * u * u * t)), add(scale(p[3], 3 * u * t * t), scale(p[1], t ** 3)));
      };
      const d = type === 'curve' ? `M ${p[0].x} ${p[0].y} Q ${p[2].x} ${p[2].y} ${p[1].x} ${p[1].y}` : `M ${p[0].x} ${p[0].y} C ${p[2].x} ${p[2].y} ${p[3].x} ${p[3].y} ${p[1].x} ${p[1].y}`;
      polyline(Array.from({ length: 65 }, (_, index) => sample(index)), { d, role: 'bezier' });
      break;
    }
    case 'arc': {
      const [a, b, c] = p;
      const denominator = 2 * (a.x * (b.y - c.y) + b.x * (c.y - a.y) + c.x * (a.y - b.y));
      if (Math.abs(denominator) < EPSILON) { line(a, b); warnings.push('Collinear arc anchors have no finite circumcircle; shown as the straight limiting case'); break; }
      const aa = a.x * a.x + a.y * a.y;
      const bb = b.x * b.x + b.y * b.y;
      const cc = c.x * c.x + c.y * c.y;
      const center = point((aa * (b.y - c.y) + bb * (c.y - a.y) + cc * (a.y - b.y)) / denominator, (aa * (c.x - b.x) + bb * (a.x - c.x) + cc * (b.x - a.x)) / denominator);
      const radius = distance(center, a);
      const start = Math.atan2(a.y - center.y, a.x - center.x);
      const end = Math.atan2(b.y - center.y, b.x - center.x);
      const control = Math.atan2(c.y - center.y, c.x - center.x);
      const modulo = angle => (angle % (Math.PI * 2) + Math.PI * 2) % (Math.PI * 2);
      let sweep = modulo(end - start);
      if (modulo(control - start) > sweep + EPSILON) sweep -= Math.PI * 2;
      polyline(Array.from({ length: 97 }, (_, index) => add(center, point(Math.cos(start + sweep * index / 96) * radius, Math.sin(start + sweep * index / 96) * radius))), { role: 'circular_arc' });
      break;
    }
    case 'polyline': case 'path': polyline(p); break;
    case 'brush': case 'highlighter': polyline(p, type === 'highlighter' ? { lineWidth: Math.max(10, style.lineWidth), opacity: style.opacity * 0.25 } : {}); break;
    case 'text': case 'anchored_text': case 'note': case 'anchored_note': case 'signpost': case 'comment': {
      let a = p[0];
      if (type.startsWith('anchored_') && !parameters.position) { dataStatus = 'SETTINGS_REQUIRED'; warnings.push('Viewport-anchored annotations require parameters.position={x,y} fractions'); break; }
      if (type.startsWith('anchored_')) {
        a = point(parameters.position.x * viewport.width, parameters.position.y * viewport.height);
        handles[0] = { ...a, index: 0 };
      }
      const location = add(a, point(parameters.offsetX ?? 8, parameters.offsetY ?? -8));
      const text = userText || (type.includes('note') ? '便签' : type === 'signpost' ? '路标' : '文字');
      if (type !== 'text' && type !== 'anchored_text') {
        const width = Math.max(style.fontSize * 3, [...text].length * style.fontSize * 0.65 + 14);
        rect(add(location, point(-6, -style.fontSize - 4)), add(location, point(width, 8)), { fill: style.fill === 'none' ? '#ffffff' : style.fill });
        if (type === 'signpost') line(a, add(a, point(0, 26)));
        if (type === 'comment') polygon([add(location, point(0, 8)), add(location, point(8, 8)), add(location, point(-3, 15))], { fill: style.fill === 'none' ? '#ffffff' : style.fill });
      }
      label(location, text);
      break;
    }
    case 'callout': case 'price_note': {
      const text = type === 'price_note' ? `${formatPrice(anchors[0].price)}${userText ? ` ${userText}` : ''}` : userText || '标注';
      const width = Math.max(style.fontSize * 3, [...text].length * style.fontSize * 0.65 + 14);
      const location = add(p[1], point(parameters.offsetX ?? 6, parameters.offsetY ?? -6));
      line(p[0], p[1]);
      rect(add(location, point(-6, -style.fontSize - 4)), add(location, point(width, 8)), { fill: style.fill === 'none' ? '#ffffff' : style.fill });
      label(location, text);
      break;
    }
    case 'price_label': label(add(p[0], point(7, -5)), `${formatPrice(anchors[0].price)}${userText ? ` ${userText}` : ''}`); line(add(p[0], point(-3, 0)), add(p[0], point(4, 0))); break;
    case 'arrow_marker': {
      if (p.length === 2) {
        const requestedLength = distance(p[0], p[1]);
        const fill = style.fill === 'none' ? style.stroke : style.fill;
        if (requestedLength < EPSILON || anchors[0].time === anchors[1].time && Math.abs(anchors[0].price - anchors[1].price) < 1e-8) {
          primitive('ellipse', { cx: p[0].x, cy: p[0].y, rx: 9, ry: 9 }, { fill, lineWidth: 2, role: 'arrow_marker_circle' });
          label(add(p[0], point(10, -10)), userText);
          metrics = { controlMode: 'two_point', requestedLength, visibleLength: 0 };
          break;
        }
        const direction = scale(subtract(p[1], p[0]), 1 / requestedLength);
        const normal = point(-direction.y, direction.x);
        const visibleLength = Math.max(22, requestedLength);
        const tail = subtract(p[1], scale(direction, visibleLength));
        const headLength = visibleLength < 92 ? 18 : Math.min(106, Math.max(18, visibleLength / 4));
        const neck = visibleLength - headLength;
        const innerWidth = headLength * 0.305;
        const outerWidth = headLength * 0.61;
        const inset = visibleLength >= 35 ? headLength / 10 : 0;
        const at = (along, offset) => add(tail, add(scale(direction, along), scale(normal, offset)));
        polygon([tail, at(neck + inset, innerWidth), at(neck, outerWidth), p[1], at(neck, -outerWidth), at(neck + inset, -innerWidth)], {
          fill, lineWidth: clamp(Math.round(visibleLength / 50), 2, 5), role: 'arrow_marker_body', controlMode: 'two_point',
        });
        label(add(p[0], point(10, -10)), userText);
        metrics = { controlMode: 'two_point', requestedLength, visibleLength, headLength, tail, tip: p[1] };
        break;
      }
      // Version-1 one-point layouts keep their original fixed glyph and angle.
    }
    // Falls through only for the explicitly retained one-point legacy marker.
    case 'arrow_mark_up': case 'arrow_mark_down': case 'arrow_mark_left': case 'arrow_mark_right': {
      const angle = type === 'arrow_mark_down' ? Math.PI : type === 'arrow_mark_left' ? -Math.PI / 2 : type === 'arrow_mark_right' ? Math.PI / 2 : type === 'arrow_marker' ? (parameters.angle ?? 0) * Math.PI / 180 : 0;
      const shape = [point(0, -18), point(-9, -7), point(-4, -7), point(-4, 8), point(4, 8), point(4, -7), point(9, -7)];
      polygon(shape.map(a => add(p[0], point(a.x * Math.cos(angle) - a.y * Math.sin(angle), a.x * Math.sin(angle) + a.y * Math.cos(angle)))), { fill: style.fill === 'none' ? style.stroke : style.fill });
      break;
    }
    case 'flag_mark': line(p[0], add(p[0], point(0, -28))); polygon([add(p[0], point(0, -28)), add(p[0], point(18, -22)), add(p[0], point(0, -16))], { fill: style.stroke }); break;
    case 'icon': case 'sticker': case 'emoji': label(p[0], parameters.symbol ?? (type === 'emoji' ? '🙂' : type === 'icon' ? '★' : '✓'), { fontSize: Math.max(24, style.fontSize) }); break;
    case 'elliott_impulse': case 'elliott_correction': case 'elliott_triangle': case 'elliott_double_combo': case 'elliott_triple_combo': {
      polyline(p);
      const symbols = type === 'elliott_impulse' ? ['0', '1', '2', '3', '4', '5'] : type === 'elliott_correction' ? ['0', 'A', 'B', 'C'] : type === 'elliott_triangle' ? ['0', 'A', 'B', 'C', 'D', 'E'] : type === 'elliott_double_combo' ? ['0', 'W', 'X', 'Y'] : ['0', 'W', 'X', 'Y', 'X', 'Z'];
      const roman = ['0', 'I', 'II', 'III', 'IV', 'V'];
      const degree = parameters.degree ?? 'minor';
      p.forEach((a, index) => {
        let symbol = type === 'elliott_impulse' && ['grand_supercycle', 'supercycle', 'cycle'].includes(degree) ? roman[index] : symbols[index];
        if (['supercycle', 'intermediate', 'minuette'].includes(degree)) symbol = `(${symbol})`;
        if (['minute', 'minuette', 'subminuette'].includes(degree)) symbol = symbol.toLowerCase();
        label(add(a, point(5, index % 2 ? -8 : 16)), symbol, { waveIndex: index });
      });
      if (type === 'elliott_triangle') { line(p[1], p[5], { lineStyle: 'dashed', role: 'triangle_boundary' }); line(p[2], p[4], { lineStyle: 'dashed', role: 'triangle_boundary' }); }
      break;
    }
    case 'xabcd_pattern': case 'cypher_pattern': case 'abcd_pattern': case 'three_drives_pattern': case 'head_shoulders': case 'triangle_pattern': {
      polyline(p);
      const symbols = type === 'xabcd_pattern' || type === 'cypher_pattern' ? ['X', 'A', 'B', 'C', 'D'] : type === 'abcd_pattern' ? ['A', 'B', 'C', 'D'] : type === 'head_shoulders' ? ['', '左肩', '', '头', '', '右肩', ''] : type === 'three_drives_pattern' ? ['0', '', '1', '', '2', '', '3'] : ['1', '2', '3', '4'];
      p.forEach((a, index) => label(add(a, point(5, index % 2 ? -8 : 16)), symbols[index]));
      if (type === 'xabcd_pattern' || type === 'cypher_pattern') { polygon([p[0], p[1], p[2]], { stroke: 'none', fill: style.fill === 'none' ? style.stroke : style.fill, opacity: style.opacity * 0.1 }); polygon([p[2], p[3], p[4]], { stroke: 'none', fill: style.fill === 'none' ? style.stroke : style.fill, opacity: style.opacity * 0.1 }); }
      if (type === 'head_shoulders') line(p[2], p[4], { lineStyle: 'dashed', role: 'neckline' }, parameters.extendLeft ?? false, parameters.extendRight ?? true);
      if (type === 'triangle_pattern') { line(p[0], p[2], { role: 'triangle_boundary' }, parameters.extendLeft ?? false, parameters.extendRight ?? true); line(p[1], p[3], { role: 'triangle_boundary' }, parameters.extendLeft ?? false, parameters.extendRight ?? true); }
      if (type === 'abcd_pattern') {
        const ab = Math.abs(anchors[1].price - anchors[0].price);
        const cd = Math.abs(anchors[3].price - anchors[2].price);
        label(add(midpoint(p[2], p[3]), point(6, -8)), ab < EPSILON ? 'CD/AB 未定义' : `CD/AB ${round(cd / ab, 3)}`, { role: 'ratio' });
      }
      break;
    }
    case 'long_position': case 'short_position': {
      const entry = anchors[0].price;
      const stop = anchors[1].price;
      const target = anchors[2].price;
      const risk = type === 'long_position' ? entry - stop : stop - entry;
      const reward = type === 'long_position' ? target - entry : entry - target;
      const endX = Math.max(p[0].x + 40, p[1].x, p[2].x);
      rect(p[0], point(endX, p[1].y), { fill: '#dc2626', stroke: '#dc2626', opacity: 0.13, role: 'risk' });
      rect(p[0], point(endX, p[2].y), { fill: '#16a34a', stroke: '#16a34a', opacity: 0.13, role: 'reward' });
      line(p[0], point(endX, p[0].y), { role: 'entry' });
      label(point(endX + 4, p[0].y), `入场 ${formatPrice(entry)}`);
      label(point(endX + 4, p[1].y), `止损 ${formatPrice(stop)} / 风险 ${formatPrice(risk)}`);
      label(point(endX + 4, p[2].y), `目标 ${formatPrice(target)} / R:R ${risk > 0 && reward > 0 ? round(reward / risk, 3) : '无效方向'}`);
      if (risk <= 0 || reward <= 0) warnings.push('Position measurement has a stop/target inconsistent with the selected side; no valid risk/reward ratio');
      if (parameters.quantity) label(add(p[0], point(6, 18)), `数量 ${parameters.quantity} / 风险金额 ${formatPrice(risk * parameters.quantity)}`);
      break;
    }
    case 'forecast': arrow(p[0], p[1]); label(add(p[1], point(6, -6)), `${valueDifference()}\n${formatTime(anchors[1].time)}`); break;
    case 'date_range': case 'price_range': case 'date_price_range': {
      const a = type === 'date_range' ? point(p[0].x, 0) : p[0];
      const b = type === 'date_range' ? point(p[1].x, viewport.height) : p[1];
      rect(a, b, { fill: style.fill === 'none' ? style.stroke : style.fill, opacity: style.opacity * 0.08 });
      if (type !== 'date_range') { line(p[0], point(p[0].x, p[1].y), { role: 'price_measurement' }); label(add(midpoint(p[0], point(p[0].x, p[1].y)), point(6, -6)), valueDifference()); }
      if (type !== 'price_range') { line(point(p[0].x, p[1].y), p[1], { role: 'time_measurement' }); label(add(midpoint(point(p[0].x, p[1].y), p[1]), point(6, 16)), timeDifference()); }
      break;
    }
    case 'cyclic_lines': case 'time_cycles': {
      const period = anchors[1].time - anchors[0].time;
      const screenPeriod = Math.abs(p[1].x - p[0].x);
      if (Math.abs(period) < EPSILON || screenPeriod < EPSILON) { warnings.push('Cycles require a nonzero time interval'); break; }
      const cycles = parameters.cycles ?? Math.min(512, Math.ceil(viewport.width / screenPeriod) + 2);
      for (let index = -cycles; index <= cycles; index++) {
        const time = anchors[0].time + period * index;
        const x = coordinate.timeToX(time);
        if (!finite(x)) continue;
        if (type === 'cyclic_lines') {
          const shape = line(point(x, 0), point(x, viewport.height), { role: 'cycle', index, time });
          if (shape) label(point(x + 4, viewport.height - 8), String(index));
        } else {
          const nextX = coordinate.timeToX(time + period);
          if (!finite(nextX) || Math.max(x, nextX) < 0 || Math.min(x, nextX) > viewport.width) continue;
          const radius = Math.abs(nextX - x) / 2;
          const middleX = (x + nextX) / 2;
          polyline(Array.from({ length: 49 }, (_, i) => point(middleX - radius * Math.cos(i * Math.PI / 48), p[0].y - radius * Math.sin(i * Math.PI / 48))), { role: 'time_cycle', index });
        }
      }
      break;
    }
    case 'sine_line': {
      if (p.length === 2) {
        const halfPeriod = Math.abs(p[1].x - p[0].x);
        if (halfPeriod < EPSILON) { warnings.push('Sine line requires two different horizontal coordinates'); break; }
        const height = p[1].y - p[0].y;
        if (Math.max(p[0].y, p[1].y) < -style.lineWidth || Math.min(p[0].y, p[1].y) > viewport.height + style.lineWidth) break;
        const idealSamples = Math.ceil(viewport.width * 32 / halfPeriod);
        const samples = clamp(idealSamples, 1, 8192);
        if (idealSamples > 8192) warnings.push('Sine sampling is capped at 8192 segments for subpixel periods');
        const yAt = x => p[0].y + height * (1 - Math.cos(((x - p[0].x) % (2 * halfPeriod)) * Math.PI / halfPeriod)) / 2;
        polyline(Array.from({ length: samples + 1 }, (_, index) => { const x = index * viewport.width / samples; return point(x, yAt(x)); }), { role: 'sine_wave', controlMode: 'two_point' });
        metrics = { controlMode: 'two_point', halfPeriod, period: 2 * halfPeriod, minimumY: Math.min(p[0].y, p[1].y), maximumY: Math.max(p[0].y, p[1].y) };
        break;
      }
      const direction = subtract(p[1], p[0]);
      const magnitude = length(direction);
      if (magnitude < EPSILON) { warnings.push('Sine line requires a nonzero baseline'); break; }
      const normal = point(-direction.y / magnitude, direction.x / magnitude);
      const relative = subtract(p[2], p[0]);
      const amplitude = relative.x * normal.x + relative.y * normal.y;
      const periods = parameters.periods ?? 1;
      const samples = Math.ceil(periods * 96);
      polyline(Array.from({ length: samples + 1 }, (_, index) => add(interpolate(p[0], p[1], index / samples), scale(normal, amplitude * Math.sin(index / samples * Math.PI * 2 * periods)))), { role: 'sine_wave' });
      break;
    }
    case 'sector': {
      const radius = distance(p[0], p[1]);
      if (!finite(radius)) { warnings.push('Sector radius cannot be represented as a finite screen distance'); break; }
      const direction1 = radius < EPSILON ? point(1, 0) : scale(subtract(p[1], p[0]), 1 / radius);
      const thirdDistance = distance(p[0], p[2]);
      if (!finite(thirdDistance)) { warnings.push('Sector direction cannot be represented as a finite screen distance'); break; }
      const direction2 = thirdDistance < EPSILON ? point(-direction1.y, direction1.x) : scale(subtract(p[2], p[0]), 1 / thirdDistance);
      if (thirdDistance < EPSILON) warnings.push('Sector third direction coincides with the center; using a perpendicular fallback (original degenerate behavior not observed)');
      const third = add(p[0], scale(direction2, radius));
      const controlPoints = [p[0], p[1], third];
      handles.splice(0, handles.length, ...controlPoints.map((handle, index) => ({ ...handle, index, editMode: 'sector_equal_radii' })));
      const angle = direction => (Math.atan2(direction.y, direction.x) + Math.PI * 2) % (Math.PI * 2);
      let start = Math.min(angle(direction1), angle(direction2));
      let end = Math.max(angle(direction1), angle(direction2));
      if (end - start > Math.PI) [start, end] = [end, start + Math.PI * 2];
      let sweep = end - start;
      // An existing explicit clockwise option keeps its independently defined long-arc behavior.
      if (parameters.clockwise !== undefined) {
        start = Math.atan2(direction1.y, direction1.x);
        sweep = Math.atan2(direction2.y, direction2.x) - start;
        while (sweep > Math.PI) sweep -= Math.PI * 2;
        while (sweep < -Math.PI) sweep += Math.PI * 2;
        if (parameters.clockwise && sweep < 0) sweep += Math.PI * 2;
        if (!parameters.clockwise && sweep > 0) sweep -= Math.PI * 2;
      }
      const metadata = { role: 'sector', controlMode: 'equal_radii', controlPoints, controlDirections: [direction1, direction2], radius, center: p[0], startAngle: start, sweepAngle: sweep };
      if (radius < EPSILON) {
        polyline([p[0]], metadata);
        warnings.push('Sector radius is zero; edit either radial endpoint to restore a visible sector');
        metrics = { controlMode: 'equal_radii', radius: 0, sweepAngle: 0 };
        break;
      }
      const steps = new Set(Array.from({ length: 65 }, (_, index) => index / 64));
      if (Math.abs(sweep) >= EPSILON) for (let cardinal = -4; cardinal <= 8; cardinal++) {
        const value = (cardinal * Math.PI / 2 - start) / sweep;
        if (value > 0 && value < 1) steps.add(value);
      }
      const arc = [...steps].sort((a, b) => a - b).map(value => add(p[0], point(Math.cos(start + sweep * value) * radius, Math.sin(start + sweep * value) * radius)));
      const first = arc[0]; const last = arc.at(-1);
      const d = `M ${p[0].x} ${p[0].y} L ${first.x} ${first.y} A ${radius} ${radius} 0 ${Math.abs(sweep) > Math.PI ? 1 : 0} ${sweep >= 0 ? 1 : 0} ${last.x} ${last.y} Z`;
      const shape = primitive('path', { points: [p[0], ...arc, p[0]], d, closed: true, ...metadata }, { fill: parameters.fillBackground ? style.fill === 'none' ? style.stroke : style.fill : 'none' });
      // The captured native gradient color helper applies transparency to hex colors;
      // rgb/rgba and named colors retain their own alpha. The opaque override replay confirms this.
      const stop = (offset, color) => ({ offset, color, opacity: color.startsWith('#') ? 1 - parameters.transparency / 100 : 1 });
      if (parameters.fillBackground && style.fill === 'none') shape.fillGradient = { type: 'radial', cx: p[0].x, cy: p[0].y, r: radius, stops: [stop(0, parameters.color1), stop(1, parameters.color2)] };
      metrics = { controlMode: 'equal_radii', radius, sweepAngle: sweep };
      break;
    }
    case 'bars_pattern': {
      if (p.length === 2) {
        const inputBars = dataBars();
        const bars = parameters.bars ? inputBars : inputBars.filter(bar => bar.time >= Math.min(anchors[0].time, anchors[1].time) && bar.time <= Math.max(anchors[0].time, anchors[1].time));
        if (bars.length < 2) { if (dataStatus === 'READY') dataStatus = 'INSUFFICIENT_DATA'; warnings.push('Bars pattern requires at least two captured source bars'); break; }
        if (!parameters.bars) warnings.push('Bars pattern uses a dynamic source interval; capture and store parameters.bars before moving the endpoints');
        const reference = barsPatternTemplate(bars, parameters);
        const firstIndex = anchors[0].time <= anchors[1].time ? 0 : 1;
        const first = p[firstIndex]; const last = p[1 - firstIndex];
        const sourceFirstY = coordinate.priceToY(reference.firstPrice);
        const sourceLastY = coordinate.priceToY(reference.lastPrice);
        const sourceY = reference.template.map(bar => Object.fromEntries(['open', 'high', 'low', 'close'].map(key => [key, coordinate.priceToY(bar[key])])));
        if (![sourceFirstY, sourceLastY, ...sourceY.flatMap(bar => Object.values(bar))].every(finite)) { dataStatus = 'UNMAPPABLE_DATA'; warnings.push('Bars pattern template cannot be mapped by the price coordinate adapter'); break; }
        const difference = sourceLastY - sourceFirstY;
        const multiplier = difference === 0 ? 1 : Number(((last.y - first.y) / difference).toFixed(8));
        if (difference === 0 && Math.abs(last.y - first.y) > EPSILON) warnings.push('Bars pattern source endpoints have equal coordinate prices; the original fallback scale is 1');
        const screenBars = sourceY.map((bar, index) => {
          const x = Math.round(first.x + Math.abs(last.x - first.x) * index / (bars.length - 1) + 0.5);
          const y = key => first.y + (bar[key] - sourceFirstY) * multiplier;
          return { x, openY: y('open'), highY: y('high'), lowY: y('low'), closeY: y('close'), sourceTime: reference.template[index].time, ...(reference.template[index].volume === undefined ? {} : { volume: reference.template[index].volume }) };
        });
        if (reference.mode === 0 || reference.mode === 2) {
          for (const bar of screenBars) {
            const ys = reference.mode === 0 ? [bar.highY, bar.lowY] : [bar.openY, bar.closeY];
            rect(point(bar.x - 1, ys[0]), point(bar.x + 1, ys[1]), { fill: style.color, stroke: style.color, lineWidth: 1, opacity: style.opacity * 0.9, role: reference.mode === 0 ? 'pattern_range' : 'pattern_open_close', sourceTime: bar.sourceTime });
          }
        } else {
          const values = screenBars.map(bar => point(bar.x, reference.mode === 6 ? (bar.highY + bar.lowY) / 2 : bar[reference.mode === 3 ? 'openY' : reference.mode === 4 ? 'highY' : reference.mode === 5 ? 'lowY' : 'closeY']));
          // HL2 is mapped in price space, which differs from averaging the two screen y's on a log axis.
          if (reference.mode === 6) values.forEach((value, index) => { value.y = first.y + (coordinate.priceToY(reference.linePrice(reference.template[index])) - sourceFirstY) * multiplier; });
          polyline(values, { role: 'pattern_line', lineWidth: 2, opacity: style.opacity * 0.9 });
        }
        metrics = { controlMode: 'two_point', sourceBars: bars.length, sourceStartTime: bars[0].time, sourceEndTime: bars.at(-1).time, mode: reference.mode, mirrored: !!parameters.mirrored, flipped: !!parameters.flipped, coordinateScale: multiplier, sourceFirstPrice: reference.firstPrice, sourceLastPrice: reference.lastPrice, screenBars };
        break;
      }
    }
    // Falls through only for the retained three-point Bars pattern layout.
    case 'ghost_feed': {
      if (type === 'ghost_feed' && !parameters.bars) { dataStatus = 'DATA_REQUIRED'; warnings.push('Ghost feed requires explicitly supplied future OHLC template bars; chart history is not a forecast'); break; }
      const inputBars = dataBars();
      const bars = type === 'bars_pattern' && !parameters.bars ? inputBars.filter(bar => bar.time >= Math.min(anchors[0].time, anchors[1].time) && bar.time <= Math.max(anchors[0].time, anchors[1].time)) : inputBars;
      if (bars.length < 2) { if (dataStatus === 'READY') dataStatus = 'INSUFFICIENT_DATA'; warnings.push('Candle template requires at least two source bars'); break; }
      const origin = type === 'bars_pattern' ? anchors[2] : anchors[0];
      const first = bars[0];
      const last = bars.at(-1);
      if (type === 'ghost_feed' && Math.abs(anchors[1].time - anchors[0].time) < EPSILON) { dataStatus = 'SETTINGS_REQUIRED'; warnings.push('Future candle template requires a nonzero target time interval'); break; }
      const referenceOpen = parameters.reverse ? last.open : first.open;
      let multiplier = parameters.priceScale ?? 1;
      if (type === 'ghost_feed') {
        const delta = last.close - first.open;
        if (Math.abs(delta) < EPSILON && Math.abs(anchors[1].price - anchors[0].price) > EPSILON) { dataStatus = 'SETTINGS_REQUIRED'; warnings.push('A flat future template cannot be scaled to a nonflat endpoint'); break; }
        if (Math.abs(delta) >= EPSILON) multiplier = (anchors[1].price - anchors[0].price) / delta;
      }
      if (parameters.invert) multiplier *= -1;
      const transformPrice = price => origin.price + (price - referenceOpen) * multiplier;
      const projected = bars.map(bar => {
        const elapsed = parameters.reverse ? last.time - bar.time : bar.time - first.time;
        const time = type === 'ghost_feed' ? origin.time + elapsed / (last.time - first.time) * (anchors[1].time - origin.time) : origin.time + elapsed;
        const open = transformPrice(bar.open);
        const close = transformPrice(bar.close);
        const extreme1 = transformPrice(bar.high);
        const extreme2 = transformPrice(bar.low);
        return { time, open, close, high: Math.max(extreme1, extreme2), low: Math.min(extreme1, extreme2), ...(bar.volume === undefined ? {} : { volume: bar.volume }) };
      }).sort((a, b) => a.time - b.time);
      drawCandles(projected);
      metrics = { sourceBars: bars.length, sourceStartTime: first.time, sourceEndTime: last.time, projectedBars: projected };
      if (type === 'ghost_feed') warnings.push('Ghost feed shows a user-supplied scenario template; it is not a prediction or a market feed');
      break;
    }
    case 'fixed_range_volume_profile': {
      if (!parameters.trades) { dataStatus = 'DATA_REQUIRED'; warnings.push('Fixed range volume profile requires explicit trade-price volumes; OHLCV bars do not identify the intrabar distribution'); break; }
      const startTime = Math.min(anchors[0].time, anchors[1].time);
      const endTime = Math.max(anchors[0].time, anchors[1].time);
      const trades = parameters.trades.filter(trade => trade.time >= startTime && trade.time <= endTime);
      const totalVolume = trades.reduce((sum, trade) => sum + trade.volume, 0);
      if (!trades.length || totalVolume <= 0) { dataStatus = trades.length ? 'NO_VOLUME' : 'INSUFFICIENT_DATA'; warnings.push('Volume profile has no positive trade volume in the selected interval'); break; }
      const prices = trades.map(trade => trade.price);
      let minPrice = Math.min(...prices);
      let maxPrice = Math.max(...prices);
      if (minPrice === maxPrice) { const padding = Math.max(Math.abs(minPrice) * 0.001, 0.01); minPrice -= padding; maxPrice += padding; }
      const count = parameters.rows ?? 24;
      const step = (maxPrice - minPrice) / count;
      const bins = Array.from({ length: count }, (_, index) => ({ lower: minPrice + step * index, upper: minPrice + step * (index + 1), volume: 0, buyVolume: 0, sellVolume: 0, unknownVolume: 0 }));
      for (const trade of trades) {
        const index = clamp(Math.floor((trade.price - minPrice) / step), 0, count - 1);
        const bin = bins[index];
        bin.volume += trade.volume;
        bin[trade.side === 'buy' ? 'buyVolume' : trade.side === 'sell' ? 'sellVolume' : 'unknownVolume'] += trade.volume;
      }
      const peak = Math.max(...bins.map(bin => bin.volume));
      const pocCandidates = bins.map((bin, index) => bin.volume === peak ? index : -1).filter(index => index >= 0);
      const pocIndex = parameters.pocTie === 'higher' ? pocCandidates.at(-1) : pocCandidates[0];
      if (pocCandidates.length > 1) warnings.push(`POC_TIE_UNKNOWN: The official source does not specify tied maximum-volume POC rows; ${parameters.pocTie} is a declared local convention`);
      let lowIndex = pocIndex;
      let highIndex = pocIndex;
      let areaVolume = bins[pocIndex].volume;
      const targetVolume = totalVolume * (parameters.valueArea ?? 0.7);
      while (areaVolume < targetVolume && (lowIndex > 0 || highIndex < count - 1)) {
        const below = lowIndex - 1;
        const above = highIndex + 1;
        let chosen;
        if (below < 0) chosen = above;
        else if (above >= count) chosen = below;
        else if (bins[below].volume > bins[above].volume) chosen = below;
        else if (bins[above].volume > bins[below].volume) chosen = above;
        else chosen = above - pocIndex <= pocIndex - below ? above : below;
        const nextVolume = bins[chosen].volume;
        const tolerance = Number.EPSILON * Math.max(Math.abs(targetVolume), Math.abs(areaVolume), Math.abs(nextVolume)) * 8;
        if (parameters.valueAreaMethod === 'documented_no_overshoot' && nextVolume > targetVolume - areaVolume + tolerance) break;
        areaVolume += nextVolume;
        if (chosen < pocIndex) lowIndex = chosen; else highIndex = chosen;
      }
      const profileWidth = parameters.width ?? Math.min(120, Math.abs(p[1].x - p[0].x) || 120);
      const originX = Math.min(p[0].x, p[1].x);
      bins.forEach((bin, index) => {
        const top = coordinate.priceToY(bin.upper);
        const bottom = coordinate.priceToY(bin.lower);
        if (!finite(top) || !finite(bottom)) return;
        let x = originX;
        for (const [field, color] of [['buyVolume', '#16a34a'], ['sellVolume', '#dc2626'], ['unknownVolume', '#64748b']]) {
          const width = bin[field] / peak * profileWidth;
          if (width > 0) { rect(point(x, top), point(x + width, bottom), { fill: color, stroke: 'none', opacity: index >= lowIndex && index <= highIndex ? 0.6 : 0.28, role: 'volume_bin', binIndex: index, volume: bin[field] }); x += width; }
        }
      });
      const pocPrice = (bins[pocIndex].lower + bins[pocIndex].upper) / 2;
      const y = coordinate.priceToY(pocPrice);
      if (finite(y)) { line(point(originX, y), point(originX + profileWidth, y), { role: 'poc', lineWidth: style.lineWidth + 1 }); label(point(originX + profileWidth + 4, y - 4), `POC ${formatPrice(pocPrice)}`); }
      metrics = {
        totalVolume, bins, pocIndex, pocPrice,
        valueArea: { lower: bins[lowIndex].lower, upper: bins[highIndex].upper, volume: areaVolume, fraction: areaVolume / totalVolume, targetVolume, targetFraction: parameters.valueArea ?? 0.7 },
        distribution: 'explicit_trade_prices',
        algorithm: { valueAreaMethod: parameters.valueAreaMethod, version: parameters.algorithmVersion, sourceReference: parameters.valueAreaMethod === 'documented_no_overshoot' ? VALUE_AREA_SOURCE : null, valueAreaTie: 'larger_volume_then_nearer_POC_then_upper', pocTie: parameters.pocTie, pocTieStatus: pocCandidates.length > 1 ? 'UNKNOWN_VENDOR_RULE' : 'NOT_APPLICABLE', originalParity: 'NOT_RUN' },
      };
      break;
    }
    default: fail(`type: geometry is not implemented for ${type}`);
  }
  if (drawing.label && !(type === 'arrow_marker' && p.length === 2) && !['text', 'anchored_text', 'note', 'anchored_note', 'callout', 'price_label', 'price_note', 'signpost', 'comment'].includes(type)) label(add(p[0], point(6, -8)), drawing.label);
  return { paths, labels, handles, bounds: boundsOf(paths, labels, handles), warnings, dataStatus, metrics };
}

/**
 * Resize a rotated ellipse in screen space while holding the opposite visual handle fixed.
 * Returns both unrotated bbox anchor pixels, ordered by the original anchor indexes.
 * The host must convert these pixels back to logical time/price before store.update().
 */
export function ellipseAnchorEditPoints(geometry, anchorIndex, nextPixel) {
  if (![0, 1].includes(anchorIndex) || !nextPixel || !finite(nextPixel.x) || !finite(nextPixel.y)) fail('ellipse edit: expected anchor index 0/1 and finite screen point');
  const ellipse = geometry?.paths?.find(path => path.kind === 'ellipse' && path.role === 'ellipse');
  const opposite = geometry?.handles?.find(handle => handle.index === 1 - anchorIndex);
  if (!ellipse || !opposite || !finite(opposite.x) || !finite(opposite.y)) fail('ellipse edit: expected ellipse geometry with both handles');
  if (ellipse.controlMode === 'axis_minor') fail('ellipse edit: canonical three-point controls require ellipseControlEditPoints');
  const center = midpoint(nextPixel, opposite);
  const angle = -(ellipse.rotation ?? 0) * Math.PI / 180;
  const unrotate = pixel => {
    const relative = subtract(pixel, center);
    return add(center, point(relative.x * Math.cos(angle) - relative.y * Math.sin(angle), relative.x * Math.sin(angle) + relative.y * Math.cos(angle)));
  };
  const result = [];
  result[anchorIndex] = unrotate(nextPixel);
  result[1 - anchorIndex] = unrotate(opposite);
  return result;
}

/** Standard ellipse axis/minor geometry inferred from the captured v33 renderer, independently written. */
export function ellipseControlEditPoints(geometry, anchorIndex, nextPixel) {
  if (![0, 1, 2, 3].includes(anchorIndex) || !nextPixel || !finite(nextPixel.x) || !finite(nextPixel.y)) fail('ellipse control edit: expected index 0..3 and a finite screen point');
  const ellipse = geometry?.paths?.find(path => path.controlMode === 'axis_minor');
  if (!ellipse || !Array.isArray(ellipse.controlPoints) || ellipse.controlPoints.length !== 3) fail('ellipse control edit: expected canonical three-point ellipse geometry');
  const points = ellipse.controlPoints.map(a => ({ ...a }));
  if (anchorIndex < 2) points[anchorIndex] = { ...nextPixel };
  const axis = subtract(points[1], points[0]);
  const magnitude = length(axis);
  if (magnitude < EPSILON) fail('ellipse control edit: major-axis endpoints must remain distinct');
  const normal = point(-axis.y / magnitude, axis.x / magnitude);
  const center = midpoint(points[0], points[1]);
  const relative = subtract(nextPixel, points[0]);
  const radius = anchorIndex < 2 ? ellipse.ry : Math.abs(relative.x * normal.x + relative.y * normal.y);
  points[2] = add(center, scale(normal, radius));
  return points;
}

/** Canonical Disjoint handles edit logical prices, including the virtual fourth handle. */
export function disjointAnchorEditPoints(input, anchorIndex, nextAnchor) {
  const drawing = validateDrawing(input);
  if (drawing.type !== 'disjoint_channel' || drawing.anchors.length !== 3) fail('Disjoint edit requires a canonical three-point drawing');
  if (![0, 1, 2, 3].includes(anchorIndex)) fail('Disjoint edit requires handle index 0..3');
  const next = checkAnchors([nextAnchor, nextAnchor, nextAnchor], TOOL_MAP.get('disjoint_channel'))[0];
  const anchors = clone(drawing.anchors);
  if (anchorIndex === 0) anchors[0] = next;
  else if (anchorIndex === 1) {
    const priceSum = anchors[1].price + anchors[2].price;
    anchors[1] = next;
    anchors[2].price = priceSum - next.price;
  } else if (anchorIndex === 2) anchors[2].price = next.price;
  else anchors[0] = { time: next.time, price: anchors[1].price + anchors[2].price - next.price };
  return checkAnchors(anchors, TOOL_MAP.get('disjoint_channel'));
}

/** Normalize the third Sector endpoint onto the first radius before logical-coordinate creation. */
export function sectorCreationPoints(geometry) {
  const sector = geometry?.paths?.find(path => path.controlMode === 'equal_radii' && path.role === 'sector');
  if (!sector || !Array.isArray(sector.controlPoints) || sector.controlPoints.length !== 3 || sector.controlPoints.some(value => !value || !finite(value.x) || !finite(value.y))) fail('Sector creation requires finite canonical geometry');
  return sector.controlPoints.map(value => ({ x: value.x, y: value.y }));
}

/** Sector radial controls are coupled in screen coordinates, independent of the price-axis mode. */
export function sectorControlEditPoints(geometry, anchorIndex, nextPixel) {
  if (![0, 1, 2].includes(anchorIndex) || !nextPixel || !finite(nextPixel.x) || !finite(nextPixel.y)) fail('Sector edit requires index 0..2 and a finite screen point');
  const points = sectorCreationPoints(geometry);
  const originalDirections = geometry.paths.find(path => path.controlMode === 'equal_radii').controlDirections;
  const unit = (a, b, fallback) => {
    const magnitude = distance(a, b);
    if (!finite(magnitude)) fail('Sector edit screen distance must remain finite');
    return magnitude < EPSILON ? fallback : scale(subtract(b, a), 1 / magnitude);
  };
  if (anchorIndex === 2) {
    const radius = distance(points[0], nextPixel);
    if (!finite(radius)) fail('Sector edit radius must remain finite');
    const direction = unit(points[0], points[1], originalDirections?.[0] ?? point(1, 0));
    points[1] = add(points[0], scale(direction, radius));
    points[2] = { x: nextPixel.x, y: nextPixel.y };
  } else {
    points[anchorIndex] = { x: nextPixel.x, y: nextPixel.y };
    const radius = distance(points[0], points[1]);
    if (!finite(radius)) fail('Sector edit radius must remain finite');
    const firstDirection = unit(points[0], points[1], originalDirections?.[0] ?? point(1, 0));
    const fallback = point(-firstDirection.y, firstDirection.x);
    const secondDirection = unit(points[0], points[2], fallback);
    points[2] = add(points[0], scale(secondDirection, radius));
  }
  if (points.some(value => !finite(value.x) || !finite(value.y))) fail('Sector edit cannot produce nonfinite controls');
  return points;
}

const distanceToSegment = (p, a, b) => {
  const dx = b.x - a.x;
  const dy = b.y - a.y;
  const squared = dx * dx + dy * dy;
  const t = squared < EPSILON ? 0 : clamp(((p.x - a.x) * dx + (p.y - a.y) * dy) / squared, 0, 1);
  return distance(p, point(a.x + t * dx, a.y + t * dy));
};
function insidePolygon(p, points) {
  let inside = false;
  for (let i = 0, j = points.length - 1; i < points.length; j = i++) {
    const a = points[i];
    const b = points[j];
    if ((a.y > p.y) !== (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
  }
  return inside;
}

/** Handle hits take priority. Unfilled shapes only hit their boundary. */
export function hitTestDrawing(geometry, p, tolerance = 6) {
  if (!p || !finite(p.x) || !finite(p.y) || !finite(tolerance) || tolerance < 0) fail('hitTest: finite point and nonnegative tolerance required');
  if (!geometry || !Array.isArray(geometry.paths) || !Array.isArray(geometry.handles) || !Array.isArray(geometry.labels)) fail('hitTest: invalid geometry');
  for (const handle of geometry.handles) if (distance(p, handle) <= tolerance) return { hit: true, anchorIndex: handle.index };
  for (const path of geometry.paths) {
    if (path.hitTest === false) continue;
    const threshold = tolerance + (path.lineWidth ?? 0) / 2;
    const filled = path.fill && path.fill !== 'none' && path.fill !== 'transparent' && (path.opacity ?? 1) > 0;
    if ((path.opacity ?? 1) <= 0 || path.stroke === 'none' && !filled) continue;
    if (path.kind === 'path' || path.kind === 'polygon') {
      const points = path.points ?? [];
      for (let index = 1; index < points.length; index++) if (distanceToSegment(p, points[index - 1], points[index]) <= threshold) return { hit: true };
      if ((path.kind === 'polygon' || path.closed) && points.length > 2 && (distanceToSegment(p, points.at(-1), points[0]) <= threshold || filled && insidePolygon(p, points))) return { hit: true };
    } else if (path.kind === 'rect') {
      const points = [point(path.x, path.y), point(path.x + path.width, path.y), point(path.x + path.width, path.y + path.height), point(path.x, path.y + path.height)];
      if (filled && p.x >= path.x && p.x <= path.x + path.width && p.y >= path.y && p.y <= path.y + path.height) return { hit: true };
      for (let index = 0; index < 4; index++) if (distanceToSegment(p, points[index], points[(index + 1) % 4]) <= threshold) return { hit: true };
    } else if (path.kind === 'ellipse') {
      const angle = -(path.rotation ?? 0) * Math.PI / 180;
      const relative = subtract(p, point(path.cx, path.cy));
      const local = point(relative.x * Math.cos(angle) - relative.y * Math.sin(angle), relative.x * Math.sin(angle) + relative.y * Math.cos(angle));
      if (path.rx < EPSILON || path.ry < EPSILON) {
        if (distanceToSegment(local, point(-path.rx, -path.ry), point(path.rx, path.ry)) <= threshold) return { hit: true };
      } else {
        const normalized = local.x ** 2 / path.rx ** 2 + local.y ** 2 / path.ry ** 2;
        if ((filled || path.hitBackground) && normalized <= 1) return { hit: true };
        // Sample perimeter rather than a radial shortcut, which is inaccurate for narrow ellipses.
        let previous = point(path.rx, 0);
        for (let i = 1; i <= 128; i++) {
          const next = point(path.rx * Math.cos(i * Math.PI / 64), path.ry * Math.sin(i * Math.PI / 64));
          if (distanceToSegment(local, previous, next) <= threshold) return { hit: true };
          previous = next;
        }
      }
    }
  }
  for (const label of geometry.labels) {
    if ((label.opacity ?? 1) <= 0) continue;
    const lines = label.text.split('\n');
    const width = Math.max(...lines.map(line => [...line].length)) * label.fontSize * 0.65;
    if (p.x >= label.x - tolerance && p.x <= label.x + width + tolerance && p.y >= label.y - label.fontSize - tolerance && p.y <= label.y + (lines.length - 1) * label.fontSize * 1.3 + tolerance) return { hit: true };
  }
  return { hit: false };
}

function validateCollection(input) {
  let value = input;
  if (typeof input === 'string') {
    try { value = JSON.parse(input); } catch { fail('load: invalid JSON'); }
  }
  if (!object(value)) fail('load: expected {version:1, drawings:[]}');
  checkKeys(value, ['version', 'drawings', 'groups'], 'load');
  if (value.version !== 1 || !Array.isArray(value.drawings)) fail('load: expected {version:1, drawings:[]}');
  if (value.drawings.length > 10000) fail('load: at most 10000 drawings are supported');
  const ids = new Set();
  const drawings = value.drawings.map((inputDrawing, index) => {
    let drawing;
    try { drawing = validateDrawing(inputDrawing); } catch (error) { fail(`load.drawings[${index}]: ${error.message}`); }
    if (ids.has(drawing.id)) fail(`load.drawings[${index}]: duplicate id ${drawing.id}`);
    ids.add(drawing.id);
    return drawing;
  });
  return { drawings, groups: validateGroups(value.groups === undefined ? [] : value.groups, drawings) };
}

function checkIdentifier(value, path) {
  if (typeof value !== 'string' || !value.trim().length || value.length > 256) fail(`${path}: expected a nonempty string of at most 256 characters`);
  return value;
}

function validateGroups(input, drawings) {
  if (!Array.isArray(input) || input.length > 10000) fail('groups: expected an array of at most 10000 groups');
  const positions = new Map(drawings.map((drawing, index) => [drawing.id, index]));
  const groupIds = new Set();
  const groupedMembers = new Set();
  return input.map((group, index) => {
    const path = `groups[${index}]`;
    if (!object(group)) fail(`${path}: expected {id,name?,members}`);
    checkKeys(group, ['id', 'name', 'members'], path);
    checkIdentifier(group.id, `${path}.id`);
    if (groupIds.has(group.id)) fail(`${path}: duplicate group id ${group.id}`);
    if (positions.has(group.id)) fail(`${path}: group id collides with a drawing id`);
    groupIds.add(group.id);
    const name = checkText(group.name ?? '', `${path}.name`, 1024);
    if (!Array.isArray(group.members) || !group.members.length || group.members.length > drawings.length) fail(`${path}.members: expected a nonempty drawing id array`);
    let previousPosition;
    const members = group.members.map((id, memberIndex) => {
      checkIdentifier(id, `${path}.members[${memberIndex}]`);
      if (!positions.has(id)) fail(`${path}.members[${memberIndex}]: drawing does not exist`);
      if (groupedMembers.has(id)) fail(`${path}.members[${memberIndex}]: drawing already belongs to a group`);
      const position = positions.get(id);
      if (previousPosition !== undefined && position !== previousPosition + 1) fail(`${path}.members: members must follow contiguous back-to-front z-order`);
      previousPosition = position;
      groupedMembers.add(id);
      return id;
    });
    return { id: group.id, name, members };
  });
}

/** Snapshot history holds logical coordinates, and failed mutations leave all history intact. */
export class DrawingStore {
  #drawings = [];
  #groups = [];
  #undo = [];
  #redo = [];
  #historyLimit;
  constructor(initial = [], { historyLimit = 100 } = {}) {
    if (!Number.isInteger(historyLimit) || historyLimit < 1 || historyLimit > 10000) fail('historyLimit: expected integer 1..10000');
    this.#historyLimit = historyLimit;
    const state = validateCollection(Array.isArray(initial) ? { version: 1, drawings: initial } : initial);
    this.#drawings = state.drawings;
    this.#groups = state.groups;
  }
  list() { return clone(this.#drawings); }
  get(id) { const drawing = this.#drawings.find(item => item.id === id); return drawing ? clone(drawing) : undefined; }
  #state() { return { drawings: this.#drawings, groups: this.#groups }; }
  #commit(drawings, groups = this.#groups) {
    if (drawings.length > 10000) fail('store: at most 10000 drawings are supported');
    const next = { drawings, groups: validateGroups(groups, drawings) };
    if (JSON.stringify(next) === JSON.stringify(this.#state())) return false;
    this.#undo.push(clone(this.#state()));
    if (this.#undo.length > this.#historyLimit) this.#undo.shift();
    this.#redo = [];
    this.#drawings = clone(next.drawings);
    this.#groups = clone(next.groups);
    return true;
  }
  add(input, anchors, options) {
    const drawing = typeof input === 'string' ? createDrawing(input, anchors, options) : validateDrawing(input);
    if (this.#drawings.some(item => item.id === drawing.id)) fail(`add: duplicate id ${drawing.id}`);
    this.#commit([...this.#drawings, drawing]);
    return clone(drawing);
  }
  update(id, patch) {
    const index = this.#drawings.findIndex(item => item.id === id);
    if (index < 0) fail(`update: drawing ${String(id)} does not exist`);
    if (!object(patch)) fail('update: expected a patch object');
    checkKeys(patch, ['anchors', 'style', 'label', 'locked', 'hidden', 'parameters', 'ownerStudyId'], 'update');
    if (patch.style !== undefined && !object(patch.style)) fail('update.style: expected an object');
    if (patch.parameters !== undefined && !object(patch.parameters)) fail('update.parameters: expected an object');
    const old = this.#drawings[index];
    if (old.locked && patch.anchors !== undefined && JSON.stringify(patch.anchors) !== JSON.stringify(old.anchors)) throw new DrawingLockedError(id);
    if (old.locked && patch.parameters?.position !== undefined && JSON.stringify(patch.parameters.position) !== JSON.stringify(old.parameters.position)) throw new DrawingLockedError(id);
    const next = validateDrawing({ ...old, ...patch, style: patch.style === undefined ? old.style : { ...old.style, ...patch.style }, parameters: patch.parameters === undefined ? old.parameters : { ...old.parameters, ...patch.parameters } });
    const drawings = [...this.#drawings];
    drawings[index] = next;
    this.#commit(drawings);
    return clone(next);
  }
  remove(id) {
    if (!this.#drawings.some(item => item.id === id)) return false;
    const groups = this.#groups.map(group => ({ ...group, members: group.members.filter(member => member !== id) })).filter(group => group.members.length);
    this.#commit(this.#drawings.filter(item => item.id !== id), groups);
    return true;
  }
  /** Study destruction is not a drawing undo action: remove its objects from every history state. */
  removeOwnerStudy(ownerStudyId) {
    checkIdentifier(ownerStudyId, 'ownerStudyId');
    const prune = state => {
      const drawings = state.drawings.filter(drawing => drawing.ownerStudyId !== ownerStudyId);
      const existing = new Set(drawings.map(drawing => drawing.id));
      const groups = state.groups.map(group => ({ ...group, members: group.members.filter(id => existing.has(id)) })).filter(group => group.members.length);
      return { drawings, groups };
    };
    const current = prune(this.#state());
    const undo = this.#undo.map(prune);
    const redo = this.#redo.map(prune);
    const removed = this.#drawings.length - current.drawings.length;
    this.#drawings = current.drawings;
    this.#groups = current.groups;
    this.#undo = undo;
    this.#redo = redo;
    return removed;
  }
  /** Groups occupy a contiguous block in the back-to-front drawing order. */
  group(drawingIds, options = {}) {
    if (!Array.isArray(drawingIds) || !drawingIds.length || drawingIds.length > this.#drawings.length) fail('group: expected a nonempty drawing id array');
    if (!object(options)) fail('group options: expected {id?,name?}');
    checkKeys(options, ['id', 'name'], 'group options');
    const id = options.id === undefined ? `group-${globalThis.crypto?.randomUUID?.() ?? `${Date.now()}-${++sequence}`}` : options.id;
    checkIdentifier(id, 'group.id');
    if (this.#groups.some(group => group.id === id) || this.#drawings.some(drawing => drawing.id === id)) fail('group.id: already exists');
    const selectedIds = new Set();
    for (const drawingId of drawingIds) {
      checkIdentifier(drawingId, 'group member');
      if (!this.#drawings.some(drawing => drawing.id === drawingId)) fail(`group: drawing ${drawingId} does not exist`);
      if (selectedIds.has(drawingId)) fail('group: duplicate member');
      if (this.#groups.some(group => group.members.includes(drawingId))) fail(`group: drawing ${drawingId} already belongs to a group`);
      selectedIds.add(drawingId);
    }
    const members = this.#drawings.filter(drawing => selectedIds.has(drawing.id));
    const lastSelectedIndex = this.#drawings.findLastIndex(drawing => selectedIds.has(drawing.id));
    const remaining = this.#drawings.filter(drawing => !selectedIds.has(drawing.id));
    const insertIndex = this.#drawings.slice(0, lastSelectedIndex + 1).filter(drawing => !selectedIds.has(drawing.id)).length;
    remaining.splice(insertIndex, 0, ...members);
    const group = { id, name: checkText(options.name ?? '', 'group.name', 1024), members: members.map(drawing => drawing.id) };
    this.#commit(remaining, [...this.#groups, group]);
    return id;
  }
  ungroup(id) {
    if (!this.#groups.some(group => group.id === id)) return false;
    return this.#commit(this.#drawings, this.#groups.filter(group => group.id !== id));
  }
  listGroups() {
    const drawings = new Map(this.#drawings.map(drawing => [drawing.id, drawing]));
    return this.#groups.map(group => {
      const members = group.members.map(id => drawings.get(id));
      const locked = members.filter(drawing => drawing.locked).length;
      const hidden = members.filter(drawing => drawing.hidden).length;
      return { ...clone(group), locked: locked === members.length, hidden: hidden === members.length,
        lockState: locked === 0 ? 'unlocked' : locked === members.length ? 'locked' : 'mixed',
        visibilityState: hidden === 0 ? 'visible' : hidden === members.length ? 'hidden' : 'mixed' };
    });
  }
  reorder(id, to) {
    if (!['front', 'back', 'forward', 'backward'].includes(to)) fail('reorder: expected front/back/forward/backward');
    const membership = new Map();
    for (const group of this.#groups) for (const member of group.members) membership.set(member, group);
    const units = [];
    for (let index = 0; index < this.#drawings.length;) {
      const first = this.#drawings[index];
      const group = membership.get(first.id);
      const count = group?.members.length ?? 1;
      units.push({ id: group?.id ?? first.id, drawings: this.#drawings.slice(index, index + count) });
      index += count;
    }
    const index = units.findIndex(unit => unit.id === id || unit.drawings.some(drawing => drawing.id === id));
    if (index < 0) fail(`reorder: drawing or group ${String(id)} does not exist`);
    const target = to === 'front' ? units.length - 1 : to === 'back' ? 0 : to === 'forward' ? Math.min(index + 1, units.length - 1) : Math.max(index - 1, 0);
    if (index === target) return false;
    const [unit] = units.splice(index, 1);
    units.splice(target, 0, unit);
    return this.#commit(units.flatMap(item => item.drawings));
  }
  #setFlags(ids, field, value) {
    if (typeof value !== 'boolean') fail(`${field}: expected boolean`);
    return this.#commit(this.#drawings.map(drawing => ids.has(drawing.id) ? { ...drawing, [field]: value } : drawing));
  }
  setGroupLocked(id, locked = true) {
    const group = this.#groups.find(item => item.id === id);
    if (!group) fail(`setGroupLocked: group ${String(id)} does not exist`);
    return this.#setFlags(new Set(group.members), 'locked', locked);
  }
  setGroupHidden(id, hidden = true) {
    const group = this.#groups.find(item => item.id === id);
    if (!group) fail(`setGroupHidden: group ${String(id)} does not exist`);
    return this.#setFlags(new Set(group.members), 'hidden', hidden);
  }
  lockAll(locked = true) { return this.#setFlags(new Set(this.#drawings.map(drawing => drawing.id)), 'locked', locked); }
  hideAll(hidden = true) { return this.#setFlags(new Set(this.#drawings.map(drawing => drawing.id)), 'hidden', hidden); }
  canUndo() { return this.#undo.length > 0; }
  canRedo() { return this.#redo.length > 0; }
  undo() {
    if (!this.canUndo()) return false;
    this.#redo.push(clone(this.#state()));
    const state = this.#undo.pop();
    this.#drawings = state.drawings;
    this.#groups = state.groups;
    return true;
  }
  redo() {
    if (!this.canRedo()) return false;
    this.#undo.push(clone(this.#state()));
    const state = this.#redo.pop();
    this.#drawings = state.drawings;
    this.#groups = state.groups;
    return true;
  }
  serialize() { return JSON.stringify({ version: 1, drawings: this.#drawings, ...(this.#groups.length ? { groups: this.#groups } : {}) }); }
  load(input) {
    const state = validateCollection(input);
    this.#commit(state.drawings, state.groups);
    return this.list();
  }
}
