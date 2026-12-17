<template>
  <div>
    <div class="toolbar">
      <el-button type="primary" @click="openCreate">新建策略</el-button>
      <el-button @click="load">刷新</el-button>
      <span class="hint">
        策略条目用于开仓时打标签（可多选）、随订单记录保存供复盘；与 SuperEa
        的引擎策略配置不是一回事。
      </span>
    </div>

    <el-table :data="list" stripe empty-text="暂无策略">
      <el-table-column prop="name" label="名称" min-width="160" />
      <el-table-column prop="description" label="说明" min-width="180" show-overflow-tooltip />
      <el-table-column label="注意事项" min-width="180">
        <template #default="{ row }">
          <el-tooltip
            v-if="row.notes"
            :content="row.notes"
            placement="top"
            :show-after="300"
          >
            <span class="notes-cell">{{ row.notes }}</span>
          </el-tooltip>
          <span v-else>—</span>
        </template>
      </el-table-column>
      <el-table-column label="启用" width="90">
        <template #default="{ row }">
          <el-tag :type="row.enabled === 1 ? 'success' : 'info'">
            {{ row.enabled === 1 ? '启用' : '停用' }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column prop="updated_at" label="更新时间" width="170" />
      <el-table-column label="操作" width="150">
        <template #default="{ row }">
          <el-button text @click="openEdit(row)">编辑</el-button>
          <el-button text type="danger" @click="remove(row)">删除</el-button>
        </template>
      </el-table-column>
    </el-table>

    <el-dialog v-model="dialog" :title="form.id ? '编辑策略' : '新建策略'" width="520px">
      <el-form label-width="70px">
        <el-form-item label="名称">
          <el-input v-model="form.name" maxlength="100" show-word-limit />
        </el-form-item>
        <el-form-item label="说明">
          <el-input
            v-model="form.description"
            type="textarea"
            :rows="4"
            maxlength="1000"
            show-word-limit
            placeholder="入场条件、适用品种、风险要点"
          />
        </el-form-item>
        <el-form-item label="注意事项">
          <el-input
            v-model="form.notes"
            type="textarea"
            :rows="4"
            maxlength="2000"
            show-word-limit
            placeholder="下单前必看：失效条件、仓位上限、避开的时段等"
          />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.enabled" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialog = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="save">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const list = ref([])
const dialog = ref(false)
const saving = ref(false)
const form = reactive({
  id: null,
  name: '',
  description: '',
  notes: '',
  enabled: true,
})

async function load() {
  const resp = await client.get('/api/trading-strategies')
  list.value = resp.data
}

function openCreate() {
  Object.assign(form, {
    id: null,
    name: '',
    description: '',
    notes: '',
    enabled: true,
  })
  dialog.value = true
}

function openEdit(row) {
  Object.assign(form, {
    id: row.id,
    name: row.name,
    description: row.description,
    notes: row.notes || '',
    enabled: row.enabled === 1,
  })
  dialog.value = true
}

async function save() {
  if (!form.name.trim()) {
    ElMessage.warning('名称必填')
    return
  }
  const payload = {
    name: form.name.trim(),
    description: form.description,
    notes: form.notes,
    enabled: form.enabled ? 1 : 0,
  }
  saving.value = true
  try {
    if (form.id) {
      await client.put(`/api/trading-strategies/${form.id}`, payload)
    } else {
      await client.post('/api/trading-strategies', payload)
    }
    ElMessage.success('已保存')
    dialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail) || '保存失败',
    )
  } finally {
    saving.value = false
  }
}

async function remove(row) {
  await ElMessageBox.confirm(`删除策略「${row.name}」？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/trading-strategies/${row.id}`)
  await load()
}

onMounted(load)
</script>

<style scoped>
.toolbar {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 12px;
}
.hint {
  color: #909399;
  font-size: 12.5px;
}
.notes-cell {
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  white-space: pre-wrap;
  word-break: break-word;
}
@media (max-width: 768px) {
  .toolbar {
    flex-wrap: wrap;
  }
}
</style>
