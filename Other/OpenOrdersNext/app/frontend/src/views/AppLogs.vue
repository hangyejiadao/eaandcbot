<template>
  <el-card>
    <template #header>
      应用日志
      <span class="fr">
        <el-date-picker
          v-model="dateRange"
          type="daterange"
          value-format="YYYY-MM-DD"
          start-placeholder="开始日期"
          end-placeholder="结束日期"
          class="date-picker"
          @change="search"
        />
        <el-select
          v-model="level"
          placeholder="等级"
          clearable
          class="level-select"
          @change="search"
        >
          <el-option label="Verbose" value="Verbose" />
          <el-option label="Debug" value="Debug" />
          <el-option label="Information" value="Information" />
          <el-option label="Warning" value="Warning" />
          <el-option label="Error" value="Error" />
          <el-option label="Fatal" value="Fatal" />
        </el-select>
        <el-input
          v-model="traceFilter"
          placeholder="TraceId"
          clearable
          class="trace-input"
          @change="search"
        />
        <el-input
          v-model="keyword"
          placeholder="关键字"
          clearable
          class="keyword-input"
          @change="search"
        />
        <el-checkbox v-model="exceptionsOnly" @change="search">仅异常</el-checkbox>
        <el-button @click="load">刷新</el-button>
        <el-button type="warning" :loading="cleaning" @click="cleanup">
          立即清理
        </el-button>
      </span>
    </template>
    <el-table :data="logs" stripe empty-text="暂无日志">
      <el-table-column type="expand">
        <template #default="{ row }">
          <div class="detail">
            <div><span class="k">TraceId</span>{{ row.trace_id || '—' }}</div>
            <div><span class="k">模板</span>{{ row.message_template || '—' }}</div>
            <div v-if="row.exception">
              <span class="k">异常</span><pre>{{ row.exception }}</pre>
            </div>
            <div v-if="row.properties && row.properties !== '{}'">
              <span class="k">属性</span><pre>{{ row.properties }}</pre>
            </div>
          </div>
        </template>
      </el-table-column>
      <el-table-column prop="id" label="#" width="80" />
      <el-table-column prop="created_at" label="时间" width="190" />
      <el-table-column label="等级" width="120">
        <template #default="{ row }">
          <el-tag :type="levelType(row.level_name)" effect="dark">
            {{ row.level_name }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column prop="message" label="内容" />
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
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const logs = ref([])
const total = ref(0)
const page = ref(1)
const pageSize = ref(25)
const level = ref('')
const keyword = ref('')
const traceFilter = ref('')
const dateRange = ref(null)
const exceptionsOnly = ref(false)
const cleaning = ref(false)

function levelType(name) {
  if (name === 'Fatal' || name === 'Error') {
    return 'danger'
  }
  if (name === 'Warning') {
    return 'warning'
  }
  if (name === 'Information') {
    return 'success'
  }
  if (name === 'Debug') {
    return 'info'
  }
  return ''
}

async function load() {
  const params = { page: page.value, page_size: pageSize.value }
  if (level.value) {
    params.level = level.value
  }
  if (keyword.value) {
    params.keyword = keyword.value
  }
  if (traceFilter.value) {
    params.trace_id = traceFilter.value
  }
  if (dateRange.value && dateRange.value.length === 2) {
    params.start_date = dateRange.value[0]
    params.end_date = dateRange.value[1]
  }
  if (exceptionsOnly.value) {
    params.exceptions_only = true
  }
  const resp = await client.get('/api/logs', { params })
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

async function cleanup() {
  await ElMessageBox.confirm(
    '立即执行日志保留清理？请求日志与应用日志各只保留最新 10,000 条，并截断 WAL 文件。',
    '确认', { type: 'warning' })
  cleaning.value = true
  try {
    const resp = await client.post('/api/logs/cleanup')
    ElMessage.success(
      `清理完成：请求日志删除 ${resp.data.request_logs_deleted} 条，`
      + `应用日志删除 ${resp.data.app_logs_deleted} 条，`
      + `文件日志删除 ${resp.data.file_logs_deleted} 个`)
    page.value = 1
    await load()
  } catch (e) {
    const detail = e.response && e.response.data && e.response.data.detail
    ElMessage.error(detail || '清理失败（需要管理员）')
  } finally {
    cleaning.value = false
  }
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
.level-select {
  width: 140px;
}
.keyword-input {
  width: 150px;
}
.trace-input {
  width: 130px;
}
.date-picker {
  width: 240px;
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
