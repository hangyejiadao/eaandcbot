<template>
  <div class="chanlun-page">
    <el-card class="chanlun-card">
      <div class="chanlun-bar">
        <div class="bar-group">
          <SymbolSelect v-model="symbol" size="small" class="symbol-select" />
          <el-select v-model="timeframe" size="small" class="tf-select" aria-label="缠论周期">
            <el-option
              v-for="item in TIMEFRAMES"
              :key="item.value"
              :label="item.label"
              :value="item.value"
            />
          </el-select>
          <el-select v-model="count" size="small" class="count-select" aria-label="K 线数量">
            <el-option
              v-for="n in BAR_COUNTS"
              :key="n"
              :label="`${n} 根`"
              :value="n"
            />
          </el-select>
          <el-button
            type="primary"
            size="small"
            :loading="importingMode === 'single'"
            :disabled="!chanlun.online || Boolean(importingMode)"
            @click="importMt5(false)"
          >
            加载 MT5 行情
          </el-button>
          <el-button
            size="small"
            :loading="importingMode === 'multi'"
            :disabled="!chanlun.online || Boolean(importingMode)"
            @click="importMt5(true)"
          >
            四周期一键导入
          </el-button>
        </div>
        <div class="bar-meta">
          <el-tag
            :type="chanlun.online ? 'success' : (chanlun.checking ? 'info' : 'warning')"
            size="small"
            effect="plain"
          >
            {{
              chanlun.online
                ? `原生引擎 ${chanlun.engine_version || 'local-0.21.1'}`
                : (chanlun.checking ? '正在检测引擎…' : '引擎未就绪')
            }}
          </el-tag>
          <span v-if="lastImported" class="last-imported">{{ lastImported }}</span>
        </div>
      </div>

      <el-alert
        v-if="!chanlun.online && chanlun.checking"
        type="info"
        show-icon
        :closable="false"
        title="正在检测服务端缠论引擎状态，请稍候…"
      />
      <el-alert
        v-else-if="!chanlun.online"
        type="warning"
        show-icon
        :closable="false"
        :title="
          chanlun.error ||
            'Chanlun-Engine 缠论引擎尚未就绪：请确认 OpenOrdersNext 服务已内嵌 chanlun_engine 资源，再点击重新检测。'
        "
      />
      <div v-if="!chanlun.online" class="offline-actions">
        <el-button size="small" :loading="chanlun.checking" @click="checkStatus(true)">重新检测</el-button>
      </div>
      <iframe
        v-else
        ref="frameRef"
        src="/chanlun-app/"
        class="chanlun-frame"
        title="缠论研判台"
      />
      <div class="credit">
        Based on Chanlun Engine by noahnan-max（Apache-2.0）· 仅供缠论结构研究与复盘，不构成投资建议
      </div>
    </el-card>
  </div>
</template>

<script setup>
import { onActivated, onBeforeUnmount, onMounted, reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'

// 供 MainLayout 的 keep-alive 按名保活，切页不销毁研判台与图表状态
defineOptions({ name: 'Chanlun' })

const TIMEFRAMES = [
  { value: '30m', label: '30m (M30)' },
  { value: '60m', label: '60m (H1)' },
  { value: '1d', label: '1d (D1)' },
  { value: '1w', label: '1w (W1)' },
]
const BAR_COUNTS = [300, 500, 1000, 2000]

const symbol = ref('XAUUSD')
const timeframe = ref('60m')
const count = ref(500)
const frameRef = ref(null)
const workbenchReady = ref(false)
const importingMode = ref('')
const lastImported = ref('')

const chanlun = reactive({
  online: false,
  checking: true,
  version: '',
  engine_version: '',
  error: '',
})

const pendingRequests = new Map()
let reqSeq = 0
let lastCheckAt = 0

async function checkStatus(force = false) {
  const now = Date.now()
  if (!force && now - lastCheckAt < 3000) return
  lastCheckAt = now
  chanlun.checking = true
  try {
    const resp = await client.get('/api/chanlun/status', {
      params: { _t: now },
      headers: { 'Cache-Control': 'no-cache' },
    })
    const data = resp.data
    if (!data || typeof data !== 'object' || !('online' in data)) {
      const ctype = (resp.headers && resp.headers['content-type']) || 'unknown'
      chanlun.online = false
      chanlun.error = `状态接口返回非预期响应（HTTP ${resp.status}，${ctype}），请确认服务端已完成更新或检查代理配置`
      return
    }
    chanlun.online = Boolean(data.online)
    chanlun.version = data.version || ''
    chanlun.engine_version = data.engine_version || ''
    chanlun.error = data.error || ''
  } catch (e) {
    chanlun.online = false
    const status = e.response && e.response.status
    const detail = e.response && e.response.data && (e.response.data.detail || e.response.data.error)
    chanlun.error = detail
      ? (status ? `HTTP ${status}：${detail}` : detail)
      : (status ? `无法连接缠论引擎状态接口（HTTP ${status}）` : '无法连接缠论引擎状态接口')
  } finally {
    chanlun.checking = false
  }
}

function postImportToFrame(payload) {
  const win = frameRef.value && frameRef.value.contentWindow
  if (!win) {
    return Promise.reject(new Error('缠论研判台页面尚未加载完成，请稍后重试'))
  }
  const requestId = `oo-cl-${Date.now()}-${++reqSeq}`
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => {
      pendingRequests.delete(requestId)
      reject(new Error('向研判台导入行情超时，请稍后重试'))
    }, 25000)
    pendingRequests.set(requestId, { resolve, reject, timer })
    win.postMessage(
      {
        type: 'openorders:import-mt5',
        requestId,
        dataset: payload.dataset,
        sources: payload.sources || [],
        switchPrimaryModel: true,
      },
      window.location.origin,
    )
  })
}

