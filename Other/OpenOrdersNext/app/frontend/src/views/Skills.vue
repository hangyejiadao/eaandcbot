<template>
  <div>
    <el-card>
      <template #header>
        Skill 管理（提示词预设，AI 定时任务可选用，执行时作系统提示词注入）
        <span class="fr">
          <el-button :loading="importing" @click="pickImportFile">导入</el-button>
          <el-button :disabled="!skills.length" @click="exportAll">导出全部</el-button>
          <el-button type="primary" @click="openDialog()">添加 Skill</el-button>
        </span>
        <input
          ref="fileInput"
          type="file"
          accept=".json,.md,.markdown,.txt"
          multiple
          class="hidden-file"
          @change="onImportFiles"
        />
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
        <el-table-column label="操作" width="200">
          <template #default="{ row }">
            <el-button text @click="exportOne(row)">导出</el-button>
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
import {
  buildSkillExport, parseSkillFile, planSkillImport,
} from '../utils/skillTransfer'

const skills = ref([])
const dialog = ref(false)
const importing = ref(false)
const fileInput = ref(null)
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

function downloadJson(data, fileName) {
  const blob = new Blob([JSON.stringify(data, null, 2)], {
    type: 'application/json;charset=utf-8',
  })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = fileName
  a.click()
  URL.revokeObjectURL(url)
}

function dateStamp() {
  const d = new Date()
  const pad = (n) => String(n).padStart(2, '0')
  return `${d.getFullYear()}${pad(d.getMonth() + 1)}${pad(d.getDate())}`
}

function exportAll() {
  downloadJson(buildSkillExport(skills.value), `openorders-skills-${dateStamp()}.json`)
  ElMessage.success(`已导出 ${skills.value.length} 个 Skill`)
}

function exportOne(row) {
  const safeName = String(row.name || 'skill').replace(/[\\/:*?"<>|]/g, '_')
  downloadJson(buildSkillExport([row]), `skill-${safeName}.json`)
}

function pickImportFile() {
  if (fileInput.value) fileInput.value.click()
}

// 导入：支持本系统导出的 JSON（全部/单个）、技能数组 JSON，
// 以及 .md/.txt 提示词文件（SKILL.md frontmatter 的 name/
// description 会一并读入）。与现有同名同内容跳过，同名不同
// 内容自动改名「名称 (导入)」，不覆盖现有 Skill。
async function onImportFiles(event) {
  const files = Array.from(event.target.files || [])
  event.target.value = ''
  if (!files.length) return
  importing.value = true
  try {
    const incoming = []
    const errors = []
    for (const file of files) {
      try {
        const text = await file.text()
        incoming.push(...parseSkillFile(text, file.name))
      } catch (e) {
        errors.push(`${file.name}：${e.message || '解析失败'}`)
      }
    }
    if (!incoming.length) {
      ElMessage.error(errors.join('；') || '没有可导入的 Skill')
      return
    }
    const plan = planSkillImport(incoming, skills.value)
    let created = 0
    for (const skill of plan.toCreate) {
      try {
        await client.post('/api/skills', skill)
        created += 1
      } catch (e) {
        errors.push(`${skill.name}：${err(e, '导入失败')}`)
      }
    }
    await load()
    const parts = [`导入 ${created} 个`]
    if (plan.renamed) parts.push(`同名改名 ${plan.renamed} 个`)
    if (plan.skipped) parts.push(`跳过重复 ${plan.skipped} 个`)
    if (errors.length) {
      ElMessage.warning(`${parts.join('，')}；失败：${errors.join('；')}`)
    } else {
      ElMessage.success(parts.join('，'))
    }
  } finally {
    importing.value = false
  }
}

onMounted(load)
</script>

<style scoped>
.fr {
  float: right;
  display: flex;
  gap: 8px;
}
.hidden-file {
  display: none;
}
</style>
