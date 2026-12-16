import assert from 'node:assert/strict';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { spawn, spawnSync } from 'node:child_process';
import { chromium } from 'playwright';

const ROOT = resolve(import.meta.dirname, '..');
const VERSION = JSON.parse(readFileSync(resolve(ROOT, 'package.json'), 'utf8')).version;
const PORT = 7100;
const ORIGIN = `http://127.0.0.1:${PORT}`;
const PAGE = `${ORIGIN}/perenos-ios/`;
const screenshots = resolve(ROOT, 'artifacts/site-check');
mkdirSync(screenshots, { recursive: true });
const report = { pages: [PAGE, `${PAGE}guide/`, `${PAGE}en/`], viewports: [], noJs: [], screenshots: [] };
let server;
let serverOutput = '';
let browser;

function startServer() {
  // Serve the exact Pages output under the repository prefix, without SPA fallbacks.
  const python = process.platform === 'win32' ? 'python' : 'python3';
  const directory = resolve(ROOT, 'artifacts/site-test');
  const build = spawnSync(python, ['site/build.py', '--output', resolve(directory, 'perenos-ios')], { cwd: ROOT, encoding: 'utf8' });
  if (build.error) throw build.error;
  if (build.status !== 0) throw new Error(build.stdout + build.stderr);
  const args = ['-m', 'http.server', String(PORT), '--bind', '127.0.0.1', '--directory', directory];
  server = spawn(python, args, { cwd: ROOT, stdio: ['ignore', 'pipe', 'pipe'], detached: process.platform !== 'win32' });
  server.stdout.on('data', chunk => { serverOutput += chunk; });
  server.stderr.on('data', chunk => { serverOutput += chunk; });
}

function stopServer() {
  if (!server?.pid) return;
  if (process.platform === 'win32') {
    const result = spawnSync('taskkill', ['/pid', String(server.pid), '/t', '/f'], { encoding: 'utf8' });
    if (result.status !== 0 && !`${result.stdout}${result.stderr}`.includes('not found')) console.error(`${result.stdout}${result.stderr}`.trim());
  } else {
    try { process.kill(-server.pid, 'SIGTERM'); } catch { /* Already stopped. */ }
  }
}

async function waitForServer() {
  const deadline = Date.now() + 30000;
  while (Date.now() < deadline) {
    if (server.exitCode !== null) throw new Error(`Preview server exited:\n${serverOutput}`);
    // A readiness check needs no body. Leaving a GET unread can stall Node's HTTP parser.
    try { if ((await fetch(PAGE, { method: 'HEAD' })).ok) return; } catch { /* Server is starting. */ }
    await new Promise(resolve => setTimeout(resolve, 200));
  }
  throw new Error(`Preview server did not start:\n${serverOutput}`);
}

