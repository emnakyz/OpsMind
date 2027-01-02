// Synthetic accounts for the end-to-end tests. The tenants are those of the demo incidents.
export const ORIGIN = 'http://127.0.0.1:5094';
export const MODEL_PORT = 5096;

export const USERS = {
  market: {
    tenantId: '6f0f3b52-7c1e-4d0a-9a55-2f6c1b7e4d10',
    tenantName: 'Örnek Market',
    email: 'deniz@example.test',
    displayName: 'Deniz Örnek',
    password: 'only for local tests, market',
    incident: 'INC-2041',
  },
  travel: {
    tenantId: 'b2d94c1e-3a68-4f57-8e21-90c7d5a3f682',
    tenantName: 'Örnek Seyahat',
    email: 'umut@example.test',
    displayName: 'Umut Örnek',
    password: 'only for local tests, travel',
    incident: 'INC-3007',
  },
  // Never uploads anything.
  empty: {
    tenantId: '3c1a7e90-52d4-4b8f-a6c3-0e9d5b2f7a10',
    tenantName: 'Örnek Boş Kurum',
    email: 'can@example.test',
    displayName: 'Can Örnek',
    password: 'only for local tests, empty',
  },
  // One tenant per Playwright project, because both run at the same time and each needs its own documents.
  desktop: {
    tenantId: '3c1a7e90-52d4-4b8f-a6c3-0e9d5b2f7a11',
    tenantName: 'Örnek Belge Masaüstü',
    email: 'ada@example.test',
    displayName: 'Ada Örnek',
    password: 'only for local tests, desktop',
  },
  phone: {
    tenantId: '3c1a7e90-52d4-4b8f-a6c3-0e9d5b2f7a12',
    tenantName: 'Örnek Belge Telefon',
    email: 'ege@example.test',
    displayName: 'Ege Örnek',
    password: 'only for local tests, phone',
  },
};
