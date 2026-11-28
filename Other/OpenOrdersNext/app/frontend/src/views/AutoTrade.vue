<template>
  <div>
    <el-alert
      title="默认 dry-run：只跑引擎出信号、不下单。切实盘需要服务端同时打开交易开关。进程重启后所有 runner 都会停，需要在这里重新启动。"
      type="warning"
      show-icon
      class="alert"
    />
    <p class="cross-link">
      本页是本地策略引擎 runner（按 SuperEa 配置启停）；大模型按周期决策的自动交易在
      <router-link to="/autotrade-llm">自动交易（大模型）</router-link>
      页，两者是不同功能。
    </p>
    <el-table :data="list" stripe empty-text="暂无已保存配置的品种">
      <el-table-column prop="symbol" label="品种" width="130" />
      <el-table-column label="状态" width="110">
        <template #default="{ row }">
          <el-tag :type="row.running ? 'success' : 'info'">
            {{ row.running ? '运行中' : '未运行' }}
          </el-tag>
        </template>
      </el-table-column>
      <el-table-column label="模式" width="110">
        <template #default="{ row }">
          {{ row.running ? (row.send ? '实盘' : 'dry-run') : '—' }}
        </template>
      </el-table-column>
      <el-table-column label="移动止损" width="100">
        <template #default="{ row }">
          {{ row.running ? (row.trailing ? '开' : '关') : '—' }}
        </template>
      </el-table-column>
      <el-table-column prop="started_at" label="启动时间" width="170">
        <template #default="{ row }">{{ row.started_at || '—' }}</template>
      </el-table-column>
      <el-table-column prop="steps" label="已跑轮次" width="100" />
      <el-table-column prop="last_error" label="最近异常" />
      <el-table-column label="操作" width="230">
        <template #default="{ row }">
          <template v-if="!row.running">
            <el-button text type="primary" @click="start(row, false)">
              dry-run 启动
            </el-button>
            <el-button text type="danger" @click="start(row, true)">
              实盘启动
            </el-button>
          </template>
          <el-button v-else text type="warning" @click="stop(row)">停止</el-button>
        </template>
      </el-table-column>
    </el-table>
  </div>
</template>

<script setup>
import { onMounted, onUnmounted, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const list = ref([])
let timer = null

async function load() {
  const resp = await client.get('/api/autotrade')
  list.value = resp.data
}

async function start(row, send) {
  if (send) {
    await ElMessageBox.confirm(
      `${row.symbol} 将以实盘模式启动：信号会真实下单。确认？`,
      '实盘启动',
      { type: 'error' },
    )
  }
  try {
    await client.post('/api/autotrade/start', {
      symbol: row.symbol,
      send,
      trailing: true,
    })
    ElMessage.success('已启动')
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail) || '启动失败',
    )
  }
  await load()
}

async function stop(row) {
  await client.post('/api/autotrade/stop', { symbol: row.symbol })
  ElMessage.success('已停止')
  await load()
}

onMounted(() => {
  load()
  timer = setInterval(load, 5000)
})
onUnmounted(() => clearInterval(timer))
</script>

<style scoped>
.alert {
  margin-bottom: 12px;
}
.cross-link {
  color: #909399;
  font-size: 13px;
  margin: 0 0 10px;
}
</style>
