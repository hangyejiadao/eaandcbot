<template>
  <div>
    <div class="toolbar">
      <el-button type="primary" @click="loadList">刷新列表</el-button>
      <SymbolSelect v-model="newSymbol" placeholder="新品种，如 XAUUSD" class="symbol" />
      <el-button @click="createNew">新建配置</el-button>
    </div>

    <el-card>
      <template #header>已保存配置</template>
      <el-table :data="list" stripe empty-text="暂无配置" @row-click="open">
        <el-table-column prop="symbol" label="品种" width="140" />
        <el-table-column label="策略名称" min-width="240">
          <template #default="{ row }">
            <div v-if="row.strategies && row.strategies.length" class="strategy-tags">
              <el-tag
                v-for="(s, idx) in row.strategies"
                :key="idx"
                :type="isRowActive(row) ? 'success' : 'info'"
                size="small"
              >
                {{ s.name }}
              </el-tag>
            </div>
            <div v-else-if="row.strategy_names && row.strategy_names.length" class="strategy-tags">
              <el-tag
                v-for="(name, idx) in row.strategy_names"
                :key="idx"
                size="small"
              >
                {{ name }}
              </el-tag>
            </div>
            <span v-else class="empty-text">暂无策略</span>
          </template>
        </el-table-column>
        <el-table-column label="是否启动" width="160">
          <template #default="{ row }">
            <div class="switch-cell" @click.stop>
              <el-switch
                :model-value="isRowActive(row)"
                :loading="togglingSymbol === row.symbol"
                :disabled="!hasStrategies(row)"
                inline-prompt
                active-text="启动"
                inactive-text="停止"
                @change="(val) => toggleEnabled(row, val)"
              />
              <el-button
                v-if="pushFailedSymbols[row.symbol]"
                link
                type="warning"
                size="small"
                :loading="pushingSymbol === row.symbol"
                @click.stop="pushToEa(row.symbol)"
              >
                重试推送
              </el-button>
            </div>
          </template>
        </el-table-column>
        <el-table-column prop="updated_at" label="更新时间" width="220" />
        <el-table-column label="操作" width="210">
          <template #default="{ row }">
            <div class="row-actions" @click.stop>
              <el-button link type="primary" @click="open(row)">
                编辑
              </el-button>
              <el-button link @click="exportConfig(row.symbol)">
                导出 JSON
              </el-button>
              <el-button link type="danger" @click="remove(row.symbol)">
                删除
              </el-button>
            </div>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog
      v-model="configDialog"
      width="940px"
      top="5vh"
      :close-on-click-modal="false"
    >
      <template #header>
        <div class="config-dialog-header">
          <span class="config-dialog-title">{{ current }} 的配置</span>
          <div class="config-dialog-actions">
            <el-radio-group v-model="mode" size="small" @change="switchMode">
              <el-radio-button value="structured">结构化编辑</el-radio-button>
              <el-radio-button value="json">JSON 高级模式</el-radio-button>
            </el-radio-group>
            <el-button size="small" @click="exportConfig()">导出 JSON</el-button>
            <el-upload
              class="import-upload"
              :show-file-list="false"
              :before-upload="importConfig"
              accept="application/json"
            >
              <el-button size="small">导入 JSON</el-button>
            </el-upload>
          </div>
        </div>
      </template>

      <div class="config-dialog-body">
        <template v-if="mode === 'structured'">
          <el-form label-width="120px" class="global-form">
            <el-form-item label="止损点数">
              <el-input-number v-model="payload.StopLossPoint" :min="0" />
            </el-form-item>
            <el-form-item label="止盈点数">
              <el-input-number v-model="payload.ProfitPoint" :min="0" />
            </el-form-item>
            <el-form-item label="仓位模式">
              <el-radio-group v-model="positionMode">
                <el-radio-button value="percentage">按余额百分比</el-radio-button>
                <el-radio-button value="fixed">固定手数</el-radio-button>
              </el-radio-group>
            </el-form-item>
            <el-form-item v-if="positionMode === 'fixed'" label="固定手数">
              <el-input-number
                v-model="payload.PositionSet.FixedPositionValue"
                :min="0"
                :step="0.01"
              />
            </el-form-item>
            <el-form-item v-else label="风险百分比(%)">
              <el-input-number
                v-model="payload.PositionSet.PercentageValue"
                :min="0"
                :max="100"
              />
            </el-form-item>
            <el-form-item label="逆势加仓">
              <div class="martingale-row">
                <el-switch v-model="payload.AddPositionAgainstTrend.IsActive" />
                <span class="inline-label">启动点数</span>
                <el-input-number
                  v-model="payload.AddPositionAgainstTrend.StartPoint"
                  :min="0"
                />
                <span class="inline-label">间隔点数</span>
                <el-input-number
                  v-model="payload.AddPositionAgainstTrend.AddPositionInterval"
                  :min="0"
                />
                <span class="inline-label">最多次数</span>
                <el-input-number
                  v-model="payload.AddPositionAgainstTrend.MaxAddPositionCount"
                  :min="0"
                />
              </div>
            </el-form-item>
          </el-form>

          <div class="strategies-head">
            <span>策略（{{ payload.Strategies.length }}）</span>
            <el-button size="small" type="primary" @click="addStrategy">
              新增策略
            </el-button>
          </div>
          <el-table :data="payload.Strategies" stripe empty-text="暂无策略">
            <el-table-column prop="StrategyName" label="名称" min-width="160" />
            <el-table-column label="方向" width="110">
              <template #default="{ row }">
                {{ row.OrderType === 2 ? '做空 (Sell)' : '做多 (Buy)' }}
              </template>
            </el-table-column>
            <el-table-column label="条件数" width="90">
              <template #default="{ row }">{{ conditionCount(row) }}</template>
            </el-table-column>
            <el-table-column label="操作" width="140">
              <template #default="{ row, $index }">
                <el-button text type="primary" @click="editStrategy($index)">编辑</el-button>
                <el-button text type="danger" @click="removeStrategy($index)">
                  删除
                </el-button>
              </template>
            </el-table-column>
          </el-table>
        </template>

        <el-input
          v-else
          v-model="editor"
          type="textarea"
          :rows="22"
          class="editor"
        />
      </div>

      <template #footer>
        <el-button @click="configDialog = false">取消</el-button>
        <el-button type="primary" :loading="saving" @click="save">
          保存
        </el-button>
      </template>
    </el-dialog>

    <el-dialog
      v-model="strategyDialog"
      title="编辑策略"
      width="820px"
      top="6vh"
      append-to-body
      :close-on-click-modal="false"
    >
      <div class="strategy-dialog-body">
      <el-form v-if="draft" label-width="110px">
        <el-form-item label="策略名称">
          <el-input v-model="draft.StrategyName" />
        </el-form-item>
        <el-form-item label="方向">
          <el-radio-group v-model="draft.OrderType">
            <el-radio-button :value="1">做多 (Buy)</el-radio-button>
            <el-radio-button :value="2">做空 (Sell)</el-radio-button>
          </el-radio-group>
        </el-form-item>
        <el-form-item label="交易选项">
          <el-checkbox v-model="draft.CloseReverseOrder">平反向订单</el-checkbox>
          <el-checkbox v-model="draft.IsCloseBuy">平多单</el-checkbox>
          <el-checkbox v-model="draft.IsCloseSell">平空单</el-checkbox>
        </el-form-item>
        <el-form-item label="交易频率">
          <el-select v-model="draft.TradeFrequency" class="freq-select">
            <el-option
              v-for="opt in TRADE_FREQUENCY_OPTIONS"
              :key="opt.value"
              :label="opt.label"
              :value="opt.value"
            />
          </el-select>
        </el-form-item>
        <el-form-item label="仓位">
          <el-radio-group v-model="draftPositionMode">
            <el-radio-button value="percentage">按余额百分比</el-radio-button>
            <el-radio-button value="fixed">固定手数</el-radio-button>
          </el-radio-group>
          <el-input-number
            v-if="draftPositionMode === 'fixed'"
            v-model="draft.PositionSet.FixedPositionValue"
            :min="0"
            :step="0.01"
            class="inline-num"
          />
          <el-input-number
            v-else
            v-model="draft.PositionSet.PercentageValue"
            :min="0"
            :max="100"
            class="inline-num"
          />
        </el-form-item>
        <el-form-item label="逆势加仓">
          <el-switch v-model="draft.PositionAgainstTrend.IsActive" />
          <span class="inline-label">启动</span>
          <el-input-number
            v-model="draft.PositionAgainstTrend.StartPoint"
            :min="0"
          />
          <span class="inline-label">间隔</span>
          <el-input-number
            v-model="draft.PositionAgainstTrend.AddPositionInterval"
            :min="0"
          />
          <span class="inline-label">次数</span>
          <el-input-number
            v-model="draft.PositionAgainstTrend.MaxAddPositionCount"
            :min="0"
          />
        </el-form-item>
      </el-form>

      <el-alert
        v-if="draft"
        type="info"
        :closable="false"
        show-icon
        class="resonance-tip"
        title="多周期多指标共振规则：同一策略下所有已启用的条件（可跨周期、跨指标自由添加多项）全部同时满足时才会触发 SuperEa 开仓；策略启停统一由列表页「是否启动」开关控制，启动或修改保存会自动同步到 SuperEa。"
      />

      <div v-if="draft" v-for="group in CONDITION_GROUPS" :key="group.key" class="cond-group">
        <div class="cond-head">
          <span>{{ group.label }}（{{ draft[group.key].length }}）</span>
          <el-button size="small" @click="addCondition(group.key)">添加条件</el-button>
        </div>
        <div
          v-for="(cond, ci) in draft[group.key]"
          :key="ci"
          class="cond-card"
        >
          <div class="cond-fields">
            <span v-for="(value, key) in cond" :key="key" class="cond-field">
              <span class="cond-key">{{ conditionFieldLabel(key) }}</span>
              <el-switch v-if="typeof value === 'boolean'" v-model="cond[key]" />
              <el-select
                v-else-if="conditionFieldOptions(key)"
                v-model="cond[key]"
                size="small"
                class="cond-select"
              >
                <el-option
                  v-for="opt in conditionFieldOptions(key)"
                  :key="opt.value"
                  :label="opt.label"
                  :value="opt.value"
                />
              </el-select>
              <el-input-number
                v-else-if="typeof value === 'number'"
                v-model="cond[key]"
                size="small"
                class="cond-num"
              />
              <el-input v-else v-model="cond[key]" size="small" class="cond-text" />
            </span>
          </div>
          <el-button text type="danger" @click="removeCondition(group.key, ci)">
            删除条件
          </el-button>
        </div>
      </div>

      </div>

      <template #footer>
        <el-button @click="strategyDialog = false">取消</el-button>
        <el-button type="primary" @click="confirmStrategy">确定</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'
