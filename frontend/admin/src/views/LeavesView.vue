<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { leaveApi, type LeaveApplication, type LeaveApplicationInput } from '../api'
import { useAuthStore } from '../stores/auth'

const auth = useAuthStore()
const items = ref<LeaveApplication[]>([])
const loading = ref(false)
const saving = ref(false)
const dialog = ref(false)
const editing = ref<number | null>(null)
const form = reactive<LeaveApplicationInput>({ startAt: '', endAt: '', reason: '' })
const canApprove = computed(() => auth.user?.permissions?.includes('leave.approve') ?? false)
const statusLabels: Record<LeaveApplication['status'], string> = { Pending: '待审批', Approved: '已批准', Rejected: '已驳回', Cancelled: '已撤销' }

function report(error: unknown) { if (auth.token) ElMessage.error(error instanceof Error ? error.message : '操作失败') }
function statusText(status: LeaveApplication['status']) { return statusLabels[status] }
function toLocalInput(value?: string | null) {
  if (!value) return ''
  const date = new Date(value)
  const pad = (part: number) => String(part).padStart(2, '0')
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}:00`
}
function toUtc(value: string) { return new Date(value).toISOString() }
function formatDate(value?: string | null) { return value ? new Date(value).toLocaleString('zh-CN', { hour12: false }) : '—' }
async function load() {
  loading.value = true
  try { items.value = await leaveApi.list(auth.token) } catch (error) { report(error) } finally { loading.value = false }
}
function open(item?: LeaveApplication) {
  editing.value = item?.id ?? null
  Object.assign(form, { startAt: toLocalInput(item?.startAtUtc), endAt: toLocalInput(item?.endAtUtc), reason: item?.reason ?? '' })
  dialog.value = true
}
async function save() {
  if (!form.startAt || !form.endAt || !form.reason.trim()) { ElMessage.warning('请完整填写起止时间和请假事由'); return }
  if (new Date(form.startAt) >= new Date(form.endAt)) { ElMessage.warning('结束时间必须晚于开始时间'); return }
  saving.value = true
  try {
    const data = { startAt: toUtc(form.startAt), endAt: toUtc(form.endAt), reason: form.reason.trim() }
    if (editing.value === null) await leaveApi.create(auth.token, data)
    else await leaveApi.update(auth.token, editing.value, data)
    dialog.value = false
    ElMessage.success(editing.value === null ? '请假申请已提交' : '申请已更新')
    await load()
  } catch (error) { report(error) } finally { saving.value = false }
}
async function cancel(item: LeaveApplication) {
  try { await ElMessageBox.confirm('确定撤销这条待审批的请假申请吗？', '撤销申请', { type: 'warning' }) } catch { return }
  try { await leaveApi.cancel(auth.token, item.id); ElMessage.success('申请已撤销'); await load() } catch (error) { report(error) }
}
async function approve(item: LeaveApplication) {
  try { await ElMessageBox.confirm(`批准 ${item.applicantName} 的请假申请？`, '审批确认', { type: 'warning' }) } catch { return }
  try { await leaveApi.approve(auth.token, item.id); ElMessage.success('申请已批准'); await load() } catch (error) { report(error) }
}
async function reject(item: LeaveApplication) {
  let note: string
  try {
    const result = await ElMessageBox.prompt('请填写驳回意见', '驳回申请', { inputType: 'textarea', inputValidator: value => !!value?.trim() || '驳回意见不能为空', confirmButtonText: '确认驳回', cancelButtonText: '取消' })
    note = String(result.value).trim()
  } catch { return }
  try { await leaveApi.reject(auth.token, item.id, note); ElMessage.success('申请已驳回'); await load() } catch (error) { report(error) }
}
onMounted(load)
</script>

<template>
  <div>
    <div class="page-heading"><div><div class="section-kicker">WORKSPACE / 工作空间</div><h1>请假管理</h1><p>提交请假申请，并查看申请状态或处理待审批事项。</p></div><el-button type="primary" @click="open()">发起请假</el-button></div>
    <section class="panel tasks-panel">
      <el-table :data="items" v-loading="loading" empty-text="暂无请假申请">
        <el-table-column v-if="canApprove" prop="applicantName" label="申请人" min-width="110" />
        <el-table-column label="开始时间" min-width="170"><template #default="{ row }">{{ formatDate(row.startAtUtc) }}</template></el-table-column>
        <el-table-column label="结束时间" min-width="170"><template #default="{ row }">{{ formatDate(row.endAtUtc) }}</template></el-table-column>
        <el-table-column prop="reason" label="请假事由" min-width="180" show-overflow-tooltip />
        <el-table-column label="状态" width="100"><template #default="{ row }"><el-tag :type="row.status === 'Approved' ? 'success' : row.status === 'Rejected' ? 'danger' : row.status === 'Pending' ? 'warning' : 'info'">{{ statusText(row.status) }}</el-tag></template></el-table-column>
        <el-table-column label="审批意见" min-width="140" show-overflow-tooltip><template #default="{ row }">{{ row.reviewNote || '—' }}</template></el-table-column>
        <el-table-column label="操作" min-width="190" fixed="right"><template #default="{ row }">
          <template v-if="row.status === 'Pending' && row.userId === auth.user?.id"><el-button link type="primary" @click="open(row)">编辑</el-button><el-button link type="danger" @click="cancel(row)">撤销</el-button></template>
          <template v-else-if="canApprove && row.status === 'Pending'"><el-button link type="success" @click="approve(row)">批准</el-button><el-button link type="danger" @click="reject(row)">驳回</el-button></template>
          <span v-else class="muted">{{ row.reviewerName ? `审批人：${row.reviewerName}` : '—' }}</span>
        </template></el-table-column>
      </el-table>
    </section>
    <el-dialog v-model="dialog" :title="editing === null ? '发起请假申请' : '编辑请假申请'" width="560px" :close-on-click-modal="false">
      <el-form label-position="top" @submit.prevent="save">
        <el-form-item label="开始时间" required><el-date-picker v-model="form.startAt" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" format="YYYY-MM-DD HH:mm" placeholder="选择开始时间" style="width: 100%" /></el-form-item>
        <el-form-item label="结束时间" required><el-date-picker v-model="form.endAt" type="datetime" value-format="YYYY-MM-DDTHH:mm:ss" format="YYYY-MM-DD HH:mm" placeholder="选择结束时间" style="width: 100%" /></el-form-item>
        <el-form-item label="请假事由" required><el-input v-model="form.reason" type="textarea" :rows="4" maxlength="1000" show-word-limit placeholder="请说明请假原因" /></el-form-item>
      </el-form>
      <template #footer><el-button @click="dialog = false">取消</el-button><el-button type="primary" :loading="saving" @click="save">提交</el-button></template>
    </el-dialog>
  </div>
</template>
