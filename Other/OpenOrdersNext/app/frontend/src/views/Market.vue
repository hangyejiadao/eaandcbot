<template>
  <div class="market-page">
    <el-card class="market-card">
      <div class="tradex-tools">
        <el-tag v-if="tradex.online" type="success">服务在线</el-tag>
        <el-tag v-else type="danger">服务未启动</el-tag>
        <el-button size="small" @click="checkTradex">重新检测</el-button>
        <el-button size="small" @click="openFull">新窗口打开</el-button>
      </div>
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
import { onActivated, onMounted, reactive } from 'vue'
import client from '../api/client'

// 供 MainLayout 的 keep-alive 按名保活(见 MainLayout 注释)
defineOptions({ name: 'Market' })

const tradex = reactive({ online: false })

// 保活首次挂载时 onMounted 与 onActivated 会紧挨着各触发一次,
// 3 秒内重复触发直接跳过,避免同一状态查两遍。
let lastCheckAt = 0
async function checkTradex() {
  const now = Date.now()
  if (now - lastCheckAt < 3000) return
  lastCheckAt = now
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

onMounted(checkTradex)
// 保活后切回来不再走 onMounted,补一次状态复检(hub 后启动时能自动挂上 iframe)
onActivated(checkTradex)
</script>

<style scoped>
.market-page {
  height: 100%;
  display: flex;
  flex-direction: column;
}
.market-card {
  flex: 1;
  display: flex;
  flex-direction: column;
  border: none;
  border-radius: 0;
}
.market-card :deep(.el-card__body) {
  flex: 1;
  display: flex;
  flex-direction: column;
  padding: 0;
  min-height: 0;
  position: relative;
}
.tradex-tools {
  position: absolute;
  top: 6px;
  right: 12px;
  z-index: 5;
  display: flex;
  gap: 8px;
  align-items: center;
}
.tradex-frame {
  flex: 1;
  width: 100%;
  min-height: 0;
  border: none;
  display: block;
}
.credit {
  padding: 4px 12px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
  text-align: right;
}
</style>
