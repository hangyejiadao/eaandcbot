<template>
  <div>
    <el-card class="block">
      <template #header>
        对账状态
        <el-button class="fr" @click="loadStatus">刷新</el-button>
      </template>
      <el-descriptions :column="2" border>
        <el-descriptions-item label="当前档案">
          <span v-if="status.active_profile">
            {{ status.active_profile.login }} @ {{ status.active_profile.server }}
            （{{ status.active_profile.name || '未命名' }}）
          </span>
          <span v-else>未设置（EA 下单不做账号对账拦截）</span>
        </el-descriptions-item>
        <el-descriptions-item label="终端实际账号">
          <span v-if="status.terminal">
            {{ status.terminal.login }} @ {{ status.terminal.server }}
          </span>
          <span v-else>{{ status.error || '读取中' }}</span>
        </el-descriptions-item>
        <el-descriptions-item label="对账">
          <el-tag v-if="status.matched === true" type="success">一致</el-tag>
          <el-tag v-else-if="status.matched === false" type="danger">
            不一致（下单类请求会被拦截）
          </el-tag>
          <el-tag v-else type="info">无档案或未读取</el-tag>
        </el-descriptions-item>
        <el-descriptions-item label="检查时间">
          {{ status.checked_at || '—' }}
        </el-descriptions-item>
      </el-descriptions>
    </el-card>

    <el-card class="block">
      <template #header>
        账号档案（密码不保存，切换时临时输入）
        <el-button class="fr" type="primary" @click="openProfile()">新建档案</el-button>
      </template>
      <el-table :data="profiles" stripe empty-text="暂无档案">
        <el-table-column prop="name" label="名称" width="140" />
        <el-table-column prop="login" label="登录号" width="150" />
        <el-table-column prop="server" label="服务器" />
        <el-table-column label="MCP 配置" width="160">
          <template #default="{ row }">{{ configName(row.mcp_configuration_id) }}</template>
        </el-table-column>
        <el-table-column label="当前" width="80">
          <template #default="{ row }">
            <el-tag v-if="row.is_active" type="success">当前</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="220">
          <template #default="{ row }">
            <el-button text type="primary" @click="openSwitch(row)">切换到此账号</el-button>
            <el-button text @click="openProfile(row)">编辑</el-button>
            <el-button text type="danger" @click="removeProfile(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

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

    <el-dialog v-model="profileDialog" :title="profileForm.id ? '编辑档案' : '新建档案'" width="480px">
      <el-form label-width="90px">
        <el-form-item label="名称">
          <el-input v-model="profileForm.name" placeholder="如 TTP 挑战号" />
        </el-form-item>
        <el-form-item label="登录号">
          <el-input v-model="profileForm.login" />
        </el-form-item>
        <el-form-item label="服务器">
          <el-input v-model="profileForm.server" placeholder="如 TTPMarkets-Server" />
        </el-form-item>
        <el-form-item label="MCP 配置">
          <el-select v-model="profileForm.mcp_configuration_id" class="full">
            <el-option
              v-for="c in configs"
              :key="c.id"
              :label="c.name"
              :value="c.id"
            />
          </el-select>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="profileDialog = false">取消</el-button>
        <el-button type="primary" @click="saveProfile">保存</el-button>
      </template>
    </el-dialog>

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

    <el-dialog v-model="switchDialog" title="切换 MT5 账号" width="480px">
      <el-alert
        type="warning"
        show-icon
        :closable="false"
        title="密码只用于本次切换调用，不会保存、不会写日志。切换成功后会等待 EA 重新连接，并把已保存的策略配置逐品种重推。"
        class="switch-alert"
      />
      <el-form label-width="90px">
        <el-form-item label="目标账号">
          <span v-if="switchTarget">
            {{ switchTarget.login }} @ {{ switchTarget.server }}
          </span>
        </el-form-item>
        <el-form-item label="密码">
          <el-input
            v-model="switchPassword"
            type="password"
            show-password
            placeholder="该账号的 MT5 密码"
            @keyup.enter="doSwitch"
          />
        </el-form-item>
      </el-form>
      <el-alert
        v-if="switchResult"
        :title="switchResult"
        :type="switchOk ? 'success' : 'error'"
        show-icon
      />
      <template #footer>
        <el-button @click="switchDialog = false">关闭</el-button>
        <el-button type="primary" :loading="switching" @click="doSwitch">
          切换（约需数十秒）
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const status = reactive({})
const profiles = ref([])
const configs = ref([])
const profileDialog = ref(false)
const profileForm = reactive({
  id: null, name: '', login: '', server: '', mcp_configuration_id: null,
})
const configDialog = ref(false)
const configForm = reactive({
  id: null, name: '', url: '', token: '', enabled: true,
})
const switchDialog = ref(false)
const switchTarget = ref(null)
const switchPassword = ref('')
const switching = ref(false)
const switchResult = ref('')
const switchOk = ref(false)

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

