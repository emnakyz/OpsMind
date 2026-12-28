import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [react()],
  // The API host serves the built client, so the demo is one process and one origin.
  build: { outDir: '../src/OpsMind.Api/wwwroot', emptyOutDir: true },
  server: { host: '127.0.0.1', port: 5173, proxy: { '/api': 'http://127.0.0.1:5080' } },
});
