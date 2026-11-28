<template>
  <div class="expired-wrap">
    <el-card class="expired-card">
      <h1 class="title">授权已到期，程序已停止运行</h1>
      <p class="sub">
        授权到期后除授权设置外其他页面暂停使用；已持仓与 EA 本身不受影响。
      </p>
      <el-descriptions :column="1" border class="block">
        <el-descriptions-item label="授权应用">
          {{ status.application_name || '—' }}
        </el-descriptions-item>
        <el-descriptions-item label="交易账号">
          {{ status.trading_account || '—' }}
        </el-descriptions-item>
        <el-descriptions-item label="授权到期">
          {{ status.expire_date || '—' }}
        </el-descriptions-item>
        <el-descriptions-item label="最近校验结果">
          {{ status.last_verify_message || '尚未校验' }}
        </el-descriptions-item>
      </el-descriptions>
      <h2 class="how">如何恢复</h2>
      <ol class="steps">
        <li>在博客后台「授权管理 → License 管理」中，确认你的 MT5 交易账号已绑定到一条未过期的授权（或先续期）。</li>
        <li>回到本网站的授权设置页，点击「按交易账号重新校验」，校验通过后程序立即恢复。</li>
      </ol>
      <el-button type="primary" @click="$router.push('/license')">
        去授权设置
      </el-button>
    </el-card>
  </div>
</template>

<script setup>
import { onMounted, ref } from 'vue'
import client from '../api/client'

const status = ref({})

onMounted(async () => {
  try {
    const resp = await client.get('/api/license/status')
    status.value = resp.data
  } catch (e) {
    // 状态读不到时页面照常展示恢复指引
  }
})
</script>

<style scoped>
.expired-wrap {
  display: flex;
  justify-content: center;
  padding: 48px 16px;
}
.expired-card {
  max-width: 720px;
  width: 100%;
}
.title {
  font-size: 22px;
  margin: 0 0 8px;
}
.sub {
  color: var(--el-text-color-secondary);
  margin: 0 0 16px;
}
.block {
  margin-bottom: 16px;
}
.how {
  font-size: 15px;
  margin: 0 0 8px;
}
.steps {
  margin: 0 0 16px;
  padding-left: 20px;
  line-height: 1.8;
}
</style>
