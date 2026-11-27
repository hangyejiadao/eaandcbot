<template>
  <div>
    <div class="toolbar">
      <el-input v-model="symbol" placeholder="品种，如 XAUUSD" class="symbol" />
      <el-button type="primary" :loading="loading" @click="load">刷新</el-button>
    </div>

    <el-alert v-if="error" :title="error" type="warning" show-icon class="alert" />

    <el-card v-if="account" class="block">
      <template #header>账户</template>
      <el-descriptions :column="4" border>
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
        <el-table-column v-if="columns.includes('ticket')" label="操作" width="90">
          <template #default="{ row }">
            <el-button text type="danger" @click="closePosition(row)">
              平仓
            </el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const symbol = ref('XAUUSD')
const account = ref(null)
const positions = ref([])
const loading = ref(false)
const error = ref('')

// 持仓字段以网关返回为准（不同终端版本略有差异），按首行键名动态生成列。
const columns = computed(() =>
  positions.value.length ? Object.keys(positions.value[0]) : [],
)

function profitClass(v) {
  const n = Number(v)
  if (Number.isNaN(n)) return ''
  return n >= 0 ? 'profit-up' : 'profit-down'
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

onMounted(load)
</script>

<style scoped>
.toolbar {
  display: flex;
  gap: 8px;
  margin-bottom: 12px;
}
.symbol {
  width: 220px;
}
.alert {
  margin-bottom: 12px;
}
.block {
  margin-bottom: 16px;
}
.profit-up {
  color: #67c23a;
}
.profit-down {
  color: #f56c6c;
}
</style>
