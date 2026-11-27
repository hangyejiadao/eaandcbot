<template>
  <div>
    <el-card class="block">
      <template #header>日志 MCP 配置</template>
      <el-descriptions :column="2" border>
        <el-descriptions-item label="端点">POST /mcp/logs</el-descriptions-item>
        <el-descriptions-item label="状态">
          <el-tag v-if="!settings.exists" type="info">未配置（仅本机回环可用）</el-tag>
          <el-tag v-else-if="settings.enabled" type="success">已启用</el-tag>
          <el-tag v-else type="warning">已停用（远程全拒）</el-tag>
        </el-descriptions-item>
        <el-descriptions-item label="令牌">
          {{ settings.has_token ? settings.token_masked : '未设置' }}
        </el-descriptions-item>
        <el-descriptions-item label="最近保存">
          {{ settings.updated_at || '—' }}
        </el-descriptions-item>
      </el-descriptions>
      <div class="actions">
        <el-form inline>
          <el-form-item label="启用远程访问">
            <el-switch v-model="enabled" />
          </el-form-item>
          <el-form-item>
            <el-button type="primary" @click="save">保存</el-button>
            <el-button @click="generate">生成新令牌</el-button>
            <el-button @click="test">测试连接</el-button>
          </el-form-item>
        </el-form>
      </div>
      <el-alert
        v-if="fullToken"
        type="warning"
        show-icon
        :closable="false"
        :title="`新令牌（仅显示这一次）：${fullToken}`"
      />
    </el-card>

    <el-card>
      <template #header>客户端配置 JSON（复制到 MCP 客户端）</template>
      <pre class="json-box">{{ clientJson }}</pre>
      <el-button @click="copyJson">复制配置</el-button>
      <el-alert
        class="note"
        type="info"
        show-icon
        :closable="false"
        title="工具：search_logs（按日期/等级/关键字检索）、get_log_detail（按编号读完整日志）。回环地址访问免令牌，远程必须带 Bearer 令牌。"
      />
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const settings = ref({})
const enabled = ref(false)
const fullToken = ref('')

const clientJson = computed(() => JSON.stringify({
  mcpServers: {
    'openorders-logs': {
      url: `${window.location.origin}/mcp/logs`,
      headers: {
        Authorization: `Bearer ${fullToken.value || settings.value.token_masked || '<令牌>'}`,
      },
    },
  },
}, null, 2))

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const resp = await client.get('/api/log-mcp/settings')
  settings.value = resp.data
  enabled.value = resp.data.enabled
}

async function save() {
  try {
    const resp = await client.put('/api/log-mcp/settings', {
      enabled: enabled.value,
    })
    settings.value = resp.data
    ElMessage.success('已保存，即时生效')
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function generate() {
  await ElMessageBox.confirm(
    '生成新令牌后旧令牌立即失效，客户端配置需同步更新。继续？', '确认', {
      type: 'warning',
    })
  const resp = await client.post('/api/log-mcp/settings/generate-token')
  settings.value = resp.data
  fullToken.value = resp.data.token
  ElMessage.success('新令牌已生成并保存')
}

async function test() {
  try {
    const resp = await client.post('/api/log-mcp/settings/test')
    if (resp.data.ok) {
      ElMessage.success(`端点正常，工具：${resp.data.tools.join('、')}`)
    } else {
      ElMessage.error('端点异常')
    }
  } catch (e) {
    ElMessage.error(err(e, '测试失败'))
  }
}

async function copyJson() {
  await navigator.clipboard.writeText(clientJson.value)
  ElMessage.success('已复制')
}

onMounted(load)
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.actions {
  margin-top: 16px;
}
.json-box {
  background: var(--el-fill-color-light);
  padding: 12px;
  border-radius: 6px;
  overflow-x: auto;
  font-size: 12px;
}
.note {
  margin-top: 16px;
}
</style>
