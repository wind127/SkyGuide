// Optional development test. Usage and prerequisites are in CONTRIBUTING.md.
const fs = require('node:fs');
const path = require('node:path');
const { createServer } = require('node:http');
const assert = require('node:assert/strict');
const { chromium } = require('playwright-core');

const root = path.resolve(__dirname, '..', 'docs');
const output = path.resolve(process.argv[2] || 'artifacts/site');
const mime = { '.html': 'text/html', '.css': 'text/css', '.js': 'text/javascript',
  '.svg': 'image/svg+xml', '.png': 'image/png', '.gif': 'image/gif' };
const server = createServer((req, res) => {
  const pathname = req.url.split('?')[0];
  const name = pathname === '/' ? '/index.html' : pathname;
  if (!/^\/(index\.html|assets\/(demo\/)?[\w.-]+)$/.test(name)) return res.writeHead(404).end();
  const file = path.join(root, name);
  if (!fs.existsSync(file) || !mime[path.extname(file)]) return res.writeHead(404).end();
  res.writeHead(200, { 'Content-Type': mime[path.extname(file)] });
  fs.createReadStream(file).pipe(res);
});

async function test() {
  fs.mkdirSync(output, {recursive: true});
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  const url = 'http://127.0.0.1:' + server.address().port + '/';
  const browser = await chromium.launch({channel: 'msedge', headless: true, args: ['--disable-gpu']});
  try {
    const page = await browser.newPage({reducedMotion: 'reduce', locale: 'zh-CN'});
    page.setDefaultTimeout(20000);
    const errors = [];
    page.on('pageerror', e => errors.push(e.message));
    page.on('response', r => { if (!r.ok()) errors.push(r.url() + ' ' + r.status()); });
    await page.route('**/*', route => {
      if (route.request().url().startsWith(url)) return route.continue();
      errors.push('Unexpected remote resource: ' + route.request().url());
      return route.abort();
    });
    // Never modify the operator's clipboard or grant any device access.
    await page.addInitScript(() => {
      Object.defineProperty(navigator, 'clipboard', {value: {writeText: async t => {
        if (window.blockCopy) throw new Error('permission denied');
        window.copiedText = t;
      }}});
    });
    await page.goto(url, {waitUntil: 'networkidle'});
    const screen = page.locator('#screen');
    const snapshot = async (name, locator) => {
      await page.locator('#frame').evaluate(img => img.decode());
      await locator.screenshot({path: path.join(output, name + '.png'), animations: 'disabled'});
    };
    const state = async key => {
      assert.equal(await screen.getAttribute('data-frame'), key);
      await page.locator('#frame').evaluate(img => img.decode());
      assert.equal(await page.locator('#frame').getAttribute('src'), 'assets/demo/' + key + '.png');
    };
    const target = async name => page.locator('#targets').getByRole('button', {name, exact: true}).click();
    for (const width of [1440, 1280, 1024, 820, 768, 390, 360, 320]) {
      await page.setViewportSize({width, height: 920});
      await page.evaluate(() => window.scrollTo(0, 0));
      await page.locator('[data-demo=theme]').click();
      await state('theme');
      const overflow = await page.evaluate(() => document.body.scrollWidth - window.innerWidth);
      assert(overflow <= 1, 'horizontal overflow at ' + width);
      if ([1440, 1024, 390, 320].includes(width)) {
        await snapshot('hero-' + width, page.locator('.sky'));
        if (width === 1440) {
          await page.locator('body').evaluate(el => el.classList.add('poster'));
          assert(await page.locator('h1').evaluate(h => h.offsetHeight < parseFloat(getComputedStyle(h).lineHeight) * 2.1));
          await snapshot('skyguide', page.locator('.sky'));
          await page.locator('body').evaluate(el => el.classList.remove('poster'));
        }
        if (width === 1440 || width === 390)
          await page.screenshot({fullPage: true, path: path.join(output, 'page-' + width + '.png')});
      }
      await target('设置'); await state('settings');
      await target('外观'); await state('colors');
      await target('深色'); await state('dark');
      await page.locator('#reset').click(); await state('theme');
      await page.locator('[data-demo=export]').click();
      await target('导出'); await state('format');
      await target('JPG'); await state('correct');
      if (width === 1440) await snapshot('wrong-format', page.locator('.sky'));
      await target('PNG'); await state('confirm');
      await target('导出为 PNG'); await state('exported');
      await page.locator('[data-try=network]').click();
      await state('network'); await target('重试'); await state('online');
      await page.locator('#next').click(); await state('network');
      console.log(width + ' · 11 frames · intentional error and recovery OK');
    }
    await page.locator('[data-try=export]').click(); await state('format');
    await page.locator('#targets button').first().focus();
    await page.keyboard.press('Enter'); await state('confirm');
    await page.keyboard.press('Enter'); await state('exported');
    await page.locator('[data-copy]').first().click();
    const prompt = await page.locator('#prompt').textContent();
    assert.equal(await page.evaluate(() => window.copiedText), prompt);
    assert(prompt.includes('https://github.com/wind127/SkyGuide') && prompt.includes('SHA-256'));
    await page.evaluate(() => { window.blockCopy = true; });
    await page.locator('[data-copy]').last().click();
    assert.equal(await page.evaluate(() => window.getSelection().toString()), prompt);
    for (const name of ['theme', 'export', 'network', 'toString']) {
      await page.goto(url + '?demo=' + name + '#demo');
      await state(name === 'toString' ? 'theme' : name);
    }
    function installPrompt(file) {
      const text = fs.readFileSync(path.join(root, '..', file), 'utf8');
      const block = text.match(/^```text\r?\n([^\r\n]+)\r?\n```\r?$/m);
      assert(block, file + ' needs a one-line install prompt in a text block');
      return block[1];
    }
    assert.equal(installPrompt('README.zh-CN.md'), prompt, 'The Chinese README and site should match.');
    assert.match(prompt, /同一版本的 SHA256SUMS.*不一致就停止.*无需共享屏幕.*导出练习/);
    const english = installPrompt('README.md');
    assert(english.includes('https://github.com/wind127/SkyGuide'));
    assert.match(english, /SHA256SUMS from the same release.*stop on any mismatch.*export lesson.*without sharing my screen/i);
    assert.deepEqual(errors, []);
    console.log('Keyboard navigation, prompt copy, fallback, local assets OK');
  } finally { await browser.close(); }
}

test().catch(error => { console.error(error); process.exitCode = 1; }).finally(() => server.close());
