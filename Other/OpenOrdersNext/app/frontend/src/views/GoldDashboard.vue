<template>
  <div v-loading="loading">
    <el-card class="block">
      <template #header>
        黄金看板（MT5 日线 + FRED 宏观）
        <span class="fr">
          <SymbolSelect v-model="symbol" class="symbol-input" @change="load" />
          <el-button :loading="loading" @click="load">刷新</el-button>
        </span>
      </template>
      <el-alert
        v-if="data.error"
        :title="data.error"
        type="error"
        show-icon
        :closable="false"
      />
      <el-alert
        v-if="data.note"
        :title="data.note"
        type="warning"
        show-icon
        :closable="false"
        class="note-alert"
      />
      <el-alert
        v-if="!data.error && degradedNames.length"
        :title="`宏观数据降级：${degradedNames.join('、')} 未进入模型（FRED 拉取失败或历史不足），当前仅用 ${data.active_factor_count} 个因子计算。`"
        type="warning"
        show-icon
        :closable="false"
        class="note-alert"
      />
      <p v-if="data.generated_at" class="hint">
        生成于 {{ formatTime(data.generated_at) }}（服务端 10 分钟缓存）；模型因子
        {{ data.active_factor_count }} 个，训练样本 {{ data.train_samples }} 天。
      </p>
    </el-card>

    <template v-if="!data.error && data.price">
      <el-row :gutter="14" class="block">
        <el-col :xs="24" :md="8">
          <el-card class="full-h">
            <div class="hint">XAU/USD · 日线收盘</div>
            <div class="price">{{ fmtNum(data.price, 2) }}</div>
            <div :class="cls(data.price_change_percent)" class="pchg">
              {{ fmtSigned(data.price_change_percent) }}%
            </div>
            <div class="badges">
              <el-tag type="primary">体制 · {{ data.regime.current_regime }}（{{ data.regime.current_days }} 天）</el-tag>
              <el-tag>模型因子 {{ data.active_factor_count }} 个</el-tag>
            </div>
            <p class="hint">{{ data.regime.verdict }}</p>
          </el-card>
        </el-col>
        <el-col :xs="24" :md="16">
          <el-card class="full-h">
            <div class="hint">模型预测 · 未来 20 日收益（加性模型，SHAP 精确分解）</div>
            <div class="pred-row">
              <div>基准值 E[f(x)] <b>{{ fmtSigned(data.baseline) }}%</b></div>
              <div class="arrow">→</div>
              <div>
                预测值
                <span class="pred" :class="cls(data.prediction)">{{ fmtSigned(data.prediction) }}%</span>
              </div>
              <div class="pos">看多合计 {{ fmtSigned(data.bullish_total) }}%</div>
              <div class="neg">看空合计 {{ fmtSigned(data.bearish_total) }}%</div>
            </div>
            <p class="hint">
              岭回归只用已实现未来收益的历史训练，当前预测严格样本外；
              基准 + 全部因子贡献 = 预测值，精确相加。
            </p>
          </el-card>
        </el-col>
      </el-row>

      <div class="fgrid block">
        <el-card
          v-for="f in data.factors"
          :key="f.code"
          :class="{ off: !f.active }"
          shadow="never"
        >
          <div class="frow">
            <span>{{ f.code }}</span>
            <span>IC {{ f.ic === null || f.ic === undefined ? '—' : f.ic.toFixed(3) }}</span>
          </div>
          <div class="fname">{{ f.name }}</div>
          <div class="fz" :class="f.z === null || f.z === undefined ? '' : cls(f.z)">
            {{ f.z === null || f.z === undefined ? '—' : fmtSigned(f.z) }}
          </div>
          <div>
            {{ f.raw_text }}
            <span v-if="f.change_text" class="hint">（{{ f.change_text }}）</span>
          </div>
          <template v-if="f.percentile_52w !== null && f.percentile_52w !== undefined">
            <el-progress
              :percentage="Math.round(f.percentile_52w)"
              :show-text="false"
              :stroke-width="6"
              class="pct"
            />
            <div class="hint">52W 百分位 {{ Math.round(f.percentile_52w) }}%</div>
          </template>
          <div class="hint fnote">{{ f.note }}</div>
        </el-card>
      </div>

      <el-card class="block">
        <template #header>01 SHAP 归因 · 瀑布图</template>
        <p class="hint">贡献 = 权重 ×（当前 z − 训练均值 z），正绿看多、负红看空。</p>
        <div v-for="w in data.waterfall" :key="w.name" class="wfrow">
          <div class="wfname">{{ w.name }} <span class="hint">Z {{ fmtSigned(w.z) }}</span></div>
          <div class="wftrack">
            <div
              class="wfbar"
              :class="w.contribution >= 0 ? 'pos-bg' : 'neg-bg'"
              :style="barStyle(w.contribution, wfMax, true)"
            />
            <div class="wfzero" />
          </div>
          <div class="wfval" :class="cls(w.contribution)">{{ fmtSigned(w.contribution) }}%</div>
        </div>
      </el-card>

      <el-row :gutter="14" class="block">
        <el-col :xs="24" :md="12">
          <el-card class="full-h">
            <template #header>02 IC 追踪 · 信息系数</template>
            <template v-if="data.ic">
              <p class="hint">滚动 60 日 Spearman：合成信号对未来 5 日收益。</p>
              <div class="stat-flex">
                <div><div class="hint">IC 均值</div><b>{{ data.ic.mean_ic.toFixed(3) }}</b></div>
                <div><div class="hint">ICIR</div><b>{{ data.ic.icir.toFixed(2) }}</b></div>
                <div><div class="hint">最新 IC</div><b>{{ data.ic.latest_ic.toFixed(3) }}</b></div>
              </div>
              <svg
                v-if="icLine"
                viewBox="0 0 560 160"
                class="chart"
                preserveAspectRatio="none"
              >
                <line x1="0" :y1="icZeroY" x2="560" :y2="icZeroY" stroke="#dcdfe6" />
                <polyline :points="icLine" fill="none" stroke="#c9a227" stroke-width="2" />
              </svg>
              <div class="subhead">单因子 IC（对未来 20 日，训练段）</div>
              <div v-for="fi in data.ic.factor_ics" :key="fi.name" class="wfrow">
                <div class="wfname">{{ fi.name }}</div>
                <div class="wftrack">
                  <div
                    class="wfbar"
                    :class="fi.ic >= 0 ? 'pos-bg' : 'neg-bg'"
                    :style="barStyle(fi.ic, ficMax, true)"
                  />
                  <div class="wfzero" />
                </div>
                <div class="wfval">{{ fi.ic.toFixed(3) }}</div>
              </div>
            </template>
            <el-empty v-else description="IC 数据不足" :image-size="60" />
          </el-card>
        </el-col>
        <el-col :xs="24" :md="12">
          <el-card class="full-h">
            <template #header>03 Regime · 热力图 + 三层判定</template>
            <p class="hint">月末因子 Z：绿 = 当月贡献利多，红 = 利空。</p>
            <el-table :data="heatRows" size="small" :show-header="true" class="heat">
              <el-table-column prop="name" label="" width="110" fixed />
              <el-table-column
                v-for="(m, i) in data.heatmap.months"
                :key="m"
                :label="m"
                align="center"
              >
                <template #default="{ row }">
                  <span :style="{ background: cellBg(row.cells[i]) }" class="heatcell">
                    {{ row.cells[i].z === null || row.cells[i].z === undefined ? '—' : row.cells[i].z.toFixed(1) }}
                  </span>
                </template>
              </el-table-column>
            </el-table>
            <el-row :gutter="10" class="layer-row">
              <el-col :span="12" :xs="24">
                <div class="layer">
                  <b>L1 宏观四象限</b>
                  <div class="quad">
                    <div
                      v-for="q in ['过热', '滞胀', '复苏', '通缩']"
                      :key="q"
                      :class="{ on: data.regime.quadrant === q }"
                    >
                      {{ q }}
                    </div>
                  </div>
                  <div class="hint">{{ data.regime.quadrant_detail || '宏观序列不可用' }}</div>
                </div>
              </el-col>
              <el-col :span="12" :xs="24">
                <div class="layer">
                  <b>L2 体制切换预测（马尔可夫）</b>
                  <div
                    v-for="f in data.regime.forecast"
                    :key="f.regime"
                    class="prow"
                    :class="{ cur: f.regime === data.regime.current_regime }"
                  >
                    <span>{{ f.regime }}</span>
                    <el-progress
                      :percentage="Math.round(f.probability * 100)"
                      :show-text="false"
                      :stroke-width="8"
                    />
                    <span>{{ Math.round(f.probability * 100) }}%</span>
                  </div>
                  <div class="hint">
                    当前 {{ data.regime.current_regime }} 已持续 {{ data.regime.current_days }} 天；
                    置信度 {{ Math.round((data.regime.confidence || 0) * 100) }}%
                  </div>
                </div>
              </el-col>
            </el-row>
            <div class="layer">
              <b>L3 事件叠加</b>
              <div class="gauge">
                <div class="gmarker" :style="{ left: overlayLeft }" />
              </div>
              <div class="gauge-labels">
                <span>-2 压制</span>
                <span>Δ {{ fmtSigned(data.regime.overlay_delta) }}</span>
                <span>+2 助推</span>
              </div>
              <div class="flags">
                <el-tag
                  v-for="flag in data.regime.overlay_flags"
                  :key="flag"
                  type="danger"
                  class="flag"
                >
                  {{ flag }}
                </el-tag>
                <span v-if="!data.regime.overlay_flags.length" class="hint">无事件标记</span>
              </div>
            </div>
          </el-card>
        </el-col>
      </el-row>

      <el-row :gutter="14" class="block">
        <el-col :xs="24" :md="12">
          <el-card class="full-h">
            <template #header>04 相关性 · 矩阵 + 正交化</template>
            <template v-if="data.correlation">
              <p class="hint">近 252 日 Spearman 秩相关；|r| &gt; 0.7 红色预警。</p>
              <el-table :data="corrRows" size="small" class="corr">
                <el-table-column prop="name" label="" width="110" fixed />
                <el-table-column
                  v-for="(nm, i) in corrCodes"
                  :key="nm"
                  :label="nm"
                  align="center"
                >
                  <template #default="{ row }">
                    <span :class="{ hot: Math.abs(row.values[i]) > 0.7 && row.values[i] !== 1 }">
                      {{ row.values[i].toFixed(2) }}
                    </span>
                  </template>
                </el-table-column>
              </el-table>
              <el-alert
                v-if="data.correlation.warnings.length"
                :title="`高相关预警（重复押注）：${data.correlation.warnings.join('；')}`"
                type="warning"
                show-icon
                :closable="false"
                class="note-alert"
              />
              <p class="hint">
                正交化说明：高相关因子对存在重复押注，后者应看作前者的残差增量而非独立信号；
                岭回归已用正则化抑制共线性导致的权重失真。
              </p>
            </template>
            <el-empty v-else description="可用因子不足 2 个" :image-size="60" />
          </el-card>
        </el-col>
        <el-col :xs="24" :md="12">
          <el-card class="full-h">
            <template #header>05 净值曲线 · 样本外回测</template>
            <template v-if="data.backtest">
              <p class="hint">
                样本外 {{ data.backtest.days }} 天 · 前 60% 拟合 · 信号符号持仓 ·
                单边成本 0.03%（回测不构成投资建议）
              </p>
              <svg
                v-if="btLines"
                viewBox="0 0 560 180"
                class="chart"
                preserveAspectRatio="none"
              >
                <polyline :points="btLines.benchmark" fill="none" stroke="#909399" stroke-width="1.2" />
                <polyline :points="btLines.strategy" fill="none" stroke="#c9a227" stroke-width="2" />
              </svg>
              <div class="legend">
                <span class="gold">■ 策略</span>
                <span class="grey">■ 买入持有</span>
              </div>
              <div class="statgrid">
                <div v-for="s in btStats" :key="s.label" class="stat">
                  <div class="hint">{{ s.label }}</div>
                  <div class="sval">{{ s.value }}</div>
                </div>
              </div>
            </template>
            <el-empty v-else description="回测数据不足（样本外天数不够）" :image-size="60" />
          </el-card>
        </el-col>
      </el-row>

      <el-card>
        <p class="hint foot">
          方法说明：因子 z 为滚动标准化（完整口径 252 日，短历史 120 日）；模型为岭回归拟合
          未来 20 日收益，SHAP 为加性模型解析解（贡献 = 权重 × 与训练均值 z 的偏离）；
          体制标签由趋势（价 / MA50 / MA200）× 波动（ATR 占价比 252 日百分位 ≥ 80% 为高波动）
          生成，转移概率由标签历史的马尔可夫计数估计；回测前 60% 拟合、其后样本外按信号
          符号持仓，单边成本 0.03%，|信号| &lt; 0.05% 空仓；风险乘数：当前回撤 ≥ −3% 为
          1.0×，−3% ~ −8% 为 0.7×，更深 0.4×。日线走本机 MT5 终端，宏观序列走 FRED
          公开端点逐序列降级——FRED 不通时只剩价格类因子，结论强度同步下降。
        </p>
      </el-card>
    </template>
    <el-empty
      v-else-if="!loading && !data.error"
      description="暂无数据（MT5 终端未连接时为空）"
    />
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'

