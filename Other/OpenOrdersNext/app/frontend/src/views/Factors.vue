<template>
  <div>
    <el-card v-loading="loading">
      <template #header>
        多因子看板（MT5 实时）
        <span class="fr">
          <SymbolSelect v-model="symbol" class="symbol-input" @change="loadFactors" />
          <el-select v-model="tf" class="tf-select" @change="loadFactors">
            <el-option label="H1" value="H1" />
            <el-option label="H4" value="H4" />
            <el-option label="D1" value="D1" />
          </el-select>
          <el-button :loading="loading" @click="loadFactors">刷新</el-button>
        </span>
      </template>
      <p class="hint">
        数据来自本机 MT5 终端的实时 K 线：ROC 动量、距 MA200、ATR、RSI、MACD
        与趋势背景。RSI 只作背景参考（因子挖掘结论：均值回归方向因子样本外为负）；
        ROC168 是唯一通过初筛的候选（牛市 beta + 回撤控制，未证实 alpha）。
      </p>
      <el-alert
        v-if="factorsError"
        :title="factorsError"
        type="warning"
        show-icon
        :closable="false"
      />
      <el-descriptions v-else-if="factors.last_close" :column="4" border>
        <el-descriptions-item label="最新收盘">{{ factors.last_close }}</el-descriptions-item>
        <el-descriptions-item label="ROC24">
          {{ fmt(factors.roc24_pct) }}
        </el-descriptions-item>
        <el-descriptions-item label="ROC168（主力候选）">
          {{ fmt(factors.roc168_pct) }}
        </el-descriptions-item>
        <el-descriptions-item label="距 MA200">
          {{ fmt(factors.dev_ma200_pct) }}
        </el-descriptions-item>
        <el-descriptions-item label="ATR14">
          {{ factors.atr14 ?? '—' }}（{{ fmt(factors.atr14_pct) }}）
        </el-descriptions-item>
        <el-descriptions-item label="RSI(14)（仅背景）">
          {{ factors.rsi14 ?? '—' }}
        </el-descriptions-item>
        <el-descriptions-item label="MACD">
          {{ factors.macd_main ?? '—' }} / {{ factors.macd_signal ?? '—' }}
        </el-descriptions-item>
        <el-descriptions-item label="趋势背景">
          {{ { uptrend: '多头', downtrend: '空头', mixed: '混杂', unknown: '未知' }[factors.regime] || '—' }}
        </el-descriptions-item>
        <el-descriptions-item label="K 线数">{{ factors.bars }}</el-descriptions-item>
      </el-descriptions>
      <el-empty v-else-if="!loading" description="暂无数据（MT5 终端未连接时为空）" />

      <template v-if="factors.fred">
        <div class="section-title">基本面（FRED，黄金类品种）</div>
        <el-descriptions :column="5" border>
          <el-descriptions-item label="实际利率 DFII10">
            {{ fredText(factors.fred.real_rate, '%') }}
          </el-descriptions-item>
          <el-descriptions-item label="名义利率 DGS10">
            {{ fredText(factors.fred.nominal_rate, '%') }}
          </el-descriptions-item>
          <el-descriptions-item label="广义美元 DTWEXBGS">
            {{ fredText(factors.fred.dollar_index, '') }}
          </el-descriptions-item>
          <el-descriptions-item label="VIX">
            {{ fredText(factors.fred.vix, '') }}
          </el-descriptions-item>
          <el-descriptions-item label="CPI 同比">
            {{ fredText(factors.fred.cpi_yoy, '%') }}
          </el-descriptions-item>
        </el-descriptions>
        <p v-if="fredDegraded" class="hint">
          部分基本面序列暂不可用（服务器直连 FRED 超时，已知问题），显示为「不可用」的是降级项。
        </p>
      </template>
    </el-card>

    <el-card class="block" v-loading="matrixLoading">
      <template #header>
        EA 指标矩阵（多品种 × 四周期）
        <span class="fr">
          <el-select
            v-model="matrixSymbols"
            multiple
            filterable
            class="matrix-select"
            placeholder="选择品种（默认收藏+当前品种）"
          >
            <el-option
              v-for="s in catalogNames"
              :key="s"
              :label="s"
              :value="s"
            />
          </el-select>
          <el-button :loading="matrixLoading" @click="loadMatrix">刷新矩阵</el-button>
        </span>
      </template>
      <p class="hint">
        每格由 MA 排列、MACD、RSI、ROC 四组读数投票汇总：≥2 票同向标多/空，
        否则中性。RSI 在这里只作背景票，结论口径同因子面板。
      </p>
      <el-alert
        v-if="matrixError"
        :title="matrixError"
        type="warning"
        show-icon
        :closable="false"
      />
      <el-table v-else :data="matrixRows" stripe empty-text="暂无矩阵数据">
        <el-table-column prop="symbol" label="品种" width="120" />
        <el-table-column
          v-for="tfName in matrixTfs"
          :key="tfName"
          :label="tfName"
          min-width="170"
        >
          <template #default="{ row }">
            <template v-if="row.cells && row.cells[tfName]">
              <el-tag
                :type="dirType(row.cells[tfName].direction)"
                size="small"
              >
                {{ dirText(row.cells[tfName].direction) }}
                ({{ row.cells[tfName].score }})
              </el-tag>
              <span class="cell-detail">
                RSI {{ row.cells[tfName].rsi14 ?? '—' }} ·
                ROC24 {{ fmt(row.cells[tfName].roc24_pct) }}
              </span>
            </template>
            <span v-else>—</span>
          </template>
        </el-table-column>
      </el-table>
      <p v-if="resonance" class="hint resonance">
        周期共振：
        <span v-for="tfName in matrixTfs" :key="tfName" class="res-item">
          {{ tfName }} 多 {{ resonance[tfName].long }} / 空
          {{ resonance[tfName].short }} / 中性 {{ resonance[tfName].neutral }}；
        </span>
      </p>
    </el-card>

    <el-card class="block">
      <template #header>
        品种目录（终端全品种）
        <span class="fr">
          <el-select
            v-model="category"
            clearable
            class="tf-select-wide"
            placeholder="全部分类"
          >
            <el-option
              v-for="c in categories"
              :key="c"
              :label="c"
              :value="c"
            />
          </el-select>
          <el-input
            v-model="catalogKeyword"
            class="symbol-input"
            placeholder="搜索品种"
            clearable
          />
          <el-button :loading="catalogLoading" @click="loadCatalog">刷新</el-button>
        </span>
      </template>
      <el-alert
        v-if="catalogError"
        :title="catalogError"
        type="warning"
        show-icon
        :closable="false"
      />
      <el-table
        v-else
        :data="catalogShown"
        stripe
        empty-text="暂无品种（MT5 终端未连接时为空）"
        max-height="420"
      >
        <el-table-column prop="name" label="品种" width="160" />
        <el-table-column prop="path" label="分类路径" />
        <el-table-column prop="description" label="描述" />
        <el-table-column label="收藏" width="80">
          <template #default="{ row }">
            <el-button
              text
              :type="favorites.includes(row.name) ? 'warning' : ''"
              @click="toggleFavorite(row.name)"
            >
              {{ favorites.includes(row.name) ? '★' : '☆' }}
            </el-button>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="110">
          <template #default="{ row }">
            <el-button text @click="pickSymbol(row.name)">看因子</el-button>
          </template>
        </el-table-column>
      </el-table>
      <p class="hint">收藏保存在服务端（sidecar），矩阵默认加载收藏品种。</p>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'

