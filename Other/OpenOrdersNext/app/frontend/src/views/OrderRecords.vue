<template>
  <div>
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
        <el-alert
          v-if="mt5Available === false"
          title="MT5 当前不可达，开仓价/盈亏为缓存数据（无缓存显示 —），终端恢复后刷新即更新"
          type="warning"
          :closable="false"
          show-icon
          class="mt5-hint"
        />
      </template>
      <el-table :data="list" stripe empty-text="暂无记录">
        <el-table-column prop="created_at" label="时间" width="165" />
        <el-table-column prop="operation" label="操作" width="110" />
        <el-table-column prop="symbol" label="品种" width="100" />
        <el-table-column prop="lot" label="手数" width="70" />
        <el-table-column label="开仓价" width="100">
          <template #default="{ row }">
            <span class="num">{{ fmtPrice(row.open_price) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="平仓价" width="100">
          <template #default="{ row }">
            <span class="num">{{ fmtPrice(row.close_price) }}</span>
          </template>
        </el-table-column>
        <el-table-column label="盈亏" width="110">
          <template #default="{ row }">
            <span v-if="row.pnl === null || row.pnl === undefined">—</span>
            <span v-else class="num" :class="pnlClass(row.pnl)">
              {{ fmtPnl(row.pnl) }}
            </span>
          </template>
        </el-table-column>
        <el-table-column label="状态" width="90">
          <template #default="{ row }">
            <el-tag :type="statusTag(row.trade_status).type" size="small">
              {{ statusTag(row.trade_status).label }}
            </el-tag>
          </template>
        </el-table-column>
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
          <SymbolSelect v-model="form.symbol" class="full" />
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

    <el-drawer v-model="detailDrawer" title="记录详情" size="100%">
      <template v-if="detail">
        <div class="summary">
          <el-tag :type="dirTag.type" effect="dark" size="large">
            {{ dirTag.label }}
          </el-tag>
          <span class="summary-symbol">{{ detail.symbol }}</span>
          <span class="summary-lot num">{{ detail.lot }} 手</span>
          <span class="summary-time">{{ detail.created_at }}</span>
        </div>

        <el-descriptions title="成交与盈亏" :column="descColumn" border class="group">
          <el-descriptions-item label="状态">
            <el-tag :type="statusTag(detail.trade_status).type" size="small">
              {{ statusTag(detail.trade_status).label }}
            </el-tag>
          </el-descriptions-item>
          <el-descriptions-item label="开仓价">
            <span class="num">{{ fmtPrice(detail.open_price) }}</span>
          </el-descriptions-item>
          <el-descriptions-item label="平仓价">
            <span class="num">{{ fmtPrice(detail.close_price) }}</span>
          </el-descriptions-item>
          <el-descriptions-item label="盈亏">
            <span
              v-if="detail.pnl !== null && detail.pnl !== undefined"
              class="num"
              :class="pnlClass(detail.pnl)"
            >
              {{ fmtPnl(detail.pnl) }}
            </span>
            <span v-else>—</span>
          </el-descriptions-item>
          <el-descriptions-item label="持仓号">
            <span class="num">{{ fmtNum(detail.position_id) }}</span>
          </el-descriptions-item>
          <el-descriptions-item label="挂单号">
            <span class="num">{{ fmtNum(detail.order_ticket) }}</span>
          </el-descriptions-item>
        </el-descriptions>

        <el-descriptions title="价格" :column="descColumn" border class="group">
          <el-descriptions-item label="止损价">
            <span class="num">{{ fmtNum(detail.stop_loss_price) }}</span>
          </el-descriptions-item>
          <el-descriptions-item label="止盈价">
            <span class="num">{{ fmtNum(detail.take_profit_price) }}</span>
          </el-descriptions-item>
          <el-descriptions-item label="挂单价">
            <span class="num">{{ fmtNum(detail.pending_price) }}</span>
          </el-descriptions-item>
          <el-descriptions-item label="止盈点数">
            <span class="num">{{ fmtNum(detail.profit_point) }}</span>
          </el-descriptions-item>
        </el-descriptions>

        <el-descriptions title="图表与策略" :column="descColumn" border class="group">
          <el-descriptions-item label="图表周期">
            {{ fmtInterval(detail.chart_interval) }}
          </el-descriptions-item>
          <el-descriptions-item
            label="策略标签"
            :span="descColumn > 1 ? descColumn - 1 : 1"
          >
            <template v-if="detail.strategy_names && detail.strategy_names.length">
              <el-tag
                v-for="n in detail.strategy_names"
                :key="n"
                class="tag"
                size="small"
              >
                {{ n }}
              </el-tag>
            </template>
            <span v-else>—</span>
          </el-descriptions-item>
          <el-descriptions-item label="指标配置" :span="descColumn">
            <template v-if="studiesView.kind === 'none'">无</template>
            <div v-else-if="studiesView.kind === 'chips'">
              <el-tag
                v-for="(s, i) in studiesView.items"
                :key="i"
                class="tag"
                size="small"
                type="info"
              >
                {{ s }}
              </el-tag>
            </div>
            <div v-else-if="studiesView.kind === 'list'">
              <div v-for="(s, i) in studiesView.items" :key="i" class="study-item">
                <span class="study-name">{{ s.name }}</span>
                <span v-if="s.pairs.length" class="study-pairs">
                  <span v-for="p in s.pairs" :key="p.k" class="study-pair">
                    {{ p.k }}：{{ p.v }}
                  </span>
                </span>
              </div>
            </div>
            <div v-else-if="studiesView.kind === 'object'">
              <div v-for="p in studiesView.pairs" :key="p.k" class="study-kv">
                <span class="study-k">{{ p.k }}</span>
                <span>{{ p.v }}</span>
              </div>
            </div>
            <pre v-else class="raw">{{ studiesView.text }}</pre>
          </el-descriptions-item>
          <el-descriptions-item label="理由" :span="descColumn">
            {{ detail.reason || '—' }}
          </el-descriptions-item>
          <el-descriptions-item label="新闻" :span="descColumn">
            {{ detail.news || '—' }}
          </el-descriptions-item>
        </el-descriptions>

        <el-descriptions title="EA 通信" :column="descColumn" border class="group">
          <el-descriptions-item label="EA 请求" :span="descColumn">
            <pre v-if="detail.ea_request" class="raw">{{ detail.ea_request }}</pre>
            <span v-else>—</span>
          </el-descriptions-item>
          <el-descriptions-item label="EA 应答" :span="descColumn">
            <pre v-if="detail.ea_response" class="raw">{{ detail.ea_response }}</pre>
            <span v-else>—</span>
          </el-descriptions-item>
        </el-descriptions>

        <el-descriptions title="截图" :column="1" border class="group">
          <el-descriptions-item label="截图">
            <div v-if="shotItems.length" class="shots">
              <div v-for="s in shotItems" :key="s.key" class="shot-item">
                <el-image
                  v-if="s.src"
                  :src="s.src"
                  :preview-src-list="shotSrcs"
                  :initial-index="s.previewIndex"
                  preview-teleported
                  fit="contain"
                  class="shot-img"
                />
                <div class="shot-label">
                  <el-tag size="small" effect="plain" class="shot-tf">{{ s.key }}</el-tag>
                  <span v-if="s.label">{{ s.label }}</span>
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
              <span class="hint">EA 截图自动上传图床后展示，这里可补传额外截图（≤10MB）</span>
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
import { computed, onMounted, onUnmounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'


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
const mt5Available = ref(true)

// 详情抽屉分组表的列数随窗口宽度降档:全屏宽屏 4 列、宽屏 3 列、中屏 2 列、窄屏 1 列。
const descColumn = ref(3)
function updateDescColumn() {
  const w = window.innerWidth
  descColumn.value = w >= 1600 ? 4 : w >= 1024 ? 3 : w >= 640 ? 2 : 1
}

// 摘要头方向标签:买入类绿色、卖出类红色,其余灰色;标签文字用原始操作名。
const dirTag = computed(() => {
  const op = (detail.value && detail.value.operation) || ''
  if (/sell|卖|空/i.test(op)) return { type: 'danger', label: op }
  if (/buy|买|多/i.test(op)) return { type: 'success', label: op }
  return { type: 'info', label: op || '—' }
})

function fmtNum(v) {
  return v === null || v === undefined || v === '' ? '—' : v
}

// 开仓价/平仓价:去掉尾零的定点显示,无数据 —。
function fmtPrice(v) {
  if (v === null || v === undefined || v === '') return '—'
  const n = Number(v)
  if (!Number.isFinite(n)) return '—'
  return n.toFixed(5).replace(/\.?0+$/, '')
}

// 盈亏金额:带正负号两位小数;持仓中为浮动盈亏。
function fmtPnl(v) {
  const n = Number(v)
  if (!Number.isFinite(n)) return '—'
  return `${n > 0 ? '+' : ''}${n.toFixed(2)}`
}

function pnlClass(v) {
  const n = Number(v)
  if (!Number.isFinite(n) || n === 0) return ''
  return n > 0 ? 'pnl-up' : 'pnl-down'
}

function statusTag(status) {
  const map = {
    closed: { type: 'info', label: '已平仓' },
    open: { type: 'success', label: '持仓中' },
    pending: { type: 'warning', label: '挂单中' },
    failed: { type: 'danger', label: '下单失败' },
  }
  return map[status] || { type: 'info', label: '—' }
}

// 图表周期存的是分钟数:60 显示 M60,整天以上用 D1/W1/MN1,非数字原样显示。
function fmtInterval(v) {
  if (v === null || v === undefined || v === '') return '—'
  const n = Number(v)
  if (!Number.isFinite(n)) return String(v)
  if (n === 1440) return 'D1'
  if (n === 10080) return 'W1'
  if (n === 43200) return 'MN1'
  return `M${n}`
}

function stringifyVal(v) {
  if (v === null || v === undefined) return '—'
  if (typeof v === 'object') return JSON.stringify(v)
  return String(v)
}

// 指标配置(studies_json)解析成可读结构:空 → 无;字符串数组 → 标签;
// 对象数组 → 名称+参数键值;对象 → 键值行;解析不了 → 原始文本代码块。
const studiesView = computed(() => {
  const raw = detail.value ? detail.value.studies_json : null
  if (!raw) return { kind: 'none' }
  let v = raw
  if (typeof raw === 'string') {
    try {
      v = JSON.parse(raw)
    } catch {
      return { kind: 'raw', text: raw }
    }
  }
  if (Array.isArray(v)) {
    if (!v.length) return { kind: 'none' }
    if (v.every((x) => typeof x === 'string' || typeof x === 'number')) {
      return { kind: 'chips', items: v.map(String) }
    }
    return {
      kind: 'list',
      items: v.map((x) => {
        if (x && typeof x === 'object') {
          const name = x.name || x.indicator || x.type || x.title || '指标'
          const pairs = Object.entries(x)
            .filter(([k]) => !['name', 'indicator', 'type', 'title'].includes(k))
            .map(([k, val]) => ({ k, v: stringifyVal(val) }))
          return { name: String(name), pairs }
        }
        return { name: String(x), pairs: [] }
      }),
    }
  }
  if (v && typeof v === 'object') {
    const entries = Object.entries(v)
    if (!entries.length) return { kind: 'none' }
    return {
      kind: 'object',
      pairs: entries.map(([k, val]) => ({ k, v: stringifyVal(val) })),
    }
  }
  return { kind: 'raw', text: String(v) }
})

function detailErr(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const params = { page: page.value, page_size: pageSize.value }
  if (filterSymbol.value) params.symbol = filterSymbol.value
  if (keyword.value) params.keyword = keyword.value
  const resp = await client.get('/api/order-records', { params })
  list.value = resp.data.items
  total.value = resp.data.total
  mt5Available.value = resp.data.mt5_available !== false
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

const SHOT_TF_ORDER = [
  'M1', 'M2', 'M3', 'M4', 'M5', 'M6', 'M10', 'M12', 'M15', 'M20',
  'M30', 'H1', 'H2', 'H3', 'H4', 'H6', 'H8', 'H12', 'D1', 'W1', 'MN1',
]

function shotKeyRank(key) {
  const upper = String(key || '').toUpperCase()
  const idx = SHOT_TF_ORDER.indexOf(upper)
  if (idx >= 0) return idx
  if (upper.startsWith('MANUAL')) return 1000
  return 500
}

// 截图画廊:MANUAL* 是本站补传的文件(经后端接口取图);EA 自动
// 截图优先用图床地址(screenshot_urls,老系统补传留下的),没有
// 就经后端按记录存档路径直读服务器本地的截图文件。
const shotItems = computed(() => {
  if (!detail.value) return []
  const paths = detail.value.screenshot_paths || {}
  const urls = detail.value.screenshot_urls || {}
  const raw = Object.keys(paths).map((key) => {
    let src = ''
    let label = ''
    if (key.startsWith('MANUAL')) {
      src = `/api/order-records/${detail.value.id}/screenshots/${paths[key]}`
    } else if (urls[key]) {
      src = urls[key]
    } else {
      src = `/api/order-records/${detail.value.id}/screenshots/ea/${key}`
      label = paths[key]
    }
    return { key, src, label }
  }).concat(
    Object.keys(urls)
      .filter((key) => !(key in paths))
      .map((key) => ({ key, src: urls[key], label: '' })),
  )
  raw.sort((a, b) => shotKeyRank(a.key) - shotKeyRank(b.key))
  let previewIndex = 0
  return raw.map((item) => ({
    ...item,
    previewIndex: item.src ? previewIndex++ : 0,
  }))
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
  updateDescColumn()
  window.addEventListener('resize', updateDescColumn)
})

onUnmounted(() => {
  window.removeEventListener('resize', updateDescColumn)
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
  width: 280px;
}
.shot-img {
  width: 280px;
  height: 158px;
  border-radius: 4px;
  background: #000;
}
.shot-label {
  margin-top: 4px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
  word-break: break-all;
}
.shot-tf {
  margin-right: 6px;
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
.summary {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 10px 12px;
  padding: 12px 14px;
  margin-bottom: 16px;
  background: var(--el-fill-color-light);
  border-radius: 6px;
}
.summary-symbol {
  font-size: 20px;
  font-weight: 700;
}
.summary-lot {
  font-size: 15px;
}
.summary-time {
  margin-left: auto;
  color: var(--el-text-color-secondary);
  font-size: 13px;
}
.group {
  margin-bottom: 16px;
}
.num {
  font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
  font-variant-numeric: tabular-nums;
}
.pnl-up {
  color: var(--el-color-success);
  font-weight: 600;
}
.pnl-down {
  color: var(--el-color-danger);
  font-weight: 600;
}
.mt5-hint {
  margin-top: 10px;
}
.study-item {
  padding: 2px 0;
}
.study-name {
  font-weight: 600;
  margin-right: 10px;
}
.study-pairs {
  display: inline-flex;
  flex-wrap: wrap;
  gap: 2px 14px;
  color: var(--el-text-color-regular);
  font-size: 12.5px;
}
.study-kv {
  display: flex;
  gap: 10px;
  padding: 1px 0;
}
.study-k {
  min-width: 90px;
  color: var(--el-text-color-secondary);
}
</style>
