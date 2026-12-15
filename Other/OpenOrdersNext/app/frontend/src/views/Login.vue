<template>
  <div class="login-wrap">
    <el-card class="login-card">
      <h2>OpenOrders 登录</h2>
      <el-form @submit.prevent="onSubmit">
        <el-form-item>
          <el-input
            v-model="username"
            placeholder="用户名（引导管理员为 admin，可留空）"
            @keyup.enter="onSubmit"
          />
        </el-form-item>
        <el-form-item>
          <el-input
            v-model="password"
            type="password"
            placeholder="密码"
            show-password
            @keyup.enter="onSubmit"
          />
        </el-form-item>
        <el-alert v-if="error" :title="error" type="error" show-icon class="err" />
        <el-button type="primary" :loading="loading" class="submit" @click="onSubmit">
          登录
        </el-button>
      </el-form>
    </el-card>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'

const router = useRouter()
const route = useRoute()
const auth = useAuthStore()
const username = ref('')
const password = ref('')
const loading = ref(false)
const error = ref('')

async function onSubmit() {
  error.value = ''
  loading.value = true
  try {
    await auth.login(username.value, password.value)
    if (auth.mustChangePassword) {
      router.push('/force-change-password')
    } else {
      const rawRedirect = typeof route.query.redirect === 'string' ? route.query.redirect : ''
      const target = rawRedirect.startsWith('/') && !rawRedirect.startsWith('//')
        ? rawRedirect
        : '/positions'
      router.push(target)
    }
  } catch (e) {
    error.value =
      (e.response && e.response.data && e.response.data.detail) || '登录失败'
  } finally {
    loading.value = false
  }
}
</script>

<style scoped>
.login-wrap {
  height: 100vh;
  display: flex;
  align-items: center;
  justify-content: center;
  background: #f2f3f5;
}
.login-card {
  width: 360px;
  max-width: calc(100vw - 32px);
}
.err {
  margin-bottom: 12px;
}
.submit {
  width: 100%;
}
</style>
