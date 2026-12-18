<template>
  <div v-if="auth.loggedIn" class="agent-float">
    <button
      v-if="!open"
      class="agent-fab"
      title="Agent 助手"
      aria-label="打开 Agent 助手"
      @click="toggle(true)"
    >
      <el-icon :size="26"><ChatDotRound /></el-icon>
    </button>
    <section v-else class="agent-panel" aria-label="Agent 助手">
      <header class="agent-head">
        <div>
          <div class="agent-title">Agent 助手</div>
          <div class="agent-sub">可聊天，也可指挥 TradeX（如：Tradex 切换 XAUUSD H1）</div>
        </div>
        <div class="agent-head-btns">
          <el-button text title="新对话" @click="newConversation">＋</el-button>
          <el-button text title="收缩" @click="toggle(false)">—</el-button>
        </div>
      </header>
      <div ref="msgBox" class="agent-msgs">
        <div v-if="!messages.length" class="agent-empty">
          你好，我是 Agent。问行情、查持仓，或说「Tradex 加 RSI」试试。
        </div>
        <div
          v-for="m in messages"
          :key="m.id"
          class="agent-msg"
          :class="m.role"
        >
          <details v-if="m.reasoning" class="agent-reasoning">
            <summary>思考过程</summary>
            <pre>{{ m.reasoning }}</pre>
          </details>
          <div v-if="m.tool_calls && m.tool_calls.length" class="agent-tools">
            MCP 调用 {{ m.tool_calls.length }} 次：{{ m.tool_calls.map((t) => t.name).join('、') }}
          </div>
          <div class="agent-bubble">{{ m.content || (m._streaming ? (m._status || '正在思考…') : '') }}</div>
        </div>
      </div>
      <footer class="agent-input-row">
        <el-input
          v-model="draft"
          type="textarea"
          :rows="2"
          resize="none"
          placeholder="输入消息，Enter 发送"
          :disabled="sending"
          @keydown.enter.exact.prevent="send"
        />
        <el-button type="primary" :loading="sending" @click="send">发送</el-button>
      </footer>
    </section>
  </div>
</template>

<script setup>
import { nextTick, reactive, ref } from 'vue'
import { ChatDotRound } from '@element-plus/icons-vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'
import { useAuthStore } from '../stores/auth'

// 悬浮 Agent 对话框：复用 AI 助手后端（同一会话表/默认供应方/流式），
// 用一条专属会话（标题「悬浮助手」，id 存 localStorage），在 AI 助手页
// 也能看到和续聊；不另造聊天后端。
const auth = useAuthStore()
const open = ref(false)
const messages = ref([])
const draft = ref('')
const sending = ref(false)
const msgBox = ref(null)
const CONV_KEY = 'oo_agent_float_conversation_id'
let conversationId = Number(localStorage.getItem(CONV_KEY) || 0) || null
let loaded = false

async function scrollDown() {
  await nextTick()
  if (msgBox.value) msgBox.value.scrollTop = msgBox.value.scrollHeight
}

async function ensureConversation() {
  if (conversationId) {
    try {
      const resp = await client.get(
        `/api/assistant/conversations/${conversationId}/messages`)
      messages.value = resp.data.map((m) => reactive({
        id: m.id, role: m.role, content: m.content || '',
        reasoning: m.reasoning || '', tool_calls: m.tool_calls || [],
      }))
      loaded = true
      return
    } catch (e) {
      conversationId = null
      localStorage.removeItem(CONV_KEY)
    }
  }
  const resp = await client.post('/api/assistant/conversations',
    { title: '悬浮助手' })
  conversationId = resp.data.id
  localStorage.setItem(CONV_KEY, String(conversationId))
  messages.value = []
  loaded = true
}

async function toggle(next) {
  open.value = next
  if (next && !loaded) {
    try {
      await ensureConversation()
      await scrollDown()
    } catch (e) {
      ElMessage.error('Agent 会话加载失败')
    }
  }
}

async function newConversation() {
  conversationId = null
  localStorage.removeItem(CONV_KEY)
  loaded = false
  messages.value = []
  try {
    await ensureConversation()
  } catch (e) {
    ElMessage.error('新对话创建失败')
  }
}

