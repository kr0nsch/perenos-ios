import assert from 'node:assert/strict';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { spawnSync } from 'node:child_process';
import { chromium } from 'playwright';
import { preview } from 'vite';

const ROOT = resolve(import.meta.dirname, '..');
const VERSION = JSON.parse(readFileSync(resolve(ROOT, 'package.json'), 'utf8')).version;
const BASE = '/perenos-ios/';
const LATEST_RELEASE = 'https://api.github.com/repos/kr0nsch/perenos-ios/releases/latest';
const screenshots = resolve(ROOT, 'artifacts/site-check');
mkdirSync(screenshots, { recursive: true });
const report = { pages: [], viewports: [], noJs: [], screenshots: [] };
let server;
let browser;

async function startServer() {
  const python = process.platform === 'win32' ? 'python' : 'python3';
  const directory = resolve(ROOT, 'artifacts/site-test/perenos-ios');
  const build = spawnSync(python, ['site/build.py', '--output', directory], { cwd: ROOT, encoding: 'utf8' });
  if (build.error) throw build.error;
  if (build.status !== 0) throw new Error(build.stdout + build.stderr);
  // Serve the Pages output without an SPA fallback. Let the OS choose a free port.
  return preview({
    configFile: false,
    base: BASE,
    appType: 'mpa',
    build: { outDir: directory },
    preview: { host: '127.0.0.1', port: 0 },
  });
}

async function newContext(options) {
  const context = await browser.newContext(options);
  // UI tests must not depend on the live releases API. A page route can supply test assets.
  await context.route(LATEST_RELEASE, route => route.fulfill({ json: {} }));
  return context;
}

function trackBrowserErrors(page) {
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  page.on('console', message => {
    if (message.type() !== 'error') return;
    const { url, lineNumber } = message.location();
    errors.push(url ? `${url}:${lineNumber + 1}: ${message.text()}` : message.text());
  });
  page.on('requestfailed', request => {
    // Switching themes can intentionally cancel an in-flight image request.
    const reason = request.failure()?.errorText;
    if (reason !== 'net::ERR_ABORTED') errors.push(`${request.method()} ${request.url()}: ${reason}`);
  });
  page.on('response', response => {
    if (response.status() >= 400) errors.push(`HTTP ${response.status()} ${response.url()}`);
  });
  return errors;
}

async function checkMetadata(page, canonical, type) {
  const content = selector => page.locator(selector).getAttribute('content');
  assert.equal(await page.locator('link[rel="canonical"]').getAttribute('href'), canonical);
  assert.equal(await content('meta[property="og:url"]'), canonical);
  assert.equal(await content('meta[name="twitter:card"]'), 'summary_large_image');
  const image = await content('meta[property="og:image"]');
  const suffix = (await page.locator('html').getAttribute('lang')) === 'en' ? '-en' : '';
  assert.equal(image, 'https://kr0nsch.github.io/perenos-ios/assets/social' + suffix + '.png');
  const cover = await page.evaluate(async url => {
    const img = new Image();
    img.src = new URL(url).pathname;
    await img.decode();
    return [img.naturalWidth, img.naturalHeight];
  }, image);
  assert.deepEqual(cover, [1200, 630]);
  assert.equal(await content('meta[name="twitter:image"]'), image);
  for (const field of ['title', 'description', 'image:alt']) {
    const value = await content(`meta[property="og:${field}"]`);
    assert.ok(value?.trim());
    assert.equal(await content(`meta[name="twitter:${field}"]`), value);
  }
  assert.equal(await page.title(), await content('meta[property="og:title"]'));
  assert.equal(await content('meta[name="description"]'), await content('meta[property="og:description"]'));
  for (const selector of ['link[rel="stylesheet"]', 'script[src*="app.js"]']) {
    const path = await page.locator(selector).evaluate(node => node.href || node.src);
    assert.match(path, /\?v=[0-9a-f]{12}$/);
  }
  const schemas = (await page.locator('script[type="application/ld+json"]').allTextContents()).map(text => JSON.parse(text));
  assert.equal(schemas.find(schema => schema['@type'] === type)?.url, canonical);
  return schemas;
}

async function checkStillDemo(page) {
  assert.equal(await page.locator('#motion-toggle').getAttribute('aria-pressed'), 'false');
  assert.equal(await page.locator('#demo-image').isVisible(), true);
  assert.equal(await page.locator('#demo-animation').isVisible(), false);
  assert.equal(await page.locator('#demo-animation').getAttribute('src'), null);
}

async function checkLayout(page, width, theme) {
  const overflow = await page.evaluate(() => ({ viewport: innerWidth, document: document.documentElement.scrollWidth, body: document.body.scrollWidth }));
  assert.ok(overflow.document <= overflow.viewport + 1, `Horizontal overflow at ${width}: ${JSON.stringify(overflow)}`);
  assert.ok(overflow.body <= overflow.viewport + 1, `Body overflow at ${width}: ${JSON.stringify(overflow)}`);
  assert.equal(await page.locator('html').getAttribute('data-theme'), theme);
  assert.equal(await page.locator('#hero-title').isVisible(), true);
  await page.evaluate(() => document.fonts.ready);
  assert.ok(await page.locator('.demo-stage').evaluate(el => el.scrollWidth <= el.clientWidth + 1),
    `Demo cropped at ${width}px`);
  assert.ok(await page.locator('.demo-toolbar').evaluate(el => el.scrollWidth <= el.clientWidth + 1),
    `Toolbar cropped at ${width}px`);
  await page.locator('#demo-image').evaluate(img => img.decode());
  await checkStillDemo(page);
  assert.equal(await page.locator('#full-video').evaluate(video => video.autoplay), false);
  assert.equal(await page.locator('#full-video').getAttribute('preload'), 'none');
  assert.equal(await page.locator('#full-video').evaluate(video => video.paused), true);
}

