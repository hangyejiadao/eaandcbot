<template>
  <div>
    <el-card class="block">
      <template #header>微信机器人（腾讯官方 iLink 协议）</template>
      <div v-if="account.bot_id">
        <el-descriptions :column="2" border>
          <el-descriptions-item label="机器人">{{ account.bot_id }}</el-descriptions-item>
          <el-descriptions-item label="状态">
            <el-tag v-if="account.status === 'connected'" type="success">已连接</el-tag>
            <el-tag v-else-if="account.status === 'expired'" type="danger">登录态失效，需重新扫码</el-tag>
            <el-tag v-else type="info">已暂停</el-tag>
          </el-descriptions-item>
          <el-descriptions-item label="白名单用户">{{ account.allowed_user_id }}</el-descriptions-item>
          <el-descriptions-item label="最近轮询">{{ account.last_poll_at || '—' }}</el-descriptions-item>
          <el-descriptions-item label="最近错误">{{ account.last_error || '—' }}</el-descriptions-item>
          <el-descriptions-item label="接收开关">
            <el-switch v-model="settings.enabled" @change="saveSettings" />
          </el-descriptions-item>
        </el-descriptions>
        <el-form inline class="settings-form">
          <el-form-item label="AI 供应方">
            <el-select v-model="settings.provider_id" placeholder="默认供应方" clearable class="provider-select">
              <el-option
                v-for="p in providers"
                :key="p.id"
                :label="p.name"
                :value="p.id"
              />
            </el-select>
          </el-form-item>
          <el-form-item label="模型">
            <el-input v-model="settings.model" placeholder="留空用供应方默认" />
          </el-form-item>
          <el-form-item label="Skill">
            <el-select v-model="settings.skill_id" placeholder="不使用 Skill" clearable class="provider-select">
              <el-option
                v-for="s in skills"
                :key="s.id"
                :label="s.name"
                :value="s.id"
              />
            </el-select>
          </el-form-item>
          <el-form-item>
            <el-button type="primary" @click="saveSettings">保存设置</el-button>
            <el-button type="danger" @click="unbind">解除绑定</el-button>
          </el-form-item>
        </el-form>
        <el-alert
          type="info"
          show-icon
          :closable="false"
          title="只有白名单用户（扫码人）发来的文本消息会被处理并经 AI 回复；在微信里发送 /new 可重置会话、开始新对话。图片/文件等媒体消息本期只登记不处理。"
        />
      </div>
      <div v-else class="login-box">
        <p>尚未绑定。先选好回复用的 AI 供应方，再扫码登录（扫码人即白名单用户）：</p>
        <el-form inline>
          <el-form-item label="AI 供应方">
            <el-select v-model="settings.provider_id" placeholder="默认供应方" clearable class="provider-select">
              <el-option
                v-for="p in providers"
                :key="p.id"
                :label="p.name"
                :value="p.id"
              />
            </el-select>
          </el-form-item>
          <el-form-item label="模型">
            <el-input v-model="settings.model" placeholder="留空用供应方默认" />
          </el-form-item>
          <el-form-item label="Skill">
            <el-select v-model="settings.skill_id" placeholder="不使用 Skill" clearable class="provider-select">
              <el-option
                v-for="s in skills"
                :key="s.id"
                :label="s.name"
                :value="s.id"
              />
            </el-select>
          </el-form-item>
          <el-form-item>
            <el-button type="primary" @click="startLogin">获取登录二维码</el-button>
          </el-form-item>
        </el-form>
        <div v-if="login.image" class="qr-box">
          <img :src="login.image" alt="微信登录二维码" class="qr-img" />
          <div class="qr-status">{{ login.message || login.status }}</div>
          <el-input
            v-if="needVerifyCode"
            v-model="verifyCode"
            placeholder="微信提示需要验证码时填入"
            class="verify-input"
          />
          <el-button :loading="polling" @click="pollLogin">我已扫码 / 刷新状态</el-button>
        </div>
      </div>
    </el-card>

    <el-card class="block" v-if="account.bot_id">
      <template #header>推送 SuperEa 配置到 EA</template>
      <el-form inline>
        <el-form-item label="品种">
          <SymbolSelect v-model="eaForm.symbol" class="provider-select" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="eaPushing" @click="pushEaConfig">
            发送到 EA
          </el-button>
        </el-form-item>
      </el-form>
      <div v-if="eaResult" class="ea-result">{{ eaResult }}</div>
      <div class="ea-hint">
        把该品种已保存的 SuperEa 配置经 EA 通道下发（与策略配置页的「发送到 EA」同一通道）。
      </div>
    </el-card>

    <el-card class="block" v-if="account.bot_id">
      <template #header>直接发送（通知测试）</template>
      <el-form inline>
        <el-form-item label="联系人">
          <el-select v-model="sendForm.peer_id" class="provider-select">
            <el-option
              v-for="p in peers"
              :key="p.peer_id"
              :label="p.peer_id"
              :value="p.peer_id"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="内容">
          <el-input v-model="sendForm.text" class="send-input" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="sendTest">发送</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card v-if="account.bot_id">
      <template #header>
        消息记录
        <el-button class="fr" @click="loadMessages">刷新</el-button>
      </template>
      <h4>入站</h4>
      <el-table :data="messages.inbox" stripe empty-text="暂无入站消息">
        <el-table-column prop="created_at" label="时间" width="170" />
        <el-table-column prop="peer_id" label="联系人" width="180" />
        <el-table-column prop="text" label="内容" />
        <el-table-column prop="status" label="状态" width="100" />
        <el-table-column prop="error" label="说明" width="200" />
      </el-table>
      <h4>出站</h4>
      <el-table :data="messages.outbound" stripe empty-text="暂无出站消息">
        <el-table-column prop="created_at" label="时间" width="170" />
        <el-table-column prop="peer_id" label="联系人" width="180" />
        <el-table-column prop="text" label="内容" />
        <el-table-column prop="status" label="状态" width="100" />
        <el-table-column prop="error" label="说明" width="200" />
      </el-table>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, onUnmounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'

