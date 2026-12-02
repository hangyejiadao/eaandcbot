<template>
  <div class="chat-layout">
    <el-card class="side">
      <template #header>
        会话
        <el-button class="fr" type="primary" @click="createConversation">
          新建对话
        </el-button>
      </template>
      <div
        v-for="c in conversations"
        :key="c.id"
        class="conv-item"
        :class="{ active: current && current.id === c.id }"
        @click="openConversation(c)"
      >
        <div class="conv-title">{{ c.title }}</div>
        <div class="conv-meta">
          {{ c.message_count }} 条 · {{ c.updated_at }}
        </div>
        <div class="conv-actions">
          <el-button text size="small" @click.stop="renameConversation(c)">
            重命名
          </el-button>
          <el-button text size="small" type="danger" @click.stop="removeConversation(c)">
            删除
          </el-button>
        </div>
      </div>
      <el-empty v-if="!conversations.length" description="暂无会话" />
    </el-card>

    <el-card class="main">
      <template #header>
        <div class="toolbar">
          <el-select
            v-model="providerId"
            placeholder="供应方（默认第一个启用的）"
            clearable
            class="provider-select"
          >
            <el-option
              v-for="p in providers"
              :key="p.id"
              :label="`${p.name}${p.enabled ? '' : '（停用）'}`"
              :value="p.id"
            />
          </el-select>
          <el-select
            v-model="model"
            placeholder="模型（在 AI 配置里确定可选列表）"
            clearable
            filterable
            class="model-select"
          >
            <el-option
              v-for="m in modelOptions"
              :key="m.name"
              :label="m.label"
              :value="m.name"
            />
          </el-select>
          <el-select
            v-model="reasoningEffort"
            placeholder="推理等级（自动）"
            clearable
            class="effort-select"
          >
            <el-option
              v-for="e in effortOptions"
              :key="e.value"
              :label="e.label"
              :value="e.value"
            />
          </el-select>
          <el-select
            v-model="skillId"
            placeholder="Skill（可选，随本条消息注入）"
            clearable
            class="skill-select"
          >
            <el-option
              v-for="s in skills"
              :key="s.id"
              :label="s.name"
              :value="s.id"
            />
          </el-select>
        </div>
        <div class="toolbar context-row">
          <span class="context-label">随消息附带只读上下文：</span>
          <el-checkbox-group v-model="contextKinds">
            <el-checkbox label="账户概览" value="account" />
            <el-checkbox label="当前持仓" value="positions" />
          </el-checkbox-group>
          <span class="context-hint">
            对话已启用 SSE 实时流式与 MCP 工具自主调用；如需附带本机 MT5 快照可勾选左侧
          </span>
        </div>
      </template>
      <div ref="streamEl" class="stream" @click="onStreamClick">
        <div
          v-for="m in messages"
          :key="m.id"
          class="msg-row"
          :class="m.role"
        >
          <div class="bubble">
            <div class="msg-role">{{ m.role === 'user' ? '我' : 'AI' }}</div>
            <div
              v-if="m._streaming && m._status"
              class="stream-status"
            >
              {{ m._status }}
            </div>
            <div v-if="m.reasoning" class="reasoning">
              <button
                type="button"
                class="reasoning-toggle"
                @click="toggleReasoning(m)"
              >
                <span>
                  {{ m._streaming && !m.content ? '正在思考中…' : '思考过程' }}
                  （{{ m.reasoning.length }} 字）
                </span>
                <span class="reasoning-arrow">{{ m._rOpen ? '▾' : '▸' }}</span>
              </button>
              <pre v-show="m._rOpen" class="reasoning-body">{{ m.reasoning }}</pre>
            </div>
            <div
              v-if="m.tool_calls && m.tool_calls.length"
              class="tool-calls"
            >
              <div class="tool-calls-head">
                MCP 调用过程（共 {{ m.tool_calls.length }} 次）
              </div>
              <div
                v-for="(tc, idx) in m.tool_calls"
                :key="tc.id || idx"
                class="tool-card"
              >
                <button
                  type="button"
                  class="tool-head"
                  @click="tc._open = !tc._open"
                >
                  <span
                    class="tool-badge"
                    :class="tc.status === 'running' ? 'running' : (tc.ok ? 'ok' : 'fail')"
                  >
                    {{ tc.status === 'running' ? '调用中' : (tc.ok ? '已获取' : '失败') }}
                  </span>
                  <span class="tool-title">
                    <span v-if="tc.server" class="tool-server">[{{ tc.server }}]</span>
                    {{ tc.name }}<span v-if="formatToolArgsBrief(tc.arguments)" class="tool-args-brief">({{ formatToolArgsBrief(tc.arguments) }})</span>
                  </span>
                  <span v-if="tc.mode" class="tool-mode">
                    {{ tc.mode === 'prefetch' ? '自动预拉取' : 'Agent' }}
                  </span>
                  <span v-if="tc.duration_ms" class="tool-ms">
                    {{ tc.duration_ms }}ms
                  </span>
                  <span class="tool-arrow">{{ tc._open ? '▾' : '▸' }}</span>
                </button>
                <div v-show="tc._open" class="tool-detail">
                  <div class="tool-sec-label">调用参数</div>
                  <pre class="tool-pre">{{ formatToolArgs(tc.arguments) }}</pre>
                  <template v-if="tc.status !== 'running'">
                    <div class="tool-sec-label">返回结果</div>
                    <pre class="tool-pre">{{ tc.result || '(空)' }}</pre>
                  </template>
                </div>
              </div>
            </div>
            <div
              v-if="m._streaming && !m.content && !m.reasoning && !(m.tool_calls && m.tool_calls.length) && !m._status"
              class="thinking-placeholder"
            >
              正在读取数据 / 思考中…
            </div>
            <div
              v-if="m.role === 'assistant'"
              class="md-body"
              v-html="renderMarkdown(m.content)"
            />
            <pre v-else class="msg-content">{{ m.content }}</pre>
            <div v-if="m.attachments && m.attachments.length" class="att-list">
              <template
                v-for="a in m.attachments"
                :key="a.id || a.file_name"
              >
                <a
                  v-if="a.is_image && a.id"
                  class="att-img-link"
                  :href="`/api/assistant/attachments/${a.id}`"
                  target="_blank"
                >
                  <img
                    class="att-img"
                    :src="`/api/assistant/attachments/${a.id}`"
                    :alt="a.file_name"
                  />
                </a>
                <a
                  v-else
                  class="att-chip"
                  :href="a.id ? `/api/assistant/attachments/${a.id}` : undefined"
                  target="_blank"
                >
                  {{ a.is_image ? '图片' : '附件' }} · {{ a.file_name }}
                </a>
              </template>
            </div>
            <div class="msg-foot">
              <button
                v-if="m.role === 'assistant' && m.content"
                type="button"
                class="copy-msg-btn"
                @click="copyMessage(m)"
              >
                复制
              </button>
              <span class="msg-time">{{ m.created_at }}</span>
            </div>
          </div>
        </div>
        <el-empty
          v-if="!messages.length"
          description="开始对话：问行情、策略配置、风险管理都可以"
        />
      </div>
      <div v-if="pendingFiles.length" class="pending-row">
        <el-tag
          v-for="(f, i) in pendingFiles"
          :key="i"
          closable
          @close="pendingFiles.splice(i, 1)"
        >
          {{ f.name }}
        </el-tag>
      </div>
      <el-alert
        v-if="multimodalWarning"
        type="warning"
        show-icon
        :closable="false"
        :title="multimodalWarning"
        class="mm-alert"
      />
      <div class="composer" @paste="onPaste">
        <input
          ref="fileInput"
          type="file"
          multiple
          accept="image/png,image/jpeg,image/gif,image/webp,.pdf,.txt,.md"
          class="hidden-input"
          @change="onFilePicked"
        />
        <el-button @click="fileInput.click()">附件</el-button>
        <el-input
          v-model="draft"
          type="textarea"
          :rows="3"
          placeholder="输入消息，Enter 发送，Shift+Enter 换行；可粘贴图片或点「附件」加文件"
          @keydown.enter.exact.prevent="send"
        />
        <el-button
          v-if="sending"
          type="danger"
          @click="stop"
        >
          停止生成
        </el-button>
        <el-button
          v-else
          type="primary"
          :disabled="!draft.trim() && !pendingFiles.length"
          @click="send"
        >
          发送
        </el-button>
      </div>
    </el-card>
  </div>
