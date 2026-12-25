<template>
  <div>
    <el-card>
      <template #header>
        {{ fixedKind === 'message' ? '定时任务（到点发送的纯文本消息）' : 'AI 定时任务' }}
        <el-button class="fr" type="primary" @click="openDialog()">新建</el-button>
      </template>
      <el-table :data="tasks" stripe empty-text="暂无任务">
        <el-table-column prop="name" label="名称" width="150" />
        <el-table-column v-if="!fixedKind" label="类型" width="90">
          <template #default="{ row }">
            {{ { ai: 'AI 生成', mcp: 'MCP 调用', message: '定时任务' }[row.kind] }}
          </template>
        </el-table-column>
        <el-table-column label="投递方式" min-width="140">
          <template #default="{ row }">
            <div class="delivery-tags">
              <el-tag
                v-for="d in rowDeliveries(row)"
                :key="d"
                size="small"
                effect="plain"
              >
                {{ deliveryLabel(d) }}
              </el-tag>
            </div>
          </template>
        </el-table-column>
        <el-table-column label="Cron / 单次时间" width="150">
          <template #default="{ row }">
            {{ row.is_once ? row.run_at : row.schedule }}
          </template>
        </el-table-column>
        <el-table-column prop="next_run_at" label="下次运行" width="160">
          <template #default="{ row }">{{ row.next_run_at || '—' }}</template>
        </el-table-column>
        <el-table-column prop="last_run_at" label="上次运行" width="160">
          <template #default="{ row }">{{ row.last_run_at || '—' }}</template>
        </el-table-column>
        <el-table-column label="状态" width="150">
          <template #default="{ row }">
            <el-tag v-if="row.is_once" type="warning">单次</el-tag>
            <el-tag v-if="row.running" type="primary">运行中</el-tag>
            <el-tag v-else-if="row.status === 'cancelled'" type="info">已取消</el-tag>
            <el-tag v-else-if="row.status === 'completed'" type="success">已完成</el-tag>
            <el-tag v-else-if="row.last_error" type="danger">出错</el-tag>
            <el-tag v-else type="success">{{ row.status }}</el-tag>
            <div class="result-text">{{ row.last_error || row.last_result }}</div>
          </template>
        </el-table-column>
        <el-table-column label="启用" width="80">
          <template #default="{ row }">
            <el-switch
              :model-value="row.enabled === 1"
              @change="(v) => toggleEnabled(row, v)"
            />
          </template>
        </el-table-column>
        <el-table-column label="操作" width="270">
          <template #default="{ row }">
            <el-button text type="primary" @click="runNow(row)">立即执行</el-button>
            <el-button text @click="showResult(row)">结果</el-button>
            <el-button
              v-if="row.running || row.enabled === 1"
              text
              type="warning"
              @click="cancel(row)"
            >
              取消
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
        title="Cron 为五段（分 时 日 月 周），按任务时区计算。投递方式支持多选：会话将写入 AI 助手对应会话，微信/邮件将通过已配置的微信机器人或 SMTP 邮箱同步发送。"
      />
    </el-card>

    <el-dialog v-model="dialog" :title="form.id ? '编辑任务' : '新建任务'" width="560px">
      <el-form label-width="100px">
        <el-form-item label="名称">
          <el-input v-model="form.name" placeholder="如 每日黄金早报" />
        </el-form-item>
        <el-form-item v-if="!fixedKind" label="类型">
          <el-radio-group v-model="form.kind">
            <el-radio value="ai">AI 生成</el-radio>
            <el-radio value="mcp">MCP 调用</el-radio>
            <el-radio value="message">定时任务</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item v-if="form.kind === 'ai'" label="提示词">
          <el-input v-model="form.prompt" type="textarea" :rows="3" />
        </el-form-item>
        <el-form-item v-if="form.kind === 'message'" label="消息内容">
          <el-input v-model="form.prompt" type="textarea" :rows="3" />
        </el-form-item>
        <el-form-item v-if="form.kind === 'ai'" label="供应方">
          <el-select v-model="form.provider_id" clearable placeholder="默认第一个启用的" class="full">
            <el-option v-for="p in providers" :key="p.id" :label="p.name" :value="p.id" />
          </el-select>
        </el-form-item>
        <el-form-item v-if="form.kind === 'ai'" label="Skill">
          <el-select v-model="form.skill_id" clearable placeholder="不使用 Skill" class="full">
            <el-option v-for="s in skills" :key="s.id" :label="s.name" :value="s.id" />
          </el-select>
        </el-form-item>
        <el-form-item v-if="form.kind === 'mcp'" label="MCP 配置">
          <el-select v-model="form.mcp_configuration_id" clearable placeholder="默认第一个启用的" class="full">
            <el-option v-for="c in mcpConfigs" :key="c.id" :label="c.name" :value="c.id" />
          </el-select>
        </el-form-item>
        <el-form-item v-if="form.kind === 'mcp'" label="工具名">
          <el-input v-model="form.mcp_tool" placeholder="如 get_trading_account_info" />
        </el-form-item>
        <el-form-item v-if="form.kind === 'mcp'" label="参数 JSON">
          <el-input v-model="form.mcp_arguments" type="textarea" :rows="2" />
        </el-form-item>
        <el-form-item label="投递方式">
          <el-checkbox-group v-model="form.deliveries">
            <el-checkbox value="conversation">会话</el-checkbox>
            <el-checkbox value="weixin">微信</el-checkbox>
            <el-checkbox value="email">邮件</el-checkbox>
          </el-checkbox-group>
        </el-form-item>
        <el-form-item v-if="form.deliveries.includes('conversation')" label="目标会话">
          <el-select v-model="form.conversation_id" clearable placeholder="不绑定则仅记录结果" class="full">
            <el-option
              v-for="c in conversations"
              :key="c.id"
              :label="c.title"
              :value="c.id"
            />
          </el-select>
        </el-form-item>
        <el-form-item v-if="form.deliveries.includes('weixin')" label="微信 Peer">
          <el-select
            v-model="form.weixin_peer_id"
            clearable
            filterable
            allow-create
            default-first-option
            placeholder="留空默认发给已绑定微信联系人，或选择/输入目标 Peer"
            class="full"
          >
            <el-option
              v-for="p in weixinPeers"
              :key="p.peer_id"
              :label="p.note ? `${p.peer_id}（${p.note}）` : p.peer_id"
              :value="p.peer_id"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="执行计划">
          <el-radio-group v-model="form.scheduleType">
            <el-radio value="cron">周期执行</el-radio>
            <el-radio value="once">单次执行</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item v-if="form.scheduleType === 'cron'" label="执行频率">
          <CronBuilder v-model="form.schedule" />
        </el-form-item>
        <el-form-item v-if="form.scheduleType === 'once'" label="执行时间">
          <el-date-picker
            v-model="form.run_at"
            type="datetime"
            value-format="YYYY-MM-DD HH:mm:ss"
            placeholder="选择单次执行的时间"
            class="full"
          />
          <div class="cron-hint">单次任务执行一次后自动停用，状态置「已完成」。</div>
        </el-form-item>
        <el-form-item label="时区">
          <el-input v-model="form.timezone" />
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

    <el-dialog v-model="resultDialog" title="执行结果" width="640px">
      <el-descriptions :column="2" border>
        <el-descriptions-item label="任务">{{ result.name }}</el-descriptions-item>
        <el-descriptions-item label="状态">
          {{ result.running ? '运行中' : result.status }}
        </el-descriptions-item>
        <el-descriptions-item label="上次运行">{{ result.last_run_at || '—' }}</el-descriptions-item>
        <el-descriptions-item label="完成时间">{{ result.last_finished_at || '—' }}</el-descriptions-item>
      </el-descriptions>
      <h4>结果</h4>
      <pre class="result-full">{{ result.result || '（暂无结果）' }}</pre>
      <template v-if="result.error">
        <h4>错误</h4>
        <pre class="result-full error-text">{{ result.error }}</pre>
      </template>
      <template #footer>
        <el-button @click="resultDialog = false">关闭</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import CronBuilder from '../components/CronBuilder.vue'

