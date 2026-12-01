<template>
  <div class="trade-page">
    <el-alert
      title="交易接口需要在服务端开启（环境变量打开交易开关）后才能真正下单；未开启时提交会返回服务端的明确报错。下单成功后会自动留档到订单记录。"
      type="info"
      show-icon
      class="alert"
    />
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
              <el-input v-model="order.symbol" />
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
              <el-input v-model="batch.symbol" />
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
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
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

// 当前挂单随持仓实时推送一起更新（快照里的 pending_orders 为
// 全部挂单，与 loadPending 的口径一致）。
const { connect: connectLive } = useLivePositions((snap) => {
  if (!snap.error && Array.isArray(snap.pending_orders)) {
    pending.value = snap.pending_orders
    pendingError.value = ''
  }
})

onMounted(() => {
  loadStrategies()
  loadPending()
  loadDefaultLots()
  connectLive(order.symbol)
})
</script>

<style scoped>
.alert {
  margin-bottom: 12px;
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
