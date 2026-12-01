import { onUnmounted, ref } from 'vue'

// 持仓实时推送连接：连后端的 /ws/positions（每 2 秒推一次
// {account, positions, pending_orders} 快照，终端异常时推 {error}），
// 断线 3 秒后自动重连，组件卸载时自动关闭。onSnapshot 收到解析后的
// 快照对象；live 表示当前是否连通，供页面显示实时状态。
export function useLivePositions(onSnapshot) {
  const live = ref(false)
  let ws = null
  let timer = null
  let closed = false
  let currentSymbol = 'XAUUSD'

  function connect(symbol) {
    if (symbol) currentSymbol = symbol
    if (timer) {
      clearTimeout(timer)
      timer = null
    }
    if (ws) {
      try { ws.close() } catch { /* 已断开 */ }
      ws = null
    }
    const proto = location.protocol === 'https:' ? 'wss:' : 'ws:'
    const url = `${proto}//${location.host}/ws/positions?symbol=${encodeURIComponent(currentSymbol)}`
    ws = new WebSocket(url)
    ws.onopen = () => { live.value = true }
    ws.onmessage = (ev) => {
      try { onSnapshot(JSON.parse(ev.data)) } catch { /* 非 JSON 帧忽略 */ }
    }
    ws.onclose = () => {
      live.value = false
      ws = null
      if (!closed) {
        timer = setTimeout(() => connect(), 3000)
      }
    }
    ws.onerror = () => {
      try { ws.close() } catch { /* 已断开 */ }
    }
  }

  onUnmounted(() => {
    closed = true
    if (timer) clearTimeout(timer)
    if (ws) {
      try { ws.close() } catch { /* 已断开 */ }
    }
  })

  return { live, connect, reconnect: connect }
}
