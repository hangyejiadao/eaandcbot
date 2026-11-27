<template>
  <div>
    <el-card class="block">
      <template #header>
        多因子面板（MT5 实时）
        <span class="fr">
          <el-input v-model="symbol" class="symbol-input" @change="loadFactors" />
          <el-select v-model="tf" class="tf-select" @change="loadFactors">
            <el-option label="H1" value="H1" />
            <el-option label="H4" value="H4" />
            <el-option label="D1" value="D1" />
          </el-select>
          <el-button @click="loadFactors">刷新</el-button>
        </span>
      </template>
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
    </el-card>

    <el-card>
      <template #header>
        TradeX 看图
        <span class="fr">
          <el-tag v-if="tradex.online" type="success">服务在线</el-tag>
          <el-tag v-else type="danger">服务未启动</el-tag>
          <el-button @click="checkTradex">重新检测</el-button>
          <el-button @click="openFull">新窗口打开</el-button>
        </span>
      </template>
      <el-alert
        v-if="!tradex.online"
        type="warning"
        show-icon
        :closable="false"
        title="TradeX 尚未启动：在服务器上按 deploy/tradex/README 启动 hub（LOCAL_MT5=1，只监听本机），再刷新本页。图表数据经本站鉴权代理转发，TradeX 端口不直接对外。"
      />
      <iframe
        v-else
        src="/tradex/hub.html"
        class="tradex-frame"
        title="TradeX"
      />
      <div class="credit">Based on TradeX by Saifullah Shafin（AGPL-3.0）</div>
    </el-card>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import client from '../api/client'

const symbol = ref('XAUUSD')
const tf = ref('H4')
const factors = ref({})
const factorsError = ref('')
const tradex = reactive({ online: false })

function fmt(value) {
  return value === null || value === undefined ? '—' : `${value}%`
}

async function loadFactors() {
  factorsError.value = ''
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
  }
}

async function checkTradex() {
  try {
    const resp = await client.get('/api/tradex/status')
    tradex.online = resp.data.online
  } catch (e) {
    tradex.online = false
  }
}

function openFull() {
  window.open('/tradex/hub.html', '_blank')
}

onMounted(async () => {
  await loadFactors()
  await checkTradex()
})
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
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
.tradex-frame {
  width: 100%;
  height: calc(100vh - 340px);
  min-height: 520px;
  border: 1px solid var(--el-border-color);
  border-radius: 6px;
}
.credit {
  margin-top: 8px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
  text-align: right;
}
</style>
