<script setup lang="ts">
import { useRoute, useRouter } from 'vue-router'
import { Grid, List, SwitchButton } from '@element-plus/icons-vue'
import { useAuthStore } from '../stores/auth'
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
function logout() { auth.logout(); void router.replace('/login') }
</script>
<template>
  <div class="app-shell"><aside class="sidebar"><div class="brand"><span class="brand-mark">F</span><span>FELIX <small>WORKSPACE</small></span></div><div class="nav-caption">工作空间 <span>WORKSPACE</span></div><nav class="navigation"><router-link to="/" :class="{ active: route.name === 'dashboard' }"><el-icon><Grid /></el-icon><span>工作台</span></router-link><router-link to="/tasks" :class="{ active: route.name === 'tasks' }"><el-icon><List /></el-icon><span>任务管理</span></router-link></nav><div class="sidebar-bottom"><div class="sidebar-note"><span>✦</span><strong>专注当下</strong><p>把每一个小目标，变成向前的力量。</p></div><div class="sidebar-version">FELIX WORKSPACE · 1.0</div></div></aside>
    <div class="main-area"><header class="topbar"><div class="breadcrumb">工作空间 <span>/</span> <strong>{{ route.name === 'tasks' ? '任务管理' : '工作台' }}</strong></div><div class="top-actions"><div class="user-avatar">{{ auth.user?.userName?.slice(0, 1).toUpperCase() }}</div><span class="user-name">{{ auth.user?.userName }}</span><el-button text :icon="SwitchButton" @click="logout">退出</el-button></div></header><main class="content"><router-view /></main><footer class="page-footer">© FELIX WORKSPACE <span>MAKE SPACE FOR WHAT MATTERS.</span></footer></div>
  </div>
</template>