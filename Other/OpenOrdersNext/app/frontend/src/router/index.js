import { createRouter, createWebHistory } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import MainLayout from '../layout/MainLayout.vue'
import Login from '../views/Login.vue'
import ForceChangePassword from '../views/ForceChangePassword.vue'
import Positions from '../views/Positions.vue'
import Configs from '../views/Configs.vue'
import Trade from '../views/Trade.vue'
import TradeApprovals from '../views/TradeApprovals.vue'
import ApprovalRecords from '../views/ApprovalRecords.vue'
import ApprovalRules from '../views/ApprovalRules.vue'
import ApprovalPushConfig from '../views/ApprovalPushConfig.vue'
import TradeConfig from '../views/TradeConfig.vue'
import PriceAlerts from '../views/PriceAlerts.vue'
import Strategies from '../views/Strategies.vue'
import AutoTrade from '../views/AutoTrade.vue'
import AutoTradeLlm from '../views/AutoTradeLlm.vue'
import EaComm from '../views/EaComm.vue'
import OrderRecords from '../views/OrderRecords.vue'
import Mt5Accounts from '../views/Mt5Accounts.vue'
import AiAssistant from '../views/AiAssistant.vue'
import AiProviders from '../views/AiProviders.vue'
import McpConfigs from '../views/McpConfigs.vue'
import Skills from '../views/Skills.vue'
import AiTasks from '../views/AiTasks.vue'
import ScheduledMessages from '../views/ScheduledMessages.vue'
import Users from '../views/Users.vue'
import RequestLogs from '../views/RequestLogs.vue'
import LogMcp from '../views/LogMcp.vue'
import AppLogs from '../views/AppLogs.vue'
import ServerInfo from '../views/ServerInfo.vue'
import EmailConfig from '../views/EmailConfig.vue'
import ImageBedConfig from '../views/ImageBedConfig.vue'
import License from '../views/License.vue'
import LicenseExpired from '../views/LicenseExpired.vue'
import PortForwards from '../views/PortForwards.vue'
import Weixin from '../views/Weixin.vue'
import Market from '../views/Market.vue'
import Chanlun from '../views/Chanlun.vue'
import Factors from '../views/Factors.vue'
import IndicatorAnalysis from '../views/IndicatorAnalysis.vue'
import CrossAlerts from '../views/CrossAlerts.vue'
import GoldDashboard from '../views/GoldDashboard.vue'
import Placeholder from '../views/Placeholder.vue'

