import { expect, test, type Page } from '@playwright/test';

// The behavior is tested in English; language.spec.ts covers Turkish, the default, and switching.
test.use({
  storageState: { cookies: [], origins: [{ origin: 'http://127.0.0.1:5090', localStorage: [{ name: 'language', value: 'en' }] }] },
});

const at = (time: string) => `/?incident=INC-2041&at=2026-11-17T${time}:00Z`;
const verdict = (page: Page) => page.getByRole('region', { name: 'Analysis' }).getByRole('heading').first();
const slider = (page: Page) => page.getByRole('slider', { name: 'Moment in the incident' });
const hypotheses = (page: Page) => page.locator('.hypotheses > li');
const NO_CAUSE = 'Not enough evidence to name a cause';
const LEAK = 'A deployment introduced a database connection leak';

test('the conclusion follows the evidence from turning point to turning point', async ({ page }) => {
  await page.goto('/');
  await expect(slider(page)).toHaveAttribute('aria-valuetext', /^14:08 UTC/);
  await expect(verdict(page)).toHaveText(NO_CAUSE);

  const next = page.getByRole('button', { name: 'Skip to next turning point' });
  const steps: [string, RegExp[]][] = [
    ['14:12', [/Open question.*connection leak/, /Open question.*payment gateway/]],
    ['14:18', [/Open question.*connection leak/, /Ruled out.*payment gateway/]],
  ];
  for (const [time, expected] of steps) {
    await next.click();
    await expect(slider(page)).toHaveAttribute('aria-valuetext', new RegExp(`^${time} UTC`));
    await expect(verdict(page)).toHaveText(NO_CAUSE);
    await expect(hypotheses(page)).toHaveText(expected);
    await expect(page.getByText('a person must approve it')).toHaveCount(0);
  }

  await next.click();
  await expect(verdict(page)).toHaveText(LEAK);
  await expect(page.getByText('Roll back to the previous release.')).toBeVisible();
  await expect(page.getByText('a person must approve it')).toBeVisible();

  // No turning point is left, which the control must not tell before the end.
  await expect(next).toHaveAttribute('aria-disabled', 'false');
  await next.click();
  await expect(slider(page)).toHaveAttribute('aria-valuetext', /^14:40 UTC/);
  await expect(next).toHaveAttribute('aria-disabled', 'true');
});

test('nothing from the future is on the page', async ({ page }) => {
  await page.goto(at('14:08'));
  await expect(verdict(page)).toHaveText(NO_CAUSE);

  await expect(page.getByText('What happens later stays hidden.')).toBeVisible();
  const text = await page.locator('main').innerText();
  expect(text).not.toMatch(/idle in an open transaction|Rollback of|Resolved|connection leak|Ruled out|(20|25) (later )?events| of 25/);
});

test('a later conclusion never shows while an earlier moment is loading', async ({ page }) => {
  await page.goto(at('14:21'));
  await expect(verdict(page)).toHaveText(LEAK);

  let release = () => {};
  const held = new Promise<void>((resolve) => { release = resolve; });
  await page.route('**/analysis?at=*14%3A12*', async (route) => {
    await held;
    await route.continue();
  });
  await page.getByRole('list', { name: 'Turning points so far' }).getByRole('button', { name: /14:12/ }).click();

  await expect(page.getByText('Weighing the evidence')).toBeVisible();
  await expect(page.getByText(LEAK)).toHaveCount(1); // Only the open hypothesis in the turning point list.
  release();
  await expect(verdict(page)).toHaveText(NO_CAUSE);
});

test('works with the keyboard and moves focus to cited evidence', async ({ page }) => {
  await page.goto(at('14:20'));
  await expect(verdict(page)).toHaveText(NO_CAUSE);

  await slider(page).focus();
  await page.keyboard.press('ArrowRight');
  await expect(verdict(page)).toHaveText(LEAK);

  await page.getByRole('button', { name: 'Show evidence E14' }).first().press('Enter');
  const cited = page.getByRole('region', { name: 'Evidence' }).getByRole('listitem').filter({ hasText: 'idle in an open transaction' });
  await expect(cited).toBeFocused();
  await expect(cited).toBeInViewport();

  // Citing the same evidence again must work again.
  await page.getByRole('button', { name: 'Show evidence E14' }).first().press('Enter');
  await expect(cited).toBeFocused();
});

test('playback runs to the end and can start again', async ({ page }) => {
  await page.goto(at('14:36'));
  await page.getByRole('button', { name: 'Play', exact: true }).click();

  await expect(slider(page)).toHaveAttribute('aria-valuetext', /^14:38 UTC/);

  await expect(page.getByRole('button', { name: 'Replay' })).toBeVisible();
  await expect(slider(page)).toHaveAttribute('aria-valuetext', '14:40 UTC, 25 events known');
  await expect(page.locator('.facts')).toContainText('Resolved.');

  await page.getByRole('button', { name: 'Replay' }).click();
  await expect(page.locator('.facts')).toContainText('Ongoing');
});

