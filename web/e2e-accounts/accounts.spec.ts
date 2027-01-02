import { expect, test, type Page } from '@playwright/test';
import { USERS } from './users.js';

async function signIn(page: Page, { email, password }: { email: string; password: string }) {
  await page.getByLabel('E-posta').fill(email);
  await page.getByLabel('Parola').fill(password);
  await page.getByRole('button', { name: 'Giriş yap' }).click();
}

// Nothing of the old account may stay longer, whatever the limit of the suite is.
const PROMPTLY = { timeout: 5000 };

const incidentIds = (page: Page) =>
  page.locator('.picker option').evaluateAll((options) => options.map((option) => (option as HTMLOptionElement).value));

for (const [name, own, other] of [['market', USERS.market, USERS.travel], ['travel', USERS.travel, USERS.market]] as const) {
  test(`the user of ${name} sees the incidents of that tenant only`, async ({ page }) => {
    await page.goto('/');
    await signIn(page, own);
    await expect(page.locator('.who')).toContainText(own.tenantName);
    await expect(page.locator('.verdict')).toBeVisible();
    const ids = await incidentIds(page);
    expect(ids).toContain(own.incident);
    expect(ids).not.toContain(other.incident);

    await page.goto(`/?incident=${other.incident}`);
    await expect(page.getByRole('alert')).toContainText('Böyle bir olay yok.');
  });
}

test('the session survives a reload, is out of reach for scripts and ends for good', async ({ page, context }) => {
  await page.goto('/');
  await signIn(page, USERS.market);
  await expect(page.locator('.verdict')).toBeVisible();
  await page.reload();
  await expect(page.locator('.verdict')).toBeVisible();

  const [cookie] = await context.cookies();
  expect(cookie).toMatchObject({ httpOnly: true, sameSite: 'Strict' });
  expect(await page.evaluate(() => document.cookie)).toBe('');

  await page.getByRole('button', { name: 'Çıkış yap' }).click();
  await expect(page.getByRole('heading', { name: 'Giriş yap' })).toBeVisible(PROMPTLY);

  await context.addCookies([cookie!]);
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Giriş yap' })).toBeVisible(PROMPTLY);
});

test('another tab never shows the new account under the old name', async ({ page, context }) => {
  await page.goto('/');
  await signIn(page, USERS.market);
  await expect(page.locator('.who')).toContainText(USERS.market.tenantName);

  const other = await context.newPage();
  await other.goto('/');
  await other.getByRole('button', { name: 'Çıkış yap' }).click();
  await expect(page.getByRole('heading', { name: 'Giriş yap' })).toBeVisible(PROMPTLY);

  await signIn(other, USERS.travel);
  await expect(page.locator('.who')).toContainText(USERS.travel.tenantName, PROMPTLY);
  await expect(page.locator('body')).not.toContainText(USERS.market.tenantName, PROMPTLY);
  expect(await incidentIds(page)).not.toContain(USERS.market.incident);
});

test('a wrong password is refused', async ({ page }) => {
  await page.goto('/');
  // An unknown account, so that the lockout never touches the accounts of the other tests.
  await signIn(page, { email: 'nobody@example.test', password: 'not the password' });
  await expect(page.getByRole('alert')).toHaveText('E-posta veya parola hatalı ya da hesap şu anda kullanılamıyor.');
});