const account = ref({})
const providers = ref([])
const skills = ref([])
const peers = ref([])
const messages = ref({ inbox: [], outbound: [] })
const settings = reactive({
  provider_id: null, model: '', enabled: true, skill_id: null,
})
const login = reactive({ session_id: '', status: '', image: '', message: '' })
const verifyCode = ref('')
const polling = ref(false)
const sendForm = reactive({ peer_id: '', text: '' })
const eaForm = reactive({ symbol: 'XAUUSD' })
const eaPushing = ref(false)
const eaResult = ref('')

const needVerifyCode = computed(
  () => login.status === 'scaned' || login.status === 'scaned_but_redirect')

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const resp = await client.get('/api/weixin/account')
  account.value = resp.data
  if (resp.data.bot_id) {
    settings.provider_id = resp.data.provider_id || null
    settings.model = resp.data.model || ''
    settings.enabled = resp.data.enabled
    settings.skill_id = resp.data.skill_id || null
    await loadPeers()
    await loadMessages()
  }
}

async function loadProviders() {
  const resp = await client.get('/api/providers')
  providers.value = resp.data
}

async function loadSkills() {
  const resp = await client.get('/api/skills')
  skills.value = resp.data.filter((s) => s.enabled)
}

async function loadPeers() {
  const resp = await client.get('/api/weixin/peers')
  peers.value = resp.data
  if (!sendForm.peer_id && resp.data.length) {
    sendForm.peer_id = resp.data[0].peer_id
  }
}

async function loadMessages() {
  const resp = await client.get('/api/weixin/messages')
  messages.value = resp.data
}

async function startLogin() {
  try {
    const resp = await client.post('/api/weixin/login/start', {
      provider_id: settings.provider_id || 0,
      model: settings.model,
      enabled: settings.enabled,
      skill_id: settings.skill_id,
    })
    login.session_id = resp.data.session_id
    login.status = resp.data.status
    login.image = resp.data.image
    login.message = '等待扫码'
  } catch (e) {
    ElMessage.error(err(e, '获取二维码失败'))
  }
}

async function pollLogin() {
  polling.value = true
  try {
    const resp = await client.post('/api/weixin/login/poll', {
      session_id: login.session_id,
      verify_code: verifyCode.value,
    })
    login.status = resp.data.status
    login.message = resp.data.message
    if (resp.data.status === 'confirmed') {
      ElMessage.success('绑定成功')
      login.image = ''
      await load()
    }
  } catch (e) {
    ElMessage.error(err(e, '状态查询失败'))
  } finally {
    polling.value = false
  }
}

async function saveSettings() {
  try {
    const resp = await client.put('/api/weixin/settings', {
      provider_id: settings.provider_id || 0,
      model: settings.model,
      enabled: settings.enabled,
      skill_id: settings.skill_id,
    })
    account.value = resp.data
    ElMessage.success('已保存')
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function unbind() {
  await ElMessageBox.confirm('解除绑定后接收与发送都会停止，继续？', '确认', {
    type: 'warning',
  })
  await client.post('/api/weixin/unbind')
  account.value = {}
  ElMessage.success('已解除绑定')
}

async function sendTest() {
  try {
    await client.post('/api/weixin/send', sendForm)
    ElMessage.success('已发送')
    await loadMessages()
  } catch (e) {
    ElMessage.error(err(e, '发送失败'))
  }
}

async function pushEaConfig() {
  eaPushing.value = true
  eaResult.value = ''
  try {
    const resp = await client.post('/api/weixin/push-ea-config', {
      symbol: eaForm.symbol || 'XAUUSD',
    }, { timeout: 60000 })
    eaResult.value = resp.data.message || (resp.data.ok ? '推送成功' : '推送未确认')
    if (resp.data.ok) {
      ElMessage.success('EA 已确认接收配置')
    } else {
      ElMessage.warning(eaResult.value)
    }
  } catch (e) {
    ElMessage.error(err(e, '推送失败'))
  } finally {
    eaPushing.value = false
  }
}

// 同老 weixin.js：页面可见时每 10 秒自动刷新账号与消息状态。
let refreshTimer = null
onMounted(async () => {
  await loadProviders()
  await loadSkills()
  await load()
  refreshTimer = setInterval(() => {
    if (document.visibilityState === 'visible') {
      load().catch(() => {})
    }
  }, 10000)
})
onUnmounted(() => { if (refreshTimer) clearInterval(refreshTimer) })
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.settings-form {
  margin-top: 16px;
}
.provider-select {
  width: 200px;
}
.qr-box {
  margin-top: 12px;
  display: flex;
  flex-direction: column;
  gap: 10px;
  align-items: flex-start;
}
.qr-img {
  width: 220px;
  height: 220px;
  border: 1px solid var(--el-border-color);
}
.qr-status {
  color: var(--el-text-color-secondary);
}
.verify-input {
  width: 260px;
}
.send-input {
  width: 320px;
}
.ea-result {
  margin-top: 8px;
  font-size: 13px;
}
.ea-hint {
  margin-top: 6px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.fr {
  float: right;
}
</style>
