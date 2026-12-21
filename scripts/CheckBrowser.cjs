// Run against local files only. All network requests are intercepted.
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');
assert.equal(require('playwright-core/package.json').version,
  require('./browser/package-lock.json').packages['node_modules/playwright-core'].version,
  'Refresh the site test dependencies as described in docs/CHECKS.md');
const { createHash } = require('node:crypto');
const { pathToFileURL } = require('node:url');
const path = require('node:path');

async function run() {
  const browser = await chromium.launch({ channel: 'msedge' });
  const errors = [];
  try {
    for (const width of [320, 390, 768, 1024, 1366, 1920, 375]) {
      const page = await browser.newPage({
        viewport: { width, height: 844 }, javaScriptEnabled: width !== 375,
        serviceWorkers: 'block'
      });
      page.setDefaultTimeout(5000);
      page.on('pageerror', e => errors.push(e.message));
      let response = 429;
      await page.route('**/*', route => {
        const url = route.request().url();
        if (url.startsWith('file:')) return route.continue();
        if (url.startsWith('https://formspree.io/f/')) {
          return route.fulfill({ status: response, body: '{}',
            headers: { 'Access-Control-Allow-Origin': '*' } });
        }
        errors.push(url);
        return route.abort();
      });
      await page.goto(pathToFileURL(path.resolve(__dirname, '../site/index.html')).href);
      const fits = async () => assert(await page.evaluate(() =>
        document.documentElement.scrollWidth <= innerWidth), 'Overflow at ' + width);
      await fits();
      if (width === 375) {
        assert.equal(await page.locator('.demo-step:visible').count(), 4);
        for (const id of ['fallback', 'feedback-unavailable']) assert(await page.isVisible('#' + id));
        assert(await page.isHidden('#sample'));
      } else {
        await page.click('a.button[href="#demo"]');
        assert.equal(new URL(page.url()).hash, '#demo');
        await page.getByRole('checkbox', { name: /CPI/ }).press('Space');
        assert.equal(await page.innerText('#a-cpi'), 'No Trade');
        assert.equal(await page.innerText('#sample tbody tr:first-child td:last-child'), 'Normal');
        await page.uncheck('#fed');
        for (const id of ['a-fed','b-fed']) assert.equal(await page.innerText('#' + id), 'Normal');
        await page.click('#reset-plan');
        assert.equal(await page.innerText('#a-cpi'), 'Normal');
        assert.equal(await page.innerText('#a-fed'), 'No Trade');
        for (const id of ['calendar','plan','review','rules']) {
          await page.click('[data-next]');
          assert(await page.isVisible('#step-' + id));
          await fits();
        }
        await page.click('#step-rules .shot-link');
        assert(await page.isVisible('#zoom'));
        await page.keyboard.press('Escape');
        assert(await page.isHidden('#zoom'));
        assert(await page.locator('#step-rules .shot-link').evaluate(a => document.activeElement === a));
        if (width === 390 || width === 1366) {
          const name = await page.locator('#setup-download').evaluate(a => a.pathname.split('/').pop());
          const file = (name, data) => ({ name, buffer: Buffer.from(data), mimeType: 'application/octet-stream' });
          const digest = createHash('sha256').update('sample').digest('hex');
          await page.setInputFiles('#setup-file', file(name, 'sample'));
          await page.setInputFiles('#checksum-file', file(name + '.sha256', digest + '  ' + name));
          await page.waitForSelector('#result[data-state=match]');
          await page.setInputFiles('#setup-file', file(name, 'changed'));
          await page.waitForSelector('#result[data-state=error]');
          await page.fill('#feedback textarea', 'Synthetic test');
          await page.click('#feedback button');
          await page.waitForSelector('#feedback-status[data-state=error]');
          assert.equal(await page.inputValue('#feedback textarea'), 'Synthetic test');
          response = 200;
          await page.click('#feedback button');
          await page.waitForSelector('#feedback-status[data-state=success]');
          assert.equal(await page.inputValue('#feedback textarea'), '');
        }
      }
      console.log('OK', width);
      await page.close();
    }
    assert.deepEqual(errors, []);
  } finally { await browser.close(); }
}
run().catch(error => { console.error(error); process.exitCode = 1; });