import SymbolSelect from '../components/SymbolSelect.vue'
import { useLiveConfigs } from '../composables/useLiveConfigs'

const CONDITION_GROUPS = [
  { key: 'MacdCrossEntities', label: 'MACD 金叉/死叉条件' },
  { key: 'MacdZeroEntities', label: 'MACD 零轴条件' },
  { key: 'RsiBreakEntity', label: 'RSI 突破条件' },
  { key: 'MaCrossEntity', label: '均线交叉条件' },
  { key: 'MaArrangeEntity', label: '均线排列条件' },
]

// 条件字段中文显示名（底层 JSON 字段名保持 PascalCase 不变，兼容 SuperEa 与后端 models.py）
const CONDITION_FIELD_LABELS = {
  IsActive: '启用',
  Fast_EMA_PERIOD: '快线周期',
  SLOW_EMA_PERIOD: '慢线周期',
  MACD_SMA: '信号线周期',
  Applied_Price: '应用价格',
  AppliedPrice: '应用价格',
  Time: '周期',
  Period: 'RSI 周期',
  BreakBuyValue: '做多突破值',
  BreakSellValue: '做空突破值',
  ShortMaPeriod: '短期均线',
  MiddleMaPeriod: '中期均线',
  LongMaPeriod: '长期均线',
  MaShift: '均线偏移',
  MaMethod: '均线算法',
}