const symbol = ref('XAUUSD')
const data = ref({})
const loading = ref(false)

function fmtNum(v, d = 2) {
  return v === null || v === undefined ? '—' : Number(v).toLocaleString('en-US', {
    minimumFractionDigits: d, maximumFractionDigits: d,
  })
}
function fmtSigned(v) {
  return v === null || v === undefined ? '—' : `${v >= 0 ? '+' : ''}${Number(v).toFixed(2)}`
}
function cls(v) {
  return v === null || v === undefined ? '' : v >= 0 ? 'pos' : 'neg'
}
function formatTime(iso) {
  const d = new Date(iso)
  return Number.isNaN(d.getTime()) ? iso : d.toLocaleString('zh-CN', { hour12: false })
}
function barStyle(value, max, centered) {
  const w = Math.min(50, (Math.abs(value || 0) / (max || 1)) * 50)
  return value >= 0
    ? { left: centered ? '50%' : '0', width: `${w}%` }
    : { right: centered ? '50%' : 'auto', width: `${w}%` }
}
function cellBg(cell) {
  if (!cell || cell.z === null || cell.z === undefined) return 'transparent'
  const alpha = Math.min(0.7, (Math.abs(cell.z) / 3) * 0.62 + 0.07)
  return cell.bullish ? `rgba(22,163,74,${alpha})` : `rgba(220,38,38,${alpha})`
}
function linePoints(values, width, height) {
  if (!values || values.length < 2) return ''
  const lo = Math.min(...values)
  const hi = Math.max(...values)
  const pad = (hi - lo) * 0.08 || 1
  const l = lo - pad
  const h = hi + pad
  return values
    .map((v, i) => `${((i / (values.length - 1)) * width).toFixed(1)},${(height - ((v - l) / (h - l)) * height).toFixed(1)}`)
    .join(' ')
}

