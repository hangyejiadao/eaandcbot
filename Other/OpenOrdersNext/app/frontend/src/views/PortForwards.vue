<template>
  <el-card>
    <template #header>
      端口转发（直连 TCP）
      <el-button class="fr" type="primary" @click="openDialog()">新建规则</el-button>
    </template>
    <el-table :data="rules" stripe empty-text="暂无规则">
      <el-table-column prop="name" label="名称" width="150" />
      <el-table-column label="监听" width="110">
        <template #default="{ row }">0.0.0.0:{{ row.listen_port }}</template>
      </el-table-column>
      <el-table-column label="目标">
        <template #default="{ row }">{{ row.target_host }}:{{ row.target_port }}</template>
      </el-table-column>
      <el-table-column label="运行状态" width="170">
        <template #default="{ row }">
          <el-tag v-if="!row.enabled" type="info">已停用</el-tag>
          <el-tag v-else-if="row.runtime.state === 'listening'" type="success">
            监听中（连接 {{ row.runtime.connections }}）
          </el-tag>
          <el-tag v-else-if="row.runtime.state === 'error'" type="danger">
            {{ row.runtime.error || '监听失败' }}
          </el-tag>
          <el-tag v-else type="warning">{{ row.runtime.state }}</el-tag>
        </template>
      </el-table-column>
      <el-table-column prop="remark" label="备注" width="140" />
      <el-table-column label="操作" width="150">
        <template #default="{ row }">
          <el-button text @click="openDialog(row)">编辑</el-button>
          <el-button text type="danger" @click="remove(row)">删除</el-button>
        </template>
      </el-table-column>
    </el-table>

    <el-dialog v-model="dialog" :title="form.id ? '编辑规则' : '新建规则'" width="480px">
      <el-form label-width="90px">
        <el-form-item label="名称">
          <el-input v-model="form.name" />
        </el-form-item>
        <el-form-item label="监听端口">
          <el-input-number v-model="form.listen_port" :min="1" :max="65535" />
        </el-form-item>
        <el-form-item label="目标主机">
          <el-input v-model="form.target_host" placeholder="如 127.0.0.1 或内网主机名" />
        </el-form-item>
        <el-form-item label="目标端口">
          <el-input-number v-model="form.target_port" :min="1" :max="65535" />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.enabled" />
        </el-form-item>
        <el-form-item label="备注">
          <el-input v-model="form.remark" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialog = false">取消</el-button>
        <el-button type="primary" @click="save">保存</el-button>
      </template>
    </el-dialog>
  </el-card>
</template>

<script setup>
import { onMounted, onUnmounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const rules = ref([])
const dialog = ref(false)
const form = reactive({
  id: null, name: '', listen_port: 18080, target_host: '127.0.0.1',
  target_port: 8080, enabled: true, remark: '',
})

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const resp = await client.get('/api/port-forwards')
  rules.value = resp.data
}

function openDialog(row) {
  if (row) {
    Object.assign(form, { ...row, enabled: row.enabled === 1 })
  } else {
    Object.assign(form, {
      id: null, name: '', listen_port: 18080, target_host: '127.0.0.1',
      target_port: 8080, enabled: true, remark: '',
    })
  }
  dialog.value = true
}

async function save() {
  try {
    if (form.id) {
      await client.put(`/api/port-forwards/${form.id}`, form)
    } else {
      await client.post('/api/port-forwards', form)
    }
    ElMessage.success('已保存，监听已同步')
    dialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function remove(row) {
  await ElMessageBox.confirm(`删除规则「${row.name}」？`, '确认', {
    type: 'warning',
  })
  try {
    await client.delete(`/api/port-forwards/${row.id}`)
    await load()
  } catch (e) {
    ElMessage.error(err(e, '删除失败'))
  }
}

// 同老 port-forwards.js：每 10 秒自动刷新一次状态。
let refreshTimer = null
onMounted(() => {
  load()
  refreshTimer = setInterval(() => { load() }, 10000)
})
onUnmounted(() => { if (refreshTimer) clearInterval(refreshTimer) })
</script>

<style scoped>
.fr {
  float: right;
}
</style>
