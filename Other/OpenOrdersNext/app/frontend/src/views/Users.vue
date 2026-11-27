<template>
  <div>
    <el-card class="block">
      <template #header>
        账号用户（仅管理员可见本页操作）
        <el-button class="fr" type="primary" @click="openDialog()">新建用户</el-button>
      </template>
      <el-table :data="users" stripe empty-text="暂无用户（当前仅环境变量引导管理员 admin）">
        <el-table-column prop="username" label="用户名" width="180" />
        <el-table-column label="角色" width="110">
          <template #default="{ row }">
            <el-tag v-if="row.role === 'admin'" type="warning">管理员</el-tag>
            <el-tag v-else type="info">普通用户</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="启用" width="90">
          <template #default="{ row }">
            <el-tag v-if="row.enabled" type="success">启用</el-tag>
            <el-tag v-else type="info">停用</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="created_at" label="创建时间" width="180" />
        <el-table-column label="操作" width="180">
          <template #default="{ row }">
            <el-button text @click="openDialog(row)">编辑</el-button>
            <el-button text type="danger" @click="remove(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
      <el-alert
        class="note"
        type="info"
        show-icon
        :closable="false"
        title="引导管理员 admin 的密码由环境变量 OPENORDERS_ADMIN_PASSWORD 管理，不在本页范围内；普通用户改密后旧会话立即失效。"
      />
    </el-card>

    <el-card>
      <template #header>修改我的密码</template>
      <el-form label-width="90px" class="pwd-form">
        <el-form-item label="原密码">
          <el-input v-model="pwd.old" type="password" show-password />
        </el-form-item>
        <el-form-item label="新密码">
          <el-input v-model="pwd.next" type="password" show-password />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="changePassword">修改密码</el-button>
          <span class="hint">引导管理员会提示去改环境变量</span>
        </el-form-item>
      </el-form>
    </el-card>

    <el-dialog v-model="dialog" :title="form.id ? '编辑用户' : '新建用户'" width="460px">
      <el-form label-width="80px">
        <el-form-item label="用户名">
          <el-input v-model="form.username" :disabled="!!form.id" />
        </el-form-item>
        <el-form-item label="密码">
          <el-input
            v-model="form.password"
            type="password"
            show-password
            :placeholder="form.id ? '留空 = 不重置' : '至少 6 位'"
          />
        </el-form-item>
        <el-form-item label="角色">
          <el-radio-group v-model="form.role">
            <el-radio value="user">普通用户</el-radio>
            <el-radio value="admin">管理员</el-radio>
          </el-radio-group>
        </el-form-item>
        <el-form-item v-if="form.id" label="启用">
          <el-switch v-model="form.enabled" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialog = false">取消</el-button>
        <el-button type="primary" @click="save">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup>
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import client from '../api/client'

const users = ref([])
const dialog = ref(false)
const form = reactive({
  id: null, username: '', password: '', role: 'user', enabled: true,
})
const pwd = reactive({ old: '', next: '' })

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

async function load() {
  const resp = await client.get('/api/users')
  users.value = resp.data
}

function openDialog(row) {
  if (row) {
    Object.assign(form, {
      id: row.id, username: row.username, password: '',
      role: row.role, enabled: row.enabled === 1,
    })
  } else {
    Object.assign(form, {
      id: null, username: '', password: '', role: 'user', enabled: true,
    })
  }
  dialog.value = true
}

async function save() {
  try {
    if (form.id) {
      await client.put(`/api/users/${form.id}`, form)
    } else {
      await client.post('/api/users', form)
    }
    ElMessage.success('已保存')
    dialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function remove(row) {
  await ElMessageBox.confirm(`删除用户「${row.username}」？`, '确认', {
    type: 'warning',
  })
  try {
    await client.delete(`/api/users/${row.id}`)
    await load()
  } catch (e) {
    ElMessage.error(err(e, '删除失败'))
  }
}

async function changePassword() {
  try {
    await client.post('/api/users/me/password', {
      old_password: pwd.old, new_password: pwd.next,
    })
    ElMessage.success('密码已修改，请重新登录')
    pwd.old = ''
    pwd.next = ''
  } catch (e) {
    ElMessage.error(err(e, '修改失败'))
  }
}

onMounted(load)
</script>

<style scoped>
.block {
  margin-bottom: 16px;
}
.fr {
  float: right;
}
.note {
  margin-top: 16px;
}
.pwd-form {
  max-width: 460px;
}
.hint {
  margin-left: 12px;
  color: var(--el-text-color-secondary);
  font-size: 12px;
}
</style>
