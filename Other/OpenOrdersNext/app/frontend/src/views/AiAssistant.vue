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
            <div class="msg-time">{{ m.created_at }}</div>
          </div>
        </div>
        <el-empty
          v-if="!messages.length"
          description="开始对话：问行情、策略配置、风险管理都可以"
        />
      </div>
      <div class="composer">
        <el-input
          v-model="draft"
          type="textarea"
          :rows="3"
          placeholder="输入消息，Enter 发送，Shift+Enter 换行"
          @keydown.enter.exact.prevent="send"
        />
        <el-button
          type="primary"
          :loading="sending"
          :disabled="!draft.trim()"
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
const providerId = ref(null)
const model = ref('')
const draft = ref('')
const sending = ref(false)
const streamEl = ref(null)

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

async function send() {
  const content = draft.value.trim()
  if (!content || sending.value) {
    return
  }
  try {
    if (!current.value) {
      await createConversation()
    }
    sending.value = true
    draft.value = ''
    const resp = await client.post(
      `/api/assistant/conversations/${current.value.id}/send`,
      { content, provider_id: providerId.value, model: model.value },
      { timeout: 150000 },
    )
    messages.value.push(resp.data.user_message, resp.data.assistant_message)
    await loadConversations()
    await scrollDown()
  } catch (e) {
    draft.value = content
    ElMessage.error(err(e, '发送失败'))
  } finally {
    sending.value = false
  }
}

onMounted(async () => {
  await loadProviders()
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
}
.provider-select {
  width: 260px;
}
.model-select {
  width: 260px;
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
.composer {
  display: flex;
  gap: 12px;
  align-items: flex-end;
  margin-top: 12px;
}
</style>
