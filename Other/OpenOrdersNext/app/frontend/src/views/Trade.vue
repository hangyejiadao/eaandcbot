<template>
  <div>
    <el-alert
      title="交易接口需要在服务端开启（环境变量打开交易开关）后才能真正下单；未开启时提交会返回服务端的明确报错。"
      type="info"
      show-icon
      class="alert"
    />
    <el-row :gutter="16">
      <el-col :span="12">
        <el-card>
          <template #header>市价开仓</template>
          <el-form label-width="90px">
            <el-form-item label="品种">
              <el-input v-model="order.symbol" />
            </el-form-item>
            <el-form-item label="方向">
              <el-radio-group v-model="order.direction">
                <el-radio-button value="buy">买入（多）</el-radio-button>
                <el-radio-button value="sell">卖出（空）</el-radio-button>
              </el-radio-group>
            </el-form-item>
            <el-form-item label="手数">
              <el-input-number v-model="order.volume" :min="0.01" :step="0.01" />
            </el-form-item>
            <el-form-item label="止损价">
              <el-input-number v-model="order.sl" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item label="止盈价">
              <el-input-number v-model="order.tp" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item>
              <el-button type="primary" :loading="busy" @click="submitOrder">
                下单
              </el-button>
            </el-form-item>
          </el-form>
        </el-card>
      </el-col>
      <el-col :span="12">
        <el-card>
          <template #header>批量改止损止盈（按方向）</template>
          <el-form label-width="90px">
            <el-form-item label="品种">
              <el-input v-model="batch.symbol" />
            </el-form-item>
            <el-form-item label="方向">
              <el-radio-group v-model="batch.direction">
                <el-radio-button value="buy">多单</el-radio-button>
                <el-radio-button value="sell">空单</el-radio-button>
              </el-radio-group>
            </el-form-item>
            <el-form-item label="止损价">
              <el-input-number v-model="batch.sl" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item label="止盈价">
              <el-input-number v-model="batch.tp" :min="0" :precision="2" />
            </el-form-item>
            <el-form-item>
              <el-button type="primary" :loading="busy" @click="submitBatch">
                批量修改
              </el-button>
            </el-form-item>
          </el-form>
        </el-card>
      </el-col>
    </el-row>

    <el-card v-if="result" class="result">
      <template #header>执行结果</template>
      <pre>{{ result }}</pre>
    </el-card>
  </div>
</template>

<script setup>
import { reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'

const order = reactive({
  symbol: 'XAUUSD',
  direction: 'buy',
  volume: 0.01,
  sl: 0,
  tp: 0,
})
const batch = reactive({ symbol: 'XAUUSD', direction: 'buy', sl: null, tp: null })
const busy = ref(false)
const result = ref('')

async function call(path, payload) {
  busy.value = true
  try {
    const resp = await client.post(path, payload)
    result.value = JSON.stringify(resp.data, null, 2)
    ElMessage.success('已提交')
  } catch (e) {
    ElMessage.error(
      (e.response && e.response.data && e.response.data.detail) || '提交失败',
    )
  } finally {
    busy.value = false
  }
}

function submitOrder() {
  call('/api/trade/order', { ...order })
}

function submitBatch() {
  call('/api/trade/batch-sltp', {
    symbol: batch.symbol,
    direction: batch.direction,
    sl: batch.sl,
    tp: batch.tp,
  })
}
</script>

<style scoped>
.alert {
  margin-bottom: 12px;
}
.result {
  margin-top: 16px;
}
.result pre {
  margin: 0;
  font-size: 12.5px;
  white-space: pre-wrap;
}
</style>
