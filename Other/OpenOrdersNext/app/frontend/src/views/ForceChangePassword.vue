<template>
  <div class="force-wrap">
    <el-card class="force-card">
      <h2>修改初始密码</h2>
      <p class="hint">
        当前登录用的是安装时生成的初始密码，必须先修改才能使用系统。
        修改后初始密码即失效，请牢记新密码。
      </p>
      <el-form @submit.prevent="onSubmit">
        <el-form-item>
          <el-input
            v-model="oldPassword"
            type="password"
            placeholder="原密码（初始密码）"
            show-password
            @keyup.enter="onSubmit"
          />
        </el-form-item>
        <el-form-item>
          <el-input
            v-model="newPassword"
            type="password"
            placeholder="新密码（至少 6 位）"
            show-password
            @keyup.enter="onSubmit"
          />
        </el-form-item>
        <el-form-item>
          <el-input
            v-model="confirmPassword"
            type="password"
            placeholder="再次输入新密码"
            show-password
            @keyup.enter="onSubmit"
          />
        </el-form-item>
        <el-alert v-if="error" :title="error" type="error" show-icon class="err" />
        <el-button type="primary" :loading="loading" class="submit" @click="onSubmit">
          修改密码
        </el-button>
        <el-button class="logout" @click="onLogout">退出登录</el-button>
      </el-form>
    </el-card>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import client from '../api/client'
import { useAuthStore } from '../stores/auth'

const router = useRouter()
const auth = useAuthStore()
const oldPassword = ref('')
const newPassword = ref('')
const confirmPassword = ref('')
const loading = ref(false)
const error = ref('')

async function onSubmit() {
  error.value = ''
  if (newPassword.value.length < 6) {
    error.value = '新密码至少 6 位'
    return
  }
  if (newPassword.value !== confirmPassword.value) {
    error.value = '两次输入的新密码不一致'
    return
  }
  loading.value = true
  try {
    await client.post('/api/users/me/password', {
      old_password: oldPassword.value,
      new_password: newPassword.value,
    })
    await auth.fetchMe()
    ElMessage.success('密码已修改')
    router.push('/positions')
  } catch (e) {
    error.value =
      (e.response && e.response.data && e.response.data.detail) || '修改失败'
  } finally {
    loading.value = false
  }
}

async function onLogout() {
  await auth.logout()
  router.push('/login')
}
</script>

<style scoped>
.force-wrap {
  height: 100vh;
  display: flex;
  align-items: center;
  justify-content: center;
  background: #f2f3f5;
}
.force-card {
  width: 380px;
  max-width: calc(100vw - 32px);
}
.hint {
  color: #606266;
  font-size: 13px;
  line-height: 1.6;
  margin: 0 0 16px;
}
.err {
  margin-bottom: 12px;
}
.submit {
  width: 100%;
}
.logout {
  width: 100%;
  margin: 10px 0 0;
}
</style>
