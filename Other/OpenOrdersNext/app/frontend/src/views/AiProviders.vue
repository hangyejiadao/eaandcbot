<template>
  <div>
    <el-card>
      <template #header>
        AI 供应方（OpenAI 兼容：网关 / OpenAI / DeepSeek / Claude / Gemini 等）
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
        title="AI 助手、AI 信号生成都用这里启用的供应方（未指定时优先用默认供应方，没有默认时取第一个启用的）。支持为每个模型单独配置上下文窗口、推理/思考等级及默认等级，并在对话时实时切换。"
      />
    </el-card>

    <el-dialog
      v-model="dialog"
      :title="form.id ? '编辑供应方' : '添加供应方'"
      width="980px"
      class="provider-dialog"
    >
      <el-form label-width="90px">
        <el-form-item label="名称">
          <el-input v-model="form.name" placeholder="如 aiapi / OpenAI / DeepSeek" />
        </el-form-item>
        <el-form-item label="Base URL">
          <el-input
            v-model="form.base_url"
            placeholder="https://aiapi.hangyejiadao.vip/v1"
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
              placeholder="从模型列表中选一个作默认"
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
              获取模型列表
            </el-button>
            <el-button :loading="testingForm" @click="testForm">
              测试当前配置
            </el-button>
          </div>
        </el-form-item>
        <el-form-item label="可选模型">
          <div class="picker-wrap">
            <div v-if="allModels.length" class="picker-bar">
              <el-input
                v-model="modelFilter"
                size="small"
                clearable
                placeholder="搜索远程模型名，勾选后加入下方模型列表…"
                class="picker-search"
              />
              <el-button size="small" @click="selectAllFiltered">全选</el-button>
              <el-button size="small" @click="clearAllModels">清空</el-button>
            </div>
            <div v-if="allModels.length" class="model-checks">
              <el-checkbox-group :model-value="checkedNames" @update:model-value="onCheckedChange">
                <el-checkbox
                  v-for="m in filteredAllModels"
                  :key="m"
                  :label="m"
                  :value="m"
                />
              </el-checkbox-group>
            </div>
            <span v-else class="hint">
              点「获取模型列表」拉取该地址的全部模型，勾选或点下方「+ 手动添加」配置模型参数
            </span>
          </div>
        </el-form-item>
        <el-form-item label="启用">
          <el-switch v-model="form.enabled" />
        </el-form-item>
        <el-form-item label="模型列表">
          <div class="model-table-wrap">
            <div class="model-table-bar">
              <span class="hint-inline">
                配置每个模型的菜单显示名、上下文窗口与思考/推理等级（对话页自动按此切换）
              </span>
              <div class="bar-actions">
                <el-button size="small" :loading="loadingModels" @click="loadModels">
                  获取模型列表
                </el-button>
                <el-button size="small" type="primary" plain @click="addManualModel">
                  + 手动添加
                </el-button>
              </div>
            </div>
            <div v-if="modelRows.length" class="model-grid">
              <div class="grid-head">
                <span>菜单显示名</span>
                <span>实际请求模型</span>
                <span>上下文窗口</span>
                <span>思考等级</span>
                <span>多模态</span>
                <span class="col-del">操作</span>
              </div>
              <div
                v-for="(row, idx) in modelRows"
                :key="row._key"
                class="grid-row"
              >
                <el-input
                  v-model="row.display_name"
                  size="small"
                  placeholder="显示名称"
                />
                <el-input
                  v-model="row.name"
                  size="small"
                  placeholder="如 gpt-5.6-sol"
                  @change="onRowNameChange(row)"
                />
                <el-input
                  v-model="row.context_window_text"
                  size="small"
                  placeholder="例如: 128000"
                />
                <el-popover
                  placement="bottom-start"
                  :width="250"
                  trigger="click"
                  @show="effortSearch = ''"
                >
                  <template #reference>
                    <button type="button" class="effort-trigger">
                      <span class="effort-summary">{{ formatEffortSummary(row) }}</span>
                      <span class="effort-caret">▾</span>
                    </button>
                  </template>
                  <div class="effort-pop">
                    <el-input
                      v-model="effortSearch"
                      size="small"
                      clearable
                      placeholder="搜索思考等级..."
                      class="effort-search"
                    />
                    <div class="effort-options">
                      <label
                        v-for="opt in filteredEffortOptions"
                        :key="opt.value"
                        class="effort-opt"
                        @click.prevent="toggleEffort(row, opt.value)"
                      >
                        <span class="effort-check">
                          {{ row.reasoning_efforts.includes(opt.value) ? '✓' : '' }}
                        </span>
                        <span class="effort-val">{{ opt.value }}</span>
                        <span class="effort-desc">{{ opt.label }}</span>
                      </label>
                    </div>
                    <div class="effort-default-box">
                      <div class="effort-default-label">默认等级</div>
                      <el-select
                        v-model="row.default_reasoning_effort"
                        size="small"
                        class="effort-default-select"
                        @change="(val) => onDefaultEffortChange(row, val)"
                      >
                        <el-option label="自动" value="" />
                        <el-option
                          v-for="opt in EFFORT_OPTIONS"
                          :key="opt.value"
                          :label="`${opt.value}（${opt.label}）`"
                          :value="opt.value"
                        />
                      </el-select>
                    </div>
                  </div>
                </el-popover>
                <div class="mm-cell">
                  <template v-if="form.id && row._persisted">
                    <el-switch
                      :model-value="row.multimodal"
                      size="small"
                      :title="row.multimodal_checked_utc ? `检测于 ${row.multimodal_checked_utc}` : '未检测'"
                      @change="(v) => toggleMultimodal(row, v)"
                    />
                    <el-button
                      text
                      type="primary"
                      size="small"
                      :loading="probing === row.name"
                      @click="probeModel(row)"
                    >
                      检测
                    </el-button>
                  </template>
                  <span v-else class="hint-sm">保存后可检</span>
                </div>
                <div class="col-del">
                  <el-button
                    text
                    type="danger"
                    size="small"
                    @click="removeModelRow(idx)"
                  >
                    删除
                  </el-button>
                </div>
              </div>
            </div>
            <div v-else class="empty-models">
              暂无模型，点击「获取模型列表」勾选或点「+ 手动添加」
            </div>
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

