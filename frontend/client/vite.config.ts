import { defineConfig, loadEnv } from 'vite'
import uni from '@dcloudio/vite-plugin-uni'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  return { plugins: [uni()], server: { host: '127.0.0.1', port: 8080, proxy: { '/api': { target: env.API_PROXY_TARGET || 'http://127.0.0.1:5000', changeOrigin: true }, '/health': { target: env.API_PROXY_TARGET || 'http://127.0.0.1:5000', changeOrigin: true } } } }
})