// MT5 ENUM_APPLIED_PRICE 枚举（与 indicators.py / MQL5 对齐）
const APPLIED_PRICE_OPTIONS = [
  { value: 1, label: '收盘价 (CLOSE)' },
  { value: 2, label: '开盘价 (OPEN)' },
  { value: 3, label: '最高价 (HIGH)' },
  { value: 4, label: '最低价 (LOW)' },
  { value: 5, label: '中位价 (H+L)/2' },
  { value: 6, label: '典型价 (H+L+C)/3' },
  { value: 7, label: '加权收盘价 (H+L+2C)/4' },
]

// MT5 ENUM_TIMEFRAMES 周期枚举（与 models.py TIMEFRAMES 对齐）
const TIMEFRAME_OPTIONS = [
  { value: 1, label: '1分钟 (M1)' },
  { value: 2, label: '2分钟 (M2)' },
  { value: 3, label: '3分钟 (M3)' },
  { value: 4, label: '4分钟 (M4)' },
  { value: 5, label: '5分钟 (M5)' },
  { value: 6, label: '6分钟 (M6)' },
  { value: 10, label: '10分钟 (M10)' },
  { value: 12, label: '12分钟 (M12)' },
  { value: 15, label: '15分钟 (M15)' },
  { value: 20, label: '20分钟 (M20)' },
  { value: 30, label: '30分钟 (M30)' },
  { value: 16385, label: '1小时 (H1)' },
  { value: 16386, label: '2小时 (H2)' },
  { value: 16387, label: '3小时 (H3)' },
  { value: 16388, label: '4小时 (H4)' },
  { value: 16390, label: '6小时 (H6)' },
  { value: 16392, label: '8小时 (H8)' },
  { value: 16396, label: '12小时 (H12)' },
  { value: 16408, label: '日线 (D1)' },
  { value: 32769, label: '周线 (W1)' },
  { value: 49153, label: '月线 (MN1)' },
]