const EFFORT_OPTIONS = [
  { value: 'none', label: '关闭思考' },
  { value: 'minimal', label: '极低' },
  { value: 'low', label: '低' },
  { value: 'medium', label: '中' },
  { value: 'high', label: '高' },
  { value: 'xhigh', label: '超高' },
  { value: 'max', label: '最大' },
  { value: 'ultra', label: '极致' },
]
const EFFORT_ORDER = EFFORT_OPTIONS.map((o) => o.value)

const providers = ref([])
const dialog = ref(false)
const form = reactive({
  id: null, name: '', base_url: '', api_key: '', model: '', enabled: true,
})
const allModels = ref([])
const modelFilter = ref('')
const modelRows = ref([])
const fetchedMetaMap = ref({})
const loadingModels = ref(false)
const testingForm = ref(false)
const probing = ref('')
const effortSearch = ref('')
let rowKeySeq = 1

const checkedNames = computed(() =>
  modelRows.value.map((r) => (r.name || '').trim()).filter(Boolean))

const defaultOptions = computed(() => {
  const list = checkedNames.value.length ? checkedNames.value : allModels.value
  if (form.model && !list.includes(form.model)) {
    return [form.model, ...list]
  }
  return list
})

const filteredAllModels = computed(() => {
  const kw = modelFilter.value.trim().toLowerCase()
  if (!kw) return allModels.value
  return allModels.value.filter((m) => m.toLowerCase().includes(kw))
})

const filteredEffortOptions = computed(() => {
  const kw = effortSearch.value.trim().toLowerCase()
  if (!kw) return EFFORT_OPTIONS
  return EFFORT_OPTIONS.filter(
    (o) => o.value.includes(kw) || o.label.includes(kw))
})

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

function makeModelRow(name, meta = {}, persisted = false) {
  const ctx = Number(meta.context_window || 0)
  const efforts = Array.isArray(meta.reasoning_efforts)
    ? sortEfforts(meta.reasoning_efforts)
    : []
  return {
    _key: `m-${rowKeySeq++}`,
    _persisted: persisted,
    name: name || '',
    display_name: meta.display_name || name || '',
    context_window_text: ctx > 0 ? String(ctx) : '',
    reasoning_efforts: efforts,
    default_reasoning_effort: meta.default_reasoning_effort || '',
    multimodal: !!meta.multimodal,
    multimodal_checked_utc: meta.multimodal_checked_utc || '',
  }
}

function sortEfforts(list) {
  const set = new Set((list || []).filter((v) => EFFORT_ORDER.includes(v)))
  return EFFORT_ORDER.filter((v) => set.has(v))
}

function formatEffortSummary(row) {
  const list = sortEfforts(row.reasoning_efforts || [])
  if (!list.length) {
    return row.default_reasoning_effort
      ? `默认 ${row.default_reasoning_effort}`
      : '未配置'
  }
  let rangeText = ''
  if (list.length <= 2) {
    rangeText = list.join(', ')
  } else if (list[0] === 'none' && list.length >= 3) {
    rangeText = `none, ${list[1]} → ${list[list.length - 1]}`
  } else {
    rangeText = `${list[0]} → ${list[list.length - 1]}`
  }
  if (row.default_reasoning_effort) {
    return `${rangeText}（默认 ${row.default_reasoning_effort}）`
  }
  return rangeText
}

