<template>
  <div class="trade-page">
    <el-alert
      title="交易接口需要在服务端开启（环境变量打开交易开关）后才能真正下单；未开启时提交会返回服务端的明确报错。下单成功后会自动留档到订单记录。"
      type="info"
      show-icon
      class="alert"
    />
    <el-card class="pnl-card">
      <div class="pnl-head">
        <span class="pnl-title">当日盈亏</span>
        <span v-if="pnlLogin" class="hint">
          账号 …{{ String(pnlLogin).slice(-4) }}<span v-if="pnlServer"> · {{ pnlServer }}</span>
        </span>
        <el-button class="fr" text :loading="pnlLoading" @click="loadDailyPnl">
          刷新
        </el-button>
      </div>
      <div class="pnl-row">
        <div class="pnl-item pnl-total">
          <div class="pnl-label">总盈亏</div>
          <div class="pnl-value" :class="pnlClass(pnlTotal)">{{ fmtPnl(pnlTotal) }}</div>
        </div>
        <div class="pnl-item">
          <div class="pnl-label">已平仓</div>
          <div class="pnl-value" :class="pnlClass(pnlClosed)">{{ fmtPnl(pnlClosed) }}</div>
        </div>
        <div class="pnl-item">
          <div class="pnl-label">浮动</div>
          <div class="pnl-value" :class="pnlClass(pnlFloating)">{{ fmtPnl(pnlFloating) }}</div>
        </div>
      </div>
    </el-card>
    <el-card class="ia-card" @click="iaDialog = true">
      <div class="pnl-head">
        <span class="pnl-title">指标分析</span>
        <span class="hint">{{ normalizeSymbol(order.symbol) }} · 四周期共振</span>
        <el-button
          class="fr"
          text
          :loading="iaLoading"
          @click.stop="loadIndicatorAnalysis"
        >
          刷新
        </el-button>
      </div>
      <div v-if="iaError" class="ia-error">{{ iaError }}</div>
      <div v-else class="ia-row">
        <div v-for="item in iaSummary" :key="item.tf" class="ia-item">
          <span class="ia-tf">{{ item.tf }}</span>
          <el-tag v-if="item.resonance" :type="iaDirType(item.resonance.direction)" size="small">
            {{ iaDirText(item.resonance.direction) }}
          </el-tag>
          <span v-if="item.resonance" class="ia-votes">
            多 {{ item.resonance.bullish }} · 空 {{ item.resonance.bearish }} ·
            中性 {{ item.resonance.neutral }} · 净票 {{ item.resonance.score }}
          </span>
          <span v-else class="ia-votes">数据不足</span>
        </div>
      </div>
      <div class="ia-more">点击查看指标分析详情 ›</div>
    </el-card>
    <el-row :gutter="16">
      <el-col :span="12" :xs="24">
        <el-card>
          <template #header>开仓</template>
          <el-form label-width="90px">
            <el-form-item label="下单类型">
              <el-radio-group v-model="order.mode">
                <el-radio-button value="market">市价单</el-radio-button>
                <el-radio-button value="pending">挂单</el-radio-button>
                <el-radio-button value="drift">漂移止损单</el-radio-button>
              </el-radio-group>
            </el-form-item>
            <el-form-item label="品种">
              <SymbolSelect v-model="order.symbol" class="full" />
            </el-form-item>
            <el-form-item label="实时价格">
              <span class="quote-line">
                <span class="quote-item">
                  <span class="quote-label">买价</span>
                  <span class="quote-value profit-down">{{ fmtPrice(quote?.bid) }}</span>
                </span>
                <span class="quote-item">
                  <span class="quote-label">卖价</span>
                  <span class="quote-value profit-up">{{ fmtPrice(quote?.ask) }}</span>
                </span>
                <span class="quote-item">
                  <span class="quote-label">点差</span>
                  <span class="quote-value">{{ fmtSpread() }}</span>
                </span>
              </span>
            </el-form-item>
            <el-form-item label="方向">
              <el-radio-group v-model="order.direction">
                <el-radio-button value="buy">买入（多）</el-radio-button>
                <el-radio-button value="sell">卖出（空）</el-radio-button>
              </el-radio-group>
            </el-form-item>
            <el-form-item label="手数">
              <el-input-number v-model="order.volume" :min="0.01" :step="0.01" />
            </el-form-item>
            <el-form-item label="止损价">
              <el-input-number v-model="order.sl" :min="0" :precision="2" />
              <span class="hint">必填</span>
            </el-form-item>
            <el-form-item v-if="order.mode === 'market'" label="止盈价">
              <el-input-number v-model="order.tp" :min="0" :precision="2" />
              <span class="hint">0 = 不设</span>
            </el-form-item>
            <el-form-item v-if="order.mode === 'pending'" label="挂单价">
              <el-input-number v-model="order.pending_price" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item v-if="order.mode === 'pending'" label="挂单类型">
              <el-select v-model="order.pending_type" class="w200">
                <el-option label="自动（按挂单价与现价判断）" value="auto" />
                <el-option label="Buy Limit" value="buy_limit" />
                <el-option label="Sell Limit" value="sell_limit" />
                <el-option label="Buy Stop" value="buy_stop" />
                <el-option label="Sell Stop" value="sell_stop" />
              </el-select>
            </el-form-item>
            <el-form-item v-if="order.mode === 'drift'" label="止盈点数">
              <el-input-number v-model="order.profit_point" :min="0" :step="10" />
              <span class="hint">漂移单用止盈点数，不填止盈价</span>
            </el-form-item>
            <el-form-item label="策略">
              <el-select
                v-model="order.strategy_ids"
                multiple
                class="full"
                placeholder="至少选一个（留档快照）"
              >
                <el-option
                  v-for="s in strategies"
                  :key="s.id"
                  :label="s.name"
                  :value="s.id"
                />
              </el-select>
            </el-form-item>
            <el-form-item v-if="selectedNotes.length" label="注意事项">
              <el-alert
                v-for="n in selectedNotes"
                :key="n.id"
                :title="n.name"
                type="warning"
                show-icon
                :closable="false"
                class="strategy-note"
              >
                <div class="strategy-note-text">{{ n.notes }}</div>
              </el-alert>
            </el-form-item>
            <el-form-item label="开仓理由">
              <el-input v-model="order.reason" type="textarea" :rows="2" />
            </el-form-item>
            <el-form-item label="消息面">
              <el-input v-model="order.news" type="textarea" :rows="2" />
            </el-form-item>
            <el-form-item>
              <el-button
                type="primary"
                class="fill-btn"
                :loading="busy"
                @click="submitOrder"
              >
                下单
              </el-button>
            </el-form-item>
          </el-form>
        </el-card>
      </el-col>
      <el-col :span="12" :xs="24">
        <el-card>
          <template #header>批量改止损止盈（按方向）</template>
          <el-form label-width="90px">
            <el-form-item label="品种">
              <SymbolSelect v-model="batch.symbol" class="full" />
            </el-form-item>
            <el-form-item label="方向">
              <el-radio-group v-model="batch.direction">
                <el-radio-button value="buy">多单</el-radio-button>
                <el-radio-button value="sell">空单</el-radio-button>
              </el-radio-group>
            </el-form-item>
            <el-form-item label="止损价">
              <el-input-number v-model="batch.sl" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item label="止盈价">
              <el-input-number v-model="batch.tp" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item>
              <el-button
                type="primary"
                class="fill-btn"
                :loading="busy"
                @click="submitBatch"
              >
                批量修改
              </el-button>
            </el-form-item>
          </el-form>
        </el-card>

        <el-card v-if="result" class="result">
          <template #header>执行结果</template>
          <pre>{{ result }}</pre>
        </el-card>
      </el-col>
    </el-row>

    <el-card class="block">
      <template #header>
        当前挂单（{{ pending.length }}）
        <el-button class="fr" :loading="pendingLoading" @click="loadPending">
          刷新
        </el-button>
      </template>
      <el-alert
        v-if="pendingError"
        :title="pendingError"
        type="warning"
        show-icon
        :closable="false"
      />
      <el-table v-else :data="pending" stripe empty-text="暂无挂单">
        <el-table-column prop="ticket" label="票号" width="110" />
        <el-table-column prop="symbol" label="品种" width="100" />
        <el-table-column prop="type" label="类型" width="110" />
        <el-table-column prop="volume" label="手数" width="80" />
        <el-table-column prop="price_open" label="挂单价" width="110" />
        <el-table-column prop="price_current" label="现价" width="110" />
        <el-table-column prop="sl" label="止损" width="100" />
        <el-table-column prop="tp" label="止盈" width="100" />
        <el-table-column prop="time_setup" label="时间" width="160" />
        <el-table-column prop="magic" label="Magic" width="90" />
        <el-table-column prop="comment" label="备注" />
        <el-table-column label="操作" width="170">
          <template #default="{ row }">
            <el-button text @click="openModify(row)">改止盈止损</el-button>
            <el-button text type="danger" @click="removeOrder(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog
      v-model="iaDialog"
      :title="`指标分析（${normalizeSymbol(order.symbol)} · 单品种 × 四周期）`"
      width="min(1100px, 96vw)"
      top="4vh"
    >
      <div class="ia-dialog-head">
        <el-button :loading="iaLoading" @click="loadIndicatorAnalysis">刷新</el-button>
      </div>
      <IndicatorAnalysisView
        :data="iaData"
        :error-text="iaError"
        :loading="iaLoading"
      />
    </el-dialog>

    <el-dialog v-model="modifyDialog" title="改止盈止损（票号级）" width="440px">
      <el-form label-width="80px">
        <el-form-item label="票号">
          <span>{{ modify.ticket }}（{{ modify.symbol }} 挂单）</span>
        </el-form-item>
        <el-form-item label="止损价">
          <el-input-number v-model="modify.sl" :min="0" :precision="2" clearable />
        </el-form-item>
        <el-form-item label="止盈价">
          <el-input-number v-model="modify.tp" :min="0" :precision="2" clearable />
        </el-form-item>
        <div class="hint">留空 = 保持不变；填 0 = 清除；大于 0 = 设为该价。</div>
      </el-form>
      <template #footer>
        <el-button @click="modifyDialog = false">取消</el-button>
        <el-button type="primary" :loading="busy" @click="submitModify">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { computed, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'
import IndicatorAnalysisView from '../components/IndicatorAnalysisView.vue'
import { useLivePositions } from '../composables/useLivePositions'

const order = reactive({
  mode: 'market',
  symbol: 'XAUUSD',
  direction: 'buy',
  volume: 0.01,
  sl: 0,
  tp: 0,
  pending_price: 0,
  pending_type: 'auto',
  profit_point: 0,
  strategy_ids: [],
  reason: '',
  news: '',
})
const batch = reactive({ symbol: 'XAUUSD', direction: 'buy', sl: null, tp: null })
const busy = ref(false)
const result = ref('')
const strategies = ref([])
const pending = ref([])
const pendingLoading = ref(false)
const pendingError = ref('')
const modifyDialog = ref(false)
const modify = reactive({ ticket: null, symbol: '', sl: null, tp: null })

function errText(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function call(path, payload) {
  busy.value = true
  try {
    const resp = await client.post(path, payload)
    result.value = JSON.stringify(resp.data, null, 2)
    ElMessage.success('已提交')
    return resp.data
  } catch (e) {
    ElMessage.error(errText(e, '提交失败'))
    return null
  } finally {
    busy.value = false
  }
}

const OPERATION_BY_MODE = {
  market: { buy: 'Buy', sell: 'Sell' },
  pending: { buy: 'PendingBuy', sell: 'PendingSell' },
  drift: { buy: 'DriftBuy', sell: 'DriftSell' },
}

async function submitOrder() {
  if (!order.reason.trim()) {
    ElMessage.warning('请填写开仓理由')
    return
  }
  if (!order.strategy_ids.length) {
    ElMessage.warning('请至少选择一个策略')
    return
  }
  const operation = OPERATION_BY_MODE[order.mode][order.direction]
  if (order.mode === 'drift') {
    await ElMessageBox.confirm(
      `确认提交漂移止损单？${operation} ${order.symbol} ${order.volume} 手，` +
        `止损 ${order.sl}，止盈点数 ${order.profit_point}`,
      '确认漂移止损开仓',
      { type: 'warning' },
    )
  }
  const data = await call('/api/trade/order', {
    operation,
    symbol: order.symbol,
    volume: order.volume,
    sl: order.sl,
    tp: order.mode === 'market' ? order.tp : 0,
    pending_price: order.mode === 'pending' ? order.pending_price : 0,
    pending_type: order.pending_type,
    profit_point: order.mode === 'drift' ? order.profit_point : 0,
    strategy_ids: order.strategy_ids,
    reason: order.reason,
    news: order.news,
  })
  if (data && order.mode === 'pending') {
    await loadPending()
  }
}

function submitBatch() {
  call('/api/trade/batch-sltp', {
    symbol: batch.symbol,
    direction: batch.direction,
    sl: batch.sl,
    tp: batch.tp,
  })
}

async function loadPending() {
  pendingLoading.value = true
  pendingError.value = ''
  try {
    const resp = await client.get('/api/pending-orders')
    pending.value = Array.isArray(resp.data) ? resp.data : []
  } catch (e) {
    pending.value = []
    pendingError.value = errText(e, '挂单加载失败（MT5 终端可能未连接）')
  } finally {
    pendingLoading.value = false
  }
}

async function removeOrder(row) {
  await ElMessageBox.confirm(
    `删除挂单 ${row.ticket}（${row.symbol} ${row.type} ${row.volume} 手 @ ${row.price_open}）？`,
    '确认删除挂单',
    { type: 'warning' },
  )
  busy.value = true
  try {
    await client.post('/api/trade/delete-order', {
      symbol: row.symbol,
      ticket: row.ticket,
    })
    ElMessage.success('已删除')
    await loadPending()
  } catch (e) {
    ElMessage.error(errText(e, '删除失败'))
  } finally {
    busy.value = false
  }
}

function openModify(row) {
  modify.ticket = row.ticket
  modify.symbol = row.symbol
  modify.sl = row.sl || null
  modify.tp = row.tp || null
  modifyDialog.value = true
}

async function submitModify() {
  busy.value = true
  try {
    await client.post('/api/trade/modify-sltp', {
      symbol: modify.symbol,
      ticket: modify.ticket,
      kind: 'order',
      sl: modify.sl,
      tp: modify.tp,
    })
    ElMessage.success('已修改')
    modifyDialog.value = false
    await loadPending()
  } catch (e) {
    ElMessage.error(errText(e, '修改失败'))
  } finally {
    busy.value = false
  }
}

const selectedNotes = computed(() =>
  strategies.value.filter(
    (s) => order.strategy_ids.includes(s.id) && s.notes,
  ),
)

async function loadStrategies() {
  try {
    const resp = await client.get('/api/trading-strategies')
    strategies.value = Array.isArray(resp.data) ? resp.data : []
  } catch (e) {
    strategies.value = []
  }
}

async function loadDefaultLots() {
  try {
    const resp = await client.get('/api/trade-config')
    const lots = resp.data && resp.data.default_lots
    if (typeof lots === 'number' && lots > 0) order.volume = lots
  } catch (e) {
    /* 未配置默认手数时保持内置 0.01 */
  }
}

// 实时价格：随开仓品种显示买价/卖价/点差，每 1.5 秒轮询
// /api/market/quote；切换品种立即清旧价并拉新价。取价失败
// 显示 -- 占位不刷屏；迟到响应（已切品种）直接丢弃。
const quote = ref(null)
let quoteTimer = null

function normalizeSymbol(v) {
  return (v || '').trim().toUpperCase() || 'XAUUSD'
}

function fmtPrice(v) {
  if (v === null || v === undefined || Number.isNaN(v)) return '--'
  const digits =
    quote.value && typeof quote.value.digits === 'number'
      ? quote.value.digits
      : 2
  return Number(v).toFixed(digits)
}

function fmtSpread() {
  const q = quote.value
  if (!q || typeof q.spread !== 'number') return '--'
  if (typeof q.spread_points === 'number') return `${q.spread_points} 点`
  return fmtPrice(q.spread)
}

async function loadQuote() {
  const symbol = normalizeSymbol(order.symbol)
  try {
    const resp = await client.get('/api/market/quote', {
      params: { symbol },
    })
    if (normalizeSymbol(order.symbol) !== symbol) return
    quote.value = resp.data || null
  } catch (e) {
    if (normalizeSymbol(order.symbol) === symbol) quote.value = null
  }
}

watch(
  () => order.symbol,
  () => {
    quote.value = null
    loadQuote()
    loadIndicatorAnalysis()
  },
)

// 指标分析统计：开仓页展示当前品种四周期共振汇总（多/空/中性
// 票数与净票），点击卡片弹出与指标分析页相同的完整界面。
// 与指标分析页共用 /api/market/indicator-analysis（服务端缓存
// 30 秒），进页面拉取、切品种重拉、每 30 秒自动刷新；取数失败
// 在卡片内显示原因，不报错刷屏；迟到响应（已切品种）直接丢弃。
const iaData = ref({})
const iaLoading = ref(false)
const iaLoadError = ref('')
const iaDialog = ref(false)
let iaTimer = null

const iaError = computed(() => iaLoadError.value || iaData.value.error || '')

const iaSummary = computed(() => {
  const tfs = iaData.value.timeframes || ['M30', 'H1', 'H4', 'D1']
  const periods = iaData.value.periods || {}
  return tfs.map((tf) => ({
    tf,
    resonance: (periods[tf] && periods[tf].resonance) || null,
  }))
})

function iaDirText(d) {
  return { bullish: '多', bearish: '空', neutral: '中性' }[d] || '—'
}

function iaDirType(d) {
  return { bullish: 'success', bearish: 'danger', neutral: 'info' }[d] || 'info'
}

async function loadIndicatorAnalysis() {
  const symbol = normalizeSymbol(order.symbol)
  iaLoading.value = true
  try {
    const resp = await client.get('/api/market/indicator-analysis', {
      params: { symbol },
      timeout: 120000,
    })
    if (normalizeSymbol(order.symbol) !== symbol) return
    iaData.value = resp.data || {}
    iaLoadError.value = ''
  } catch (e) {
    if (normalizeSymbol(order.symbol) !== symbol) return
    iaData.value = {}
    iaLoadError.value =
      (e.response && e.response.data && e.response.data.detail) ||
      '指标分析不可用（MT5 终端未连接时正常）'
  } finally {
    iaLoading.value = false
  }
}

// 当日盈亏：已平仓部分进页面拉取并每 30 秒刷新，浮动部分随
// 持仓 WebSocket 快照的净值-余额实时更新（全部持仓口径，与后端
// /api/market/daily-pnl 的浮动一致）。取数失败显示 --，不报错刷屏。
const pnlClosed = ref(null)
const pnlFloating = ref(null)
const pnlLogin = ref(null)
const pnlServer = ref('')
const pnlLoading = ref(false)
let pnlTimer = null

const pnlTotal = computed(() =>
  pnlClosed.value === null || pnlFloating.value === null
    ? null
    : pnlClosed.value + pnlFloating.value,
)

function fmtPnl(v) {
  if (v === null || v === undefined || Number.isNaN(v)) return '--'
  const sign = v > 0 ? '+' : ''
  return `${sign}${v.toFixed(2)}`
}

function pnlClass(v) {
  if (v === null || v === undefined || v === 0) return ''
  return v > 0 ? 'profit-up' : 'profit-down'
}

async function loadDailyPnl() {
  pnlLoading.value = true
  try {
    const resp = await client.get('/api/market/daily-pnl', {
      params: { symbol: order.symbol },
    })
    const d = resp.data || {}
    if (typeof d.closed_profit === 'number') pnlClosed.value = d.closed_profit
    if (typeof d.floating_profit === 'number') {
      pnlFloating.value = d.floating_profit
    }
    if (d.login) pnlLogin.value = d.login
    if (d.server) pnlServer.value = d.server
  } catch (e) {
    /* 终端未连接等：保留上次数值，首次失败保持 -- 占位 */
  } finally {
    pnlLoading.value = false
  }
}

// 当前挂单随持仓实时推送一起更新（快照里的 pending_orders 为
// 全部挂单，与 loadPending 的口径一致）；当日盈亏浮动与账号
// 也随快照更新，账号切换后尾号立即跟随，避免看错户。
const { connect: connectLive } = useLivePositions((snap) => {
  if (snap.error) return
  if (Array.isArray(snap.pending_orders)) {
    pending.value = snap.pending_orders
    pendingError.value = ''
  }
  const acc = snap.account
  if (acc) {
    if (acc.login) pnlLogin.value = acc.login
    if (acc.server) pnlServer.value = acc.server
    if (typeof acc.equity === 'number' && typeof acc.balance === 'number') {
      pnlFloating.value = acc.equity - acc.balance
    }
  }
})

onMounted(() => {
  loadStrategies()
  loadPending()
  loadDefaultLots()
  loadDailyPnl()
  loadQuote()
  loadIndicatorAnalysis()
  pnlTimer = setInterval(loadDailyPnl, 30000)
  iaTimer = setInterval(loadIndicatorAnalysis, 30000)
  quoteTimer = setInterval(loadQuote, 1500)
  connectLive(order.symbol)
})

onUnmounted(() => {
  if (pnlTimer) clearInterval(pnlTimer)
  if (quoteTimer) clearInterval(quoteTimer)
  if (iaTimer) clearInterval(iaTimer)
})
</script>

<style scoped>
.alert {
  margin-bottom: 12px;
}
.pnl-card {
  margin-bottom: 16px;
}
.pnl-head {
  display: flex;
  align-items: center;
  gap: 8px;
}
.pnl-title {
  font-weight: 600;
}
.pnl-head .fr {
  margin-left: auto;
}
.pnl-row {
  display: flex;
  gap: 12px;
  margin-top: 10px;
}
.pnl-item {
  flex: 1;
  text-align: right;
}
.pnl-item:first-child {
  text-align: left;
}
.pnl-label {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.pnl-value {
  font-size: 20px;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
}
.pnl-total .pnl-value {
  font-size: 26px;
}
.profit-up {
  color: #67c23a;
}
.profit-down {
  color: #f56c6c;
}
.ia-card {
  margin-bottom: 16px;
  cursor: pointer;
}
.ia-card:hover {
  border-color: var(--el-color-primary-light-5);
}
.ia-row {
  display: flex;
  flex-wrap: wrap;
  gap: 10px 28px;
  margin-top: 10px;
}
.ia-item {
  display: flex;
  align-items: center;
  gap: 8px;
}
.ia-tf {
  font-weight: 600;
}
.ia-votes {
  font-size: 13px;
  color: var(--el-text-color-secondary);
  font-variant-numeric: tabular-nums;
}
.ia-error {
  margin-top: 10px;
  font-size: 13px;
  color: var(--el-color-warning);
}
.ia-more {
  margin-top: 8px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
  text-align: right;
}
.ia-dialog-head {
  display: flex;
  justify-content: flex-end;
  margin-bottom: 10px;
}
.result {
  margin-top: 16px;
}
.result pre {
  margin: 0;
  font-size: 12.5px;
  white-space: pre-wrap;
}
.block {
  margin-top: 16px;
}
.fr {
  float: right;
}
.hint {
  margin-left: 8px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.full {
  width: 100%;
}
.strategy-note {
  width: 100%;
  margin-bottom: 6px;
}
.strategy-note-text {
  white-space: pre-wrap;
  word-break: break-word;
}
.quote-line {
  display: flex;
  flex-wrap: wrap;
  gap: 6px 18px;
  align-items: baseline;
}
.quote-label {
  color: var(--el-text-color-secondary);
  font-size: 12px;
  margin-right: 6px;
}
.quote-value {
  font-size: 16px;
  font-weight: 600;
  font-variant-numeric: tabular-nums;
}
.w200 {
  width: 200px;
}
/* 手机端:标签左对齐、控件右对齐,卡片与表单尽量铺满屏宽 */
@media (max-width: 768px) {
  .trade-page :deep(.el-card__body) {
    padding: 12px 10px;
  }
  .trade-page :deep(.el-form-item__label) {
    width: 72px !important;
    justify-content: flex-start;
    text-align: left;
    padding-right: 6px;
  }
  .trade-page :deep(.el-form-item__content) {
    justify-content: flex-end;
  }
  .trade-page .fill-btn {
    width: 100%;
  }
}
</style>