// 路由与旧 OpenOrders 的页面一一对应（见 MIGRATION_PLAN.md 功能映射）。
// phase = 迁移期次：一期已接真实接口，其余先占位、按期次逐个替换。
const pages = [
  { path: 'positions', title: '持仓', phase: 1, component: Positions },
  { path: 'configs', title: 'SuperEa 策略配置', phase: 1, component: Configs },
  { path: 'trade', title: '开仓', phase: 2, component: Trade },
  { path: 'approvals', title: '开仓审批', phase: 2, component: TradeApprovals },
  { path: 'approval-records', title: '推送记录', phase: 2, component: ApprovalRecords },
  { path: 'approval-rules', title: '策略参数配置', phase: 2, component: ApprovalRules },
  { path: 'approval-push-config', title: '推送配置', phase: 2, component: ApprovalPushConfig },
  { path: 'trade-config', title: '交易配置', phase: 2, component: TradeConfig },
  { path: 'strategies', title: '交易策略', phase: 2, component: Strategies },
  { path: 'autotrade', title: '自动交易', phase: 2, component: AutoTrade },
  { path: 'autotrade-llm', title: '自动交易（大模型）', phase: 6, component: AutoTradeLlm },
  { path: 'mt5-accounts', title: 'MT5 账号', phase: 2, component: Mt5Accounts },
  { path: 'ea-comm', title: 'EA 通信', phase: 2, component: EaComm },
  { path: 'price-alerts', title: '价格提醒', phase: 2, component: PriceAlerts },
  { path: 'order-records', title: '交易订单记录', phase: 2, component: OrderRecords },
  { path: 'market', title: '行情分析（TradeX）', phase: 6, component: Market, fullBleed: true },
  { path: 'chanlun', title: '缠论研判台', phase: 6, component: Chanlun, fullBleed: true },
  { path: 'factors', title: '多因子看板', phase: 6, component: Factors },
  { path: 'indicator-analysis', title: '指标分析', phase: 6, component: IndicatorAnalysis },
  { path: 'cross-alerts', title: '金叉死叉提醒', phase: 6, component: CrossAlerts },
  { path: 'gold', title: '黄金看板', phase: 4, component: GoldDashboard },
  { path: 'ai-chat', title: 'AI 助手', phase: 3, component: AiAssistant },
  { path: 'ai-config', title: 'AI 配置', phase: 3, component: AiProviders },
  { path: 'mcp-configs', title: 'MCP 配置', phase: 3, component: McpConfigs },
  { path: 'skills', title: 'Skill 管理', phase: 3, component: Skills },
  { path: 'ai-tasks', title: 'AI 定时任务', phase: 3, component: AiTasks },
  { path: 'scheduled-messages', title: '定时任务', phase: 3, component: ScheduledMessages },
  { path: 'weixin', title: '微信', phase: 5, component: Weixin },
  { path: 'license', title: '授权设置', phase: 5, component: License },
  { path: 'port-forwards', title: '端口转发', phase: 5, component: PortForwards },
  { path: 'users', title: '账号用户', phase: 4, component: Users },
  { path: 'log-mcp', title: '日志 MCP 配置', phase: 4, component: LogMcp },
  { path: 'app-logs', title: '应用日志', phase: 4, component: AppLogs },
  { path: 'request-logs', title: '请求日志', phase: 4, component: RequestLogs },
  { path: 'server-info', title: '服务器信息', phase: 4, component: ServerInfo },
  { path: 'email-config', title: '邮件配置', phase: 4, component: EmailConfig },
  { path: 'image-bed-config', title: '图床配置', phase: 4, component: ImageBedConfig },
]

const routes = [
  { path: '/login', name: 'login', component: Login },
  {
    path: '/force-change-password',
    name: 'force-change-password',
    component: ForceChangePassword,
  },
  {
    path: '/license-expired',
    name: 'license-expired',
    component: LicenseExpired,
  },
  {
    path: '/',
    component: MainLayout,
    redirect: '/positions',
    children: pages.map((p) => ({
      path: p.path,
      name: p.path,
      component: p.component || Placeholder,
      meta: { title: p.title, phase: p.phase, fullBleed: !!p.fullBleed },
    })),
  },
]

const router = createRouter({
  history: createWebHistory(),
  routes,
})

router.beforeEach(async (to) => {
  const auth = useAuthStore()
  if (to.path !== '/login' && !auth.loggedIn) {
    const redirect = to.fullPath && to.fullPath !== '/' ? to.fullPath : ''
    return redirect ? { path: '/login', query: { redirect } } : '/login'
  }
  if (auth.loggedIn && !auth.meLoaded) {
    // 刷新后 store 是空的，先向服务端确认一次登录状态（含强制改密标记）
    try {
      await auth.fetchMe()
    } catch (e) {
      await auth.logout()
      const redirect = to.fullPath && to.fullPath !== '/' ? to.fullPath : ''
      return redirect ? { path: '/login', query: { redirect } } : '/login'
    }
  }
  // 初始密码未改：除改密页外一律先送去改密（服务端中间件同样拦截）
  if (auth.loggedIn && auth.mustChangePassword
      && to.path !== '/force-change-password') {
    return '/force-change-password'
  }
  if (to.path === '/force-change-password' && !auth.mustChangePassword) {
    return '/positions'
  }
  if (to.path === '/login' && auth.loggedIn) {
    if (auth.mustChangePassword) return '/force-change-password'
    const rawRedirect = typeof to.query.redirect === 'string' ? to.query.redirect : ''
    if (rawRedirect.startsWith('/') && !rawRedirect.startsWith('//')) {
      return rawRedirect
    }
    return '/positions'
  }
  return true
})

export default router
