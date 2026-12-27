import { createRouter, createWebHistory } from 'vue-router'
import { ElMessage } from 'element-plus'
import { useAuthStore } from './stores/auth'
import LoginView from './views/LoginView.vue'
import AppLayout from './views/AppLayout.vue'
import DashboardView from './views/DashboardView.vue'
import TasksView from './views/TasksView.vue'

const router = createRouter({ history: createWebHistory(import.meta.env.BASE_URL), routes: [
  { path: '/login', component: LoginView },
  { path: '/', component: AppLayout, meta: { auth: true }, children: [
    { path: '', name: 'dashboard', component: DashboardView },
    { path: 'tasks', name: 'tasks', component: TasksView },
  ] },
  { path: '/:pathMatch(.*)*', redirect: '/' },
] })
router.beforeEach(to => {
  const auth = useAuthStore()
  if (to.meta.auth && !auth.token) return '/login'
  if (to.path === '/login' && auth.token) return '/'
})
window.addEventListener('felix:unauthorized', () => {
  const auth = useAuthStore()
  if (!auth.token) return
  auth.logout()
  ElMessage.warning('登录已失效，请重新登录。')
  void router.replace('/login')
})
export default router