// MT5 ENUM_MA_METHOD 均线算法枚举
const MA_METHOD_OPTIONS = [
  { value: 0, label: '简单移动平均 (SMA)' },
  { value: 1, label: '指数移动平均 (EMA)' },
  { value: 2, label: '平滑移动平均 (SMMA)' },
  { value: 3, label: '线性加权平均 (LWMA)' },
]

// SuperEa TradeFrequencyEnum 交易频率枚举
const TRADE_FREQUENCY_OPTIONS = [
  { value: 0, label: '一次性' },
  { value: 1, label: '循环' },
]

const CONDITION_FIELD_OPTIONS = {
  Applied_Price: APPLIED_PRICE_OPTIONS,
  AppliedPrice: APPLIED_PRICE_OPTIONS,
  Time: TIMEFRAME_OPTIONS,
  MaMethod: MA_METHOD_OPTIONS,
}

function conditionFieldLabel(key) {
  return CONDITION_FIELD_LABELS[key] || key
}

function conditionFieldOptions(key) {
  return CONDITION_FIELD_OPTIONS[key] || null
}
const CONDITION_TEMPLATES = {
  MacdCrossEntities: {
    IsActive: true, Fast_EMA_PERIOD: 12, SLOW_EMA_PERIOD: 26,
    MACD_SMA: 9, Applied_Price: 1, Time: 16385,
  },
  MacdZeroEntities: {
    IsActive: true, Fast_EMA_PERIOD: 12, SLOW_EMA_PERIOD: 26,
    MACD_SMA: 9, Applied_Price: 1, Time: 16385,
  },
  RsiBreakEntity: {
    IsActive: true, Period: 14, BreakBuyValue: 0, BreakSellValue: 0,
    Time: 16385, Applied_Price: 1,
  },
  MaCrossEntity: {
    IsActive: true, ShortMaPeriod: 5, LongMaPeriod: 20, MaShift: 0,
    Time: 16385, MaMethod: 0, AppliedPrice: 1,
  },
  MaArrangeEntity: {
    IsActive: true, ShortMaPeriod: 5, MiddleMaPeriod: 10,
    LongMaPeriod: 20, MaShift: 0, Time: 16385, MaMethod: 0,
    AppliedPrice: 1,
  },
}

