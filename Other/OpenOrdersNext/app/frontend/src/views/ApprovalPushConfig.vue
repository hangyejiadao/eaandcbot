<template>
  <div class="push-config-page">
    <el-card class="block">
      <template #header>
        <div class="card-head">
          <span>推送跳转链接与默认推送参数</span>
          <el-button size="small" @click="load">刷新</el-button>
        </div>
      </template>
      <el-form label-width="140px" class="config-form">
        <el-form-item label="站点访问基地址">
          <div class="url-row">
            <el-input
              v-model="form.public_base_url"
              placeholder="例如 http://47.93.34.219:8899 或 https://your-domain.com"
              class="url-input"
            />
            <el-button @click="fillCurrentOrigin">使用当前浏览器地址</el-button>
          </div>
          <div class="hint">
            微信/邮件推送中附带的审批跳转链接将拼接为：<code>{{ previewUrl }}</code>
          </div>
        </el-form-item>
        <el-form-item label="默认推送通道">
          <el-checkbox v-model="form.default_notify_weixin">微信推送</el-checkbox>
          <el-checkbox v-model="form.default_notify_email">邮件推送</el-checkbox>
        </el-form-item>
        <el-form-item label="默认审批有效期">
          <el-input-number v-model="form.default_expire_minutes" :min="1" :max="1440" />
          <span class="hint ml8">分钟（新建规则时的默认超时时间）</span>
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="saving" @click="save">保存推送配置</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card class="block">
      <template #header>推送通道状态检查</template>
      <el-descriptions :column="1" border>
        <el-descriptions-item label="微信机器人">
          <div class="channel-row">
            <el-tag :type="channels.weixin.ready ? 'success' : 'warning'">
              {{ channels.weixin.ready ? '已就绪' : '未就绪' }}
            </el-tag>
            <span>{{ channels.weixin.detail }}</span>
            <router-link class="link-btn" to="/weixin">前往微信配置</router-link>
          </div>
        </el-descriptions-item>
        <el-descriptions-item label="邮件（SMTP）">
          <div class="channel-row">
            <el-tag :type="channels.email.ready ? 'success' : 'warning'">
              {{ channels.email.ready ? '已就绪' : '未就绪' }}
            </el-tag>
            <span>{{ channels.email.detail }}</span>
            <router-link class="link-btn" to="/email-config">前往邮件配置</router-link>
          </div>
        </el-descriptions-item>
      </el-descriptions>
    </el-card>

    <el-card>
      <template #header>模拟触发测试推送</template>
      <el-form label-width="110px" class="sim-form">
        <el-form-item label="品种">
          <SymbolSelect v-model="simForm.symbol" class="w180" />
        </el-form-item>
        <el-form-item label="K 线周期">
          <el-select v-model="simForm.timeframe" class="w180">
            <el-option v-for="tf in TIMEFRAMES" :key="tf" :label="tf" :value="tf" />
          </el-select>
        </el-form-item>
        <el-form-item label="触发形态">
          <el-select v-model="simForm.pattern" class="w180">
            <el-option label="Pinbar" value="pinbar" />
            <el-option label="孕线突破" value="inside_breakout" />
            <el-option label="吞没" value="engulfing" />
          </el-select>
        </el-form-item>
        <el-form-item label="方向">
          <el-radio-group v-model="simForm.direction">
            <el-radio-button value="buy">买入</el-radio-button>
            <el-radio-button value="sell">卖出</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="手数">
          <el-input-number v-model="simForm.lot" :min="0.01" :step="0.01" :precision="2" />
        </el-form-item>
        <el-form-item label="推送通道">
          <el-checkbox v-model="simForm.notify_weixin">微信</el-checkbox>
          <el-checkbox v-model="simForm.notify_email">邮件</el-checkbox>
        </el-form-item>
        <el-form-item>
          <el-button type="warning" :loading="simulating" @click="runSimulate">
            立即发送测试推送
          </el-button>
        </el-form-item>
      </el-form>
      <el-alert
        v-if="lastTestResult"
        type="success"
        show-icon
        :closable="false"
        class="test-result"
      >
        <template #title>
          已生成测试审批单 #{{ lastTestResult.id }}（{{ lastTestResult.notify_status }}）
        </template>
        <div class="test-links">
          <span>跳转链接：<code>{{ lastTestResult.approval_url }}</code></span>
          <el-button size="small" text type="primary" @click="copyTestUrl">复制链接</el-button>
          <el-button size="small" type="primary" @click="openApproval(lastTestResult)">
            立即打开审批界面
          </el-button>
        </div>
      </el-alert>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'
