import { defineConfig, loadEnv } from 'vite'
import vue from '@vitejs/plugin-vue'

export default defineConfig(({ mode, command }) => {
  const env = loadEnv(mode, process.cwd(), '')
  return { base: command === 'build' ? '/admin/' : '/', plugins: [vue()], server: { proxy: { '/api': { target: env.API_PROXY_TARGET || 'http://127.0.0.1:5000', changeOrigin: true }, '/health': { target: env.API_PROXY_TARGET || 'http://127.0.0.1:5000', changeOrigin: true } } } }
})