function defaultPayload() {
  return {
    StopLossPoint: 1200,
    ProfitPoint: 3500,
    PositionSet: {
      IsFixedPosition: true, IsPercentage: false,
      FixedPositionValue: 0.1, PercentageValue: 10,
    },
    AddPositionAgainstTrend: {
      IsActive: false, AddPositionInterval: 600,
      MaxAddPositionCount: 1, StartPoint: 800,
    },
    Strategies: [],
  }
}

function defaultStrategy() {
  return {
    Id: 0, StrategyName: '', IsActive: false, OrderType: 1,
    CloseReverseOrder: true, IsCloseBuy: true, IsCloseSell: true,
    TradeFrequency: 0,
    PositionSet: {
      IsFixedPosition: true, IsPercentage: false,
      FixedPositionValue: 0.1, PercentageValue: 10,
    },
    PositionAgainstTrend: {
      IsActive: false, AddPositionInterval: 600,
      MaxAddPositionCount: 1, StartPoint: 800,
    },
    MacdCrossEntities: [], MacdZeroEntities: [], RsiBreakEntity: [],
    MaCrossEntity: [], MaArrangeEntity: [],
  }
}

function normalizePayload(data) {
  const base = defaultPayload()
  const out = { ...base, ...(data || {}) }
  out.PositionSet = { ...base.PositionSet, ...(out.PositionSet || {}) }
  out.AddPositionAgainstTrend = {
    ...base.AddPositionAgainstTrend, ...(out.AddPositionAgainstTrend || {}),
  }
  out.Strategies = (out.Strategies || []).map((s) => {
    const d = defaultStrategy()
    const merged = { ...d, ...s }
    merged.PositionSet = { ...d.PositionSet, ...(s.PositionSet || {}) }
    merged.PositionAgainstTrend = {
      ...d.PositionAgainstTrend, ...(s.PositionAgainstTrend || {}),
    }
    for (const g of CONDITION_GROUPS) {
      merged[g.key] = Array.isArray(s[g.key]) ? s[g.key] : []
    }
    return merged
  })
  return out
}

const list = ref([])
const current = ref('')
const currentActive = ref(false)
const payload = reactive(defaultPayload())
const editor = ref('')
const mode = ref('structured')
const newSymbol = ref('')
const saving = ref(false)
const togglingSymbol = ref('')
const pushingSymbol = ref('')
const pushFailedSymbols = reactive({})
const configDialog = ref(false)
const strategyDialog = ref(false)
const draft = ref(null)
const draftIndex = ref(-1)

