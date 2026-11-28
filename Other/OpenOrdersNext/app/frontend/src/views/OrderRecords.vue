<template>
  <div>
    <el-row :gutter="16">
      <el-col :span="12">
        <el-card class="block">
          <template #header>EA 手动命令（白名单）</template>
          <el-form inline>
            <el-form-item label="命令">
              <el-select v-model="cmd.command" class="w180">
                <el-option label="买入" value="buy" />
                <el-option label="卖出" value="sell" />
                <el-option label="平多单（全部）" value="closeAllBuy" />
                <el-option label="平空单（全部）" value="closeAllSell" />
                <el-option label="全部平仓" value="closeAll" />
                <el-option label="挂单买入（数值=价格）" value="guaBuy" />
                <el-option label="挂单卖出（数值=价格）" value="guaSell" />
                <el-option label="统一止盈（数值=点数）" value="setAllTp" />
              </el-select>
            </el-form-item>
            <el-form-item v-if="numericCommands.includes(cmd.command)" label="数值">
              <el-input v-model="cmd.argument" class="w140" />
            </el-form-item>
            <el-form-item>
              <el-button type="primary" :loading="cmdBusy" @click="sendCommand">
                发送到 EA
              </el-button>
            </el-form-item>
          </el-form>
          <pre v-if="cmdResult" class="raw">{{ cmdResult }}</pre>
        </el-card>
      </el-col>
      <el-col :span="12">
        <el-card class="block">
          <template #header>经 EA 批量止盈止损</template>
          <el-form inline>
            <el-form-item label="品种">
              <el-input v-model="batch.symbol" class="w140" />
            </el-form-item>
            <el-form-item label="方向">
              <el-select v-model="batch.direction" class="w120">
                <el-option label="多单" value="buy" />
                <el-option label="空单" value="sell" />
              </el-select>
            </el-form-item>
            <el-form-item label="止损价">
              <el-input-number v-model="batch.sl" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item label="止盈价">
              <el-input-number v-model="batch.tp" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item>
              <el-button :loading="batchBusy" @click="sendBatch">发送</el-button>
            </el-form-item>
          </el-form>
          <pre v-if="batchResult" class="raw">{{ batchResult }}</pre>
        </el-card>
      </el-col>
    </el-row>

    <el-card>
      <template #header>
        订单记录
        <el-input
          v-model="filterSymbol"
          placeholder="按品种过滤"
          class="w160 filter"
          clearable
          @change="reloadFirst"
        />
        <el-input
          v-model="keyword"
          placeholder="按品种或操作关键字搜"
          class="w200 filter"
          clearable
          @change="reloadFirst"
        />
        <el-button type="primary" @click="openCreate">新建记录</el-button>
        <el-button @click="load">刷新</el-button>
      </template>
      <el-table :data="list" stripe empty-text="暂无记录">
        <el-table-column prop="created_at" label="时间" width="165" />
        <el-table-column prop="operation" label="操作" width="110" />
        <el-table-column prop="symbol" label="品种" width="100" />
        <el-table-column prop="lot" label="手数" width="80" />
        <el-table-column prop="stop_loss_price" label="止损价" width="100" />
        <el-table-column prop="take_profit_price" label="止盈价" width="100">
          <template #default="{ row }">{{ row.take_profit_price ?? '—' }}</template>
        </el-table-column>
        <el-table-column label="策略标签">
          <template #default="{ row }">
            <el-tag
              v-for="n in row.strategy_names"
              :key="n"
              class="tag"
              size="small"
            >
              {{ n }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="reason" label="理由" />
        <el-table-column label="操作" width="140">
          <template #default="{ row }">
            <el-button text @click="openDetail(row)">详情</el-button>
            <el-button text type="danger" @click="remove(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <el-pagination
        class="pager"
        layout="total, sizes, prev, pager, next"
        :total="total"
        :page-size="pageSize"
        :current-page="page"
        :page-sizes="[10, 20, 50, 100]"
        @current-change="onPage"
        @size-change="onPageSize"
      />
    </el-card>

    <el-dialog v-model="createDialog" title="新建订单记录" width="560px">
      <el-form label-width="90px">
        <el-form-item label="操作">
          <el-input v-model="form.operation" placeholder="如 买入 / 挂单买入" />
        </el-form-item>
        <el-form-item label="品种">
          <el-input v-model="form.symbol" />
        </el-form-item>
        <el-form-item label="手数">
          <el-input-number v-model="form.lot" :min="0" :step="0.01" />
        </el-form-item>
        <el-form-item label="止损价">
          <el-input-number v-model="form.stop_loss_price" :min="0" :precision="2" />
        </el-form-item>
        <el-form-item label="止盈价">
          <el-input-number v-model="form.take_profit_price" :min="0" :precision="2" />
        </el-form-item>
        <el-form-item label="策略标签">
          <el-select v-model="form.strategy_names" multiple class="full">
            <el-option
              v-for="s in strategies"
              :key="s.id"
              :label="s.name"
              :value="s.name"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="理由">
          <el-input v-model="form.reason" type="textarea" :rows="2" />
        </el-form-item>
        <el-form-item label="新闻">
          <el-input v-model="form.news" type="textarea" :rows="2" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="createDialog = false">取消</el-button>
        <el-button type="primary" @click="create">保存</el-button>
      </template>
    </el-dialog>

    <el-drawer v-model="detailDrawer" title="记录详情" size="520px">
      <template v-if="detail">
        <el-descriptions :column="1" border>
          <el-descriptions-item label="时间">{{ detail.created_at }}</el-descriptions-item>
          <el-descriptions-item label="操作">{{ detail.operation }}</el-descriptions-item>
          <el-descriptions-item label="品种">{{ detail.symbol }}</el-descriptions-item>
          <el-descriptions-item label="手数">{{ detail.lot }}</el-descriptions-item>
          <el-descriptions-item label="止损价">{{ detail.stop_loss_price }}</el-descriptions-item>
          <el-descriptions-item label="止盈价">{{ detail.take_profit_price ?? '—' }}</el-descriptions-item>
          <el-descriptions-item label="挂单价">{{ detail.pending_price ?? '—' }}</el-descriptions-item>
          <el-descriptions-item label="止盈点数">{{ detail.profit_point ?? '—' }}</el-descriptions-item>
          <el-descriptions-item label="图表周期">{{ detail.chart_interval || '—' }}</el-descriptions-item>
          <el-descriptions-item label="指标配置">{{ detail.studies_json || '—' }}</el-descriptions-item>
          <el-descriptions-item label="策略标签">
            {{ detail.strategy_names.join('、') || '—' }}
          </el-descriptions-item>
          <el-descriptions-item label="理由">{{ detail.reason || '—' }}</el-descriptions-item>
          <el-descriptions-item label="新闻">{{ detail.news || '—' }}</el-descriptions-item>
          <el-descriptions-item label="EA 请求">{{ detail.ea_request || '—' }}</el-descriptions-item>
          <el-descriptions-item label="EA 应答">{{ detail.ea_response || '—' }}</el-descriptions-item>
          <el-descriptions-item label="截图">
            <div v-if="shotItems.length" class="shots">
              <div v-for="s in shotItems" :key="s.key" class="shot-item">
                <el-image
                  v-if="s.src"
                  :src="s.src"
                  :preview-src-list="shotSrcs"
                  fit="cover"
                  class="shot-img"
                />
                <div class="shot-label">
                  {{ s.key }}：{{ s.label }}
                </div>
              </div>
            </div>
            <span v-else>暂无截图，可在下方补传</span>
            <div class="shot-upload">
              <el-upload
                :show-file-list="false"
                :before-upload="beforeShotUpload"
                :http-request="uploadShot"
                accept="image/png,image/jpeg,image/gif,image/webp"
              >
                <el-button size="small" :loading="shotUploading">
                  上传/补传截图
                </el-button>
              </el-upload>
              <span class="hint">新架构下单不再自动截图，这里手动补传（≤10MB）</span>
            </div>
          </el-descriptions-item>
        </el-descriptions>
        <div class="review">
          <div class="review-title">复盘笔记</div>
          <el-input v-model="detail.review_notes" type="textarea" :rows="4" />
          <el-input
            v-model="detail.screenshot_url"
            placeholder="截图链接（可补填）"
            class="shot"
          />
          <el-button type="primary" @click="saveDetail">保存复盘</el-button>
        </div>
      </template>
    </el-drawer>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const numericCommands = ['guaBuy', 'guaSell', 'setAllTp']
const cmd = reactive({ command: 'buy', argument: '' })
const cmdBusy = ref(false)
const cmdResult = ref('')
const batch = reactive({ symbol: 'XAUUSD', direction: 'buy', sl: null, tp: null })
const batchBusy = ref(false)
const batchResult = ref('')
const list = ref([])
const filterSymbol = ref('')
const keyword = ref('')
const page = ref(1)
const pageSize = ref(20)
const total = ref(0)
const shotUploading = ref(false)
const strategies = ref([])
const createDialog = ref(false)
const form = reactive({
  operation: '',
  symbol: 'XAUUSD',
  lot: 0.01,
  stop_loss_price: 0,
  take_profit_price: null,
  strategy_names: [],
  reason: '',
  news: '',
})
const detailDrawer = ref(false)
const detail = ref(null)

function detailErr(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function sendCommand() {
  cmdBusy.value = true
  cmdResult.value = ''
  try {
    const resp = await client.post('/api/ea/command', { ...cmd })
    cmdResult.value = `${resp.data.request}\n→ ${resp.data.response}`
  } catch (e) {
    cmdResult.value = detailErr(e, '发送失败')
  } finally {
    cmdBusy.value = false
  }
}

async function sendBatch() {
  batchBusy.value = true
  batchResult.value = ''
  try {
    const resp = await client.post('/api/ea/batch-tpsl', {
      symbol: batch.symbol,
      direction: batch.direction,
      stop_loss_price: batch.sl,
      take_profit_price: batch.tp,
    })
    batchResult.value = `${resp.data.request}\n→ ${resp.data.response}`
  } catch (e) {
    batchResult.value = detailErr(e, '发送失败')
  } finally {
    batchBusy.value = false
  }
}

async function load() {
  const params = { page: page.value, page_size: pageSize.value }
  if (filterSymbol.value) params.symbol = filterSymbol.value
  if (keyword.value) params.keyword = keyword.value
  const resp = await client.get('/api/order-records', { params })
  list.value = resp.data.items
  total.value = resp.data.total
}

function reloadFirst() {
  page.value = 1
  load()
}

function onPage(p) {
  page.value = p
  load()
}

function onPageSize(size) {
  pageSize.value = size
  page.value = 1
  load()
}

// 截图画廊:MANUAL* 是本站补传的文件(经后端接口取图),其余优先用
// 图床地址(screenshot_urls),都没有就只展示 EA 本地路径文本。
const shotItems = computed(() => {
  if (!detail.value) return []
  const paths = detail.value.screenshot_paths || {}
  const urls = detail.value.screenshot_urls || {}
  return Object.keys(paths).map((key) => {
    let src = ''
    if (key.startsWith('MANUAL')) {
      src = `/api/order-records/${detail.value.id}/screenshots/${paths[key]}`
    } else if (urls[key]) {
      src = urls[key]
    }
    return { key, src, label: src ? '' : paths[key] }
  }).concat(
    Object.keys(urls)
      .filter((key) => !(key in paths))
      .map((key) => ({ key, src: urls[key], label: '' })),
  )
})
const shotSrcs = computed(() =>
  shotItems.value.map((s) => s.src).filter(Boolean))

function beforeShotUpload(file) {
  if (file.size > 10 * 1024 * 1024) {
    ElMessage.error('图片超过 10MB')
    return false
  }
  return true
}

async function uploadShot(options) {
  shotUploading.value = true
  try {
    const dataBase64 = await new Promise((resolve, reject) => {
      const reader = new FileReader()
      reader.onload = () => resolve(String(reader.result).split(',')[1])
      reader.onerror = reject
      reader.readAsDataURL(options.file)
    })
    await client.post(
      `/api/order-records/${detail.value.id}/screenshots`,
      { filename: options.file.name, data_base64: dataBase64 },
    )
    ElMessage.success('截图已保存')
    await openDetail(detail.value)
    await load()
  } catch (e) {
    ElMessage.error(detailErr(e, '上传失败'))
  } finally {
    shotUploading.value = false
  }
}

async function loadStrategies() {
  const resp = await client.get('/api/trading-strategies')
  strategies.value = resp.data.filter((s) => s.enabled === 1)
}

function openCreate() {
  createDialog.value = true
}

async function create() {
  await client.post('/api/order-records', { ...form })
  ElMessage.success('已保存')
  createDialog.value = false
  await load()
}

async function openDetail(row) {
  const resp = await client.get(`/api/order-records/${row.id}`)
  detail.value = resp.data
  detailDrawer.value = true
}

async function saveDetail() {
  await client.put(`/api/order-records/${detail.value.id}`, {
    review_notes: detail.value.review_notes,
    screenshot_url: detail.value.screenshot_url,
  })
  ElMessage.success('复盘已保存')
  await load()
}

async function remove(row) {
  await ElMessageBox.confirm(`删除记录 #${row.id}？`, '确认', { type: 'warning' })
  await client.delete(`/api/order-records/${row.id}`)
  await load()
}

onMounted(() => {
  load()
  loadStrategies()
})
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.w120 {
  width: 120px;
}
.w140 {
  width: 140px;
}
.w160 {
  width: 160px;
}
.w200 {
  width: 200px;
}
.pager {
  margin-top: 12px;
  justify-content: flex-end;
}
.shots {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
}
.shot-item {
  width: 150px;
}
.shot-img {
  width: 150px;
  height: 100px;
  border-radius: 4px;
}
.shot-label {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  word-break: break-all;
}
.shot-upload {
  margin-top: 10px;
  display: flex;
  align-items: center;
  gap: 10px;
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.w180 {
  width: 180px;
}
.filter {
  margin: 0 8px;
}
.tag {
  margin-right: 4px;
}
.raw {
  margin: 8px 0 0;
  font-size: 12.5px;
  white-space: pre-wrap;
  word-break: break-all;
}
.full {
  width: 100%;
}
.review {
  margin-top: 16px;
}
.review-title {
  font-weight: 600;
  margin-bottom: 8px;
}
.shot {
  margin: 8px 0;
}
</style>
