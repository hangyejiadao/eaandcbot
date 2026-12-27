<template>
  <el-container class="layout">
    <div
      v-if="isMobile && mobileOpen"
      class="aside-mask"
      @click="mobileOpen = false"
    />
    <el-aside
      v-show="asideShown"
      width="216px"
      class="aside"
      :class="{ 'aside-open': isMobile && mobileOpen }"
    >
      <div class="brand">OpenOrders</div>
      <el-menu :default-active="$route.path" router class="menu" @select="onMenuSelect">
        <el-sub-menu index="g-trade">
          <template #title>交易</template>
          <el-menu-item index="/positions"><a class="menu-link" href="/positions" @click="onMenuLinkClick">持仓</a></el-menu-item>
          <el-menu-item index="/trade"><a class="menu-link" href="/trade" @click="onMenuLinkClick">开仓</a></el-menu-item>
          <el-menu-item index="/trade-config"><a class="menu-link" href="/trade-config" @click="onMenuLinkClick">交易配置</a></el-menu-item>
          <el-menu-item index="/configs"><a class="menu-link" href="/configs" @click="onMenuLinkClick">SuperEa 策略配置</a></el-menu-item>
          <el-menu-item index="/strategies"><a class="menu-link" href="/strategies" @click="onMenuLinkClick">交易策略</a></el-menu-item>
          <el-menu-item index="/autotrade"><a class="menu-link" href="/autotrade" @click="onMenuLinkClick">自动交易</a></el-menu-item>
          <el-menu-item index="/autotrade-llm"><a class="menu-link" href="/autotrade-llm" @click="onMenuLinkClick">自动交易（大模型）</a></el-menu-item>
          <el-menu-item index="/mt5-accounts"><a class="menu-link" href="/mt5-accounts" @click="onMenuLinkClick">MT5 账号</a></el-menu-item>
          <el-menu-item index="/ea-comm"><a class="menu-link" href="/ea-comm" @click="onMenuLinkClick">EA 通信</a></el-menu-item>
          <el-menu-item index="/price-alerts"><a class="menu-link" href="/price-alerts" @click="onMenuLinkClick">价格提醒</a></el-menu-item>
          <el-menu-item index="/order-records"><a class="menu-link" href="/order-records" @click="onMenuLinkClick">交易订单记录</a></el-menu-item>
        </el-sub-menu>
        <el-sub-menu index="g-approvals">
          <template #title>条件推送审批</template>
          <el-menu-item index="/approvals"><a class="menu-link" href="/approvals" @click="onMenuLinkClick">开仓审批</a></el-menu-item>
          <el-menu-item index="/approval-records"><a class="menu-link" href="/approval-records" @click="onMenuLinkClick">推送记录</a></el-menu-item>
          <el-menu-item index="/approval-rules"><a class="menu-link" href="/approval-rules" @click="onMenuLinkClick">策略参数配置</a></el-menu-item>
          <el-menu-item index="/approval-push-config"><a class="menu-link" href="/approval-push-config" @click="onMenuLinkClick">推送配置</a></el-menu-item>
        </el-sub-menu>
        <el-sub-menu index="g-market">
          <template #title>行情</template>
          <el-menu-item index="/market"><a class="menu-link" href="/market" @click="onMenuLinkClick">行情分析（TradeX）</a></el-menu-item>
          <el-menu-item index="/chanlun"><a class="menu-link" href="/chanlun" @click="onMenuLinkClick">缠论研判台</a></el-menu-item>
          <el-menu-item index="/factors"><a class="menu-link" href="/factors" @click="onMenuLinkClick">多因子看板</a></el-menu-item>
          <el-menu-item index="/indicator-analysis"><a class="menu-link" href="/indicator-analysis" @click="onMenuLinkClick">指标分析</a></el-menu-item>
          <el-menu-item index="/cross-alerts"><a class="menu-link" href="/cross-alerts" @click="onMenuLinkClick">金叉死叉提醒</a></el-menu-item>
          <el-menu-item index="/gold"><a class="menu-link" href="/gold" @click="onMenuLinkClick">黄金看板</a></el-menu-item>
        </el-sub-menu>
        <el-sub-menu index="g-ai">
          <template #title>AI 与消息</template>
          <el-menu-item index="/ai-chat"><a class="menu-link" href="/ai-chat" @click="onMenuLinkClick">AI 助手</a></el-menu-item>
          <el-menu-item index="/ai-config"><a class="menu-link" href="/ai-config" @click="onMenuLinkClick">AI 配置</a></el-menu-item>
          <el-menu-item index="/mcp-configs"><a class="menu-link" href="/mcp-configs" @click="onMenuLinkClick">MCP 配置</a></el-menu-item>
          <el-menu-item index="/skills"><a class="menu-link" href="/skills" @click="onMenuLinkClick">Skill 管理</a></el-menu-item>
          <el-menu-item index="/ai-tasks"><a class="menu-link" href="/ai-tasks" @click="onMenuLinkClick">AI 定时任务</a></el-menu-item>
          <el-menu-item index="/scheduled-messages"><a class="menu-link" href="/scheduled-messages" @click="onMenuLinkClick">定时任务</a></el-menu-item>
          <el-menu-item index="/weixin"><a class="menu-link" href="/weixin" @click="onMenuLinkClick">微信</a></el-menu-item>
        </el-sub-menu>
        <el-sub-menu index="g-system">
          <template #title>系统</template>
          <el-menu-item index="/users"><a class="menu-link" href="/users" @click="onMenuLinkClick">账号设置</a></el-menu-item>
          <el-menu-item index="/license"><a class="menu-link" href="/license" @click="onMenuLinkClick">授权设置</a></el-menu-item>
          <el-menu-item index="/log-mcp"><a class="menu-link" href="/log-mcp" @click="onMenuLinkClick">日志 MCP 配置</a></el-menu-item>
          <el-menu-item index="/image-bed-config"><a class="menu-link" href="/image-bed-config" @click="onMenuLinkClick">图床配置</a></el-menu-item>
          <el-menu-item index="/app-logs"><a class="menu-link" href="/app-logs" @click="onMenuLinkClick">应用日志</a></el-menu-item>
          <el-menu-item index="/request-logs"><a class="menu-link" href="/request-logs" @click="onMenuLinkClick">请求日志</a></el-menu-item>
          <el-menu-item index="/port-forwards"><a class="menu-link" href="/port-forwards" @click="onMenuLinkClick">端口转发</a></el-menu-item>
          <el-menu-item index="/server-info"><a class="menu-link" href="/server-info" @click="onMenuLinkClick">服务器信息</a></el-menu-item>
        </el-sub-menu>
        <el-menu-item index="/email-config"><a class="menu-link" href="/email-config" @click="onMenuLinkClick">邮件配置</a></el-menu-item>
      </el-menu>
      <a class="license-box" href="/license" @click="onLicenseClick">
        <template v-if="!license.has_license">
          <span class="license-title">未授权 · 去设置</span>
        </template>
        <template v-else>
          <span class="license-title">授权到期：{{ license.expire_date || '—' }}</span>
          <small v-if="license.gate_state === 'Locked'" class="lic-danger">已停用</small>
          <small v-else-if="license.remaining_days === null || license.remaining_days === undefined">待验证</small>
          <small v-else-if="license.remaining_days < 0" class="lic-danger">已过期</small>
          <small v-else-if="license.remaining_days <= 7" class="lic-danger">剩余 {{ license.remaining_days }} 天</small>
          <small v-else-if="license.remaining_days <= 30" class="lic-warn">剩余 {{ license.remaining_days }} 天</small>
          <small v-else class="lic-ok">剩余 {{ license.remaining_days }} 天</small>
        </template>
      </a>
    </el-aside>
    <el-container>
      <el-header class="header">
        <span class="header-left">
          <el-button
            text
            class="sidebar-toggle"
            :title="toggleShowsExpand ? '显示菜单' : '隐藏菜单'"
            @click="toggleSidebar"
          >
            <el-icon :size="20">
              <Expand v-if="toggleShowsExpand" />
              <Fold v-else />
            </el-icon>
          </el-button>
          <span class="page-title">{{ $route.meta.title || '' }}</span>
        </span>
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
      <el-main :class="{ 'main-full': route.meta.fullBleed }">
        <!-- TradeX 看图页与缠论研判台保活:iframe 与其图表状态不随切页销毁,
             再次进入直接显示,不再每次重载整页 + 重连 -->
        <router-view v-slot="{ Component }">
          <keep-alive :include="['Market', 'Chanlun']">
            <component :is="Component" />
          </keep-alive>
        </router-view>
      </el-main>
    </el-container>
    <AgentFloat />
  </el-container>
