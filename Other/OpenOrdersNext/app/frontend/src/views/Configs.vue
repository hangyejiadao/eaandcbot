<template>
  <div>
    <div class="toolbar">
      <el-button type="primary" @click="loadList">刷新列表</el-button>
      <el-input v-model="newSymbol" placeholder="新品种，如 XAUUSD" class="symbol" />
      <el-button @click="createNew">新建配置</el-button>
    </div>

    <el-row :gutter="16">
      <el-col :span="9">
        <el-card>
          <template #header>已保存配置</template>
          <el-table :data="list" stripe empty-text="暂无配置" @row-click="open">
            <el-table-column prop="symbol" label="品种" />
            <el-table-column prop="updated_at" label="更新时间" />
            <el-table-column label="操作" width="90">
              <template #default="{ row }">
                <el-button text type="danger" @click.stop="remove(row.symbol)">
                  删除
                </el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-col>
      <el-col :span="15">
        <el-card v-if="current">
          <template #header>
            {{ current }} 的配置（JSON，保存时后端做结构校验）
          </template>
          <el-input v-model="editor" type="textarea" :rows="22" class="editor" />
          <div class="actions">
            <el-button type="primary" :loading="saving" @click="save">保存</el-button>
          </div>
        </el-card>
        <el-empty v-else description="从左侧选择一个配置，或新建" />
      </el-col>
    </el-row>
  </div>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const list = ref([])
const current = ref('')
const editor = ref('')
const newSymbol = ref('')
const saving = ref(false)

async function loadList() {
  const resp = await client.get('/api/configs')
  list.value = resp.data
}

async function open(row) {
  const resp = await client.get(`/api/configs/${row.symbol}`)
  current.value = row.symbol
  editor.value = JSON.stringify(resp.data.config, null, 2)
}

function createNew() {
  const s = newSymbol.value.trim().toUpperCase()
  if (!s) {
    ElMessage.warning('先填品种名')
    return
  }
  current.value = s
  editor.value = '{\n  "strategies": []\n}'
}

async function save() {
  let payload
  try {
    payload = JSON.parse(editor.value)
  } catch (e) {
    ElMessage.error('JSON 格式不正确')
    return
  }
  saving.value = true
  try {
    const resp = await client.put(`/api/configs/${current.value}`, payload)
    ElMessage.success(`已保存（${resp.data.strategies} 个策略）`)
    await loadList()
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail) || '保存失败',
    )
  } finally {
    saving.value = false
  }
}

async function remove(symbol) {
  await ElMessageBox.confirm(`删除 ${symbol} 的配置？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/configs/${symbol}`)
  if (current.value === symbol) {
    current.value = ''
    editor.value = ''
  }
  await loadList()
}

onMounted(loadList)
</script>

<style scoped>
.toolbar {
  display: flex;
  gap: 8px;
  margin-bottom: 12px;
}
.symbol {
  width: 200px;
}
.editor :deep(textarea) {
  font-family: Consolas, Menlo, monospace;
  font-size: 12.5px;
}
.actions {
  margin-top: 12px;
}
</style>
