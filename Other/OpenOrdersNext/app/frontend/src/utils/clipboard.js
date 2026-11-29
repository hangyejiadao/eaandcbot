// 复制文本到剪贴板。
// 站点是 HTTP,非安全上下文里 navigator.clipboard 不可用,
// 优先 Clipboard API,失败回退到 textarea + execCommand('copy')。
// 成功返回 true,失败返回 false(调用方负责给用户反馈)。
export async function copyText(text) {
  if (window.isSecureContext && navigator.clipboard
      && navigator.clipboard.writeText) {
    try {
      await navigator.clipboard.writeText(text)
      return true
    } catch {
      // 安全上下文里也可能被权限拒绝,继续走回退
    }
  }
  const ta = document.createElement('textarea')
  ta.value = text
  ta.style.position = 'fixed'
  ta.style.opacity = '0'
  document.body.appendChild(ta)
  ta.select()
  let ok = false
  try {
    ok = document.execCommand('copy')
  } catch {
    ok = false
  }
  document.body.removeChild(ta)
  return ok
}
