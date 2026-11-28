<template>
  <div>
    <el-card>
      <template #header>
        AI 供应方（OpenAI 兼容：muse2api 网关 / OpenAI / DeepSeek 等）
        <el-button class="fr" type="primary" @click="openDialog()">添加供应方</el-button>
      </template>
      <el-table :data="providers" stripe empty-text="暂无供应方">
        <el-table-column prop="name" label="名称" width="180" />
        <el-table-column prop="base_url" label="Base URL" />
        <el-table-column prop="model" label="默认模型" width="200" />
        <el-table-column label="密钥" width="90">
          <template #default="{ row }">{{ row.api_key ? '已设置' : '未设置' }}</template>
        </el-table-column>
        <el-table-column label="启用" width="80">
          <template #default="{ row }">
            <el-tag v-if="row.enabled" type="success">启用</el-tag>
            <el-tag v-else type="info">停用</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="220">
          <template #default="{ row }">
            <el-button text type="primary" @click="test(row)">测试连接</el-button>
            <el-button text @click="openDialog(row)">编辑</el-button>
            <el-button text type="danger" @click="remove(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <el-alert
        class="note"
        type="info"
        show-icon
        :closable="false"
        title="AI 助手、AI 信号生成都用这里启用的供应方（未指定时取第一个启用的）。注意 muse2api 网关不支持 tool_calls，助手为纯对话模式。"
      />
    </el-card>

    <el-card class="email-card">
      <template #header>
        Skill 管理（提示词预设，AI 定时任务可选用）
        <el-button class="fr" type="primary" @click="openSkillDialog()">添加 Skill</el-button>
      </template>
      <el-table :data="skills" stripe empty-text="暂无 Skill">
        <el-table-column prop="name" label="名称" width="220" />
        <el-table-column label="提示词预览">
          <template #default="{ row }">{{ preview(row.content) }}</template>
        </el-table-column>
        <el-table-column label="启用" width="80">
          <template #default="{ row }">
            <el-tag v-if="row.enabled" type="success">启用</el-tag>
            <el-tag v-else type="info">停用</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="140">
          <template #default="{ row }">
            <el-button text @click="openSkillDialog(row)">编辑</el-button>
            <el-button text type="danger" @click="removeSkill(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-card class="email-card">
      <template #header>邮件投递配置（SMTP，管理员）</template>
      <el-form label-width="90px" class="email-form">
        <el-form-item label="SMTP 主机">
          <el-input v-model="email.host" placeholder="如 smtp.qq.com" />
        </el-form-item>
        <el-form-item label="端口">
          <el-input-number v-model="email.port" :min="1" :max="65535" />
          <el-checkbox v-model="email.use_ssl" class="ssl-box">SSL</el-checkbox>
        </el-form-item>
        <el-form-item label="账号">
          <el-input v-model="email.username" />
        </el-form-item>
        <el-form-item label="密码">
          <el-input
            v-model="email.password"
            type="password"
            show-password
            placeholder="留空或 *** = 不修改"
          />
        </el-form-item>
        <el-form-item label="发件人">
          <el-input v-model="email.from_addr" />
        </el-form-item>
        <el-form-item label="默认收件人">
          <el-input v-model="email.to_addr" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="saveEmail">保存邮件配置</el-button>
          <span class="hint">供定时任务邮件投递与磁盘告警使用</span>
        </el-form-item>
      </el-form>
    </el-card>

    <el-dialog v-model="dialog" :title="form.id ? '编辑供应方' : '添加供应方'" width="520px">
      <el-form label-width="90px">
        <el-form-item label="名称">
          <el-input v-model="form.name" placeholder="如 muse2api" />
        </el-form-item>
        <el-form-item label="Base URL">
          <el-input
            v-model="form.base_url"
            placeholder="https://muse.hangyejiadao.vip/v1"
          />
        </el-form-item>
        <el-form-item label="API Key">
          <el-input
            v-model="form.api_key"
            type="password"
            show-password
            :placeholder="form.id ? '留空 = 不修改' : ''"
          />
        </el-form-item>
        <el-form-item label="默认模型">
          <div class="model-row">
            <el-select
              v-model="form.model"
              filterable
              allow-create
              default-first-option
              placeholder="点「加载模型」后从列表选，或直接输入"
              class="model-select"
            >
              <el-option
                v-for="m in modelOptions"
                :key="m"
                :label="m"
                :value="m"
              />
            </el-select>
            <el-button :loading="loadingModels" @click="loadModels">
              加载模型
            </el-button>
          </div>
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.enabled" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialog = false">取消</el-button>
        <el-button type="primary" @click="save">保存</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="skillDialog" :title="skillForm.id ? '编辑 Skill' : '添加 Skill'" width="560px">
      <el-form label-width="90px">
        <el-form-item label="名称">
          <el-input v-model="skillForm.name" placeholder="如 黄金分析师" />
        </el-form-item>
        <el-form-item label="提示词">
          <el-input
            v-model="skillForm.content"
            type="textarea"
            :rows="8"
            placeholder="作为系统提示词注入给模型的内容"
          />
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="skillForm.enabled" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="skillDialog = false">取消</el-button>
        <el-button type="primary" @click="saveSkill">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const providers = ref([])
