import { defineStore } from 'pinia'
import client from '../api/client'

// 登录态以服务端的 httponly cookie 为准；这里的标记只用于路由守卫，
// 真正的鉴权失败由 api/client 的 401 拦截器兜底跳回登录页。
export const useAuthStore = defineStore('auth', {
  state: () => ({
    loggedIn: sessionStorage.getItem('oo_logged_in') === '1',
    username: '',
    isAdmin: false,
    // 引导管理员仍在用初始密码时为 true，守卫强制先去改密页
    mustChangePassword: false,
    meLoaded: false,
  }),
  actions: {
    async fetchMe() {
      const { data } = await client.get('/api/me')
      this.username = data.username || ''
      this.isAdmin = !!data.is_admin
      this.mustChangePassword = !!data.must_change_password
      this.meLoaded = true
      return data
    },
    async login(username, password) {
      await client.post('/api/login', { username, password })
      this.loggedIn = true
      sessionStorage.setItem('oo_logged_in', '1')
      await this.fetchMe()
    },
    async logout() {
      try {
        await client.post('/api/logout')
      } catch (e) {
        // cookie 已失效时同样视为已退出
      }
      this.loggedIn = false
      this.username = ''
      this.isAdmin = false
      this.mustChangePassword = false
      this.meLoaded = false
      sessionStorage.removeItem('oo_logged_in')
    },
  },
})
