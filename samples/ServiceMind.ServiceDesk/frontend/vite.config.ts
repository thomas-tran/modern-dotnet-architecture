import { defineConfig } from 'vite';

export default defineConfig({
  base: '/workspace/',
  build: { outDir: '../src/ServiceMind.ServiceDesk/wwwroot/workspace', emptyOutDir: true },
  server: {
    proxy: {
      '/api': 'http://127.0.0.1:5082',
      '/session': 'http://127.0.0.1:5082'
    }
  }
});
