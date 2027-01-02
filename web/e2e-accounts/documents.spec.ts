import { expect, test, type Page } from '@playwright/test';
import { textFile } from '../e2e/files.js';
import { ORIGIN, USERS } from './users.js';

// Browser, API, worker and database together, with a scripted language model (scripts/fake-model.mjs).
// The tests share the documents of one tenant per project, so they run one after the other.
test.describe.configure({ mode: 'serial' });

const SAMPLES = ['certificate-renewal.md', 'payment-gateway-runbook.md', 'vpn-erisim-sorunlari.md'].map((name) => `../docs/samples/${name}`);

const ownUser = () => USERS[test.info().project.name as 'desktop' | 'phone'];

async function openDocuments(page: Page, { email, password }: { email: string; password: string }) {
  await page.goto('/?page=documents');
  await page.getByLabel('E-posta').fill(email);
  await page.getByLabel('Parola').fill(password);
  await page.getByRole('button', { name: 'Giriş yap' }).click();
  await expect(page.getByRole('heading', { name: 'Belgeler', exact: true })).toBeVisible();
}

const choose = (page: Page, files: Parameters<ReturnType<Page['locator']>['setInputFiles']>[0]) => page.locator('input[type=file]').setInputFiles(files);
const entry = (page: Page, name: string) => page.locator('.document').filter({ hasText: name });
const upload = (page: Page, name: string) => page.locator('.uploads li').filter({ hasText: name });
const findings = (page: Page) => page.locator('.findings');

async function submit(page: Page, button: 'Sor' | 'Ara', query: string) {
  await page.getByLabel('Soru veya aranan sözcükler').fill(query);
  await page.getByRole('button', { name: button, exact: true }).click();
}

// Embeddings follow a little later than the text.
const untilFoundByMeaning = (page: Page, query: string) => expect(async () => {
  await submit(page, 'Ara', query);
  await expect(findings(page)).toContainText('Anlam eşleşti', { timeout: 2000 });
}).toPass({ timeout: 40_000 });

// An earlier run may have left documents behind.
test.beforeAll(async ({ playwright }) => {
  const { email, password } = ownUser();
  const api = await playwright.request.newContext({ baseURL: ORIGIN });
  expect((await api.post('/api/v1/session', { data: { email, password } })).ok()).toBe(true);
  for (const { id } of await (await api.get('/api/v1/documents')).json()) await api.delete(`/api/v1/documents/${id}`);
  await api.dispose();
});

test('documents are uploaded, read, found, asked and deleted', async ({ page }) => {
  await openDocuments(page, ownUser());
  await expect(page.getByText('Henüz belge yok')).toBeVisible();

  await choose(page, SAMPLES);
  await expect(page.locator('.uploads li').filter({ hasText: 'Yüklendi' })).toHaveCount(3);
  await expect(page.locator('.document .status.Ready')).toHaveCount(3, { timeout: 40_000 });
  await expect(entry(page, 'certificate-renewal.md')).toContainText('İngilizce');
  await expect(entry(page, 'vpn-erisim-sorunlari.md')).toContainText('Türkçe');

  await entry(page, 'vpn-erisim-sorunlari.md').getByRole('button', { name: 'vpn-erisim-sorunlari.md', exact: true }).click();
  await expect(entry(page, 'vpn-erisim-sorunlari.md').locator('.excerpts')).toContainText('Beş hatalı denemeden sonra');

  await submit(page, 'Ara', 'handshake');
  await expect(findings(page).locator('.excerpts > li').first()).toContainText('The job was disabled');
  await expect(findings(page)).toContainText('Sözcükler eşleşti');
  await expect(findings(page).locator('.excerpts > li').first()).toContainText(`Yükleyen: ${ownUser().displayName}`);

  // Turkish words about an English document.
  await untilFoundByMeaning(page, 'Sertifika ne zaman yenilenir?');
  await submit(page, 'Sor', 'Sertifika ne zaman yenilenir?');
  await expect(findings(page).locator('.answer')).toContainText('30 gün önce yenilenir.');
  await expect(findings(page).getByRole('heading')).toHaveText(['Yanıt', 'Yanıtın gösterdiği kaynaklar', 'Modele verilen ama yanıtta kullanılmayan kaynaklar']);
  await findings(page).getByRole('button', { name: /numaralı kaynağı göster: certificate-renewal.md/ }).click();
  const used = findings(page).locator('.excerpts').first().locator('li');
  await expect(used).toHaveCount(1);
  await expect(used).toBeFocused();
  await expect(used).toContainText('30 days before they expire');
  await expect(used).toContainText(`Yükleyen: ${ownUser().displayName}`);
  await expect(used).toContainText('UTC');
  expect(await findings(page).locator('.excerpts').last().locator('li').count()).toBeGreaterThan(0);

  await submit(page, 'Sor', 'Sertifika sorumlusunun telefonu nedir?');
  await expect(findings(page)).toContainText('Bulunan kaynaklar bu soruyu yanıtlamıyor.');
  await expect(findings(page).getByRole('heading', { name: 'Modele verilen kaynaklar' })).toBeVisible();

  await submit(page, 'Sor', 'Sertifika hakkında uydur');
  await expect(findings(page)).toContainText('Yanıtı bu yüzden göstermiyoruz.');
  await expect(page.locator('body')).not.toContainText('Uydurulmuş');

  const remove = page.getByRole('button', { name: 'Sil: certificate-renewal.md' });
  await remove.click();
  await expect(page.getByRole('dialog')).toContainText('certificate-renewal.md');
  await expect(page.getByRole('dialog')).toContainText('geri alınamaz');
  await page.getByRole('button', { name: 'Vazgeç' }).click();
  await expect(remove).toBeFocused();
  await remove.click();
  await page.getByRole('dialog').getByRole('button', { name: 'Sil', exact: true }).click();
  await expect(entry(page, 'certificate-renewal.md')).toHaveCount(0);
  await expect(page.getByRole('heading', { name: 'Belge listesi' })).toBeFocused();
  await expect(page.locator('.document')).toHaveCount(2);
  await submit(page, 'Ara', 'handshake');
  await expect(findings(page)).toContainText('Eşleşen bir yer bulunamadı.');
});

