<template>
  <el-card>
    <template #header>交易配置</template>
    <el-form label-width="90px" class="config-form">
      <el-form-item label="默认手数">
        <el-input-number v-model="lots" :min="0.01" :step="0.01" :precision="2" />
      </el-form-item>
      <el-form-item>
        <span class="hint">开仓页的手数将按此默认值初始化。</span>
      </el-form-item>
      <el-form-item>
        <el-button type="primary" :loading="saving" @click="save">保存</el-button>
      </el-form-item>
    </el-form>
  </el-card>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'

const lots = ref(0.01)
const saving = ref(false)

function errText(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  try {
    const resp = await client.get('/api/trade-config')
    const v = resp.data && resp.data.default_lots
    if (typeof v === 'number' && v > 0) lots.value = v
  } catch (e) {
    ElMessage.error(errText(e, '加载交易配置失败'))
  }
}

async function save() {
  saving.value = true
  try {
    await client.put('/api/trade-config', { default_lots: lots.value })
    ElMessage.success('已保存')
  } catch (e) {
    ElMessage.error(errText(e, '保存失败'))
  } finally {
    saving.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.config-form {
  max-width: 420px;
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 13px;
}
</style>
