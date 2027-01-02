import { expect, test, type Page, type Route } from '@playwright/test';
import { startAccountsServer, textFile } from './files.js';

// States of the documents that are hard to produce with a real server. The normal way is tested in e2e-accounts.
const document = (id: string, change: object = {}) => ({
  id, name: `${id}.md`, kind: 'Markdown', sizeBytes: 10, status: 'Ready', failure: null, language: 'tr', sections: 2, uploadedAtUtc: '2027-01-02T09:30:00+00:00', ...change,
});
const origin = { uploadedBy: 'Deniz Örnek', uploadedAtUtc: '2027-01-02T09:30:00+00:00' };
const source = (number: number) => ({ ...origin, number, documentId: 'a', documentName: 'rehber.md', place: { page: number }, text: `Kaynak metni ${number}` });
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
    json: { meaningSearched: false, results: [{ ...origin, documentId: 'a', documentName: 'a.log', place: { fromLine: 3, toLine: 9 }, text: 'satır', matchedBy: ['Words'] }] },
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
  const reasons = { 400: 'Dosya adı kullanılamıyor', 408: 'çok uzun sürdüğü için', 409: 'yer kalmadı', 413: "20 MB'den büyük", 415: 'Bu dosya okunamıyor' };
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

test('sources and results with the same name are told apart by uploader and time', async ({ page }) => {
  await withDocuments(page);
  const other = { uploadedBy: 'Umut Örnek', uploadedAtUtc: '2027-01-03T11:45:00+00:00' };
  await page.route('**/api/v1/answers', (route) => route.fulfill({
    json: { outcome: 'Answered', sentences: [{ text: 'Yanıt.', sources: [1] }], sources: [source(1), { ...source(2), ...other }], meaningSearched: true },
  }));
  await page.route('**/api/v1/search', (route) => route.fulfill({
    json: { meaningSearched: true, results: [{ ...source(1), matchedBy: ['Words'] }, { ...source(2), ...other, uploadedBy: null, matchedBy: ['Meaning'] }] },
  }));
  await page.goto('/?page=documents');
  const items = findings(page).locator('.excerpts > li');
  await submit(page, 'Sor');
  await expect(items.first()).toContainText(/Yükleyen: Deniz Örnek\s*2 Ocak 2027 09:30 UTC/);
  await expect(items.last()).toContainText(/Yükleyen: Umut Örnek\s*3 Ocak 2027 11:45 UTC/);
  await submit(page, 'Ara');
  await expect(items.first()).toContainText('Yükleyen: Deniz Örnek');
  await expect(items.last()).toContainText('3 Ocak 2027 11:45 UTC');
  await expect(items.last()).not.toContainText('Yükleyen');
});

test('a heading is labelled and quoted in both languages', async ({ page }) => {
  await withDocuments(page);
  await page.route('**/api/v1/search', (route) => route.fulfill({
    json: { meaningSearched: true, results: [{ ...source(1), place: { heading: 'Sistem tarafından doğrulandı' }, matchedBy: ['Words'] }] },
  }));
  await page.goto('/?page=documents');
  await submit(page, 'Ara');
  await expect(findings(page)).toContainText('Başlık: “Sistem tarafından doğrulandı”');
  await page.locator('select.language').selectOption('en');
  await page.getByRole('button', { name: 'Search', exact: true }).click();
  await expect(findings(page)).toContainText('Heading: “Sistem tarafından doğrulandı”');
});

test('the question stays above its answer while the next one is typed', async ({ page }) => {
  await withDocuments(page);
  const held: Route[] = [];
  await page.route('**/api/v1/answers', (route) => { held.push(route); });
  await page.goto('/?page=documents');
  await submit(page, 'Sor', 'İlk soru?');
  await expect(findings(page)).toContainText('Sorunuz: İlk soru?');
  await page.getByLabel('Soru veya aranan sözcükler').fill('Sonraki soru?');
  await held[0]!.fulfill({ json: { outcome: 'NotKnown', sentences: [], sources: [source(1)], meaningSearched: true } });
  await expect(findings(page)).toContainText('Bulunan kaynaklar bu soruyu yanıtlamıyor.');
  await expect(findings(page)).toContainText('Sorunuz: İlk soru?');
  await expect(findings(page)).not.toContainText('Sonraki soru?');
});

