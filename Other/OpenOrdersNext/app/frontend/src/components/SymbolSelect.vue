<template>
  <el-select
    v-model="inner"
    filterable
    allow-create
    default-first-option
    :clearable="clearable"
    :placeholder="placeholder"
    @change="onChange"
  >
    <el-option v-for="s in options" :key="s" :label="s" :value="s" />
  </el-select>
</template>

<script>
// 全站统一品种下拉：常用默认品种置顶（终端目录拉到时只保留
// 终端实际存在的，查不到的不硬塞；XAUUSD 恒置顶，后缀品种由
// 网关解析），其次收藏品种，最后终端全部品种。
// filterable+allow-create 保留手输任意品种；选中/输入后统一
// 转大写。目录与收藏模块级缓存，多处使用只拉一次；拉不到时
// 用默认列表兜底，不阻塞使用。
import { ref } from 'vue'
import client from '../api/client'

export const DEFAULT_SYMBOLS = [
  'XAUUSD', 'XAGUSD', 'EURUSD', 'GBPUSD', 'USDJPY', 'USDCHF',
  'AUDUSD', 'USDCAD', 'NZDUSD', 'EURGBP', 'GBPJPY', 'EURJPY',
  'US30', 'NAS100', 'SPX500', 'USOIL', 'UKOIL', 'BTCUSD', 'ETHUSD',
]

const catalog = ref([])
const favorites = ref([])
let catalogPromise = null

function loadCatalog() {
  if (!catalogPromise) {
    catalogPromise = Promise.all([
      client.get('/api/market/symbols'),
      client.get('/api/market/favorites'),
    ])
      .then(([cat, fav]) => {
        catalog.value = cat.data.symbols || []
        favorites.value = fav.data || []
      })
      .catch(() => {
        catalogPromise = null
      })
  }
  return catalogPromise
}

export default { name: 'SymbolSelect' }
</script>

<script setup>
import { computed, onMounted, ref, watch } from 'vue'

const props = defineProps({
  modelValue: { type: String, default: '' },
  placeholder: { type: String, default: '选择或输入品种' },
  clearable: { type: Boolean, default: false },
})
const emit = defineEmits(['update:modelValue', 'change'])

const inner = ref(props.modelValue)
watch(
  () => props.modelValue,
  (v) => {
    inner.value = v
  },
)

const options = computed(() => {
  const names = catalog.value.map((s) => s.name)
  const defaults = names.length
    ? DEFAULT_SYMBOLS.filter((s) => s === 'XAUUSD' || names.includes(s))
    : DEFAULT_SYMBOLS
  const merged = [...new Set([...defaults, ...favorites.value, ...names])]
  if (inner.value && !merged.includes(inner.value)) {
    merged.unshift(inner.value)
  }
  return merged
})

function onChange(v) {
  const normalized = (v || '').trim().toUpperCase()
  inner.value = normalized
  emit('update:modelValue', normalized)
  emit('change', normalized)
}

onMounted(loadCatalog)
</script>
