<template>
  <div>
    <el-card>
      <template #header>
        AI 供应方（OpenAI 兼容：muse2api 网关 / OpenAI / DeepSeek 等）
        <el-button class="fr" type="primary" @click="openDialog()">添加供应方</el-button>
      </template>
      <el-table :data="providers" stripe empty-text="暂无供应方">
        <el-table-column prop="name" label="名称" width="180">
          <template #default="{ row }">
            {{ row.name }}
            <el-tag v-if="row.is_default" type="warning" size="small">默认</el-tag>
          </template>
        </el-table-column>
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
        <el-table-column label="操作" width="290">
          <template #default="{ row }">
            <el-button
              text
              type="primary"
              title="测试已保存的配置（不含未保存的修改）"
              @click="test(row)"
            >
              测试连接
            </el-button>
            <el-button
              v-if="!row.is_default"
              text
              type="primary"
              title="聊天未指定供应方时优先用这个"
              @click="setDefault(row)"
            >
              设为默认
            </el-button>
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
        title="AI 助手、AI 信号生成都用这里启用的供应方（未指定时优先用默认供应方，没有默认时取第一个启用的）。注意 muse2api 网关不支持 tool_calls，助手为纯对话模式。"
      />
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
          />
        </el-form-item>
        <el-form-item label="默认模型">
          <div class="model-row">
            <el-select
              v-model="form.model"
              filterable
              allow-create
              default-first-option
              placeholder="从可选模型中选一个作默认"
              class="model-select"
            >
              <el-option
                v-for="m in defaultOptions"
                :key="m"
                :label="m"
                :value="m"
              />
            </el-select>
            <el-button :loading="loadingModels" @click="loadModels">
              加载模型
            </el-button>
            <el-button :loading="testingForm" @click="testForm">
              测试当前配置
            </el-button>
          </div>
        </el-form-item>
        <el-form-item label="可选模型">
          <div v-if="allModels.length" class="model-checks">
            <el-checkbox-group v-model="checkedModels">
              <el-checkbox
                v-for="m in allModels"
                :key="m"
                :label="m"
                :value="m"
              />
            </el-checkbox-group>
          </div>
          <span v-else class="hint">
            点「加载模型」拉取该地址的全部模型，再勾选对话里可切换的模型
          </span>
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.enabled" />
        </el-form-item>
        <el-form-item v-if="form.id" label="模型多模态">
          <div class="mm-list">
            <div v-for="d in modelDetails" :key="d.name" class="mm-row">
              <span class="mm-name">{{ d.name }}</span>
              <el-tag v-if="d.multimodal" type="success" size="small">多模态</el-tag>
              <el-tag v-else type="info" size="small">文本</el-tag>
              <span class="mm-time">
                {{ d.multimodal_checked_utc ? `检测于 ${d.multimodal_checked_utc}` : '未检测' }}
              </span>
              <el-button
                text
                type="primary"
                size="small"
                :loading="probing === d.name"
                @click="probeModel(d)"
              >
                自动检测
              </el-button>
              <el-switch
                :model-value="d.multimodal"
                size="small"
                @change="(v) => toggleMultimodal(d, v)"
              />
            </div>
            <span v-if="!modelDetails.length" class="hint">
              先在上方勾选可选模型并保存，这里会列出每个模型的多模态标记
            </span>
            <span v-else class="hint">
              带图片的对话只能发给多模态模型；自动检测会给模型发一张测试图判定
            </span>
          </div>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialog = false">取消</el-button>
        <el-button type="primary" @click="save">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const providers = ref([])
const dialog = ref(false)
const form = reactive({
  id: null, name: '', base_url: '', api_key: '', model: '', enabled: true,
})
const allModels = ref([])
const checkedModels = ref([])
const loadingModels = ref(false)
const testingForm = ref(false)
const modelDetails = ref([])
const probing = ref('')
const defaultOptions = computed(() =>
  checkedModels.value.length ? checkedModels.value : allModels.value)

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const resp = await client.get('/api/providers')
  providers.value = resp.data
}

