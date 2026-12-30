import { fileURLToPath, URL } from 'node:url'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

export default defineConfig({
  plugins: [react()],
  resolve: {
    alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) },
  },
  css: { modules: { localsConvention: 'camelCaseOnly' } },
  // Solo desarrollo: reenvía la API al backend local (src/api), así el navegador usa un único origen.
  server: { port: 5173, strictPort: true, proxy: { '/api': process.env.MARKETDUNAS_API ?? 'http://localhost:5080' } },
  test: {
    environment: 'node',
    include: ['src/**/*.test.ts'],
  },
})
