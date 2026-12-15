const { test, expect } = require('@playwright/test');

async function mockApi(context) {
  const calls = [];
  let state = 'undecided';
  await context.route('**/api/**', async route => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const body = request.method() === 'POST' ? request.postDataJSON() : null;
    calls.push({ path, body });
    if (path.endsWith('/privacy/state')) return route.fulfill({ json: { state } });
    if (path.endsWith('/privacy/consent')) { state = body.accepted ? 'accepted' : 'rejected'; return route.fulfill({ json: { state } }); }
    if (path.includes('/analytics/')) return route.fulfill({ status: path.endsWith('/session') ? 200 : 204, ...(path.endsWith('/session') ? { json: {} } : {}) });
    if (path.endsWith('/feedback') || path.endsWith('/contact/submit')) return route.fulfill({ status: 202, json: { success: true, message: 'Zur Zustellung angenommen.' } });
    if (path.endsWith('/admin/csrf')) return route.fulfill({ json: { token: 'test-csrf' } });
    if (path.endsWith('/admin/stats')) return route.fulfill({ json: { scope: 'Nur Zustimmung', views: 7, sessions: 5, averageActiveSeconds: 30, averageMaxScroll: 100, engagementRate: 80, trend: [], sections: [{ section: '<img src=x onerror="window.injected=true">', activeSeconds: 1 }] } });
    return route.fulfill({ status: 404 });
  });
  return calls;
}

test('no optional requests before consent or after rejection and reload', async ({ context, page }) => {
  const calls = await mockApi(context);
  const external = [];
  page.on('request', r => { if (!r.url().startsWith('http://127.0.0.1:4189')) external.push(r.url()); });
  await page.goto('/');
  await expect(page.locator('#consent-banner')).toBeVisible();
  expect(calls.filter(x => x.path.includes('/analytics/'))).toHaveLength(0);
  await page.locator('#consent-reject').click();
  await expect(page.locator('#consent-banner')).toBeHidden();
  await page.reload();
  await expect(page.locator('#consent-banner')).toBeHidden();
  expect(calls.filter(x => x.path.includes('/analytics/'))).toHaveLength(0);
  expect(external).toHaveLength(0);
});

test('one view per tab and revocation stops both tabs', async ({ context, page }) => {
  const calls = await mockApi(context);
  await page.goto('/');
  await page.locator('#consent-accept').click();
  await expect.poll(() => calls.filter(x => x.path.endsWith('/views')).length).toBe(1);
  const second = await context.newPage();
  await second.goto('/');
  await expect.poll(() => calls.filter(x => x.path.endsWith('/views')).length).toBe(2);
  const ids = calls.filter(x => x.path.endsWith('/views')).map(x => x.body.id);
  expect(new Set(ids).size).toBe(2);
  await page.locator('#privacy-settings').click();
  await page.locator('#consent-reject').click();
  await expect(page.locator('#privacy-status')).toContainText('deaktiviert');
  const count = calls.filter(x => x.path.includes('/analytics/')).length;
  await page.clock.install(); await second.clock.install();
  await page.clock.fastForward(31000); await second.clock.fastForward(31000);
  expect(calls.filter(x => x.path.includes('/analytics/'))).toHaveLength(count);
});

test('quick feedback sends no browser or device attributes', async ({ context, page }) => {
  const calls = await mockApi(context);
  await page.goto('/');
  await page.locator('#quick-feedback-btn').click();
  await expect.poll(() => calls.filter(x => x.path.endsWith('/feedback')).length).toBe(1);
  expect(calls.find(x => x.path.endsWith('/feedback')).body).toEqual({ honeyPot: '' });
});

test('contact form posts only contact fields and never places them in the URL', async ({ context, page }) => {
  const calls = await mockApi(context);
  await page.goto('/');
  await page.locator('#consent-reject').click();
  await page.locator('#f-name').fill('Lokaler Test');
  await page.locator('#f-email').fill('test@example.invalid');
  await page.locator('#f-msg').fill('Nur ein lokaler Test ohne echten Versand.');
  await page.locator('.contact-form button[type=submit]').click();
  await expect.poll(() => calls.filter(x => x.path.endsWith('/contact/submit')).length).toBe(1);
  expect(calls.find(x => x.path.endsWith('/contact/submit')).body).toEqual({ name: 'Lokaler Test', email: 'test@example.invalid', message: 'Nur ein lokaler Test ohne echten Versand.', honeyPot: '' });
  expect(new URL(page.url()).search).toBe('');
  await expect(page.locator('.form-status')).toContainText('angenommen');
  expect(calls.filter(x => x.path.includes('/analytics/'))).toHaveLength(0);
});

test('dashboard renders untrusted content as text', async ({ context, page }) => {
  await mockApi(context);
  await page.goto('/dashboard.html');
  await expect(page.locator('#sections')).toContainText('<img src=x');
  await expect(page.locator('#sections img')).toHaveCount(0);
  expect(await page.evaluate(() => window.injected)).toBeUndefined();
  await page.screenshot({ path: 'test-results/dashboard.png', fullPage: true });
});

test('hidden tabs stop periodic transmission and resume without hidden time', async ({ context, page }) => {
  const calls = await mockApi(context);
  await page.clock.install();
  await page.goto('/');
  await page.locator('#consent-accept').click();
  await expect.poll(() => calls.filter(x => x.path.endsWith('/views')).length).toBe(1);
  await page.clock.fastForward(16000);
  await expect.poll(() => calls.filter(x => x.path.endsWith('/batch')).length).toBe(1);
  await page.evaluate(() => {
    window.testHidden = true;
    Object.defineProperty(document, 'hidden', { get: () => window.testHidden });
    document.dispatchEvent(new Event('visibilitychange'));
  });
  await expect.poll(() => calls.filter(x => x.path.endsWith('/batch')).length).toBe(2);
  const before = calls.filter(x => x.path.endsWith('/batch')).at(-1).body.items[0].activeMs;
  await page.clock.fastForward(61000);
  expect(calls.filter(x => x.path.endsWith('/batch'))).toHaveLength(2);
  await page.evaluate(() => { window.testHidden = false; document.dispatchEvent(new Event('visibilitychange')); });
  await page.clock.fastForward(16000);
  await expect.poll(() => calls.filter(x => x.path.endsWith('/batch')).length).toBe(3);
  expect(calls.filter(x => x.path.endsWith('/batch')).at(-1).body.items[0].activeMs - before).toBeLessThanOrEqual(4000);
});

test('mobile consent remains usable by keyboard when storage is blocked', async ({ context, page }) => {
  const calls = await mockApi(context);
  await page.setViewportSize({ width: 390, height: 844 });
  await context.addInitScript(() => Object.defineProperty(window, 'localStorage', { get() { throw new Error('Storage disabled'); } }));
  await page.goto('/');
  await expect(page.locator('#consent-reject')).toBeVisible();
  await expect(page.locator('#consent-accept')).toBeVisible();
  await page.screenshot({ path: 'test-results/mobile-consent.png' });
  await page.locator('#consent-reject').focus(); await page.keyboard.press('Enter');
  await expect(page.locator('#consent-banner')).toBeHidden();
  expect(calls.filter(x => x.path.includes('/analytics/'))).toHaveLength(0);
});
