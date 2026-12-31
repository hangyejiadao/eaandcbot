<template>
  <div>
    <el-card v-loading="loading">
      <template #header>
        金叉死叉与形态提醒（均线 + MACD + K线形态）
        <span class="fr">
          <el-button :loading="testing" @click="sendTest">
            微信测试推送
          </el-button>
          <el-button :loading="testingEmail" @click="sendTestEmail">
            邮件测试推送
          </el-button>
          <el-button type="primary" :loading="saving" @click="saveConfig">
            保存配置
          </el-button>
        </span>
      </template>
      <p class="hint">
        后台每分钟扫描一次，只用已收盘 K 线判定（盘中未收盘信号不触发）：
        均线快线（SMA）上穿/下穿慢线、MACD 的 DIF 上穿/下穿 DEA，以及
        Pinbar / 孕线突破 / 吞没等 K 线形态收盘确认即提醒，同一信号只提醒一次。保存后立即生效，无需重启。
        <template v-if="lastScanAt">最近扫描：{{ lastScanAt }}。</template>
        <template v-if="lastError">
          最近取数错误：{{ lastError }}（MT5 终端未连接时正常）。
        </template>
      </p>

      <el-form :model="form" label-width="110px" class="config-form">
        <el-form-item label="启用提醒">
          <el-switch v-model="form.enabled" />
          <span class="form-note">关掉后后台停止扫描判定</span>
        </el-form-item>
        <el-form-item label="品种">
          <SymbolSelect v-model="form.symbol" class="symbol-select" />
        </el-form-item>
        <el-form-item label="周期">
          <el-checkbox-group v-model="form.timeframes">
            <el-checkbox value="H1">H1</el-checkbox>
            <el-checkbox value="H4">H4</el-checkbox>
          </el-checkbox-group>
          <span class="form-note">至少勾一个</span>
        </el-form-item>
        <el-form-item label="均线周期">
          <span class="inline-label">快线 MA</span>
          <el-input-number
            v-model="form.ma_fast"
            :min="2"
            :max="250"
            controls-position="right"
            class="num-input"
          />
          <span class="inline-label">慢线 MA</span>
          <el-input-number
            v-model="form.ma_slow"
            :min="3"
            :max="250"
            controls-position="right"
            class="num-input"
          />
        </el-form-item>
        <el-form-item label="MACD 参数">
          <span class="inline-label">快</span>
          <el-input-number
            v-model="form.macd_fast"
            :min="2"
            :max="250"
            controls-position="right"
            class="num-input"
          />
          <span class="inline-label">慢</span>
          <el-input-number
            v-model="form.macd_slow"
            :min="3"
            :max="250"
            controls-position="right"
            class="num-input"
          />
          <span class="inline-label">信号</span>
          <el-input-number
            v-model="form.macd_signal"
            :min="2"
            :max="250"
            controls-position="right"
            class="num-input"
          />
        </el-form-item>
        <el-form-item label="形态提醒">
          <el-switch v-model="form.enable_pattern" />
          <span class="form-note">已收盘 K 线命中形态时发送提醒</span>
        </el-form-item>
        <el-form-item v-if="form.enable_pattern" label="监控形态">
          <el-checkbox-group v-model="form.patterns">
            <el-checkbox value="pinbar">Pinbar（锤子线/流星线）</el-checkbox>
            <el-checkbox value="inside_breakout">孕线突破</el-checkbox>
            <el-checkbox value="engulfing">吞没形态</el-checkbox>
          </el-checkbox-group>
        </el-form-item>
        <el-form-item label="提醒渠道">
          <span class="inline-label">站内记录</span>
          <el-switch v-model="form.notify_site" />
          <span class="inline-label channel-gap">微信推送</span>
          <el-switch v-model="form.notify_weixin" />
          <span class="inline-label channel-gap">邮件推送</span>
          <el-switch v-model="form.notify_email" />
        </el-form-item>
        <el-form-item v-if="form.notify_email" label="收件邮箱">
          <el-input
            v-model="form.email_to"
            class="email-input"
            :placeholder="
              emailDefaultTo
                ? `留空用系统邮件配置收件人（${emailDefaultTo}）`
                : '留空用系统邮件配置的默认收件人'
            "
            clearable
          />
          <span class="form-note">
            发送走「系统 → 邮件配置」的 SMTP
          </span>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card class="records-card">
      <template #header>
        最近提醒记录
        <span class="fr">
          <el-button :loading="loading" @click="loadAll">刷新</el-button>
        </span>
      </template>
      <el-table :data="records" stripe empty-text="暂无提醒记录">
        <el-table-column prop="time" label="提醒时间" min-width="150" />
        <el-table-column label="信号" min-width="230">
          <template #default="{ row }">
            <el-tag
              :type="signalTagType(row)"
              size="small"
            >
              {{ signalTagText(row) }}
            </el-tag>
            <span class="cell-detail" :title="row.reason || ''">
              {{ row.symbol }} {{ row.timeframe }} {{ row.label }}
            </span>
            <div v-if="row.reason" class="cell-reason">
              {{ row.reason }}
            </div>
          </template>
        </el-table-column>
        <el-table-column prop="bar_time_text" label="K线时间" min-width="150" />
        <el-table-column prop="close" label="收盘价" min-width="90" />
        <el-table-column prop="weixin_status" label="微信" min-width="110" />
        <el-table-column label="邮件" min-width="110">
          <template #default="{ row }">
            {{ row.email_status || '—' }}
          </template>
        </el-table-column>
      </el-table>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'

