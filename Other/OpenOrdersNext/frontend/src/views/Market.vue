<template>
  <div>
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
import { onMounted, reactive } from 'vue'
import client from '../api/client'

const tradex = reactive({ online: false })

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

onMounted(checkTradex)
</script>

<style scoped>
.fr {
  float: right;
  display: flex;
  gap: 8px;
  align-items: center;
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
