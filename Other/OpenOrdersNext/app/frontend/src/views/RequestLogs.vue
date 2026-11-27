<template>
  <el-card>
    <template #header>
      请求日志
      <span class="fr">
        <el-input
          v-model="pathFilter"
          placeholder="按路径过滤"
          clearable
          class="path-input"
          @change="load"
        />
        <el-select
          v-model="statusFilter"
          placeholder="状态码"
          clearable
          class="status-select"
          @change="load"
        >
          <el-option label="200" :value="200" />
          <el-option label="400" :value="400" />
          <el-option label="401" :value="401" />
          <el-option label="403" :value="403" />
          <el-option label="404" :value="404" />
          <el-option label="500" :value="500" />
          <el-option label="503" :value="503" />
        </el-select>
        <el-button @click="load">刷新</el-button>
      </span>
    </template>
    <el-table :data="logs" stripe empty-text="暂无记录">
      <el-table-column prop="created_at" label="时间" width="170" />
      <el-table-column prop="username" label="用户" width="110" />
      <el-table-column prop="method" label="方法" width="80" />
      <el-table-column prop="path" label="路径" />
      <el-table-column label="状态" width="90">
        <template #default="{ row }">
          <el-tag :type="row.status < 300 ? 'success' : row.status < 500 ? 'warning' : 'danger'">
            {{ row.status }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column prop="duration_ms" label="耗时(ms)" width="100" />
      <el-table-column prop="ip" label="IP" width="130" />
    </el-table>
  </el-card>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import client from '../api/client'

const logs = ref([])
const pathFilter = ref('')
const statusFilter = ref(null)

async function load() {
  const params = { limit: 200 }
  if (pathFilter.value) {
    params.path = pathFilter.value
  }
  if (statusFilter.value) {
    params.status = statusFilter.value
  }
  const resp = await client.get('/api/request-logs', { params })
  logs.value = resp.data
}

onMounted(load)
</script>

<style scoped>
.fr {
  float: right;
  display: flex;
  gap: 8px;
}
.path-input {
  width: 200px;
}
.status-select {
  width: 110px;
}
</style>
