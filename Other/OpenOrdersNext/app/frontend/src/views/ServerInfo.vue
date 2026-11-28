<template>
  <div>
    <el-card class="block">
      <template #header>
        服务器信息
        <el-button class="fr" @click="load">刷新</el-button>
      </template>
      <el-descriptions :column="2" border>
        <el-descriptions-item label="主机名">{{ info.hostname }}</el-descriptions-item>
        <el-descriptions-item label="系统">{{ info.os }}（{{ info.machine }}）</el-descriptions-item>
        <el-descriptions-item label="Python">{{ info.python }}</el-descriptions-item>
        <el-descriptions-item label="CPU">{{ info.cpu_name || '—' }}</el-descriptions-item>
        <el-descriptions-item label="CPU 核数">{{ info.cpu_count }}</el-descriptions-item>
        <el-descriptions-item label="CPU 使用率">
          {{ info.cpu_usage_percent === null || info.cpu_usage_percent === undefined ? '—' : `${info.cpu_usage_percent}%` }}
        </el-descriptions-item>
        <el-descriptions-item label="内存">
          <span v-if="info.memory && info.memory.total_mb">
            总 {{ info.memory.total_mb }} MB，可用 {{ info.memory.available_mb }} MB
            （已用 {{ info.memory.used_percent }}%）
          </span>
          <span v-else>—</span>
        </el-descriptions-item>
        <el-descriptions-item label="系统运行时长">{{ systemUptime }}</el-descriptions-item>
        <el-descriptions-item label="进程">
          <span v-if="info.process">
            PID {{ info.process.pid }}，工作集 {{ info.process.working_set_mb ?? '—' }} MB，
            私有 {{ info.process.private_mb ?? '—' }} MB，已运行 {{ info.process.uptime_minutes }} 分钟
          </span>
          <span v-else>—</span>
        </el-descriptions-item>
        <el-descriptions-item label="数据库体积">{{ info.db_size_mb }} MB</el-descriptions-item>
        <el-descriptions-item label="当前时间">{{ info.now }}</el-descriptions-item>
      </el-descriptions>
    </el-card>

    <el-card class="block">
      <template #header>全部磁盘</template>
      <el-table :data="info.drives || []" stripe empty-text="暂无磁盘信息">
        <el-table-column prop="name" label="盘符/挂载点" />
        <el-table-column prop="label" label="卷标/类型" />
        <el-table-column label="使用率" width="260">
          <template #default="{ row }">
            <el-progress :percentage="row.used_percent || 0" />
          </template>
        </el-table-column>
        <el-table-column label="可用 / 总量" width="200">
          <template #default="{ row }">
            {{ row.free_gb }} / {{ row.total_gb }} GB
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-card class="block">
      <template #header>数据盘</template>
      <div v-if="info.disk">
        <div class="disk-line">
          {{ info.disk.path }}：已用 {{ info.disk.used_gb }} / {{ info.disk.total_gb }} GB
          （{{ info.disk.used_percent }}%），可用 {{ info.disk.free_gb }} GB
        </div>
        <el-progress
          :percentage="info.disk.used_percent || 0"
          :status="info.disk.used_percent >= (info.disk_threshold_percent || 90) ? 'exception' : ''"
        />
        <el-form inline class="threshold-form">
          <el-form-item label="告警阈值(%)">
            <el-input-number v-model="threshold" :min="1" :max="99" />
          </el-form-item>
          <el-form-item>
            <el-button type="primary" @click="saveThreshold">保存阈值</el-button>
          </el-form-item>
        </el-form>
        <el-alert
          type="info"
          show-icon
          :closable="false"
          title="每小时检查一次：达到阈值写告警日志，同一轮超标 24 小时内不重复，回落到阈值下自动重新布防。微信/邮件告警在相应子系统接入后挂到同一触发点。"
        />
      </div>
    </el-card>

    <el-card>
      <template #header>数据概览</template>
      <el-descriptions :column="3" border>
        <el-descriptions-item
          v-for="(value, label) in info.counts || {}"
          :key="label"
          :label="label"
        >
          {{ value === null ? '—' : value }}
        </el-descriptions-item>
      </el-descriptions>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'

const info = ref({})
const threshold = ref(90)
let timer = null

const systemUptime = computed(() => {
  const seconds = info.value.system_uptime_seconds
  if (seconds === null || seconds === undefined) {
    return '—'
  }
  const days = Math.floor(seconds / 86400)
  const hours = Math.floor((seconds % 86400) / 3600)
  const minutes = Math.floor((seconds % 3600) / 60)
  return days > 0 ? `${days} 天 ${hours} 小时` : `${hours} 小时 ${minutes} 分钟`
})

async function load() {
  const resp = await client.get('/api/system/server-info')
  info.value = resp.data
  threshold.value = resp.data.disk_threshold_percent || 90
}

async function saveThreshold() {
  await client.put('/api/system/disk-threshold', {
    percent: threshold.value,
  })
  ElMessage.success('阈值已保存')
  await load()
}

onMounted(() => {
  load()
  timer = setInterval(load, 5000) // 每 5 秒自动刷新（同老 ServerInfo 页）
})

onUnmounted(() => {
  if (timer) {
    clearInterval(timer)
  }
})
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.fr {
  float: right;
}
.disk-line {
  margin-bottom: 8px;
}
.threshold-form {
  margin-top: 16px;
}
</style>
