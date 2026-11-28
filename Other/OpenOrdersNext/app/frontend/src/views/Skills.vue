<template>
  <div>
    <el-card>
      <template #header>
        Skill 管理（提示词预设，AI 定时任务可选用，执行时作系统提示词注入）
        <el-button class="fr" type="primary" @click="openDialog()">添加 Skill</el-button>
      </template>
      <el-table :data="skills" stripe empty-text="暂无 Skill">
        <el-table-column prop="name" label="名称" width="220" />
        <el-table-column label="提示词预览">
          <template #default="{ row }">{{ preview(row.content) }}</template>
        </el-table-column>
        <el-table-column label="启用" width="80">
          <template #default="{ row }">
            <el-tag v-if="row.enabled" type="success">启用</el-tag>
            <el-tag v-else type="info">停用</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="140">
          <template #default="{ row }">
            <el-button text @click="openDialog(row)">编辑</el-button>
            <el-button text type="danger" @click="remove(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>

    <el-dialog v-model="dialog" :title="form.id ? '编辑 Skill' : '添加 Skill'" width="560px">
      <el-form label-width="90px">
        <el-form-item label="名称">
          <el-input v-model="form.name" placeholder="如 黄金分析师" />
        </el-form-item>
        <el-form-item label="提示词">
          <el-input
            v-model="form.content"
            type="textarea"
            :rows="10"
            placeholder="作为系统提示词注入给模型的内容"
          />
        </el-form-item>
        <el-form-item label="启用">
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

const skills = ref([])
const dialog = ref(false)
const form = reactive({
  id: null, name: '', content: '', enabled: true,
})

function err(e, fallback) {
  return (e.response && e.response.data && e.response.data.detail) || fallback
}

function preview(content) {
  const text = (content || '').replace(/\s+/g, ' ')
  return text.length > 80 ? `${text.slice(0, 80)}…` : text
}

async function load() {
  const resp = await client.get('/api/skills')
  skills.value = resp.data
}

function openDialog(row) {
  if (row) {
    Object.assign(form, {
      id: row.id, name: row.name, content: row.content,
      enabled: row.enabled === 1 || row.enabled === true,
    })
  } else {
    Object.assign(form, {
      id: null, name: '', content: '', enabled: true,
    })
  }
  dialog.value = true
}

async function save() {
  try {
    if (form.id) {
      await client.put(`/api/skills/${form.id}`, form)
    } else {
      await client.post('/api/skills', form)
    }
    ElMessage.success('已保存')
    dialog.value = false
    await load()
  } catch (e) {
    ElMessage.error(err(e, '保存失败'))
  }
}

async function remove(row) {
  await ElMessageBox.confirm(`删除 Skill「${row.name}」？`, '确认', {
    type: 'warning',
  })
  await client.delete(`/api/skills/${row.id}`)
  await load()
}

onMounted(load)
</script>

<style scoped>
.fr {
  float: right;
}
</style>