function toggleEffort(row, value) {
  const idx = row.reasoning_efforts.indexOf(value)
  if (idx >= 0) {
    row.reasoning_efforts.splice(idx, 1)
    if (row.default_reasoning_effort === value) {
      row.default_reasoning_effort = ''
    }
  } else {
    row.reasoning_efforts = sortEfforts([...row.reasoning_efforts, value])
  }
}

function onDefaultEffortChange(row, value) {
  if (value && !row.reasoning_efforts.includes(value)) {
    row.reasoning_efforts = sortEfforts([...row.reasoning_efforts, value])
  }
}

function onCheckedChange(nextNames) {
  const nextSet = new Set(nextNames)
  const existingByName = new Map(
    modelRows.value.map((r) => [(r.name || '').trim(), r]))
  const kept = modelRows.value.filter(
    (r) => !(r.name || '').trim() || nextSet.has((r.name || '').trim()))
  for (const name of nextNames) {
    if (!existingByName.has(name)) {
      const meta = fetchedMetaMap.value[name] || {}
      kept.push(makeModelRow(name, meta, false))
    }
  }
  modelRows.value = kept
}

function selectAllFiltered() {
  const merged = new Set(checkedNames.value)
  for (const m of filteredAllModels.value) {
    merged.add(m)
  }
  onCheckedChange([...merged])
}

function clearAllModels() {
  modelRows.value = []
}

function addManualModel() {
  modelRows.value.push(makeModelRow('', {}, false))
}

function removeModelRow(idx) {
  modelRows.value.splice(idx, 1)
}

function onRowNameChange(row) {
  const name = (row.name || '').trim()
  if (name && !row.display_name) {
    row.display_name = name
  }
  if (name && !allModels.value.includes(name)) {
    allModels.value.push(name)
  }
}

async function load() {
  const resp = await client.get('/api/providers')
  providers.value = resp.data
}

