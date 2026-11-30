<template>
  <div>
    <el-row :gutter="16">
      <el-col :span="12" :xs="24">
        <el-card class="block">
          <template #header>连接状态</template>
          <el-descriptions :column="1" border>
            <el-descriptions-item label="状态">
              <el-tag :type="status.connected ? 'success' : 'info'">
                {{ status.connected ? '已连接 EA' : '未连接' }}
              </el-tag>
            </el-descriptions-item>
            <el-descriptions-item label="EA 端点">
              {{ status.endpoint || '—' }}
            </el-descriptions-item>
            <el-descriptions-item label="连接时间">
              {{ status.connected_at || '—' }}
            </el-descriptions-item>
            <el-descriptions-item label="最近消息">
              {{ status.last_message_at || '—' }}
            </el-descriptions-item>
          </el-descriptions>
          <div class="actions">
            <el-button @click="loadStatus">刷新状态</el-button>
            <el-button type="primary" :loading="testing" @click="testChannel">
              测试通道（只读）
            </el-button>
          </div>
          <el-alert
            v-if="testResult"
            :title="testResult"
            :type="testOk ? 'success' : 'error'"
            show-icon
            class="alert"
          />
        </el-card>

        <el-card class="block">
          <template #header>推送策略配置到 EA</template>
          <el-form inline>
            <el-form-item label="品种">
              <el-select v-model="pushSymbol" class="w160">
                <el-option
                  v-for="c in configs"
                  :key="c.symbol"
                  :label="c.symbol"
                  :value="c.symbol"
                />
              </el-select>
            </el-form-item>
            <el-form-item>
              <el-button type="primary" :loading="pushing" @click="pushConfig">
                发送到 EA
              </el-button>
            </el-form-item>
          </el-form>
          <el-alert
            v-if="pushResult"
            :title="pushResult"
            :type="pushOk ? 'success' : 'warning'"
            show-icon
          />
        </el-card>
      </el-col>

      <el-col :span="12" :xs="24">
        <el-card class="block">
          <template #header>通信设置（保存即时生效，无需重启）</template>
          <el-form label-width="110px">
            <el-form-item label="当前令牌">
              <span>{{ settings.has_token ? settings.ws_token_masked : '未设置（不会连接 EA）' }}</span>
            </el-form-item>
            <el-form-item label="新令牌">
              <el-input
                v-model="form.ws_token"
                placeholder="留空 = 不修改；或点右侧生成"
                class="token-input"
              />
              <el-button @click="generateToken">生成新令牌</el-button>
            </el-form-item>
            <el-alert
              v-if="generatedToken"
              type="warning"
              show-icon
              class="alert"
              :title="`新令牌（只显示这一次，请抄到 EA 侧配置）：${generatedToken}`"
            />
            <el-form-item label="EA 主机">
              <el-input v-model="form.ws_host" placeholder="留空 = 127.0.0.1" />
            </el-form-item>
            <el-form-item label="EA 端口">
              <el-input-number v-model="form.ws_port" :min="0" :max="65535" />
              <span class="hint">0 = 默认 5556</span>
            </el-form-item>
            <el-form-item>
              <el-button type="primary" :loading="saving" @click="save">保存</el-button>
              <el-button type="danger" text @click="reset">清除设置</el-button>
            </el-form-item>
          </el-form>
        </el-card>

        <el-card class="block">
          <template #header>原始请求测试（诊断用）</template>
          <el-input
            v-model="rawRequest"
            placeholder="/api/GetIndicatorData?Symbol=XAUUSD"
          />
          <div class="actions">
            <el-button :loading="sending" @click="sendRaw">发送</el-button>
          </div>
          <pre v-if="rawResponse" class="raw">{{ rawResponse }}</pre>
        </el-card>
      </el-col>
    </el-row>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const status = reactive({})
