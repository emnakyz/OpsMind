import { expect, test, type Page } from '@playwright/test';

const picker = (page: Page) => page.locator('select.language');
const slider = (page: Page) => page.getByRole('slider');
const LEAK_AT = '/?incident=INC-2041&at=2026-11-17T14:21:00Z';

// Every visible or spoken text of the page.
const texts = (page: Page) => page.evaluate(() => {
  const found = new Set<string>();
  const walker = document.createTreeWalker(document.getElementById('root')!, NodeFilter.SHOW_TEXT);
  while (walker.nextNode()) {
    const text = walker.currentNode.textContent!.trim();
    if (/\p{L}{2}/u.test(text)) found.add(text);
  }
  for (const element of document.querySelectorAll('[aria-label], [aria-valuetext]')) {
    for (const name of ['aria-label', 'aria-valuetext']) {
      const text = element.getAttribute(name);
      if (text) found.add(text);
    }
  }
  return [...found];
});

test('the first visit is in Turkish, whatever the browser prefers', async ({ browser }) => {
  const context = await browser.newContext({ locale: 'en-US' });
  const page = await context.newPage();
  await page.goto(LEAK_AT);

  await expect(page.getByRole('heading', { name: 'Hipotezler' })).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', 'tr');
  await expect(page).toHaveTitle('OpsMind Olay Tekrarı');
  await expect(page.locator('.facts')).toContainText('17 Kasım 2026');
  await context.close();
});

test('changing the language keeps the moment and is remembered', async ({ page }) => {
  await page.goto(LEAK_AT);
  await picker(page).focus();
  await picker(page).selectOption('en');

  await expect(page.getByRole('heading', { name: 'Hypotheses' })).toBeVisible();
  await expect(page.locator('html')).toHaveAttribute('lang', 'en');
  await expect(slider(page)).toHaveAttribute('aria-valuetext', /^14:21 UTC/);
  await expect(picker(page)).toBeFocused();

  await page.reload();
  await expect(page.getByRole('heading', { name: 'Hypotheses' })).toBeVisible();
  await picker(page).selectOption('tr');
  await expect(page.getByRole('heading', { name: 'Hipotezler' })).toBeVisible();
});

// Names of systems and of the languages themselves, identifiers and clock times are the same everywhere.
const sameInBoth = /^(OpsMind|Türkçe|English|UTC|[\d:]+ UTC|INC-\d+|[a-z]+(-[a-z0-9]+)+)$/;

for (const query of [
  'incident=INC-2041&at=2026-11-17T14:00:00Z',
  'incident=INC-2041&at=2026-11-17T14:18:00Z',
  'incident=INC-2041&at=2026-11-17T14:24:00Z',
  'incident=INC-2041&at=2026-11-17T14:40:00Z',
  'incident=INC-1987&at=2030-01-01T00:00:00Z',
  'incident=INC-0000',
]) {
  test(`nothing is left untranslated at ${query}`, async ({ page }) => {
    const seen: Record<string, string[]> = {};
    for (const language of ['tr', 'en']) {
      await page.goto(`/?${query}`);
      await picker(page).selectOption(language);
      await expect(page.locator('html')).toHaveAttribute('lang', language);
      await expect(page.locator('.verdict, [role="alert"]').first()).toBeVisible();
      seen[language] = await texts(page);
    }
    expect(seen.en!.filter((text) => seen.tr!.includes(text) && !sameInBoth.test(text))).toEqual([]);
  });
}

test('failures are explained in the chosen language', async ({ page, context }) => {
  await page.goto(LEAK_AT);
  await expect(page.locator('.verdict')).toBeVisible();
  await context.setOffline(true);
  await slider(page).press('ArrowRight');
  await expect(page.getByRole('alert')).toContainText('Çevrimdışısınız');
});