const DEFAULT_FORM = {
  enabled: true,
  symbol: 'XAUUSD',
  timeframes: ['H1', 'H4'],
  ma_fast: 20,
  ma_slow: 60,
  macd_fast: 12,
  macd_slow: 26,
  macd_signal: 9,
  enable_pattern: true,
  patterns: ['pinbar', 'inside_breakout', 'engulfing'],
  notify_site: true,
  notify_weixin: true,
  notify_email: true,
  email_to: '',
}

const form = ref({ ...DEFAULT_FORM })
const records = ref([])
const lastScanAt = ref('')
const lastError = ref('')
const loading = ref(false)
const saving = ref(false)
const testing = ref(false)
const testingEmail = ref(false)
const emailDefaultTo = ref('')

function signalTagType(row) {
  if (row.kind === 'pattern') {
    return row.direction === 'bullish' || row.cross === 'golden'
      ? 'success'
      : 'danger'
  }
  return row.cross === 'golden' ? 'success' : 'danger'
}

function signalTagText(row) {
  if (row.kind === 'pattern') {
    return row.direction === 'bullish' || row.cross === 'golden'
      ? '看涨形态'
      : '看跌形态'
  }
  return row.cross === 'golden' ? '金叉' : '死叉'
}

function errText(e, fallback) {
  return (
    (e.response && e.response.data && e.response.data.detail) || fallback
  )
}

async function loadAll() {
  loading.value = true
  try {
    const resp = await client.get('/api/market/cross-alerts')
    const data = resp.data || {}
    form.value = { ...DEFAULT_FORM, ...(data.config || {}) }
    records.value = data.records || []
    lastScanAt.value = data.last_scan_at || ''
    lastError.value = data.last_error || ''
    emailDefaultTo.value = data.email_default_to || ''
  } catch (e) {
    ElMessage.error(errText(e, '加载金叉死叉提醒配置失败'))
  } finally {
    loading.value = false
  }
}

async function saveConfig() {
  if (!form.value.timeframes.length) {
    ElMessage.warning('周期至少勾选一个')
    return
  }
  if (form.value.ma_fast >= form.value.ma_slow) {
    ElMessage.warning('均线快线周期必须小于慢线周期')
    return
  }
  if (form.value.macd_fast >= form.value.macd_slow) {
    ElMessage.warning('MACD 快线周期必须小于慢线周期')
    return
  }
  if (form.value.enable_pattern && !(form.value.patterns || []).length) {
    ElMessage.warning('开启形态提醒时至少勾选一种形态')
    return
  }
  saving.value = true
  try {
    const payload = {
      ...form.value,
      symbol: (form.value.symbol || 'XAUUSD').trim().toUpperCase(),
    }
    const resp = await client.put(
      '/api/market/cross-alerts/config',
      payload,
    )
    form.value = { ...DEFAULT_FORM, ...(resp.data.config || {}) }
    ElMessage.success('已保存，立即生效')
  } catch (e) {
    ElMessage.error(errText(e, '保存失败'))
  } finally {
    saving.value = false
  }
}

async function sendTest() {
  testing.value = true
  try {
    await client.post('/api/market/cross-alerts/test')
    ElMessage.success('测试消息已发送，请看微信')
  } catch (e) {
    ElMessage.error(errText(e, '微信测试推送失败'))
  } finally {
    testing.value = false
  }
}

async function sendTestEmail() {
  testingEmail.value = true
  try {
    await client.post('/api/market/cross-alerts/test-email')
    ElMessage.success('测试邮件已发送，请查收邮箱')
  } catch (e) {
    ElMessage.error(errText(e, '邮件测试推送失败'))
  } finally {
    testingEmail.value = false
  }
}

onMounted(async () => {
  await loadAll()
})
</script>

<style scoped>
.fr {
  float: right;
  display: flex;
  gap: 8px;
  align-items: center;
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 13px;
  line-height: 1.6;
  margin: 0 0 14px;
}
.config-form {
  max-width: 640px;
}
.symbol-select {
  width: 200px;
  max-width: 100%;
}
.email-input {
  width: 340px;
  max-width: 100%;
}
.num-input {
  width: 110px;
}
.inline-label {
  margin-right: 6px;
  font-size: 13px;
  color: var(--el-text-color-secondary);
}
.channel-gap {
  margin-left: 18px;
}
.form-note {
  margin-left: 10px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.records-card {
  margin-top: 16px;
}
.cell-detail {
  margin-left: 8px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.cell-reason {
  margin-top: 4px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
  line-height: 1.4;
}
@media (max-width: 640px) {
  .config-form :deep(.el-form-item__label) {
    width: 84px !important;
  }
  .num-input {
    width: 96px;
  }
}
</style>
