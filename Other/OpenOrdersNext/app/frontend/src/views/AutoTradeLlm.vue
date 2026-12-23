<template>
  <div>
    <el-alert type="info" show-icon class="alert" :closable="false">
      <template #title>
        按运行周期自动把行情（报价、所选各周期 K 线与多因子面板、基本面因子）、账户与持仓交给绑定的
        Skill 决策：模型只判断做多、做空或观望，仓位大小与止盈止损按配置的固定参数执行，决策通过风控
        （置信度、同品种已有持仓、止损方向）后才执行。连续失败 3 轮会自动暂停，可在列表里恢复。
      </template>
      <div class="alert-body">
        安全口径：服务端未开启交易开关（OPENORDERS_TRADE_ENABLED）时为<b>只发信号模式</b>——决策只记入
        信号台账与运行日志，不下单；开启后才经 EA 通道真实下单（还要过 MT5 账号对账闸门）。
        建议先用「立即运行」观察几轮日志再启用调度。
        本地策略引擎的启停在
        <router-link to="/autotrade">自动交易（本地 runner）</router-link>
        页，与这里的大模型配置是两个功能。
      </div>
    </el-alert>

    <el-card>
      <template #header>
        大模型自动交易配置
        <el-button class="fr" type="primary" @click="openDialog()">新增自动交易</el-button>
      </template>
      <el-table :data="list" stripe empty-text="暂无自动交易配置">
        <el-table-column prop="name" label="名称" width="150" />
        <el-table-column prop="symbol" label="品种" width="90" />
        <el-table-column label="大模型" width="170">
          <template #default="{ row }">
            {{ row.provider_name || '（已删除）' }}
            <div class="sub">{{ row.model_name || '默认模型' }}</div>
          </template>
        </el-table-column>
        <el-table-column label="Skill" width="130">
          <template #default="{ row }">{{ row.skill_name || '（已删除）' }}</template>
        </el-table-column>
        <el-table-column label="周期" width="90">
          <template #default="{ row }">{{ cycleLabel(row.cycle_minutes) }}</template>
        </el-table-column>
        <el-table-column label="手数 / 止损 / 止盈" width="140">
          <template #default="{ row }">
            {{ row.lot }} 手 / {{ row.stop_loss_distance }} /
            {{ row.take_profit_distance || '不设' }}
          </template>
        </el-table-column>
        <el-table-column prop="confidence_threshold" label="阈值" width="70" />
        <el-table-column label="执行方式" width="100">
          <template #default="{ row }">
            <el-tag :type="row.execution_mode === 'approval' ? 'warning' : 'success'">
              {{ row.execution_mode === 'approval' ? '发审批' : '直接交易' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column label="调度状态" width="150">
          <template #default="{ row }">
            <el-tag v-if="row.status === 'running'" type="primary">运行中</el-tag>
            <el-tag v-else-if="row.auto_paused" type="danger">已自动暂停</el-tag>
            <el-tag v-else-if="row.enabled" type="success">已启用</el-tag>
            <el-tag v-else type="info">未启用</el-tag>
            <div v-if="row.consecutive_failures" class="sub danger">
              连续失败 {{ row.consecutive_failures }} 轮
            </div>
          </template>
        </el-table-column>
        <el-table-column label="上次 / 下次运行" width="170">
          <template #default="{ row }">
            <div>{{ row.last_finished_at || row.last_run_at || '—' }}</div>
            <div class="sub">下次：{{ row.next_run_at || '—' }}</div>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="300" fixed="right">
          <template #default="{ row }">
            <el-button text type="primary" @click="runNow(row)">立即运行</el-button>
            <el-button text @click="openDialog(row)">编辑</el-button>
            <el-button v-if="row.auto_paused" text type="warning" @click="resume(row)">
              恢复
            </el-button>
            <el-button text @click="showLogs(row)">日志</el-button>
            <el-button text type="danger" @click="remove(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-card v-if="logsFor" class="logs-card">
      <template #header>
        运行日志：{{ logsFor.name }}
        <el-button class="fr" @click="logsFor = null">关闭</el-button>
      </template>
      <el-table :data="logs" stripe empty-text="暂无运行记录">
        <el-table-column type="expand">
          <template #default="{ row }">
            <div class="log-detail">
              <p v-if="row.skill_name">
                <b>使用 Skill：</b>{{ row.skill_name }}
                <span v-if="row.model_info" class="sub">（模型：{{ row.model_info }}）</span>
              </p>
              <p><b>决策理由：</b>{{ row.reason || '—' }}</p>
              <p><b>风控说明：</b>{{ row.risk_note || '—' }}</p>
              <p v-if="row.error"><b>错误：</b><span class="danger">{{ row.error }}</span></p>
              <p v-if="row.ea_request"><b>EA 请求：</b><code>{{ row.ea_request }}</code></p>
              <p v-if="row.ea_response"><b>EA 应答：</b><code>{{ row.ea_response }}</code></p>
              <p v-if="row.trade_order_record_id">
                <b>交易记录编号：</b>{{ row.trade_order_record_id }}
              </p>
              <details v-if="row.system_prompt">
                <summary>发送给模型的 Skill / System 提示词</summary>
                <pre>{{ row.system_prompt }}</pre>
              </details>
              <details>
                <summary>发送给模型的上下文{{ row.system_prompt ? '（User）' : '' }}</summary>
                <pre>{{ row.system_prompt ? row.user_context : row.context_text }}</pre>
              </details>
              <details>
                <summary>模型原始输出</summary>
                <pre>{{ row.model_output }}</pre>
              </details>
            </div>
          </template>
        </el-table-column>
        <el-table-column prop="started_at" label="开始" width="160" />
        <el-table-column label="结果" width="130">
          <template #default="{ row }">
            <el-tag :type="outcomeType(row.outcome)">{{ outcomeLabel(row.outcome) }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="动作 / 置信度" width="130">
          <template #default="{ row }">
            {{ row.action || '—' }}
            <span v-if="row.confidence !== null && row.confidence !== undefined">
              / {{ Number(row.confidence).toFixed(2) }}
            </span>
          </template>
        </el-table-column>
        <el-table-column label="说明" min-width="260">
          <template #default="{ row }">
            <span class="log-note">{{ row.error || row.risk_note || row.reason || '—' }}</span>
          </template>
        </el-table-column>
      </el-table>
      <el-pagination
        class="pager"
        layout="prev, pager, next, total"
        :total="logsTotal"
        :page-size="logsPageSize"
        :current-page="logsPage"
        @current-change="changeLogsPage"
      />
    </el-card>

    <el-dialog
      v-model="dialogVisible"
      :title="form.id ? '编辑自动交易' : '新增自动交易'"
      width="560px"
    >
      <el-form label-width="130px">
        <el-form-item label="名称" required>
          <el-input v-model="form.name" maxlength="100" placeholder="例如：黄金 H1 趋势" />
        </el-form-item>
        <el-form-item label="交易品种" required>
          <SymbolSelect v-model="form.symbol" class="w100" />
        </el-form-item>
        <el-form-item label="大模型配置" required>
          <el-select v-model="form.provider_id" class="w100" @change="onProviderChange">
            <el-option
              v-for="p in options.providers"
              :key="p.id"
              :label="p.name"
              :value="p.id"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="模型">
          <el-select v-model="form.model_name" class="w100">
            <el-option label="（默认模型）" value="" />
            <el-option v-for="m in modelChoices" :key="m" :label="m" :value="m" />
          </el-select>
          <div class="hint">留空时使用该配置的默认模型。</div>
        </el-form-item>
        <el-form-item label="Skill（决策策略）" required>
          <el-select v-model="form.skill_id" class="w100">
            <el-option
              v-for="s in options.skills"
              :key="s.id"
              :label="s.name"
              :value="s.id"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="运行周期">
          <el-select v-model="form.cycle_minutes" class="w100">
            <el-option
              v-for="c in CYCLES"
              :key="c.value"
              :label="c.label"
              :value="c.value"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="K 线数据周期">
          <el-checkbox-group v-model="form.timeframes">
            <el-checkbox v-for="tf in TIMEFRAMES" :key="tf" :label="tf" :value="tf" />
          </el-checkbox-group>
          <div class="hint">每个所选周期取最近 K 线与因子面板一并交给模型，至少选择一个。</div>
        </el-form-item>
        <el-form-item label="仓位大小（手）">
          <el-input-number v-model="form.lot" :min="0.01" :max="10" :step="0.01" />
        </el-form-item>
        <el-form-item label="止损距离">
          <el-input-number v-model="form.stop_loss_distance" :min="0.1" :step="0.1" />
          <div class="hint">价格单位：按入场价反向偏移该距离得到止损价（黄金现价 4000、距离 5，多单止损 3995）。</div>
        </el-form-item>
        <el-form-item label="止盈距离">
          <el-input-number v-model="form.take_profit_distance" :min="0" :step="0.1" />
          <div class="hint">价格单位；0 表示不设置止盈。</div>
        </el-form-item>
        <el-form-item label="置信度阈值">
          <el-input-number
            v-model="form.confidence_threshold"
            :min="0"
            :max="1"
            :step="0.05"
          />
          <div class="hint">模型置信度低于该值时按拒绝处理（0–1）。</div>
        </el-form-item>
        <el-form-item label="执行方式">
          <el-radio-group v-model="form.execution_mode">
            <el-radio-button value="direct">直接交易</el-radio-button>
            <el-radio-button value="approval">发审批</el-radio-button>
          </el-radio-group>
          <div class="hint">
            直接交易：决策达标后直接下单；发审批：不直接下单，推送审批通知，
            人工通过后才按当时市价下单（止损止盈按配置距离重算），拒绝或
            30 分钟内未审批不下单。
          </div>
        </el-form-item>
        <el-form-item label="启用调度">
          <el-switch v-model="form.enabled" />
          <div class="hint">启用后按运行周期自动执行；不启用时可先用「立即运行」验证。</div>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="save">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'

const CYCLES = [
  { value: 5, label: '每 5 分钟' },
  { value: 15, label: '每 15 分钟' },
  { value: 30, label: '每 30 分钟' },
  { value: 60, label: '每 1 小时' },
  { value: 120, label: '每 2 小时' },
  { value: 240, label: '每 4 小时' },
  { value: 360, label: '每 6 小时' },
  { value: 720, label: '每 12 小时' },
  { value: 1440, label: '每天' },
]
const TIMEFRAMES = ['M1', 'M5', 'M15', 'M30', 'H1', 'H4', 'D1', 'W1']
const OUTCOMES = {
  executed: ['已下单', 'success'],
  hold: ['观望', 'info'],
  rejected: ['风控拒绝', 'warning'],
  failed: ['失败', 'danger'],
  signal: ['已发信号', 'primary'],
  approval: ['已发审批', 'warning'],
}

const list = ref([])
const options = reactive({ providers: [], skills: [] })
const dialogVisible = ref(false)
const saving = ref(false)
const form = reactive({
  id: null, name: '', symbol: 'XAUUSD', provider_id: null, model_name: '',
  skill_id: null, cycle_minutes: 60, timeframes: ['H1'], lot: 0.01,
  stop_loss_distance: 5, take_profit_distance: 0,
  confidence_threshold: 0.6, enabled: false, execution_mode: 'direct',
})
const logsFor = ref(null)
const logs = ref([])
const logsTotal = ref(0)
const logsPage = ref(1)
const logsPageSize = 10

function cycleLabel(minutes) {
  const found = CYCLES.find((c) => c.value === minutes)
  return found ? found.label : `${minutes} 分钟`
}
function outcomeLabel(outcome) {
  return (OUTCOMES[outcome] || [outcome])[0]
}
function outcomeType(outcome) {
  return (OUTCOMES[outcome] || ['', 'info'])[1]
}

const modelChoices = computed(() => {
  const provider = options.providers.find((p) => p.id === form.provider_id)
  if (!provider) return []
  const names = [...(provider.models || [])]
  if (provider.default_model && !names.includes(provider.default_model)) {
    names.unshift(provider.default_model)
  }
  return names
})

function errorText(e, fallback) {
  const data = e.response && e.response.data
  return (data && (data.message || data.detail)) || fallback
}

async function load() {
  const resp = await client.get('/api/auto-trade')
  list.value = resp.data
}

async function loadOptions() {
  const resp = await client.get('/api/auto-trade/options')
  options.providers = resp.data.providers
  options.skills = resp.data.skills
}

function onProviderChange() {
  if (form.model_name && !modelChoices.value.includes(form.model_name)) {
    form.model_name = ''
  }
}

function openDialog(row) {
  if (row) {
    Object.assign(form, {
      id: row.id, name: row.name, symbol: row.symbol,
      provider_id: row.provider_id, model_name: row.model_name || '',
      skill_id: row.skill_id, cycle_minutes: row.cycle_minutes,
      timeframes: [...(row.timeframes || ['H1'])], lot: row.lot,
      stop_loss_distance: row.stop_loss_distance,
      take_profit_distance: row.take_profit_distance,
      confidence_threshold: row.confidence_threshold,
      enabled: row.enabled === 1,
      execution_mode: row.execution_mode || 'direct',
    })
  } else {
    Object.assign(form, {
      id: null, name: '', symbol: 'XAUUSD',
      provider_id: options.providers.length ? options.providers[0].id : null,
      model_name: '',
      skill_id: options.skills.length ? options.skills[0].id : null,
      cycle_minutes: 60, timeframes: ['H1'], lot: 0.01,
      stop_loss_distance: 5, take_profit_distance: 0,
      confidence_threshold: 0.6, enabled: false,
      execution_mode: 'direct',
    })
  }
  dialogVisible.value = true
}

async function save() {
  saving.value = true
  try {
    const payload = {
      name: form.name, symbol: form.symbol,
      provider_id: form.provider_id, model_name: form.model_name,
      skill_id: form.skill_id, cycle_minutes: form.cycle_minutes,
      timeframes: form.timeframes, lot: form.lot,
      stop_loss_distance: form.stop_loss_distance,
      take_profit_distance: form.take_profit_distance,
      confidence_threshold: form.confidence_threshold,
      enabled: form.enabled ? 1 : 0,
      execution_mode: form.execution_mode,
    }
    const resp = form.id
      ? await client.put(`/api/auto-trade/${form.id}`, payload)
      : await client.post('/api/auto-trade', payload)
    ElMessage.success(resp.data.message)
    dialogVisible.value = false
    await load()
  } catch (e) {
    ElMessage.error(errorText(e, '保存失败'))
  } finally {
    saving.value = false
  }
}

async function runNow(row) {
  await ElMessageBox.confirm(
    `立即执行一轮「${row.name}」？会真实调用大模型并按风控决定是否下单` +
      '（未开交易开关时只发信号不下单）。',
    '立即运行',
    { type: 'warning' },
  )
  try {
    // 一轮包含大模型调用，放宽本次请求超时
    const resp = await client.post(`/api/auto-trade/${row.id}/run-now`, {}, { timeout: 300000 })
    if (resp.data.success) {
      ElMessage.success(resp.data.message)
    } else {
      ElMessage.warning(resp.data.message)
    }
  } catch (e) {
    ElMessage.error(errorText(e, '运行失败'))
  }
  await load()
  if (logsFor.value && logsFor.value.id === row.id) {
    await loadLogs()
  }
}

async function resume(row) {
  try {
    const resp = await client.post(`/api/auto-trade/${row.id}/resume`)
    ElMessage.success(resp.data.message)
  } catch (e) {
    ElMessage.error(errorText(e, '恢复失败'))
  }
  await load()
}

async function remove(row) {
  await ElMessageBox.confirm(
    `删除自动交易配置「${row.name}」？历史运行日志会保留。`,
    '删除确认',
    { type: 'warning' },
  )
  try {
    const resp = await client.delete(`/api/auto-trade/${row.id}`)
    ElMessage.success(resp.data.message)
  } catch (e) {
    ElMessage.error(errorText(e, '删除失败'))
  }
  if (logsFor.value && logsFor.value.id === row.id) logsFor.value = null
  await load()
}

async function showLogs(row) {
  logsFor.value = row
  logsPage.value = 1
  await loadLogs()
}

async function loadLogs() {
  const resp = await client.get(`/api/auto-trade/${logsFor.value.id}/logs`, {
    params: { page: logsPage.value, page_size: logsPageSize },
  })
  logs.value = resp.data.items
  logsTotal.value = resp.data.total
}

async function changeLogsPage(page) {
  logsPage.value = page
  await loadLogs()
}

onMounted(async () => {
  await loadOptions()
  await load()
})
</script>

<style scoped>
.alert {
  margin-bottom: 12px;
}
.alert-body {
  margin-top: 4px;
  line-height: 1.6;
}
.fr {
  float: right;
}
.sub {
  color: #909399;
  font-size: 12px;
}
.danger {
  color: #f56c6c;
}
.w100 {
  width: 100%;
}
.hint {
  color: #909399;
  font-size: 12px;
  line-height: 1.5;
}
.logs-card {
  margin-top: 12px;
}
.log-detail {
  padding: 4px 12px;
  line-height: 1.7;
}
.log-detail pre {
  white-space: pre-wrap;
  word-break: break-all;
  background: #f5f7fa;
  padding: 8px;
  max-height: 320px;
  overflow: auto;
}
.log-note {
  white-space: pre-wrap;
  word-break: break-all;
}
.pager {
  margin-top: 10px;
  justify-content: flex-end;
}
</style>