const degradedNames = computed(() =>
  (data.value.factors || []).filter((f) => !f.active).map((f) => f.name))
const wfMax = computed(() =>
  Math.max(0.01, ...(data.value.waterfall || []).map((w) => Math.abs(w.contribution || 0))))
const ficMax = computed(() =>
  Math.max(0.01, ...((data.value.ic && data.value.ic.factor_ics) || []).map((f) => Math.abs(f.ic || 0))))
const heatRows = computed(() =>
  (data.value.heatmap && data.value.heatmap.rows) || [])
const corrCodes = computed(() =>
  (data.value.factors || [])
    .filter((f) => f.active)
    .map((f) => f.code))
const corrRows = computed(() => {
  const c = data.value.correlation
  if (!c) return []
  return c.names.map((name, i) => ({ name, values: c.matrix[i] }))
})
const overlayLeft = computed(() => {
  const v = (data.value.regime && data.value.regime.overlay_delta) || 0
  return `${(((v + 2) / 4) * 100).toFixed(1)}%`
})
const icLine = computed(() => {
  const pts = (data.value.ic && data.value.ic.points) || []
  return linePoints(pts.map((p) => p.value), 560, 160)
})
const icZeroY = computed(() => {
  const pts = ((data.value.ic && data.value.ic.points) || []).map((p) => p.value)
  if (pts.length < 2) return 80
  const lo = Math.min(...pts)
  const hi = Math.max(...pts)
  const pad = (hi - lo) * 0.08 || 1
  const l = lo - pad
  const h = hi + pad
  return (160 - ((0 - l) / (h - l)) * 160).toFixed(1)
})
const btLines = computed(() => {
  const curve = (data.value.backtest && data.value.backtest.curve) || []
  if (curve.length < 2) return null
  const all = [...curve.map((p) => p.strategy), ...curve.map((p) => p.benchmark)]
  const lo = Math.min(...all)
  const hi = Math.max(...all)
  const pad = (hi - lo) * 0.06 || 1
  const l = lo - pad
  const h = hi + pad
  const pts = (key) =>
    curve
      .map((p, i) => `${((i / (curve.length - 1)) * 560).toFixed(1)},${(180 - ((p[key] - l) / (h - l)) * 180).toFixed(1)}`)
      .join(' ')
  return { strategy: pts('strategy'), benchmark: pts('benchmark') }
})
const btStats = computed(() => {
  const b = data.value.backtest
  if (!b) return []
  return [
    { label: '策略收益', value: `${fmtSigned(b.strategy_return)}%` },
    { label: '买入持有', value: `${fmtSigned(b.benchmark_return)}%` },
    { label: '超额', value: `${fmtSigned(b.strategy_return - b.benchmark_return)}%` },
    { label: 'Sharpe', value: b.sharpe.toFixed(2) },
    { label: '最大回撤', value: `${b.max_drawdown.toFixed(2)}%` },
    { label: '胜率（段）', value: `${b.win_rate.toFixed(1)}%` },
    { label: 'Calmar', value: b.calmar.toFixed(2) },
    { label: '盈亏比', value: b.profit_factor.toFixed(2) },
    { label: '交易段', value: String(b.trades) },
    { label: '当前回撤', value: `${b.current_drawdown.toFixed(2)}%` },
    { label: '风险乘数', value: `${b.risk_multiplier.toFixed(1)}×` },
    { label: '样本外天数', value: String(b.days) },
  ]
})

