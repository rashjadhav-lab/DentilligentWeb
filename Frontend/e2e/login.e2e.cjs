/*
 * End-to-end login tests in a real browser against the running API + local replica DB.
 * Prerequisites (see README): API on :5080 with EMAIL_PROVIDER=file and EMAIL_FILE_DIR=$MAIL_DIR,
 * Angular dev server on :4200. Run:  MAIL_DIR=... node e2e/login.e2e.cjs
 */
const { chromium, devices } = require('playwright');
const fs = require('fs');
const path = require('path');
const assert = require('assert/strict');

const BASE = process.env.E2E_BASE_URL || 'http://127.0.0.1:4200';
const MAIL_DIR = process.env.MAIL_DIR;
const SHOTS = process.env.SHOT_DIR || path.join(__dirname, 'screenshots');
fs.mkdirSync(SHOTS, { recursive: true });

/** Reads the newest OTP emailed to `to` after `since` (the API writes .eml files in dev). */
async function codeFor(to, since) {
  for (let i = 0; i < 60; i++) {
    const files = fs.existsSync(MAIL_DIR) ? fs.readdirSync(MAIL_DIR).filter((f) => f.endsWith('.eml')) : [];
    const hits = files
      .map((f) => path.join(MAIL_DIR, f))
      .filter((f) => fs.statSync(f).mtimeMs >= since)
      .map((f) => fs.readFileSync(f, 'utf8'))
      .filter((t) => t.startsWith(`To: ${to}\r\n`));
    if (hits.length) return hits[hits.length - 1].match(/\b\d{6}\b/)[0];
    await new Promise((r) => setTimeout(r, 250));
  }
  throw new Error(`No OTP email for ${to}`);
}

async function requestCode(page, email) {
  await page.goto(`${BASE}/login`);
  const since = Date.now() - 1000;
  await page.fill('#email', email);
  await page.click('button[type=submit]');
  await page.waitForURL('**/login/verify');
  return codeFor(email, since);
}

async function typeCode(page, code) {
  await page.locator('app-otp-input input').first().click();
  await page.keyboard.type(code, { delay: 30 });
}

const results = [];
async function test(name, fn) {
  try {
    await fn();
    results.push(['PASS', name]);
  } catch (e) {
    results.push(['FAIL', name, e.message.split('\n')[0]]);
  }
}