const email = reactive({
  host: '', port: 465, use_ssl: true, username: '', password: '',
  from_addr: '', to_addr: '',
})
const dialog = ref(false)
const form = reactive({
  id: null, name: '', base_url: '', api_key: '', model: '', enabled: true,
})
const modelOptions = ref([])
const loadingModels = ref(false)
const skills = ref([])
const skillDialog = ref(false)
const skillForm = reactive({
  id: null, name: '', content: '', enabled: true,
})

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const resp = await client.get('/api/providers')
  providers.value = resp.data
  try {
    const sk = await client.get('/api/skills')
    skills.value = sk.data
  } catch (e) {
    // Skill 列表失败不挡供应方页面
  }
  try {
    const mail = await client.get('/api/system/email-config')
    Object.assign(email, {
      host: mail.data.host || '', port: mail.data.port || 465,
      use_ssl: mail.data.use_ssl !== false,
      username: mail.data.username || '',
      password: mail.data.password || '',
      from_addr: mail.data.from_addr || '',
      to_addr: mail.data.to_addr || '',
    })
  } catch (e) {
    // 非管理员或未配置时静默
  }
}

async function saveEmail() {
  try {
    await client.put('/api/system/email-config', email)
    ElMessage.success('邮件配置已保存')
  } catch (e) {
    ElMessage.error(err(e, '保存失败（需要管理员）'))
  }
}

function openDialog(row) {
  if (row) {
    Object.assign(form, {
      id: row.id, name: row.name, base_url: row.base_url, api_key: '',
      model: row.model, enabled: row.enabled === 1,
    })
  } else {
    Object.assign(form, {
      id: null, name: '', base_url: '', api_key: '', model: '',
      enabled: true,
    })
  }
  modelOptions.value = form.model ? [form.model] : []
  dialog.value = true
}

async function loadModels() {
  loadingModels.value = true
  try {
    const resp = await client.post('/api/providers/models', {
      provider_id: form.id,
      base_url: form.base_url,
      api_key: form.api_key,
    }, { timeout: 40000 })
    const list = resp.data.models || []
    if (form.model && !list.includes(form.model)) {
      list.unshift(form.model)
    }
    modelOptions.value = list
    ElMessage.success(`已加载 ${resp.data.models.length} 个模型`)
  } catch (e) {
    ElMessage.error(err(e, '加载模型失败'))
  } finally {
    loadingModels.value = false
  }
}

async function save() {
  try {
    if (form.id) {
      await client.put(`/api/providers/${form.id}`, form)
    } else {
      await client.post('/api/providers', form)
    }
    ElMessage.success('已保存')
    dialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function remove(row) {
  await ElMessageBox.confirm(`删除供应方「${row.name}」？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/providers/${row.id}`)
  await load()
}

function preview(content) {
  const text = (content || '').replace(/\s+/g, ' ')
  return text.length > 80 ? `${text.slice(0, 80)}…` : text
}

function openSkillDialog(row) {
  if (row) {
    Object.assign(skillForm, {
      id: row.id, name: row.name, content: row.content,
      enabled: row.enabled === 1 || row.enabled === true,
    })
  } else {
    Object.assign(skillForm, {
      id: null, name: '', content: '', enabled: true,
    })
  }
  skillDialog.value = true
}

async function saveSkill() {
  try {
    if (skillForm.id) {
      await client.put(`/api/skills/${skillForm.id}`, skillForm)
    } else {
      await client.post('/api/skills', skillForm)
    }
    ElMessage.success('已保存')
    skillDialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function removeSkill(row) {
  await ElMessageBox.confirm(`删除 Skill「${row.name}」？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/skills/${row.id}`)
  await load()
}

async function test(row) {
  try {
    const resp = await client.post(`/api/providers/${row.id}/test`, {}, {
      timeout: 40000,
    })
    ElMessage.success(`连通正常，模型回复：${resp.data.reply}`)
  } catch (e) {
    ElMessage.error(err(e, '测试失败'))
  }
}

onMounted(load)
</script>

<style scoped>
.fr {
  float: right;
}
.note {
  margin-top: 16px;
}
.email-card {
  margin-top: 16px;
}
.email-form {
  max-width: 560px;
}
.ssl-box {
  margin-left: 12px;
}
.hint {
  margin-left: 12px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.model-row {
  display: flex;
  gap: 8px;
  width: 100%;
}
.model-select {
  flex: 1;
}
</style>