async function load() {
  loading.value = true
  try {
    const resp = await client.get('/api/market/gold-dashboard', {
      params: { symbol: symbol.value },
    })
    data.value = resp.data
  } catch (e) {
    data.value = {
      error:
        (e.response && e.response.data && e.response.data.detail) ||
        '黄金看板不可用（MT5 终端未连接时正常）',
    }
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.block {
  margin-bottom: 14px;
}
.full-h {
  height: 100%;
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
.hint {
  color: var(--el-text-color-secondary);
  font-size: 12.5px;
  line-height: 1.6;
  margin: 0 0 8px;
}
.note-alert {
  margin-top: 10px;
}
.price {
  font-size: 36px;
  font-weight: 800;
  color: #b8860b;
}
.pchg {
  font-size: 16px;
  font-weight: 700;
}
.pos {
  color: #16a34a;
}
.neg {
  color: #dc2626;
}
.pos-bg {
  background: #16a34a;
}
.neg-bg {
  background: #dc2626;
}
.badges {
  display: flex;
  gap: 8px;
  margin: 10px 0;
  flex-wrap: wrap;
}
.pred-row {
  display: flex;
  gap: 16px;
  align-items: baseline;
  flex-wrap: wrap;
  margin: 6px 0 10px;
  font-size: 15px;
}
.pred-row .arrow {
  font-size: 20px;
  color: var(--el-text-color-secondary);
}
.pred {
  font-size: 28px;
  font-weight: 800;
}
.fgrid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(205px, 1fr));
  gap: 10px;
}
.fgrid .off {
  opacity: 0.55;
}
.frow {
  display: flex;
  justify-content: space-between;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.fname {
  font-weight: 600;
  margin-top: 2px;
}
.fz {
  font-size: 26px;
  font-weight: 800;
}
.pct {
  margin: 8px 0 3px;
}
.fnote {
  margin-top: 4px;
}
.wfrow {
  display: grid;
  grid-template-columns: 185px 1fr 84px;
  gap: 8px;
  align-items: center;
  padding: 2.5px 0;
  font-size: 13px;
}
.wftrack {
  position: relative;
  height: 15px;
  background: var(--el-fill-color-light);
  border-radius: 3px;
}
.wfbar {
  position: absolute;
  top: 2px;
  height: 11px;
  border-radius: 2px;
}
.wfzero {
  position: absolute;
  left: 50%;
  top: 0;
  bottom: 0;
  width: 1px;
  background: var(--el-border-color);
}
.wfval {
  text-align: right;
  font-variant-numeric: tabular-nums;
}
.stat-flex {
  display: flex;
  gap: 26px;
  margin: 6px 0 10px;
  font-size: 15px;
}
.subhead {
  font-weight: 600;
  margin: 12px 0 6px;
}
.chart {
  width: 100%;
  height: 150px;
  display: block;
}
.heatcell {
  display: inline-block;
  min-width: 34px;
  padding: 1px 4px;
  border-radius: 4px;
  font-variant-numeric: tabular-nums;
}
.layer-row {
  margin-top: 10px;
}
.layer {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 8px;
  padding: 10px;
  margin-top: 10px;
}
.layer-row .layer {
  margin-top: 0;
  height: 100%;
}
.quad {
  display: grid;
  grid-template-columns: 1fr 1fr;
  gap: 4px;
  margin: 6px 0;
}
.quad div {
  text-align: center;
  padding: 6px 0;
  border-radius: 6px;
  background: var(--el-fill-color-light);
  font-size: 13px;
}
.quad div.on {
  background: #c9a227;
  color: #fff;
  font-weight: 700;
}
.prow {
  display: grid;
  grid-template-columns: 60px 1fr 42px;
  gap: 6px;
  align-items: center;
  font-size: 12.5px;
  padding: 2px 0;
}
.prow.cur {
  font-weight: 700;
}
.gauge {
  position: relative;
  height: 10px;
  border-radius: 5px;
  margin: 14px 0 4px;
  background: linear-gradient(to right, #dc2626, #e5e7eb, #16a34a);
}
.gmarker {
  position: absolute;
  top: -5px;
  width: 3px;
  height: 20px;
  background: #303133;
  border-radius: 2px;
  transform: translateX(-50%);
}
.gauge-labels {
  display: flex;
  justify-content: space-between;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.flags {
  margin-top: 6px;
}
.flag {
  margin-right: 4px;
}
.corr .hot {
  background: rgba(220, 38, 38, 0.15);
  font-weight: 700;
  padding: 1px 4px;
  border-radius: 4px;
}
.legend {
  font-size: 12px;
  margin: 4px 0 8px;
  display: flex;
  gap: 14px;
}
.legend .gold {
  color: #c9a227;
}
.legend .grey {
  color: #909399;
}
.statgrid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(100px, 1fr));
  gap: 8px;
  margin-top: 8px;
}
.stat {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 8px;
  padding: 7px 9px;
}
.sval {
  font-weight: 700;
  font-size: 15px;
}
.foot {
  margin: 0;
}
</style>