</template>

<script setup>
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { Expand, Fold } from '@element-plus/icons-vue'
import { useAuthStore } from '../stores/auth'
import client from '../api/client'
import AgentFloat from '../components/AgentFloat.vue'

const router = useRouter()
const route = useRoute()
const auth = useAuthStore()
// 侧栏显隐：完全隐藏（含底部授权状态块），状态存 localStorage 刷新保持
const SIDEBAR_HIDDEN_KEY = 'openorders_sidebar_hidden'
const sidebarHidden = ref(localStorage.getItem(SIDEBAR_HIDDEN_KEY) === '1')

// 移动端（≤768px）：侧栏改抽屉——常驻 DOM 但离画布，汉堡按钮滑出/收起，
// 不受桌面端的 sidebarHidden 影响；桌面端行为保持原样
const MOBILE_QUERY = '(max-width: 768px)'
const isMobile = ref(window.matchMedia(MOBILE_QUERY).matches)
const mobileOpen = ref(false)
let mobileMql = null

function onMobileChange(e) {
  isMobile.value = e.matches
  if (!e.matches) mobileOpen.value = false
}

const asideShown = computed(() => isMobile.value || !sidebarHidden.value)
const toggleShowsExpand = computed(() =>
  isMobile.value ? !mobileOpen.value : sidebarHidden.value)

