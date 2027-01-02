import { expect, test, type Page, type Route } from '@playwright/test';
import { textFile } from './files.js';

// States of the documents that are hard to produce with a real server. The normal way is tested in e2e-accounts.
const document = (id: string, change: object = {}) => ({
  id, name: `${id}.md`, kind: 'Markdown', sizeBytes: 10, status: 'Ready', failure: null, language: 'tr', sections: 2, uploadedAtUtc: '2027-01-02T09:30:00+00:00', ...change,
});
const source = (number: number) => ({ number, documentId: 'a', documentName: 'rehber.md', place: { page: number }, text: `Kaynak metni ${number}` });
const problem = (status: number, detail?: string) => ({ status, contentType: 'application/problem+json', body: JSON.stringify({ status, detail }) });

interface Server {
  signedIn: boolean;
  answers: boolean;
  documents: object[];
}

async function withDocuments(page: Page, start: Partial<Server> = {}) {
  const server: Server = { signedIn: true, answers: true, documents: [document('a')], ...start };
  await page.route('**/api/v1/session', (route) => {
    if (route.request().method() === 'POST') server.signedIn = true;
    const user = server.signedIn ? { displayName: 'Deniz Örnek', email: 'deniz@example.test', tenantName: 'Örnek Market' } : null;
    return route.fulfill({ json: { mode: 'Accounts', user, explanations: server.answers, answers: server.answers } });
  });
  await page.route('**/api/v1/documents', (route) => route.fulfill(server.signedIn ? { json: server.documents } : { status: 401 }));
  return server;
}

const findings = (page: Page) => page.locator('.findings');
const list = (page: Page) => page.getByRole('region', { name: 'Belge listesi' });

async function submit(page: Page, button: 'Sor' | 'Ara', query = 'Ne yapmalı?') {
  await page.getByLabel('Soru veya aranan sözcükler').fill(query);
  await page.getByRole('button', { name: button, exact: true }).click();
}

test('the address carries the page, and an incident link still opens the incident', async ({ page }) => {
  await withDocuments(page);
  await page.goto('/?incident=INC-2041&at=2026-11-17T14:18:00Z');
  await expect(page.locator('.verdict')).toBeVisible();

  await page.getByRole('link', { name: 'Belgeler' }).click();
  await expect(list(page)).toContainText('a.md');
  await expect(page).toHaveURL(/\?page=documents$/);
  await expect(page).toHaveTitle('OpsMind Belgeler');
  await expect(page.locator('main')).toBeFocused();
  await expect(page.getByRole('link', { name: 'Belgeler' })).toHaveAttribute('aria-current', 'page');

  await page.goBack();
  await expect(page.getByRole('slider')).toHaveAttribute('aria-valuetext', /^14:18 UTC/);
  await expect(page).toHaveTitle('OpsMind Olay Tekrarı');
  await page.goForward();
  await expect(list(page)).toContainText('a.md');
  await page.reload();
  await expect(list(page)).toContainText('a.md');
  await page.getByRole('link', { name: 'Olaylar' }).click();
  await expect(page.locator('.verdict')).toBeVisible();
});

test('the demo has no documents', async ({ page }) => {
  await page.goto('/?page=documents');
  await expect(page.locator('.verdict')).toBeVisible();
  await expect(page.getByRole('navigation')).toHaveCount(0);
});

test('without a model there is only search, and it says that only words were searched', async ({ page }) => {
  await withDocuments(page, { answers: false });
  await page.route('**/api/v1/search', (route) => route.fulfill({
    json: { meaningSearched: false, results: [{ documentId: 'a', documentName: 'a.log', place: { fromLine: 3, toLine: 9 }, text: 'satır', matchedBy: ['Words'] }] },
  }));
  await page.goto('/?page=documents');
  await expect(page.getByRole('button', { name: 'Sor', exact: true })).toHaveCount(0);
  await page.getByLabel('Soru veya aranan sözcükler').fill('satır');
  await page.keyboard.press('Enter');
  await expect(findings(page)).toContainText('Yalnızca sözcükler arandı');
  await expect(findings(page)).toContainText('Satır 3-9');
});

