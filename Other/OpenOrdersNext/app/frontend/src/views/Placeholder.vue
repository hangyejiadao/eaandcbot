<template>
  <el-empty :description="desc">
    <template #image>
      <el-icon :size="64" color="#c0c4cc"><Tools /></el-icon>
    </template>
  </el-empty>
</template>

<script setup>
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { Tools } from '@element-plus/icons-vue'

const route = useRoute()
const desc = computed(
  () =>
    `「${route.meta.title}」在迁移第 ${route.meta.phase} 期接入，` +
    '当前请继续使用旧系统对应页面（功能清单见 MIGRATION_PLAN.md）',
)
</script>
