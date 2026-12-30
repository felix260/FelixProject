<script setup lang="ts">
import { useRoute, useRouter } from 'vue-router'
import { Calendar, Collection, Grid, Key, List, OfficeBuilding, SwitchButton, User } from '@element-plus/icons-vue'
import { useAuthStore } from '../stores/auth'
import { computed } from 'vue'
const auth = useAuthStore()
const route = useRoute()
const router = useRouter()
const pageTitles: Record<string, string> = { tasks: '任务管理', departments: '部门管理', users: '用户管理', roles: '角色权限', menus: '菜单管理', dictionaries: '字典管理', leaves: '请假管理' }
const pageTitle = computed(() => pageTitles[String(route.name)] ?? '工作台')
const canOpen = (permission: string, path: string) => auth.user?.permissions?.includes(permission) && auth.user?.menuPaths?.includes(path)
function logout() { auth.logout(); void router.replace('/login') }
</script>
<template>
  <div class="app-shell"><aside class="sidebar"><div class="brand"><span class="brand-mark">F</span><span>FELIX <small>WORKSPACE</small></span></div><div class="nav-caption">工作空间 <span>WORKSPACE</span></div><nav class="navigation"><router-link to="/" :class="{ active: route.name === 'dashboard' }"><el-icon><Grid /></el-icon><span>工作台</span></router-link><router-link v-if="canOpen('tasks.manage','/tasks')" to="/tasks" :class="{ active: route.name === 'tasks' }"><el-icon><List /></el-icon><span>任务管理</span></router-link><router-link v-if="canOpen('system.users','/users')" to="/users" :class="{ active: route.name === 'users' }"><el-icon><User /></el-icon><span>用户管理</span></router-link><router-link v-if="canOpen('system.departments','/departments')" to="/departments" :class="{ active: route.name === 'departments' }"><el-icon><OfficeBuilding /></el-icon><span>部门管理</span></router-link><router-link v-if="canOpen('system.roles','/roles')" to="/roles" :class="{ active: route.name === 'roles' }"><el-icon><Key /></el-icon><span>角色权限</span></router-link><router-link v-if="canOpen('system.menus','/menus')" to="/menus" :class="{ active: route.name === 'menus' }"><el-icon><Collection /></el-icon><span>菜单管理</span></router-link><router-link v-if="canOpen('system.dictionaries','/dictionaries')" to="/dictionaries" :class="{ active: route.name === 'dictionaries' }"><el-icon><Collection /></el-icon><span>字典管理</span></router-link><router-link v-if="canOpen('leave.access','/leaves')" to="/leaves" :class="{ active: route.name === 'leaves' }"><el-icon><Calendar /></el-icon><span>请假管理</span></router-link></nav><div class="sidebar-bottom"><div class="sidebar-note"><span>✦</span><strong>专注当下</strong><p>把每一个小目标，变成向前的力量。</p></div><div class="sidebar-version">FELIX WORKSPACE · 1.0</div></div></aside>
    <div class="main-area"><header class="topbar"><div class="breadcrumb">工作空间 <span>/</span> <strong>{{ pageTitle }}</strong></div><div class="top-actions"><div class="user-avatar">{{ auth.user?.userName?.slice(0, 1).toUpperCase() }}</div><span class="user-name">{{ auth.user?.userName }}</span><el-button text :icon="SwitchButton" @click="logout">退出</el-button></div></header><main class="content"><router-view /></main><footer class="page-footer">© FELIX WORKSPACE <span>MAKE SPACE FOR WHAT MATTERS.</span></footer></div>
  </div>
</template>