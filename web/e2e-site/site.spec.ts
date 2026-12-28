import { expect, test } from '@playwright/test';

test('the landing page replays the demo incident without a server', async ({ page }) => {
  const problems: string[] = [];
  page.on('console', (message) => { if (message.type() === 'error') problems.push(message.text()); });
  page.on('response', (response) => { if (response.status() >= 400) problems.push(`${response.status()} ${response.url()}`); });
  await page.goto('./');

  await expect(page.locator('html')).toHaveAttribute('lang', 'tr');
  const outcome = page.locator('.outcome');
  await expect(outcome).toContainText('Nedeni söylemek için yeterli kanıt yok');
  const next = page.getByRole('button', { name: 'Sonraki dönüm noktası' });
  for (const time of ['14:12', '14:18', '14:21']) {
    await next.click();
    await expect(page.getByRole('slider')).toHaveAttribute('aria-valuetext', new RegExp(`^${time} UTC`));
  }
  await expect(outcome.locator('.verdict-line')).not.toHaveText('Nedeni söylemek için yeterli kanıt yok');
  await expect(outcome).toContainText('Destekleniyor');

  await page.locator('select.language').selectOption('en');
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Replay an incident with only what you knew at the time');
  await expect(outcome).toContainText('A deployment introduced a database connection leak');
  expect(problems).toEqual([]);
});

test('every moment of every incident works in the exported demo, in both languages', async ({ page }) => {
  test.slow();
  await page.goto('./');
  await page.getByRole('link', { name: 'Demoyu aç' }).click();
  await expect(page).toHaveURL(/\/OpsMind\/demo\//);

  const incidents = page.locator('.picker select');
  await expect(incidents).toBeVisible();
  const ids = await incidents.locator('option').evaluateAll((options) => options.map((option) => (option as HTMLOptionElement).value));
  expect(ids).toHaveLength(6);
  for (const language of ['tr', 'en']) {
    await page.locator('select.language').selectOption(language);
    for (const id of ids) {
      await incidents.selectOption(id);
      await expect(page.locator('.facts')).toContainText(id);
      const slider = page.getByRole('slider');
      await slider.press('Home');
      const last = await slider.getAttribute('max');
      for (let turns = 0; await slider.inputValue() !== last; turns++) {
        expect(turns).toBeLessThan(10);
        await expect(page.locator('.verdict')).toBeVisible();
        await page.locator('.controls button').last().click();
      }
      await expect(page.locator('.verdict')).toBeVisible();
    }
  }
});

test('the landing page never scrolls sideways', async ({ page }) => {
  await page.goto('./');
  await expect(page.locator('.verdict-line')).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0);
});
