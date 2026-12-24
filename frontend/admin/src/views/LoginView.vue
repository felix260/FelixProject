<script setup lang="ts">
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { ElMessage } from 'element-plus'
import { useAuthStore } from '../stores/auth'

const userName = ref('')
const password = ref('')
const loading = ref(false)
const auth = useAuthStore()
const router = useRouter()
async function submit() {
  if (!userName.value.trim() || !password.value) { ElMessage.warning('请输入用户名和密码'); return }
  loading.value = true
  try { await auth.login(userName.value.trim(), password.value); password.value = ''; await router.replace('/') }
  catch (error) { ElMessage.error(error instanceof Error ? error.message : '登录失败') }
  finally { password.value = ''; loading.value = false }
}
</script>
<template>
  <main class="login-page">
    <div class="login-orb orb-one"></div><div class="login-orb orb-two"></div>
    <section class="login-wrap">
      <div class="login-intro"><div class="brand light"><span class="brand-mark">F</span><span>FELIX <small>WORKSPACE</small></span></div><div class="intro-copy"><span class="eyebrow">A LITTLE MORE FOCUS</span><h1>让每一天，<br />都有条不紊。</h1><p>把想法交给工作台，把精力留给更重要的事。</p><div class="intro-line"></div><span class="intro-note">简单记录 · 从容推进</span></div><span class="intro-footer">© FELIX WORKSPACE</span></div>
      <div class="login-card"><span class="section-kicker">WELCOME BACK</span><h2>欢迎回来</h2><p class="muted">登录管理后台，继续今天的工作。</p><form class="login-form" @submit.prevent="submit"><label>用户名<el-input v-model="userName" size="large" maxlength="100" placeholder="请输入管理员用户名" autocomplete="username" /></label><label>密码<el-input v-model="password" size="large" maxlength="256" type="password" show-password placeholder="请输入密码" autocomplete="current-password" /></label><el-button type="primary" size="large" native-type="submit" :loading="loading" class="login-button">登 录 <span>→</span></el-button></form><p class="login-help">请使用后端配置的管理员账号登录。<br />为保障安全，刷新页面后需要重新登录。</p></div>
    </section>
  </main>
</template>