test('the sources stay when an answer is discarded', async ({ page }) => {
  await withDocuments(page);
  await page.route('**/api/v1/answers', (route) => route.fulfill({ json: { outcome: 'Discarded', sentences: [], sources: [source(1), source(2)], meaningSearched: true } }));
  await page.goto('/?page=documents');
  await submit(page, 'Sor');
  await expect(findings(page)).toContainText('Yanıtı bu yüzden göstermiyoruz.');
  await expect(findings(page).locator('.excerpts > li')).toHaveCount(2);
  await expect(findings(page)).toContainText('Sayfa 2');
});

test('the reason of the server is shown', async ({ page }) => {
  await withDocuments(page);
  await page.route('**/api/v1/answers', (route) => route.fulfill(problem(503, 'Dil modeline ulaşılamıyor. Belgelerde arama çalışmaya devam ediyor.')));
  await page.route('**/api/v1/search', (route) => route.fulfill(problem(429)));
  await page.goto('/?page=documents');
  await submit(page, 'Sor');
  await expect(findings(page)).toContainText('Belgelerde arama çalışmaya devam ediyor.');
  await submit(page, 'Ara');
  await expect(findings(page)).toContainText('Çok fazla istek');
});

test('a slow model says so, and searching does not wait for it', async ({ page }) => {
  await page.clock.install();
  await withDocuments(page);
  const held: Route[] = [];
  await page.route('**/api/v1/answers', (route) => { held.push(route); });
  await page.route('**/api/v1/search', (route) => route.fulfill({ json: { meaningSearched: true, results: [] } }));
  await page.goto('/?page=documents');
  await submit(page, 'Sor');
  await expect(findings(page)).toContainText('model bulunan kaynakları okuyor');
  await page.clock.fastForward(8500);
  await expect(findings(page)).toContainText('birkaç dakika sürebilir');

  await submit(page, 'Ara');
  await expect(findings(page)).toContainText('Eşleşen bir yer bulunamadı.');
  await held[0]!.fulfill({ json: { outcome: 'NotKnown', sentences: [], sources: [], meaningSearched: true } }).catch(() => null);
  await expect(findings(page)).toContainText('Eşleşen bir yer bulunamadı.');
});

test('the list explains failures and refreshes only while something is pending and the page is visible', async ({ page }) => {
  await page.clock.install();
  await page.addInitScript(() => Object.defineProperty(document, 'hidden', { get: () => 'pretendHidden' in window }));
  const server = await withDocuments(page, {
    documents: [
      document('b', { status: 'Pending', sections: 0, language: null }),
      document('full', { status: 'Failed', failure: 'QuotaExceeded', sections: 0 }),
      document('scan', { status: 'Failed', failure: 'NoText', sections: 0, uploadedBy: 'Deniz Örnek' }),
    ],
  });
  let loads = 0;
  page.on('request', (request) => { if (request.url().endsWith('/documents')) loads++; });
  await page.goto('/?page=documents');
  await expect(list(page)).toContainText('toplam metin sınırı aşıldı');
  await expect(list(page)).toContainText('Taranmış sayfalar henüz okunamıyor');
  await expect(list(page)).toContainText('Yükleyen: Deniz Örnek');
  await expect(list(page)).toContainText('1 belge işleniyor.');

  await page.evaluate(() => Object.assign(window, { pretendHidden: true }));
  const before = loads;
  await page.clock.runFor(10_000);
  expect(loads).toBe(before);

  server.documents = [document('b')];
  await page.evaluate(() => Reflect.deleteProperty(window, 'pretendHidden'));
  await page.clock.runFor(3500);
  await expect(list(page).locator('.status')).toHaveText(['Hazır']);
  const settled = loads;
  await page.clock.runFor(10_000);
  expect(loads).toBe(settled);
});

