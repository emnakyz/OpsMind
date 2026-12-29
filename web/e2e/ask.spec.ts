import { expect, test, type Page, type Route } from '@playwright/test';

// The question box, with a scripted model. The check of real answers is covered by the .NET tests.
const AT_1422 = '/?incident=INC-2041&at=2026-11-17T14:22:00Z';
const answered = (text: string, evidenceIds: string[]) => ({ json: { outcome: 'Answered', sentences: [{ text, evidenceIds }] } });

async function withModel(page: Page, answer: (route: Route) => Promise<void> | void) {
  await page.route('**/api/v1/session', (route) => route.fulfill({ json: { mode: 'Demo', user: null, explanations: true } }));
  await page.route('**/explanation', answer);
}

const box = (page: Page) => page.getByRole('region', { name: /Bu ana dair soru sorun/ });

async function ask(page: Page, question: string) {
  await box(page).getByLabel('Sorunuz').fill(question);
  await box(page).getByRole('button', { name: 'Sor', exact: true }).click();
}

test('an answer names its evidence, and the evidence can be opened', async ({ page }) => {
  let request: unknown;
  await withModel(page, (route) => {
    request = route.request().postDataJSON();
    return route.fulfill(answered('Ödeme çağrısı hiç gönderilmedi.', ['INC-2041-E15']));
  });
  await page.goto(AT_1422);
  await ask(page, 'Neden ödeme geçidi değil?');

  await expect(box(page)).toContainText('Ödeme çağrısı hiç gönderilmedi.');
  expect(request).toEqual({ at: '2026-11-17T14:22:00+00:00', question: 'Neden ödeme geçidi değil?' });
  await box(page).getByRole('button', { name: 'E15 numaralı kanıtı göster' }).click();
  await expect(page.locator('.evidence li.cited')).toContainText('E15');
});

test('an answer never stays for another moment, but the question does', async ({ page }) => {
  await withModel(page, (route) => route.fulfill(answered('Yanıt 14:22 için.', ['INC-2041-E15'])));
  await page.goto(AT_1422);
  await ask(page, 'Ne oldu?');
  await expect(box(page)).toContainText('Yanıt 14:22 için.');

  await page.getByRole('slider').press('ArrowLeft');
  await expect(page.locator('body')).not.toContainText('Yanıt 14:22 için.');
  await expect(box(page).getByLabel('Sorunuz')).toHaveValue('Ne oldu?');
});

test('a late answer does not appear at another moment', async ({ page }) => {
  let release = () => {};
  const held = new Promise<void>((resolve) => { release = resolve; });
  await withModel(page, async (route) => {
    await held;
    await route.fulfill(answered('Geç kalan yanıt.', ['INC-2041-E15'])).catch(() => null);
  });
  await page.goto(AT_1422);
  await box(page).getByRole('button', { name: 'Özetle' }).click();
  await expect(box(page)).toContainText('Model kanıtları okuyor');

  await page.getByRole('slider').press('ArrowLeft');
  release();
  await expect(box(page)).not.toContainText('Model kanıtları okuyor');
  await page.waitForTimeout(300);
  await expect(page.locator('body')).not.toContainText('Geç kalan yanıt.');
});

for (const [name, answer, expected] of [
  ['no answer in the evidence', { json: { outcome: 'NotKnown', sentences: [] } }, '14:22 UTC itibarıyla eldeki kanıtlar bu soruyu yanıtlamıyor.'],
  ['a discarded answer', { json: { outcome: 'Discarded', sentences: [] } }, 'Yanıtı bu yüzden göstermiyoruz.'],
  ['an unreachable model', { status: 503 }, 'Dil modeline ulaşılamıyor. Analiz bundan etkilenmez.'],
  ['a busy model', { status: 429 }, 'Dil modeli başka soruları yanıtlıyor.'],
  ['a sentence without evidence', answered('Kesin değil.', []), 'kanıt gösterilmedi'],
] as const) {
  test(`${name} is said plainly`, async ({ page }) => {
    await withModel(page, (route) => route.fulfill(answer));
    await page.goto(AT_1422);
    await ask(page, 'Kaç müşteri etkilendi?');

    await expect(box(page)).toContainText(expected);
    await expect(page.locator('.verdict')).toBeVisible();
  });
}

test('without a model there is no question box', async ({ page }) => {
  await page.goto(AT_1422);
  await expect(page.locator('.verdict')).toBeVisible();
  await expect(box(page)).toHaveCount(0);
});

test('an answer never stays when the language changes', async ({ page }) => {
  await withModel(page, (route) => route.fulfill(answered('Türkçe yanıt.', ['INC-2041-E15'])));
  await page.goto(AT_1422);
  await ask(page, 'Ne oldu?');
  await expect(box(page)).toContainText('Türkçe yanıt.');

  for (const language of ['en', 'tr']) {
    await page.locator('select.language').selectOption(language);
    await expect(page.locator('.verdict')).toBeVisible();
    await expect(page.locator('body')).not.toContainText('Türkçe yanıt.');
  }
});