const symbol = ref('XAUUSD')
const tf = ref('H4')
const factors = ref({})
const factorsError = ref('')
const loading = ref(false)

const catalog = ref([])
const categories = ref([])
const category = ref('')
const catalogKeyword = ref('')
const catalogLoading = ref(false)
const catalogError = ref('')
const favorites = ref([])

const matrixSymbols = ref([])
const matrixRows = ref([])
const matrixTfs = ref(['M15', 'H1', 'H4', 'D1'])
const resonance = ref(null)
const matrixLoading = ref(false)
const matrixError = ref('')

function fmt(value) {
  return value === null || value === undefined ? '—' : `${value}%`
}

function fredText(item, suffix) {
  if (!item) return '不可用'
  return `${item.value}${suffix}（${item.date}）`
}

const fredDegraded = computed(() => {
  const f = factors.value.fred
  if (!f) return false
  return [f.real_rate, f.nominal_rate, f.dollar_index, f.vix, f.cpi_yoy]
    .some((v) => !v)
})

const catalogNames = computed(() => catalog.value.map((s) => s.name))

const catalogShown = computed(() => {
  const kw = catalogKeyword.value.trim().toUpperCase()
  return catalog.value.filter((s) => {
    if (category.value) {
      const first = s.path ? s.path.split('\\')[0] : '其他'
      if (first !== category.value) return false
    }
    if (kw && !s.name.toUpperCase().includes(kw)) return false
    return true
  })
})

