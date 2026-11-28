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
          @change="search"
        />
        <el-input
          v-model="traceFilter"
          placeholder="TraceId"
          clearable
          class="trace-input"
          @change="search"
        />
        <el-select
          v-model="methodFilter"
          placeholder="方法"
          clearable
          class="method-select"
          @change="search"
        >
          <el-option label="GET" value="GET" />
          <el-option label="POST" value="POST" />
          <el-option label="PUT" value="PUT" />
          <el-option label="DELETE" value="DELETE" />
        </el-select>
        <el-select
          v-model="statusFilter"
          placeholder="状态码"
          clearable
          class="status-select"
          @change="search"
        >
          <el-option label="200" :value="200" />
          <el-option label="400" :value="400" />
          <el-option label="401" :value="401" />
          <el-option label="403" :value="403" />
          <el-option label="404" :value="404" />
          <el-option label="500" :value="500" />
          <el-option label="503" :value="503" />
        </el-select>
        <el-checkbox v-model="errorsOnly" @change="search">仅失败</el-checkbox>
        <el-button @click="load">刷新</el-button>
      </span>
    </template>
    <el-table :data="logs" stripe empty-text="暂无记录">
      <el-table-column type="expand">
        <template #default="{ row }">
          <div class="detail">
            <div><span class="k">TraceId</span>{{ row.trace_id || '—' }}</div>
            <div><span class="k">参数</span><pre>{{ row.parameters || '—' }}</pre></div>
            <div v-if="row.exception_type">
              <span class="k">异常</span>{{ row.exception_type }}：{{ row.exception_message }}
            </div>
            <div v-if="row.exception_stack_trace">
              <span class="k">堆栈</span><pre>{{ row.exception_stack_trace }}</pre>
            </div>
          </div>
        </template>
      </el-table-column>
      <el-table-column prop="created_at" label="时间" width="180" />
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
    <el-pagination
      class="pager"
      layout="total, prev, pager, next, sizes"
      :total="total"
      :page-size="pageSize"
      :page-sizes="[25, 50, 100]"
      :current-page="page"
      @current-change="onPage"
      @size-change="onSize"
    />
  </el-card>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import client from '../api/client'

const logs = ref([])
const total = ref(0)
const page = ref(1)
const pageSize = ref(50)
const pathFilter = ref('')
const traceFilter = ref('')
const methodFilter = ref('')
const statusFilter = ref(null)
const errorsOnly = ref(false)

async function load() {
  const params = { page: page.value, page_size: pageSize.value }
  if (pathFilter.value) {
    params.path = pathFilter.value
  }
  if (traceFilter.value) {
    params.trace_id = traceFilter.value
  }
  if (methodFilter.value) {
    params.method = methodFilter.value
  }
  if (statusFilter.value) {
    params.status = statusFilter.value
  }
  if (errorsOnly.value) {
    params.errors_only = true
  }
  const resp = await client.get('/api/request-logs', { params })
  logs.value = resp.data.items
  total.value = resp.data.total
  page.value = resp.data.page
}

function search() {
  page.value = 1
  load()
}

function onPage(p) {
  page.value = p
  load()
}

function onSize(s) {
  pageSize.value = s
  page.value = 1
  load()
}

onMounted(load)
</script>

<style scoped>
.fr {
  float: right;
  display: flex;
  gap: 8px;
  align-items: center;
}
.path-input {
  width: 180px;
}
.trace-input {
  width: 150px;
}
.method-select {
  width: 100px;
}
.status-select {
  width: 110px;
}
.pager {
  margin-top: 12px;
  justify-content: flex-end;
}
.detail {
  padding: 4px 16px;
  line-height: 1.7;
}
.detail .k {
  display: inline-block;
  width: 56px;
  color: var(--el-text-color-secondary);
}
.detail pre {
  display: inline-block;
  vertical-align: top;
  margin: 0;
  max-width: 900px;
  white-space: pre-wrap;
  word-break: break-all;
  font-size: 12px;
}
</style>