function openDialog(row) {
  if (row) {
    Object.assign(form, {
      id: row.id, name: row.name, base_url: row.base_url,
      api_key: row.api_key || '',
      model: row.model, enabled: row.enabled === 1,
    })
    checkedModels.value = [...(row.models || [])]
    modelDetails.value = [...(row.model_details || [])]
  } else {
    Object.assign(form, {
      id: null, name: '', base_url: '', api_key: '', model: '',
      enabled: true,
    })
    checkedModels.value = []
    modelDetails.value = []
  }
  const universe = new Set(checkedModels.value)
  if (form.model) {
    universe.add(form.model)
  }
  allModels.value = [...universe]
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
    const fetched = resp.data.models || []
    const universe = new Set([...fetched, ...checkedModels.value])
    if (form.model) {
      universe.add(form.model)
    }
    allModels.value = [...universe]
    if (!checkedModels.value.length && form.model
      && fetched.includes(form.model)) {
      checkedModels.value = [form.model]
    }
    ElMessage.success(`已加载 ${fetched.length} 个模型，勾选要开放切换的`)
  } catch (e) {
    ElMessage.error(err(e, '加载模型失败'))
  } finally {
    loadingModels.value = false
  }
}

async function testForm() {
  testingForm.value = true
  try {
    const resp = await client.post('/api/providers/test', {
      provider_id: form.id,
      base_url: form.base_url,
      api_key: form.api_key,
      model: form.model,
    }, { timeout: 40000 })
    ElMessage.success(`连通正常，模型回复：${resp.data.reply}`)
  } catch (e) {
    ElMessage.error(err(e, '测试失败'))
  } finally {
    testingForm.value = false
  }
}

async function save() {
  try {
    let pid = form.id
    if (pid) {
      await client.put(`/api/providers/${pid}`, form)
    } else {
      const resp = await client.post('/api/providers', form)
      pid = resp.data.id
    }
    await client.put(`/api/providers/${pid}/models`, {
      models: checkedModels.value,
    })
    ElMessage.success('已保存')
    dialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function refreshDetails() {
  const resp = await client.get('/api/providers')
  providers.value = resp.data
  const row = resp.data.find((p) => p.id === form.id)
  if (row) {
    modelDetails.value = [...(row.model_details || [])]
  }
}

async function probeModel(detail) {
  probing.value = detail.name
  try {
    const resp = await client.post(
      `/api/providers/${form.id}/probe-multimodal`,
      { model: detail.name }, { timeout: 60000 })
    if (resp.data.outcome === 'supported') {
      ElMessage.success(`「${detail.name}」支持多模态，已标记`)
    } else if (resp.data.outcome === 'not_supported') {
      ElMessage.warning(`「${detail.name}」不支持图片输入，已标记为文本模型`)
    } else {
      ElMessage.error(`检测无法判定：${resp.data.reason || '上游异常'}`)
    }
    await refreshDetails()
  } catch (e) {
    ElMessage.error(err(e, '自动检测失败'))
  } finally {
    probing.value = ''
  }
}

async function toggleMultimodal(detail, value) {
  try {
    await client.put(`/api/providers/${form.id}/models/multimodal`, {
      model: detail.name, multimodal: value,
    })
    await refreshDetails()
  } catch (e) {
    ElMessage.error(err(e, '标记失败'))
  }
}

async function setDefault(row) {
  try {
    await client.post(`/api/providers/${row.id}/set-default`)
    ElMessage.success(`已将「${row.name}」设为默认供应方`)
    await load()
  } catch (e) {
    ElMessage.error(err(e, '设为默认失败'))
  }
}

async function remove(row) {
  await ElMessageBox.confirm(`删除供应方「${row.name}」？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/providers/${row.id}`)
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
.model-checks {
  max-height: 180px;
  overflow-y: auto;
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  padding: 8px 12px;
  width: 100%;
}
.mm-list {
  width: 100%;
}
.mm-row {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 4px 0;
}
.mm-name {
  min-width: 140px;
  font-size: 13px;
}
.mm-time {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
</style>
