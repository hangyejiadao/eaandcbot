<template>
  <div v-loading="loading">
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
      <div class="matrix-wrap">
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
      </div>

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
  </div>
</template>

<script setup>
import { computed } from 'vue'

// 指标分析展示组件：指标分析页与开仓页弹出框共用同一份界面，
// 数据由父组件拉取 /api/market/indicator-analysis 后传入。
const props = defineProps({
  data: { type: Object, default: () => ({}) },
  errorText: { type: String, default: '' },
  loading: { type: Boolean, default: false },
})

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

const timeframes = computed(
  () => props.data.timeframes || ['M30', 'H1', 'H4', 'D1'],
)
const matrixRows = computed(() => INDICATOR_ROWS)

function dirText(d) {
  return { bullish: '多', bearish: '空', neutral: '中性' }[d] || '—'
}

function dirType(d) {
  return { bullish: 'success', bearish: 'danger', neutral: 'info' }[d] || 'info'
}

function periodOf(tfName) {
  return (props.data.periods || {})[tfName] || null
}

function cellOf(key, tfName) {
  const period = periodOf(tfName)
  if (!period || !period.indicators) return null
  return period.indicators.find((e) => e.key === key) || null
}
</script>

<style scoped>
.hint {
  color: var(--el-text-color-secondary);
  font-size: 13px;
  line-height: 1.6;
  margin: 0 0 14px;
}
.matrix-wrap {
  overflow-x: auto;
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
