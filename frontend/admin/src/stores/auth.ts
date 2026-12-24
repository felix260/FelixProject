import { defineStore } from 'pinia'
import { ref } from 'vue'
import { request, type Admin, type LoginResponse } from '../api'

export const useAuthStore = defineStore('auth', () => {
  // 令牌仅保存在内存中；刷新页面需重新登录。
  const token = ref('')
  const user = ref<Admin | null>(null)
  async function login(userName: string, password: string) {
    const result = await request<LoginResponse>('/api/auth/login', { method: 'POST', body: JSON.stringify({ userName, password }) })
    token.value = result.accessToken
    try { user.value = await request<Admin>('/api/auth/me', {}, token.value) }
    catch (error) { logout(); throw error }
  }
  function logout() { token.value = ''; user.value = null }
  return { token, user, login, logout }
})