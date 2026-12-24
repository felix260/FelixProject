<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { Plus, Refresh } from '@element-plus/icons-vue'
import { taskApi, type Task, type TaskInput } from '../api'
import { useAuthStore } from '../stores/auth'
import { formatDate } from '../utils'
const auth = useAuthStore()
const items = ref<Task[]>([])
const total = ref(0)
const page = ref(1)
const pageSize = ref(10)
const loading = ref(false)
const saving = ref(false)
const dialog = ref(false)
const editing = ref<number | null>(null)
const form = reactive<TaskInput>({ title: '', description: '', isCompleted: false })
function report(error: unknown) { if (auth.token) ElMessage.error(error instanceof Error ? error.message : '操作失败') }
async function load() {
  loading.value = true
  try { const result = await taskApi.list(auth.token, page.value, pageSize.value); items.value = result.items; total.value = result.total }
  catch (error) { report(error) }
  finally { loading.value = false }
}
function open(task?: Task) {
  editing.value = task?.id ?? null
  Object.assign(form, { title: task?.title ?? '', description: task?.description ?? '', isCompleted: task?.isCompleted ?? false })
  dialog.value = true
}
async function save() {
  if (!form.title.trim()) { ElMessage.warning('请输入任务标题'); return }
  saving.value = true
  const data = { ...form, title: form.title.trim(), description: form.description.trim() }
  try {
    if (editing.value !== null) await taskApi.update(auth.token, editing.value, data)
    else { await taskApi.create(auth.token, data); page.value = 1 }
    dialog.value = false; ElMessage.success(editing.value !== null ? '任务已更新' : '任务已创建'); await load()
  } catch (error) { report(error) } finally { saving.value = false }
}
async function remove(task: Task) {
  try { await ElMessageBox.confirm(`确定删除任务“${task.title}”吗？此操作无法撤销。`, '删除任务', { type: 'warning', confirmButtonText: '删除', cancelButtonText: '取消' }) }
  catch { return }
  try { await taskApi.delete(auth.token, task.id); if (items.value.length === 1 && page.value > 1) page.value--; ElMessage.success('任务已删除'); await load() }
  catch (error) { report(error) }
}
function changePage(value: number) { page.value = value; void load() }
onMounted(load)
</script>
<template>
 <div>
  <div class="page-heading"><div><div class="section-kicker">YOUR TASKS / 任务管理</div><h1>任务管理 <span class="wave">✳</span></h1><p>记录、整理并推进每一件重要的事。</p></div><el-button type="primary" :icon="Plus" @click="open()">新建任务</el-button></div>
  <section class="panel tasks-panel"><div class="panel-heading"><div><span class="section-kicker">TASK LIST</span><h2>全部任务 <span class="count-badge">{{ total }}</span></h2><p>在这里管理你的工作进度</p></div><el-button :icon="Refresh" :loading="loading" @click="load">刷新</el-button></div>
    <el-table :data="items" v-loading="loading" empty-text="暂无任务，点击右上角创建" style="width: 100%"><el-table-column label="任务" min-width="220"><template #default="{ row }"><div class="table-task"><strong>{{ row.title }}</strong><small>{{ row.description || '暂无描述' }}</small></div></template></el-table-column><el-table-column label="状态" min-width="105"><template #default="{ row }"><span class="status-pill" :class="{ done: row.isCompleted }">{{ row.isCompleted ? '已完成' : '进行中' }}</span></template></el-table-column><el-table-column label="创建时间" min-width="165"><template #default="{ row }">{{ formatDate(row.createdAtUtc) }}</template></el-table-column><el-table-column label="操作" width="145" fixed="right"><template #default="{ row }"><el-button link type="primary" @click="open(row)">编辑</el-button><el-button link type="danger" @click="remove(row)">删除</el-button></template></el-table-column></el-table>
    <div class="pagination"><span>共 {{ total }} 条任务</span><el-pagination background layout="prev, pager, next" :current-page="page" :page-size="pageSize" :total="total" @current-change="changePage" /></div>
  </section>
  <el-dialog v-model="dialog" :title="editing !== null ? '编辑任务' : '新建任务'" width="520px" class="task-dialog" :close-on-click-modal="false"><el-form label-position="top" @submit.prevent="save"><el-form-item label="任务标题" required><el-input v-model="form.title" maxlength="200" show-word-limit placeholder="为任务起个名字" /></el-form-item><el-form-item label="任务描述"><el-input v-model="form.description" type="textarea" :rows="4" maxlength="2000" show-word-limit placeholder="补充一些细节（选填）" /></el-form-item><el-form-item label="完成状态"><el-switch v-model="form.isCompleted" active-text="已完成" inactive-text="进行中" /></el-form-item></el-form><template #footer><el-button @click="dialog = false">取消</el-button><el-button type="primary" :loading="saving" @click="save">保存任务</el-button></template></el-dialog>
 </div>
</template>