import { copyText } from '../utils/clipboard'
import { TIMEFRAMES, buildApprovalUrl, errText } from '../utils/approvals'

const router = useRouter()

const form = reactive({
  public_base_url: '',
  effective_base_url: '',
  default_notify_weixin: true,
  default_notify_email: true,
  default_expire_minutes: 60,
})
const channels = reactive({
  weixin: { ready: false, detail: '加载中...' },
  email: { ready: false, detail: '加载中...' },
})
const saving = ref(false)
const simulating = ref(false)
const lastTestResult = ref(null)

const simForm = reactive({
  symbol: 'XAUUSD',
  timeframe: 'H1',
  pattern: 'pinbar',
  direction: 'buy',
  lot: 0.01,
  notify_weixin: true,
  notify_email: true,
})

const previewUrl = computed(() => {
  const base = (form.public_base_url || form.effective_base_url || window.location.origin).replace(/\/+$/, '')
  return `${base}/approvals?id=1&uid=demo`
})

async function load() {
  const resp = await client.get('/api/trade-approvals/settings')
  Object.assign(form, {
    public_base_url: resp.data.public_base_url || '',
    effective_base_url: resp.data.effective_base_url || window.location.origin,
    default_notify_weixin: resp.data.default_notify_weixin !== false,
    default_notify_email: resp.data.default_notify_email !== false,
    default_expire_minutes: resp.data.default_expire_minutes || 60,
  })
  simForm.notify_weixin = form.default_notify_weixin
  simForm.notify_email = form.default_notify_email
  if (resp.data.channels) {
    Object.assign(channels.weixin, resp.data.channels.weixin || {})
    Object.assign(channels.email, resp.data.channels.email || {})
  }
}

function fillCurrentOrigin() {
  form.public_base_url = window.location.origin
}

async function save() {
  saving.value = true
  try {
    const resp = await client.put('/api/trade-approvals/settings', {
      public_base_url: form.public_base_url,
      default_notify_weixin: form.default_notify_weixin,
      default_notify_email: form.default_notify_email,
      default_expire_minutes: form.default_expire_minutes,
    })
    form.public_base_url = resp.data.public_base_url || ''
    form.effective_base_url = resp.data.effective_base_url || window.location.origin
    if (resp.data.channels) {
      Object.assign(channels.weixin, resp.data.channels.weixin || {})
      Object.assign(channels.email, resp.data.channels.email || {})
    }
    ElMessage.success('推送配置已保存')
  } catch (e) {
    ElMessage.error(errText(e, '保存推送配置失败'))
  } finally {
    saving.value = false
  }
}

async function runSimulate() {
  simulating.value = true
  try {
    const resp = await client.post('/api/trade-approvals/simulate', {
      ...simForm,
      expire_minutes: form.default_expire_minutes,
    })
    lastTestResult.value = {
      ...resp.data,
      approval_url: resp.data.approval_url || buildApprovalUrl(resp.data, form.effective_base_url),
    }
    ElMessage.success(`测试推送已处理（${resp.data.notify_status}）`)
  } catch (e) {
    ElMessage.error(errText(e, '模拟触发失败'))
  } finally {
    simulating.value = false
  }
}

async function copyTestUrl() {
  if (!lastTestResult.value) return
  const ok = await copyText(lastTestResult.value.approval_url)
  if (ok) ElMessage.success('链接已复制')
  else ElMessage.warning('复制失败')
}

function openApproval(item) {
  router.push({ path: '/approvals', query: { id: item.id, uid: item.approval_uid } })
}

onMounted(load)
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
}
.config-form {
  max-width: 720px;
}
.sim-form {
  max-width: 520px;
}
.url-row {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  width: 100%;
}
.url-input {
  flex: 1;
  min-width: 260px;
}
.channel-row {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
}
.link-btn {
  color: var(--el-color-primary);
  text-decoration: none;
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.ml8 {
  margin-left: 8px;
}
.w180 {
  width: 180px;
}
.test-result {
  margin-top: 12px;
}
.test-links {
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  margin-top: 6px;
}
</style>