const props = defineProps({
  fixedKind: { type: String, default: '' },
})

const tasks = ref([])
const providers = ref([])
const conversations = ref([])
const mcpConfigs = ref([])
const skills = ref([])
const weixinPeers = ref([])
const dialog = ref(false)
const resultDialog = ref(false)
const result = reactive({
  name: '', status: '', running: 0, last_run_at: '', last_finished_at: '',
  result: '', error: '',
})
const DELIVERY_LABELS = {
  conversation: '会话',
  weixin: '微信',
  email: '邮件',
}
const form = reactive({
  id: null, name: '', kind: 'ai', prompt: '', provider_id: null,
  skill_id: null,
  conversation_id: null, mcp_configuration_id: null, mcp_tool: '',
  mcp_arguments: '{}', delivery: 'conversation', deliveries: ['conversation'],
  weixin_bot_id: '',
  weixin_peer_id: '', schedule: '0 9 * * *', scheduleType: 'cron',
  run_at: '', timezone: 'Asia/Shanghai',
  enabled: true,
})

function deliveryLabel(d) {
  return DELIVERY_LABELS[d] || d
}

function rowDeliveries(row) {
  if (Array.isArray(row?.deliveries) && row.deliveries.length) {
    return row.deliveries
  }
  const raw = String(row?.delivery || 'conversation')
  const list = raw.split(',').map((s) => s.trim()).filter(Boolean)
  return list.length ? list : ['conversation']
}

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const params = props.fixedKind ? { kind: props.fixedKind } : {}
  const resp = await client.get('/api/ai-tasks', { params })
  tasks.value = resp.data
}