</template>

<script setup>
import { computed, nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import { copyText } from '../utils/clipboard'
import { renderMarkdown } from '../utils/markdown'
import 'highlight.js/styles/github.css'

const ALL_EFFORT_OPTIONS = [
  { value: 'none', label: 'none（关闭思考）' },
  { value: 'minimal', label: 'minimal（极低）' },
  { value: 'low', label: 'low（低）' },
  { value: 'medium', label: 'medium（中）' },
  { value: 'high', label: 'high（高）' },
  { value: 'xhigh', label: 'xhigh（超高）' },
  { value: 'max', label: 'max（最大）' },
  { value: 'ultra', label: 'ultra（极致）' },
]

const conversations = ref([])
const current = ref(null)
const messages = ref([])
const providers = ref([])
const skills = ref([])
const providerId = ref(null)
const model = ref('')
const reasoningEffort = ref('')
const skillId = ref(null)
const contextKinds = ref([])
const draft = ref('')
const sending = ref(false)
const streamEl = ref(null)
const fileInput = ref(null)
const pendingFiles = ref([])
let aborter = null

// 预选口径与后端解析一致：显式选择 > 默认供应方（is_default 且
// 启用）> 第一个启用的，进页面就预选好，聊天时不用每次手动选。
function preferredProvider() {
  return providers.value.find((p) => p.is_default && p.enabled)
    || providers.value.find((p) => p.enabled)
    || null
}

function activeProvider() {
  return providers.value.find((p) => p.id === providerId.value)
    || preferredProvider()
}

function formatContextBadge(ctx) {
  const n = Number(ctx || 0)
  if (!n || n <= 0) return ''
  if (n >= 1000000) return `${Math.round(n / 100000) / 10}M`
  if (n >= 1000) return `${Math.round(n / 1000)}K`
  return String(n)
}

// 可切换模型在配置供应方时就确定（供应方的 models/model_details 列表），对话里只从中选。
const modelOptions = computed(() => {
  const provider = activeProvider()
  const detailsByName = new Map(
    ((provider && provider.model_details) || []).map((d) => [d.name, d]))
  const list = provider && provider.models && provider.models.length
    ? [...provider.models]
    : (provider && provider.model ? [provider.model] : [])
  if (model.value && !list.includes(model.value)) {
    list.unshift(model.value)
  }
  return list.map((name) => {
    const d = detailsByName.get(name)
    const display = (d && d.display_name) ? d.display_name : name
    const ctxTag = d && d.context_window ? ` [${formatContextBadge(d.context_window)}]` : ''
    const label = display !== name
      ? `${display} (${name})${ctxTag}`
      : `${name}${ctxTag}`
    return { name, label }
  })
})

const currentModelDetail = computed(() => {
  const provider = activeProvider()
  if (!provider || !provider.model_details) {
    return null
  }
  return provider.model_details.find(
    (d) => d.name === (model.value || provider.model)) || null
})

const effortOptions = computed(() => {
  const detail = currentModelDetail.value
  const configured = (detail && Array.isArray(detail.reasoning_efforts)
    && detail.reasoning_efforts.length)
    ? detail.reasoning_efforts
    : null
  const items = configured
    ? ALL_EFFORT_OPTIONS.filter((o) => configured.includes(o.value))
    : ALL_EFFORT_OPTIONS
  const defaultNote = (detail && detail.default_reasoning_effort)
    ? `自动（默认 ${detail.default_reasoning_effort}）`
    : '自动（不指定）'
  return [{ value: '', label: defaultNote }, ...items]
})

const multimodalWarning = computed(() => {
  const hasImage = pendingFiles.value.some(
    (f) => f.type && f.type.startsWith('image/'))
  if (!hasImage || !currentModelDetail.value
    || currentModelDetail.value.multimodal) {
    return ''
  }
  return `当前模型「${currentModelDetail.value.name}」未标记为多模态，` +
    '带图片发送会被拦截；请换多模态模型，或在「AI 配置」里对该模型' +
    '点「自动检测」/手动标记多模态。'
})

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

// 代码块头部「复制」按钮是 v-html 注入的,统一在消息区容器上做事件委托
async function onStreamClick(event) {
  const btn = event.target.closest('.code-copy-btn')
  if (!btn) {
    return
  }
  const block = btn.closest('.code-block')
  const code = block && block.querySelector('code')
  if (!code) {
    return
  }
  if (await copyText(code.textContent)) {
    ElMessage.success('已复制')
  } else {
    ElMessage.error('复制失败')
  }
}

// 复制整条助手消息的原始文本
async function copyMessage(m) {
  if (await copyText(m.content)) {
    ElMessage.success('已复制')
  } else {
    ElMessage.error('复制失败')
  }
}

async function loadConversations() {
  const resp = await client.get('/api/assistant/conversations')
  conversations.value = resp.data
}

async function loadProviders() {
  const resp = await client.get('/api/providers')
  providers.value = resp.data
  if (!providerId.value) {
    const provider = preferredProvider()
    if (provider) {
      providerId.value = provider.id
    }
  }
}

async function loadSkills() {
  const resp = await client.get('/api/skills')
  skills.value = resp.data.filter((s) => s.enabled)
}

watch(providerId, (pid) => {
  const provider = providers.value.find((p) => p.id === pid)
    || preferredProvider()
  if (!provider) {
    return
  }
  // 当前模型仍在新供应方的可选列表里就保留（如打开带模型的
  // 会话），否则切到该供应方的默认模型。
  const options = provider.models && provider.models.length
    ? provider.models
    : (provider.model ? [provider.model] : [])
  if (!options.includes(model.value)) {
    model.value = provider.model || ''
  }
})

watch(currentModelDetail, (detail) => {
  if (!detail) {
    reasoningEffort.value = ''
    return
  }
  const allowed = Array.isArray(detail.reasoning_efforts)
    ? detail.reasoning_efforts
    : []
  const def = detail.default_reasoning_effort || ''
  if (def) {
    reasoningEffort.value = def
  } else if (reasoningEffort.value && allowed.length
    && !allowed.includes(reasoningEffort.value)) {
    reasoningEffort.value = ''
  }
}, { immediate: true })

async function scrollDown() {
  await nextTick()
  if (streamEl.value) {
    streamEl.value.scrollTop = streamEl.value.scrollHeight
  }
}

async function createConversation() {
  const resp = await client.post('/api/assistant/conversations', {})
  await loadConversations()
  await openConversation(resp.data)
}

function toggleReasoning(m) {
  m._rOpen = !m._rOpen
  m._rUserToggled = true
}

function formatToolArgs(args) {
  if (!args || (typeof args === 'object' && !Object.keys(args).length)) {
    return '{}'
  }
  try {
    return JSON.stringify(args, null, 2)
  } catch (e) {
    return String(args)
  }
}

function formatToolArgsBrief(args) {
  if (!args || typeof args !== 'object') {
    return ''
  }
  const entries = Object.entries(args)
    .filter(([k]) => !k.startsWith('datetime_'))
    .slice(0, 3)
    .map(([k, v]) => `${k}=${typeof v === 'string' ? v : JSON.stringify(v)}`)
  return entries.join(', ')
}

function normalizeToolCalls(list, prevList = []) {
  const prevOpen = new Map((prevList || []).map((t) => [t.id, !!t._open]))
  return (list || []).map((t, i) => ({
    ...t,
    id: t.id || `tc-${i}`,
    status: t.status || 'done',
    ok: t.ok !== false,
    _open: prevOpen.get(t.id) || false,
  }))
}

async function openConversation(c) {
  current.value = c
  const provider = providers.value.find((p) => p.id === c.provider_id)
    || preferredProvider()
  providerId.value = provider ? provider.id : null
  model.value = c.model || (provider ? provider.model || '' : '')
  const resp = await client.get(
    `/api/assistant/conversations/${c.id}/messages`)
  const list = resp.data.map((m) => ({
    ...m,
    reasoning: m.reasoning || '',
    tool_calls: normalizeToolCalls(m.tool_calls),
    _rOpen: false,
    _rUserToggled: false,
  }))
  // 默认展开当前会话最新一条带思考过程的助手回复，历史更早消息折叠可点开
  for (let i = list.length - 1; i >= 0; i -= 1) {
    if (list[i].role === 'assistant' && list[i].reasoning) {
      list[i]._rOpen = true
      break
    }
  }
  messages.value = list
  await scrollDown()
}

// 同老 ai-assistant.js：静默刷新当前会话的消息（不重置供应方/模型
// 选择、不强制滚动），接住定时任务等其他来源写入的新消息，同时保留
// 已有消息的思考过程与工具调用展开/折叠状态。
async function refreshCurrentMessages() {
  if (!current.value) return
  const prevMap = new Map(messages.value.map((m) => [m.id, m]))
  const resp = await client.get(
    `/api/assistant/conversations/${current.value.id}/messages`)
  messages.value = resp.data.map((m) => {
    const prev = prevMap.get(m.id)
    const rawTools = (m.tool_calls && m.tool_calls.length)
      ? m.tool_calls
      : (prev && prev.tool_calls) || []
    return {
      ...m,
      reasoning: m.reasoning || (prev && prev.reasoning) || '',
      tool_calls: normalizeToolCalls(rawTools, prev && prev.tool_calls),
      _rOpen: prev ? !!prev._rOpen : false,
      _rUserToggled: prev ? !!prev._rUserToggled : false,
    }
  })
}

async function renameConversation(c) {
  const result = await ElMessageBox.prompt('新的会话标题', '重命名', {
    inputValue: c.title,
  })
  await client.put(`/api/assistant/conversations/${c.id}`, {
    title: result.value,
  })
  await loadConversations()
}

async function removeConversation(c) {
  await ElMessageBox.confirm(`删除会话「${c.title}」及其全部消息？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/assistant/conversations/${c.id}`)
  if (current.value && current.value.id === c.id) {
    current.value = null
    messages.value = []
  }
  await loadConversations()
}

function onFilePicked(event) {
  for (const file of event.target.files) {
    pendingFiles.value.push(file)
  }
  event.target.value = ''
}

function onPaste(event) {
  const files = event.clipboardData && event.clipboardData.files
  if (files && files.length) {
    for (const file of files) {
      pendingFiles.value.push(file)
    }
    event.preventDefault()
  }
}

function fileToBase64(file) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader()
    reader.onload = () => resolve(String(reader.result).split(',')[1])
    reader.onerror = reject
    reader.readAsDataURL(file)
  })
}

