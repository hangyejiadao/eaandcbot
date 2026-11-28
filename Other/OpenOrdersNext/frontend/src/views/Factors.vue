<template>
  <div>
    <el-card v-loading="loading">
      <template #header>
        多因子看板（MT5 实时）
        <span class="fr">
          <el-input v-model="symbol" class="symbol-input" @change="loadFactors" />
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
    </el-card>
  </div>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import client from '../api/client'

const symbol = ref('XAUUSD')
const tf = ref('H4')
const factors = ref({})
const factorsError = ref('')
const loading = ref(false)

function fmt(value) {
  return value === null || value === undefined ? '—' : `${value}%`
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

onMounted(loadFactors)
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
.hint {
  color: var(--el-text-color-secondary);
  font-size: 13px;
  line-height: 1.6;
  margin: 0 0 14px;
}
</style>