async function loadOptions() {
  const [p, c, m, s] = await Promise.all([
    client.get('/api/providers'),
    client.get('/api/assistant/conversations'),
    client.get('/api/mcp-configs'),
    client.get('/api/skills'),
  ])
  providers.value = p.data
  conversations.value = c.data
  mcpConfigs.value = m.data
  skills.value = s.data
  try {
    const wp = await client.get('/api/weixin/peers')
    weixinPeers.value = Array.isArray(wp.data) ? wp.data : []
  } catch {
    weixinPeers.value = []
  }
}

function openDialog(row) {
  if (row) {
    const list = rowDeliveries(row)
    Object.assign(form, {
      ...row,
      delivery: list.join(','),
      deliveries: [...list],
      enabled: row.enabled === 1,
      scheduleType: row.is_once ? 'once' : 'cron',
      run_at: row.run_at || '',
      schedule: row.schedule || '0 9 * * *',
    })
  } else {
    Object.assign(form, {
      id: null, name: '', kind: props.fixedKind || 'ai', prompt: '',
      provider_id: null, skill_id: null,
      conversation_id: null, mcp_configuration_id: null,
      mcp_tool: '', mcp_arguments: '{}', delivery: 'conversation',
      deliveries: ['conversation'],
      weixin_bot_id: '', weixin_peer_id: '', schedule: '0 9 * * *',
      scheduleType: 'cron', run_at: '',
      timezone: 'Asia/Shanghai', enabled: true,
    })
  }
  dialog.value = true
}

async function save() {
  try {
    if (!Array.isArray(form.deliveries) || form.deliveries.length === 0) {
      ElMessage.error('请至少选择一种投递方式')
      return
    }
    const payload = {
      ...form,
      deliveries: [...form.deliveries],
      delivery: form.deliveries.join(','),
    }
    if (form.scheduleType === 'once') {
      if (!form.run_at) {
        ElMessage.error('单次任务请选择执行时间')
        return
      }
      payload.schedule = ''
    } else {
      payload.run_at = ''
    }
    if (form.id) {
      await client.put(`/api/ai-tasks/${form.id}`, payload)
    } else {
      await client.post('/api/ai-tasks', payload)
    }
    ElMessage.success('已保存')
    dialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function showResult(row) {
  try {
    const resp = await client.get(`/api/ai-tasks/${row.id}/result`)
    Object.assign(result, resp.data)
    resultDialog.value = true
  } catch (e) {
    ElMessage.error(err(e, '读取结果失败'))
  }
}

async function cancel(row) {
  await ElMessageBox.confirm(
    `取消任务「${row.name}」？取消后不再执行；正在执行的无法强行中断，` +
    '其结果返回后会被丢弃、不投递。',
    '确认', { type: 'warning' })
  try {
    await client.post(`/api/ai-tasks/${row.id}/cancel`)
    ElMessage.success('已取消')
    await load()
  } catch (e) {
    ElMessage.error(err(e, '取消失败'))
  }
}

async function toggleEnabled(row, value) {
  try {
    await client.put(`/api/ai-tasks/${row.id}`, { enabled: value })
    await load()
  } catch (e) {
    ElMessage.error(err(e, '切换失败'))
  }
}

async function runNow(row) {
  try {
    const resp = await client.post(`/api/ai-tasks/${row.id}/run`, {}, {
      timeout: 150000,
    })
    if (resp.data.last_error) {
      ElMessage.error(`执行出错：${resp.data.last_error}`)
    } else {
      ElMessage.success('执行完成')
    }
    await load()
  } catch (e) {
    ElMessage.error(err(e, '执行失败'))
  }
}

async function remove(row) {
  await ElMessageBox.confirm(`删除任务「${row.name}」？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/ai-tasks/${row.id}`)
  await load()
}

onMounted(() => {
  load()
  loadOptions()
})
</script>

<style scoped>
.fr {
  float: right;
}
.full {
  width: 100%;
}
.note {
  margin-top: 16px;
}
.delivery-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 4px;
}
.result-text {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  max-width: 140px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.result-full {
  white-space: pre-wrap;
  word-break: break-word;
  background: var(--el-fill-color-light);
  border-radius: 6px;
  padding: 10px 12px;
  max-height: 300px;
  overflow-y: auto;
  font-family: inherit;
  margin: 0;
}
.error-text {
  color: var(--el-color-danger);
}
.cron-hint {
  color: var(--el-text-color-secondary);
  font-size: 12px;
  margin-top: 4px;
}
</style>