(async () => {
  const browser = await chromium.launch();
  const desktop = { viewport: { width: 1280, height: 800 }, deviceScaleFactor: 1 };

  await test('protected page redirects anonymous users to login', async () => {
    const page = await (await browser.newContext(desktop)).newPage();
    await page.goto(`${BASE}/dashboard`);
    await page.waitForURL('**/login?returnUrl=%2Fdashboard');
    await page.screenshot({ path: path.join(SHOTS, 'login-desktop.png') });
  });

  await test('invalid email shows a validation message and stays on login', async () => {
    const page = await (await browser.newContext(desktop)).newPage();
    await page.goto(`${BASE}/login`);
    await page.fill('#email', 'not-an-email');
    await page.click('button[type=submit]');
    await page.getByText('Enter a valid email address').waitFor();
    assert.match(page.url(), /\/login$/);
  });

  await test('full login: email → code → dashboard, survives reload, sign out', async () => {
    const page = await (await browser.newContext(desktop)).newPage();
    const code = await requestCode(page, 'active@test.local');
    await page.screenshot({ path: path.join(SHOTS, 'otp-desktop.png') });
    await typeCode(page, code); // auto-submits on the sixth digit
    await page.waitForURL('**/dashboard');
    await page.getByRole('heading', { name: 'Active Client' }).waitFor();
    // Every field the brief asks for on the dashboard:
    const text = await page.locator('main').innerText();
    for (const t of ['1001', 'active@test.local', '98000 00001', '1 Test Road', 'Pune', '11', 'Active']) {
      assert.ok(text.includes(t), `dashboard shows ${t}`);
    }
    await page.screenshot({ path: path.join(SHOTS, 'dashboard-desktop.png') });

    await page.getByRole('link', { name: 'My profile' }).click();
    await page.waitForURL('**/profile');
    await page.getByRole('heading', { name: 'My profile' }).waitFor();
    await page.getByText('Scanner ID').waitFor();
    assert.equal(await page.locator('main input, main textarea').count(), 0, 'profile is read-only');
    await page.screenshot({ path: path.join(SHOTS, 'profile-desktop.png') });
    await page.getByRole('link', { name: 'Dashboard' }).click();
    await page.waitForURL('**/dashboard');

    const cookies = await page.context().cookies();
    const session = cookies.find((c) => c.name === 'cp_session');
    assert.ok(session, 'session cookie set');
    assert.equal(session.httpOnly, true, 'session cookie must be HttpOnly');
    assert.equal(await page.evaluate(() => document.cookie.includes('cp_session')), false, 'JS cannot read session');
    assert.equal(await page.evaluate(() => JSON.stringify(localStorage)), '{}', 'nothing in localStorage');

    await page.reload();
    await page.getByRole('heading', { name: 'Active Client' }).waitFor();

    await page.locator('.user__signout').click();
    await page.waitForURL('**/login');
    await page.goto(`${BASE}/dashboard`);
    await page.waitForURL('**/login?returnUrl=%2Fdashboard');
  });

  await test('wrong code shows an error, then the right code works', async () => {
    const page = await (await browser.newContext(desktop)).newPage();
    const code = await requestCode(page, 'admin@test.local');
    await typeCode(page, code === '000000' ? '111111' : '000000');
    await page.locator('.alert--error').waitFor();
    assert.match(await page.locator('.alert--error').innerText(), /incorrect/i);
    await page.screenshot({ path: path.join(SHOTS, 'otp-error-desktop.png') });
    await typeCode(page, code);
    await page.waitForURL('**/dashboard');
    await page.locator('nav').getByRole('link', { name: 'Admin' }).waitFor(); // admin-only menu item
  });

  await test('shared email shows account picker and opens the chosen account', async () => {
    const page = await (await browser.newContext(desktop)).newPage();
    const code = await requestCode(page, 'dup@test.local');
    await typeCode(page, code);
    await page.waitForURL('**/login/select-account');
    assert.equal(await page.locator('.account').count(), 2);
    await page.screenshot({ path: path.join(SHOTS, 'account-picker-desktop.png') });
    await page.locator('.account', { hasText: '1005' }).click();
    await page.waitForURL('**/dashboard');
    await page.getByText('1005').first().waitFor();
  });

  await test('unknown email gets the same screen as a registered one', async () => {
    const page = await (await browser.newContext(desktop)).newPage();
    await page.goto(`${BASE}/login`);
    await page.fill('#email', 'nobody-registered@test.local');
    await page.click('button[type=submit]');
    await page.waitForURL('**/login/verify');
    await page.getByText('Check your email').waitFor();
  });

  await test('phone layout: login and code entry fit without horizontal scroll', async () => {
    const ctx = await browser.newContext({ ...devices['iPhone 13'] });
    const page = await ctx.newPage();
    await page.goto(`${BASE}/login`);
    await page.screenshot({ path: path.join(SHOTS, 'login-phone.png') });
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), true);
    await page.fill('#email', 'inactive@test.local');
    await page.click('button[type=submit]');
    await page.waitForURL('**/login/verify');
    await page.screenshot({ path: path.join(SHOTS, 'otp-phone.png') });
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), true);
  });

  await test('phone layout: inactive client dashboard, menu navigation to profile', async () => {
    const ctx = await browser.newContext({ ...devices['iPhone 13'] });
    const page = await ctx.newPage();
    const code = await (async () => {
      await page.goto(`${BASE}/login`);
      const since = Date.now() - 1000;
      await page.fill('#email', 'oldadmin@test.local');
      await page.click('button[type=submit]');
      await page.waitForURL('**/login/verify');
      return codeFor('oldadmin@test.local', since);
    })();
    await typeCode(page, code);
    await page.waitForURL('**/dashboard');
    await page.locator('.banner--warn').waitFor(); // inactive account warning
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), true);
    await page.screenshot({ path: path.join(SHOTS, 'dashboard-phone.png'), fullPage: true });

    await page.getByRole('button', { name: 'Menu' }).click();
    await page.screenshot({ path: path.join(SHOTS, 'menu-phone.png') });
    await page.locator('nav').getByRole('link', { name: 'My profile' }).click();
    await page.waitForURL('**/profile');
    await page.getByRole('heading', { name: 'My profile' }).waitFor();
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), true);
  });

  await browser.close();
  for (const r of results) console.log(r.join('  '));
  const failed = results.filter((r) => r[0] === 'FAIL').length;
  console.log(`\n${results.length - failed} passed, ${failed} failed`);
  process.exit(failed ? 1 : 0);
})();
