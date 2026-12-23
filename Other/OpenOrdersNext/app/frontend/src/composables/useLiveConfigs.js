import { onUnmounted, ref } from 'vue'

// SuperEa 策略配置实时同步连接：连后端的 /ws/configs，
// 建连先收当前列表快照，随后当 SuperEa 一次性策略触发停用或
// 其他标签页修改启停状态时，服务端立即推送最新列表与事件对象。
export function useLiveConfigs(onMessage) {
  const live = ref(false)
  let ws = null
  let timer = null
  let closed = false

  function connect() {
    if (timer) {
      clearTimeout(timer)
      timer = null
    }
    if (ws) {
      try { ws.close() } catch { /* 已断开 */ }
      ws = null
    }
    const proto = location.protocol === 'https:' ? 'wss:' : 'ws:'
    const url = `${proto}//${location.host}/ws/configs`
    ws = new WebSocket(url)
    ws.onopen = () => { live.value = true }
    ws.onmessage = (ev) => {
      try { onMessage(JSON.parse(ev.data)) } catch { /* 非 JSON 帧忽略 */ }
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

  return { live, connect }
}
