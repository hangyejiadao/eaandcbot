import axios from 'axios'

// 与 FastAPI 同源部署：开发期由 vite 代理 /api 到 127.0.0.1:8899，
// 生产期构建产物由 FastAPI 静态托管，天然同源。登录态是后端下发的
// httponly cookie（openorders_session），前端不持有令牌。
const client = axios.create({
  withCredentials: true,
  timeout: 30000,
})

client.interceptors.response.use(
  (resp) => resp,
  (error) => {
    if (error.response && error.response.status === 401) {
      sessionStorage.removeItem('oo_logged_in')
      if (window.location.pathname !== '/login') {
        const current = window.location.pathname + window.location.search
        const q = current && current !== '/' ? `?redirect=${encodeURIComponent(current)}` : ''
        window.location.href = `/login${q}`
      }
    }
    if (
      error.response &&
      error.response.status === 403 &&
      error.response.data &&
      error.response.data.gate_state &&
      window.location.pathname !== '/license' &&
      window.location.pathname !== '/license-expired'
    ) {
      // 授权闸门锁定：统一跳授权过期说明页（同 .NET 的页面闸门）
      window.location.href = '/license-expired'
    }
    if (
      error.response &&
      error.response.status === 403 &&
      error.response.data &&
      error.response.data.must_change_password &&
      window.location.pathname !== '/force-change-password'
    ) {
      // 初始密码未改：统一跳强制改密页
      window.location.href = '/force-change-password'
    }
    return Promise.reject(error)
  },
)

export default client
