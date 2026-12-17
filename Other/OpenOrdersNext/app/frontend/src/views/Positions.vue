<template>
  <div>
    <div class="toolbar">
      <SymbolSelect v-model="symbol" placeholder="品种，如 XAUUSD" class="symbol" @change="refresh" />
      <el-button type="primary" :loading="loading" @click="refresh">刷新</el-button>
      <el-tag v-if="live" type="success" size="small">实时推送中</el-tag>
      <el-tag v-else type="info" size="small">实时连接断开，重连中</el-tag>
    </div>

    <el-alert v-if="error" :title="error" type="warning" show-icon class="alert" />

    <el-card v-if="account" class="block">
      <template #header>账户</template>
      <el-descriptions :column="descColumn" border>
        <el-descriptions-item
          v-for="(value, key) in account"
          :key="key"
          :label="key"
        >
          {{ value }}
        </el-descriptions-item>
      </el-descriptions>
    </el-card>

    <el-card class="block">
      <template #header>持仓（{{ positions.length }}）</template>
      <el-table :data="positions" stripe empty-text="暂无持仓">
        <el-table-column
          v-for="col in columns"
          :key="col"
          :prop="col"
          :label="col"
          min-width="110"
        >
          <template #default="{ row }">
            <span :class="col === 'profit' ? profitClass(row[col]) : ''">
              {{ row[col] }}
            </span>
          </template>
        </el-table-column>
        <el-table-column v-if="columns.includes('ticket')" label="操作" width="170">
          <template #default="{ row }">
            <el-button text @click="openModify(row)">改止盈止损</el-button>
            <el-button text type="danger" @click="closePosition(row)">
              平仓
            </el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog v-model="modifyDialog" title="改止盈止损（票号级）" width="440px">
      <el-form label-width="80px">
        <el-form-item label="票号">
          <span>{{ modify.ticket }}（{{ symbol }} 持仓）</span>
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
        <el-button type="primary" :loading="modifying" @click="submitModify">
          保存
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { computed, onMounted, onUnmounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'
import { useLivePositions } from '../composables/useLivePositions'

const symbol = ref('XAUUSD')
const account = ref(null)
const positions = ref([])
const loading = ref(false)
const error = ref('')
const modifyDialog = ref(false)
const modifying = ref(false)
const modify = reactive({ ticket: null, sl: null, tp: null })

// 账户描述表列数随窗口宽度降档（同订单记录详情的口径）：宽屏 4 列、
// 中屏 2 列、手机 1 列，避免窄屏把每格挤成竖条。
const descColumn = ref(4)
function updateDescColumn() {
  const w = window.innerWidth
  descColumn.value = w >= 1024 ? 4 : w >= 640 ? 2 : 1
}

// 持仓字段以网关返回为准（不同终端版本略有差异），按首行键名动态生成列。
const columns = computed(() =>
  positions.value.length ? Object.keys(positions.value[0]) : [],
)

function profitClass(v) {
  const n = Number(v)
  if (Number.isNaN(n)) return ''
  return n >= 0 ? 'profit-up' : 'profit-down'
}

// 实时推送（WebSocket，2 秒一推）：快照到达即替换账户与持仓；
// 终端异常时后端推 error，显示出来但不清掉已有数据。
const { live, connect, reconnect } = useLivePositions((snap) => {
  if (snap.error) {
    error.value = snap.error
    return
  }
  error.value = ''
  account.value = snap.account
  positions.value = Array.isArray(snap.positions) ? snap.positions : []
})

function refresh() {
  load()
  reconnect(symbol.value)
}

async function load() {
  loading.value = true
  error.value = ''
  try {
    const [acc, pos] = await Promise.all([
      client.get('/api/account', { params: { symbol: symbol.value } }),
      client.get('/api/positions', { params: { symbol: symbol.value } }),
    ])
    account.value = acc.data
    positions.value = Array.isArray(pos.data) ? pos.data : []
  } catch (e) {
    // 无终端/未登录终端时网关返回 503，把服务端说明直接显示出来。
    error.value =
      (e.response && e.response.data && e.response.data.detail) ||
      '加载失败（MT5 终端可能未连接）'
    account.value = null
    positions.value = []
  } finally {
    loading.value = false
  }
}

function openModify(row) {
  modify.ticket = row.ticket
  modify.sl = row.sl || null
  modify.tp = row.tp || null
  modifyDialog.value = true
}

async function submitModify() {
  modifying.value = true
  try {
    await client.post('/api/trade/modify-sltp', {
      symbol: symbol.value,
      ticket: modify.ticket,
      kind: 'position',
      sl: modify.sl,
      tp: modify.tp,
    })
    ElMessage.success('已修改')
    modifyDialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail) || '修改失败',
    )
  } finally {
    modifying.value = false
  }
}

async function closePosition(row) {
  await ElMessageBox.confirm(
    `平仓 ticket ${row.ticket}（${symbol.value}）？`,
    '确认平仓',
    { type: 'warning' },
  )
  try {
    await client.post('/api/trade/close', {
      symbol: symbol.value,
      ticket: row.ticket,
    })
    ElMessage.success('已提交平仓')
    await load()
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail) || '平仓失败',
    )
  }
}

onMounted(() => {
  updateDescColumn()
  window.addEventListener('resize', updateDescColumn)
  load()
  connect(symbol.value)
})
onUnmounted(() => window.removeEventListener('resize', updateDescColumn))
</script>

<style scoped>
.toolbar {
  display: flex;
  gap: 8px;
  margin-bottom: 12px;
  flex-wrap: wrap;
}
.symbol {
  width: 220px;
  max-width: calc(100vw - 140px);
}
.alert {
  margin-bottom: 12px;
}
.block {
  margin-bottom: 16px;
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.profit-up {
  color: #67c23a;
}
.profit-down {
  color: #f56c6c;
}
</style>
