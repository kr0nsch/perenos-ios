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
  let motionEnabled = false;
  try { explicitTheme = localStorage.getItem('perenos-site-theme'); } catch { /* Storage is optional. */ }
  if (explicitTheme !== 'light' && explicitTheme !== 'dark') explicitTheme = null;
  const activeTheme = () => explicitTheme || (systemTheme.matches ? 'dark' : 'light');
  const onMediaChange = (query, listener) => {
    if (typeof query.addEventListener === 'function') query.addEventListener('change', listener);
    else query.addListener(listener);
  };

  function applyTheme() {
    const theme = activeTheme();
    root.dataset.theme = theme;
    document.querySelectorAll('meta[name="theme-color"]').forEach(meta => {
      meta.content = theme === 'dark' ? '#0c0c0e' : '#ffffff';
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
    const scenario = scenarios[selected];
    motionToggle.setAttribute('aria-pressed', String(animate));
    motionToggle.querySelector('span').textContent = animate
      ? (english ? 'Hide animation' : 'Скрыть анимацию')
      : (english ? 'Enable animation' : 'Включить анимацию');
    motionIcon.setAttribute('href', animate ? '#pause' : '#play');
    demoAnimation.alt = scenario.animationAlt;
    let ready = false;
    if (animate) {
      const src = `${assetPrefix}assets/${scenario.animation}${english ? '-en' : ''}${activeTheme() === 'dark' ? '-dark' : ''}.gif`;
      if (demoAnimation.getAttribute('src') !== src) demoAnimation.src = src;
      ready = demoAnimation.complete && demoAnimation.naturalWidth > 0
        && demoAnimation.currentSrc === new URL(src, document.baseURI).href;
    } else {
      demoAnimation.removeAttribute('src');
    }
    demoAnimation.hidden = !ready;
    demoPicture.hidden = ready;
    root.dataset.motion = ready ? 'on' : 'off';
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
      updateMotion();
    });
  }
  onMediaChange(motionPreference, () => {
    if (motionPreference.matches) {
      motionEnabled = false;
      updateMotion();
    }
  });
  if (demoAnimation) {
    demoAnimation.addEventListener('load', updateMotion);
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

  document.querySelector('[data-show-demo]')?.addEventListener('click', () => {
    motionEnabled = true;
    updateMotion();
    motionToggle.focus({ preventScroll: true });
  });

  const examples = Array.from(document.querySelectorAll('[data-example]'));
  function chooseExample(choice) {
    for (const button of examples) {
      const current = choice === button;
      button.setAttribute('aria-pressed', String(current));
      document.getElementById(button.getAttribute('aria-controls')).hidden = !current;
    }
  }
  examples.forEach((button, index) => {
    button.addEventListener('click', () => chooseExample(button));
    button.addEventListener('keydown', event => {
      const offset = ['ArrowRight', 'ArrowDown'].includes(event.key) ? 1 :
        ['ArrowLeft', 'ArrowUp'].includes(event.key) ? -1 : 0;
      if (!offset) return;
      event.preventDefault();
      const next = examples[(index + offset + examples.length) % examples.length];
      chooseExample(next);
      next.focus();
    });
  });

  function setupPictureViewer() {
    if (typeof HTMLDialogElement === 'undefined' || !HTMLDialogElement.prototype.showModal) return;
    const pictures = Array.from(document.querySelectorAll('picture')).filter(p => p.querySelector('.theme-image'));
    if (!pictures.length) return;
    const dialog = document.createElement('dialog');
    dialog.className = 'viewer';
    dialog.setAttribute('aria-labelledby', 'viewer-title');
    dialog.innerHTML = `
      <div class="viewer-header">
        <p id="viewer-title" aria-live="polite"></p>
        <button type="button" class="viewer-close" autofocus aria-label="${english ? 'Close screenshot' : 'Закрыть снимок'}">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m6 6 12 12M6 18 18 6"/></svg>
        </button>
      </div>
      <div class="viewer-canvas"><img alt=""></div>
      <div class="viewer-tools">
        <button type="button" class="viewer-prev" aria-label="${english ? 'Previous screenshot' : 'Предыдущий снимок'}">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
        </button>
        <button type="button" class="viewer-scale"></button>
        <button type="button" class="viewer-next" aria-label="${english ? 'Next screenshot' : 'Следующий снимок'}">
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
        </button>
      </div>`;
    document.body.append(dialog);
    const photo = dialog.querySelector('img');
    const stage = dialog.querySelector('.viewer-canvas');
    const scale = dialog.querySelector('.viewer-scale');
    const previous = dialog.querySelector('.viewer-prev');
    const next = dialog.querySelector('.viewer-next');
    let all = [];
    let index = 0;
    function magnify(zoom) {
      stage.classList.toggle('zoom', zoom);
      scale.textContent = zoom ? (english ? 'Fit to window' : 'По размеру окна') : (english ? 'Zoom in' : 'Увеличить');
      stage.scrollTop = 0;
      stage.scrollLeft = zoom ? Math.max(0, (stage.scrollWidth - stage.clientWidth) / 2) : 0;
    }
    function display(target) {
      index = (target + all.length) % all.length;
      const image = all[index].querySelector('img');
      photo.src = image.src;
      photo.alt = image.alt;
      const caption = dialog.querySelector('#viewer-title');
      caption.textContent = image.alt;
      if (all.length > 1) {
        const counter = document.createElement('span');
        counter.className = 'viewer-count';
        counter.textContent = (index + 1) + (english ? ' of ' : ' из ') + all.length;
        caption.append(' ', counter);
      }
      next.hidden = previous.hidden = all.length < 2;
      magnify(false);
    }
    function open(picture) {
      // Include the rest of the search examples even when their tabs are hidden.
      all = pictures.filter(p => p.getClientRects().length || p.closest('.example-result'));
      display(all.indexOf(picture));
      dialog.showModal();
    }
    for (const picture of pictures) {
      if (picture.closest('a,button')) continue;
      const image = picture.querySelector('img');
      const trigger = document.createElement('button');
      trigger.type = 'button';
      trigger.className = 'open-picture';
      trigger.textContent = english ? 'View screenshot' : 'Открыть снимок';
      trigger.setAttribute('aria-haspopup', 'dialog');
      image.addEventListener('load', () => { trigger.setAttribute('aria-label', trigger.textContent + ' — ' + image.alt); });
      trigger.setAttribute('aria-label', trigger.textContent + ' — ' + image.alt);
      const frame = document.createElement('span');
      frame.className = 'picture-frame';
      picture.before(frame);
      frame.append(picture, trigger);
      trigger.addEventListener('click', () => open(picture));
    }
    next.addEventListener('click', () => display(index + 1));
    previous.addEventListener('click', () => display(index - 1));
    scale.addEventListener('click', () => magnify(!stage.classList.contains('zoom')));
    photo.addEventListener('click', () => scale.click());
    dialog.querySelector('.viewer-close').addEventListener('click', () => dialog.close());
    dialog.addEventListener('click', event => { if (event.target === dialog) dialog.close(); });
    dialog.addEventListener('keydown', event => {
      if (stage.classList.contains('zoom')) return;
      if (event.key === 'ArrowLeft') display(index - 1);
      if (event.key === 'ArrowRight') display(index + 1);
      if (event.key === 'Home') display(0);
      if (event.key === 'End') display(all.length - 1);
    });
    let start;
    stage.addEventListener('touchstart', event => {
      start = event.touches.length === 1 && !stage.classList.contains('zoom') ? event.touches[0] : null;
    }, { passive: true });
    // A horizontal swipe changes the slide. Avoid starting an inertial scroll
    // that would consume the next tap. Leave zoom, panning and pinch to the browser.
    stage.addEventListener('touchmove', event => {
      if (!start || !event.cancelable || event.touches.length !== 1 || stage.classList.contains('zoom')) return;
      const dx = event.touches[0].clientX - start.clientX;
      const dy = event.touches[0].clientY - start.clientY;
      if (Math.abs(dx) > Math.abs(dy) * 1.6) event.preventDefault();
    }, { passive: false });
    stage.addEventListener('touchcancel', () => { start = null; });
    stage.addEventListener('touchend', event => {
      const first = start;
      start = null;
      if (!first || event.touches.length || all.length < 2 || stage.classList.contains('zoom')) return;
      const dx = event.changedTouches[0].clientX - first.clientX;
      const dy = event.changedTouches[0].clientY - first.clientY;
      if (Math.abs(dx) < 48 || Math.abs(dx) < Math.abs(dy) * 1.6) return;
      if (event.cancelable) event.preventDefault();
      display(index + (dx < 0 ? 1 : -1));
    }, { passive: false });
    dialog.addEventListener('close', () => { start = null; photo.removeAttribute('src'); });
  }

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
      const releaseLabel = document.querySelector('#release-label');
      const current = releaseLabel?.dataset.version?.split('.').map(Number);
      const candidate = release.tag_name.slice(1).split('.').map(Number);
      if (!current || current.length !== 3 || !candidate.every(Number.isSafeInteger)) return;
      const change = candidate.findIndex((part, i) => part !== current[i]);
      // Keep the reviewed same-version build, even with stale or incomplete API data.
      if (change < 0 || candidate[change] < current[change]) return;
      const suffixes = {
        installer: ['setup-x64.exe'],
        portable: ['portable-x64.zip'],
        'linux-deb': ['linux-x64.deb'],
        'linux-tar': ['linux-x64.tar.gz'],
        'linux-arm64-deb': ['linux-arm64.deb'],
        'linux-arm64-tar': ['linux-arm64.tar.gz'],
        'macos-arm64': ['macos-arm64.dmg', 'macos-arm64-test.dmg'],
        'macos-x64': ['macos-x64.dmg', 'macos-x64-test.dmg'],
      };
      const version = release.tag_name.slice(1);
      const base = `https://github.com/kr0nsch/perenos-ios/releases/download/${release.tag_name}/`;
      const assets = new Map(release.assets
        .filter(item => typeof item?.name === 'string' && (!item.state || item.state === 'uploaded')
          && item.browser_download_url === base + item.name)
        .map(item => [item.name, item]));
      const packages = Object.entries(suffixes).map(([kind, names]) => [
        kind, names.map(name => assets.get(`Perenos-${version}-${name}`)).find(Boolean),
      ]);
      // A release can be published before its uploads finish. Switch all platform links together.
      if (packages.some(([, asset]) => !asset)) return;
      for (const [kind, asset] of packages) {
        const link = document.querySelector(`[data-download="${kind}"]`);
        if (!link) continue;
        link.href = asset.browser_download_url;
        link.removeAttribute('aria-disabled');
        if (kind.startsWith('macos-')) {
          const testPackage = asset.name.endsWith('-test.dmg');
          const size = Number(asset.size);
          const megabytes = Math.round(size / 1048576);
          const sizeText = Number.isFinite(size) && size > 0
            ? `, ${new Intl.NumberFormat(english ? 'en-US' : 'ru-RU').format(megabytes)}\u00A0${english ? 'MB' : 'МБ'}`
            : '';
          link.querySelector('[data-status]').textContent = testPackage
            ? (english ? `macOS 15+ · Test DMG, not notarized${sizeText}` : `macOS 15+ · Тестовый DMG, без нотаризации${sizeText}`)
            : `macOS 15+, DMG${sizeText}`;
        }
      }
      const buildNote = document.querySelector('.build-note');
      if (buildNote) buildNote.hidden = true;
      releaseLabel.textContent = english
        ? `Version ${version}, Windows, Linux and macOS`
        : `Версия ${version}, Windows, Linux и macOS`;
    } catch { /* Static links and explicit Mac test labels remain available. */ }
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
  setupPictureViewer();
  updateDownloads();
})();
