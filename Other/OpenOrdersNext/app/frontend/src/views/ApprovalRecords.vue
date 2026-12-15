<template>
  <div class="approval-records-page">
    <el-card>
      <template #header>
        <div class="card-head">
          <div class="head-left">
            <span>推送与审批记录</span>
            <el-radio-group v-model="statusFilter" size="small" @change="load">
              <el-radio-button value="">全部</el-radio-button>
              <el-radio-button value="pending">待审批</el-radio-button>
              <el-radio-button value="approved">已开仓</el-radio-button>
              <el-radio-button value="rejected">已拒绝</el-radio-button>
              <el-radio-button value="expired">已过期</el-radio-button>
              <el-radio-button value="failed">失败</el-radio-button>
            </el-radio-group>
            <el-input
              v-model="symbolFilter"
              placeholder="按品种过滤"
              clearable
              size="small"
              class="w140"
            />
          </div>
          <div class="head-actions">
            <el-button size="small" @click="$router.push('/approval-push-config')">推送配置</el-button>
            <el-button size="small" :loading="loading" @click="load">刷新</el-button>
          </div>
        </div>
      </template>

      <el-table :data="filteredList" stripe empty-text="暂无推送记录">
        <el-table-column type="expand">
          <template #default="{ row }">
            <div class="detail-box">
              <p><b>触发说明：</b>{{ row.reason || '—' }}</p>
              <p><b>推送结果：</b>{{ row.notify_status || '—' }}</p>
              <p><b>审批备注：</b>{{ row.decision_note || '—' }}</p>
              <p v-if="row.executed_lot">
                <b>执行参数：</b>{{ row.executed_lot }} 手 / SL {{ row.executed_sl }} / TP {{ row.executed_tp || '不设' }}
              </p>
              <p v-if="row.ea_request"><b>EA 请求：</b><code>{{ row.ea_request }}</code></p>
              <p v-if="row.ea_response"><b>EA 应答：</b><code>{{ row.ea_response }}</code></p>
              <p v-if="row.trade_order_record_id"><b>订单记录编号：</b>#{{ row.trade_order_record_id }}</p>
              <p v-if="row.error"><b>错误信息：</b><span class="danger">{{ row.error }}</span></p>
            </div>
          </template>
        </el-table-column>
        <el-table-column prop="id" label="#" width="65" />
        <el-table-column label="状态" width="115">
          <template #default="{ row }">
            <el-tag :type="statusTag(row.status)" size="small">{{ statusLabel(row.status) }}</el-tag>
          </template>
        </el-table-column>
        <el-table-column label="品种 / 周期" width="120">
          <template #default="{ row }">{{ row.symbol }} · {{ row.timeframe }}</template>
        </el-table-column>
        <el-table-column label="方向" width="80">
          <template #default="{ row }">
            <el-tag :type="row.direction === 'buy' ? 'success' : 'danger'" size="small">
              {{ row.direction === 'buy' ? '买入' : '卖出' }}
            </el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="pattern_label" label="触发条件" width="160" />
        <el-table-column prop="rule_name" label="规则名称" min-width="140" />
        <el-table-column label="建议参数" width="215">
          <template #default="{ row }">
            {{ row.lot }}手 · 价{{ row.suggested_entry }} · SL {{ row.stop_loss }} · TP {{ row.take_profit || '无' }}
          </template>
        </el-table-column>
        <el-table-column prop="notify_status" label="推送状态" min-width="160" show-overflow-tooltip />
        <el-table-column prop="created_at" label="触发时间" width="160" />
        <el-table-column label="裁决 / 操作人" width="170">
          <template #default="{ row }">
            <span v-if="row.decided_at">{{ row.decided_at }}（{{ row.decided_by || '-' }}）</span>
            <span v-else>—</span>
          </template>
        </el-table-column>
        <el-table-column label="操作" width="160" fixed="right">
          <template #default="{ row }">
            <el-button text type="primary" @click="goApproval(row)">
              {{ row.status === 'pending' ? '去审批' : '查看详情' }}
            </el-button>
            <el-button text @click="copyLink(row)">复制链接</el-button>
          </template>
        </el-table-column>
      </el-table>
    </el-card>
  </div>
</template>

<script setup>
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import client from '../api/client'
import { copyText } from '../utils/clipboard'
import { buildApprovalUrl, errText, statusLabel, statusTag } from '../utils/approvals'

const router = useRouter()

const statusFilter = ref('')
const symbolFilter = ref('')
const list = ref([])
const loading = ref(false)
const effectiveBaseUrl = ref('')

const filteredList = computed(() => {
  const kw = symbolFilter.value.trim().toUpperCase()
  if (!kw) return list.value
  return list.value.filter((x) => (x.symbol || '').toUpperCase().includes(kw))
})

async function load() {
  loading.value = true
  try {
    const [recResp, setResp] = await Promise.all([
      client.get('/api/trade-approvals', {
        params: { status: statusFilter.value, limit: 200 },
      }),
      client.get('/api/trade-approvals/settings'),
    ])
    list.value = Array.isArray(recResp.data) ? recResp.data : []
    effectiveBaseUrl.value = (setResp.data && setResp.data.effective_base_url) || window.location.origin
  } catch (e) {
    ElMessage.error(errText(e, '加载推送记录失败'))
  } finally {
    loading.value = false
  }
}

function goApproval(row) {
  router.push({ path: '/approvals', query: { id: row.id, uid: row.approval_uid } })
}

async function copyLink(row) {
  const ok = await copyText(buildApprovalUrl(row, effectiveBaseUrl.value))
  if (ok) ElMessage.success('审批跳转链接已复制')
  else ElMessage.warning('复制失败')
}

onMounted(load)
</script>

<style scoped>
.card-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
}
.head-left {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px;
}
.head-actions {
  display: flex;
  align-items: center;
  gap: 8px;
}
.w140 {
  width: 140px;
}
.detail-box {
  padding: 6px 14px;
  line-height: 1.7;
}
.detail-box p {
  margin: 2px 0;
}
.danger {
  color: var(--el-color-danger);
}
</style>