test('a moment can be shared as a link', async ({ page }) => {
  await page.goto('/');
  await page.getByRole('button', { name: 'Skip to next turning point' }).click();
  await expect(page).toHaveURL(/at=2026-11-17T14%3A12/);

  await page.reload();
  await expect(slider(page)).toHaveAttribute('aria-valuetext', /^14:12 UTC/);
});

test('every incident shows its own conclusion', async ({ page }) => {
  const endings: Record<string, string> = {
    'INC-2010': NO_CAUSE,
    'INC-1987': NO_CAUSE,
    'INC-1958': NO_CAUSE,
    'INC-1920': 'The external payment gateway is slow or unavailable',
    'INC-1873': LEAK,
  };
  await page.goto('/');
  const picker = page.getByRole('combobox', { name: 'Incident' });
  for (const [id, conclusion] of Object.entries(endings)) {
    await picker.selectOption(id);
    await expect(page.locator('.facts')).toContainText(id);
    await slider(page).press('End');
    await expect(verdict(page)).toHaveText(conclusion);
  }
  await page.goBack();
  await expect(page.locator('.facts')).toContainText('INC-1920');
});

test('playback stops at a failure, and the moment loads again on the next visit', async ({ page }) => {
  await page.goto(at('14:36'));
  await expect(verdict(page)).toHaveText(LEAK);
  await page.route('**/analysis?at=*14%3A38*', (route) => route.fulfill({ status: 503 }));
  await page.getByRole('button', { name: 'Play', exact: true }).click();

  await expect(page.getByRole('alert')).toContainText('The server gave an unexpected answer');
  await expect(page.getByRole('button', { name: 'Play', exact: true })).toBeVisible();

  await page.unroute('**/analysis?at=*14%3A38*');
  await slider(page).press('ArrowLeft');
  await expect(verdict(page)).toHaveText(LEAK);
  await slider(page).press('ArrowRight');
  await expect(slider(page)).toHaveAttribute('aria-valuetext', /^14:38 UTC/);
  await expect(verdict(page)).toHaveText(LEAK);
});

test('playback keeps the focus on a citation and shows no loading message', async ({ page }) => {
  await page.goto(at('14:22'));
  await page.getByRole('button', { name: 'Play', exact: true }).click();
  const citation = page.getByRole('button', { name: 'Show evidence E08' }).first();
  await citation.focus();
  await page.evaluate(() => {
    new MutationObserver(() => {
      if (document.body.innerText.includes('Weighing')) document.body.dataset.flashed = 'yes';
    }).observe(document.body, { childList: true, subtree: true });
  });

  await expect(slider(page)).toHaveAttribute('aria-valuetext', /^14:24 UTC/);
  await expect(citation).toBeFocused();
  await expect(page.locator('body')).not.toHaveAttribute('data-flashed');
});

for (const [value, expected] of [
  ['2026-11-17T14:18:00+00:00', '14:18'],
  ['2026-11-17T14:20:40Z', '14:20'],
  ['2026-11-17T14:18:00', '14:08'], // No offset: ignored, so the default moment opens.
  ['2030-01-01T00:00:00Z', '14:40'],
  ['nonsense', '14:08'],
]) {
  test(`a link with at=${value} opens ${expected}`, async ({ page }) => {
    await page.goto(`/?incident=INC-2041&at=${value}`);
    await expect(slider(page)).toHaveAttribute('aria-valuetext', new RegExp(`^${expected} UTC`));
  });
}

test('failures are explained and can be retried', async ({ page, context }) => {
  await page.goto(at('14:08'));
  await expect(verdict(page)).toHaveText(NO_CAUSE);

  await context.setOffline(true);
  await page.getByRole('button', { name: 'Skip to next turning point' }).click();
  await expect(page.getByRole('alert')).toContainText('You are offline');

  await context.setOffline(false);
  await page.getByRole('button', { name: 'Try again' }).click();
  await expect(verdict(page)).toHaveText(NO_CAUSE);

  for (const id of ['INC-0000', 'constructor']) {
    await page.goto(`/?incident=${id}`);
    await expect(page.getByRole('alert')).toContainText('This incident does not exist.');
  }
});

test('the page never scrolls sideways', async ({ page }) => {
  await page.goto(at('14:40'));
  await expect(verdict(page)).toHaveText(LEAK);
  expect(await page.evaluate(() => document.documentElement.scrollWidth - innerWidth)).toBeLessThanOrEqual(0);
});
