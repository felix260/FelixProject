<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { departmentApi, type Department, type DepartmentInput } from '../api'
import { useAuthStore } from '../stores/auth'

const auth = useAuthStore()
const items = ref<Department[]>([])
const loading = ref(false)
const saving = ref(false)
const dialog = ref(false)
const editing = ref<number | null>(null)
const form = reactive<DepartmentInput>({ name: '', parentId: null, sortOrder: 0, isEnabled: true })
function report(error: unknown) { if (auth.token) ElMessage.error(error instanceof Error ? error.message : '操作失败') }
async function load() {
  loading.value = true
  try { items.value = await departmentApi.list(auth.token) } catch (error) { report(error) } finally { loading.value = false }
}
function open(item?: Department) {
  editing.value = item?.id ?? null
  Object.assign(form, { name: item?.name ?? '', parentId: item?.parentId ?? null, sortOrder: item?.sortOrder ?? 0, isEnabled: item?.isEnabled ?? true })
  dialog.value = true
}
async function save() {
  if (!form.name.trim()) { ElMessage.warning('请输入部门名称'); return }
  saving.value = true
  try {
    if (editing.value === null) await departmentApi.create(auth.token, form)
    else await departmentApi.update(auth.token, editing.value, form)
    dialog.value = false; ElMessage.success('保存成功'); await load()
  } catch (error) { report(error) } finally { saving.value = false }
}
async function remove(item: Department) {
  try { await ElMessageBox.confirm(`确定删除部门“${item.name}”吗？`, '删除部门', { type: 'warning' }) } catch { return }
  try { await departmentApi.delete(auth.token, item.id); ElMessage.success('删除成功'); await load() } catch (error) { report(error) }
}
onMounted(load)
</script>

<template>
  <div>
    <div class="page-heading"><div><div class="section-kicker">SYSTEM / 系统管理</div><h1>部门管理</h1><p>维护部门及上下级关系。</p></div><el-button type="primary" @click="open()">新增部门</el-button></div>
    <section class="panel tasks-panel"><el-table :data="items" v-loading="loading" empty-text="暂无部门">
      <el-table-column prop="name" label="部门名称" min-width="180" />
      <el-table-column label="上级部门" min-width="180"><template #default="{ row }">{{ items.find(item => item.id === row.parentId)?.name ?? '无' }}</template></el-table-column>
      <el-table-column prop="sortOrder" label="排序" width="100" />
      <el-table-column label="状态" width="100"><template #default="{ row }">{{ row.isEnabled ? '启用' : '停用' }}</template></el-table-column>
      <el-table-column label="操作" width="145"><template #default="{ row }"><el-button link type="primary" @click="open(row)">编辑</el-button><el-button link type="danger" @click="remove(row)">删除</el-button></template></el-table-column>
    </el-table></section>
    <el-dialog v-model="dialog" :title="editing === null ? '新增部门' : '编辑部门'" width="520px" :close-on-click-modal="false">
      <el-form label-position="top" @submit.prevent="save">
        <el-form-item label="部门名称" required><el-input v-model="form.name" maxlength="100" /></el-form-item>
        <el-form-item label="上级部门"><el-select v-model="form.parentId" clearable placeholder="无上级部门" style="width: 100%"><el-option v-for="item in items.filter(item => item.id !== editing)" :key="item.id" :label="item.name" :value="item.id" /></el-select></el-form-item>
        <el-form-item label="排序"><el-input-number v-model="form.sortOrder" :min="0" /></el-form-item>
        <el-form-item label="启用"><el-switch v-model="form.isEnabled" /></el-form-item>
      </el-form>
      <template #footer><el-button @click="dialog = false">取消</el-button><el-button type="primary" :loading="saving" @click="save">保存</el-button></template>
    </el-dialog>
  </div>
</template>