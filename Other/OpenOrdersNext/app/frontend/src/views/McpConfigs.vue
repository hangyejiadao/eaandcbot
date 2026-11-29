<template>
  <div>
    <el-card>
      <template #header>
        MCP 配置（MT5 MCP 端点）
        <el-button class="fr" type="primary" @click="openConfig()">新建配置</el-button>
      </template>
      <el-table :data="configs" stripe empty-text="暂无配置">
        <el-table-column prop="name" label="名称" width="160" />
        <el-table-column prop="url" label="端点" />
        <el-table-column label="令牌" width="110">
          <template #default="{ row }">
            {{ row.has_token ? row.token_masked : '未设置' }}
          </template>
        </el-table-column>
        <el-table-column label="启用" width="80">
          <template #default="{ row }">
            <el-tag v-if="row.enabled" type="success">启用</el-tag>
            <el-tag v-else type="info">停用</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="200">
          <template #default="{ row }">
            <el-button text @click="testConfig(row)">测试</el-button>
            <el-button text @click="openConfig(row)">编辑</el-button>
            <el-button text type="danger" @click="removeConfig(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog v-model="configDialog" :title="configForm.id ? '编辑 MCP 配置' : '新建 MCP 配置'" width="520px">
      <el-form label-width="90px">
        <el-form-item label="名称">
          <el-input v-model="configForm.name" />
        </el-form-item>
        <el-form-item label="端点">
          <el-input
            v-model="configForm.url"
            placeholder="https://hangyejiadao.vip/mcp/mcp"
          />
        </el-form-item>
        <el-form-item label="令牌">
          <el-input
            v-model="configForm.token"
            type="password"
            show-password
            :placeholder="configForm.id ? '留空 = 不修改' : 'Bearer 令牌'"
          />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="configForm.enabled" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="configDialog = false">取消</el-button>
        <el-button type="primary" @click="saveConfig">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const configs = ref([])
const configDialog = ref(false)
const configForm = reactive({
  id: null, name: '', url: '', token: '', enabled: true,
})

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function loadConfigs() {
  const resp = await client.get('/api/mcp-configs')
  configs.value = resp.data
}

function openConfig(row) {
  if (row) {
    Object.assign(configForm, {
      id: row.id, name: row.name, url: row.url, token: '',
      enabled: row.enabled === 1,
    })
  } else {
    Object.assign(configForm, {
      id: null, name: '', url: '', token: '', enabled: true,
    })
  }
  configDialog.value = true
}

async function saveConfig() {
  try {
    const payload = { ...configForm }
    if (payload.id && !payload.token) {
      delete payload.token
    }
    if (payload.id) {
      await client.put(`/api/mcp-configs/${payload.id}`, payload)
    } else {
      await client.post('/api/mcp-configs', payload)
    }
    ElMessage.success('已保存')
    configDialog.value = false
    await loadConfigs()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function testConfig(row) {
  try {
    const resp = await client.post(`/api/mcp-configs/${row.id}/test`)
    if (resp.data.ok) {
      const srv = resp.data.server || {}
      const label = srv.name ? `${srv.name} ${srv.version || ''}`.trim() : 'MCP 服务'
      ElMessage.success(`连接正常：${label}，共 ${resp.data.tool_count} 个工具`)
    } else {
      ElMessage.error(`连接失败：${resp.data.error || '未知错误'}`)
    }
  } catch (e) {
    ElMessage.error(err(e, '测试失败'))
  }
}

async function removeConfig(row) {
  await ElMessageBox.confirm(`删除 MCP 配置「${row.name}」？`, '确认', {
    type: 'warning',
  })
  try {
    await client.delete(`/api/mcp-configs/${row.id}`)
    await loadConfigs()
  } catch (e) {
    ElMessage.error(err(e, '删除失败'))
  }
}

onMounted(() => {
  loadConfigs()
})
</script>

<style scoped>
.fr {
  float: right;
}
</style>