async function send() {
  const content = draft.value.trim()
  if (!content || sending.value) return
  draft.value = ''
  sending.value = true
  try {
    if (!loaded) await ensureConversation()
  } catch (e) {
    sending.value = false
    ElMessage.error('Agent 会话加载失败')
    return
  }
  const userMsg = reactive({
    id: `tmp-u-${Date.now()}`, role: 'user', content,
    reasoning: '', tool_calls: [],
  })
  const aiMsg = reactive({
    id: `tmp-a-${Date.now()}`, role: 'assistant', content: '',
    reasoning: '', tool_calls: [], _status: '正在连接…', _streaming: true,
  })
  messages.value.push(userMsg, aiMsg)
  await scrollDown()
  try {
    const resp = await fetch(
      `/api/assistant/conversations/${conversationId}/send-stream`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        credentials: 'same-origin',
        body: JSON.stringify({ content }),
      })
    if (!resp.ok) throw new Error(`请求失败（${resp.status}）`)
    const reader = resp.body.getReader()
    const decoder = new TextDecoder()
    let buffer = ''
    for (;;) {
      const { done, value } = await reader.read()
      if (done) break
      buffer += decoder.decode(value, { stream: true })
      let idx
      while ((idx = buffer.indexOf('\n\n')) >= 0) {
        const raw = buffer.slice(0, idx)
        buffer = buffer.slice(idx + 2)
        if (!raw.startsWith('data:')) continue
        const event = JSON.parse(raw.slice(5))
        if (event.type === 'status') aiMsg._status = event.text || ''
        else if (event.type === 'reasoning') aiMsg.reasoning += event.text
        else if (event.type === 'tool_call') {
          aiMsg._status = `正在调用 ${event.name}…`
          aiMsg.tool_calls.push({ name: event.name || '' })
        } else if (event.type === 'delta') {
          aiMsg._status = ''
          aiMsg.content += event.text
        } else if (event.type === 'done') {
          const am = event.assistant_message || {}
          aiMsg.content = am.content || aiMsg.content
          aiMsg.reasoning = am.reasoning || aiMsg.reasoning
          if (am.tool_calls && am.tool_calls.length) {
            aiMsg.tool_calls = am.tool_calls
          }
        } else if (event.type === 'error') {
          throw new Error(event.detail || '发送失败')
        }
        await scrollDown()
      }
    }
  } catch (e) {
    aiMsg.content = aiMsg.content || `发送失败：${e.message}`
  } finally {
    aiMsg._streaming = false
    aiMsg._status = ''
    sending.value = false
    await scrollDown()
  }
}
</script>

<style scoped>
.agent-float {
  position: fixed;
  right: 20px;
  bottom: 20px;
  z-index: 3000;
}
.agent-fab {
  width: 56px;
  height: 56px;
  border: none;
  border-radius: 50%;
  background: #409eff;
  color: #fff;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: 0 6px 20px rgba(0, 0, 0, 0.3);
}
.agent-fab:hover { background: #337ecc; }
.agent-panel {
  width: 380px;
  max-width: calc(100vw - 24px);
  height: 560px;
  max-height: calc(100vh - 40px);
  background: #fff;
  border-radius: 14px;
  box-shadow: 0 12px 40px rgba(0, 0, 0, 0.28);
  display: flex;
  flex-direction: column;
  overflow: hidden;
}
.agent-head {
  background: #1f2d3d;
  color: #fff;
  padding: 12px 14px;
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 8px;
}
.agent-title { font-size: 16px; font-weight: 600; }
.agent-sub { font-size: 12px; color: #bfcbd9; margin-top: 2px; }
.agent-head-btns { display: flex; }
.agent-head-btns :deep(.el-button) { color: #fff; font-size: 18px; }
.agent-msgs {
  flex: 1;
  overflow-y: auto;
  padding: 12px;
  background: #f5f7fa;
  display: flex;
  flex-direction: column;
  gap: 10px;
}
.agent-empty { color: #909399; font-size: 13px; text-align: center; margin-top: 24px; }
.agent-msg { display: flex; flex-direction: column; max-width: 88%; }
.agent-msg.user { align-self: flex-end; align-items: flex-end; }
.agent-msg.assistant { align-self: flex-start; align-items: flex-start; }
.agent-bubble {
  padding: 9px 12px;
  border-radius: 12px;
  font-size: 14px;
  line-height: 1.55;
  white-space: pre-wrap;
  word-break: break-word;
  background: #fff;
  color: #303133;
}
.agent-msg.user .agent-bubble { background: #409eff; color: #fff; }
.agent-reasoning { font-size: 12px; color: #909399; margin-bottom: 4px; max-width: 100%; }
.agent-reasoning pre { white-space: pre-wrap; max-height: 160px; overflow-y: auto; }
.agent-tools { font-size: 12px; color: #67c23a; margin-bottom: 4px; }
.agent-input-row {
  display: flex;
  gap: 8px;
  padding: 10px;
  border-top: 1px solid #ebeef5;
  align-items: flex-end;
}
.agent-input-row :deep(.el-textarea) { flex: 1; }
@media (max-width: 768px) {
  .agent-float { right: 12px; bottom: 12px; }
  .agent-panel {
    width: calc(100vw - 24px);
    height: calc(100vh - 90px);
    max-height: none;
  }
}
</style>