function stop() {
  if (aborter) {
    aborter.abort()
  }
}

async function send() {
  const content = draft.value.trim()
  if ((!content && !pendingFiles.value.length) || sending.value) {
    return
  }
  try {
    if (!current.value) {
      await createConversation()
    }
    const files = [...pendingFiles.value]
    const attachmentIds = []
    for (const file of files) {
      const base64 = await fileToBase64(file)
      const resp = await client.post('/api/assistant/attachments', {
        file_name: file.name, content_base64: base64,
      })
      attachmentIds.push(resp.data.staged_id)
    }
    pendingFiles.value = []
    draft.value = ''
    sending.value = true
    const userMsg = reactive({
      id: `tmp-u-${Date.now()}`, role: 'user', content,
      attachments: files.map((f) => ({
        file_name: f.name, size: f.size,
        is_image: !!(f.type && f.type.startsWith('image/')),
      })),
      created_at: '',
    })
    const aiMsg = reactive({
      id: `tmp-a-${Date.now()}`, role: 'assistant', content: '',
      reasoning: '', tool_calls: [], _status: '正在建立连接…',
      _rOpen: true, _rUserToggled: false, _streaming: true,
      attachments: [], created_at: '',
    })
    let reasoningText = ''
    messages.value.push(userMsg, aiMsg)
    await scrollDown()
    aborter = new AbortController()
    try {
      const resp = await fetch(
        `/api/assistant/conversations/${current.value.id}/send-stream`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          credentials: 'same-origin',
          body: JSON.stringify({
            content,
            provider_id: providerId.value,
            model: model.value,
            reasoning_effort: reasoningEffort.value,
            skill_id: skillId.value,
            attachment_ids: attachmentIds,
            include_context: contextKinds.value,
          }),
          signal: aborter.signal,
        })
      if (!resp.ok) {
        let detail = `请求失败（${resp.status}）`
        try {
          const data = await resp.json()
          if (data.detail) {
            detail = data.detail
          }
        } catch (e) { /* 非 JSON 错误体时用默认文案 */ }
        if (resp.status === 401) {
          window.location.href = '/login'
        }
        throw new Error(detail)
      }
      const reader = resp.body.getReader()
      const decoder = new TextDecoder()
      let buffer = ''
      let doneEvent = null
      let errorEvent = null
      for (;;) {
        const { done, value } = await reader.read()
        if (done) {
          break
        }
        buffer += decoder.decode(value, { stream: true })
        let idx
        while ((idx = buffer.indexOf('\n\n')) >= 0) {
          const raw = buffer.slice(0, idx)
          buffer = buffer.slice(idx + 2)
          if (!raw.startsWith('data:')) {
            continue
          }
          const event = JSON.parse(raw.slice(5))
          if (event.type === 'status') {
            aiMsg._status = event.text || ''
            await scrollDown()
          } else if (event.type === 'reasoning') {
            aiMsg._status = ''
            reasoningText += event.text
            aiMsg.reasoning = reasoningText
            if (!aiMsg._rUserToggled) {
              aiMsg._rOpen = true
            }
            await scrollDown()
          } else if (event.type === 'tool_call') {
            aiMsg._status = `正在调用 MCP 工具 ${event.name}…`
            aiMsg.tool_calls.push(reactive({
              id: event.id || `tc-${aiMsg.tool_calls.length}`,
              server: event.server || '',
              name: event.name || '',
              arguments: event.arguments || {},
              mode: event.mode || 'agent',
              duration_ms: 0,
              status: 'running',
              ok: null,
              result: '',
              _open: false,
            }))
            await scrollDown()
          } else if (event.type === 'tool_result') {
            aiMsg._status = 'MCP 数据已返回，模型继续分析…'
            const hit = aiMsg.tool_calls.find((t) => t.id === event.id)
            if (hit) {
              hit.status = 'done'
              hit.ok = !!event.ok
              hit.result = event.result || ''
              if (event.duration_ms) hit.duration_ms = event.duration_ms
              if (event.mode) hit.mode = event.mode
              if (event.server) hit.server = event.server
              if (event.name) hit.name = event.name
            } else {
              aiMsg.tool_calls.push(reactive({
                id: event.id || `tc-${aiMsg.tool_calls.length}`,
                server: event.server || '',
                name: event.name || '',
                arguments: {},
                mode: event.mode || 'agent',
                duration_ms: event.duration_ms || 0,
                status: 'done',
                ok: !!event.ok,
                result: event.result || '',
                _open: false,
              }))
            }
            await scrollDown()
          } else if (event.type === 'delta') {
            aiMsg._status = ''
            aiMsg.content += event.text
            await scrollDown()
          } else if (event.type === 'done') {
            doneEvent = event
          } else if (event.type === 'error') {
            errorEvent = event
          }
        }
      }
      if (errorEvent) {
        throw new Error(errorEvent.detail || '发送失败')
      }
      if (doneEvent) {
        const at = messages.value.indexOf(userMsg)
        if (at >= 0) {
          const finalReasoning = doneEvent.assistant_message.reasoning || reasoningText
          const finalTools = (doneEvent.assistant_message.tool_calls
            && doneEvent.assistant_message.tool_calls.length)
            ? doneEvent.assistant_message.tool_calls
            : aiMsg.tool_calls
          const finalAssistant = {
            ...doneEvent.assistant_message,
            reasoning: finalReasoning,
            tool_calls: normalizeToolCalls(finalTools, aiMsg.tool_calls),
            _status: '',
            _rOpen: finalReasoning ? (aiMsg._rUserToggled ? aiMsg._rOpen : true) : false,
            _rUserToggled: aiMsg._rUserToggled,
            _streaming: false,
          }
          messages.value.splice(
            at, 2, doneEvent.user_message, finalAssistant)
        }
      }
      await loadConversations()
    } catch (e) {
      if (e.name === 'AbortError') {
        // 已停止：本次在服务端不会落库，本地保留半截内容并标注
        aiMsg._streaming = false
        aiMsg.content += '\n[已停止生成，本条未保存]'
      } else {
        messages.value = messages.value.filter(
          (m) => m !== userMsg && m !== aiMsg)
        draft.value = content
        ElMessage.error(e.message || '发送失败')
      }
    } finally {
      aiMsg._streaming = false
      sending.value = false
      aborter = null
      await scrollDown()
    }
  } catch (e) {
    ElMessage.error(err(e, '附件上传失败'))
  }
}