function toggleSidebar() {
  if (isMobile.value) {
    mobileOpen.value = !mobileOpen.value
    return
  }
  sidebarHidden.value = !sidebarHidden.value
  localStorage.setItem(SIDEBAR_HIDDEN_KEY, sidebarHidden.value ? '1' : '0')
}

// 菜单项内是真 <a> 链接：普通左键 preventDefault 后冒泡给 el-menu 走 SPA 导航；
// Ctrl/Cmd/Shift+点击、中键点击、右键「在新标签页打开」走浏览器原生行为
function onMenuLinkClick(e) {
  if (e.button && e.button !== 0) {
    e.stopPropagation()
    return
  }
  if (e.ctrlKey || e.metaKey || e.shiftKey) {
    e.stopPropagation()
    return
  }
  e.preventDefault()
}

function onLicenseClick(e) {
  if (e.ctrlKey || e.metaKey || e.shiftKey) return
  e.preventDefault()
  router.push('/license')
}

function onMenuSelect() {
  if (isMobile.value) mobileOpen.value = false
}

const pwdDialog = ref(false)
const pwd = reactive({ old: '', next: '' })
const license = ref({ has_license: false })

async function loadLicense() {
  try {
    const resp = await client.get('/api/license/status')
    license.value = resp.data
    // 页面级闸门（同 .NET LicenseGateMiddleware）：锁定且不在授权
    // 设置页时，送到授权过期说明页
    if (resp.data.gate_enabled && resp.data.gate_state !== 'Valid'
      && route.path !== '/license') {
      router.push('/license-expired')
    }
  } catch (e) {
    // 状态读取失败放行（同 .NET），不影响整站渲染
  }
}

onMounted(() => {
  mobileMql = window.matchMedia(MOBILE_QUERY)
  isMobile.value = mobileMql.matches
  mobileMql.addEventListener('change', onMobileChange)
  loadLicense()
})
onBeforeUnmount(() => {
  if (mobileMql) mobileMql.removeEventListener('change', onMobileChange)
})
watch(() => route.path, () => {
  mobileOpen.value = false
  loadLicense()
})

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
  display: flex;
  flex-direction: column;
}
.brand {
  color: #fff;
  font-size: 17px;
  font-weight: 600;
  padding: 16px 20px 10px;
}
.license-box {
  margin: 12px;
  margin-top: auto;
  padding: 10px 12px;
  border: 1px solid #34495e;
  border-radius: 6px;
  color: #bfcbd9;
  cursor: pointer;
  display: flex;
  flex-direction: column;
  gap: 2px;
}
.license-box:hover {
  background: #263445;
}
.license-title {
  font-size: 13px;
}
.lic-danger {
  color: #f56c6c;
}
.lic-warn {
  color: #e6a23c;
}
.lic-ok {
  color: #67c23a;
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

.menu-link {
  display: flex;
  align-items: center;
  align-self: stretch;
  flex: 1;
  color: inherit;
  text-decoration: none;
}
.license-box {
  text-decoration: none;
}
.header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  border-bottom: 1px solid #e4e7ed;
}
.header-left {
  display: flex;
  align-items: center;
  gap: 4px;
}
.sidebar-toggle {
  padding: 6px;
}
.page-title {
  font-size: 16px;
  font-weight: 600;
}
.el-main.main-full {
  padding: 0;
}
.aside-mask {
  position: fixed;
  inset: 0;
  background: rgba(0, 0, 0, 0.45);
  z-index: 1989;
}
@media (max-width: 768px) {
  .aside {
    position: fixed;
    top: 0;
    left: 0;
    bottom: 0;
    height: 100dvh;
    z-index: 1990;
    transform: translateX(-105%);
    transition: transform 0.28s ease;
  }
  .aside.aside-open {
    transform: translateX(0);
    box-shadow: 2px 0 16px rgba(0, 0, 0, 0.35);
  }
  .header {
    padding: 0 8px;
  }
  .header-left {
    flex: 1;
    min-width: 0;
  }
  .page-title {
    white-space: nowrap;
    overflow: hidden;
    text-overflow: ellipsis;
  }
  .user-box {
    flex-shrink: 0;
    gap: 0;
  }
  .username {
    margin-right: 2px;
    font-size: 13px;
  }
  .user-box :deep(.el-button) {
    padding: 6px 5px;
    margin-left: 0;
    font-size: 13px;
  }
  .el-main {
    padding: 12px;
  }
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