const positionMode = computed({
  get: () => (payload.PositionSet.IsFixedPosition ? 'fixed' : 'percentage'),
  set: (v) => {
    payload.PositionSet.IsFixedPosition = v === 'fixed'
    payload.PositionSet.IsPercentage = v !== 'fixed'
  },
})
const draftPositionMode = computed({
  get: () =>
    draft.value && draft.value.PositionSet.IsFixedPosition
      ? 'fixed'
      : 'percentage',
  set: (v) => {
    draft.value.PositionSet.IsFixedPosition = v === 'fixed'
    draft.value.PositionSet.IsPercentage = v !== 'fixed'
  },
})

function hasStrategies(row) {
  return Boolean(
    (row.strategies && row.strategies.length)
      || (row.strategy_names && row.strategy_names.length),
  )
}

function isRowActive(row) {
  if (typeof row.is_active === 'boolean') {
    return row.is_active
  }
  return Boolean(row.strategies && row.strategies.some((s) => s.is_active))
}

function conditionCount(strategy) {
  return CONDITION_GROUPS.reduce(
    (sum, g) => sum + (strategy[g.key] || []).length, 0)
}

async function loadList() {
  const resp = await client.get('/api/configs')
  list.value = resp.data
}

function setPayload(data) {
  const normalized = normalizePayload(data)
  for (const key of Object.keys(payload)) {
    delete payload[key]
  }
  Object.assign(payload, normalized)
}

async function open(row) {
  const resp = await client.get(`/api/configs/${row.symbol}`)
  current.value = row.symbol
  setPayload(resp.data.config)
  currentActive.value = payload.Strategies.some((s) => Boolean(s.IsActive))
  mode.value = 'structured'
  configDialog.value = true
}

async function createNew() {
  const s = newSymbol.value.trim().toUpperCase()
  if (!s) {
    ElMessage.warning('先填品种名')
    return
  }
  const existing = list.value.find((item) => item.symbol.toUpperCase() === s)
  if (existing) {
    await open(existing)
    ElMessage.info(`${existing.symbol} 已有配置，已打开编辑`)
    return
  }
  current.value = s
  currentActive.value = false
  setPayload(null)
  mode.value = 'structured'
  configDialog.value = true
}

function switchMode(next) {
  if (next === 'json') {
    editor.value = JSON.stringify(payload, null, 2)
  } else {
    try {
      setPayload(JSON.parse(editor.value))
      currentActive.value = payload.Strategies.some((s) => Boolean(s.IsActive))
    } catch (e) {
      ElMessage.error('JSON 格式不正确，无法切回结构化模式')
      mode.value = 'json'
    }
  }
}

async function save() {
  let data = payload
  if (mode.value === 'json') {
    try {
      data = JSON.parse(editor.value)
    } catch (e) {
      ElMessage.error('JSON 格式不正确')
      return
    }
  } else {
    for (const s of payload.Strategies) {
      s.IsActive = currentActive.value
    }
  }
  saving.value = true
  try {
    const resp = await client.put(`/api/configs/${current.value}`, data)
    const eaPush = resp.data && resp.data.ea_push
    if (eaPush && eaPush.attempted) {
      if (eaPush.ok) {
        delete pushFailedSymbols[current.value]
        if (resp.data.active_strategies > 0) {
          ElMessage.success(
            `已保存并同步推送到 SuperEa（${resp.data.active_strategies} 个策略）`,
          )
        } else {
          ElMessage.success('已保存并已同步停止到 SuperEa')
        }
      } else {
        pushFailedSymbols[current.value] = true
        ElMessage.warning(
          `配置已保存，但推送到 SuperEa 失败：${eaPush.message || '未知错误'}`,
        )
      }
    } else {
      ElMessage.success(
        `已保存（${resp.data.strategies} 个策略），可在列表中开启「是否启动」`,
      )
    }
    if (mode.value === 'json') {
      setPayload(data)
    }
    configDialog.value = false
    await loadList()
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail) || '保存失败',
    )
  } finally {
    saving.value = false
  }
}