let refreshTimer = null
onMounted(async () => {
  await loadProviders()
  await loadSkills()
  await loadConversations()
  if (conversations.value.length) {
    await openConversation(conversations.value[0])
  }
  // 页面可见、未在发送且有打开的会话时，每 10 秒静默刷新消息。
  refreshTimer = setInterval(() => {
    if (document.visibilityState === 'visible' && !sending.value
        && current.value) {
      refreshCurrentMessages().catch(() => {})
    }
  }, 10000)
})
onUnmounted(() => { if (refreshTimer) clearInterval(refreshTimer) })
</script>

<style scoped>
.chat-layout {
  display: flex;
  gap: 16px;
  align-items: stretch;
}
.side {
  width: 300px;
  flex-shrink: 0;
}
.main {
  flex: 1;
  display: flex;
  flex-direction: column;
}
.fr {
  float: right;
}
.conv-item {
  padding: 10px 12px;
  border-radius: 8px;
  cursor: pointer;
  margin-bottom: 6px;
}
.conv-item:hover {
  background: var(--el-fill-color-light);
}
.conv-item.active {
  background: var(--el-color-primary-light-9);
}
.conv-title {
  font-weight: 600;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.conv-meta {
  color: var(--el-text-color-secondary);
  font-size: 12px;
  margin-top: 2px;
}
.conv-actions {
  margin-top: 2px;
}
.toolbar {
  display: flex;
  gap: 12px;
  flex-wrap: wrap;
}
.provider-select {
  width: 200px;
}
.model-select {
  width: 240px;
}
.effort-select {
  width: 170px;
}
.skill-select {
  width: 200px;
}
.context-row {
  margin-top: 8px;
  align-items: center;
}
.context-label {
  font-size: 13px;
  color: var(--el-text-color-secondary);
}
.context-hint {
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.stream {
  height: 480px;
  overflow-y: auto;
  padding: 8px 4px;
}
.reasoning {
  margin-bottom: 8px;
  border-left: 3px solid var(--el-color-primary-light-5);
  background: rgba(144, 147, 153, 0.08);
  border-radius: 0 6px 6px 0;
  padding: 6px 10px;
}
.reasoning-toggle {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  border: none;
  background: none;
  padding: 0;
  font-size: 12px;
  font-weight: 500;
  color: #606266;
  cursor: pointer;
}
.reasoning-toggle:hover {
  color: var(--el-color-primary);
}
.reasoning-arrow {
  font-size: 12px;
}
.reasoning-body {
  margin: 6px 0 2px;
  max-height: 280px;
  overflow-y: auto;
  font-size: 12px;
  line-height: 1.55;
  color: #606266;
  white-space: pre-wrap;
  word-break: break-word;
  font-family: inherit;
}
.thinking-placeholder,
.stream-status {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  margin-bottom: 6px;
}
.tool-calls {
  display: flex;
  flex-direction: column;
  gap: 6px;
  margin-bottom: 8px;
}
.tool-calls-head {
  font-size: 11px;
  font-weight: 600;
  color: var(--el-text-color-secondary);
}
.tool-card {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  background: var(--el-bg-color);
  overflow: hidden;
}
.tool-head {
  width: 100%;
  display: flex;
  align-items: center;
  gap: 6px;
  border: none;
  background: transparent;
  padding: 5px 8px;
  font-size: 12px;
  color: var(--el-text-color-regular);
  cursor: pointer;
  text-align: left;
}
.tool-head:hover {
  background: var(--el-fill-color-light);
}
.tool-badge {
  font-size: 11px;
  padding: 1px 6px;
  border-radius: 10px;
  flex-shrink: 0;
}
.tool-badge.running {
  background: var(--el-color-warning-light-9);
  color: var(--el-color-warning-dark-2);
}
.tool-badge.ok {
  background: var(--el-color-success-light-9);
  color: var(--el-color-success-dark-2);
}
.tool-badge.fail {
  background: var(--el-color-danger-light-9);
  color: var(--el-color-danger-dark-2);
}
.tool-title {
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
}
.tool-server {
  color: var(--el-text-color-secondary);
  margin-right: 4px;
  font-family: inherit;
}
.tool-args-brief {
  color: var(--el-text-color-secondary);
  font-weight: 400;
  margin-left: 2px;
}
.tool-mode {
  font-size: 11px;
  padding: 0 5px;
  border-radius: 4px;
  background: var(--el-fill-color);
  color: var(--el-text-color-secondary);
  flex-shrink: 0;
}
.tool-ms {
  font-size: 11px;
  color: var(--el-text-color-secondary);
  flex-shrink: 0;
}
.tool-arrow {
  color: var(--el-text-color-secondary);
  flex-shrink: 0;
}
.tool-detail {
  border-top: 1px solid var(--el-border-color-lighter);
  padding: 6px 8px;
  background: var(--el-fill-color-blank);
}
.tool-sec-label {
  font-size: 11px;
  color: var(--el-text-color-secondary);
  margin: 4px 0 2px;
}
.tool-sec-label:first-child {
  margin-top: 0;
}
.tool-pre {
  margin: 0;
  padding: 6px 8px;
  border-radius: 4px;
  background: var(--el-fill-color-light);
  font-size: 11px;
  line-height: 1.45;
  max-height: 200px;
  overflow: auto;
  white-space: pre-wrap;
  word-break: break-word;
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
}
.msg-row {
  display: flex;
  margin-bottom: 12px;
}
.msg-row.user {
  justify-content: flex-end;
}
.bubble {
  max-width: 78%;
  padding: 10px 14px;
  border-radius: 10px;
  background: var(--el-fill-color-light);
}
.msg-row.user .bubble {
  background: var(--el-color-primary-light-9);
}
.msg-role {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  margin-bottom: 4px;
}
.msg-content {
  margin: 0;
  white-space: pre-wrap;
  word-break: break-word;
  font-family: inherit;
}
.msg-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: 4px;
  min-height: 16px;
}
.copy-msg-btn {
  border: none;
  background: none;
  padding: 0;
  font-size: 12px;
  color: var(--el-color-primary);
  cursor: pointer;
}
.copy-msg-btn:hover {
  text-decoration: underline;
}
.msg-time {
  font-size: 11px;
  color: var(--el-text-color-secondary);
  margin-left: auto;
  text-align: right;
}
/* 助手消息的 Markdown 渲染区(v-html 内容没有 scoped 属性,必须 :deep) */
.md-body {
  word-break: break-word;
  line-height: 1.6;
}
.md-body :deep(> :first-child) {
  margin-top: 0;
}
.md-body :deep(> :last-child) {
  margin-bottom: 0;
}
.md-body :deep(p) {
  margin: 6px 0;
}
.md-body :deep(h1),
.md-body :deep(h2),
.md-body :deep(h3),
.md-body :deep(h4),
.md-body :deep(h5),
.md-body :deep(h6) {
  margin: 12px 0 6px;
  line-height: 1.35;
}
.md-body :deep(h1) {
  font-size: 1.35em;
}
.md-body :deep(h2) {
  font-size: 1.22em;
}
.md-body :deep(h3) {
  font-size: 1.12em;
}
.md-body :deep(h4),
.md-body :deep(h5),
.md-body :deep(h6) {
  font-size: 1em;
}
.md-body :deep(ul),
.md-body :deep(ol) {
  margin: 6px 0;
  padding-left: 22px;
}
.md-body :deep(li) {
  margin: 2px 0;
}
.md-body :deep(a) {
  color: var(--el-color-primary);
  text-decoration: none;
}
.md-body :deep(a:hover) {
  text-decoration: underline;
}
.md-body :deep(blockquote) {
  margin: 8px 0;
  padding: 2px 12px;
  border-left: 3px solid var(--el-border-color);
  color: var(--el-text-color-secondary);
}
.md-body :deep(hr) {
  border: none;
  border-top: 1px solid var(--el-border-color);
  margin: 12px 0;
}
.md-body :deep(img) {
  max-width: 100%;
}
.md-body :deep(code) {
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-size: 0.88em;
  background: var(--el-fill-color);
  padding: 1px 5px;
  border-radius: 4px;
}
.md-body :deep(table) {
  border-collapse: collapse;
  margin: 8px 0;
  display: block;
  overflow-x: auto;
}
.md-body :deep(th),
.md-body :deep(td) {
  border: 1px solid var(--el-border-color);
  padding: 4px 10px;
  text-align: left;
}
.md-body :deep(th) {
  background: var(--el-fill-color-light);
}
.md-body :deep(.code-block) {
  margin: 8px 0;
  border: 1px solid var(--el-border-color);
  border-radius: 8px;
  overflow: hidden;
}
.md-body :deep(.code-block-head) {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 4px 10px;
  background: var(--el-fill-color);
  border-bottom: 1px solid var(--el-border-color);
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.md-body :deep(.code-copy-btn) {
  border: none;
  background: none;
  padding: 0;
  font-size: 12px;
  color: var(--el-color-primary);
  cursor: pointer;
}
.md-body :deep(.code-copy-btn:hover) {
  text-decoration: underline;
}
.md-body :deep(.code-block pre) {
  margin: 0;
  padding: 10px 12px;
  overflow-x: auto;
  background: #f6f8fa;
}
.md-body :deep(.code-block pre code) {
  background: transparent;
  padding: 0;
  border-radius: 0;
  font-size: 13px;
  line-height: 1.55;
}
.att-list {
  margin-top: 6px;
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
}
.att-chip {
  font-size: 12px;
  padding: 2px 8px;
  border-radius: 10px;
  background: var(--el-fill-color);
  color: var(--el-color-primary);
  text-decoration: none;
}
.att-img-link {
  display: block;
  line-height: 0;
}
.att-img {
  max-width: 320px;
  width: 100%;
  height: auto;
  border-radius: 8px;
}
.pending-row {
  display: flex;
  gap: 6px;
  flex-wrap: wrap;
  margin-top: 10px;
}
.mm-alert {
  margin-top: 10px;
}
.composer {
  display: flex;
  gap: 12px;
  align-items: flex-end;
  margin-top: 12px;
  width: 100%;
}
/* 输入区铺满整行:附件靠左、发送靠右,中间输入框弹性占满剩余宽度 */
.composer :deep(.el-textarea) {
  flex: 1 1 auto;
  min-width: 0;
}
.composer :deep(.el-button) {
  flex: 0 0 auto;
}
.hidden-input {
  display: none;
}
@media (max-width: 768px) {
  .chat-layout {
    flex-direction: column;
    gap: 12px;
    /* 铺满屏宽:负边距抵消 el-main 手机端 12px 内边距,顶部留 8px */
    margin: -4px -12px -12px;
  }
  /* 卡片贴边:去圆角与左右边框,卡身内边距收窄,把屏宽让给内容与输入区 */
  .main,
  .side {
    border-radius: 0;
    border-left: none;
    border-right: none;
  }
  .side :deep(.el-card__body) {
    padding: 12px 10px;
  }
  /* 聊天区提到最前并占满一屏:百分比高度在该嵌套下解析不到确定值
     会塌成内容高,故直接按视口定高(顶栏 60px + 顶部留白 8px
     + 余量 4px);一进页面输入框就在眼前、直接能发;
     会话列表排到下方,下滑才出现 */
  .main {
    order: 1;
    width: 100%;
    min-width: 0;
    flex: none;
    height: calc(100dvh - 72px);
  }
  .toolbar {
    gap: 8px;
    margin-bottom: 8px;
  }
  .context-row {
    margin-top: 0;
  }
  .context-hint {
    display: none;
  }
  .side {
    order: 2;
    width: 100%;
    flex-shrink: 0;
    max-height: 38vh;
    overflow-y: auto;
  }
  /* 主卡内部:消息流弹性伸缩,输入框恒定落在卡片底部 */
  .main :deep(.el-card__body) {
    display: flex;
    flex-direction: column;
    flex: 1;
    min-height: 0;
    padding: 12px 10px;
  }
  .stream {
    flex: 1;
    height: auto;
    min-height: 0;
  }
  /* 工具栏收紧:供应方/模型并排,推理等级/Skill 并排 */
  .provider-select,
  .model-select,
  .effort-select,
  .skill-select {
    flex: 1 1 44%;
    width: auto;
  }
  .bubble {
    max-width: 90%;
  }
  .composer {
    gap: 8px;
  }
  /* 手机端按钮收窄,把宽度尽量让给中间输入框 */
  .composer :deep(.el-button) {
    padding-left: 10px;
    padding-right: 10px;
  }
}
</style>