async function importMt5(multi) {
  const targetSymbol = (symbol.value || 'XAUUSD').trim().toUpperCase() || 'XAUUSD'
  symbol.value = targetSymbol
  importingMode.value = multi ? 'multi' : 'single'
  try {
    const resp = await client.get('/api/chanlun/mt5/dataset', {
      params: {
        symbol: targetSymbol,
        timeframe: timeframe.value,
        count: count.value,
        multi,
      },
      timeout: 30000,
    })
    const data = resp.data
    if (!data || !data.dataset) {
      throw new Error('后端未返回有效 K 线数据集')
    }
    const res = await postImportToFrame(data)
    const extraCount = Array.isArray(data.sources) ? data.sources.length : 0
    const summary = multi
      ? `${data.symbol} ${data.timeframe}（已同步 ${extraCount + 1} 个周期，主图 ${res.bars || data.bars} 根）`
      : `${data.symbol} ${data.timeframe}（${res.bars || data.bars} 根已收盘 K 线）`
    lastImported.value = summary
    if (Array.isArray(data.warnings) && data.warnings.length > 0) {
      ElMessage.warning(`已导入 ${summary}；部分周期略过：${data.warnings.join('；')}`)
    } else {
      ElMessage.success(`已导入 ${summary}`)
    }
  } catch (e) {
    const detail =
      (e.response && e.response.data && (e.response.data.detail || e.response.data.error)) ||
      e.message ||
      '导入 MT5 行情失败'
    ElMessage.error(detail)
  } finally {
    importingMode.value = ''
  }
}

function onMessage(event) {
  if (event.origin !== window.location.origin) return
  const msg = event.data
  if (!msg || typeof msg !== 'object') return
  if (msg.type === 'openorders:chanlun-ready') {
    workbenchReady.value = true
    return
  }
  if (msg.type === 'openorders:mt5-loaded') {
    if (msg.symbol) symbol.value = String(msg.symbol)
    if (msg.timeframe && TIMEFRAMES.some((t) => t.value === msg.timeframe)) {
      timeframe.value = msg.timeframe
    }
    const extraCount = Number(msg.extraCount) || 0
    const barsCount = Number(msg.bars) || 0
    lastImported.value = extraCount > 0
      ? `${msg.symbol || symbol.value} ${msg.timeframe || timeframe.value}（已同步 ${extraCount + 1} 个周期，主图 ${barsCount} 根）`
      : `${msg.symbol || symbol.value} ${msg.timeframe || timeframe.value}（${barsCount} 根已收盘 K 线）`
    return
  }
  if (msg.type === 'openorders:import-result' && msg.requestId) {
    const pending = pendingRequests.get(msg.requestId)
    if (!pending) return
    clearTimeout(pending.timer)
    pendingRequests.delete(msg.requestId)
    if (msg.ok) {
      pending.resolve(msg)
    } else {
      pending.reject(new Error(msg.error || '研判台导入失败'))
    }
  }
}

onMounted(() => {
  window.addEventListener('message', onMessage)
  checkStatus()
})

onActivated(() => {
  checkStatus()
})

onBeforeUnmount(() => {
  window.removeEventListener('message', onMessage)
  for (const [, pending] of pendingRequests) {
    clearTimeout(pending.timer)
  }
  pendingRequests.clear()
})
</script>

<style scoped>
.chanlun-page {
  height: 100%;
  display: flex;
  flex-direction: column;
}
.chanlun-card {
  flex: 1;
  display: flex;
  flex-direction: column;
  border: none;
  border-radius: 0;
}
.chanlun-card :deep(.el-card__body) {
  flex: 1;
  display: flex;
  flex-direction: column;
  padding: 0;
  min-height: 0;
  position: relative;
}
.chanlun-bar {
  flex-shrink: 0;
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
  padding: 8px 12px;
  border-bottom: 1px solid var(--el-border-color-lighter);
  background: var(--el-bg-color);
}
.bar-group {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}
.bar-meta {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.symbol-select {
  width: 140px;
}
.tf-select {
  width: 118px;
}
.count-select {
  width: 96px;
}
.last-imported {
  white-space: nowrap;
}
.offline-actions {
  padding: 8px 12px;
}
.chanlun-frame {
  flex: 1;
  width: 100%;
  min-height: 0;
  border: none;
  display: block;
}
.credit {
  flex-shrink: 0;
  padding: 4px 12px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
  text-align: right;
  border-top: 1px solid var(--el-border-color-extra-light);
}
@media (max-width: 768px) {
  .chanlun-bar {
    padding: 6px 8px;
  }
  .symbol-select {
    width: 115px;
  }
  .tf-select {
    width: 104px;
  }
  .count-select {
    width: 82px;
  }
}
</style>
