import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import { fileURLToPath } from 'node:url'
import { envConfigPlugin } from './vite-plugin-env-config'
import { frontendSchema } from './src/config/schema'

// https://vite.dev/config/
export default defineConfig({
  plugins: [
    vue(),
    // Env config plugin handles all VITE_ prefixed variables
    // Priority: System ENV → .env.{mode} → .env → schema defaults
    envConfigPlugin(frontendSchema, {
      verbose: true,
      strictMode: false
    })
  ],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url))
    }
  },
  server: {
    port: 15173, // Vue frontend dev server port
    host: true,   // Listen on all addresses
    strictPort: true, // Enforce port 15173 - fail if in use
    // Allow CORS from backend during development
    cors: true
  }
})