function openDialog(row) {
  modelFilter.value = ''
  fetchedMetaMap.value = {}
  if (row) {
    Object.assign(form, {
      id: row.id, name: row.name, base_url: row.base_url,
      api_key: row.api_key || '',
      model: row.model, enabled: !!row.enabled,
    })
    const details = row.model_details || []
    if (details.length) {
      modelRows.value = details.map((d) => makeModelRow(d.name, d, true))
    } else {
      modelRows.value = (row.models || []).map((m) => makeModelRow(m, {}, true))
    }
  } else {
    Object.assign(form, {
      id: null, name: '', base_url: '', api_key: '', model: '',
      enabled: true,
    })
    modelRows.value = []
  }
  const universe = new Set(checkedNames.value)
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
    const metas = resp.data.model_metas || []
    const metaMap = { ...fetchedMetaMap.value }
    for (const m of metas) {
      if (m && m.name) {
        metaMap[m.name] = m
      }
    }
    fetchedMetaMap.value = metaMap
    // 已有行若尚未填写上下文窗口/思考等级，顺带回填远程元数据
    for (const row of modelRows.value) {
      const remote = metaMap[(row.name || '').trim()]
      if (!remote) continue
      if (!row.context_window_text && remote.context_window > 0) {
        row.context_window_text = String(remote.context_window)
      }
      if (!row.reasoning_efforts.length && remote.reasoning_efforts
        && remote.reasoning_efforts.length) {
        row.reasoning_efforts = sortEfforts(remote.reasoning_efforts)
      }
    }
    const universe = new Set([...fetched, ...checkedNames.value])
    if (form.model) {
      universe.add(form.model)
    }
    allModels.value = [...universe]
    if (!modelRows.value.length && form.model && fetched.includes(form.model)) {
      modelRows.value.push(makeModelRow(form.model, metaMap[form.model] || {}, false))
    }
    ElMessage.success(`已获取 ${fetched.length} 个模型，可在上方勾选加入模型列表`)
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
    const cleanedConfigs = []
    const seen = new Set()
    for (const r of modelRows.value) {
      const name = (r.name || '').trim()
      if (!name || seen.has(name)) continue
      seen.add(name)
      const parsedCtx = parseInt(String(r.context_window_text || '').trim(), 10)
      cleanedConfigs.push({
        name,
        display_name: (r.display_name || '').trim() || name,
        context_window: Number.isFinite(parsedCtx) && parsedCtx > 0 ? parsedCtx : 0,
        reasoning_efforts: sortEfforts(r.reasoning_efforts || []),
        default_reasoning_effort: r.default_reasoning_effort || '',
      })
    }
    let pid = form.id
    if (pid) {
      await client.put(`/api/providers/${pid}`, form)
    } else {
      const resp = await client.post('/api/providers', form)
      pid = resp.data.id
    }
    await client.put(`/api/providers/${pid}/models`, {
      models: cleanedConfigs.map((c) => c.name),
      model_configs: cleanedConfigs,
    })
    ElMessage.success('已保存')
    dialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function refreshMultimodalFromServer() {
  const resp = await client.get('/api/providers')
  providers.value = resp.data
  const provider = resp.data.find((p) => p.id === form.id)
  if (!provider) return
  const byName = new Map((provider.model_details || []).map((d) => [d.name, d]))
  for (const row of modelRows.value) {
    const d = byName.get((row.name || '').trim())
    if (d) {
      row.multimodal = !!d.multimodal
      row.multimodal_checked_utc = d.multimodal_checked_utc || ''
    }
  }
}

async function probeModel(row) {
  probing.value = row.name
  try {
    const resp = await client.post(
      `/api/providers/${form.id}/probe-multimodal`,
      { model: row.name }, { timeout: 60000 })
    if (resp.data.outcome === 'supported') {
      ElMessage.success(`「${row.name}」支持多模态，已标记`)
    } else if (resp.data.outcome === 'not_supported') {
      ElMessage.warning(`「${row.name}」不支持图片输入，已标记为文本模型`)
    } else {
      ElMessage.error(`检测无法判定：${resp.data.reason || '上游异常'}`)
    }
    await refreshMultimodalFromServer()
  } catch (e) {
    ElMessage.error(err(e, '自动检测失败'))
  } finally {
    probing.value = ''
  }
}

async function toggleMultimodal(row, value) {
  try {
    await client.put(`/api/providers/${form.id}/models/multimodal`, {
      model: row.name, multimodal: value,
    })
    await refreshMultimodalFromServer()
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
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.hint-inline {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.hint-sm {
  color: var(--el-text-color-secondary);
  font-size: 11px;
}
.model-row {
  display: flex;
  gap: 8px;
  width: 100%;
}
.model-select {
  flex: 1;
}
.picker-wrap {
  width: 100%;
}
.picker-bar {
  display: flex;
  gap: 8px;
  margin-bottom: 6px;
}
.picker-search {
  flex: 1;
}
.model-checks {
  max-height: 150px;
  overflow-y: auto;
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  padding: 8px 12px;
  width: 100%;
}
.model-table-wrap {
  width: 100%;
}
.model-table-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  margin-bottom: 8px;
  flex-wrap: wrap;
}
.bar-actions {
  display: flex;
  gap: 8px;
}
.model-grid {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  overflow-x: auto;
  max-height: 320px;
  overflow-y: auto;
}
.grid-head,
.grid-row {
  display: grid;
  grid-template-columns: 1.2fr 1.2fr 110px 190px 104px 54px;
  gap: 8px;
  align-items: center;
  padding: 6px 10px;
  min-width: 720px;
}
.grid-head {
  font-size: 12px;
  font-weight: 600;
  color: var(--el-text-color-secondary);
  background: var(--el-fill-color-light);
  border-bottom: 1px solid var(--el-border-color-lighter);
  position: sticky;
  top: 0;
  z-index: 1;
}
.grid-row {
  border-bottom: 1px solid var(--el-border-color-extra-light);
}
.grid-row:last-child {
  border-bottom: none;
}
.col-del {
  text-align: center;
}
.effort-trigger {
  width: 100%;
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 6px;
  height: 26px;
  padding: 0 8px;
  border: 1px solid var(--el-border-color);
  border-radius: 4px;
  background: var(--el-bg-color);
  color: var(--el-text-color-regular);
  font-size: 12px;
  cursor: pointer;
}
.effort-trigger:hover {
  border-color: var(--el-color-primary);
}
.effort-summary {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.effort-caret {
  color: var(--el-text-color-secondary);
  flex-shrink: 0;
}
.effort-pop {
  display: flex;
  flex-direction: column;
  gap: 8px;
}
.effort-options {
  display: flex;
  flex-direction: column;
  gap: 2px;
  max-height: 220px;
  overflow-y: auto;
}
.effort-opt {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 5px 8px;
  border-radius: 4px;
  cursor: pointer;
  font-size: 13px;
}
.effort-opt:hover {
  background: var(--el-fill-color-light);
}
.effort-check {
  width: 14px;
  color: var(--el-color-primary);
  font-weight: 700;
  text-align: center;
}
.effort-val {
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
}
.effort-desc {
  margin-left: auto;
  font-size: 11px;
  color: var(--el-text-color-secondary);
}
.effort-default-box {
  border-top: 1px solid var(--el-border-color-lighter);
  padding-top: 8px;
}
.effort-default-label {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  margin-bottom: 4px;
}
.effort-default-select {
  width: 100%;
}
.mm-cell {
  display: flex;
  align-items: center;
  gap: 4px;
}
.empty-models {
  border: 1px dashed var(--el-border-color);
  border-radius: 6px;
  padding: 16px;
  text-align: center;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
</style>