async function toggleEnabled(row, nextVal) {
  const enabled = Boolean(nextVal)
  togglingSymbol.value = row.symbol
  try {
    const resp = await client.post(`/api/configs/${row.symbol}/toggle`, {
      enabled,
    })
    const eaPush = resp.data && resp.data.ea_push
    if (eaPush && eaPush.attempted) {
      if (eaPush.ok) {
        delete pushFailedSymbols[row.symbol]
        ElMessage.success(
          enabled
            ? `${row.symbol} 已启动并推送到 SuperEa`
            : `${row.symbol} 已停止并同步到 SuperEa`,
        )
      } else {
        pushFailedSymbols[row.symbol] = true
        ElMessage.warning(
          `${row.symbol} 已设为${enabled ? '启动' : '停止'}，但推送到 SuperEa 失败：${eaPush.message || '未知错误'}`,
        )
      }
    } else {
      ElMessage.success(`${row.symbol} 已${enabled ? '启动' : '停止'}`)
    }
    await loadList()
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail)
        || `${enabled ? '启动' : '停止'}失败`,
    )
  } finally {
    togglingSymbol.value = ''
  }
}

async function pushToEa(symbol) {
  pushingSymbol.value = symbol
  try {
    const resp = await client.post('/api/ea/push-config', { symbol })
    if (resp.data && resp.data.ok) {
      delete pushFailedSymbols[symbol]
      ElMessage.success(`${symbol} 已推送到 SuperEa`)
    } else {
      ElMessage.warning(
        (resp.data && resp.data.message) || `${symbol} 推送未确认成功`,
      )
    }
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail) || '推送到 SuperEa 失败',
    )
  } finally {
    pushingSymbol.value = ''
  }
}

async function exportConfig(symbolArg) {
  const target = symbolArg || current.value
  if (!target) {
    return
  }
  try {
    const resp = await client.get(`/api/configs/${target}/export`, {
      responseType: 'blob',
    })
    const url = URL.createObjectURL(resp.data)
    const a = document.createElement('a')
    a.href = url
    a.download = `${target}Config.json`
    a.click()
    URL.revokeObjectURL(url)
  } catch (e) {
    ElMessage.error('导出失败（该品种可能暂无配置）')
  }
}

function importConfig(file) {
  const reader = new FileReader()
  reader.onload = () => {
    try {
      const data = JSON.parse(String(reader.result))
      setPayload(data)
      mode.value = 'structured'
      ElMessage.success('已载入导入的配置，检查后点保存生效')
    } catch (e) {
      ElMessage.error('导入文件不是合法 JSON')
    }
  }
  reader.readAsText(file)
  return false
}

function addStrategy() {
  draft.value = defaultStrategy()
  draftIndex.value = -1
  strategyDialog.value = true
}

function editStrategy(index) {
  draft.value = JSON.parse(JSON.stringify(payload.Strategies[index]))
  draftIndex.value = index
  strategyDialog.value = true
}

function confirmStrategy() {
  if (!draft.value.StrategyName.trim()) {
    ElMessage.warning('请填写策略名称')
    return
  }
  if (draftIndex.value >= 0) {
    payload.Strategies[draftIndex.value] = draft.value
  } else {
    draft.value.Id = payload.Strategies.length
      ? Math.max(...payload.Strategies.map((s) => s.Id || 0)) + 1
      : 1
    payload.Strategies.push(draft.value)
  }
  strategyDialog.value = false
}

async function removeStrategy(index) {
  await ElMessageBox.confirm('删除该策略？', '确认', { type: 'warning' })
  payload.Strategies.splice(index, 1)
}

function addCondition(key) {
  draft.value[key].push({ ...CONDITION_TEMPLATES[key] })
}

function removeCondition(key, index) {
  draft.value[key].splice(index, 1)
}