test('refused files say why, and the same file is stored once', async ({ page }) => {
  await openDocuments(page, ownUser());
  const sent: string[] = [];
  page.on('request', (request) => { if (request.method() === 'POST' && request.url().endsWith('/documents')) sent.push(request.headers()['x-file-name']!); });

  await choose(page, [
    textFile('tool.exe', 'MZ'),
    textFile('huge.log', 'a'.repeat(20 * 1024 * 1024 + 1)),
    textFile('not-a.pdf', 'plain text'),
    textFile('twice.md', '# Twice\n\nThe same content.'),
  ]);
  await expect(upload(page, 'tool.exe')).toContainText('Bu dosya okunamıyor.');
  await expect(upload(page, 'huge.log')).toContainText("20 MB'den büyük");
  await expect(upload(page, 'not-a.pdf')).toContainText('içeriği adına uymalı');
  await expect(upload(page, 'twice.md')).toContainText('Yüklendi');
  expect(sent.sort()).toEqual(['not-a.pdf', 'twice.md']);

  await choose(page, [textFile('twice again.md', '# Twice\n\nThe same content.')]);
  await expect(upload(page, 'twice again.md')).toContainText('Bu dosya zaten var');
});

test('hostile text stays text', async ({ page }) => {
  page.on('dialog', () => { throw new Error('A document ran a script.'); });
  await openDocuments(page, ownUser());
  const name = 'not <img src=x onerror=alert(1)>.md';
  await choose(page, [textFile(name, '# <b>Periyodik</b> <script>alert(1)</script>\n\nPeriyodik bakım: <img src=x onerror=alert(1)> [tıkla](https://example.test/) **kalın**')]);
  await expect(entry(page, name).locator('.status')).toHaveText('Hazır', { timeout: 40_000 });
  await entry(page, name).getByRole('button', { name, exact: true }).click();
  await expect(entry(page, name).locator('.excerpts')).toContainText('<img src=x onerror=alert(1)> [tıkla](https://example.test/) **kalın**');

  await submit(page, 'Sor', 'Periyodik bakım için kim aranır?');
  await expect(findings(page).locator('.answer')).toContainText('<img src=x onerror=alert(1)> <b>bakım</b>');
  await expect(findings(page).locator('.excerpts')).toContainText('<script>alert(1)</script>');
  await expect(page.locator('main').locator('img, script, a, b')).toHaveCount(0);
});

test('another tenant sees nothing', async ({ page, browser }) => {
  await openDocuments(page, ownUser());
  await expect(page.locator('.document').first()).toBeVisible();
  const [{ id }] = await (await page.request.get('/api/v1/documents')).json();

  const context = await browser.newContext({ baseURL: ORIGIN });
  const other = await context.newPage();
  await openDocuments(other, USERS.empty);
  await expect(other.getByText('Henüz belge yok')).toBeVisible();
  await submit(other, 'Ara', 'payment gateway vpn');
  await expect(findings(other)).toContainText('Eşleşen bir yer bulunamadı.');
  expect((await other.request.get(`/api/v1/documents/${id}/sections`)).status()).toBe(404);
  await context.close();
});

test('the page works in both languages on a small screen', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 812 });
  await openDocuments(page, ownUser());
  await choose(page, [textFile(`${'long-name-'.repeat(20)}.md`, `# Certificates\n\nRenewed 30 days before the end. ${'x'.repeat(300)}`)]);
  await expect(entry(page, 'long-name').locator('.status')).toHaveText('Hazır', { timeout: 40_000 });
  await untilFoundByMeaning(page, 'Sertifika ne zaman yenilenir?');
  await entry(page, 'long-name').getByRole('button', { name: /^long-name/ }).click();

  for (const [language, query, ask, answer] of [
    ['en', 'When are certificates renewed?', 'Ask', '30 days before they expire.'],
    ['tr', 'Sertifika ne zaman yenilenir?', 'Sor', '30 gün önce yenilenir.'],
  ] as const) {
    await page.locator('select.language').selectOption(language);
    await expect(findings(page).locator('.answer')).toHaveCount(0);
    await page.locator('#query').fill(query);
    await page.getByRole('button', { name: ask, exact: true }).click();
    await expect(findings(page).locator('.answer')).toContainText(answer);
    await expect(entry(page, 'long-name').locator('.excerpts')).toBeVisible();
    expect(await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0);
    await page.getByRole('button', { name: /^(Delete|Sil): long-name/ }).click();
    expect(await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0);
    await page.keyboard.press('Escape');
    await expect(page.getByRole('dialog')).toHaveCount(0);
  }
});