async function capture(page, name, selector) {
  const path = resolve(screenshots, `${name}.png`);
  if (selector) {
    const locator = page.locator(selector);
    await locator.scrollIntoViewIfNeeded();
    await locator.screenshot({ path });
  } else {
    await page.evaluate(() => scrollTo(0, 0));
    await page.screenshot({ path, fullPage: true });
  }
  report.screenshots.push(`artifacts/site-check/${name}.png`);
}

try {
  server = await startServer();
  const PAGE = `http://127.0.0.1:${server.httpServer.address().port}${BASE}`;
  report.pages = [PAGE, `${PAGE}guide/`, `${PAGE}en/`];
  assert.equal((await fetch(`${PAGE}missing-test-page/`, { method: 'HEAD' })).status, 404);
  const executablePath = process.env.PERENOS_BROWSER_EXECUTABLE || [
    'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
  ].find(existsSync);
  browser = await chromium.launch({ executablePath, headless: true });

  for (const width of [320, 390, 768, 1024, 1120, 1440]) {
    const context = await newContext({ viewport: { width, height: 820 }, reducedMotion: 'reduce' });
    const page = await context.newPage();
    page.setDefaultTimeout(6000);
    for (const route of ['', 'en/', 'guide/']) {
      await page.goto(PAGE + route, { waitUntil: 'domcontentloaded' });
      await page.evaluate(() => document.fonts.ready);
      for (const brand of await page.locator('.brand:visible').all()) {
        assert.ok(await brand.evaluate(el => el.scrollWidth <= el.clientWidth + 1),
          'Brand overlaps navigation: ' + route + ' at ' + width);
      }
      const menu = page.locator('.mobile-menu');
      assert.equal(await menu.isVisible(), width <= 1100);
      if (width <= 1100) {
        await menu.locator('summary').click();
        const nav = menu.locator('nav');
        assert.ok(await nav.isVisible(), `Empty mobile menu: ${route} ${width}`);
        assert.ok(await nav.evaluate(el => el.getBoundingClientRect().right <= innerWidth));
        await page.keyboard.press('Escape');
        assert.equal(await nav.isVisible(), false);
        await menu.locator('summary').click();
        await nav.locator('a[href^="#"]').first().click();
        assert.equal(await nav.isVisible(), false);
      }
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1),
        `Page overflow: ${route} at ${width}`);
    }
    await context.close();
  }
  console.log('PASS navigation, menu and responsive widths on both homepages and guide');

  const sitemap = await (await fetch(PAGE + 'sitemap.xml')).text();
  for (const width of [320, 390, 1440]) {
    const context = await newContext({ viewport: { width, height: 840 }, javaScriptEnabled: false });
    const page = await context.newPage();
    for (const route of ['restore/', 'ipa/', 'en/restore/', 'en/ipa/']) {
      const canonical = 'https://kr0nsch.github.io/perenos-ios/' + route;
      assert.ok(sitemap.includes(`<loc>${canonical}</loc>`));
      const response = await page.goto(PAGE + route);
      assert.equal(response.status(), 200);
      const schemas = await checkMetadata(page, canonical, 'TechArticle');
      if (width < 700) {
        const open = page.locator('.mobile-menu summary');
        await open.click();
        assert.ok(await page.locator('.mobile-menu a[href="../#real"]').isVisible());
        await open.click();
      } else {
        assert.ok(await page.locator('.navigation > nav a[href="../#real"]').isVisible());
      }
      assert.equal(schemas.find(x => x['@type'] === 'BreadcrumbList').itemListElement.at(-1).item, canonical);
      assert.equal(await page.locator('h1').count(), 1);
      const alternate = 'https://kr0nsch.github.io/perenos-ios/' + (route.startsWith('en/') ? route.slice(3) : 'en/' + route);
      const otherLang = route.startsWith('en/') ? 'ru' : 'en';
      assert.equal(await page.locator('link[rel="alternate"][hreflang="' + otherLang + '"]').getAttribute('href'), alternate);
      if (route.endsWith('restore/')) {
        assert.equal(await page.locator('h2#reissues').isVisible(), true);
        assert.equal(await page.locator('article a[href^="https://support.apple.com/"][href$="/102417"]').isVisible(), true);
      }
      if (route.endsWith('ipa/')) {
        const labels = route.startsWith('en/')
          ? ['Library on this PC', 'Install from your library on iPhone', 'Resume downloads', 'Review selection']
          : ['Библиотека на компьютере', 'Установить из библиотеки на iPhone', 'Продолжить загрузки', 'Проверить выбор'];
        const instructions = await page.locator('article').textContent();
        for (const label of labels) assert.ok(instructions.includes(label), route + ' missing ' + label);
      }
      assert.ok(await page.locator('article img').evaluate(img => img.naturalWidth > 0));
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1),
        `Article overflow: ${route} at ${width}`);
    }
    await context.close();
  }
  const sourceGuide = await fetch(PAGE + 'llms.txt');
  assert.equal(sourceGuide.status, 200);
  const links = await sourceGuide.text();
  assert.ok(links.includes('](https://github.com/kr0nsch/perenos-ios)'));
  assert.ok(links.includes('](https://github.com/kr0nsch/perenos-ios/releases/latest)'));
  assert.ok(links.includes('](https://kr0nsch.github.io/perenos-ios/restore/#reissues)'));
  console.log('PASS static articles, snippets, canonical links and public source guide');

  // Preserve the two same-version Windows links when GitHub is slow or still
  // returns the original packages. The original IDs and counters belong to those files.
  const downloads = 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/';
  const windows6 = ['Perenos-1.12.0-build.6-setup-x64.exe', 'Perenos-1.12.0-build.6-portable-x64.zip'];
  const file = name => ({ name, state: 'uploaded', browser_download_url: downloads + name });
  const original = [file('Perenos-1.12.0-setup-x64.exe'), file('Perenos-1.12.0-portable-x64.zip')];
  const currentFiles = [...windows6, 'Perenos-1.12.0-linux-x64.deb', 'Perenos-1.12.0-linux-x64.tar.gz',
    'Perenos-1.12.0-macos-arm64-test.dmg', 'Perenos-1.12.0-macos-x64-test.dmg'];
  const currentLinks = currentFiles.map(name => downloads + name);
  for (const [status, tag, count] of [[403, '', 0], [200, 'v1.9.0', 6], [200, 'v1.13.0', 2]]) {
    const context = await newContext({ viewport: { width: 390, height: 844 } });
    const page = await context.newPage();
    const version = tag.slice(1);
    const assets = currentFiles.slice(0, count).map(name => {
      const fileName = name.replace('1.12.0', version).replace('build.6-', '');
      return { name: fileName, state: 'uploaded', browser_download_url: downloads.replace('v1.12.0', tag) + fileName };
    });
    await page.route(LATEST_RELEASE, route => route.fulfill({ status, json: { tag_name: tag, draft: false, prerelease: false, assets } }));
    const response = page.waitForResponse(LATEST_RELEASE);
    await page.goto(PAGE);
    await (await response).finished();
    assert.deepEqual(await page.locator('[data-download]').evaluateAll(links => links.map(link => link.href)), currentLinks);
    assert.ok(await page.locator('.build-note').isVisible());
    await context.close();
  }
  console.log('PASS direct downloads survive HTTP 403, older versions and partial releases');

  for (const [route, lang] of [['', 'ru'], ['en/', 'en']]) {
    const context = await newContext({ viewport: { width: 390, height: 844 }, reducedMotion: 'reduce' });
    const page = await context.newPage();
    page.setDefaultTimeout(7500);
    const errors = trackBrowserErrors(page);
    const installer = page.locator('[data-download="installer"]');
    const portable = page.locator('[data-download="portable"]');
    for (const uploads of [[], windows6.map(file), [
      file('Perenos-1.12.0-build.99-setup-x64.exe'),
      { ...file(windows6[0]), browser_download_url: 'https://example.invalid/installer.exe' },
      { ...file(windows6[1]), state: 'starter' },
    ]]) {
      await page.unroute(LATEST_RELEASE);
      await page.route(LATEST_RELEASE, route => route.fulfill({ json: {
        tag_name: 'v1.12.0', draft: false, prerelease: false,
        assets: [...original, ...uploads, file('Perenos-1.12.0-linux-x64.deb')],
      }}));
      await page.goto(PAGE + route);
      await page.waitForFunction(() => document.querySelector('[data-download="linux-deb"]').href.endsWith('.deb'));
      assert.equal(await installer.getAttribute('href'), downloads + windows6[0]);
      assert.equal(await portable.getAttribute('href'), downloads + windows6[1]);
      assert.match(await page.locator('#release-label').textContent(), /1\.12\.0.*6/);
      assert.equal(await page.locator('.build-note a').getAttribute('href'), downloads + 'SHA256SUMS-build.6.txt');
    }
    const suffix = lang === 'en' ? '-en' : '';
    await page.locator('.examples [data-example="sber"]').click();
    await page.keyboard.press('ArrowRight');
    assert.equal(await page.locator('[data-example="alfa"]').getAttribute('aria-pressed'), 'true');
    assert.equal(await page.locator('.example-result:visible').count(), 1);
    const example = page.locator('#result-alfa');
    await example.locator('img').evaluate(i => i.decode());
    assert.ok((await example.locator('img').getAttribute('src')).endsWith('search-alfa' + suffix + '-light.png'));
    await example.locator('.open-picture').click();
    const viewer = page.locator('dialog.viewer');
    assert.equal(await viewer.isVisible(), true);
    assert.ok((await viewer.locator('img').getAttribute('src')).endsWith('search-alfa' + suffix + '-light.png'));
    await viewer.locator('.viewer-scale').click();
    assert.equal(await page.locator('.viewer-canvas.zoom').count(), 1);
    await viewer.locator('.viewer-scale').click();
    await page.keyboard.press('ArrowRight');
    assert.ok(!(await viewer.locator('img').getAttribute('src')).includes('search-alfa'));
    await page.keyboard.press('Escape');
    assert.equal(await viewer.isVisible(), false);
    assert.equal(await example.locator('.open-picture').evaluate(el => el === document.activeElement), true);
    await page.locator('#theme-toggle').click();
    await example.locator('img').evaluate(i => i.decode());
    assert.ok((await example.locator('img').getAttribute('src')).endsWith('search-alfa' + suffix + '-dark.png'));
    assert.equal(await page.locator('#demo-image').evaluate(i => i.naturalWidth), 1800);
    assert.deepEqual(errors, []);
    await context.close();
  }
  console.log('PASS Windows build 6 downloads, search examples and screenshot viewer in both languages');

  {
    const context = await newContext({ viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true, reducedMotion: 'reduce' });
    const page = await context.newPage();
    page.setDefaultTimeout(7500);
    const errors = trackBrowserErrors(page);
    const client = await context.newCDPSession(page);
    const swipe = async () => {
      const area = await page.locator('.viewer-canvas').boundingBox();
      const y = Math.round(area.y + area.height / 2);
      for (const [type, x] of [['touchStart', 300], ['touchMove', 235], ['touchMove', 150], ['touchMove', 80], ['touchEnd', 0]]) {
        await client.send('Input.dispatchTouchEvent', { type, touchPoints: x ? [{ x, y }] : [] });
      }
    };
    await page.goto(PAGE);
    await page.locator('#result-vk .open-picture').tap();
    const photo = page.locator('dialog.viewer img');
    await photo.evaluate(image => image.decode());
    assert.match(await photo.getAttribute('src'), /search-vk-/);
    await swipe();
    assert.match(await photo.getAttribute('src'), /search-sber-/);
    assert.ok(await page.locator('.viewer-count').isVisible());
    await photo.evaluate(image => image.decode());
    await page.locator('.viewer-scale').tap();
    await page.locator('.viewer-canvas.zoom').waitFor();
    const left = await page.locator('.viewer-canvas').evaluate(el => el.scrollLeft);
    await swipe();
    assert.match(await photo.getAttribute('src'), /search-sber-/);
    await page.waitForFunction(x => document.querySelector('.viewer-canvas').scrollLeft > x, left);
    await page.locator('.viewer-scale').click();
    await page.keyboard.press('Home');
    assert.match(await photo.getAttribute('src'), /apps-/);
    await page.locator('.viewer-close').click();
    assert.equal(await page.locator('dialog.viewer').isVisible(), false);
    assert.deepEqual(errors, []);
    await context.close();
  }
  console.log('PASS touch gallery, panning while zoomed and keyboard navigation');

  for (const [route, width] of [['', 320], ['en/', 1280]]) {
    const context = await newContext({ viewport: { width, height: 760 }, reducedMotion: 'reduce' });
    await context.addInitScript(() => Object.defineProperty(navigator, 'clipboard', {
      value: { writeText: async value => { window.lastCopied = value; } },
    }));
    const page = await context.newPage();
    page.setDefaultTimeout(7500);
    const errors = trackBrowserErrors(page);
    const requested = [];
    page.on('request', request => {
      if (['fetch', 'xhr'].includes(request.resourceType()) && request.url() !== LATEST_RELEASE) requested.push(request.url());
    });
    await page.goto(PAGE + route);
    const open = page.locator('.catalog-open');
    const input = page.locator('#catalog-query');
    const results = page.locator('.catalog-list li');
    const names = page.locator('.catalog-list li b');
    assert.deepEqual(requested, []);
    await open.click();
    await results.first().waitFor();
    assert.ok(await input.evaluate(el => el === document.activeElement));
    for (const [query, expected] of [
      ['ВК', ['ВКонтакте', 'Вкусняшка']], ['Вконтаке', ['ВКонтакте', 'Вкусняшка']],
      ['vk', ['ВКонтакте', 'Вкусняшка']], ['Вкусняшка', ['Вкусняшка', 'ВКонтакте']],
      ['Сбер', ['СберБанк Онлайн', 'СБОЛ']], ['Сбербанк', ['СберБанк Онлайн', 'СБОЛ']],
      ['СБОЛ', ['СБОЛ', 'СберБанк Онлайн']], ['sbol', ['СберБанк Онлайн', 'СБОЛ']],
      ['Альфа - банк', ['Альфа-Банк', 'Cashliner']], ['Cashliner', ['Cashliner', 'Альфа-Банк']],
      ['T-банк', ['Т-Банк', '8PRO']], ['тинькофф', ['Т-Банк', '8PRO']],
    ]) {
      await input.fill(query);
      const labels = await names.allTextContents();
      for (const value of expected) assert.ok(labels.includes(value), query + ' must show ' + value);
      if (labels.includes(query)) assert.equal(labels[0], query);
      const ids = await page.locator('.catalog-list li div span span').allTextContents();
      assert.equal(ids.length, labels.length);
      assert.equal(new Set(ids).size, ids.length);
    }
    for (const query of ['6812868768', 'id6812868768', 'https://apps.apple.com/ru/app/id6812868768?l=en', 'https://apps.apple.com/id6812868768']) {
      await input.fill(query);
      assert.deepEqual(await names.allTextContents(), ['Вкусняшка']);
    }
    await results.first().locator('button').click();
    assert.equal(await page.evaluate(() => window.lastCopied), '6812868768');
    assert.match(await page.locator('.catalog-meta').textContent(), /6812868768/);
    await input.fill('НетТакогоНазвания0000');
    assert.equal(await results.count(), 0);
    assert.ok(await page.locator('.catalog-meta').textContent());
    await input.fill('онлайн');
    assert.equal(await results.count(), 25);
    await page.locator('.catalog-more').click();
    assert.ok(await results.count() > 25);
    assert.ok(await page.locator('#catalog-view').evaluate(el => el.scrollWidth <= el.clientWidth));
    await page.keyboard.press('Escape');
    assert.equal(await page.locator('#catalog-view').isVisible(), false);
    assert.ok(await open.evaluate(el => el === document.activeElement));
    await open.click();
    await results.first().waitFor();
    await page.locator('.catalog-close').click();
    assert.deepEqual(requested, [PAGE + 'catalog/russian-app-catalog.json']);
    assert.deepEqual(errors, []);
    await context.close();
  }
  {
    const context = await newContext({ viewport: { width: 390, height: 760 }, reducedMotion: 'reduce' });
    const page = await context.newPage();
    page.setDefaultTimeout(7500);
    let attempts = 0;
    await page.route('**/catalog/russian-app-catalog.json', route => route.fulfill({
      json: ++attempts === 1 ? { schemaVersion: 0 } : { schemaVersion: 1, apps: [
        { appId: 1234567, name: '<img src=x>', family: 'ВКонтакте' },
        { appId: 1234567, name: 'duplicate', family: 'ВКонтакте' },
        { appId: -1, name: 'invalid', family: 'ВКонтакте' },
      ] },
    }));
    await page.goto(PAGE);
    await page.locator('.catalog-open').click();
    await page.locator('.catalog-retry').click();
    await page.locator('.catalog-list li').first().waitFor();
    assert.deepEqual(await page.locator('.catalog-list li b').allTextContents(), ['<img src=x>']);
    assert.equal(await page.locator('.catalog-list img').count(), 0);
    assert.equal(attempts, 2);
    await context.close();
  }
  console.log('PASS local catalog lookup, reissues, Apple links, copy, pagination, keyboard, retry and untrusted text');


  for (const [width, height] of [[320, 740], [375, 812], [390, 844], [768, 1024], [1024, 768], [1440, 900]]) {
    for (const theme of ['light', 'dark']) {
      const context = await newContext({ viewport: { width, height }, colorScheme: theme });
      const page = await context.newPage();
      page.setDefaultTimeout(15000);
      const errors = trackBrowserErrors(page);
      await page.route(LATEST_RELEASE, route => route.fulfill({
        status: 200, contentType: 'application/json', body: JSON.stringify({
          tag_name: 'v1.13.0', draft: false, prerelease: false, assets: [
            { name: 'Perenos-1.8.0-setup-x64.exe', browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.13.0/Perenos-1.8.0-setup-x64.exe' },
            { name: 'Perenos-1.13.0-portable-x64.zip', browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.8.0/Perenos-1.13.0-portable-x64.zip' },
            { name: 'Perenos-1.13.0-setup-x64.exe', size: 50 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.13.0/Perenos-1.13.0-setup-x64.exe' },
            { name: 'Perenos-1.13.0-portable-x64.zip', size: 45 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.13.0/Perenos-1.13.0-portable-x64.zip' },
            { name: 'Perenos-1.13.0-linux-x64.deb', size: 55 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.13.0/Perenos-1.13.0-linux-x64.deb' },
            { name: 'Perenos-1.13.0-linux-x64.tar.gz', size: 65 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.13.0/Perenos-1.13.0-linux-x64.tar.gz' },
            { name: 'Perenos-1.13.0-macos-arm64-test.dmg', size: 60 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.13.0/Perenos-1.13.0-macos-arm64-test.dmg' },
            { name: 'Perenos-1.13.0-macos-x64-test.dmg', size: 61 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.13.0/Perenos-1.13.0-macos-x64-test.dmg' },
          ],
        }),
      }));
      await page.goto(PAGE, { waitUntil: 'domcontentloaded' });
      await checkLayout(page, width, theme);
      assert.equal(await page.locator('#tab-restore').count(), 1);
      await page.locator('#tab-restore').click();
      assert.equal(await page.locator('#panel-restore').isVisible(), true);
      assert.equal(await page.locator('#panel-now').isVisible(), false);
      assert.ok((await page.locator('#demo-image').getAttribute('src')).endsWith(`restore-${theme}.png`));
      await page.locator('#tab-restore').press('ArrowRight');
      assert.equal(await page.locator('#tab-later').getAttribute('aria-selected'), 'true');
      assert.ok((await page.locator('#demo-image').getAttribute('src')).endsWith(`saved-${theme}.png`));
      await page.locator('#tab-later').press('Home');
      assert.equal(await page.locator('#tab-now').getAttribute('aria-selected'), 'true');
      await page.locator('#tab-now').press('End');
      assert.equal(await page.locator('#tab-later').getAttribute('aria-selected'), 'true');
      await page.locator('#theme-toggle').click();
      const toggled = theme === 'light' ? 'dark' : 'light';
      assert.ok((await page.locator('#demo-image').getAttribute('src')).endsWith(`saved-${toggled}.png`));
      await checkStillDemo(page);
      await page.reload({ waitUntil: 'domcontentloaded' });
      await checkLayout(page, width, toggled);
      assert.equal(await page.evaluate(() => localStorage.getItem('perenos-site-theme')), toggled);

      const faq = page.locator('.faq-items details').first();
      await faq.locator('summary').click();
      assert.equal(await faq.getAttribute('open'), '');
      await faq.locator('summary').click();
      assert.equal(await faq.getAttribute('open'), null);
      await page.waitForFunction(() => document.querySelector('[data-download="macos-arm64"]').href.includes('/releases/download/v1.13.0/'));
      assert.ok((await page.locator('[data-download="installer"]').getAttribute('href')).endsWith('Perenos-1.13.0-setup-x64.exe'));
      assert.equal(await page.locator('[data-download="portable"]').getAttribute('href'), 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.13.0/Perenos-1.13.0-portable-x64.zip');
      assert.ok((await page.locator('[data-download="linux-deb"]').getAttribute('href')).endsWith('Perenos-1.13.0-linux-x64.deb'));
      assert.ok((await page.locator('[data-download="linux-tar"]').getAttribute('href')).endsWith('Perenos-1.13.0-linux-x64.tar.gz'));
      assert.ok((await page.locator('[data-download="macos-arm64"]').getAttribute('href')).endsWith('Perenos-1.13.0-macos-arm64-test.dmg'));
      assert.ok((await page.locator('[data-download="macos-x64"]').getAttribute('href')).endsWith('Perenos-1.13.0-macos-x64-test.dmg'));
      assert.equal(await page.locator('[data-download="macos-arm64"]').getAttribute('aria-disabled'), null);
      assert.match(await page.locator('[data-download="macos-arm64"] [data-status]').textContent(), /без нотаризации|not notarized/);
      assert.match(await page.locator('#release-label').textContent(), /1\.13\.0/);
      assert.ok((await page.locator('#support .button').getAttribute('href')).startsWith('https://www.donationalerts.com/r/'));
      assert.match(await page.locator('#support-title').textContent(), /Поддержать/);
      assert.ok((await page.locator('.hero-support a').getAttribute('href')).startsWith('https://www.donationalerts.com/r/'));
      assert.equal(await page.locator('nav a.nav-support').count(), 2);
      for (const image of await page.locator('img.theme-image:visible').all()) {
        await image.scrollIntoViewIfNeeded();
        await image.evaluate(img => img.decode());
        assert.ok(await image.evaluate(img => img.naturalWidth > 0));
      }
      await checkLayout(page, width, toggled);
      if (width === 1440) {
        await capture(page, `desktop-${toggled}-hero`);
        await capture(page, `desktop-${toggled}-showcase`, '#demo');
        await capture(page, `desktop-${toggled}-restore`, '#restore');
        await capture(page, `desktop-${toggled}-download`, '#download');
        await capture(page, `desktop-${toggled}-support`, '#support');
      }
      if (width === 390) {
        await capture(page, `mobile-${toggled}-hero`);
        await capture(page, `mobile-${toggled}-restore`, '#restore');
        await capture(page, `mobile-${toggled}-download`, '#download');
        await capture(page, `mobile-${toggled}-support`, '#support');
      }
      assert.deepEqual(errors, [], `Browser errors at ${width}x${height}/${theme}`);
      report.viewports.push({ width, height, initialTheme: theme, persistedTheme: toggled, errors: errors.length });
      await context.close();
      console.log(`PASS ${width}x${height} ${theme} → ${toggled}`);
    }
  }

  for (const language of ['en', 'ru']) {
    const context = await newContext({ viewport: { width: 1440, height: 900 }, colorScheme: 'light' });
    const page = await context.newPage();
    const errors = [];
    page.on('pageerror', error => errors.push(error.message));
    await page.goto(language === 'en' ? PAGE : `${PAGE}en/`);
    await page.locator('.language').click();
    assert.equal(page.url(), language === 'en' ? `${PAGE}en/` : PAGE);
    const expectedLang = language === 'en' ? 'en' : 'ru';
    assert.equal(await page.locator('html').getAttribute('lang'), expectedLang);
    const canonical = expectedLang === 'en' ? 'https://kr0nsch.github.io/perenos-ios/en/' : 'https://kr0nsch.github.io/perenos-ios/';
    const schemas = await checkMetadata(page, canonical, 'SoftwareApplication');
    for (const language of ['ru', 'en', 'x-default']) {
      const alternate = page.locator(`link[rel="alternate"][hreflang="${language}"]`);
      assert.equal(await alternate.getAttribute('href'), 'https://kr0nsch.github.io/perenos-ios/' + (language === 'en' ? 'en/' : ''));
    }
    await page.locator('#tab-restore').click();
    assert.ok((await page.locator('#demo-image').getAttribute('src')).endsWith(expectedLang === 'en' ? 'restore-en-light.png' : 'restore-light.png'));
    assert.match(await page.locator('#demo-caption').textContent(), expectedLang === 'en' ? /Apple Account purchases/ : /Покупки Apple Account/);
    assert.match(await page.locator('#support-title').textContent(), expectedLang === 'en' ? /Support/ : /Поддержать/);
    for (const image of await page.locator('img.theme-image:visible').all()) {
      await image.scrollIntoViewIfNeeded();
      await image.evaluate(img => img.decode());
      assert.ok(await image.evaluate(img => img.naturalWidth > 0));
    }
    const software = schemas.find(schema => schema['@type'] === 'SoftwareApplication');
    assert.equal(software.softwareVersion, VERSION);
    const shot = 'assets/apps' + (expectedLang === 'en' ? '-en' : '') + '-light.png';
    assert.equal(software.screenshot, 'https://kr0nsch.github.io/perenos-ios/' + shot);
    assert.equal((await fetch(PAGE + shot, { method: 'HEAD' })).status, 200);
    assert.equal(software.image, await page.locator('meta[property="og:image"]').getAttribute('content'));
    assert.equal(software.offers.price, '0');
    assert.equal(software.sameAs, 'https://github.com/kr0nsch/perenos-ios');
    assert.equal(await page.locator('.trust-strip a[href="' + software.sameAs + '"]').isVisible(), true);
    const faqSchema = schemas.find(schema => schema['@type'] === 'FAQPage');
    assert.equal(faqSchema.mainEntity.length, await page.locator('.faq-items details').count());
    const answers = await page.locator('.faq-items details p').allTextContents();
    assert.deepEqual(faqSchema.mainEntity.map(question => question.acceptedAnswer.text), answers);
    const names = await page.locator('.faq-items summary').allTextContents();
    assert.deepEqual(faqSchema.mainEntity.map(question => question.name), names.map(name => name.replace(/\+$/, '').trim()));
    assert.ok((await (await fetch(`${PAGE}sitemap.xml`)).text()).includes('https://kr0nsch.github.io/perenos-ios/guide/</loc>'));
    assert.ok((await (await fetch(`${PAGE}sitemap.xml`)).text()).includes('https://kr0nsch.github.io/perenos-ios/en/</loc>'));
    assert.match(await (await fetch(`${PAGE}robots.txt`)).text(), /Sitemap: https:\/\/kr0nsch\.github\.io\/perenos-ios\/sitemap\.xml/);
    assert.deepEqual(errors, []);
    if (expectedLang === 'en') await capture(page, 'desktop-en-hero');
    await context.close();
    console.log(`PASS language ${expectedLang} and localized images`);
  }

  for (const theme of ['light', 'dark']) {
    const context = await newContext({ viewport: { width: 390, height: 844 }, colorScheme: theme, reducedMotion: 'reduce' });
    const page = await context.newPage();
    await page.goto(PAGE);
    await page.locator('#motion-toggle').waitFor({ state: 'visible' });
    assert.equal(await page.locator('#motion-toggle').getAttribute('aria-pressed'), 'false');
    assert.equal(await page.locator('#demo-image').isVisible(), true);
    assert.equal(await page.locator('#demo-animation').isVisible(), false);
    await page.locator('#motion-toggle').click();
    assert.equal(await page.locator('#motion-toggle').getAttribute('aria-pressed'), 'true');
    await page.locator('#demo-animation').waitFor({ state: 'visible' });
    assert.equal(await page.locator('#demo-animation').isVisible(), true);
    await page.locator('#motion-toggle').click();
    assert.equal(await page.locator('#motion-toggle').getAttribute('aria-pressed'), 'false');
    assert.equal(await page.locator('#demo-image').isVisible(), true);
    assert.equal(await page.locator('#demo-animation').isVisible(), false);
    await context.close();
    console.log(`PASS reduced-motion ${theme}`);
  }

  for (const [route, gif] of [['', 'demo.gif'], ['en/', 'demo-en.gif']]) {
    const english = route === 'en/';
    const context = await newContext({ viewport: { width: 390, height: 844 }, colorScheme: 'light' });
    // A saved setting from older versions must not trigger a GIF request on load.
    await context.addInitScript(() => window.localStorage.setItem('perenos-site-motion', 'true'));
    const page = await context.newPage();
    const mediaRequests = [];
    page.on('request', request => {
      if (/\.(gif|mp4)$/.test(request.url())) mediaRequests.push(request.url());
    });
    let unblockGif;
    const gifCanLoad = new Promise(resolve => { unblockGif = resolve; });
    await page.route('**/assets/' + gif, async route => {
      await gifCanLoad;
      await route.continue();
    });
    await page.goto(PAGE + route);
    await checkStillDemo(page);
    const toggle = page.locator('#motion-toggle');
    assert.equal((await toggle.textContent()).trim(), english ? 'Enable animation' : 'Включить анимацию');
    await page.locator('.full-demo summary').click();
    assert.equal(await page.locator('#full-video').evaluate(video => !video.autoplay && video.paused), true);
    assert.deepEqual(mediaRequests, []);
    const request = page.waitForRequest('**/assets/' + gif);
    await toggle.press('Enter');
    await request;
    assert.equal(await page.locator('#demo-image').isVisible(), true, 'Keep the PNG visible while the GIF loads');
    assert.equal(await page.locator('#demo-animation').isVisible(), false);
    unblockGif();
    await page.locator('#demo-animation').waitFor({ state: 'visible' });
    assert.equal(await page.locator('#demo-image').isVisible(), false);
    assert.equal((await toggle.textContent()).trim(), english ? 'Hide animation' : 'Скрыть анимацию');

    await page.emulateMedia({ colorScheme: 'dark' });
    await page.waitForFunction(name => document.documentElement.dataset.theme === 'dark'
      && document.querySelector('#demo-animation')?.currentSrc.endsWith(name)
      && !document.querySelector('#demo-animation').hidden, gif.replace('.gif', '-dark.gif'));
    const browserColor = await page.locator('meta[name="theme-color"][media="(prefers-color-scheme: dark)"]').getAttribute('content');
    assert.equal(browserColor, '#0c0c0e');
    assert.equal(browserColor, await page.locator('body').evaluate(body => getComputedStyle(body).getPropertyValue('--canvas').trim()));
    await page.locator('#tab-now').press('ArrowRight');
    await page.waitForFunction(name => document.querySelector('#demo-animation')?.currentSrc.endsWith(name)
      && !document.querySelector('#demo-animation').hidden, english ? '/restore-en-dark.gif' : '/restore-dark.gif');

    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.waitForFunction(() => document.querySelector('#motion-toggle').getAttribute('aria-pressed') === 'false');
    await checkStillDemo(page);
    await page.emulateMedia({ reducedMotion: 'no-preference' });
    await checkStillDemo(page);
    mediaRequests.length = 0;
    await page.reload();
    await checkStillDemo(page);
    assert.deepEqual(mediaRequests, []);
    if (!english) {
      const screenshot = resolve(screenshots, 'mobile-static-first-screen.png');
      await page.screenshot({ path: screenshot });
      report.screenshots.push('artifacts/site-check/mobile-static-first-screen.png');
    }
    await context.close();
    console.log('PASS animation on request, static fallback, live system preferences and reload (' + (english ? 'en' : 'ru') + ')');
  }

  for (const [width, height] of [[390, 844], [1440, 900]]) {
    for (const theme of ['light', 'dark']) {
      const context = await newContext({ viewport: { width, height }, colorScheme: theme });
      const page = await context.newPage();
      page.setDefaultTimeout(15000);
      const errors = trackBrowserErrors(page);
      await page.goto(`${PAGE}guide/`, { waitUntil: 'domcontentloaded' });
      assert.equal(await page.locator('#guide-title').isVisible(), true);
      assert.equal(await page.locator('.guide-cta-actions a[href^="https://www.donationalerts.com/r/"]').count(), 1);
      await checkMetadata(page, 'https://kr0nsch.github.io/perenos-ios/guide/', 'TechArticle');
      assert.equal(await page.locator('html').getAttribute('data-theme'), theme);
      const overflow = await page.evaluate(() => ({ viewport: innerWidth, document: document.documentElement.scrollWidth, body: document.body.scrollWidth }));
      assert.ok(overflow.document <= overflow.viewport + 1, `Guide overflow at ${width}: ${JSON.stringify(overflow)}`);
      assert.ok(overflow.body <= overflow.viewport + 1, `Guide body overflow at ${width}: ${JSON.stringify(overflow)}`);
      for (const image of await page.locator('img:visible').all()) {
        await image.scrollIntoViewIfNeeded();
        await image.evaluate(img => img.decode());
        assert.ok(await image.evaluate(img => img.naturalWidth > 0), `Broken image on /guide/: ${await image.getAttribute('src')}`);
      }
      await page.locator('#theme-toggle').click();
      const toggled = theme === 'light' ? 'dark' : 'light';
      assert.equal(await page.locator('html').getAttribute('data-theme'), toggled);
      if (width === 1440 && theme === 'light') await capture(page, 'desktop-dark-guide');
      if (width === 1440 && theme === 'dark') await capture(page, 'desktop-light-guide');
      if (width === 390 && theme === 'dark') await capture(page, 'mobile-light-guide');
      assert.deepEqual(errors, [], `Guide browser errors at ${width}x${height}/${theme}`);
      await context.close();
      console.log(`PASS guide ${width}x${height} ${theme} → ${toggled}`);
    }
  }

  for (const theme of ['light', 'dark']) {
    const context = await newContext({ viewport: { width: 390, height: 844 }, colorScheme: theme, javaScriptEnabled: false });
    const page = await context.newPage();
    await page.goto(PAGE);
    assert.equal(await page.locator('#panel-now').isVisible(), true);
    assert.equal(await page.locator('#panel-restore').isVisible(), true);
    assert.equal(await page.locator('#panel-later').isVisible(), true);
    assert.deepEqual(await page.locator('[data-download]').evaluateAll(links => links.map(link => link.href)), currentLinks);
    assert.equal(await page.locator('[data-download="installer"]').getAttribute('href'), downloads + windows6[0]);
    assert.equal(await page.locator('[data-download="portable"]').getAttribute('href'), downloads + windows6[1]);
    for (const kind of ['macos-arm64', 'macos-x64']) {
      const link = page.locator(`[data-download="${kind}"]`);
      assert.equal(await link.getAttribute('href'), downloads + 'Perenos-1.12.0-' + kind + '-test.dmg');
      assert.equal(await link.getAttribute('aria-disabled'), null);
      assert.match(await link.locator('[data-status]').textContent(), /Тестовая DMG|Test DMG/);
    }
    assert.equal(await page.locator('#theme-toggle').isVisible(), false);
    assert.equal(await page.locator('.scenario-tabs').isVisible(), false);
    assert.equal(await page.locator('#support .button').isVisible(), true);
    assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1));
    report.noJs.push({ theme, allScenariosVisible: true, controlsHidden: true });
    await context.close();
    console.log(`PASS no-JS ${theme}`);
  }
  report.status = 'passed';
} catch (error) {
  report.status = 'failed';
  report.error = error.stack;
  console.error(error);
  process.exitCode = 1;
} finally {
  if (browser) await browser.close();
  if (server) await server.close();
  writeFileSync(resolve(ROOT, 'artifacts/site-test-results.json'), JSON.stringify(report, null, 2) + '\n');
}
