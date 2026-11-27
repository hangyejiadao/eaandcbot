<template>
  <el-card>
    <template #header>
      应用日志
      <span class="fr">
        <el-select
          v-model="level"
          placeholder="等级"
          clearable
          class="level-select"
          @change="load"
        >
          <el-option label="info" value="info" />
          <el-option label="warn" value="warn" />
          <el-option label="error" value="error" />
        </el-select>
        <el-input
          v-model="keyword"
          placeholder="关键字"
          clearable
          class="keyword-input"
          @change="load"
        />
        <el-button @click="load">刷新</el-button>
      </span>
    </template>
    <el-table :data="logs" stripe empty-text="暂无日志">
      <el-table-column prop="id" label="#" width="70" />
      <el-table-column prop="created_at" label="时间" width="170" />
      <el-table-column label="等级" width="90">
        <template #default="{ row }">
          <el-tag :type="row.level === 'error' ? 'danger' : row.level === 'warn' ? 'warning' : 'info'">
            {{ row.level }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column prop="message" label="内容" />
    </el-table>
  </el-card>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import client from '../api/client'

const logs = ref([])
const level = ref('')
const keyword = ref('')

async function load() {
  const params = { limit: 200 }
  if (level.value) {
    params.level = level.value
  }
  if (keyword.value) {
    params.keyword = keyword.value
  }
  const resp = await client.get('/api/logs', { params })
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
.level-select {
  width: 110px;
}
.keyword-input {
  width: 180px;
}
</style>
