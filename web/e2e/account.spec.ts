import { expect, test, type Page } from '@playwright/test';

// The screens around an account, with a scripted session. The real server is covered by OpsMind.Api.Tests.
const USER = { displayName: 'Deniz Örnek', email: 'deniz@example.test', tenantName: 'Örnek Market' };
const accounts = (user: typeof USER | null) => ({ json: { mode: 'Accounts', user, explanations: false } });

interface Server {
  signedIn: boolean;
  signInStatus: number;
  signOutStatus: number;
  attempts: { email: string; password: string }[];
}

async function withAccounts(page: Page, start: Partial<Server> = {}) {
  const server: Server = { signedIn: false, signInStatus: 200, signOutStatus: 204, attempts: [], ...start };
  await page.route('**/api/v1/session', async (route) => {
    const method = route.request().method();
    if (method === 'POST') {
      server.attempts.push(route.request().postDataJSON());
      if (server.signInStatus !== 200) return route.fulfill({ status: server.signInStatus });
      server.signedIn = true;
    }
    if (method === 'DELETE') {
      if (server.signOutStatus === 204) server.signedIn = false;
      return route.fulfill({ status: server.signOutStatus });
    }
    return route.fulfill(accounts(server.signedIn ? USER : null));
  });
  await page.route('**/api/v1/incidents**', (route) => (server.signedIn ? route.continue() : route.fulfill({ status: 401 })));
  return server;
}

async function signIn(page: Page, password = 'a long test password') {
  await page.getByLabel('E-posta').fill(USER.email);
  await page.getByLabel('Parola').fill(password);
  await page.getByRole('button', { name: 'Giriş yap' }).click();
}

const SHARED_LINK = '/?incident=INC-2041&at=2026-11-17T14:18:00Z';

test('a shared link opens after signing in, and nothing is visible before', async ({ page }) => {
  const server = await withAccounts(page);
  await page.goto(SHARED_LINK);

  await expect(page.getByRole('heading', { name: 'Giriş yap' })).toBeVisible();
  await expect(page.locator('body')).not.toContainText('INC-');
  await signIn(page);

  await expect(page.getByRole('slider')).toHaveAttribute('aria-valuetext', /^14:18 UTC/);
  await expect(page.locator('.who')).toContainText(USER.tenantName);
  expect(server.attempts).toEqual([{ email: USER.email, password: 'a long test password' }]);
  expect(page.url()).not.toContain('password');
});

test('a rejected sign-in explains itself without naming the reason and can be corrected', async ({ page }) => {
  const server = await withAccounts(page, { signInStatus: 401 });
  await page.goto('/');
  await signIn(page, 'wrong');

  await expect(page.getByRole('alert')).toHaveText('E-posta veya parola hatalı ya da hesap şu anda kullanılamıyor.');
  await expect(page.getByLabel('Parola')).toBeFocused();
  await expect(page.getByLabel('E-posta')).toHaveValue(USER.email);

  server.signInStatus = 429;
  await signIn(page, 'wrong again');
  await expect(page.getByRole('alert')).toContainText('Çok fazla istek');

  server.signInStatus = 200;
  await signIn(page);
  await expect(page.locator('.verdict')).toBeVisible();
});

test('signing out hides everything', async ({ page }) => {
  await withAccounts(page, { signedIn: true });
  await page.goto(SHARED_LINK);
  await expect(page.locator('.verdict')).toBeVisible();

  await page.getByRole('button', { name: 'Çıkış yap' }).click();
  await expect(page.getByRole('heading', { name: 'Giriş yap' })).toBeVisible();
  await expect(page.locator('body')).not.toContainText('INC-');
  expect(page.url()).not.toContain('INC-');
  await page.goBack().catch(() => null);
  await expect(page.locator('body')).not.toContainText('INC-');
});

test('a failed sign-out does not look like a successful one', async ({ page }) => {
  await withAccounts(page, { signedIn: true, signOutStatus: 503 });
  await page.goto(SHARED_LINK);
  await page.getByRole('button', { name: 'Çıkış yap' }).click();

  await expect(page.getByRole('alert')).toContainText('oturumunuz hâlâ açık');
  await expect(page.locator('.verdict')).toBeVisible();
});

test('a session that ends while working asks for a new sign-in and returns to the same moment', async ({ page }) => {
  const server = await withAccounts(page, { signedIn: true });
  await page.goto(SHARED_LINK);
  await expect(page.locator('.verdict')).toBeVisible();

  server.signedIn = false;
  await page.getByRole('slider').press('ArrowRight');
  await expect(page.getByText('Oturumunuz sona erdi.')).toBeVisible();
  await signIn(page);
  await expect(page.getByRole('slider')).toHaveAttribute('aria-valuetext', /^14:19 UTC/);
});

test('the demo asks for no account', async ({ page }) => {
  await page.route('**/api/v1/session', (route) => route.fulfill({ json: { mode: 'Demo', user: null, explanations: false } }));
  await page.goto(SHARED_LINK);

  await expect(page.locator('.verdict')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Çıkış yap' })).toHaveCount(0);
});

test('the sign-in form fits small screens in both languages', async ({ page }) => {
  await page.setViewportSize({ width: 320, height: 640 });
  await withAccounts(page);
  await page.goto('/');
  for (const [language, name] of [['en', 'Sign in'], ['tr', 'Giriş yap']] as const) {
    await page.locator('select.language').selectOption(language);
    await expect(page.getByRole('button', { name })).toBeInViewport();
    expect(await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0);
  }
});
