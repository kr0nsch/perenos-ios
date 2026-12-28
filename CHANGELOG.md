# Changelog

All notable changes to Perenos are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.12.1] - 2026-12-28

### Что изменилось

- Поиск по названию сервиса находит известные переиздания. Например, по «Сбер» можно найти «СБОЛ», а по «ВК» — «Вкусняшку». Фильтр «Только этот сервис» помогает убрать лишние совпадения. Доступность приложения для вашего аккаунта определяет Apple.
- Перед установкой можно проверить приложения и выбранные версии. Вернуться к пройденному шагу можно по его названию. После сбоя можно повторить установку только для оставшихся приложений.
- Если Apple временно не выдаёт историю покупок, можно продолжить поиск в каталоге и повторить запрос клавишей F5. При повторном открытии списка версий в течение пяти минут загрузка продолжается с прежнего места.
- Обновлены окна и навигация с клавиатуры. Исправлено закрытие окна при Ctrl+F. В настройках можно уменьшить движение.
- Данные входа в Apple Account передаются встроенной утилите через стандартный ввод. Перед установкой программа сверяет сведения о пакете, а при обновлении переносной версии сохраняет возможность отката.
- Для Linux доступны пакеты x64 и ARM64. У всех восьми пакетов Windows, Linux и macOS есть общий список SHA-256 и аттестации происхождения GitHub Actions.

### What changed

- Search by service name to find known reissues. “Сбер” can match “СБОЛ”, and “ВК” can match “Вкусняшка”. Filter by service to narrow results. Apple determines what your account can download.
- Review apps and versions before installation, revisit completed steps and retry just the apps that did not install.
- Browse the catalog when Apple temporarily declines a purchase history request. Press F5 to retry. Reopen the same version list within five minutes to resume loading.
- Updated dialogs, keyboard navigation and reduced motion settings. Fixed a crash when using Ctrl+F.
- Apple Account credentials now reach the bundled tool through standard input. Perenos checks package details before installation and supports rollback for portable upgrades.
- Linux packages support x64 and ARM64. All eight Windows, Linux and macOS packages share one SHA-256 manifest and have GitHub Actions build attestations.

[1.12.1]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.12.1

## История промежуточных сборок / Previous development builds

### 1.12.0 · сборка 6 / build 6

- Если Apple временно не выдаёт историю покупок, восстановление показывает доступный каталог и помечает покупки прочерком. Кнопка обновления и F5 повторяют проверку.
- Исправлена группировка по запросам «Сбербанк» и «ВТБ». Поиск «Т-Банк» распознаёт смешанную раскладку и отсеивает случайные совпадения. Одинаковые подписи приложений на iPhone дополнены названиями переизданий. Для иконок используются идентификаторы с устройства.
- Меню версий показывает ход загрузки. Отмена закрывает меню. Повторное открытие той же строки в течение пяти минут позволяет продолжить с полученных версий. Обновление списка и смена аккаунта сбрасывают эти сведения.

- When Apple declines the purchase history request, Restore shows available catalog candidates and marks the purchase count as unknown. Refresh or F5 retries.
- Fixed grouping for Сбербанк and ВТБ. Т-Банк search accepts mixed Latin and Cyrillic letters and excludes unrelated banks. Reissue names distinguish identical Home Screen labels. Icons use bundle IDs from the iPhone.
- The version picker shows progress and closes on cancellation. Reopening the last row within five minutes resumes the list. Refreshing or switching accounts clears the temporary results.

### 1.12.0 · сборка 5 / build 5

- В окнах входа, настроек и подтверждения и на всех этапах переноса унифицированы скругления кнопок, карточек, полей и меню. Вложенное выделение повторяет изгиб внешней рамки с учётом отступа.
- При навигации с клавиатуры рамка повторяет форму кнопки или переключателя. Перед установкой стало больше места для пояснений. Добавлены тесты видимых контуров при фокусе, выборе, нажатии и отключении кнопки.

- Applied shared corner radii to actions, cards, fields and menus across the workflow and dialogs. Nested highlights follow the surrounding frame at a consistent inset.
- Keyboard focus follows the button or switch outline. The review screen leaves more room for instructions. Added regression tests for focus, selection, pressed and disabled states.

### 1.12.0 · сборка 4 / build 4

- Обновлены все экраны и диалоги. В пройденные шаги можно вернуться по названию. В настройках появились разделы и возможность уменьшить движение.
- Поиск связывает известные названия одного сервиса по каталогу и App Store ID. Поиск по ID или ссылке остаётся точным. Можно ограничить выдачу сервисом, вернуться из «Выбрано» к запросу и проверить приложения и версии до запуска.
- На экране входа появился переход между полями с клавиатуры и проверка шестизначного кода. Ошибки выбора папки теперь видны рядом с её путём.
- Исправлена шкала прогресса. В результатах можно показать только незавершённые приложения, прочитать подсказку и повторить их установку.

- Refreshed every screen and dialog, with clickable completed steps, tabbed settings and reduced motion.
- Search recognizes known reissues by service and App Store ID. ID and link searches stay exact. Narrow results to one service, return from Selected to the previous query and review apps and versions before starting.
- Added keyboard navigation and six-digit code validation to sign-in. Folder errors appear alongside the path.
- Fixed progress scaling. Results can now show only unfinished apps with recovery guidance and a retry count.

### 1.12.0 · сборка 3 / build 3

