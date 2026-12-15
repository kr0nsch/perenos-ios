(() => {
  'use strict';
  const root = document.documentElement;
  const english = root.lang === 'en';
  const assetPrefix = document.querySelector('meta[name="asset-prefix"]')?.content || '';
  const systemTheme = window.matchMedia('(prefers-color-scheme: dark)');
  const motionPreference = window.matchMedia('(prefers-reduced-motion: reduce)');
  const themeButton = document.querySelector('#theme-toggle');
  const demoImage = document.querySelector('#demo-image');
  const demoPicture = document.querySelector('#demo-picture');
  const demoAnimation = document.querySelector('#demo-animation');
  const motionToggle = document.querySelector('#motion-toggle');
  const motionIcon = document.querySelector('#motion-icon');
  const fullVideo = document.querySelector('#full-video');
  const tabs = Array.from(document.querySelectorAll('[data-scenario]'));
  const menu = document.querySelector('.mobile-menu');
  if (menu) {
    document.addEventListener('click', event => {
      if (!menu.contains(event.target) || event.target.closest('a')) menu.open = false;
    });
    document.addEventListener('keydown', event => {
      if (event.key === 'Escape' && menu.open) {
        menu.open = false;
        menu.querySelector('summary').focus();
      }
    });
    document.addEventListener('focusin', event => {
      if (!menu.contains(event.target)) menu.open = false;
    });
  }
  const scenarios = english ? {
    now: { image: 'apps', animation: 'demo', caption: 'Choosing apps', alt: 'Choosing apps in Perenos', animationAlt: 'Animated app selection and installation in Perenos' },
    restore: { image: 'restore', animation: 'restore', caption: 'Apple Account purchases', alt: 'Restoring purchases in Perenos', animationAlt: 'Animated restoration of App Store purchases in Perenos' },
    later: { image: 'saved', animation: 'save', caption: 'Your library', alt: 'Saving apps in the library', animationAlt: 'Animated installation of saved apps in Perenos' },
  } : {
    now: { image: 'apps', animation: 'demo', caption: 'Выбор приложений', alt: 'Выбор приложений в Переносе', animationAlt: 'Анимация выбора и установки приложений в Переносе' },
    restore: { image: 'restore', animation: 'restore', caption: 'Покупки Apple Account', alt: 'Восстановление покупок в Переносе', animationAlt: 'Анимация восстановления покупок App Store в Переносе' },
    later: { image: 'saved', animation: 'save', caption: 'Ваша библиотека', alt: 'Сохранение приложений в библиотеку', animationAlt: 'Анимация установки сохранённых приложений в Переносе' },
  };
  let selected = 'now';
  let explicitTheme;
  let motionEnabled = !motionPreference.matches;
  let motionTouched = false;
  try { explicitTheme = localStorage.getItem('perenos-site-theme'); } catch { /* Storage is optional. */ }
  if (explicitTheme !== 'light' && explicitTheme !== 'dark') explicitTheme = null;
  try {
    const savedMotion = localStorage.getItem('perenos-site-motion');
    if (savedMotion === 'true' || savedMotion === 'false') {
      motionEnabled = savedMotion === 'true';
      motionTouched = true;
    }
  } catch { /* Motion follows the system when storage is unavailable. */ }
  const activeTheme = () => explicitTheme || (systemTheme.matches ? 'dark' : 'light');
  const onMediaChange = (query, listener) => {
    if (typeof query.addEventListener === 'function') query.addEventListener('change', listener);
    else query.addListener(listener);
  };

  function applyTheme() {
    const theme = activeTheme();
    root.dataset.theme = theme;
    document.querySelectorAll('meta[name="theme-color"]').forEach(meta => {
      meta.content = theme === 'dark' ? '#0b0b0c' : '#f4f1ea';
    });
    document.querySelectorAll('.theme-image').forEach(img => {
      const src = `${assetPrefix}assets/${img.dataset.asset}${english ? '-en' : ''}-${theme}.png`;
      if (img.getAttribute('src') !== src) img.src = src;
      const source = img.closest('picture')?.querySelector('source');
      if (source && source.getAttribute('srcset') !== src) source.setAttribute('srcset', src);
    });
    if (fullVideo) fullVideo.poster = `${assetPrefix}assets/apps${english ? '-en' : ''}-${theme}.png`;
    const dark = theme === 'dark';
    const label = dark
      ? (english ? 'Switch to light theme' : 'Включить светлую тему')
      : (english ? 'Switch to dark theme' : 'Включить тёмную тему');
    if (themeButton) {
      themeButton.setAttribute('aria-label', label);
      themeButton.title = label;
    }
  }

  function updateMotion() {
    if (!demoAnimation || !demoPicture || !motionToggle || !motionIcon) return;
    const animate = motionEnabled;
    root.dataset.motion = animate ? 'on' : 'off';
    const scenario = scenarios[selected];
    demoAnimation.hidden = !animate;
    demoPicture.hidden = animate;
    motionToggle.setAttribute('aria-pressed', String(animate));
    motionToggle.querySelector('span').textContent = animate
      ? (english ? 'Hide animation' : 'Скрыть анимацию')
      : (english ? 'Enable animation' : 'Включить анимацию');
    motionIcon.setAttribute('href', animate ? '#pause' : '#play');
    demoAnimation.alt = scenario.animationAlt;
    if (animate) {
      const src = `${assetPrefix}assets/${scenario.animation}${english ? '-en' : ''}${activeTheme() === 'dark' ? '-dark' : ''}.gif`;
      if (demoAnimation.getAttribute('src') !== src) demoAnimation.src = src;
    } else {
      demoAnimation.removeAttribute('src');
    }
  }

  function selectScenario(tab, moveFocus = false) {
    selected = tab.dataset.scenario;
    const scenario = scenarios[selected];
    tabs.forEach(item => {
      const active = item === tab;
      item.classList.toggle('active', active);
      item.setAttribute('aria-selected', String(active));
      item.tabIndex = active ? 0 : -1;
      document.getElementById(item.getAttribute('aria-controls')).hidden = !active;
    });
    demoImage.dataset.asset = scenario.image;
    demoImage.alt = scenario.alt;
    document.querySelector('#demo-caption').textContent = scenario.caption;
    const url = new URL(location.href);
    url.searchParams.set('scenario', selected);
    try { history.replaceState(null, '', url); } catch { /* Deep-linking is optional. */ }
    applyTheme();
    updateMotion();
    if (moveFocus) tab.focus();
  }

  if (themeButton) {
    themeButton.addEventListener('click', () => {
      explicitTheme = activeTheme() === 'dark' ? 'light' : 'dark';
      try { localStorage.setItem('perenos-site-theme', explicitTheme); } catch { /* The visit still works. */ }
      applyTheme();
      updateMotion();
    });
  }
  onMediaChange(systemTheme, () => {
    if (!explicitTheme) {
      applyTheme();
      updateMotion();
    }
  });
  if (motionToggle) {
    motionToggle.addEventListener('click', () => {
      motionEnabled = !motionEnabled;
      motionTouched = true;
      try { localStorage.setItem('perenos-site-motion', String(motionEnabled)); } catch { /* The selection still works. */ }
      updateMotion();
    });
  }
  onMediaChange(motionPreference, () => {
    if (!motionTouched) {
      motionEnabled = !motionPreference.matches;
      updateMotion();
    }
  });
  if (demoAnimation) {
    demoAnimation.addEventListener('error', () => {
      motionEnabled = false;
      updateMotion();
    });
  }
  const fullDemo = document.querySelector('.full-demo');
  if (fullDemo && fullVideo) {
    fullDemo.addEventListener('toggle', event => {
      if (!event.target.open) fullVideo.pause();
    });
  }
  tabs.forEach((tab, index) => {
    tab.addEventListener('click', () => selectScenario(tab));
    tab.addEventListener('keydown', event => {
      let target;
      if (event.key === 'ArrowRight') target = tabs[(index + 1) % tabs.length];
      if (event.key === 'ArrowLeft') target = tabs[(index + tabs.length - 1) % tabs.length];
      if (event.key === 'Home') target = tabs[0];
      if (event.key === 'End') target = tabs[tabs.length - 1];
      if (target) { event.preventDefault(); selectScenario(target, true); }
    });
  });

  async function updateDownloads() {
    if (!document.querySelector('[data-download]')) return;
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 5000);
    try {
      const response = await fetch('https://api.github.com/repos/kr0nsch/perenos-ios/releases/latest', {
        headers: { Accept: 'application/vnd.github+json' }, signal: controller.signal,
      });
      if (!response.ok) return;
      const release = await response.json();
      if (release.draft || release.prerelease || !/^v\d+\.\d+\.\d+$/.test(release.tag_name) || !Array.isArray(release.assets)) return;
      const suffixes = {
        installer: ['setup-x64.exe'],
        portable: ['portable-x64.zip'],
        'linux-deb': ['linux-x64.deb'],
        'linux-tar': ['linux-x64.tar.gz'],
        'macos-arm64': ['macos-arm64.dmg', 'macos-arm64-test.dmg'],
        'macos-x64': ['macos-x64.dmg', 'macos-x64-test.dmg'],
      };
      const version = release.tag_name.slice(1);
      const base = `https://github.com/kr0nsch/perenos-ios/releases/download/${release.tag_name}/`;
      const assets = new Map(release.assets
        .filter(item => typeof item?.name === 'string' && item.browser_download_url === base + item.name)
        .map(item => [item.name, item]));
      for (const [kind, names] of Object.entries(suffixes)) {
        const asset = names.map(name => assets.get(`Perenos-${version}-${name}`)).find(Boolean);
        if (!asset) continue;
        const link = document.querySelector(`[data-download="${kind}"]`);
        if (!link) continue;
        link.href = asset.browser_download_url;
        link.removeAttribute('aria-disabled');
        if (kind.startsWith('macos-')) {
          const testPackage = asset.name.endsWith('-test.dmg');
          const size = Number(asset.size);
          const megabytes = Math.round(size / 1048576);
          const sizeText = Number.isFinite(size) && size > 0
            ? `, ${new Intl.NumberFormat(english ? 'en-US' : 'ru-RU').format(megabytes)}\u00A0MB`
            : '';
          link.querySelector('[data-status]').textContent = testPackage
            ? (english ? `Test DMG, not notarized${sizeText}` : `Тестовая DMG, без нотаризации${sizeText}`)
            : `macOS 15+, DMG${sizeText}`;
        }
      }
      const releaseLabel = document.querySelector('#release-label');
      if (releaseLabel) {
        releaseLabel.textContent = english
          ? `Version ${version}, Windows, Linux and macOS`
          : `Версия ${version}, Windows, Linux и macOS`;
      }
    } catch { /* Static links and explicit Mac test labels remain available. */ }
    finally { clearTimeout(timeout); }
  }

  async function updateDonors() {
    const wall = document.querySelector('#donors-wall');
    if (!wall) return;
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), 5000);
    try {
      const response = await fetch(`${assetPrefix}donors.json`, { signal: controller.signal });
      if (!response.ok) return;
      const data = await response.json();
      if (data?.schemaVersion !== 1 || !Array.isArray(data.donors) || data.donors.length === 0) return;
      const list = wall.querySelector('[data-donors-list]');
      const money = (amount, currency) => {
        try {
          return new Intl.NumberFormat(english ? 'en-US' : 'ru-RU', {
            style: 'currency', currency, maximumFractionDigits: 0,
          }).format(amount);
        } catch { return `${amount} ${currency}`; }
      };
      for (const donor of data.donors.slice(0, 60)) {
        if (typeof donor?.name !== 'string' && donor?.name !== null) continue;
        const card = document.createElement('li');
        card.className = 'donor-card';
        const name = document.createElement('b');
        name.textContent = donor.name ?? (english ? 'Anonymous' : 'Аноним');
        card.append(name);
        const total = document.createElement('span');
        total.className = 'donor-total';
        total.textContent = Object.entries(donor.totals ?? {})
          .filter(([currency, value]) => typeof value === 'number' && /^[A-Z]{3}$/.test(currency))
          .map(([currency, value]) => money(value, currency)).join(' + ');
        card.append(total);
        if (typeof donor.message === 'string' && donor.message) {
          const message = document.createElement('p');
          message.textContent = donor.message.slice(0, 140);
          card.append(message);
        }
        list.append(card);
      }
      if (!list.childElementCount) return;
      const summary = wall.querySelector('[data-donors-summary]');
      const counts = data.summary ?? {};
      summary.textContent = english
        ? `Donors: ${counts.donors ?? list.childElementCount} · Donations: ${counts.donations ?? list.childElementCount}`
        : `Доноров: ${counts.donors ?? list.childElementCount} · Пожертвований: ${counts.donations ?? list.childElementCount}`;
      wall.hidden = false;
    } catch { /* The static donate button remains available. */ }
    finally { clearTimeout(timeout); }
  }

  applyTheme();
  if (themeButton) themeButton.hidden = false;
  if (motionToggle) motionToggle.hidden = false;
  root.classList.add('enhanced');
  const initialScenario = new URLSearchParams(location.search).get('scenario');
  const initialTab = tabs.find(tab => tab.dataset.scenario === initialScenario);
  if (initialTab) selectScenario(initialTab);
  updateMotion();
  updateDownloads();
  updateDonors();
})();
