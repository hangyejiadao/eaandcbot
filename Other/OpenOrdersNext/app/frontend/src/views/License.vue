<template>
  <div>
    <el-card class="block">
      <template #header>授权状态</template>
      <el-descriptions :column="2" border>
        <el-descriptions-item label="闸门状态">
          <el-tag v-if="status.gate_state === 'Valid'" type="success">有效</el-tag>
          <el-tag v-else-if="status.gate_state === 'Locked'" type="danger">已过期（已锁定）</el-tag>
          <el-tag v-else type="warning">无授权（已锁定）</el-tag>
          <span v-if="!status.gate_enabled" class="hint">闸门已被环境变量关闭</span>
        </el-descriptions-item>
        <el-descriptions-item label="授权码">
          {{ status.has_license ? status.key_masked : '未保存' }}
        </el-descriptions-item>
        <el-descriptions-item label="应用">{{ status.application_name || '—' }}</el-descriptions-item>
        <el-descriptions-item label="绑定交易账号">{{ status.trading_account || '—' }}</el-descriptions-item>
        <el-descriptions-item label="生效日期">{{ status.start_date || '—' }}</el-descriptions-item>
        <el-descriptions-item label="到期日期">
          {{ status.expire_date || '—' }}
          <span v-if="status.remaining_days !== null && status.remaining_days !== undefined">
            （剩余 {{ status.remaining_days }} 天）
          </span>
        </el-descriptions-item>
        <el-descriptions-item label="最近校验">
          {{ status.last_verified_at || '—' }}
          <el-tag v-if="status.last_verified_at" :type="status.last_verify_succeeded ? 'success' : 'danger'">
            {{ status.last_verify_succeeded ? '通过' : '未通过' }}
          </el-tag>
        </el-descriptions-item>
        <el-descriptions-item label="校验说明">
          {{ status.last_verify_message || '—' }}
        </el-descriptions-item>
      </el-descriptions>
      <div class="actions">
        <el-button @click="load">刷新状态</el-button>
        <el-button @click="verify">用已保存授权码重新校验</el-button>
        <el-button @click="refreshByAccount">按当前终端账号校验</el-button>
        <el-button type="danger" @click="clearLicense">清除授权</el-button>
      </div>
    </el-card>

    <el-card>
      <template #header>保存授权码（仅管理员）</template>
      <el-form label-width="90px" class="key-form">
        <el-form-item label="授权码">
          <el-input
            v-model="keyInput"
            placeholder="64 位十六进制授权码（来自博客商店的授权）"
            show-password
            type="password"
          />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" :loading="saving" @click="saveKey">
            保存并校验
          </el-button>
          <span class="hint">保存后立即向授权服务校验；校验未通过时授权码仍会保存，闸门按校验结果锁定。</span>
        </el-form-item>
      </el-form>
    </el-card>
  </div>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const status = ref({})
const keyInput = ref('')
const saving = ref(false)

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const resp = await client.get('/api/license/status')
  status.value = resp.data
}

async function saveKey() {
  saving.value = true
  try {
    const resp = await client.post('/api/license/save-key', {
      license_key: keyInput.value,
    })
    status.value = resp.data
    keyInput.value = ''
    ElMessage.success(resp.data.last_verify_succeeded
      ? '授权校验通过'
      : `已保存，校验未通过：${resp.data.last_verify_message}`)
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  } finally {
    saving.value = false
  }
}

async function clearLicense() {
  await ElMessageBox.confirm(
    '清除已保存的授权码与全部校验缓存？清除后闸门会立即锁定，直到重新保存授权或按账号校验通过。',
    '确认清除', { type: 'warning' })
  try {
    const resp = await client.post('/api/license/clear')
    status.value = resp.data
    ElMessage.success(resp.data.cleared ? '授权已清除' : '本来就没有已保存的授权')
  } catch (e) {
    ElMessage.error(err(e, '清除失败（需要管理员）'))
  }
}

async function verify() {
  try {
    const resp = await client.post('/api/license/verify')
    status.value = resp.data
    ElMessage.success(resp.data.last_verify_succeeded
      ? '校验通过'
      : `校验未通过：${resp.data.last_verify_message}`)
  } catch (e) {
    ElMessage.error(err(e, '校验失败'))
  }
}

async function refreshByAccount() {
  try {
    const resp = await client.post('/api/license/refresh-by-account', {})
    status.value = resp.data
    ElMessage.success(resp.data.last_verify_succeeded
      ? `按账号 ${resp.data.trading_account} 校验通过`
      : `校验未通过：${resp.data.last_verify_message}`)
  } catch (e) {
    ElMessage.error(err(e, '按账号校验失败（终端账号读取不到时请检查 MCP 配置）'))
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
  display: flex;
  gap: 8px;
}
.key-form {
  max-width: 640px;
}
.hint {
  margin-left: 12px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
</style>
