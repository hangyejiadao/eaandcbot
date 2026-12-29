<template>
  <div>
    <el-card v-loading="loading">
      <template #header>
        指标分析（单品种 × 四周期）
        <span class="fr">
          <SymbolSelect
            v-model="symbol"
            class="symbol-select"
            @change="loadAnalysis"
          />
          <span class="auto-label">自动刷新</span>
          <el-switch v-model="autoRefresh" />
          <el-button :loading="loading" @click="loadAnalysis">刷新</el-button>
        </span>
      </template>
      <IndicatorAnalysisView :data="data" :error-text="errorText" />
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'
import IndicatorAnalysisView from '../components/IndicatorAnalysisView.vue'

const symbol = ref('XAUUSD')
const data = ref({})
const loading = ref(false)
const loadError = ref('')
const autoRefresh = ref(true)
const catalog = ref([])
const favorites = ref([])
let timer = null

const errorText = computed(() => loadError.value || data.value.error || '')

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
</style>
