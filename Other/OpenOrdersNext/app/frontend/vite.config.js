import vue from '@vitejs/plugin-vue'
import { defineConfig } from 'vite'

// 开发期把 /api 代理到本机 FastAPI（默认 8899）；生产构建产物由
// FastAPI 静态托管、同源直连，不需要代理。
export default defineConfig({
  plugins: [vue()],
  server: {
    proxy: {
      '/api': 'http://127.0.0.1:8899',
      '/tradex': 'http://127.0.0.1:8899',
      '/chanlun-app': 'http://127.0.0.1:8899',
    },
  },
})
