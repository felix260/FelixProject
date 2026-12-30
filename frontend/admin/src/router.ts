import { createRouter, createWebHistory } from 'vue-router'
import { ElMessage } from 'element-plus'
import { useAuthStore } from './stores/auth'
import LoginView from './views/LoginView.vue'
import AppLayout from './views/AppLayout.vue'
import DashboardView from './views/DashboardView.vue'
import TasksView from './views/TasksView.vue'
import DepartmentsView from './views/DepartmentsView.vue'
import UsersView from './views/UsersView.vue'
import RolesView from './views/RolesView.vue'
import MenusView from './views/MenusView.vue'
import DictionariesView from './views/DictionariesView.vue'
import LeavesView from './views/LeavesView.vue'

const router = createRouter({ history: createWebHistory(import.meta.env.BASE_URL), routes: [
  { path: '/login', component: LoginView },
  { path: '/', component: AppLayout, meta: { auth: true }, children: [
    { path: '', name: 'dashboard', component: DashboardView },
    { path: 'tasks', name: 'tasks', component: TasksView, meta: { permission: 'tasks.manage', menuPath: '/tasks' } },
    { path: 'departments', name: 'departments', component: DepartmentsView, meta: { permission: 'system.departments', menuPath: '/departments' } },
    { path: 'users', name: 'users', component: UsersView, meta: { permission: 'system.users', menuPath: '/users' } },
    { path: 'roles', name: 'roles', component: RolesView, meta: { permission: 'system.roles', menuPath: '/roles' } },
    { path: 'menus', name: 'menus', component: MenusView, meta: { permission: 'system.menus', menuPath: '/menus' } },
    { path: 'dictionaries', name: 'dictionaries', component: DictionariesView, meta: { permission: 'system.dictionaries', menuPath: '/dictionaries' } },
    { path: 'leaves', name: 'leaves', component: LeavesView, meta: { permission: 'leave.access', menuPath: '/leaves' } },
  ] },
  { path: '/:pathMatch(.*)*', redirect: '/' },
] })
router.beforeEach(to => {
  const auth = useAuthStore()
  if (to.meta.auth && !auth.token) return '/login'
  if (typeof to.meta.permission === 'string' && !auth.user?.permissions?.includes(to.meta.permission)) return '/'
  if (typeof to.meta.menuPath === 'string' && !auth.user?.menuPaths?.includes(to.meta.menuPath)) return '/'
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