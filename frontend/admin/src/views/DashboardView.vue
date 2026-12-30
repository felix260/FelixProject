<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { ElMessage } from 'element-plus'
import { taskApi, type Task } from '../api'
import { useAuthStore } from '../stores/auth'
import { formatDate } from '../utils'
const auth = useAuthStore()
const loading = ref(false)
const total = ref<number | null>(null)
const recent = ref<Task[]>([])
async function load() {
  if (!auth.user?.permissions?.includes('tasks.manage')) { total.value = null; recent.value = []; return }
  loading.value = true
  try { const data = await taskApi.list(auth.token, 1, 5); total.value = data.total; recent.value = data.items }
  catch (error) { if (auth.token) ElMessage.error(error instanceof Error ? error.message : '获取任务失败') }
  finally { loading.value = false }
}
onMounted(load)
</script>
<template>
 <div>
  <div class="page-heading"><div><div class="section-kicker">OVERVIEW / 工作概览</div><h1>你好，{{ auth.user?.userName }} <span class="wave">✳</span></h1><p>新的一天，从清晰的计划开始。</p></div><el-button @click="load" :loading="loading">刷新数据</el-button></div>
  <section class="welcome-banner"><div><span class="banner-label">YOUR WORKSPACE</span><h2>每一步，都算数。</h2><p>整理手头的任务，让进度看得见。</p><router-link to="/tasks" class="banner-link">进入任务管理 <span>↗</span></router-link></div><div class="banner-art"><div class="art-circle"></div><span>✳</span></div></section>
  <div class="section-title"><div><span class="section-kicker">AT A GLANCE</span><h2>工作概览</h2></div></div>
  <div class="stat-grid"><div class="stat-card"><div class="stat-top"><span>任务总数</span><span class="stat-icon purple">▤</span></div><strong>{{ total ?? '—' }}</strong><small>来自任务管理的实时数据</small></div><div class="stat-card"><div class="stat-top"><span>商城服务</span><span class="stat-icon peach">◇</span></div><strong class="stat-text">未接入</strong><small>当前暂无商城功能</small></div><div class="stat-card"><div class="stat-top"><span>微信登录</span><span class="stat-icon green">○</span></div><strong class="stat-text">未接入</strong><small>尚未配置或实现</small></div></div>
  <section class="panel recent-panel" v-loading="loading"><div class="panel-heading"><div><span class="section-kicker">RECENT TASKS</span><h2>最近任务</h2><p>最近创建的 5 条任务</p></div><router-link to="/tasks" class="text-link">查看全部 →</router-link></div><div v-if="recent.length" class="recent-list"><div v-for="task in recent" :key="task.id" class="recent-item"><span class="task-dot" :class="{ done: task.isCompleted }">{{ task.isCompleted ? '✓' : '' }}</span><div class="recent-copy"><strong>{{ task.title }}</strong><small>创建于 {{ formatDate(task.createdAtUtc) }}</small></div><span class="status-pill" :class="{ done: task.isCompleted }">{{ task.isCompleted ? '已完成' : '进行中' }}</span></div></div><el-empty v-else description="暂无任务，开始创建一个吧" :image-size="70" /></section>
 </div>
</template>