function dirText(d) {
  return { long: '多', short: '空', neutral: '中性' }[d] || '—'
}

function dirType(d) {
  return { long: 'success', short: 'danger', neutral: 'info' }[d] || 'info'
}

async function loadFactors() {
  factorsError.value = ''
  loading.value = true
  try {
    const resp = await client.get('/api/market/factors', {
      params: { symbol: symbol.value, tf: tf.value },
    })
    factors.value = resp.data
  } catch (e) {
    factors.value = {}
    factorsError.value =
      (e.response && e.response.data && e.response.data.detail) ||
      '因子面板不可用（MT5 终端未连接时正常）'
  } finally {
    loading.value = false
  }
}

async function loadCatalog() {
  catalogLoading.value = true
  catalogError.value = ''
  try {
    const [cat, fav] = await Promise.all([
      client.get('/api/market/symbols'),
      client.get('/api/market/favorites'),
    ])
    catalog.value = cat.data.symbols || []
    categories.value = cat.data.categories || []
    favorites.value = fav.data || []
  } catch (e) {
    catalogError.value =
      (e.response && e.response.data && e.response.data.detail) ||
      '品种目录不可用（MT5 终端未连接时正常）'
  } finally {
    catalogLoading.value = false
  }
}

async function toggleFavorite(name) {
  try {
    if (favorites.value.includes(name)) {
      const resp = await client.delete(`/api/market/favorites/${name}`)
      favorites.value = resp.data
    } else {
      const resp = await client.post('/api/market/favorites', { symbol: name })
      favorites.value = resp.data
    }
  } catch (e) {
    ElMessage.error('收藏保存失败')
  }
}

function pickSymbol(name) {
  symbol.value = name
  loadFactors()
}

async function loadMatrix() {
  matrixLoading.value = true
  matrixError.value = ''
  try {
    const wanted = matrixSymbols.value.length
      ? matrixSymbols.value
      : [...new Set([...favorites.value, symbol.value])]
    const resp = await client.get('/api/market/indicator-matrix', {
      params: { symbols: wanted.join(',') },
      timeout: 120000,
    })
    matrixRows.value = resp.data.rows || []
    matrixTfs.value = resp.data.timeframes || matrixTfs.value
    resonance.value = resp.data.resonance || null
  } catch (e) {
    matrixRows.value = []
    matrixError.value =
      (e.response && e.response.data && e.response.data.detail) ||
      '指标矩阵不可用（MT5 终端未连接时正常）'
  } finally {
    matrixLoading.value = false
  }
}

onMounted(async () => {
  await loadFactors()
  await loadCatalog()
  await loadMatrix()
})
</script>

<style scoped>
.fr {
  float: right;
  display: flex;
  gap: 8px;
  align-items: center;
}
.symbol-input {
  width: 130px;
}
.tf-select {
  width: 90px;
}
.tf-select-wide {
  width: 150px;
}
.matrix-select {
  width: 320px;
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 13px;
  line-height: 1.6;
  margin: 0 0 14px;
}
.block {
  margin-top: 16px;
}
.section-title {
  font-weight: 600;
  margin: 16px 0 10px;
}
.cell-detail {
  margin-left: 8px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.resonance {
  margin-top: 10px;
}
.res-item {
  margin-right: 6px;
}
</style>
