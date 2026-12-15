export const TIMEFRAMES = ['M5', 'M15', 'M30', 'H1', 'H4', 'D1', 'W1']

export const PATTERN_LABELS = {
  pinbar: 'Pinbar',
  inside_breakout: '孕线突破',
  engulfing: '吞没',
}

export const DEFAULT_PATTERN_PARAMS = {
  pinbar_min_wick_ratio: 0.55,
  pinbar_max_body_ratio: 0.35,
  pinbar_max_opposite_wick_ratio: 0.2,
  pinbar_min_wick_body_ratio: 2.0,
  inside_max_bars: 3,
  engulf_min_ratio: 1.0,
  engulf_min_body_ratio: 0.45,
}

export function patternName(p) {
  return PATTERN_LABELS[p] || p
}

export function statusLabel(s) {
  return {
    pending: '待审批',
    executing: '下单中',
    approved: '已通过并开仓',
    rejected: '已拒绝',
    expired: '已过期',
    failed: '下单失败',
  }[s] || s
}

export function statusTag(s) {
  return {
    pending: 'warning',
    executing: 'primary',
    approved: 'success',
    rejected: 'info',
    expired: 'info',
    failed: 'danger',
  }[s] || 'info'
}

export function dirLabel(d) {
  return d === 'buy' ? '仅做多' : d === 'sell' ? '仅做空' : '双向'
}

export function slModeLabel(mode) {
  return mode === 'fixed' ? '固定止损' : mode === 'atr' ? 'ATR止损' : '形态止损'
}

export function tpModeLabel(mode, val) {
  if (mode === 'none') return '不设止盈'
  if (mode === 'fixed') return `固定TP ${val}`
  return `${val}R`
}

export function buildApprovalUrl(item, baseUrl) {
  const base = (baseUrl || window.location.origin).replace(/\/+$/, '')
  return `${base}/approvals?id=${item.id}&uid=${item.approval_uid}`
}

export function errText(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}
