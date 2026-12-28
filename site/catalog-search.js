(() => {
  'use strict';
  const openButton = document.querySelector('.catalog-open');
  const dialog = document.querySelector('#catalog-view');
  if (!openButton || !dialog?.showModal) return;

  const english = document.documentElement.lang === 'en';
  const text = (ru, en) => english ? en : ru;
  const input = dialog.querySelector('input');
  const status = dialog.querySelector('.catalog-meta');
  const viewport = dialog.querySelector('.catalog-list');
  const list = viewport.querySelector('ul');
  const more = dialog.querySelector('.catalog-more');
  const retry = dialog.querySelector('.catalog-retry');
  const assets = document.querySelector('meta[name="asset-prefix"]').content;
  const groupSize = 25;
  let index;
  let loading = false;
  let matches = [];

  // Use the same spellings as the desktop search. Reissues come from the catalog,
  // so a newly listed ID is searchable without a deployment of this JavaScript.
  const nicknames = {
    'ВКонтакте': ['вк', 'vk', 'vkontakte', 'вконтаке'],
    'СберБанк Онлайн': ['сбер', 'sber', 'sbol', 'сбол', 'sberbank', 'сбер онлайн', 'sberbank online', 'sber online'],
    'Альфа-Банк': ['альфа', 'alfa', 'alfabank'],
    'Т-Банк': ['tbank', 'tбанк', 'тbank', 'тинькофф', 'тинькофф банк', 'tinkoff', 'tinkoff bank'],
    'ВТБ Онлайн': ['vtb', 'vtb online'],
    'Россельхозбанк': ['рсхб', 'rshb'],
    'Газпромбанк': ['гпб', 'gpb', 'gazprombank'],
    'ПСБ': ['промсвязьбанк', 'psb'],
    'Совкомбанк Халва': ['совкомбанк', 'халва'],
  };

  function key(value) {
    return typeof value === 'string'
      ? value.toLowerCase().replaceAll('ё', 'е').replace(/[^\p{L}\p{N}]+/gu, '')
      : '';
  }

  function buildIndex(catalog) {
    if (catalog?.schemaVersion !== 1 || !Array.isArray(catalog.apps)) throw new Error('Unsupported catalog');
    const groups = new Map();
    const rows = new Map();
    function add(label, family) {
      const term = key(label);
      if (!term) return;
      // Do not join unrelated publishers through a shared name.
      if (groups.has(term) && groups.get(term) !== family) groups.set(term, null);
      else groups.set(term, family);
    }
    for (const app of catalog.apps) {
      if (!Number.isSafeInteger(app?.appId) || app.appId < 1 || !key(app.family) || !key(app.name)) continue;
      const id = String(app.appId);
      if (rows.has(id)) continue;
      const label = key(app.alias) ? app.alias : app.name;
      const fields = [app.name, app.alias, app.family];
      fields.forEach(name => add(name, app.family));
      const terms = [...fields, app.bundleId, app.developer].map(key).filter(Boolean);
      rows.set(id, { id, label, family: app.family, terms, exact: key(label), isMain: !key(app.alias) });
    }
    if (!rows.size) throw new Error('Empty catalog');
    for (const [family, names] of Object.entries(nicknames)) {
      if (groups.has(key(family))) names.forEach(name => add(name, family));
    }
    for (const [query, family] of [['сбербанк', 'СберБанк Онлайн'], ['втб', 'ВТБ Онлайн']]) {
      if (groups.has(key(family))) groups.set(query, family);
    }
    return { rows, groups };
  }

  function search(query) {
    const id = query.match(/^\s*(?:id\s*)?(\d{5,})\s*$/i)?.[1]
      ?? query.match(/^https?:\/\/apps\.apple\.com\/(?:[^?#]*\/)?id(\d+)(?:[\/?#]|$)/i)?.[1];
    if (id) return index.rows.has(id) ? [index.rows.get(id)] : [];
    const term = key(query);
    if (term.length < 2) return [];
    const family = index.groups.get(term);
    const results = [];
    for (const row of index.rows.values()) {
      if (family ? row.family !== family : !row.terms.some(field => field.includes(term))) continue;
      const rank = row.exact === term ? 0 : (family && row.isMain) || row.exact.startsWith(term) ? 1 : 2;
      results.push({ row, rank });
    }
    return results.sort((a, b) => a.rank - b.rank || a.row.label.localeCompare(b.row.label, 'ru'))
      .map(item => item.row);
  }

  function rowFor(app) {
    const row = document.createElement('li');
    const description = document.createElement('div');
    const title = document.createElement('b');
    title.textContent = app.label;
    const sub = document.createElement('span');
    const number = document.createElement('span');
    number.textContent = app.id;
    sub.append(app.label === app.family ? 'ID ' : app.family + ' · ID ', number);
    const copy = document.createElement('button');
    copy.type = 'button';
    const original = text('Скопировать ID', 'Copy ID');
    copy.textContent = original;
    copy.setAttribute('aria-label', original + ' ' + app.id);
    let feedback;
    copy.addEventListener('click', async () => {
      clearTimeout(feedback);
      try {
        await navigator.clipboard.writeText(app.id);
        copy.textContent = text('Скопировано', 'Copied');
        status.textContent = text('Скопирован ID ', 'Copied ID ') + app.id;
      } catch {
        const range = document.createRange();
        range.selectNodeContents(number);
        const selection = window.getSelection();
        selection.removeAllRanges();
        selection.addRange(range);
        status.textContent = text('ID выделен. Скопируйте его вручную.', 'ID selected. Copy it manually.');
      }
      feedback = setTimeout(() => { copy.textContent = original; }, 1800);
    });
    description.append(title, sub);
    row.append(description, copy);
    return row;
  }

  function nextPage() {
    const start = list.children.length;
    const slice = matches.slice(start, start + groupSize);
    list.append(...slice.map(rowFor));
    more.hidden = list.children.length >= matches.length;
    if (start) list.children[start]?.querySelector('button').focus();
  }

  function render() {
    if (!index) return;
    const query = input.value.trim();
    matches = search(query);
    list.replaceChildren();
    viewport.scrollTop = 0;
    status.textContent = key(query).length < 2
      ? text('Введите хотя бы два символа', 'Type at least two characters')
      : matches.length ? text('Найдено · ', 'Matches · ') + matches.length
        : text('Совпадений нет. Попробуйте прежнее название или ID.', 'No matches. Try an earlier name or the app ID.');
    nextPage();
  }

  async function load() {
    if (index) { render(); return; }
    if (loading) return;
    loading = true;
    retry.hidden = true;
    status.textContent = text('Загружаем каталог…', 'Loading the catalog…');
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 10000);
    try {
      // Only this static asset is requested. The query stays in this tab.
      const response = await fetch(assets + 'catalog/russian-app-catalog.json', { signal: controller.signal });
      if (!response.ok) throw new Error('Catalog unavailable');
      index = buildIndex(await response.json());
      render();
    } catch {
      status.textContent = text('Не удалось загрузить каталог. Примеры на странице по-прежнему доступны.',
        'Could not load the catalog. The examples on the page are still available.');
      retry.hidden = false;
    } finally {
      clearTimeout(timer);
      loading = false;
    }
  }

  openButton.hidden = false;
  openButton.addEventListener('click', () => {
    input.value = document.querySelector('.examples [aria-pressed="true"]')?.textContent || '';
    dialog.showModal();
    input.focus();
    input.select();
    load();
  });
  input.addEventListener('input', render);
  more.addEventListener('click', nextPage);
  retry.addEventListener('click', load);
  dialog.addEventListener('click', event => {
    if (event.target !== dialog) return;
    const box = dialog.getBoundingClientRect();
    if (event.clientX < box.left || event.clientX > box.right || event.clientY < box.top || event.clientY > box.bottom) dialog.close();
  });
  dialog.addEventListener('close', () => {
    input.value = '';
    list.replaceChildren();
    matches = [];
  });
})();
