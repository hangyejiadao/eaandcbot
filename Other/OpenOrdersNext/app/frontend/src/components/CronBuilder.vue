<template>
  <div class="cron-builder">
    <div class="cron-row">
      <el-select v-model="mode" class="mode-select" @change="rebuild">
        <el-option label="每 N 分钟" value="minutes" />
        <el-option label="每小时" value="hourly" />
        <el-option label="每天" value="daily" />
        <el-option label="每周" value="weekly" />
        <el-option label="每月" value="monthly" />
        <el-option label="自定义" value="custom" />
      </el-select>
      <el-input-number
        v-if="mode === 'minutes'"
        v-model="interval"
        :min="1"
        :max="59"
        controls-position="right"
        class="num"
        @change="rebuild"
      />
      <el-input-number
        v-if="mode === 'hourly'"
        v-model="minuteOfHour"
        :min="0"
        :max="59"
        controls-position="right"
        class="num"
        @change="rebuild"
      />
      <span v-if="mode === 'hourly'" class="unit">分执行</span>
      <el-time-picker
        v-if="mode === 'daily' || mode === 'weekly' || mode === 'monthly'"
        v-model="timeValue"
        format="HH:mm"
        value-format="HH:mm"
        class="time-pick"
        @change="rebuild"
      />
      <el-input-number
        v-if="mode === 'monthly'"
        v-model="dayOfMonth"
        :min="1"
        :max="31"
        controls-position="right"
        class="num"
        @change="rebuild"
      />
      <span v-if="mode === 'monthly'" class="unit">号</span>
    </div>
    <div v-if="mode === 'weekly'" class="cron-row">
      <el-checkbox-group v-model="weekdays" @change="rebuild">
        <el-checkbox v-for="d in weekdayOptions" :key="d.value" :label="d.label" :value="d.value" />
      </el-checkbox-group>
    </div>
    <div class="cron-row">
      <el-input
        v-model="cronText"
        :readonly="mode !== 'custom'"
        placeholder="0 9 * * *"
        class="cron-input"
        @input="onCustomInput"
      />
    </div>
    <div class="cron-hint">五段 Cron（分 时 日 月 周），按任务时区计算；选「自定义」可直接填写表达式。</div>
  </div>
</template>

<script setup>
import { ref, watch } from 'vue'

const props = defineProps({
  modelValue: { type: String, default: '' },
})
const emit = defineEmits(['update:modelValue'])

const weekdayOptions = [
  { value: 1, label: '周一' }, { value: 2, label: '周二' },
  { value: 3, label: '周三' }, { value: 4, label: '周四' },
  { value: 5, label: '周五' }, { value: 6, label: '周六' },
  { value: 0, label: '周日' },
]

const mode = ref('daily')
const interval = ref(30)
const minuteOfHour = ref(0)
const timeValue = ref('09:00')
const dayOfMonth = ref(1)
const weekdays = ref([1])
const cronText = ref('')
let selfUpdate = false

function build() {
  const [hh, mm] = (timeValue.value || '09:00').split(':').map(Number)
  switch (mode.value) {
    case 'minutes':
      return `*/${interval.value} * * * *`
    case 'hourly':
      return `${minuteOfHour.value} * * * *`
    case 'daily':
      return `${mm} ${hh} * * *`
    case 'weekly': {
      const days = [...weekdays.value].sort((a, b) => a - b)
      return `${mm} ${hh} * * ${days.length ? days.join(',') : '1'}`
    }
    case 'monthly':
      return `${mm} ${hh} ${dayOfMonth.value} * *`
    default:
      return cronText.value
  }
}

function rebuild() {
  if (mode.value === 'custom') {
    return
  }
  cronText.value = build()
  selfUpdate = true
  emit('update:modelValue', cronText.value)
}

function onCustomInput() {
  if (mode.value !== 'custom') {
    return
  }
  selfUpdate = true
  emit('update:modelValue', cronText.value)
}

function parse(cron) {
  const text = (cron || '').trim()
  let m
  if ((m = text.match(/^\*\/(\d+) \* \* \* \*$/))) {
    mode.value = 'minutes'
    interval.value = Number(m[1])
  } else if ((m = text.match(/^(\d+) \* \* \* \*$/))) {
    mode.value = 'hourly'
    minuteOfHour.value = Number(m[1])
  } else if ((m = text.match(/^(\d+) (\d+) \* \* ([\d,]+)$/))) {
    mode.value = 'weekly'
    timeValue.value = `${m[2].padStart(2, '0')}:${m[1].padStart(2, '0')}`
    weekdays.value = m[3].split(',').map(Number)
  } else if ((m = text.match(/^(\d+) (\d+) (\d+) \* \*$/))) {
    mode.value = 'monthly'
    timeValue.value = `${m[2].padStart(2, '0')}:${m[1].padStart(2, '0')}`
    dayOfMonth.value = Number(m[3])
  } else if ((m = text.match(/^(\d+) (\d+) \* \* \*$/))) {
    mode.value = 'daily'
    timeValue.value = `${m[2].padStart(2, '0')}:${m[1].padStart(2, '0')}`
  } else {
    mode.value = 'custom'
  }
  cronText.value = text
}

watch(
  () => props.modelValue,
  (value) => {
    if (selfUpdate) {
      selfUpdate = false
      return
    }
    parse(value)
  },
  { immediate: true },
)
</script>

<style scoped>
.cron-builder {
  width: 100%;
}
.cron-row {
  display: flex;
  gap: 8px;
  align-items: center;
  margin-bottom: 8px;
  flex-wrap: wrap;
}
.mode-select {
  width: 130px;
}
.num {
  width: 120px;
}
.time-pick {
  width: 130px;
}
.cron-input {
  flex: 1;
}
.unit {
  color: var(--el-text-color-secondary);
  font-size: 13px;
}
.cron-hint {
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
</style>
