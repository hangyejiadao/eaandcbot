<template>
  <div class="approvals-page">
    <el-alert type="info" show-icon :closable="false" class="block">
      <template #title>
        仅当你在本页点击「通过并开仓」后才会经 EA 通道下单；点击「拒绝」或超过有效期则不会开仓。
        <router-link class="quick-link" to="/approval-rules">策略参数配置</router-link>
        ·
        <router-link class="quick-link" to="/approval-push-config">推送配置</router-link>
        ·
        <router-link class="quick-link" to="/approval-records">推送记录</router-link>
      </template>
    </el-alert>

    <!-- 聚焦的审批单卡片（支持从推送链接 ?id=...&uid=... 直接打开） -->
    <el-card v-if="focused" class="block focus-card">
      <template #header>
        <div class="card-head">
          <div class="head-left">
            <span class="focus-title">
              审批单 #{{ focused.id }} · {{ focused.symbol }}（{{ focused.timeframe }}）
            </span>
            <el-tag :type="focused.direction === 'buy' ? 'success' : 'danger'" effect="dark">
              {{ focused.direction === 'buy' ? '买入（Buy）' : '卖出（Sell）' }}
            </el-tag>
            <el-tag type="warning" effect="plain">{{ focused.pattern_label }}</el-tag>
            <el-tag :type="statusTag(focused.status)">{{ statusLabel(focused.status) }}</el-tag>
          </div>
          <div class="head-actions">
            <el-button size="small" @click="copyLink(focused)">复制跳转链接</el-button>
            <el-button size="small" @click="refreshFocused">刷新</el-button>
          </div>
        </div>
      </template>

      <el-row :gutter="16">
        <el-col :span="12" :xs="24">
          <el-descriptions :column="1" border size="small" class="desc">
            <el-descriptions-item label="触发规则">{{ focused.rule_name || '—' }}</el-descriptions-item>
            <el-descriptions-item label="K 线时间">{{ focused.bar_time || '模拟测试' }}</el-descriptions-item>
            <el-descriptions-item label="触发说明">{{ focused.reason }}</el-descriptions-item>
            <el-descriptions-item label="触发时报价">
              <span v-if="focused.context && focused.context.tick">
                Bid {{ focused.context.tick.bid }} / Ask {{ focused.context.tick.ask }}
              </span>
              <span v-else>参考价 {{ focused.suggested_entry }}</span>
            </el-descriptions-item>
            <el-descriptions-item label="创建时间">{{ focused.created_at }}</el-descriptions-item>
            <el-descriptions-item label="有效期至">{{ focused.expires_at }}</el-descriptions-item>
            <el-descriptions-item label="推送结果">{{ focused.notify_status || '—' }}</el-descriptions-item>
          </el-descriptions>

          <!-- 微型 K 线形态预览 -->
          <div v-if="chartData" class="mini-chart-wrap">
            <div class="mini-chart-title">
              触发 K 线快照（最近 {{ chartData.bars.length }} 根已收盘 K 线）
            </div>
            <svg
              :viewBox="`0 0 ${chartData.width} ${chartData.height}`"
              class="mini-chart"
              preserveAspectRatio="none"
            >
              <line
                v-for="ref in chartData.refLines"
                :key="ref.label"
                :x1="0"
                :x2="chartData.width"
                :y1="ref.y"
                :y2="ref.y"
                :stroke="ref.color"
                stroke-width="1"
                stroke-dasharray="4 3"
              />
              <g v-for="c in chartData.candles" :key="c.idx">
                <line
                  :x1="c.cx"
                  :x2="c.cx"
                  :y1="c.yHigh"
                  :y2="c.yLow"
                  :stroke="c.color"
                  stroke-width="1.5"
                />
                <rect
                  :x="c.xBody"
                  :y="c.yBody"
                  :width="c.wBody"
                  :height="c.hBody"
                  :fill="c.color"
                  :opacity="c.isLast ? 1 : 0.78"
                />
              </g>
            </svg>
            <div class="mini-legend">
              <span v-for="ref in chartData.refLines" :key="ref.label" :style="{ color: ref.color }">
                {{ ref.label }}: {{ ref.price }}
              </span>
            </div>
          </div>
        </el-col>

        <el-col :span="12" :xs="24">
          <template v-if="focused.status === 'pending'">
            <div class="decision-box">
              <div class="decision-title">审批与下单参数确认</div>
              <el-form label-width="90px">
                <el-form-item label="下单手数">
                  <el-input-number v-model="decision.lot" :min="0.01" :step="0.01" :precision="2" />
                </el-form-item>
                <el-form-item label="止损价格">
                  <el-input-number v-model="decision.stop_loss" :min="0" :precision="pricePrecision" />
                </el-form-item>
                <el-form-item label="止盈价格">
                  <el-input-number v-model="decision.take_profit" :min="0" :precision="pricePrecision" />
                  <span class="hint ml8">0 = 不设</span>
                </el-form-item>
                <el-form-item label="审批备注">
                  <el-input v-model="decision.note" placeholder="可选：记录审批依据或拒绝原因" />
                </el-form-item>
              </el-form>
              <div class="decision-actions">
                <el-button
                  type="success"
                  size="large"
                  :loading="acting"
                  @click="approveFocused"
                >
                  通过并开仓
                </el-button>
                <el-button
                  type="danger"
                  size="large"
                  plain
                  :loading="acting"
                  @click="rejectFocused"
                >
                  拒绝（不开仓）
                </el-button>
              </div>
            </div>
          </template>

          <template v-else>
            <el-descriptions :column="1" border size="small" class="desc">
              <el-descriptions-item label="审批状态">
                <el-tag :type="statusTag(focused.status)">{{ statusLabel(focused.status) }}</el-tag>
              </el-descriptions-item>
              <el-descriptions-item label="裁决时间">{{ focused.decided_at || '—' }}</el-descriptions-item>
              <el-descriptions-item label="操作人">{{ focused.decided_by || '—' }}</el-descriptions-item>
              <el-descriptions-item label="审批备注">{{ focused.decision_note || '—' }}</el-descriptions-item>
              <el-descriptions-item v-if="focused.executed_lot" label="执行参数">
                {{ focused.executed_lot }} 手 / SL {{ focused.executed_sl }} / TP {{ focused.executed_tp || '不设' }}
              </el-descriptions-item>
              <el-descriptions-item v-if="focused.trade_order_record_id" label="订单记录编号">
                #{{ focused.trade_order_record_id }}
              </el-descriptions-item>
              <el-descriptions-item v-if="focused.ea_request" label="EA 请求">
                <code>{{ focused.ea_request }}</code>
              </el-descriptions-item>
              <el-descriptions-item v-if="focused.ea_response" label="EA 应答">
                <code>{{ focused.ea_response }}</code>
              </el-descriptions-item>
              <el-descriptions-item v-if="focused.error" label="错误信息">
                <span class="danger">{{ focused.error }}</span>
              </el-descriptions-item>
            </el-descriptions>
          </template>
        </el-col>
      </el-row>
    </el-card>

    <el-card v-else class="block">
      <el-empty description="当前暂无可审批信号；可前往「策略参数配置」添加条件，或前往「推送配置」发送模拟测试推送" />
    </el-card>

    <!-- 待审批队列 -->
    <el-card>
      <template #header>
        <div class="card-head">
          <span>待审批队列（{{ pendingList.length }}）</span>
          <div class="head-actions">
            <el-button size="small" @click="$router.push('/approval-records')">查看全部推送记录</el-button>
            <el-button size="small" :loading="loadingList" @click="loadQueue">刷新</el-button>
          </div>
        </div>
      </template>
      <el-table :data="pendingList" stripe empty-text="暂无待审批信号" @row-click="selectApproval">
        <el-table-column prop="id" label="#" width="65" />
        <el-table-column label="品种 / 周期" width="120">
          <template #default="{ row }">{{ row.symbol }} · {{ row.timeframe }}</template>
        </el-table-column>
        <el-table-column label="方向" width="80">
          <template #default="{ row }">
            <el-tag :type="row.direction === 'buy' ? 'success' : 'danger'" size="small">
              {{ row.direction === 'buy' ? '买入' : '卖出' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="pattern_label" label="触发条件" width="160" />
        <el-table-column label="建议参数" min-width="210">
          <template #default="{ row }">
            {{ row.lot }}手 · 价{{ row.suggested_entry }} · SL {{ row.stop_loss }} · TP {{ row.take_profit || '无' }}
          </template>
        </el-table-column>
        <el-table-column prop="expires_at" label="有效期至" width="165" />
        <el-table-column label="操作" width="145" fixed="right">
          <template #default="{ row }">
            <el-button text type="primary" @click.stop="selectApproval(row)">去审批</el-button>
            <el-button text @click.stop="copyLink(row)">复制链接</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import { copyText } from '../utils/clipboard'
import { buildApprovalUrl, errText, statusLabel, statusTag } from '../utils/approvals'

const route = useRoute()
const router = useRouter()

const pendingList = ref([])
const focused = ref(null)
const loadingList = ref(false)
const acting = ref(false)
const effectiveBaseUrl = ref('')

const decision = reactive({
  lot: 0.01,
  stop_loss: 0,
  take_profit: 0,
  note: '',
})

const pricePrecision = computed(() => {
  const d = focused.value && focused.value.context && focused.value.context.digits
  return typeof d === 'number' && d >= 0 && d <= 6 ? d : 2
})

const chartData = computed(() => {
  const item = focused.value
  const bars = item && item.context && Array.isArray(item.context.recent_bars)
    ? item.context.recent_bars
    : []
  if (!bars.length) return null
  const width = 420
  const height = 160
  const prices = []
  bars.forEach((b) => {
    prices.push(Number(b.high), Number(b.low))
  })
  const entry = Number(item.suggested_entry || 0)
  const sl = Number(item.stop_loss || 0)
  const tp = Number(item.take_profit || 0)
  if (entry > 0) prices.push(entry)
  if (sl > 0) prices.push(sl)
  if (tp > 0) prices.push(tp)

  let minP = Math.min(...prices)
  let maxP = Math.max(...prices)
  const pad = Math.max((maxP - minP) * 0.1, 0.01)
  minP -= pad
  maxP += pad
  const span = maxP - minP || 1
  const toY = (p) => ((maxP - p) / span) * (height - 16) + 8

  const step = width / Math.max(bars.length, 1)
  const bw = Math.max(6, Math.min(18, step * 0.58))
  const candles = bars.map((b, idx) => {
    const o = Number(b.open)
    const c = Number(b.close)
    const h = Number(b.high)
    const l = Number(b.low)
    const up = c >= o
    const cx = idx * step + step / 2
    const yO = toY(o)
    const yC = toY(c)
    return {
      idx,
      cx,
      yHigh: toY(h),
      yLow: toY(l),
      xBody: cx - bw / 2,
      yBody: Math.min(yO, yC),
      wBody: bw,
      hBody: Math.max(2, Math.abs(yO - yC)),
      color: up ? '#26a69a' : '#ef5350',
      isLast: idx === bars.length - 1,
    }
  })

  const refLines = []
  if (entry > 0) refLines.push({ label: '参考价', price: entry, y: toY(entry), color: '#409eff' })
  if (sl > 0) refLines.push({ label: '止损', price: sl, y: toY(sl), color: '#f56c6c' })
  if (tp > 0) refLines.push({ label: '止盈', price: tp, y: toY(tp), color: '#67c23a' })

  return { width, height, bars, candles, refLines }
})

function syncDecisionFromFocused() {
  if (!focused.value) return
  decision.lot = Number(focused.value.lot || 0.01)
  decision.stop_loss = Number(focused.value.stop_loss || 0)
  decision.take_profit = Number(focused.value.take_profit || 0)
  decision.note = ''
}

async function copyLink(item) {
  const ok = await copyText(buildApprovalUrl(item, effectiveBaseUrl.value))
  if (ok) ElMessage.success('跳转链接已复制')
  else ElMessage.warning('复制失败')
}

async function loadQueue() {
  loadingList.value = true
  try {
    const [pendingResp, setResp] = await Promise.all([
      client.get('/api/trade-approvals', { params: { status: 'pending', limit: 100 } }),
      client.get('/api/trade-approvals/settings'),
    ])
    pendingList.value = Array.isArray(pendingResp.data) ? pendingResp.data : []
    effectiveBaseUrl.value = (setResp.data && setResp.data.effective_base_url) || window.location.origin
    if (!route.query.id && !focused.value && pendingList.value.length) {
      focused.value = pendingList.value[0]
      syncDecisionFromFocused()
    }
  } finally {
    loadingList.value = false
  }
}

async function loadFocusedFromQuery() {
  const rawId = route.query.id
  if (!rawId) return
  try {
    const resp = await client.get(`/api/trade-approvals/${rawId}`, {
      params: { uid: route.query.uid || '' },
    })
    focused.value = resp.data
    syncDecisionFromFocused()
  } catch (e) {
    ElMessage.error(errText(e, '未能加载指定的审批单'))
  }
}

async function refreshFocused() {
  if (!focused.value) return
  const resp = await client.get(`/api/trade-approvals/${focused.value.id}`)
  focused.value = resp.data
  syncDecisionFromFocused()
  await loadQueue()
}

function selectApproval(row) {
  focused.value = row
  syncDecisionFromFocused()
  router.replace({ path: '/approvals', query: { id: row.id, uid: row.approval_uid } })
}

async function approveFocused() {
  if (!focused.value) return
  const item = focused.value
  const dirText = item.direction === 'buy' ? '买入（Buy）' : '卖出（Sell）'
  await ElMessageBox.confirm(
    `确认审批通过并立即下单？\n${item.symbol} ${dirText} ${decision.lot} 手，止损 ${decision.stop_loss}，止盈 ${decision.take_profit || '不设'}`,
    '确认审批开仓',
    { type: 'warning', confirmButtonText: '确认开仓', cancelButtonText: '取消' },
  )
  acting.value = true
  try {
    const resp = await client.post(`/api/trade-approvals/${item.id}/approve`, {
      lot: decision.lot,
      stop_loss: decision.stop_loss,
      take_profit: decision.take_profit,
      note: decision.note,
    })
    focused.value = resp.data
    if (resp.data.status === 'approved') {
      ElMessage.success('审批通过，已提交开仓')
    } else {
      ElMessage.error(resp.data.error || '下单执行未成功，请核对详细信息')
    }
    await loadQueue()
  } catch (e) {
    ElMessage.error(errText(e, '审批下单失败'))
    await loadQueue()
  } finally {
    acting.value = false
  }
}

async function rejectFocused() {
  if (!focused.value) return
  const item = focused.value
  await ElMessageBox.confirm(
    `确认拒绝审批单 #${item.id}（${item.symbol} ${item.pattern_label}）？拒绝后不会开仓。`,
    '确认拒绝',
    { type: 'info', confirmButtonText: '确认拒绝', cancelButtonText: '取消' },
  )
  acting.value = true
  try {
    const resp = await client.post(`/api/trade-approvals/${item.id}/reject`, {
      note: decision.note,
    })
    focused.value = resp.data
    ElMessage.success('已拒绝该开仓信号')
    await loadQueue()
  } catch (e) {
    ElMessage.error(errText(e, '拒绝失败'))
  } finally {
    acting.value = false
  }
}

watch(
  () => [route.query.id, route.query.uid],
  () => {
    if (route.query.id) loadFocusedFromQuery()
  },
)

onMounted(async () => {
  await Promise.all([loadQueue(), loadFocusedFromQuery()])
})
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.quick-link {
  color: var(--el-color-primary);
  text-decoration: none;
  margin: 0 4px;
}
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
}
.head-left {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}
.head-actions {
  display: flex;
  align-items: center;
  gap: 8px;
}
.focus-card {
  border-color: var(--el-color-primary-light-5);
}
.focus-title {
  font-weight: 600;
  font-size: 15px;
}
.desc {
  margin-bottom: 12px;
}
.mini-chart-wrap {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  padding: 10px 12px;
  background: #fafafa;
}
.mini-chart-title {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  margin-bottom: 6px;
}
.mini-chart {
  width: 100%;
  height: 160px;
  display: block;
}
.mini-legend {
  display: flex;
  gap: 14px;
  flex-wrap: wrap;
  margin-top: 6px;
  font-size: 12px;
}
.decision-box {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  padding: 14px;
  background: #fcfcfd;
}
.decision-title {
  font-weight: 600;
  margin-bottom: 12px;
}
.decision-actions {
  display: flex;
  gap: 12px;
  flex-wrap: wrap;
  margin-top: 8px;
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
</style>