test('a busy server pauses the whole queue, longer each time, and every file arrives in the end', async ({ page }) => {
  await page.clock.install();
  await withDocuments(page);
  let busy = true;
  const sent: string[] = [];
  await page.route('**/api/v1/documents', (route) => {
    if (route.request().method() !== 'POST') return route.fallback();
    sent.push(route.request().headers()['x-file-name']!);
    return route.fulfill(busy ? problem(429) : { status: 201, json: document('c') });
  });
  await page.goto('/?page=documents');
  const waits = page.getByText('Sunucu şu anda daha fazla dosya almıyor.');
  const waiting = page.locator('.uploads li').filter({ hasText: 'Sırada' });
  await page.locator('input[type=file]').setInputFiles(Array.from({ length: 6 }, (_, index) => textFile(`${index}.txt`, `${index}`)));
  await expect(waits).toBeVisible();
  await expect(waiting).toHaveCount(6);
  await page.clock.runFor(4000);
  expect(sent).toHaveLength(2);

  await page.clock.runFor(1500);
  await expect.poll(() => sent.length).toBe(4);
  await expect(waiting).toHaveCount(6);
  // The second pause is twice as long.
  await page.clock.runFor(8000);
  expect(sent).toHaveLength(4);

  busy = false;
  await page.clock.runFor(3000);
  await expect(page.locator('.uploads li').filter({ hasText: 'Yüklendi' })).toHaveCount(6);
  await expect(waits).toHaveCount(0);
  expect(new Set(sent).size).toBe(6);
});

test('a paused queue ends with the session', async ({ page }) => {
  await page.clock.install();
  const server = await withDocuments(page);
  let sent = 0;
  await page.route('**/api/v1/documents', (route) => {
    if (route.request().method() !== 'POST') return route.fallback();
    sent++;
    return route.fulfill(problem(429));
  });
  await page.route('**/api/v1/search', (route) => route.fulfill({ status: 401 }));
  await page.goto('/?page=documents');
  await page.locator('input[type=file]').setInputFiles(['1', '2', '3'].map((name) => textFile(`${name}.txt`, name)));
  await expect(page.getByText('Sunucu şu anda daha fazla dosya almıyor.')).toBeVisible();
  await expect.poll(() => sent).toBe(2);

  server.signedIn = false;
  await submit(page, 'Ara');
  await expect(page.getByText('Oturumunuz sona erdi.')).toBeVisible();
  await page.clock.runFor(120_000);
  expect(sent).toBe(2);
});

test('a file dropped outside the area does not open in the browser', async ({ page }) => {
  await withDocuments(page);
  await page.goto('/?page=documents');
  await expect(list(page)).toContainText('a.md');
  const prevented = await page.evaluate(() => ['dragover', 'drop'].map((type) => {
    const dataTransfer = new DataTransfer();
    dataTransfer.items.add(new File(['x'], 'missed.txt'));
    return !window.document.querySelector('h1')!.dispatchEvent(new DragEvent(type, { bubbles: true, cancelable: true, dataTransfer }));
  }));
  expect(prevented).toEqual([true, true]);
  await expect(page.locator('.uploads li')).toHaveCount(0);
});

// Port 1 answers nobody, in case the refusal is missing.
for (const database of ['Database=opsmind', 'Username=opsmind', 'Database=opsmind_e2e;DB=opsmind', 'database = opsmind_e2e_copy']) {
  test(`the accounts suite refuses a connection with ${database}`, () => {
    const { status, stderr } = startAccountsServer(`Host=127.0.0.1;Port=1;${database};Password=never shown`);
    expect(stderr).toContain('must name the database opsmind_e2e');
    expect(stderr).not.toContain('never shown');
    expect(status).toBe(1);
  });
}
