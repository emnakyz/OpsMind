import react from '@vitejs/plugin-react';
import { defineConfig, type UserConfig } from 'vite';

// The API host serves the built client, so the application is one process and one origin.
const application: UserConfig = {
  build: { outDir: '../src/OpsMind.Api/wwwroot', emptyOutDir: true },
  server: { host: '127.0.0.1', port: 5173, proxy: { '/api': 'http://127.0.0.1:5080' } },
};

// The public website: a landing page and the same client reading exported demo data instead of the API.
const website: UserConfig = {
  root: 'site',
  base: '/OpsMind/',
  publicDir: '../public',
  build: {
    outDir: '../dist-site',
    emptyOutDir: true,
    rolldownOptions: { input: ['site/index.html', 'site/demo/index.html'] },
  },
};

export default defineConfig(({ mode }) => ({ plugins: [react()], ...(mode === 'site' ? website : application) }));