- Рамка активного поля входа в Apple Account больше не прилипает к тексту и не перекрывает разделитель. Спасибо [@hetiyje](https://github.com/hetiyje) за [#16](https://github.com/kr0nsch/perenos-ios/pull/16).
- The focus frame of Apple Account sign-in fields no longer touches the text or covers the separator. Thanks to [@hetiyje](https://github.com/hetiyje) for [#16](https://github.com/kr0nsch/perenos-ios/pull/16).

### 1.12.0 · сборка 2 / build 2

- Ctrl+F в списке приложений больше не закрывает окно. Ctrl+F и F5 работают и после перехода к кнопкам внизу окна.
- При выборе версии виден идентификатор сборки App Store. Он позволяет различить сборки с одинаковым номером версии.

- Fixed a crash when using Ctrl+F in the app list. Ctrl+F and F5 also work when a footer button has focus.
- The selected App Store build now shows its ID so builds with the same version number can be distinguished.

### 1.12.0 · сборка 1 / build 1

Кандидат для проверки. Номер релиза остаётся `1.12.0`, версия файлов Windows — `1.12.0.1`. Для перехода с исходного выпуска потребуется ручная установка.

- На экране восстановления можно отдельно посмотреть покупки, каталог и выбранные приложения. F5 сохраняет выбор и закреплённые версии для того же iPhone и аккаунта. При смене владельца список загружается заново.
- Восстановление различает переизданные приложения по App Store ID. Приложения из каталога помечены отдельно, а при сбое проверки витрины видно, что список неполный.
- Перед установкой проверяются идентификаторы, версия и наличие подписи покупки в IPA. При совпадении имён новая копия сохраняется отдельно. Прерванные загрузки учитывают аккаунт.
- Уточнены прогресс и повтор после отмены. Демо изолировано от рабочих данных. При замене portable-версии предусмотрен откат, а удаление в Windows сохраняет посторонние файлы.
- Пароль и код передаются встроенному `ipatool` через стандартный ввод. Обновлены Go, зависимости движка и встроенная среда .NET. Перед выпуском необходимы проверки входа и USB на реальных устройствах.

Release candidate. The public version stays at `1.12.0`, with Windows file version `1.12.0.1`. The update from the original release is manual.

- Filter restoration results by purchases, catalog or selection. F5 keeps selections and version choices for the same device and account. Switching purchasers reloads the list.
- Distinguish reissued apps by App Store ID, label catalog suggestions and flag incomplete storefront results.
- Check IPA identity, version and purchase signature presence before installation. Preserve existing copies and associate new interrupted downloads with the active account.
- Improve progress and retry handling, isolate demo data, add portable rollback and preserve unrelated files on Windows uninstall.
- Pass credentials to bundled `ipatool` via standard input. Update Go, engine dependencies and the bundled .NET runtime. Verify sign-in and USB with real devices before distribution.

## [1.12.0] - 2026-12-02

### Добавлено

- Ежедневное обновление каталога по российской витрине App Store. Восстановление показывает недоступные в РФ приложения и позволяет сохранить выбранные IPA в библиотеку.

### Исправлено

- Вход в Apple Account сохраняется после перезапуска приложения.
- Возобновление прерванной загрузки сохраняет выбранную сборку и открывает экран прогресса.
- Сгруженные приложения остаются доступными для установки из библиотеки, даже если на iPhone видны их иконки.
- Автообновление дожидается завершения входа, повторно сверяет SHA-256 перед применением отложенного пакета и открывает тестовые DMG для ручной установки.
- Тесты сайта запускаются в Microsoft Edge или Chromium.

### Added

- Daily catalog refresh against the Russian App Store. Restore shows apps unavailable in Russia and can save the selected IPAs to the library.

### Fixed

- Apple Account sign-in persists after restarting the app.
- Resuming an interrupted download keeps the selected build and opens the progress screen.
- Offloaded apps can be reinstalled from the library when their icons are still on the iPhone.
- Auto-update waits for sign-in to finish, rechecks SHA-256 before applying a deferred package, and opens test DMGs for manual installation.
- Website tests can run in Microsoft Edge or Chromium.

[1.12.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.12.0

## [1.11.0] - 2026-11-28

### Добавлено
- Бесшовное автообновление: приложение фоном проверяет GitHub (при старте и каждые 6 часов), скачивает пакет своей платформы, сверяет SHA-256 с SHA256SUMS.txt релиза и устанавливает его в простое, затем перезапускается — установщик Windows тихо (per-user, без UAC), portable через staged-замену с бэкапом прежней папки и откатом при сбое, macOS через монтирование DMG и замену бандла с откатом. Тумблер «Автообновление» в настройках управляет циклом; если тихая установка невозможна, пакет открывается для ручной установки с объяснением. Тестовые ad-hoc DMG не ставятся тихо: приоритет у нотаризованного пакета, тестовый открывается вручную.

### Исправлено
- Ошибка входа на macOS «Keychain Error (-60006)»: системная связка ключей привязывала элементы к ad-hoc подписи приложения, и каждое обновление вызывало диалог доступа. Сессия ipatool на macOS теперь хранится в зашифрованном файловом keyring (закреплённый патч движка), а пароль-ключ — в связке «Вход» с ACL уровня пользователя, как Windows DPAPI; сессия переживает обновления без диалогов.
- Ошибки доступа к связке ключей показывают понятное сообщение с инструкцией (разблокировать связку «Вход», нажать «Разрешить») вместо голого кода OSStatus; устаревший элемент пароля автоматически заменяется.
- После обновления потребуется однократный повторный вход: сессия переезжает из системной связки ключей в файловый keyring.

### Added
- Seamless auto-update: the app checks GitHub in the background (at startup and every 6 hours), downloads the package for its platform, verifies SHA-256 against the release SHA256SUMS.txt and installs it while idle, then relaunches — Windows installer silently (per-user, no UAC), portable via a staged swap with a backup of the previous folder and rollback on failure, macOS via DMG mount and bundle swap with rollback. A settings toggle ("Automatic updates") controls it; when silent install is impossible the package opens for manual install with an explanation. Ad-hoc test DMGs are never applied silently: notarized packages are preferred and test builds open manually.

### Fixed
- macOS sign-in "Keychain Error (-60006)": the system keychain bound items to the ad-hoc app signature, so every update raised an access dialog. The ipatool session on macOS now lives in an encrypted file keyring (pinned engine patch), and the passphrase key lives in the login keychain with a user-level ACL, like Windows DPAPI; sessions survive updates without dialogs.
- Keychain access errors show an actionable message (unlock the login keychain, click Allow) instead of a raw OSStatus; a stale passphrase item is replaced automatically.
- After updating, a one-time sign-in is required: the session moves from the system keychain to the file keyring.

## [1.10.2] - 2026-11-24

### Исправлено
- Загрузку списка версий теперь можно остановить: кнопка «Отмена» в пикере и закрытие пикера отменяют запросы к движку, и кнопка «Версия» в общем списке сразу разблокируется.

### Fixed
- The version list load can now be stopped: a Cancel button in the picker and closing the picker cancel the engine requests, and the row's Version button in the main list unblocks immediately.

## [1.10.1] - 2026-11-24

### Исправлено
- Срочный хотфикс входа в Apple Account: движок ipatool снова собирается с Go 1.26.5, как в 1.9.0. Пересборка движка в 1.10.0 с Go 1.26.11 вызывала «TLS handshake timeout» на этапе Apple Store provisioning при входе; релиз 1.10.0 отозван с GitHub.
- В global.json возвращён .NET SDK 10.0.100: локальная сборка снова работает с установленными SDK 10.0.x.

### Fixed
- Urgent Apple Account sign-in hotfix: the ipatool engine is built with Go 1.26.5 again, as in 1.9.0. The 1.10.0 engine rebuild with Go 1.26.11 caused a "TLS handshake timeout" during Apple Store provisioning at sign-in; release 1.10.0 has been withdrawn from GitHub.
- global.json points at .NET SDK 10.0.100 again so local builds work with installed 10.0.x SDKs.

## [1.10.0] - 2026-11-23

> Отозван 24.11.2026: ошибка входа в Apple Account (TLS handshake timeout), исправлено в 1.10.1. / Withdrawn on 2026-11-24: Apple Account sign-in failure (TLS handshake timeout), fixed in 1.10.1.

### Добавлено
- Пикер версий для каждого приложения: все доступные сборки с displayVersion, датой выпуска и минимальной iOS до загрузки; выбранная версия закрепляется и используется при скачивании.
- Предупреждение «Нужна iOS N» в списке восстановления, когда iOS подключённого iPhone старше минимальной версии приложения.
- Сгруженные (offloaded) приложения показываются как кандидаты «Сгружено — установить заново».
- Поиск в списке восстановления по ссылке App Store, числовому ID или bundle-идентификатору.
- Горячие клавиши: Ctrl+F — поиск, F5 — пересканировать, Enter — продолжить; двойной клик по строке — быстрая установка одного приложения.
- Докачка прерванных загрузок после перезапуска через журнал загрузок и кнопка «Продолжить прерванные загрузки».
- Проверка обновлений приложения и ipatool в настройках; загрузка обновлений только после проверки SHA-256.
- Обнаружение iPhone по Wi-Fi (синхронизация по сети) помимо USB.
- Несколько Apple Account с изолированными сессиями и быстрым переключением в настройках.

### Изменено
- Журнал загрузок переведён на source-generated JSON, безопасный при trimming-публикации.

### Changed
- Per-app version picker: every available build with displayVersion, release date and minimum iOS before downloading; the pinned version is used for the download.
- "Requires iOS N" warning in the restore list when the connected iPhone runs an older iOS than the app requires.
- Offloaded apps surface as "Offloaded — reinstall" candidates.
- Restore list search accepts an App Store link, numeric ID or bundle identifier.
- Hotkeys: Ctrl+F search, F5 rescan, Enter continue; double-click a row to install just that app.
- Interrupted downloads resume after restart via a download journal and a "Resume interrupted downloads" button.
- Update check for the app and ipatool in Settings; update downloads are verified against SHA-256.
- Wi-Fi-synced iPhones are discovered in addition to USB.
- Multiple Apple Accounts with isolated sessions and quick switching in Settings.

### Проверено
- На реальном iPhone 16 Pro (iOS 27.2.1): обнаружение, доверие, список из 121 приложения, история покупок (468), list-versions/get-version-metadata; скачан и установлен оригинальный IPA удалённого из РФ приложения (Happ) через installation_proxy.

## [1.9.0] - 2026-11-19

### Изменено
- Каталог восстановимых приложений расширен до 726 записей, включая клоны и повторно изданные версии (Сбер, Альфа-Банк, ВТБ, VK, Т-Банк и другие): полная перепроверка витрин ru/us через Apple lookup от 19 ноября 2026. В список восстановления загружаются все записи каталога, а не только сервисы российского происхождения; доступные сейчас в витрине приложения больше не помечаются как недоступные в РФ.
- Список восстановления стал единым: покупки Apple Account и кандидаты каталога в одном списке с поиском и сортировкой. Фильтры «Все покупки / Недоступные в РФ / Российские сервисы» и переключатель «Только недоступные» в потоке переноса удалены, чтобы пользователь сразу находил нужное приложение. Кандидаты по-прежнему помечаются «Из каталога», недоступность в РФ — предупреждением в строке приложения.
- Демо-GIF, полные видео и скриншоты Avalonia перегенерированы из текущего интерфейса с единым списком; устаревшие кадры фильтра «Российские сервисы» заменены кадрами сортировки.

### Changed
- The restorable app catalog grew to 726 entries, including clones and republished versions (Sber, Alfa-Bank, VTB, VK, T-Bank and others), with a full ru/us storefront recheck via Apple lookup on 19 November 2026. The restore list now loads every catalog entry, not only Russian-origin services; currently listed apps are no longer marked unavailable in Russia.
- The restore list is now unified: Apple Account purchases and catalog candidates in one searchable, sortable list. The "All purchases / Unavailable in Russia / Russian services" filters and the "Unavailable only" toggle in the transfer flow were removed so users find apps immediately. Candidates keep the "From catalog" badge and unavailable apps keep a per-row warning.
- Demo GIFs, full videos and Avalonia screenshots were regenerated from the current unified-list interface; obsolete "Russian services" filter frames were replaced with sorting frames.

## [1.8.1] - 2026-11-18

### Исправлено
- Обновлён встроенный `ipatool` с коммита `e0e2908` до `3b02b4c` (`2.8.0+3b02b4c`, Go `1.26.5`, проверенный SHA-256 архива): исправлено определение витрины через scoped bags и восстановление удалённых из App Store приложений через `ent/download` вместо сбоев `available storefronts request failed` и `HTTP 403`.
- Исправлен разбор вывода `ipatool` в [IpatoolOutput.cs](src/Perenos.Core/Ipatool/IpatoolOutput.cs): JSON-события ошибок, записанные после префикса интерактивного прогресс-бара без переноса строки, больше не отбрасываются с общим сообщением `Unknown - The download did not finish.`; ответы `unexpected response` классифицируются как сетевые ошибки с возможностью повтора.
- Обновлён каталог российских сервисов (`catalog/russian-app-catalog.json`): в выборку «Российские сервисы» включены **MAX** (`6739530834`, алиас «МАКС», `ru.oneme.app`), оригинальный **Домклик** (`1143031400`, алиас «Дом Клик», `ru.domclick.mortgage`) и его последующие версии, **АЗС Лукойл** (`959900548`, алиас `Lukoil`, `eae.potemka.LUKOIL`), а также дополнительные версии **ВТБ Онлайн** (`1621707689` «Прайм баланс Юником», `1673509494` «Всё просто», `6755773033` «Алтай»).

### Проверено
- Полный прогон трёх наборов .NET-тестов и браузерных проверок сайта `test-site.mjs`.
- На реальном iPhone (`iOS 27.2.1`) проверено скачивание и установка удалённых из витрины приложений: **MAX**, **Одноклассники**, **ВКонтакте**, **Почта Mail.ru**, **Домклик**, **ВТБ Онлайн** (включая «Прайм баланс Юником» и «Всё просто») и **АЗС Лукойл**.
- Для macOS по-прежнему выпускаются тестовые `-test.dmg` с ad-hoc подписью без Developer ID, нотаризации и проверки на физическом Mac.

### Fixed
- Upgraded bundled `ipatool` from commit `e0e2908` to `3b02b4c` (`2.8.0+3b02b4c`, Go `1.26.5`, verified source SHA-256), fixing scoped storefront bag discovery and `ent/download` fallback for delisted App Store apps instead of `available storefronts request failed` and `HTTP 403` errors.
- Fixed `IpatoolOutput` event parsing so JSON error payloads written right after an interactive progress-bar prefix without a line break are preserved instead of falling back to `Unknown - The download did not finish.`, and classified `unexpected response` failures as retryable network errors.
- Updated the Russian service catalog (`catalog/russian-app-catalog.json`) to include **MAX** (`6739530834`, alias `МАКС`, `ru.oneme.app`), original **Domclick** (`1143031400`, alias `Дом Клик`, `ru.domclick.mortgage`) and its follow-up listings, **AZS Lukoil** (`959900548`, alias `Lukoil`, `eae.potemka.LUKOIL`), and additional **VTB Online** versions (`1621707689` Prime Balance Unicom, `1673509494` Vse Prosto, `6755773033` Altay).

### Verified
- All three .NET test suites and `test-site.mjs` browser checks pass.
- Verified real-device download and installation on iPhone (`iOS 27.2.1`) for **MAX**, **Odnoklassniki**, **VK**, **Mail.ru Mail**, **Domclick**, **VTB Online** (including Prime Balance Unicom and Vse Prosto) and **AZS Lukoil**.
- macOS remains distributed as ad-hoc signed `-test.dmg` builds without Developer ID, notarization or physical Mac hardware testing.

## [1.8.0] - 2026-11-16

### Изменено
- Восстановлена дизайн-система 1.6.0 на общей базе Avalonia: чистая светлая и тёмная палитра iOS, непрозрачные группированные карточки, тонкие разделители, единое оформление кастомного заголовка во всех окнах, плавные переходы шагов и центрированный вход в Apple Account на старте и в библиотеке.
- Строки устройств растянуты на всю ширину с галочкой у правого края; в подписи устройства отображается реальное доступное место (`AmountDataAvailable`) с поясняющей подсказкой о разнице с Настройками iOS.
- Сайт полностью переработан в айдентике «маршрута переноса» (шрифты `Unbounded` и `Golos Text`, кабельная рейка, глубокие ссылки `?scenario=`, живые скриншоты с реального iPhone без имени устройства, анимированные демонстрации и видео текущего интерфейса); README обновлены с живыми скриншотами и актуальным интерфейсом.

### Исправлено
- Перетаскивание и двойной клик по кастомному заголовку окна больше не перехватывают клики по кнопкам настроек, сворачивания, разворачивания и закрытия во всех окнах; добавлен регрессионный живой клик-тест (`build/Live-ClickTest.ps1`) и имена автоматизации для списков и поля поиска.
- Исправлены переполнение списка приложений за пределы карточки на шаге выбора, падение окна входа на macOS при отсутствии кастомной шапки, локализация статуса витрины при смене языка, а также доступность, контраст мелких кнопок и форматирование на сайте.
- Стабилизированы CI и релизный workflow (перевод macOS-сборок на `macos-15-intel`, обновление `actions/setup-go` до `v7`, устранена гонка в UI-тесте `RussianDeviceAndAppListsFitCompactWindow`).

### Ограничения проверки
- macOS по-прежнему распространяется как тестовые `-test.dmg` с ad-hoc подписью, без Developer ID и нотаризации. Первый запуск на физическом Mac и установка IPA на реальный iPhone в обновлённом интерфейсе не проверялись.

### Changed
- Restored the 1.6.0 design system on the shared Avalonia codebase: clean light and dark iOS palette, opaque grouped cards, hairline borders, unified custom window chrome across all dialogs, smooth step transitions and centered Apple Account entry on the start and library screens.
- Stretched device rows full-width with the selection checkmark at the right edge, and switched device free space to `AmountDataAvailable` with a tooltip explaining the difference from iOS Settings.
- Redesigned the website with the transfer-route identity (`Unbounded` and `Golos Text` fonts, cable rail, deep-linked `?scenario=` tabs, real iPhone live screenshots with device names removed, and regenerated demo media for the current UI); updated Russian and English READMEs.

### Fixed
- Custom title bar dragging and double-click maximize no longer swallow clicks on settings, caption or close buttons across all windows; added a live mouse-click regression test (`build/Live-ClickTest.ps1`) and automation names for combo boxes and the app search box.
- Fixed app list card overflow on the selection step, the macOS sign-in window crash when the custom title bar is hidden, storefront hint re-localization on language change, and website accessibility, contrast and formatting issues.
- Stabilized CI and release workflows (switched macOS builds to `macos-15-intel`, upgraded `actions/setup-go` to `v7`, and fixed a timing race in `RussianDeviceAndAppListsFitCompactWindow`).

### Verification limits
- macOS is still distributed as ad-hoc signed `-test.dmg` packages without Developer ID or notarization. First launch on a physical Mac and IPA installation on a real iPhone with the updated UI have not been verified.

## [1.7.2] - 2026-11-11

### Изменено
- Интерфейс приложения переработан в стиле **Apple Liquid Glass**: полупрозрачные панели, мягкая глубина, тонкие границы, системная типографика и согласованная палитра в светлой и тёмной темах.
- Упрощены навигация, карточки сценариев, списки приложений, верхняя и нижняя панели. Короткий список больше не оставляет большую пустую карточку, а компактное меню и диалоги используют ту же стилистику.
- Сайт и README обновлены: реальные анимированные демонстрации приложения, понятная загрузка на разных платформах, отдельный раздел для проверки кода, тестов и происхождения пакетов.
- Анимации имеют паузу и статичный fallback, поддерживают `prefers-reduced-motion` и не требуют JavaScript для просмотра содержимого. Полное видео запускается только по действию пользователя.

### Исправлено
- Улучшены читаемость неактивных кнопок и состояний загрузки, контраст основных действий, единый цвет переключателей и radio-кнопок, адаптивная высота списка приложений.
- Счётчик установки сразу показывает правильное число приложений. На сайте исправлены мобильная навигация и обновление активной анимации при смене системной темы.
- Демонстрации и снимки создаются из реальных кадров текущего приложения с проверкой их хешей; устаревший интерфейс в материалах не используется.

### Ограничения проверки
- macOS по-прежнему распространяется как тестовые `-test.dmg` с ad-hoc подписью, без Developer ID и нотаризации. Запуск на физическом Mac и работа с реальным iPhone не проверялись.

### Changed
- Reworked the app in the **Apple Liquid Glass** style: translucent panels, subtle depth, thin borders, system typography and a consistent light/dark palette.
- Simplified navigation, scenario cards, app lists and window chrome. Short lists no longer leave a large empty card, and compact navigation and dialogs share the same visual language.
- Redesigned the website and README with real app demonstrations, clear platform downloads and a dedicated section for verifying the code, tests and package provenance.
- Animations include a pause control and static fallback, honor `prefers-reduced-motion` and do not require JavaScript for content. Full video starts only on user request.

### Fixed
- Improved disabled-button and loading-state readability, primary-action contrast, toggle and radio-button colors, and adaptive app-list height.
- The installation counter now shows the correct app count immediately. Fixed mobile navigation and active animation updates when the website's system theme changes.
- Demo recordings and screenshots are created from verified frames of the current app; no outdated interface is presented in the materials.

### Verification limits
- macOS is still distributed as test `-test.dmg` packages with ad-hoc signing, without Developer ID or notarization. First launch on a physical Mac and operations with a real iPhone have not been verified.

## [1.7.1] - 2026-11-11

### Добавлено
- Тестовые DMG для macOS 15+ на Apple Silicon и Intel публикуются с суффиксом `-test.dmg` и явным предупреждением об ad-hoc подписи и отсутствии нотаризации.

### Исправлено
- Длинные русские подписи, фильтры и пути больше не выходят за границы панелей. Улучшены компактное окно, индикаторы загрузки и читаемость неактивных кнопок в обеих темах.
- Повторный запуск восстанавливает свёрнутое окно, а не отвечающий процесс активации больше не приводит к зависанию.
- Таймаут App Store показывает ошибку сети с возможностью повтора вместо ложного пустого списка. Временная ошибка доступа к ключам больше не требует перезапуска приложения.
- Неожиданные ошибки входа отображаются понятным сообщением. Локальные ошибки чтения IPA не принимаются за отключение iPhone, а ошибка записи настроек не приводит к падению.
- Добавлены проверки границ и контраста интерфейса, сетевых таймаутов, повторной активации и восстановления после файловых ошибок. Обновлены снимки интерфейса и демонстрационные сценарии.

### Ограничения проверки
- Тестовые macOS-пакеты не имеют Developer ID и нотаризации Apple; Gatekeeper может предупредить о неизвестном разработчике. Запуск на физическом Mac и операции с реальным iPhone не проверялись.

### Added
- Test DMGs for macOS 15+ on Apple Silicon and Intel use the `-test.dmg` suffix and an explicit warning about ad-hoc signing and missing notarization.

### Fixed
- Long Russian labels, filters and paths no longer overflow their containers. Improved compact-window layout, loading indicators and disabled-button readability in both themes.
- Launching a second instance restores the minimized window, and an unresponsive activation endpoint can no longer block it indefinitely.
- App Store timeouts now show a retryable network error instead of a false empty state. Temporary keychain access errors no longer require an app restart.
- Unexpected sign-in errors show a friendly message. Local IPA read errors are no longer misreported as an iPhone disconnect, and settings write failures no longer crash the UI.
- Added layout, contrast, timeout, activation and file-error regression tests. Updated application screenshots and demo checks.

### Verification limits
- Test macOS packages do not have Developer ID or Apple notarization; Gatekeeper may warn about an unidentified developer. First launch on a physical Mac and operations with a real iPhone have not been verified.

## [1.7.0] - 2026-11-11

### Добавлено
- Единый интерфейс на **Avalonia 12 / .NET 10** для Windows и macOS: общие сценарии, MVVM, русская и английская локализация, светлая и тёмная темы.
- Сборка `.app` и DMG для Apple Silicon и Intel на macOS 15+, нативный ipatool с CGO, защита сессии в macOS Keychain, необязательные подпись Developer ID и нотаризация.
- Отдельная библиотека `Perenos.Presentation`, headless-тесты Avalonia, изолированные данные деморежима и повторяемый UI-прогон `build/Demo-Check.ps1`.
- Новый двуязычный сайт с адаптивным дизайном, локальными шрифтами, кадрами текущего интерфейса и ссылками на Mac-пакеты только при их наличии в релизе.
- Обновлённые README с быстрым стартом и понятными ограничениями, русскоязычные описание и topics репозитория, SEO-метаданные для поиска по РФ.

### Исправлено
- Строка приложения использует один стандартный `ToggleButton`: выбор не переключается дважды и имеет видимую галочку, которая не перекрыта иконкой.
- Целевой iPhone сбрасывается при переходе от восстановления к установке сохранённых приложений.
- Динамические строки и культура форматирования обновляются при смене языка без перезапуска. Демо запоминает установки до конца запуска и не затрагивает настройки пользователя.
- Основные кнопки, активная навигация и ссылки используют контрастный цвет текста; компактное меню и переключатели имеют доступные имена.
- Имена сохраняемых IPA одинаково очищаются на Windows и macOS, включая символы `:` и `?`.
- macOS-пакет собирается одним файлом, текстовые ресурсы находятся в `Contents/Resources`, строгая проверка `codesign --deep --strict` проходит на обеих архитектурах. Release не блокируется при отсутствии настроенной macOS-подписи.

### Ограничения проверки
- Новая кроссплатформенная версия проверяется в деморежиме и headless-тестах. Реальные USB и Apple Account на Windows и macOS, а также первый запуск подписанного DMG требуют отдельной проверки на оборудовании.
- Публичные Mac DMG выпускаются только при настроенных Developer ID и параметрах нотаризации; ad-hoc пакеты CI не выдаются за стабильный релиз.

### Added
- Shared **Avalonia 12 / .NET 10** interface for Windows and macOS, with common workflows, MVVM, English and Russian localization, and light/dark themes.
- `.app` and DMG packaging for Apple Silicon and Intel on macOS 15+, native ipatool with CGO, macOS Keychain session protection, and optional Developer ID signing and notarization.
- A separate `Perenos.Presentation` library, Avalonia headless tests, isolated demo data and the repeatable `build/Demo-Check.ps1` UI test runner.
- A redesigned bilingual website with responsive layouts, local fonts, current screenshots and Mac download links only when matching release assets exist.
- Clearer README quick-start guides and limitations, a Russian-focused repository description and topics, and SEO metadata for discovery in Russia.

### Fixed
- A single standard `ToggleButton` per app row prevents double toggling and shows a visible checkmark that is not covered by the icon.
- The target iPhone is reset when switching from restoration to installation of saved apps.
- Computed text and formatting culture update live when the language changes. Demo installations persist for the session and never alter real user settings.
- Primary actions, active navigation and links use contrasting text colors; compact navigation and toggle switches have accessible names.
- Saved IPA filenames are sanitized consistently on Windows and macOS, including `:` and `?` characters.
- The macOS app is published as a single file, text resources live in `Contents/Resources`, and strict `codesign --deep --strict` verification passes on both architectures. Releases no longer stop when macOS signing is not configured.

### Verification limits
- The new cross-platform version is verified through demo workflows and headless tests. Physical USB and Apple Account checks on Windows and macOS, and the first launch of a signed DMG, require separate hardware verification.
- Public Mac DMGs require Developer ID and notarization credentials; ad-hoc CI packages are not silently published as stable releases.

## [1.6.0] - 2026-11-10

### Добавлено
- Понятная навигация: подписанные этапы и прогресс, «Назад» слева, основное действие справа, явные названия сценариев и текстовая кнопка настроек.
- Отдельные меню фильтров и сортировки вместо переключения по кругу. Кнопка «Выбрать видимые» действует только на текущий фильтр и поисковую выдачу.
- Полное переименование в Perenos: solution, проекты, пространства имён, ресурсы, установщик, логи и пути данных.
- Автоматическая миграция настроек, зашифрованной сессии, записей доверия iPhone и библиотеки. Существующие файлы не перезаписываются, пользовательская папка загрузок не перемещается.

### Изменено
- Встроенный ipatool обновлён до `2.8.0+e0e2908`: официальный v2.8.0 и пять последующих upstream-коммитов с улучшением входа и параллельным скачиванием больших IPA.
- Коммит и SHA-256 архива закреплены; `go generate ./...` и `go test ./...` прошли. История из 206 покупок, получение версий и реальное скачивание VK Музыки 8.30.1 проверены без установки на устройство.

### Проверено
- 143 автоматических теста, Release-сборки x64 и ARM64, полный демонстрационный сценарий на русском и английском в светлой и тёмной темах, браузерные проверки пяти размеров экрана и режима без JavaScript.
- Перенос установки проверен Inno Setup на изолированных папках: прежняя папка переименовывается, существующая новая не перезаписывается. Реальная установка и данные пользователя не затрагиваются.

### Added
- Clear navigation with labeled steps, progress, Back on the left, the primary action on the right, task-based flow names and a labeled Settings button.
- Explicit filter and sort menus instead of cycling. Select Visible applies only to the current filter and search results.
- Complete Perenos renaming across the solution, projects, namespaces, resources, installer, logs and data paths.
- Automatic migration of settings, encrypted sessions, iPhone pair records and the app library. Existing files are preserved, and custom download folders are not moved.

### Changed
- Updated bundled ipatool to `2.8.0+e0e2908`: the official v2.8.0 plus five verified upstream commits improving sign-in and parallel downloads of large IPA files.
- Pinned the commit and archive SHA-256; `go generate ./...` and `go test ./...` pass. Verified 206 purchases, version lookup and a real VK Music 8.30.1 download without installing it on a device.

### Verification
- 143 automated tests, x64 and ARM64 Release builds, the complete demo in Russian and English, light and dark themes, browser checks at five viewport sizes and with JavaScript disabled.
- Inno Setup migration checks on isolated folders: the previous installation is renamed, while an existing new installation is preserved. The real installation and user data are not touched.

## [1.5.0] - 2026-11-08

### Добавлено
- **Все покупки аккаунта** в сценарии «Обновить и восстановить», а не только приложения, отсутствующие в российской витрине. Ничего не выбирается автоматически.
- Фильтры всех покупок, недоступных в РФ приложений и российских сервисов. Поиск учитывает название из истории, семейство сервиса и альтернативное имя. «Выбрать все» действует только в пределах текущего фильтра и поискового запроса.
- Встроенный каталог из 459 приложений, не найденных в российской витрине на дату проверки, включая 243 записи известных российских экосистем. Кандидаты из каталога помечены отдельно; Apple проверяет лицензию при скачивании.
- Последние известные `externalVersionId` из публичной витрины для точного скачивания версий. Проверка IPA учитывает `iTunesMetadata.itemId`, а операции различают приложения по числовому App Store ID.

### Исправлено
- Встроенный ipatool обновлён до проверенного upstream-коммита `72c47d5`: актуальный `User-Agent: Configurator/2.21` восстанавливает получение истории покупок вместо ошибки `DAAP 401`. Источник, Go toolchain и SHA-256 архива закреплены.
- Исправлен вызов удаления приложения через `installation_proxy`: bundle ID передаётся в обязательном поле `ApplicationIdentifier`.
- Пустой ответ истории больше не скрывает кандидатов из каталога. Ошибка истории по-прежнему не подменяется списком установленных приложений.

### Документация и сайт
- Переработаны русский и английский README: три сценария, новая обложка, понятная инструкция восстановления, требования к IPA и ограничения работы без Apple Account.
- Добавлены новые кадры реального интерфейса 1.5.0 в деморежиме и обложка 1200×630 для ссылок.
- Обновлены заголовок, описание, Open Graph, `SoftwareApplication` и `FAQPage`, canonical URL, sitemap и актуальные ссылки на релиз. Описание и темы репозитория GitHub приведены в соответствие с возможностями проекта.

### Проверено
- 139 автоматических тестов, Release-сборка и полный демонстрационный сценарий восстановления.
- На iPhone 17 с iOS 27.2 получены 206 покупок аккаунта. Установлены Авито, VK, VK Видео, Почта Mail.ru и «Цифровой сейф» Газпромбанка. Сбер уже был актуален. Последняя очередь обновлений: 95 установлено, 18 уже актуальны, одно устройство не ответило вовремя.
- Установка подтверждена, но первый запуск и работа приложений вообще без Apple Account на устройстве не проверены. Полная совместимость со всеми моделями iPhone, версиями iOS и приложениями не гарантируется.

### Added
- **All account purchases** in Update & Restore, not just apps missing from the Russian storefront. Nothing is selected automatically.
- Filters for all purchases, apps unavailable in Russia and Russian services. Search includes history names, service families and aliases. Select All is limited to the active filter and search.
- An embedded catalog of 459 apps absent from the Russian storefront at the recorded check date, including 243 known Russian ecosystem entries. Catalog candidates are clearly marked; Apple verifies their licenses when downloading.
- Exact downloads using known public `externalVersionId` values. IPA validation reads `iTunesMetadata.itemId`, and operations distinguish apps by numeric App Store ID.

### Fixed
- Updated bundled ipatool to verified upstream commit `72c47d5`, whose current `Configurator/2.21` user agent restores purchase-history access instead of `DAAP 401`. The source, Go toolchain and archive SHA-256 are pinned.
- Corrected app removal through `installation_proxy` by passing the bundle ID in the required `ApplicationIdentifier` field.
- Empty purchase history no longer hides catalog candidates. History failures still never fall back to installed apps as a substitute.

### Documentation and website
- Redesigned Russian and English READMEs with three workflows, new covers, restoration instructions, IPA requirements and honest Apple Account limitations.
- Added real Perenos 1.5.0 demo screenshots and a 1200×630 social card.
- Updated the title, description, Open Graph metadata, `SoftwareApplication` and `FAQPage` structured data, canonical URL, sitemap and release links. Updated GitHub repository topics and description.

### Verification and known limitations
- 139 automated tests, a Release build and the complete restoration demo pass.
- On an iPhone 17 running iOS 27.2, retrieved 206 account purchases and installed Avito, VK, VK Video, Mail.ru Mail and Gazprombank's Digital Safe. Sber was already current. The latest queue installed 95 updates, found 18 apps current and encountered one device-response timeout.
- Installation is confirmed, but first launch and operation without any Apple Account on the device have not been verified. Compatibility with every iPhone, iOS version and app is not guaranteed.

[1.9.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.9.0
[1.8.1]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.8.1
[1.8.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.8.0
[1.7.2]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.7.2
[1.7.1]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.7.1
[1.7.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.7.0
[1.6.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.6.0
[1.5.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.5.0

## [1.4.0] - 2026-11-08

### Добавлено
- Новый сценарий **«Обновить и восстановить»** для одного iPhone: вход в аккаунт покупателя, чтение всех страниц истории покупок iPhone и проверка текущей российской витрины.
- В список попадают приложения, недоступные в российском App Store: установленные можно обновить, а отсутствующие на устройстве — установить заново, если Apple ещё выдаёт их аккаунту. Используются последние доступные версии; новые приложения не приобретаются.
- При смене аккаунта история загружается заново. Неполный или противоречивый ответ истории не выдаётся за полный список.

### Исправлено
- Увеличен до 10 минут тайм-аут ответа `installation_proxy`: большие официальные IPA больше не прерываются преждевременно во время установки на iPhone.
- Тайм-аут установки теперь отображается как ошибка установки, а не как неизвестный сбой.

### Проверено
- 132 автоматических теста, Release-сборка и полный демонстрационный сценарий восстановления.
- На iPhone 16 Pro с iOS 27.2 успешно установлены 19 из 20 последних версий приложений, недоступных в российской витрине. Red Shield VPN не обновлён: iPhone не ответил на установку за 10 минут.

### Известное ограничение
- На тестовой учётной записи Apple отклоняет запрос полной истории с `DAAP 401`. В этом случае Perenos показывает ошибку и не подменяет историю списком установленных приложений. Восстановление таких покупок, удалённых с устройства, требует дальнейшей работы.

### Added
- New **Update & Restore** flow for one iPhone: purchaser sign-in, complete paged iPhone purchase history and a check against the current Russian storefront.
- Updates installed apps or reinstalls owned apps missing from the device when Apple still supplies them, always using the latest available versions and never acquiring new apps.
- Reloads history after account changes and rejects incomplete or inconsistent purchase-history responses.

### Fixed
- Increases the `installation_proxy` response timeout to ten minutes so large official IPA packages can finish installing.
- Reports installation timeouts as installation failures instead of unknown errors.

### Verification and known limitations
- 132 automated tests, a Release build and the complete restoration demo pass.
- On an iPhone 16 Pro running iOS 27.2, 19 of 20 unavailable apps were installed at their latest versions. Red Shield VPN remained unchanged because the iPhone did not answer within ten minutes.
- Apple rejected the test account's complete purchase-history request with `DAAP 401`. Perenos reports this without substituting installed apps for account history; restoring purchases removed from that device remains unresolved.

[1.4.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.4.0

## [1.3.1] - 2026-11-08

### Исправлено
- Обновлён встроенный ipatool до upstream-коммита `001d8898`: восстановлены вход в Apple Account и скачивание приложений из App Store, включая повторное скачивание снятых с публикации приложений, если Apple выдаёт их аккаунту.
- Исправленная версия собирается из проверенного снапшота исходников ipatool с закреплёнными коммитом, toolchain Go и SHA-256.

### Важно
- При первом входе ipatool однократно загружает и кэширует компоненты Apple для локальной проверки подлинности (около 200 МБ на диске). Это может занять несколько минут.

### Fixed
- Updated bundled ipatool to upstream commit `001d8898`, restoring Apple Account sign-in and App Store downloads, including redownloads of delisted apps when Apple still grants the account access.
- The fixed version is built from a checksum-verified source snapshot with a pinned commit, Go toolchain and SHA-256.

### Note
- On first sign-in, ipatool downloads and caches Apple components for local authentication (approximately 200 MB on disk). This can take several minutes.

[1.3.1]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.3.1

## [1.3.0] - 2026-11-06

### Добавлено
- На подключённом iPhone автоматически находятся приложения текущего Apple Account, которых сейчас нет в российском App Store. Они отмечаются в общем списке, а фильтр «Только недоступные» показывает их отдельно.
- Проверка повторяется после смены аккаунта. Публичному каталогу Apple передаются только числовые ID приложений, без Apple ID и учётных данных.
- Приложения можно сортировать по имени или размеру; поиск также находит аккаунт покупателя.

### Исправлено
- Поздние ответы отменённой загрузки, повторного переноса или сброса больше не изменяют новый список и текущий прогресс.
- Недопустимые символы в версиях и именах приложений больше не создают ошибки путей; заблокированный временный файл после успешной установки не помечает её как неудачную.

### Added
- Automatically finds installed apps owned by the current Apple Account but currently absent from the Russian App Store, marks them and offers an unavailable-only filter.
- Rechecks after account changes and sends only numeric app IDs to Apple's public catalog, never account credentials.
- Adds name/size sorting and purchaser-account search.

### Fixed
- Prevents stale results from canceled loads, retried transfers or resets from changing a newer list or transfer run.
- Sanitizes app names and versions used in paths and no longer reports a successful install as failed when a temporary file is locked.

[1.3.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.3.0

## [1.2.0] - 2026-11-03

### Имя «Перенос»
- Версия 1.2.0 представила текущее название «Перенос» (Perenos). Репозиторий: `kr0nsch/perenos-ios`.
- Обновлены название в интерфейсе, установщик, ярлыки и имена файлов релиза. Запуск программы — через `Perenos.exe`.
- Установщик обновляет прежнюю установку. Настройки, библиотека приложений и зашифрованная сессия Apple Account используют прежние папки и остаются совместимыми.
- Новый README: обложка для светлой и тёмной темы, два сценария переноса, галерея, быстрый старт и ответы на вопросы. Основной язык — русский.

### Changed
- Introduced the Perenos name and moved the repository to `perenos-ios`.
- Release packages now use `Perenos-<version>-setup-x64.exe` and `Perenos-<version>-portable-x64.zip`.
- Preserved the installer identity, existing data folders and encrypted account keys for upgrades.
- Redesigned the Russian and English READMEs with editable SVG covers and theme-aware media.

[1.2.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.2.0

## [1.1.1] - 2026-11-01

### Что исправлено
- Кнопка «Остановить» работает уже во время подготовки приложений; незавершённые приложения можно повторить.
- При ошибке выхода из Apple Account программа показывает сообщение и позволяет повторить выход, сохраняя текущий статус аккаунта.
- Повторный запуск больше не зависает, если первая копия приложения закрылась или не отвечает.
- После смены папки загрузок приложения сохраняются в выбранную папку; конфликт длинных имён файлов больше не вызывает зависание.

### Fixed
- Stop now cancels preparation as well as the transfer, keeping unfinished apps available for retry.
- Failed App Store sign-out now keeps the account visible and shows a localized error instead of reporting success.
- Forwarding a second launch now has a bounded wait and safely releases its event handle, including when the running app exits or stops responding.
- Saving apps after changing the downloads folder now writes to the selected folder instead of reusing a cached file from the previous library.
- Saving an app with a long name no longer hangs when its filename collides with a different saved app; both packages are preserved with distinct names.

### Changed
- Added automated view-model regression tests to CI and release builds.
- The Russian main README and the separate English README have a shorter quick start and clearer requirements and transfer limits.
- Added forms for compatibility reports and feature requests, plus contributor development priorities.

[1.1.1]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.1.1

## [1.1.0] - 2026-10-27

### Added
- A start screen with two choices: **Transfer Now** (both iPhones connected, as before) and **Transfer Later**.
- **Transfer Later** works in two steps that can be weeks apart:
  - **Save Apps** downloads the apps from the old iPhone to this PC (the downloads folder).
  - **Install on New iPhone** installs saved apps over USB later, without signing in to the App Store on the PC.
- Saved apps are listed with their icons and home-screen names, including `.ipa` files kept by 1.0 or copied into the folder.
  - For each app, Perenos picks the newest saved version that the new iPhone can run.
  - Apps the iPhone can't run (iOS too old, iPad only) are listed separately with the reason.
  - Apps already on the iPhone are marked and left unticked; older installed versions are updated.
- Saved files get readable names such as `Telegram 12.1.ipa`, and different versions of an app are kept side by side.
- Icons read from an iPhone are cached, so saved apps keep them after the phone is unplugged.

### Changed
- Perenos opens on the start screen. Back from the first step and Done return to it.

[1.1.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.1.0

## [1.0.0] - 2026-10-26

First release of the Windows app.

### Added
- New WinUI 3 app with a four-step flow: connect the source iPhone, choose apps, connect the target iPhone, install.
- Apple-style design with light and dark mode; English and Russian. Respects Windows high-contrast themes and the "Animation effects" setting.
- Built-in USB support for iPhones (no Python or extra tools): detection, the "Trust This Computer" prompt, reading installed apps with their icons, and installing with progress.
- App Store sign-in with two-factor authentication, using the bundled open-source ipatool.
- Downloads run while the previous app installs; per-app progress and clear reasons when an app can't be installed; retry for failed apps.
- Options to install the latest version or the same version as the source iPhone, to get free apps not yet owned, and to keep downloaded `.ipa` files.
- Installer (per-user, no administrator rights) and portable ZIP for x64.
- Diagnostic logs, single-instance window, keeps the PC awake during installation.

### Changed
- The original Python/Tkinter prototype moved to `legacy/python`.

[1.0.0]: https://github.com/kr0nsch/perenos-ios/releases/tag/v1.0.0
