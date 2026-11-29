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
      <el-button :disabled="!copySource" @click="copyJson">复制配置</el-button>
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

function buildClientJson(tokenValue) {
  return JSON.stringify({
    mcpServers: {
      'openorders-logs': {
        url: `${window.location.origin}/mcp/logs`,
        headers: {
          Authorization: `Bearer ${tokenValue}`,
        },
      },
    },
  }, null, 2)
}

// 展示区用掩码令牌防窥屏;复制必须用含真实令牌的完整 JSON
const clientJson = computed(() => buildClientJson(
  fullToken.value || settings.value.token_masked || '<令牌>'))

// 复制源:刚生成过令牌时用它现拼,否则用服务端 GET 返回的 client_json
const copySource = computed(() => (fullToken.value
  ? buildClientJson(fullToken.value)
  : settings.value.client_json || ''))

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

async function copyText(text) {
  // 站点是 HTTP,非安全上下文里 navigator.clipboard 不可用,
  // 优先 Clipboard API,失败回退到 textarea + execCommand('copy')
  if (window.isSecureContext && navigator.clipboard
      && navigator.clipboard.writeText) {
    try {
      await navigator.clipboard.writeText(text)
      return true
    } catch {
      // 安全上下文里也可能被权限拒绝,继续走回退
    }
  }
  const ta = document.createElement('textarea')
  ta.value = text
  ta.style.position = 'fixed'
  ta.style.opacity = '0'
  document.body.appendChild(ta)
  ta.select()
  let ok = false
  try {
    ok = document.execCommand('copy')
  } catch {
    ok = false
  }
  document.body.removeChild(ta)
  return ok
}

async function copyJson() {
  if (!copySource.value) {
    ElMessage.warning('尚未生成令牌，请先点「生成新令牌」')
    return
  }
  if (await copyText(copySource.value)) {
    ElMessage.success('已复制')
  } else {
    ElMessage.error('复制失败，请手动选中上方配置文本复制')
  }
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
