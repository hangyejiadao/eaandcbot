<template>
  <div>
    <el-card v-loading="loading">
      <template #header>
        指标分析（单品种 × 四周期）
        <span class="fr">
          <el-select
            v-model="symbol"
            filterable
            allow-create
            default-first-option
            class="symbol-select"
            placeholder="选择或输入品种"
            @change="loadAnalysis"
          >
            <el-option
              v-for="s in symbolOptions"
              :key="s"
              :label="s"
              :value="s"
            />
          </el-select>
          <span class="auto-label">自动刷新</span>
          <el-switch v-model="autoRefresh" />
          <el-button :loading="loading" @click="loadAnalysis">刷新</el-button>
        </span>
      </template>
      <p class="hint">
        对齐老 EA 指标矩阵口径：M30/H1/H4/D1 四个周期各算 8 个指标
        （MACD 零轴、MACD 关系、均线关系、均线排列、RSI、K 线形态、
        Wilder ADX、经典枢轴点），逐个给方向判定，再按周期汇总共振。
        枢轴点用该周期上一根已收盘 K 线的高/低/收计算；只用已收盘 K 线，
        服务端缓存 30 秒。现价（最新收盘）：
        {{ data.price ?? '—' }}
        <template v-if="data.updated_at">· 更新于 {{ data.updated_at }}</template>
      </p>
      <el-alert
        v-if="errorText"
        :title="errorText"
        type="warning"
        show-icon
        :closable="false"
      />
      <template v-else>
        <el-table :data="matrixRows" stripe empty-text="暂无数据">
          <el-table-column prop="name" label="指标" width="120" />
          <el-table-column
            v-for="tfName in timeframes"
            :key="tfName"
            :label="tfName"
            min-width="210"
          >
            <template #default="{ row }">
              <template v-if="cellOf(row.key, tfName)">
                <el-tag
                  :type="dirType(cellOf(row.key, tfName).direction)"
                  size="small"
                >
                  {{ dirText(cellOf(row.key, tfName).direction) }}
                </el-tag>
                <span class="cell-detail">
                  {{ cellOf(row.key, tfName).detail }}
                </span>
              </template>
              <span v-else>—</span>
            </template>
          </el-table-column>
        </el-table>

        <div class="section-title">周期共振汇总</div>
        <el-row :gutter="16">
          <el-col
            v-for="tfName in timeframes"
            :key="tfName"
            :span="6"
            :xs="12"
          >
            <el-card shadow="never" class="res-card">
              <template #header>
                {{ tfName }}
                <el-tag
                  v-if="periodOf(tfName)"
                  :type="dirType(periodOf(tfName).resonance.direction)"
                  size="small"
                  class="res-tag"
                >
                  {{ dirText(periodOf(tfName).resonance.direction) }}
                </el-tag>
              </template>
              <template v-if="periodOf(tfName)">
                <div class="res-line">
                  多 {{ periodOf(tfName).resonance.bullish }} 票 ·
                  空 {{ periodOf(tfName).resonance.bearish }} 票 ·
                  中性 {{ periodOf(tfName).resonance.neutral }} 票
                </div>
                <div class="res-line">
                  净票 {{ periodOf(tfName).resonance.score }} ·
                  强度 {{ periodOf(tfName).resonance.strength_label }}
                  （{{ periodOf(tfName).resonance.strength }}）
                </div>
                <div class="res-line muted">
                  收盘 {{ periodOf(tfName).close ?? '—' }} ·
                  {{ periodOf(tfName).bars }} 根 K 线
                </div>
              </template>
              <el-empty v-else :image-size="40" description="数据不足" />
            </el-card>
          </el-col>
        </el-row>
      </template>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import client from '../api/client'

// 行序与后端 indicators 数组一致（后端按此顺序返回，这里按 key 对齐取格）
const INDICATOR_ROWS = [
  { key: 'macd_zero', name: 'MACD 零轴' },
  { key: 'macd_rel', name: 'MACD 关系' },
  { key: 'ema_rel', name: '均线关系' },
  { key: 'ema_align', name: '均线排列' },
  { key: 'rsi', name: 'RSI' },
  { key: 'candle', name: 'K 线形态' },
  { key: 'adx', name: 'ADX 趋势' },
  { key: 'pivot', name: '枢轴点' },
]

const symbol = ref('XAUUSD')
const data = ref({})
const loading = ref(false)
const loadError = ref('')
const autoRefresh = ref(true)
const catalog = ref([])
const favorites = ref([])
let timer = null

const timeframes = computed(
  () => data.value.timeframes || ['M30', 'H1', 'H4', 'D1'],
)
const matrixRows = computed(() => INDICATOR_ROWS)

const errorText = computed(() => loadError.value || data.value.error || '')

const symbolOptions = computed(() => {
  const names = catalog.value.map((s) => s.name)
  const merged = [...new Set([...favorites.value, ...names])]
  if (symbol.value && !merged.includes(symbol.value)) {
    merged.unshift(symbol.value)
  }
  return merged
})

function dirText(d) {
  return { bullish: '多', bearish: '空', neutral: '中性' }[d] || '—'
}

function dirType(d) {
  return { bullish: 'success', bearish: 'danger', neutral: 'info' }[d] || 'info'
}

function periodOf(tfName) {
  return (data.value.periods || {})[tfName] || null
}

function cellOf(key, tfName) {
  const period = periodOf(tfName)
  if (!period || !period.indicators) return null
  return period.indicators.find((e) => e.key === key) || null
}

async function loadAnalysis() {
  loading.value = true
  loadError.value = ''
  try {
    const resp = await client.get('/api/market/indicator-analysis', {
      params: { symbol: symbol.value },
      timeout: 120000,
    })
    data.value = resp.data || {}
  } catch (e) {
    data.value = {}
    loadError.value =
      (e.response && e.response.data && e.response.data.detail) ||
      '指标分析不可用（MT5 终端未连接时正常）'
  } finally {
    loading.value = false
  }
}

async function loadCatalog() {
  try {
    const [cat, fav] = await Promise.all([
      client.get('/api/market/symbols'),
      client.get('/api/market/favorites'),
    ])
    catalog.value = cat.data.symbols || []
    favorites.value = fav.data || []
    if (favorites.value.length && symbol.value === 'XAUUSD'
        && !favorites.value.includes('XAUUSD')) {
      symbol.value = favorites.value[0]
    }
  } catch (e) {
    // 品种目录拉不到不阻塞分析（可手动输入品种名）
  }
}

function restartTimer() {
  if (timer) {
    clearInterval(timer)
    timer = null
  }
  if (autoRefresh.value) {
    timer = setInterval(loadAnalysis, 30000)
  }
}

watch(autoRefresh, restartTimer)

onMounted(async () => {
  await loadCatalog()
  await loadAnalysis()
  restartTimer()
})

onUnmounted(() => {
  if (timer) clearInterval(timer)
})
</script>

<style scoped>
.fr {
  float: right;
  display: flex;
  gap: 8px;
  align-items: center;
}
.symbol-select {
  width: 200px;
}
.auto-label {
  font-size: 13px;
  color: var(--el-text-color-secondary);
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 13px;
  line-height: 1.6;
  margin: 0 0 14px;
}
.section-title {
  font-weight: 600;
  margin: 18px 0 10px;
}
.cell-detail {
  margin-left: 8px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.res-card {
  margin-bottom: 8px;
}
.res-tag {
  float: right;
}
.res-line {
  font-size: 13px;
  line-height: 1.9;
}
.muted {
  color: var(--el-text-color-secondary);
}
</style>