async function checkMetadata(page, canonical, type) {
  const content = selector => page.locator(selector).getAttribute('content');
  assert.equal(await page.locator('link[rel="canonical"]').getAttribute('href'), canonical);
  assert.equal(await content('meta[property="og:url"]'), canonical);
  assert.equal(await content('meta[name="twitter:card"]'), 'summary_large_image');
  const image = await content('meta[property="og:image"]');
  assert.equal(image, 'https://kr0nsch.github.io/perenos-ios/assets/social.png');
  assert.equal(await content('meta[name="twitter:image"]'), image);
  for (const field of ['title', 'description', 'image:alt']) {
    const value = await content(`meta[property="og:${field}"]`);
    assert.ok(value?.trim());
    assert.equal(await content(`meta[name="twitter:${field}"]`), value);
  }
  assert.equal(await page.title(), await content('meta[property="og:title"]'));
  assert.equal(await content('meta[name="description"]'), await content('meta[property="og:description"]'));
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
  startServer();
  await waitForServer();
  const executablePath = process.env.PERENOS_BROWSER_EXECUTABLE || [
    'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    'C:/Program Files/Microsoft/Edge/Application/msedge.exe',
  ].find(existsSync);
  browser = await chromium.launch({ executablePath, headless: true });

  for (const width of [320, 390, 768, 1024, 1120, 1440]) {
    const context = await browser.newContext({ viewport: { width, height: 820 }, reducedMotion: 'reduce' });
    const page = await context.newPage();
    page.setDefaultTimeout(6000);
    await page.route('https://api.github.com/**', route => route.fulfill({ json: {} }));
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
    const context = await browser.newContext({ viewport: { width, height: 840 }, javaScriptEnabled: false });
    const page = await context.newPage();
    for (const route of ['restore/', 'ipa/', 'en/restore/', 'en/ipa/']) {
      const canonical = 'https://kr0nsch.github.io/perenos-ios/' + route;
      assert.ok(sitemap.includes(`<loc>${canonical}</loc>`));
      const response = await page.goto(PAGE + route);
      assert.equal(response.status(), 200);
      const schemas = await checkMetadata(page, canonical, 'TechArticle');
      assert.equal(schemas.find(x => x['@type'] === 'BreadcrumbList').itemListElement.at(-1).item, canonical);
      assert.equal(await page.locator('h1').count(), 1);
      const alternate = 'https://kr0nsch.github.io/perenos-ios/' + (route.startsWith('en/') ? route.slice(3) : 'en/' + route);
      const otherLang = route.startsWith('en/') ? 'ru' : 'en';
      assert.equal(await page.locator('link[rel="alternate"][hreflang="' + otherLang + '"]').getAttribute('href'), alternate);
      if (route.endsWith('restore/')) {
        assert.equal(await page.locator('h2#reissues').isVisible(), true);
        assert.equal(await page.locator('article a[href^="https://support.apple.com/"][href$="/102417"]').isVisible(), true);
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

  for (const [width, height] of [[320, 740], [375, 812], [390, 844], [768, 1024], [1024, 768], [1440, 900]]) {
    for (const theme of ['light', 'dark']) {
      const context = await browser.newContext({ viewport: { width, height }, colorScheme: theme });
      const page = await context.newPage();
      page.setDefaultTimeout(15000);
      const errors = [];
      page.on('pageerror', error => errors.push(error.message));
      page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
      await page.route('https://api.github.com/repos/kr0nsch/perenos-ios/releases/latest', route => route.fulfill({
        status: 200, contentType: 'application/json', body: JSON.stringify({
          tag_name: 'v1.9.0', draft: false, prerelease: false, assets: [
            { name: 'Perenos-1.8.0-setup-x64.exe', browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.9.0/Perenos-1.8.0-setup-x64.exe' },
            { name: 'Perenos-1.9.0-portable-x64.zip', browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.8.0/Perenos-1.9.0-portable-x64.zip' },
            { name: 'Perenos-1.9.0-setup-x64.exe', size: 50 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.9.0/Perenos-1.9.0-setup-x64.exe' },
            { name: 'Perenos-1.9.0-portable-x64.zip', size: 45 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.9.0/Perenos-1.9.0-portable-x64.zip' },
            { name: 'Perenos-1.9.0-linux-x64.deb', size: 55 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.9.0/Perenos-1.9.0-linux-x64.deb' },
            { name: 'Perenos-1.9.0-linux-x64.tar.gz', size: 65 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.9.0/Perenos-1.9.0-linux-x64.tar.gz' },
            { name: 'Perenos-1.9.0-macos-arm64-test.dmg', size: 60 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.9.0/Perenos-1.9.0-macos-arm64-test.dmg' },
            { name: 'Perenos-1.9.0-macos-x64-test.dmg', size: 61 * 1048576, browser_download_url: 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.9.0/Perenos-1.9.0-macos-x64-test.dmg' },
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
      await page.waitForFunction(() => document.querySelector('[data-download="macos-arm64"]').href.includes('/releases/download/'));
      assert.ok((await page.locator('[data-download="installer"]').getAttribute('href')).endsWith('Perenos-1.9.0-setup-x64.exe'));
      assert.equal(await page.locator('[data-download="portable"]').getAttribute('href'), 'https://github.com/kr0nsch/perenos-ios/releases/download/v1.9.0/Perenos-1.9.0-portable-x64.zip');
      assert.ok((await page.locator('[data-download="linux-deb"]').getAttribute('href')).endsWith('Perenos-1.9.0-linux-x64.deb'));
      assert.ok((await page.locator('[data-download="linux-tar"]').getAttribute('href')).endsWith('Perenos-1.9.0-linux-x64.tar.gz'));
      assert.ok((await page.locator('[data-download="macos-arm64"]').getAttribute('href')).endsWith('Perenos-1.9.0-macos-arm64-test.dmg'));
      assert.ok((await page.locator('[data-download="macos-x64"]').getAttribute('href')).endsWith('Perenos-1.9.0-macos-x64-test.dmg'));
      assert.equal(await page.locator('[data-download="macos-arm64"]').getAttribute('aria-disabled'), null);
      assert.match(await page.locator('[data-download="macos-arm64"] [data-status]').textContent(), /без нотаризации|not notarized/);
      assert.match(await page.locator('#release-label').textContent(), /1\.9\.0/);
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
    const context = await browser.newContext({ viewport: { width: 1440, height: 900 }, colorScheme: 'light' });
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
    const context = await browser.newContext({ viewport: { width: 390, height: 844 }, colorScheme: theme, reducedMotion: 'reduce' });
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
    const context = await browser.newContext({ viewport: { width: 390, height: 844 }, colorScheme: 'light' });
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
    assert.equal(browserColor, '#0b0b0c');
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
      const context = await browser.newContext({ viewport: { width, height }, colorScheme: theme });
      const page = await context.newPage();
      page.setDefaultTimeout(15000);
      const errors = [];
      page.on('pageerror', error => errors.push(error.message));
      page.on('console', message => { if (message.type() === 'error') errors.push(message.text()); });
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
    const context = await browser.newContext({ viewport: { width: 390, height: 844 }, colorScheme: theme, javaScriptEnabled: false });
    const page = await context.newPage();
    await page.goto(PAGE);
    assert.equal(await page.locator('#panel-now').isVisible(), true);
    assert.equal(await page.locator('#panel-restore').isVisible(), true);
    assert.equal(await page.locator('#panel-later').isVisible(), true);
    for (const kind of ['macos-arm64', 'macos-x64']) {
      const link = page.locator(`[data-download="${kind}"]`);
      assert.ok((await link.getAttribute('href')).endsWith('/releases/latest'));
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
  stopServer();
  writeFileSync(resolve(ROOT, 'artifacts/site-test-results.json'), JSON.stringify(report, null, 2) + '\n');
}
