# Сайт «Переноса»

Двуязычная статическая страница для GitHub Pages: русская `index.html`, английская
`en.html`, общие `styles.css` и небольшой `app.js`. Никакого серверного кода,
обязательной аналитики, внешних шрифтов или скриптов.

## Локальная сборка и проверка

Нужны Python 3.11+, Node.js и npm. Из корня репозитория:

```powershell
npm ci
npm run dev
```

Vite покажет адрес (обычно `http://localhost:5173/`). Сборка помещает готовый сайт
в `artifacts/site` и подпапку `perenos-ios` для проверки базового пути GitHub Pages.
Предпросмотр под этим путём: `python site/build.py --output artifacts/preview/perenos-ios`
и `npx vite artifacts/preview`. Не собирайте повторно в каталог, который уже обслуживает Vite.

`site/build.py` использует только стандартную библиотеку Python. Он копирует HTML,
CSS, JavaScript, локальные шрифты, актуальные снимки Avalonia и проверенные GIF/MP4 из
`docs/media`, проверяет локальные ссылки и якоря, создаёт `robots.txt`, `sitemap.xml` и
`.nojekyll`. Старые записи WinUI не используются.

## Проверки

```powershell
npm run test:site
```

На Windows тесты используют установленный Microsoft Edge, если он найден. Для браузера
Playwright сначала выполните `npx playwright install chromium`. Путь к другому Chromium
можно указать в переменной `PERENOS_BROWSER_EXECUTABLE`.

Тесты проверяют шесть ширин от 320 пикселей,
обе темы, переключение сценариев с клавиатуры, русские и английские изображения, переходы между
языками, JSON-LD, ссылки загрузки и работу без JavaScript. Отдельно проверяются пауза анимации,
живая смена системной темы и reduced motion, явное включение анимации и отсутствие автозапуска
полного видео. Скриншоты попадают
в `artifacts/site-check`, JSON-отчёт — в `artifacts/site-test-results.json`.

Ссылки загрузки по умолчанию ведут на Releases. Если GitHub API доступен, кнопки получают
прямые URL подходящих файлов последнего релиза. Суффикс `-test.dmg` явно обозначает тестовую
macOS-сборку без Developer ID и нотаризации; обычные имена DMG предпочитаются при наличии
подписанного релиза. Принимаются только HTTPS URL файлов из
`github.com/kr0nsch/perenos-ios/releases/download/`.

## Превью ссылки

`social-card.svg` — исходник обложки 1200 × 630, `social-card.png` — готовое изображение.
После изменения SVG перерендерите PNG в браузере с масштабом 1 и проверьте текст и поля.
Публикацией управляет `.github/workflows/pages.yml`.
