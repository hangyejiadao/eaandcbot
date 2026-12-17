<template>
  <div>
    <el-card class="block">
      <template #header>新建提醒（触发一次后自动停用，触发记录写进应用日志）</template>
      <el-form inline>
        <el-form-item label="品种">
          <SymbolSelect v-model="form.symbol" class="w140" />
        </el-form-item>
        <el-form-item label="方向">
          <el-select v-model="form.direction" class="w120">
            <el-option label="上破" value="above" />
            <el-option label="下破" value="below" />
          </el-select>
        </el-form-item>
        <el-form-item label="价格">
          <el-input-number v-model="form.price" :min="0" :precision="2" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="form.note" class="w200" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="create">添加</el-button>
        </el-form-item>
      </el-form>
    </el-card>

    <el-card>
      <template #header>
        提醒列表
        <el-button text @click="load">刷新</el-button>
      </template>
      <el-table :data="list" stripe empty-text="暂无提醒">
        <el-table-column prop="symbol" label="品种" width="110" />
        <el-table-column label="方向" width="80">
          <template #default="{ row }">
            {{ row.direction === 'above' ? '上破' : '下破' }}
          </template>
        </el-table-column>
        <el-table-column prop="price" label="价格" width="120" />
        <el-table-column prop="note" label="备注" />
        <el-table-column label="启用" width="90">
          <template #default="{ row }">
            <el-switch
              :model-value="row.enabled === 1"
              @change="(v) => toggle(row, v)"
            />
          </template>
        </el-table-column>
        <el-table-column prop="last_triggered_at" label="上次触发" width="170">
          <template #default="{ row }">{{ row.last_triggered_at || '—' }}</template>
        </el-table-column>
        <el-table-column prop="created_at" label="创建时间" width="170" />
        <el-table-column label="操作" width="90">
          <template #default="{ row }">
            <el-button text type="danger" @click="remove(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'

const form = reactive({ symbol: 'XAUUSD', direction: 'above', price: 0, note: '' })
const list = ref([])

async function load() {
  const resp = await client.get('/api/price-alerts')
  list.value = resp.data
}

async function create() {
  if (!form.price || form.price <= 0) {
    ElMessage.warning('先填一个大于 0 的价格')
    return
  }
  await client.post('/api/price-alerts', { ...form })
  ElMessage.success('已添加')
  await load()
}

async function toggle(row, value) {
  await client.put(`/api/price-alerts/${row.id}`, {
    enabled: value ? 1 : 0,
    price: row.price,
    note: row.note,
  })
  await load()
}

async function remove(row) {
  await ElMessageBox.confirm(`删除提醒 ${row.symbol} ${row.price}？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/price-alerts/${row.id}`)
  await load()
}

onMounted(load)
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.w120 {
  width: 120px;
}
.w140 {
  width: 140px;
}
.w200 {
  width: 200px;
}
</style>