function configName(id) {
  const found = configs.value.find((c) => c.id === id)
  return found ? found.name : `#${id}`
}

async function loadStatus() {
  const resp = await client.get('/api/mt5-accounts/status')
  Object.assign(status, resp.data)
}

async function loadAll() {
  const [p, c] = await Promise.all([
    client.get('/api/mt5-accounts'),
    client.get('/api/mcp-configs'),
  ])
  profiles.value = p.data
  configs.value = c.data
}

function openProfile(row) {
  if (row) {
    Object.assign(profileForm, {
      id: row.id, name: row.name, login: row.login, server: row.server,
      mcp_configuration_id: row.mcp_configuration_id,
    })
  } else {
    Object.assign(profileForm, {
      id: null, name: '', login: '', server: '',
      mcp_configuration_id: configs.value.length ? configs.value[0].id : null,
    })
  }
  profileDialog.value = true
}

async function saveProfile() {
  try {
    if (profileForm.id) {
      await client.put(`/api/mt5-accounts/${profileForm.id}`, profileForm)
    } else {
      await client.post('/api/mt5-accounts', profileForm)
    }
    ElMessage.success('已保存')
    profileDialog.value = false
    await loadAll()
    await loadStatus()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function removeProfile(row) {
  await ElMessageBox.confirm(`删除档案「${row.login}@${row.server}」？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/mt5-accounts/${row.id}`)
  await loadAll()
  await loadStatus()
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
    await loadAll()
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
    await loadAll()
  } catch (e) {
    ElMessage.error(err(e, '删除失败'))
  }
}

function openSwitch(row) {
  switchTarget.value = row
  switchPassword.value = ''
  switchResult.value = ''
  switchDialog.value = true
}

async function doSwitch() {
  if (!switchPassword.value) {
    ElMessage.warning('请输入该账号的 MT5 密码')
    return
  }
  switching.value = true
  switchResult.value = ''
  try {
    const resp = await client.post(
      `/api/mt5-accounts/${switchTarget.value.id}/switch`,
      { password: switchPassword.value },
      { timeout: 90000 },
    )
    switchOk.value = true
    const pushed = resp.data.pushed || []
    switchResult.value =
      `切换成功：终端已是 ${resp.data.terminal.login}@${resp.data.terminal.server}；` +
      `EA 已连接=${resp.data.ea_connected ? '是' : '否'}；重推配置 ${pushed.length} 个`
    switchPassword.value = ''
    await loadAll()
    await loadStatus()
  } catch (e) {
    switchOk.value = false
    switchResult.value = err(e, '切换失败')
  } finally {
    switching.value = false
  }
}

onMounted(() => {
  loadAll()
  loadStatus()
})
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.fr {
  float: right;
}
.full {
  width: 100%;
}
.switch-alert {
  margin-bottom: 16px;
}
</style>
