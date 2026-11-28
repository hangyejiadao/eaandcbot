<template>
  <el-container class="layout">
    <el-aside width="216px" class="aside">
      <div class="brand">OpenOrders</div>
      <el-menu :default-active="$route.path" router class="menu">
        <el-sub-menu index="g-trade">
          <template #title>交易</template>
          <el-menu-item index="/positions">持仓</el-menu-item>
          <el-menu-item index="/trade">交易管理</el-menu-item>
          <el-menu-item index="/configs">SuperEa 策略配置</el-menu-item>
          <el-menu-item index="/strategies">交易策略</el-menu-item>
          <el-menu-item index="/autotrade">自动交易</el-menu-item>
          <el-menu-item index="/mt5-accounts">MT5 账号</el-menu-item>
          <el-menu-item index="/ea-comm">EA 通信</el-menu-item>
          <el-menu-item index="/price-alerts">价格提醒</el-menu-item>
          <el-menu-item index="/order-records">交易订单记录</el-menu-item>
        </el-sub-menu>
        <el-sub-menu index="g-market">
          <template #title>行情</template>
          <el-menu-item index="/market">行情分析（TradeX）</el-menu-item>
          <el-menu-item index="/factors">多因子看板</el-menu-item>
          <el-menu-item index="/gold">黄金看板</el-menu-item>
        </el-sub-menu>
        <el-sub-menu index="g-ai">
          <template #title>AI 与消息</template>
          <el-menu-item index="/ai-chat">AI 助手</el-menu-item>
          <el-menu-item index="/ai-config">AI 配置</el-menu-item>
          <el-menu-item index="/skills">Skill 管理</el-menu-item>
          <el-menu-item index="/ai-tasks">AI 定时任务</el-menu-item>
          <el-menu-item index="/scheduled-messages">定时消息</el-menu-item>
          <el-menu-item index="/weixin">微信</el-menu-item>
        </el-sub-menu>
        <el-sub-menu index="g-system">
          <template #title>系统</template>
          <el-menu-item index="/users">账号设置</el-menu-item>
          <el-menu-item index="/license">授权设置</el-menu-item>
          <el-menu-item index="/log-mcp">日志 MCP 配置</el-menu-item>
          <el-menu-item index="/app-logs">应用日志</el-menu-item>
          <el-menu-item index="/request-logs">请求日志</el-menu-item>
          <el-menu-item index="/port-forwards">端口转发</el-menu-item>
          <el-menu-item index="/server-info">服务器信息</el-menu-item>
        </el-sub-menu>
      </el-menu>
    </el-aside>
    <el-container>
      <el-header class="header">
        <span class="page-title">{{ $route.meta.title || '' }}</span>
        <span class="user-box">
          <span class="username">{{ auth.username || 'admin' }}</span>
          <el-button text @click="pwdDialog = true">修改密码</el-button>
          <el-button text @click="onLogout">退出登录</el-button>
        </span>
      </el-header>
      <el-dialog v-model="pwdDialog" title="修改密码" width="420px">
        <el-form label-width="80px">
          <el-form-item label="原密码">
            <el-input v-model="pwd.old" type="password" show-password />
          </el-form-item>
          <el-form-item label="新密码">
            <el-input v-model="pwd.next" type="password" show-password />
          </el-form-item>
        </el-form>
        <template #footer>
          <el-button @click="pwdDialog = false">取消</el-button>
          <el-button type="primary" @click="changePassword">保存</el-button>
        </template>
      </el-dialog>
      <el-main>
        <router-view />
      </el-main>
    </el-container>
  </el-container>
</template>

<script setup>
import { reactive, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { useAuthStore } from '../stores/auth'
import client from '../api/client'

const router = useRouter()
const auth = useAuthStore()
const pwdDialog = ref(false)
const pwd = reactive({ old: '', next: '' })

async function onLogout() {
  await auth.logout()
  router.push('/login')
}

async function changePassword() {
  try {
    await client.post('/api/users/me/password', {
      old_password: pwd.old, new_password: pwd.next,
    })
    ElMessage.success('密码已修改')
    pwd.old = ''
    pwd.next = ''
    pwdDialog.value = false
  } catch (e) {
    const detail = e.response && e.response.data && e.response.data.detail
    ElMessage.error(detail || '修改失败')
  }
}
</script>

<style scoped>
.layout {
  height: 100vh;
}
.aside {
  background: #1f2d3d;
  overflow-y: auto;
}
.brand {
  color: #fff;
  font-size: 17px;
  font-weight: 600;
  padding: 16px 20px 10px;
}
.menu {
  background: transparent;
  border-right: none;
  --el-menu-bg-color: transparent;
  --el-menu-hover-bg-color: #263445;
}
.menu :deep(.el-menu--inline) {
  background: #182635;
}
.menu :deep(.el-menu-item),
.menu :deep(.el-sub-menu__title) {
  color: #bfcbd9;
}
.menu :deep(.el-menu-item:hover),
.menu :deep(.el-sub-menu__title:hover) {
  background: #263445;
}
.menu :deep(.el-menu-item.is-active) {
  color: #409eff;
}
.header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  border-bottom: 1px solid #e4e7ed;
}
.page-title {
  font-size: 16px;
  font-weight: 600;
}
.user-box {
  display: flex;
  align-items: center;
  gap: 4px;
}
.username {
  color: var(--el-text-color-regular);
  margin-right: 8px;
}
</style>
