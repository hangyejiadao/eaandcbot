<template>
  <div class="approval-rules-page">
    <el-alert type="info" show-icon :closable="false" class="block">
      <template #title>
        配置需要监控的品种、K 线周期、开仓形态条件（Pinbar / 孕线突破 / 吞没）及精细识别参数、手数、止损止盈计算方式。
        规则启用后后台每 20 秒扫描一次已收盘 K 线；也可点击「立即扫描」手动测试一次。
      </template>
    </el-alert>

    <el-card>
      <template #header>
        <div class="card-head">
          <span>策略参数配置（条件监控规则）</span>
          <div class="head-actions">
            <el-button type="primary" size="small" @click="openDialog()">新增策略规则</el-button>
            <el-button size="small" :loading="loading" @click="load">刷新</el-button>
          </div>
        </div>
      </template>

      <el-table :data="rules" stripe empty-text="暂无规则，点击右上角「新增策略规则」">
        <el-table-column prop="name" label="规则名称" min-width="160" />
        <el-table-column label="品种 / 周期" width="110">
          <template #default="{ row }">{{ row.symbol }} · {{ row.timeframe }}</template>
        </el-table-column>
        <el-table-column label="触发条件" min-width="190">
          <template #default="{ row }">
            <el-tag v-for="p in row.patterns" :key="p" size="small" class="tag">
              {{ patternName(p) }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column label="方向 / 趋势" width="130">
          <template #default="{ row }">
            {{ dirLabel(row.direction_filter) }} / {{ row.trend_filter === 'ma200' ? '顺MA200' : '不限' }}
          </template>
        </el-table-column>
        <el-table-column label="仓位与止盈止损" width="190">
          <template #default="{ row }">
            {{ row.lot }}手 · {{ slModeLabel(row.sl_mode) }} · {{ tpModeLabel(row.tp_mode, row.tp_value) }}
          </template>
        </el-table-column>
        <el-table-column label="推送通道 / 有效期" width="145">
          <template #default="{ row }">
            <span>{{ notifyText(row) }}</span>
            <span class="sub"> · {{ row.expire_minutes }}m</span>
          </template>
        </el-table-column>
        <el-table-column label="启用" width="75">
          <template #default="{ row }">
            <el-switch :model-value="row.enabled" @change="(v) => toggleRule(row, v)" />
          </template>
        </el-table-column>
        <el-table-column label="最近检查" width="165">
          <template #default="{ row }">
            <div>{{ row.last_checked_at || '—' }}</div>
            <div v-if="row.last_error" class="sub danger">{{ row.last_error }}</div>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="210" fixed="right">
          <template #default="{ row }">
            <el-button text type="primary" @click="scanNow(row)">立即扫描</el-button>
            <el-button text @click="openDialog(row)">编辑</el-button>
            <el-button text type="danger" @click="removeRule(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog
      v-model="dialogOpen"
      :title="form.id ? '编辑策略参数规则' : '新增策略参数规则'"
      width="680px"
    >
      <el-form label-width="120px">
        <el-form-item label="规则名称">
          <el-input v-model="form.name" placeholder="留空自动生成，如 XAUUSD H1" />
        </el-form-item>
        <el-form-item label="品种">
          <SymbolSelect v-model="form.symbol" class="w200" />
        </el-form-item>
        <el-form-item label="K 线周期">
          <el-select v-model="form.timeframe" class="w200">
            <el-option v-for="tf in TIMEFRAMES" :key="tf" :label="tf" :value="tf" />
          </el-select>
        </el-form-item>
        <el-form-item label="触发形态">
          <el-checkbox-group v-model="form.patterns">
            <el-checkbox value="pinbar">Pinbar（锤子线/流星线）</el-checkbox>
            <el-checkbox value="inside_breakout">孕线突破</el-checkbox>
            <el-checkbox value="engulfing">吞没形态</el-checkbox>
          </el-checkbox-group>
        </el-form-item>
        <el-form-item label="方向过滤">
          <el-radio-group v-model="form.direction_filter">
            <el-radio-button value="both">双向</el-radio-button>
            <el-radio-button value="buy">仅做多</el-radio-button>
            <el-radio-button value="sell">仅做空</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="趋势过滤">
          <el-radio-group v-model="form.trend_filter">
            <el-radio-button value="none">不限制</el-radio-button>
            <el-radio-button value="ma200">顺 MA200 趋势</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="建议手数">
          <el-input-number v-model="form.lot" :min="0.01" :step="0.01" :precision="2" />
        </el-form-item>
        <el-form-item label="止损计算">
          <el-select v-model="form.sl_mode" class="w160">
            <el-option label="形态极值 + 缓冲" value="pattern" />
            <el-option label="ATR14 倍数" value="atr" />
            <el-option label="固定价格距离" value="fixed" />
          </el-select>
          <el-input-number v-model="form.sl_value" :min="0" :step="0.5" :precision="2" class="ml8" />
          <span class="hint ml8">
            {{ form.sl_mode === 'pattern' ? '缓冲(0=自动)' : form.sl_mode === 'atr' ? 'ATR 倍数(0=1.5x)' : '价格距离' }}
          </span>
        </el-form-item>
        <el-form-item label="止盈计算">
          <el-select v-model="form.tp_mode" class="w160">
            <el-option label="按盈亏比 (R)" value="rr" />
            <el-option label="固定价格距离" value="fixed" />
            <el-option label="不设止盈" value="none" />
          </el-select>
          <el-input-number
            v-if="form.tp_mode !== 'none'"
            v-model="form.tp_value"
            :min="0.1"
            :step="0.5"
            :precision="2"
            class="ml8"
          />
        </el-form-item>
        <el-form-item label="审批有效期">
          <el-input-number v-model="form.expire_minutes" :min="1" :max="1440" />
          <span class="hint ml8">分钟（超时未审批自动作废）</span>
        </el-form-item>
        <el-form-item label="推送通道">
          <el-checkbox v-model="form.notify_weixin">微信推送</el-checkbox>
          <el-checkbox v-model="form.notify_email">邮件推送</el-checkbox>
        </el-form-item>
        <el-form-item label="启用状态">
          <el-switch v-model="form.enabled" />
        </el-form-item>

        <el-collapse class="adv-collapse">
          <el-collapse-item title="形态识别精细参数（可选，已预填推荐默认值）" name="params">
            <el-form-item label="Pinbar 主影线占比 ≥">
              <el-input-number
                v-model="form.pattern_params.pinbar_min_wick_ratio"
                :min="0.3"
                :max="0.95"
                :step="0.05"
                :precision="2"
              />
            </el-form-item>
            <el-form-item label="Pinbar 实体占比 ≤">
              <el-input-number
                v-model="form.pattern_params.pinbar_max_body_ratio"
                :min="0.05"
                :max="0.6"
                :step="0.05"
                :precision="2"
              />
            </el-form-item>
            <el-form-item label="Pinbar 反影线占比 ≤">
              <el-input-number
                v-model="form.pattern_params.pinbar_max_opposite_wick_ratio"
                :min="0.05"
                :max="0.45"
                :step="0.05"
                :precision="2"
              />
            </el-form-item>
            <el-form-item label="Pinbar 影/实比 ≥">
              <el-input-number
                v-model="form.pattern_params.pinbar_min_wick_body_ratio"
                :min="1.0"
                :max="10.0"
                :step="0.5"
                :precision="1"
              />
            </el-form-item>
            <el-form-item label="孕线最大连续根数">
              <el-input-number
                v-model="form.pattern_params.inside_max_bars"
                :min="1"
                :max="5"
                :step="1"
              />
            </el-form-item>
            <el-form-item label="吞没实体倍数 ≥">
              <el-input-number
                v-model="form.pattern_params.engulf_min_ratio"
                :min="1.0"
                :max="5.0"
                :step="0.1"
                :precision="2"
              />
            </el-form-item>
            <el-form-item label="吞没实体占比 ≥">
              <el-input-number
                v-model="form.pattern_params.engulf_min_body_ratio"
                :min="0.2"
                :max="0.95"
                :step="0.05"
                :precision="2"
              />
            </el-form-item>
          </el-collapse-item>
        </el-collapse>
      </el-form>
      <template #footer>
        <el-button @click="dialogOpen = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="saveRule">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'
import {
  DEFAULT_PATTERN_PARAMS,
  TIMEFRAMES,
  dirLabel,
  errText,
  patternName,
  slModeLabel,
  tpModeLabel,
} from '../utils/approvals'

const router = useRouter()

const rules = ref([])
const loading = ref(false)
const dialogOpen = ref(false)
const saving = ref(false)
const defaults = reactive({
  notify_weixin: true,
  notify_email: true,
  expire_minutes: 60,
})

const form = reactive({
  id: null,
  name: '',
  symbol: 'XAUUSD',
  timeframe: 'H1',
  patterns: ['pinbar', 'inside_breakout', 'engulfing'],
  pattern_params: { ...DEFAULT_PATTERN_PARAMS },
  direction_filter: 'both',
  trend_filter: 'none',
  lot: 0.01,
  sl_mode: 'pattern',
  sl_value: 0,
  tp_mode: 'rr',
  tp_value: 2.0,
  expire_minutes: 60,
  notify_weixin: true,
  notify_email: true,
  enabled: true,
})

function notifyText(row) {
  const parts = []
  if (row.notify_weixin) parts.push('微信')
  if (row.notify_email) parts.push('邮件')
  return parts.length ? parts.join('/') : '无'
}

async function load() {
  loading.value = true
  try {
    const [rulesResp, setResp] = await Promise.all([
      client.get('/api/trade-approvals/rules'),
      client.get('/api/trade-approvals/settings'),
    ])
    rules.value = Array.isArray(rulesResp.data) ? rulesResp.data : []
    if (setResp.data) {
      defaults.notify_weixin = setResp.data.default_notify_weixin !== false
      defaults.notify_email = setResp.data.default_notify_email !== false
      defaults.expire_minutes = setResp.data.default_expire_minutes || 60
    }
  } finally {
    loading.value = false
  }
}

function openDialog(row = null) {
  if (row) {
    Object.assign(form, {
      id: row.id,
      name: row.name,
      symbol: row.symbol,
      timeframe: row.timeframe,
      patterns: [...(row.patterns || [])],
      pattern_params: { ...DEFAULT_PATTERN_PARAMS, ...(row.pattern_params || {}) },
      direction_filter: row.direction_filter || 'both',
      trend_filter: row.trend_filter || 'none',
      lot: Number(row.lot || 0.01),
      sl_mode: row.sl_mode || 'pattern',
      sl_value: Number(row.sl_value || 0),
      tp_mode: row.tp_mode || 'rr',
      tp_value: Number(row.tp_value || 2.0),
      expire_minutes: Number(row.expire_minutes || 60),
      notify_weixin: !!row.notify_weixin,
      notify_email: !!row.notify_email,
      enabled: !!row.enabled,
    })
  } else {
    Object.assign(form, {
      id: null,
      name: '',
      symbol: 'XAUUSD',
      timeframe: 'H1',
      patterns: ['pinbar', 'inside_breakout', 'engulfing'],
      pattern_params: { ...DEFAULT_PATTERN_PARAMS },
      direction_filter: 'both',
      trend_filter: 'none',
      lot: 0.01,
      sl_mode: 'pattern',
      sl_value: 0,
      tp_mode: 'rr',
      tp_value: 2.0,
      expire_minutes: defaults.expire_minutes,
      notify_weixin: defaults.notify_weixin,
      notify_email: defaults.notify_email,
      enabled: true,
    })
  }
  dialogOpen.value = true
}

async function saveRule() {
  saving.value = true
  try {
    const payload = {
      ...form,
      pattern_params: { ...form.pattern_params },
    }
    delete payload.id
    if (form.id) {
      await client.put(`/api/trade-approvals/rules/${form.id}`, payload)
      ElMessage.success('策略参数规则已更新')
    } else {
      await client.post('/api/trade-approvals/rules', payload)
      ElMessage.success('策略参数规则已创建')
    }
    dialogOpen.value = false
    await load()
  } catch (e) {
    ElMessage.error(errText(e, '保存规则失败'))
  } finally {
    saving.value = false
  }
}

async function toggleRule(row, enabled) {
  try {
    await client.put(`/api/trade-approvals/rules/${row.id}`, { enabled })
    await load()
  } catch (e) {
    ElMessage.error(errText(e, '切换状态失败'))
  }
}

async function removeRule(row) {
  await ElMessageBox.confirm(`删除策略规则「${row.name}」？`, '确认', { type: 'warning' })
  await client.delete(`/api/trade-approvals/rules/${row.id}`)
  ElMessage.success('已删除')
  await load()
}

async function scanNow(row) {
  try {
    const resp = await client.post(`/api/trade-approvals/rules/${row.id}/scan`)
    const created = (resp.data && resp.data.created) || []
    if (created.length) {
      ElMessage.success(`扫描命中 ${created.length} 个形态并已推送审批`)
      const first = created[0]
      router.push({ path: '/approvals', query: { id: first.id, uid: first.approval_uid } })
      return
    }
    ElMessage.info(resp.data.note || '当前最新已收盘 K 线未触发条件')
    await load()
  } catch (e) {
    ElMessage.error(errText(e, '扫描失败'))
  }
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
  flex-wrap: wrap;
  gap: 8px;
}
.head-actions {
  display: flex;
  align-items: center;
  gap: 8px;
}
.tag {
  margin-right: 4px;
}
.sub {
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.danger {
  color: var(--el-color-danger);
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.ml8 {
  margin-left: 8px;
}
.w160 {
  width: 160px;
}
.w200 {
  width: 200px;
}
.adv-collapse {
  margin-top: 8px;
}
</style>
