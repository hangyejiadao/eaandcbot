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
              :key="m"
              :label="m"
              :value="m"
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
            网关不支持工具调用，改为把 MT5 实时快照随消息注入给模型
          </span>
        </div>
      </template>
      <div ref="streamEl" class="stream">
        <div
          v-for="m in messages"
          :key="m.id"
          class="msg-row"
          :class="m.role"
        >
          <div class="bubble">
            <div class="msg-role">{{ m.role === 'user' ? '我' : 'AI' }}</div>
            <pre class="msg-content">{{ m.content }}</pre>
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
            <div class="msg-time">{{ m.created_at }}</div>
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
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const conversations = ref([])
const current = ref(null)
const messages = ref([])
const providers = ref([])
const skills = ref([])
const providerId = ref(null)
const model = ref('')
const skillId = ref(null)
const contextKinds = ref([])
const draft = ref('')
const sending = ref(false)
const streamEl = ref(null)
const fileInput = ref(null)
const pendingFiles = ref([])
let aborter = null

// 可切换模型在配置供应方时就确定（供应方的 models 列表），对话里只从中选。
const modelOptions = computed(() => {
  const provider = providers.value.find((p) => p.id === providerId.value)
    || providers.value.find((p) => p.enabled)
  const list = provider && provider.models && provider.models.length
    ? [...provider.models]
    : (provider && provider.model ? [provider.model] : [])
  if (model.value && !list.includes(model.value)) {
    list.unshift(model.value)
  }
  return list
})

const currentModelDetail = computed(() => {
  const provider = providers.value.find((p) => p.id === providerId.value)
    || providers.value.find((p) => p.enabled)
  if (!provider || !provider.model_details) {
    return null
  }
  return provider.model_details.find(
    (d) => d.name === (model.value || provider.model)) || null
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

async function loadConversations() {
  const resp = await client.get('/api/assistant/conversations')
  conversations.value = resp.data
}

async function loadProviders() {
  const resp = await client.get('/api/providers')
  providers.value = resp.data
}

async function loadSkills() {
  const resp = await client.get('/api/skills')
  skills.value = resp.data.filter((s) => s.enabled)
}

watch(providerId, (pid) => {
  const provider = providers.value.find((p) => p.id === pid)
    || providers.value.find((p) => p.enabled)
  if (provider) {
    model.value = provider.model || ''
  }
})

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

async function openConversation(c) {
  current.value = c
  providerId.value = c.provider_id || null
  model.value = c.model || ''
  const resp = await client.get(
    `/api/assistant/conversations/${c.id}/messages`)
  messages.value = resp.data
  await scrollDown()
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
    const userMsg = {
      id: `tmp-u-${Date.now()}`, role: 'user', content,
      attachments: files.map((f) => ({
        file_name: f.name, size: f.size,
        is_image: !!(f.type && f.type.startsWith('image/')),
      })),
      created_at: '',
    }
    const aiMsg = {
      id: `tmp-a-${Date.now()}`, role: 'assistant', content: '',
      attachments: [], created_at: '',
    }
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
          if (event.type === 'delta') {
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
          messages.value.splice(
            at, 2, doneEvent.user_message, doneEvent.assistant_message)
        }
      }
      await loadConversations()
    } catch (e) {
      if (e.name === 'AbortError') {
        // 已停止：本次在服务端不会落库，本地保留半截内容并标注
        aiMsg.content += '\n[已停止生成，本条未保存]'
      } else {
        messages.value = messages.value.filter(
          (m) => m !== userMsg && m !== aiMsg)
        draft.value = content
        ElMessage.error(e.message || '发送失败')
      }
    } finally {
      sending.value = false
      aborter = null
      await scrollDown()
    }
  } catch (e) {
    ElMessage.error(err(e, '附件上传失败'))
  }
}

onMounted(async () => {
  await loadProviders()
  await loadSkills()
  await loadConversations()
  if (conversations.value.length) {
    await openConversation(conversations.value[0])
  }
})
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
  width: 240px;
}
.model-select {
  width: 240px;
}
.skill-select {
  width: 220px;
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
.msg-time {
  font-size: 11px;
  color: var(--el-text-color-secondary);
  margin-top: 4px;
  text-align: right;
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
}
.hidden-input {
  display: none;
}
</style>