const settings = reactive({})
const form = reactive({ ws_token: '', ws_host: '', ws_port: 0 })
const generatedToken = ref('')
const saving = ref(false)
const testing = ref(false)
const testResult = ref('')
const testOk = ref(false)
const configs = ref([])
const pushSymbol = ref('')
const pushing = ref(false)
const pushResult = ref('')
const pushOk = ref(false)
const rawRequest = ref('/api/GetIndicatorData?Symbol=XAUUSD')
const rawResponse = ref('')
const sending = ref(false)

function detail(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function loadStatus() {
  const resp = await client.get('/api/ea/status')
  Object.assign(status, resp.data)
}

async function loadSettings() {
  const resp = await client.get('/api/ea/settings')
  Object.assign(settings, resp.data)
  form.ws_host = resp.data.ws_host === '127.0.0.1' ? '' : resp.data.ws_host
  form.ws_port = resp.data.ws_port
}

async function loadConfigs() {
  const resp = await client.get('/api/configs')
  configs.value = resp.data
  if (resp.data.length && !pushSymbol.value) {
    pushSymbol.value = resp.data[0].symbol
  }
}

async function save() {
  const payload = { ws_host: form.ws_host, ws_port: form.ws_port }
  if (form.ws_token.trim()) {
    payload.ws_token = form.ws_token.trim()
  }
  saving.value = true
  try {
    await client.put('/api/ea/settings', payload)
    ElMessage.success('已保存，即时生效')
    form.ws_token = ''
    generatedToken.value = ''
    await loadSettings()
    await loadStatus()
  } catch (e) {
    ElMessage.error(detail(e, '保存失败'))
  } finally {
    saving.value = false
  }
}

async function generateToken() {
  await ElMessageBox.confirm(
    '生成新令牌会立即保存并生效，EA 侧必须同步改成同一令牌才能连上。继续？',
    '生成新令牌',
    { type: 'warning' },
  )
  const resp = await client.post('/api/ea/settings/generate-token')
  generatedToken.value = resp.data.token
  await loadSettings()
}

async function reset() {
  await ElMessageBox.confirm(
    '清除后没有生效令牌，站点将不再连接 EA。继续？',
    '清除设置',
    { type: 'warning' },
  )
  await client.post('/api/ea/settings/reset')
  ElMessage.success('已清除')
  generatedToken.value = ''
  await loadSettings()
  await loadStatus()
}

async function testChannel() {
  testing.value = true
  testResult.value = ''
  try {
    const resp = await client.post('/api/ea/test')
    testOk.value = true
    testResult.value = `通道正常：EA 返回 XAUUSD 指标数据（${resp.data.bytes} 字节）`
  } catch (e) {
    testOk.value = false
    testResult.value = `通道测试失败：${detail(e, '未知错误')}`
  } finally {
    testing.value = false
    await loadStatus()
  }
}

async function pushConfig() {
  if (!pushSymbol.value) {
    ElMessage.warning('先选择品种')
    return
  }
  pushing.value = true
  pushResult.value = ''
  try {
    const resp = await client.post('/api/ea/push-config', {
      symbol: pushSymbol.value,
    })
    pushOk.value = resp.data.ok
    pushResult.value = resp.data.message
  } catch (e) {
    pushOk.value = false
    pushResult.value = detail(e, '发送失败')
  } finally {
    pushing.value = false
  }
}

async function sendRaw() {
  sending.value = true
  rawResponse.value = ''
  try {
    const resp = await client.post('/api/ea/request', {
      request: rawRequest.value,
    })
    rawResponse.value = resp.data.response
  } catch (e) {
    rawResponse.value = detail(e, '发送失败')
  } finally {
    sending.value = false
  }
}

onMounted(() => {
  loadStatus()
  loadSettings()
  loadConfigs()
})
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.actions {
  margin-top: 12px;
  display: flex;
  gap: 8px;
}
.alert {
  margin-top: 12px;
}
.token-input {
  width: 260px;
  margin-right: 8px;
}
.hint {
  margin-left: 8px;
  color: #909399;
  font-size: 12.5px;
}
.w160 {
  width: 160px;
}
.raw {
  margin-top: 12px;
  font-size: 12.5px;
  white-space: pre-wrap;
  word-break: break-all;
}
</style>
