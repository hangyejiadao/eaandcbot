<!-- 邮件投递配置页（SMTP）。密码默认密码框显示，点小眼睛看明文。 -->
<template>
  <div>
    <el-card>
      <template #header>邮件投递配置（SMTP，管理员）</template>
      <el-alert
        v-if="email.source === 'main_db'"
        class="source-note"
        type="success"
        show-icon
        :closable="false"
        title="已读取老系统保存的邮件配置"
      />
      <el-form label-width="90px" class="email-form">
        <el-form-item label="SMTP 主机">
          <el-input v-model="email.host" placeholder="如 smtp.qq.com" />
        </el-form-item>
        <el-form-item label="端口">
          <el-input-number v-model="email.port" :min="1" :max="65535" />
          <el-checkbox v-model="email.use_ssl" class="ssl-box">SSL</el-checkbox>
        </el-form-item>
        <el-form-item label="账号">
          <el-input v-model="email.username" />
        </el-form-item>
        <el-form-item label="密码">
          <el-input
            v-model="email.password"
            type="password"
            show-password
            placeholder="留空 = 不修改"
          />
        </el-form-item>
        <el-form-item label="发件人">
          <el-input v-model="email.from_addr" />
        </el-form-item>
        <el-form-item label="默认收件人">
          <el-input v-model="email.to_addr" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="saveEmail">保存邮件配置</el-button>
          <el-button :loading="testingEmail" @click="testEmail">发送测试邮件</el-button>
          <span class="hint">供定时任务邮件投递与磁盘告警使用；测试邮件发到默认收件人（先保存再测试）</span>
        </el-form-item>
      </el-form>
    </el-card>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage } from 'element-plus'
import client from '../api/client'

const email = reactive({
  host: '', port: 465, use_ssl: true, username: '', password: '',
  from_addr: '', to_addr: '', source: '',
})
const testingEmail = ref(false)

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  try {
    const mail = await client.get('/api/system/email-config')
    Object.assign(email, {
      host: mail.data.host || '', port: mail.data.port || 465,
      use_ssl: mail.data.use_ssl !== false,
      username: mail.data.username || '',
      password: mail.data.password || '',
      from_addr: mail.data.from_addr || '',
      to_addr: mail.data.to_addr || '',
      source: mail.data.source || '',
    })
  } catch (e) {
    ElMessage.error(err(e, '加载邮件配置失败（需要管理员）'))
  }
}

async function saveEmail() {
  try {
    await client.put('/api/system/email-config', email)
    ElMessage.success('邮件配置已保存')
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败（需要管理员）'))
  }
}

async function testEmail() {
  testingEmail.value = true
  try {
    const resp = await client.post('/api/system/email-config/test')
    if (resp.data.ok) {
      ElMessage.success(resp.data.message)
    } else {
      ElMessage.error(`发送失败：${resp.data.message}`)
    }
  } catch (e) {
    ElMessage.error(err(e, '测试发送失败（需要管理员）'))
  } finally {
    testingEmail.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.email-form {
  max-width: 560px;
}
.source-note {
  max-width: 560px;
  margin-bottom: 16px;
}
.ssl-box {
  margin-left: 12px;
}
.hint {
  margin-left: 12px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
</style>
