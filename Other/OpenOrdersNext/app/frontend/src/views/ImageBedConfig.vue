<template>
  <div>
    <el-card>
      <template #header>图床配置（订单截图上传，管理员）</template>
      <el-alert
        v-if="bed.source === 'legacy_appsettings'"
        class="source-note"
        type="success"
        show-icon
        :closable="false"
        title="已继承老系统 appsettings 里的图床配置，可直接使用；在本页保存后改用本页配置"
      />
      <el-form label-width="90px" class="bed-form">
        <el-form-item label="图床">
          <el-select v-model="bed.provider" style="width: 200px">
            <el-option label="GitHub" value="GitHub" />
            <el-option label="Gitee" value="Gitee" />
          </el-select>
        </el-form-item>
        <el-form-item label="仓库">
          <el-input
            v-model="bed.repository"
            placeholder="如 owner/image-bed（owner/仓库名）"
          />
        </el-form-item>
        <el-form-item label="分支">
          <el-input
            v-model="bed.branch"
            :placeholder="bed.provider === 'Gitee' ? '默认 master' : '默认 main'"
          />
        </el-form-item>
        <el-form-item label="令牌">
          <el-input
            v-model="bed.token"
            type="password"
            show-password
            placeholder="留空或 *** = 不修改；需要仓库 Contents 写入权限"
          />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="saveBed">保存图床配置</el-button>
          <el-button :loading="testing" @click="testBed">上传测试图</el-button>
          <span class="hint">
            下单后 EA 截图由后台自动上传图床、地址存回订单记录、本地文件随即删除（每 30 秒扫一轮，含存量记录）；未配置时不上传、图只在本机经后端直读
          </span>
        </el-form-item>
      </el-form>
    </el-card>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'

const bed = reactive({
  provider: 'GitHub', repository: '', branch: '', token: '',
  configured: false, source: '',
})
const testing = ref(false)

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  try {
    const resp = await client.get('/api/system/image-bed-config')
    Object.assign(bed, {
      provider: resp.data.provider || 'GitHub',
      repository: resp.data.repository || '',
      branch: resp.data.branch || '',
      token: resp.data.token || '',
      configured: !!resp.data.configured,
      source: resp.data.source || '',
    })
  } catch (e) {
    ElMessage.error(err(e, '加载图床配置失败（需要管理员）'))
  }
}

async function saveBed() {
  try {
    await client.put('/api/system/image-bed-config', bed)
    ElMessage.success('图床配置已保存')
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败（需要管理员）'))
  }
}

async function testBed() {
  testing.value = true
  try {
    const resp = await client.post('/api/system/image-bed-config/test')
    if (resp.data.ok) {
      ElMessage.success(resp.data.message)
    } else {
      ElMessage.error(`上传失败：${resp.data.message}`)
    }
  } catch (e) {
    ElMessage.error(err(e, '测试上传失败（需要管理员）'))
  } finally {
    testing.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.bed-form {
  max-width: 560px;
}
.source-note {
  max-width: 560px;
  margin-bottom: 16px;
}
.hint {
  margin-left: 12px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
</style>