async function remove(symbol) {
  await ElMessageBox.confirm(`删除 ${symbol} 的配置？`, '确认', {
    type: 'warning',
  })
  const resp = await client.delete(`/api/configs/${symbol}`)
  const eaPush = resp.data && resp.data.ea_push
  if (eaPush && eaPush.attempted && !eaPush.ok) {
    ElMessage.warning(`已删除配置，但通知 SuperEa 清理失败：${eaPush.message}`)
  }
  delete pushFailedSymbols[symbol]
  if (current.value === symbol) {
    current.value = ''
    configDialog.value = false
  }
  await loadList()
}

const { connect: connectLiveConfigs } = useLiveConfigs((msg) => {
  if (!msg || !Array.isArray(msg.configs)) {
    return
  }
  list.value = msg.configs
  const ev = msg.event
  if (ev && ev.Event === 'StrategyOnceTriggered') {
    const sym = String(ev.Symbol || '').toUpperCase()
    const name = ev.StrategyName || `#${ev.StrategyId || ''}`
    if (configDialog.value && current.value.toUpperCase() === sym) {
      currentActive.value = Boolean(ev.IsActive)
    }
    const statusText = ev.IsActive ? '仍保留其他运行策略' : '状态已自动切换为停止'
    ElMessage.info(`SuperEa 一次性策略「${name}」(${sym}) 已触发开仓，${statusText}`)
  }
})

onMounted(() => {
  loadList()
  connectLiveConfigs()
})
</script>

<style scoped>
.toolbar {
  display: flex;
  gap: 8px;
  margin-bottom: 12px;
}
.symbol {
  width: 200px;
}
.strategy-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}
.switch-cell {
  display: inline-flex;
  align-items: center;
  gap: 8px;
}
.row-actions {
  display: inline-flex;
  align-items: center;
  gap: 12px;
  white-space: nowrap;
}
.empty-text {
  color: var(--el-text-color-placeholder);
  font-size: 13px;
}
.config-dialog-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
  gap: 12px;
  padding-right: 28px;
  flex-wrap: wrap;
}
.config-dialog-title {
  font-size: 16px;
  font-weight: 600;
}
.config-dialog-actions {
  display: flex;
  gap: 8px;
  align-items: center;
  flex-wrap: wrap;
}
.config-dialog-body {
  max-height: 70vh;
  overflow-y: auto;
  padding-right: 4px;
}
.strategy-dialog-body {
  max-height: 68vh;
  overflow-y: auto;
  padding-right: 4px;
}
.martingale-row {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px 4px;
}
.import-upload {
  display: inline-block;
}
.editor :deep(textarea) {
  font-family: Consolas, Menlo, monospace;
  font-size: 12.5px;
}
.global-form {
  max-width: 880px;
}
.inline-label {
  margin: 0 6px 0 16px;
  color: var(--el-text-color-secondary);
  font-size: 13px;
}
.inline-num {
  margin-left: 12px;
}
.strategies-head {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin: 14px 0 8px;
  font-weight: 600;
}
.cond-group {
  margin-top: 16px;
}
.resonance-tip {
  margin: 8px 0 4px;
}
.cond-head {
  display: flex;
  justify-content: space-between;
  align-items: center;
  margin-bottom: 6px;
  font-weight: 600;
  font-size: 13px;
}
.cond-card {
  border: 1px solid var(--el-border-color-lighter);
  border-radius: 6px;
  padding: 8px 10px;
  margin-bottom: 8px;
  display: flex;
  justify-content: space-between;
  align-items: flex-start;
  gap: 8px;
}
.cond-fields {
  display: flex;
  flex-wrap: wrap;
  gap: 10px 16px;
}
.cond-field {
  display: inline-flex;
  align-items: center;
  gap: 6px;
}
.cond-key {
  font-size: 12px;
  color: var(--el-text-color-secondary);
}
.freq-select {
  width: 160px;
}
.cond-num {
  width: 110px;
}
.cond-select {
  width: 155px;
}
.cond-text {
  width: 120px;
}
</style>