test('every refused upload is explained, and at most two run at once', async ({ page }) => {
  await withDocuments(page);
  const reasons = { 400: 'Dosya adı kullanılamıyor', 408: 'çok uzun sürdüğü için', 409: 'yer kalmadı', 413: "20 MB'den büyük", 415: 'Bu dosya okunamıyor', 429: 'çok fazla dosya yükleniyor' };
  let running = 0;
  let most = 0;
  await page.route('**/api/v1/documents', async (route) => {
    if (route.request().method() !== 'POST') return route.fallback();
    most = Math.max(most, ++running);
    await new Promise((resolve) => { setTimeout(resolve, 100); });
    running--;
    return route.fulfill(problem(parseInt(route.request().headers()['x-file-name']!, 10)));
  });
  await page.goto('/?page=documents');
  await page.locator('input[type=file]').setInputFiles(Object.keys(reasons).map((status) => textFile(`${status}.txt`, 'x')));
  for (const [status, reason] of Object.entries(reasons)) {
    await expect(page.locator('.uploads li').filter({ hasText: `${status}.txt` })).toContainText(reason);
  }
  expect(most).toBe(2);
});

test('dropped files are uploaded', async ({ page }) => {
  await withDocuments(page);
  await page.route('**/api/v1/documents', (route) => (route.request().method() === 'POST' ? route.fulfill({ status: 201, json: document('c') }) : route.fallback()));
  await page.goto('/?page=documents');
  const dataTransfer = await page.evaluateHandle(() => {
    const transfer = new DataTransfer();
    transfer.items.add(new File(['x'], 'ş dropped.txt'));
    return transfer;
  });
  await page.locator('.drop').dispatchEvent('drop', { dataTransfer });
  await expect(page.locator('.uploads li')).toContainText('ş dropped.txt');
  await expect(page.locator('.uploads li')).toContainText('Yüklendi');
});

test('files that wait when the session ends are never sent for the next account', async ({ page }) => {
  const server = await withDocuments(page);
  const sent: string[] = [];
  await page.route('**/api/v1/documents', (route) => {
    if (route.request().method() !== 'POST') return route.fallback();
    // Never answered: only the end of the session can stop these.
    sent.push(route.request().headers()['x-file-name']!);
  });
  await page.route('**/api/v1/search', (route) => route.fulfill({ status: 401 }));
  await page.goto('/?page=documents');
  await page.locator('input[type=file]').setInputFiles(['1', '2', '3', '4'].map((name) => textFile(`${name}.txt`, name)));
  await expect.poll(() => sent.length).toBe(2);

  server.signedIn = false;
  await submit(page, 'Ara');
  await expect(page.getByText('Oturumunuz sona erdi.')).toBeVisible();
  await page.getByLabel('E-posta').fill('umut@example.test');
  await page.getByLabel('Parola').fill('a long test password');
  await page.getByRole('button', { name: 'Giriş yap' }).click();
  await expect(list(page)).toContainText('a.md');
  await expect(page.locator('.uploads li')).toHaveCount(0);
  await page.waitForTimeout(300);
  expect(sent).toHaveLength(2);
});

test('a failed deletion says so and keeps the document', async ({ page }) => {
  await withDocuments(page);
  await page.route('**/api/v1/documents/a', (route) => route.fulfill({ status: 500 }));
  await page.goto('/?page=documents');
  await page.getByRole('button', { name: 'Sil: a.md' }).click();
  await page.getByRole('dialog').getByRole('button', { name: 'Sil', exact: true }).click();
  await expect(page.getByRole('dialog').getByRole('alert')).toContainText('beklenmeyen bir yanıt');
  await page.keyboard.press('Escape');
  await expect(list(page)).toContainText('a.md');
});

test('a list that cannot be loaded offers another try', async ({ page }) => {
  await withDocuments(page);
  let broken = true;
  await page.route('**/api/v1/documents', (route) => (broken ? route.fulfill({ status: 500 }) : route.fallback()));
  await page.goto('/?page=documents');
  await expect(list(page).getByRole('alert')).toContainText('Belgeler yüklenemedi');
  broken = false;
  await list(page).getByRole('button', { name: 'Yeniden dene' }).click();
  await expect(list(page)).toContainText('a.md');
});
