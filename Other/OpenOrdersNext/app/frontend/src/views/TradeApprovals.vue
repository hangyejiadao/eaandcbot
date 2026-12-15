<template>
  <div class="approvals-page">
    <el-alert type="info" show-icon :closable="false" class="block">
      <template #title>
        后台每 20 秒扫描已启用的开仓条件规则（Pinbar / 孕线突破 / 吞没）。触发后仅推送待审批通知与跳转链接，不自动下单；
        只有你在本页点击「通过并开仓」后才会经 EA 通道下单，点「拒绝」或超时则不开仓。
      </template>
    </el-alert>

    <!-- 聚焦的审批单卡片（支持从推送链接 ?id=...&uid=... 直接打开） -->
    <el-card v-if="focused" class="block focus-card">
      <template #header>
        <div class="card-head">
          <div class="head-left">
            <span class="focus-title">
              审批单 #{{ focused.id }} · {{ focused.symbol }}（{{ focused.timeframe }}）
            </span>
            <el-tag :type="focused.direction === 'buy' ? 'success' : 'danger'" effect="dark">
              {{ focused.direction === 'buy' ? '买入（Buy）' : '卖出（Sell）' }}
            </el-tag>
            <el-tag type="warning" effect="plain">{{ focused.pattern_label }}</el-tag>
            <el-tag :type="statusTag(focused.status)">{{ statusLabel(focused.status) }}</el-tag>
          </div>
          <div class="head-actions">
            <el-button size="small" @click="copyLink(focused)">复制跳转链接</el-button>
            <el-button size="small" @click="refreshFocused">刷新</el-button>
          </div>
        </div>
      </template>

      <el-row :gutter="16">
        <el-col :span="12" :xs="24">
          <el-descriptions :column="1" border size="small" class="desc">
            <el-descriptions-item label="触发规则">{{ focused.rule_name || '—' }}</el-descriptions-item>
            <el-descriptions-item label="K 线时间">{{ focused.bar_time || '模拟测试' }}</el-descriptions-item>
            <el-descriptions-item label="触发说明">{{ focused.reason }}</el-descriptions-item>
            <el-descriptions-item label="触发时报价">
              <span v-if="focused.context && focused.context.tick">
                Bid {{ focused.context.tick.bid }} / Ask {{ focused.context.tick.ask }}
              </span>
              <span v-else>参考价 {{ focused.suggested_entry }}</span>
            </el-descriptions-item>
            <el-descriptions-item label="创建时间">{{ focused.created_at }}</el-descriptions-item>
            <el-descriptions-item label="有效期至">{{ focused.expires_at }}</el-descriptions-item>
            <el-descriptions-item label="推送结果">{{ focused.notify_status || '—' }}</el-descriptions-item>
          </el-descriptions>

          <!-- 微型 K 线形态预览 -->
          <div v-if="chartData" class="mini-chart-wrap">
            <div class="mini-chart-title">
              触发 K 线快照（最近 {{ chartData.bars.length }} 根已收盘 K 线）
            </div>
            <svg
              :viewBox="`0 0 ${chartData.width} ${chartData.height}`"
              class="mini-chart"
              preserveAspectRatio="none"
            >
              <!-- 止损 / 参考入场 / 止盈参考线 -->
              <line
                v-for="ref in chartData.refLines"
                :key="ref.label"
                :x1="0"
                :x2="chartData.width"
                :y1="ref.y"
                :y2="ref.y"
                :stroke="ref.color"
                stroke-width="1"
                stroke-dasharray="4 3"
              />
              <g v-for="c in chartData.candles" :key="c.idx">
                <line
                  :x1="c.cx"
                  :x2="c.cx"
                  :y1="c.yHigh"
                  :y2="c.yLow"
                  :stroke="c.color"
                  stroke-width="1.5"
                />
                <rect
                  :x="c.xBody"
                  :y="c.yBody"
                  :width="c.wBody"
                  :height="c.hBody"
                  :fill="c.color"
                  :opacity="c.isLast ? 1 : 0.78"
                />
              </g>
            </svg>
            <div class="mini-legend">
              <span v-for="ref in chartData.refLines" :key="ref.label" :style="{ color: ref.color }">
                {{ ref.label }}: {{ ref.price }}
              </span>
            </div>
          </div>
        </el-col>

        <el-col :span="12" :xs="24">
          <template v-if="focused.status === 'pending'">
            <div class="decision-box">
              <div class="decision-title">审批与下单参数确认</div>
              <el-form label-width="90px">
                <el-form-item label="下单手数">
                  <el-input-number v-model="decision.lot" :min="0.01" :step="0.01" :precision="2" />
                </el-form-item>
                <el-form-item label="止损价格">
                  <el-input-number v-model="decision.stop_loss" :min="0" :precision="pricePrecision" />
                </el-form-item>
                <el-form-item label="止盈价格">
                  <el-input-number v-model="decision.take_profit" :min="0" :precision="pricePrecision" />
                  <span class="hint">0 = 不设</span>
                </el-form-item>
                <el-form-item label="审批备注">
                  <el-input v-model="decision.note" placeholder="可选：记录审批依据或拒绝原因" />
                </el-form-item>
              </el-form>
              <div class="decision-actions">
                <el-button
                  type="success"
                  size="large"
                  :loading="acting"
                  @click="approveFocused"
                >
                  通过并开仓
                </el-button>
                <el-button
                  type="danger"
                  size="large"
                  plain
                  :loading="acting"
                  @click="rejectFocused"
                >
                  拒绝（不开仓）
                </el-button>
              </div>
            </div>
          </template>

          <template v-else>
            <el-descriptions :column="1" border size="small" class="desc">
              <el-descriptions-item label="审批状态">
                <el-tag :type="statusTag(focused.status)">{{ statusLabel(focused.status) }}</el-tag>
              </el-descriptions-item>
              <el-descriptions-item label="裁决时间">{{ focused.decided_at || '—' }}</el-descriptions-item>
              <el-descriptions-item label="操作人">{{ focused.decided_by || '—' }}</el-descriptions-item>
              <el-descriptions-item label="审批备注">{{ focused.decision_note || '—' }}</el-descriptions-item>
              <el-descriptions-item v-if="focused.executed_lot" label="执行参数">
                {{ focused.executed_lot }} 手 / SL {{ focused.executed_sl }} / TP {{ focused.executed_tp || '不设' }}
              </el-descriptions-item>
              <el-descriptions-item v-if="focused.trade_order_record_id" label="订单记录编号">
                #{{ focused.trade_order_record_id }}
              </el-descriptions-item>
              <el-descriptions-item v-if="focused.ea_request" label="EA 请求">
                <code>{{ focused.ea_request }}</code>
              </el-descriptions-item>
              <el-descriptions-item v-if="focused.ea_response" label="EA 应答">
                <code>{{ focused.ea_response }}</code>
              </el-descriptions-item>
              <el-descriptions-item v-if="focused.error" label="错误信息">
                <span class="danger">{{ focused.error }}</span>
              </el-descriptions-item>
            </el-descriptions>
          </template>
        </el-col>
      </el-row>
    </el-card>

    <el-tabs v-model="activeTab" class="block">
      <!-- 审批列表 -->
      <el-tab-pane label="审批记录" name="approvals">
        <el-card>
          <template #header>
            <div class="card-head">
              <div class="head-left">
                <span>审批台账</span>
                <el-radio-group v-model="statusFilter" size="small" @change="loadApprovals">
                  <el-radio-button value="">全部</el-radio-button>
                  <el-radio-button value="pending">待审批</el-radio-button>
                  <el-radio-button value="approved">已开仓</el-radio-button>
                  <el-radio-button value="rejected">已拒绝</el-radio-button>
                  <el-radio-button value="expired">已过期</el-radio-button>
                  <el-radio-button value="failed">失败</el-radio-button>
                </el-radio-group>
              </div>
              <div class="head-actions">
                <el-button size="small" type="warning" plain @click="simulateDialog = true">
                  模拟触发测试推送
                </el-button>
                <el-button size="small" :loading="loadingList" @click="loadApprovals">刷新</el-button>
              </div>
            </div>
          </template>
          <el-table
            :data="approvals"
            stripe
            empty-text="暂无审批记录"
            @row-click="selectApproval"
          >
            <el-table-column prop="id" label="#" width="65" />
            <el-table-column label="状态" width="105">
              <template #default="{ row }">
                <el-tag :type="statusTag(row.status)" size="small">{{ statusLabel(row.status) }}</el-tag>
              </template>
            </el-table-column>
            <el-table-column label="品种 / 周期" width="120">
              <template #default="{ row }">{{ row.symbol }} · {{ row.timeframe }}</template>
            </el-table-column>
            <el-table-column label="方向" width="80">
              <template #default="{ row }">
                <el-tag :type="row.direction === 'buy' ? 'success' : 'danger'" size="small">
                  {{ row.direction === 'buy' ? '买入' : '卖出' }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column prop="pattern_label" label="触发条件" width="150" />
            <el-table-column label="建议参数" width="210">
              <template #default="{ row }">
                {{ row.lot }}手 · 价{{ row.suggested_entry }} · SL {{ row.stop_loss }} · TP {{ row.take_profit || '无' }}
              </template>
            </el-table-column>
            <el-table-column prop="created_at" label="触发时间" width="160" />
            <el-table-column prop="expires_at" label="有效期至" width="160" />
            <el-table-column label="操作" width="150" fixed="right">
              <template #default="{ row }">
                <el-button text type="primary" @click.stop="selectApproval(row)">
                  {{ row.status === 'pending' ? '去审批' : '查看' }}
                </el-button>
                <el-button text @click.stop="copyLink(row)">复制链接</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-card>
      </el-tab-pane>

      <!-- 触发条件规则 -->
      <el-tab-pane label="开仓条件规则" name="rules">
        <el-card class="block">
          <template #header>
            <div class="card-head">
              <span>触发条件监控规则</span>
              <div class="head-actions">
                <el-button type="primary" size="small" @click="openRuleDialog()">新增规则</el-button>
                <el-button size="small" @click="loadRules">刷新</el-button>
              </div>
            </div>
          </template>
          <el-table :data="rules" stripe empty-text="暂无条件规则，点击右上角「新增规则」">
            <el-table-column prop="name" label="名称" min-width="160" />
            <el-table-column label="品种 / 周期" width="110">
              <template #default="{ row }">{{ row.symbol }} · {{ row.timeframe }}</template>
            </el-table-column>
            <el-table-column label="条件" min-width="190">
              <template #default="{ row }">
                <el-tag
                  v-for="p in row.patterns"
                  :key="p"
                  size="small"
                  class="tag"
                >
                  {{ patternName(p) }}
                </el-tag>
              </template>
            </el-table-column>
            <el-table-column label="方向 / 趋势" width="130">
              <template #default="{ row }">
                {{ dirLabel(row.direction_filter) }} / {{ row.trend_filter === 'ma200' ? '顺MA200' : '不限' }}
              </template>
            </el-table-column>
            <el-table-column label="手数 / 止损 / 止盈" width="180">
              <template #default="{ row }">
                {{ row.lot }}手 · {{ slModeLabel(row.sl_mode) }} · {{ tpModeLabel(row.tp_mode, row.tp_value) }}
              </template>
            </el-table-column>
            <el-table-column label="推送" width="110">
              <template #default="{ row }">
                <span v-if="row.notify_weixin">微信 </span>
                <span v-if="row.notify_email">邮件</span>
                <span v-if="!row.notify_weixin && !row.notify_email">无</span>
              </template>
            </el-table-column>
            <el-table-column label="启用" width="75">
              <template #default="{ row }">
                <el-switch :model-value="row.enabled" @change="(v) => toggleRule(row, v)" />
              </template>
            </el-table-column>
            <el-table-column label="最近检查" width="165">
              <template #default="{ row }">
                <div>{{ row.last_checked_at || '—' }}</div>
                <div v-if="row.last_error" class="sub danger">{{ row.last_error }}</div>
              </template>
            </el-table-column>
            <el-table-column label="操作" width="210" fixed="right">
              <template #default="{ row }">
                <el-button text type="primary" @click="scanRuleNow(row)">立即扫描</el-button>
                <el-button text @click="openRuleDialog(row)">编辑</el-button>
                <el-button text type="danger" @click="deleteRule(row)">删除</el-button>
              </template>
            </el-table-column>
          </el-table>
        </el-card>

        <el-card>
          <template #header>推送跳转链接配置</template>
          <el-form inline>
            <el-form-item label="站点访问基地址">
              <el-input
                v-model="publicBaseUrl"
                placeholder="例如 http://47.93.34.219:8899 或 https://your-domain.com"
                class="url-input"
              />
            </el-form-item>
            <el-form-item>
              <el-button @click="fillCurrentOrigin">使用当前浏览器地址</el-button>
              <el-button type="primary" @click="saveSettings">保存</el-button>
            </el-form-item>
          </el-form>
          <div class="hint">
            微信/邮件推送中附带的跳转链接将使用此基地址拼接 <code>/approvals?id=...&amp;uid=...</code>；
            当前生效：<code>{{ effectiveBaseUrl }}</code>
          </div>
        </el-card>
      </el-tab-pane>
    </el-tabs>

    <!-- 新增/编辑规则弹窗 -->
    <el-dialog v-model="ruleDialog" :title="ruleForm.id ? '编辑条件规则' : '新增条件规则'" width="600px">
      <el-form label-width="110px">
        <el-form-item label="规则名称">
          <el-input v-model="ruleForm.name" placeholder="留空自动生成，如 XAUUSD H1" />
        </el-form-item>
        <el-form-item label="品种">
          <el-input v-model="ruleForm.symbol" />
        </el-form-item>
        <el-form-item label="K 线周期">
          <el-select v-model="ruleForm.timeframe">
            <el-option v-for="tf in TIMEFRAMES" :key="tf" :label="tf" :value="tf" />
          </el-select>
        </el-form-item>
        <el-form-item label="触发形态">
          <el-checkbox-group v-model="ruleForm.patterns">
            <el-checkbox value="pinbar">Pinbar（锤子线/流星线）</el-checkbox>
            <el-checkbox value="inside_breakout">孕线突破</el-checkbox>
            <el-checkbox value="engulfing">吞没形态</el-checkbox>
          </el-checkbox-group>
        </el-form-item>
        <el-form-item label="方向过滤">
          <el-radio-group v-model="ruleForm.direction_filter">
            <el-radio-button value="both">双向</el-radio-button>
            <el-radio-button value="buy">仅做多</el-radio-button>
            <el-radio-button value="sell">仅做空</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="趋势过滤">
          <el-radio-group v-model="ruleForm.trend_filter">
            <el-radio-button value="none">不限制</el-radio-button>
            <el-radio-button value="ma200">顺 MA200 趋势</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="建议手数">
          <el-input-number v-model="ruleForm.lot" :min="0.01" :step="0.01" :precision="2" />
        </el-form-item>
        <el-form-item label="止损计算">
          <el-select v-model="ruleForm.sl_mode" class="w160">
            <el-option label="形态极值 + 缓冲" value="pattern" />
            <el-option label="ATR14 倍数" value="atr" />
            <el-option label="固定价格距离" value="fixed" />
          </el-select>
          <el-input-number v-model="ruleForm.sl_value" :min="0" :step="0.5" :precision="2" class="ml8" />
          <span class="hint ml8">
            {{ ruleForm.sl_mode === 'pattern' ? '缓冲(0=自动)' : ruleForm.sl_mode === 'atr' ? 'ATR 倍数(0=1.5x)' : '价格距离' }}
          </span>
        </el-form-item>
        <el-form-item label="止盈计算">
          <el-select v-model="ruleForm.tp_mode" class="w160">
            <el-option label="按盈亏比 (R)" value="rr" />
            <el-option label="固定价格距离" value="fixed" />
            <el-option label="不设止盈" value="none" />
          </el-select>
          <el-input-number
            v-if="ruleForm.tp_mode !== 'none'"
            v-model="ruleForm.tp_value"
            :min="0.1"
            :step="0.5"
            :precision="2"
            class="ml8"
          />
        </el-form-item>
        <el-form-item label="审批有效期">
          <el-input-number v-model="ruleForm.expire_minutes" :min="1" :max="1440" />
          <span class="hint ml8">分钟（超时未审批自动作废）</span>
        </el-form-item>
        <el-form-item label="推送通道">
          <el-checkbox v-model="ruleForm.notify_weixin">微信推送</el-checkbox>
          <el-checkbox v-model="ruleForm.notify_email">邮件推送</el-checkbox>
        </el-form-item>
        <el-form-item label="启用状态">
          <el-switch v-model="ruleForm.enabled" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="ruleDialog = false">取消</el-button>
        <el-button type="primary" :loading="savingRule" @click="saveRule">保存</el-button>
      </template>
    </el-dialog>

    <!-- 模拟触发弹窗 -->
    <el-dialog v-model="simulateDialog" title="模拟触发开仓审批（测试推送与跳转链接）" width="460px">
      <el-form label-width="95px">
        <el-form-item label="品种">
          <el-input v-model="simForm.symbol" />
        </el-form-item>
        <el-form-item label="周期">
          <el-select v-model="simForm.timeframe">
            <el-option v-for="tf in TIMEFRAMES" :key="tf" :label="tf" :value="tf" />
          </el-select>
        </el-form-item>
        <el-form-item label="形态">
          <el-select v-model="simForm.pattern">
            <el-option label="Pinbar" value="pinbar" />
            <el-option label="孕线突破" value="inside_breakout" />
            <el-option label="吞没" value="engulfing" />
          </el-select>
        </el-form-item>
        <el-form-item label="方向">
          <el-radio-group v-model="simForm.direction">
            <el-radio-button value="buy">买入</el-radio-button>
            <el-radio-button value="sell">卖出</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="手数">
          <el-input-number v-model="simForm.lot" :min="0.01" :step="0.01" :precision="2" />
        </el-form-item>
        <el-form-item label="推送通道">
          <el-checkbox v-model="simForm.notify_weixin">微信</el-checkbox>
          <el-checkbox v-model="simForm.notify_email">邮件</el-checkbox>
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="simulateDialog = false">取消</el-button>
        <el-button type="primary" :loading="simulating" @click="runSimulate">立即生成并推送</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import { copyText } from '../utils/clipboard'

const TIMEFRAMES = ['M5', 'M15', 'M30', 'H1', 'H4', 'D1']
const PATTERN_LABELS = {
  pinbar: 'Pinbar',
  inside_breakout: '孕线突破',
  engulfing: '吞没',
}

const route = useRoute()
const router = useRouter()

const activeTab = ref('approvals')
const statusFilter = ref('')
const approvals = ref([])
const rules = ref([])
const focused = ref(null)
const loadingList = ref(false)
const acting = ref(false)
const publicBaseUrl = ref('')
const effectiveBaseUrl = ref('')

const decision = reactive({
  lot: 0.01,
  stop_loss: 0,
  take_profit: 0,
  note: '',
})

const ruleDialog = ref(false)
const savingRule = ref(false)
const ruleForm = reactive({
  id: null,
  name: '',
  symbol: 'XAUUSD',
  timeframe: 'H1',
  patterns: ['pinbar', 'inside_breakout', 'engulfing'],
  direction_filter: 'both',
  trend_filter: 'none',
  lot: 0.01,
  sl_mode: 'pattern',
  sl_value: 0,
  tp_mode: 'rr',
  tp_value: 2.0,
  expire_minutes: 60,
  notify_weixin: true,
  notify_email: true,
  enabled: true,
})

const simulateDialog = ref(false)
const simulating = ref(false)
const simForm = reactive({
  symbol: 'XAUUSD',
  timeframe: 'H1',
  pattern: 'pinbar',
  direction: 'buy',
  lot: 0.01,
  notify_weixin: true,
  notify_email: true,
})

function errText(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

function patternName(p) {
  return PATTERN_LABELS[p] || p
}

function dirLabel(d) {
  return d === 'buy' ? '仅做多' : d === 'sell' ? '仅做空' : '双向'
}

function slModeLabel(mode) {
  return mode === 'fixed' ? '固定止损' : mode === 'atr' ? 'ATR止损' : '形态止损'
}

function tpModeLabel(mode, val) {
  if (mode === 'none') return '不设止盈'
  if (mode === 'fixed') return `固定TP ${val}`
  return `${val}R`
}

function statusLabel(s) {
  return {
    pending: '待审批',
    executing: '下单中',
    approved: '已通过并开仓',
    rejected: '已拒绝',
    expired: '已过期',
    failed: '下单失败',
  }[s] || s
}

function statusTag(s) {
  return {
    pending: 'warning',
    executing: 'primary',
    approved: 'success',
    rejected: 'info',
    expired: 'info',
    failed: 'danger',
  }[s] || 'info'
}

const pricePrecision = computed(() => {
  const d = focused.value && focused.value.context && focused.value.context.digits
  return typeof d === 'number' && d >= 0 && d <= 6 ? d : 2
})

const chartData = computed(() => {
  const item = focused.value
  const bars = item && item.context && Array.isArray(item.context.recent_bars)
    ? item.context.recent_bars
    : []
  if (!bars.length) return null
  const width = 420
  const height = 160
  const prices = []
  bars.forEach((b) => {
    prices.push(Number(b.high), Number(b.low))
  })
  const entry = Number(item.suggested_entry || 0)
  const sl = Number(item.stop_loss || 0)
  const tp = Number(item.take_profit || 0)
  if (entry > 0) prices.push(entry)
  if (sl > 0) prices.push(sl)
  if (tp > 0) prices.push(tp)

  let minP = Math.min(...prices)
  let maxP = Math.max(...prices)
  const pad = Math.max((maxP - minP) * 0.1, 0.01)
  minP -= pad
  maxP += pad
  const span = maxP - minP || 1
  const toY = (p) => ((maxP - p) / span) * (height - 16) + 8

  const step = width / Math.max(bars.length, 1)
  const bw = Math.max(6, Math.min(18, step * 0.58))
  const candles = bars.map((b, idx) => {
    const o = Number(b.open)
    const c = Number(b.close)
    const h = Number(b.high)
    const l = Number(b.low)
    const up = c >= o
    const cx = idx * step + step / 2
    const yO = toY(o)
    const yC = toY(c)
    return {
      idx,
      cx,
      yHigh: toY(h),
      yLow: toY(l),
      xBody: cx - bw / 2,
      yBody: Math.min(yO, yC),
      wBody: bw,
      hBody: Math.max(2, Math.abs(yO - yC)),
      color: up ? '#26a69a' : '#ef5350',
      isLast: idx === bars.length - 1,
    }
  })

  const refLines = []
  if (entry > 0) refLines.push({ label: '参考价', price: entry, y: toY(entry), color: '#409eff' })
  if (sl > 0) refLines.push({ label: '止损', price: sl, y: toY(sl), color: '#f56c6c' })
  if (tp > 0) refLines.push({ label: '止盈', price: tp, y: toY(tp), color: '#67c23a' })

  return { width, height, bars, candles, refLines }
})

function syncDecisionFromFocused() {
  if (!focused.value) return
  decision.lot = Number(focused.value.lot || 0.01)
  decision.stop_loss = Number(focused.value.stop_loss || 0)
  decision.take_profit = Number(focused.value.take_profit || 0)
  decision.note = ''
}

function buildUrlFor(item) {
  const base = (effectiveBaseUrl.value || window.location.origin).replace(/\/+$/, '')
  return `${base}/approvals?id=${item.id}&uid=${item.approval_uid}`
}

async function copyLink(item) {
  const ok = await copyText(buildUrlFor(item))
  if (ok) ElMessage.success('跳转链接已复制')
  else ElMessage.warning('复制失败，请手动复制地址栏链接')
}

async function loadSettings() {
  const resp = await client.get('/api/trade-approvals/settings')
  publicBaseUrl.value = resp.data.public_base_url || ''
  effectiveBaseUrl.value = resp.data.effective_base_url || window.location.origin
}

function fillCurrentOrigin() {
  publicBaseUrl.value = window.location.origin
}

async function saveSettings() {
  try {
    const resp = await client.put('/api/trade-approvals/settings', {
      public_base_url: publicBaseUrl.value,
    })
    publicBaseUrl.value = resp.data.public_base_url || ''
    effectiveBaseUrl.value = resp.data.effective_base_url || window.location.origin
    ElMessage.success('推送链接地址已保存')
  } catch (e) {
    ElMessage.error(errText(e, '保存失败'))
  }
}

async function loadApprovals() {
  loadingList.value = true
  try {
    const resp = await client.get('/api/trade-approvals', {
      params: { status: statusFilter.value, limit: 100 },
    })
    approvals.value = Array.isArray(resp.data) ? resp.data : []
    if (!route.query.id && !focused.value && approvals.value.length) {
      const firstPending = approvals.value.find((x) => x.status === 'pending')
      focused.value = firstPending || approvals.value[0]
      syncDecisionFromFocused()
    }
  } finally {
    loadingList.value = false
  }
}

async function loadFocusedFromQuery() {
  const rawId = route.query.id
  if (!rawId) return
  try {
    const resp = await client.get(`/api/trade-approvals/${rawId}`, {
      params: { uid: route.query.uid || '' },
    })
    focused.value = resp.data
    syncDecisionFromFocused()
  } catch (e) {
    ElMessage.error(errText(e, '未能加载指定的审批单'))
  }
}

async function refreshFocused() {
  if (!focused.value) return
  const resp = await client.get(`/api/trade-approvals/${focused.value.id}`)
  focused.value = resp.data
  syncDecisionFromFocused()
  await loadApprovals()
}

function selectApproval(row) {
  focused.value = row
  syncDecisionFromFocused()
  router.replace({ path: '/approvals', query: { id: row.id, uid: row.approval_uid } })
}

async function approveFocused() {
  if (!focused.value) return
  const item = focused.value
  const dirText = item.direction === 'buy' ? '买入（Buy）' : '卖出（Sell）'
  await ElMessageBox.confirm(
    `确认审批通过并立即下单？\n${item.symbol} ${dirText} ${decision.lot} 手，止损 ${decision.stop_loss}，止盈 ${decision.take_profit || '不设'}`,
    '确认审批开仓',
    { type: 'warning', confirmButtonText: '确认开仓', cancelButtonText: '取消' },
  )
  acting.value = true
  try {
    const resp = await client.post(`/api/trade-approvals/${item.id}/approve`, {
      lot: decision.lot,
      stop_loss: decision.stop_loss,
      take_profit: decision.take_profit,
      note: decision.note,
    })
    focused.value = resp.data
    if (resp.data.status === 'approved') {
      ElMessage.success('审批通过，已提交开仓')
    } else {
      ElMessage.error(resp.data.error || '下单执行未成功，请核对详细信息')
    }
    await loadApprovals()
  } catch (e) {
    ElMessage.error(errText(e, '审批下单失败'))
    await loadApprovals()
  } finally {
    acting.value = false
  }
}

async function rejectFocused() {
  if (!focused.value) return
  const item = focused.value
  await ElMessageBox.confirm(
    `确认拒绝审批单 #${item.id}（${item.symbol} ${item.pattern_label}）？拒绝后不会开仓。`,
    '确认拒绝',
    { type: 'info', confirmButtonText: '确认拒绝', cancelButtonText: '取消' },
  )
  acting.value = true
  try {
    const resp = await client.post(`/api/trade-approvals/${item.id}/reject`, {
      note: decision.note,
    })
    focused.value = resp.data
    ElMessage.success('已拒绝该开仓信号')
    await loadApprovals()
  } catch (e) {
    ElMessage.error(errText(e, '拒绝失败'))
  } finally {
    acting.value = false
  }
}

async function loadRules() {
  const resp = await client.get('/api/trade-approvals/rules')
  rules.value = Array.isArray(resp.data) ? resp.data : []
}

function openRuleDialog(row = null) {
  if (row) {
    Object.assign(ruleForm, {
      id: row.id,
      name: row.name,
      symbol: row.symbol,
      timeframe: row.timeframe,
      patterns: [...(row.patterns || [])],
      direction_filter: row.direction_filter || 'both',
      trend_filter: row.trend_filter || 'none',
      lot: Number(row.lot || 0.01),
      sl_mode: row.sl_mode || 'pattern',
      sl_value: Number(row.sl_value || 0),
      tp_mode: row.tp_mode || 'rr',
      tp_value: Number(row.tp_value || 2.0),
      expire_minutes: Number(row.expire_minutes || 60),
      notify_weixin: !!row.notify_weixin,
      notify_email: !!row.notify_email,
      enabled: !!row.enabled,
    })
  } else {
    Object.assign(ruleForm, {
      id: null,
      name: '',
      symbol: 'XAUUSD',
      timeframe: 'H1',
      patterns: ['pinbar', 'inside_breakout', 'engulfing'],
      direction_filter: 'both',
      trend_filter: 'none',
      lot: 0.01,
      sl_mode: 'pattern',
      sl_value: 0,
      tp_mode: 'rr',
      tp_value: 2.0,
      expire_minutes: 60,
      notify_weixin: true,
      notify_email: true,
      enabled: true,
    })
  }
  ruleDialog.value = true
}

async function saveRule() {
  savingRule.value = true
  try {
    const payload = { ...ruleForm }
    delete payload.id
    if (ruleForm.id) {
      await client.put(`/api/trade-approvals/rules/${ruleForm.id}`, payload)
      ElMessage.success('规则已更新')
    } else {
      await client.post('/api/trade-approvals/rules', payload)
      ElMessage.success('规则已创建')
    }
    ruleDialog.value = false
    await loadRules()
  } catch (e) {
    ElMessage.error(errText(e, '保存规则失败'))
  } finally {
    savingRule.value = false
  }
}

async function toggleRule(row, enabled) {
  try {
    await client.put(`/api/trade-approvals/rules/${row.id}`, { enabled })
    await loadRules()
  } catch (e) {
    ElMessage.error(errText(e, '切换状态失败'))
  }
}

async function deleteRule(row) {
  await ElMessageBox.confirm(`删除规则「${row.name}」？`, '确认', { type: 'warning' })
  await client.delete(`/api/trade-approvals/rules/${row.id}`)
  ElMessage.success('已删除')
  await loadRules()
}

async function scanRuleNow(row) {
  try {
    const resp = await client.post(`/api/trade-approvals/rules/${row.id}/scan`)
    const created = (resp.data && resp.data.created) || []
    if (created.length) {
      ElMessage.success(`扫描命中 ${created.length} 个形态并已推送审批`)
      focused.value = created[0]
      syncDecisionFromFocused()
      activeTab.value = 'approvals'
      await loadApprovals()
    } else {
      ElMessage.info(resp.data.note || '当前最新已收盘 K 线未触发条件')
    }
    await loadRules()
  } catch (e) {
    ElMessage.error(errText(e, '扫描失败'))
  }
}

async function runSimulate() {
  simulating.value = true
  try {
    const resp = await client.post('/api/trade-approvals/simulate', { ...simForm })
    simulateDialog.value = false
    focused.value = resp.data
    syncDecisionFromFocused()
    ElMessage.success(`已生成模拟审批单 #${resp.data.id}（${resp.data.notify_status}）`)
    await loadApprovals()
  } catch (e) {
    ElMessage.error(errText(e, '模拟触发失败'))
  } finally {
    simulating.value = false
  }
}

watch(
  () => [route.query.id, route.query.uid],
  () => {
    if (route.query.id) loadFocusedFromQuery()
  },
)

onMounted(async () => {
  await loadSettings()
  await Promise.all([loadRules(), loadApprovals(), loadFocusedFromQuery()])
})
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
}
.head-left {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}
.head-actions {
  display: flex;
  align-items: center;
  gap: 8px;
}
.focus-card {
  border-color: var(--el-color-primary-light-5);
}
.focus-title {
  font-weight: 600;
  font-size: 15px;
}
.desc {
  margin-bottom: 12px;
}
.mini-chart-wrap {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  padding: 10px 12px;
  background: #fafafa;
}
.mini-chart-title {
  font-size: 12px;
  color: var(--el-text-color-secondary);
  margin-bottom: 6px;
}
.mini-chart {
  width: 100%;
  height: 160px;
  display: block;
}
.mini-legend {
  display: flex;
  gap: 14px;
  flex-wrap: wrap;
  margin-top: 6px;
  font-size: 12px;
}
.decision-box {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  padding: 14px;
  background: #fcfcfd;
}
.decision-title {
  font-weight: 600;
  margin-bottom: 12px;
}
.decision-actions {
  display: flex;
  gap: 12px;
  flex-wrap: wrap;
  margin-top: 8px;
}
.tag {
  margin-right: 4px;
}
.sub {
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.danger {
  color: var(--el-color-danger);
}
.hint {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
.ml8 {
  margin-left: 8px;
}
.w160 {
  width: 160px;
}
.url-input {
  width: 360px;
  max-width: 100%;
}
</style>
