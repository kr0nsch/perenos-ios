<p align="center"><img src="assets/logo.png" width="72" alt="Логотип «Переноса»"></p>
<h1 align="center">Перенос: восстановление приложений, которых больше нет в App Store</h1>
<p align="center">Если приложение исчезло из российского App Store, «Перенос» может установить его на iPhone без старого телефона. Нужно, чтобы вы раньше скачивали его с того же Apple Account и Apple всё ещё разрешала загрузку этому аккаунту. Программа также переносит приложения между iPhone и сохраняет IPA.</p>
<p align="center"><b>Windows x64 · Linux x64 и ARM64 · macOS 15+ (тестовые сборки)</b><br>Бесплатно, без джейлбрейка. Исходный код открыт.</p>

<p align="center">
  <a href="https://github.com/kr0nsch/perenos-ios/releases/latest"><b>Скачать «Перенос»</b></a> ·
  <a href="https://kr0nsch.github.io/perenos-ios/restore/"><b>Как восстановить приложение</b></a> ·
  <a href="docs/GUIDE.md"><b>Инструкция на GitHub</b></a> ·
  <a href="https://kr0nsch.github.io/perenos-ios/"><b>Сайт проекта</b></a> ·
  <a href="https://www.donationalerts.com/r/kr0nsch"><b>Поддержать проект</b></a> ·
  <a href="README.en.md">English</a>
</p>

[Перенести приложения на новый iPhone](https://kr0nsch.github.io/perenos-ios/guide/#transfer) · [Сохранить или установить свой IPA](https://kr0nsch.github.io/perenos-ios/ipa/)

<p align="center">
  <a href="https://github.com/kr0nsch/perenos-ios/releases/latest"><img src="https://img.shields.io/github/v/release/kr0nsch/perenos-ios?label=%D0%92%D0%B5%D1%80%D1%81%D0%B8%D1%8F" alt="Последний релиз"></a>
  <a href="https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml"><img src="https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml/badge.svg" alt="Сборка и тесты"></a>
  <img src="https://img.shields.io/badge/Windows%2010%2B%20%C2%B7%20Linux%20%C2%B7%20macOS%2015%2B-Avalonia-7053d9" alt="Windows 10+, Linux, macOS 15+, Avalonia">
  <a href="LICENSE"><img src="https://img.shields.io/badge/MIT-open%20source-27765e" alt="Открытый код по лицензии MIT"></a>
  <a href="https://www.donationalerts.com/r/kr0nsch"><img src="https://img.shields.io/badge/%D0%9F%D0%BE%D0%B4%D0%B4%D0%B5%D1%80%D0%B6%D0%B0%D1%82%D1%8C-DonationAlerts-1a56ff" alt="Поддержать проект добровольным донатом"></a>
</p>

<p align="center"><img src="docs/media/build-6/demo-ru-light.gif" alt="«Перенос»: выбор и установка приложений на новый iPhone, запись окна программы" width="810"></p>
<p align="center"><sub>Перенос приложений в деморежиме 1.12.0, сборка 6. Устройства и аккаунт вымышленные. <a href="docs/media/build-6/full-ru-light.mp4">Полное видео</a>.</sub></p>

## Что можно восстановить

Если приложение пропало из российского App Store, проверьте его в разделе «Восстановление». Нужен **тот же Apple Account**, с которого вы его скачивали. Даже бесплатное приложение должно быть в покупках, а Apple должна по-прежнему выдавать пакет этому аккаунту.

У одного сервиса бывает несколько приложений с разными App Store ID. Например, покупка старого приложения банка не даёт прав на его переиздание. А если банк отключил старую версию, повторная установка не вернёт ей поддержку.

| Параметр | Значение |
|---|---|
| Назначение | Восстановление ранее загруженных приложений, которых больше нет в российском App Store; перенос приложений между iPhone; библиотека IPA |
| Платформы | Windows 10 (2004+) и Windows 11 (x64) · Linux x64 и ARM64 (`.deb` и `.tar.gz`) · тестовые сборки macOS 15+ для Apple Silicon и Intel |
| Цена | Бесплатно, без рекламы и подписок |
| Лицензия | [MIT](LICENSE), открытый исходный код |
| Языки интерфейса | Русский и английский |
| Актуальная версия | [1.12.0](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.12.0) · [сборка 6 от 28 декабря 2026](https://github.com/kr0nsch/perenos-ios/blob/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d/CHANGELOG.md) |
| Инструкция | [На сайте (удобно читать)](https://kr0nsch.github.io/perenos-ios/guide/) · [На GitHub (docs/GUIDE.md)](docs/GUIDE.md) |
| Разработчик | [kr0nsch](https://github.com/kr0nsch) |
| Сайт | [kr0nsch.github.io/perenos-ios](https://kr0nsch.github.io/perenos-ios/) |

## Как выглядит программа

Windows x64, версия **1.12.0, сборка 6**. Все кадры сняты в деморежиме с вымышленными устройствами и аккаунтом. [Найти приложение в каталоге и скопировать App Store ID](https://kr0nsch.github.io/perenos-ios/#real).

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/build-6/ru-dark/apps.png">
    <img src="docs/screenshots/build-6/ru-light/apps.png" alt="Список приложений на старом iPhone. Выбраны Авито, Альфа-Банк и ВКонтакте." width="760">
  </picture>
</p>

<details>
<summary><b>Как найти приложение, если оно сменило название</b></summary>

По запросу **ВК** программа находит ВКонтакте и «Вкусняшку». Нажмите **«Только этот сервис»**, чтобы скрыть другие приложения того же разработчика. Попробуйте также **Сбер** и **СБОЛ**, **Альфа-Банк** и **Альфото**, **Тинькофф** и **Т-Банк**.

<p align="center">
  <img src="docs/screenshots/build-6/ru-light/search-vk-filter.png" alt="ВКонтакте и «Вкусняшка» после включения фильтра" width="720">
</p>
<p align="center">
  <img src="docs/screenshots/build-6/ru-dark/search-sber.png" alt="Поиск по переизданиям СберБанк Онлайн в тёмной теме" width="720">
</p>

</details>

## Скачать и начать

### 1. Установите «Перенос»

**Уже установлена 1.12.0?** Обновитесь вручную. Закройте «Перенос», установите пакет для своего компьютера и проверьте номер сборки **6** в разделе **«Настройки» → «О программе»**.

| Компьютер | Скачать сборку 6 |
| --- | --- |
| Windows 10 (2004+) и 11 · x64 | [**Установщик (.exe)**](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-setup-x64.exe) · [Без установки (.zip)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-portable-x64.zip) |
| Linux · x64 | [Ubuntu / Debian / Mint (.deb)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-linux-x64.deb) · [Архив (.tar.gz)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-linux-x64.tar.gz) |
| Linux · ARM64 | [Ubuntu / Debian / Mint (.deb)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-linux-arm64.deb) · [Архив (.tar.gz)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-linux-arm64.tar.gz) |
| macOS 15+ · тестовые сборки | [Apple Silicon (.dmg)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-macos-arm64-test.dmg) · [Intel (.dmg)](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/Perenos-1.12.0-build.6-macos-x64-test.dmg) |

[SHA-256 всех восьми пакетов](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS-build.6-all.txt) · [Исходники сборки 6](https://github.com/kr0nsch/perenos-ios/tree/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d) · [Все файлы релиза](https://github.com/kr0nsch/perenos-ios/releases/tag/v1.12.0)

- **Windows.** Запустите установщик поверх предыдущей версии. Для подключения iPhone установите [«Устройства Apple»](https://apps.microsoft.com/detail/9NP83LWLPZ9K) или iTunes.
- **Linux.** Выполните `uname -m`. Для `x86_64` выберите x64, для `aarch64` — ARM64. Для подключения iPhone нужна служба `usbmuxd`. В Ubuntu, Debian или Mint откройте терминал в папке загрузки и выполните `sudo apt install ./Perenos-1.12.0-build.6-linux-x64.deb usbmuxd`. Для ARM64 замените `x64` в имени файла на `arm64`.
- **ZIP для Windows и tar.gz для Linux.** Распакуйте архив в новую папку. При обновлении скопируйте прежнюю папку `Data` рядом с `Perenos.exe` или `./Perenos`. Сохраните исходную папку, пока не проверите результат.
- **macOS.** Откройте DMG и перетащите «Перенос» в «Программы». Оба образа тестовые, с подписью ad-hoc без Developer ID и нотаризации Apple. Gatekeeper может предупредить о неизвестном разработчике. Первый запуск на физическом Mac и работа с iPhone на macOS пока не подтверждены. [Сборка из исходников](#сборка-из-исходников).

### 2. Подключите iPhone

Подключите телефон USB-кабелем, разблокируйте его и нажмите **«Доверять»**. Старый и новый iPhone можно подключать вместе или по очереди. На Mac разрешите подключение в Finder.

### 3. Выберите задачу

| Сценарий | Что сделать |
|---|---|
| **Новый iPhone** | Отметьте приложения на старом телефоне и установите только нужные на новый. |
| **Восстановление** | Найдите приложения, удалённые из российского App Store, и установите версии, которые Apple выдаёт вашему аккаунту. |
| **Библиотека** | Сохраните оригинальные IPA на компьютере и установите их позже. |

Для скачивания войдите в Apple Account на компьютере. При переносе опция **«Получать бесплатные приложения»** позволяет запросить у Apple новую лицензию, если бесплатное приложение доступно вашему аккаунту. В режиме восстановления новые лицензии не запрашиваются.

<p align="center"><img src="docs/media/build-6/restore-ru-light.gif" alt="Восстановление покупок App Store, недоступных в РФ, в программе «Перенос»" width="810"></p>
<p align="center"><sub>Восстановление в деморежиме 1.12.0, сборка 6. Устройства и аккаунт вымышленные.</sub></p>

## Как восстановить VK Музыку, Авито и другие покупки App Store

1. Откройте **«Восстановление»** и войдите в Apple Account покупателя на компьютере.
2. Дождитесь проверки. В списке восстановления отображаются только приложения, недоступные в российской витрине App Store.
3. Найдите нужное приложение по названию, ссылке App Store, числовому ID или идентификатору пакета.
4. Выберите приложения. Для установки нажмите **«Проверить выбор» → «Установить»**. Чтобы сохранить файлы на компьютере, нажмите **«Сохранить IPA»**, проверьте папку и подтвердите сохранение.

Отметка **«Из каталога»** указывает на возможный вариант приложения. Apple проверит право на загрузку при скачивании. Если история покупок временно недоступна, рядом с «Покупками» появится прочерк. Можно открыть каталог и повторить запрос клавишей **F5**. После смены региона история может быть неполной, а Apple может прекратить выдачу приложения или конкретной версии.

[Каталог](https://kr0nsch.github.io/perenos-ios/catalog/russian-app-catalog.json) содержит сведения о приложениях, а не файлы IPA. GitHub Actions проверяет российскую витрину по расписанию каждые 30 минут и при изменении исходного списка. Программа использует загруженную копию до 24 часов. Если обновить её не удалось, доступны локальные данные или встроенный снимок. Для проверки покупок и загрузки IPA нужен интернет.

[Что изменилось в версии 1.12.0 и предыдущих выпусках](CHANGELOG.md)

## Библиотека IPA: сохранить приложения и установить позже

Выберите **«Библиотека на компьютере» → «Добавить приложения с iPhone»**, чтобы сохранить приложения на компьютер. Позже откройте **«Установить из библиотеки на iPhone»**. В настройках можно выбрать папку и добавить собственные `.ipa` из доверенных источников **с действующей лицензией и подписью**.

«Перенос» читает метаданные, показывает версию и размер, проверяет совместимость с iOS. Установка сохранённого IPA не требует повторного входа на компьютере, но **iOS всё равно может запросить Apple Account покупателя при первом запуске или обновлении**.

## Что «Перенос» делает и чего не делает

| «Перенос» делает | «Перенос» не делает |
|---|---|
| Скачивает доступные аккаунту оригинальные пакеты Apple | Не скачивает бесплатно чужие или ранее не приобретённые платные приложения |
| Переносит и обновляет приложения, устанавливает IPA | Не обходит лицензии, FairPlay или региональные ограничения Apple |
| Работает локально по USB или Wi-Fi, без джейлбрейка | Не переносит переписку, документы и настройки приложений |
| Проверяет версии и совместимость пакетов | Не гарантирует запуск любого IPA или восстановление любой покупки |

Данные приложений восстанавливайте через iCloud, резервную копию или синхронизацию внутри приложения.

## Частые вопросы

### Как перенести приложения на новый iPhone без iCloud?

Подключите старый и новый iPhone к компьютеру по USB, откройте «Перенос» и отметьте нужные приложения. Программа скачает оригинальные пакеты с серверов Apple и установит их на новый iPhone. Переписки, фото и данные приложений переносятся отдельно — через iCloud, резервную копию или синхронизацию самого приложения.

### Можно ли установить приложения, удалённые из российского App Store?

Да, если Apple ещё выдаёт эти приложения вашему Apple Account. Восстановление показывает покупки и кандидатов из каталога, недоступные в российской витрине App Store. «Перенос» скачивает оригинальные пакеты с серверов Apple, где проверяется лицензия.

### Нужно ли менять регион Apple ID или аккаунт на iPhone?

Нет. Вход в Apple Account покупателя выполняется только на компьютере, в программе «Перенос». Аккаунт, регион и настройки iPhone не меняются.

### Нужен ли джейлбрейк для установки IPA?

Нет. «Перенос» работает с обычным iPhone по USB, не взламывает iOS и не обходит FairPlay. IPA устанавливаются как обычные покупки Apple Account; при первом запуске iOS может запросить аккаунт покупателя.

### Можно ли скачать IPA и установить приложение позже?

Да. Режим «Библиотека» сохраняет оригинальные IPA на компьютер с метаданными, версией и проверкой совместимости с iOS. Позже выберите «Установить из библиотеки на iPhone». Повторный вход на компьютере не требуется.

### «Перенос» бесплатный?

Да. Исходный код открыт по лицензии [MIT](LICENSE). В программе нет рекламы, подписок и скрытой телеметрии.

### Работает ли «Перенос» на macOS?

Для macOS 15+ есть только тестовые сборки под Apple Silicon и Intel. Они не прошли нотаризацию Apple. Работа с реальным iPhone на Mac пока не подтверждена.

### Можно ли выбрать старую версию приложения?

Нажмите «Версия» в строке приложения. В списке до 30 последних сборок, от новых к старым. Для каждой виден идентификатор, а номер версии и минимальная iOS появляются, если Apple вернула эти данные. Наличие сборки в списке не гарантирует, что Apple разрешит её скачать.

### Что если загрузка прервалась или компьютер перезагрузился?

Откройте библиотеку и нажмите «Продолжить загрузки». Если в журнале указан идентификатор сборки, загрузка продолжается с сохранённых данных. Запрос последней версии без идентификатора запускается заново, поскольку Apple могла сменить сборку.

### Работает ли «Перенос» по Wi-Fi без кабеля?

iPhone с включённой синхронизацией по Wi-Fi обнаруживается наряду с USB-подключением. Первоначальное доверие компьютеру и разблокировка устройства всё равно требуются; для больших пакетов USB надёжнее.

### Можно ли использовать несколько Apple Account?

Да. «Перенос» хранит несколько Apple Account в изолированных сессиях и позволяет быстро переключаться между ними в настройках, не выходя из программы.

### Чем «Перенос» отличается от iMazing?

«Перенос» — бесплатная открытая программа, сфокусированная на переносе приложений между iPhone, восстановлении покупок, удалённых из российского App Store, и библиотеке IPA. Управление файлами, фотографиями и резервными копиями устройства в неё не входит.

### На старом iPhone была иконка сайта. Как вернуть её?

Если иконку добавили из Safari, в покупках App Store её не будет. На новом iPhone откройте официальный сайт в Safari и выберите «Поделиться» → «На экран „Домой“». [Инструкция Apple](https://support.apple.com/ru-ru/guide/iphone/iphea86e5236/27/ios/27)

### Приложение установилось, но пишет, что версия больше не поддерживается. Что делать?

«Перенос» может установить старую версию, но не может вернуть ей поддержку. Если сервис отключил эту версию, ищите актуальное приложение или веб-версию на официальном сайте сервиса.

## Проверить самостоятельно

| Что можно проверить | Где посмотреть |
|---|---|
| Исходный код и лицензия | [Репозиторий](https://github.com/kr0nsch/perenos-ios) и [MIT](LICENSE) |
| Автотесты и сборка | [250+ .NET-тестов и сборки для Windows, Linux и macOS](https://github.com/kr0nsch/perenos-ios/actions/workflows/ci.yml) · [Тесты каталога и проверка сайта](https://github.com/kr0nsch/perenos-ios/actions/workflows/pages.yml) |
| Проверка пакетов 1.12.0 | [Все платформы, сборка 6](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS-build.6-all.txt) · [Прежние пакеты](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS.txt) |
| Скриншоты и видео | [Как сняты кадры и видео сборки 6](docs/MEDIA.md) |

## Приватность и доверие

- Нет своего сервера, рекламы, подписки и скрытой телеметрии.
- Вход и скачивание выполняет открытый **ipatool**, собранный из закреплённого исходного кода с проверкой SHA-256.
- Пароль не сохраняется «Переносом». Сессия защищена **Windows DPAPI**, на macOS — зашифрованным файлом с ключом в связке ключей «Вход», на Linux — freedesktop Secret Service (`secret-tool`) с откатом на файл с правами `0600`.
- Первый вход может занять несколько минут: ipatool подготавливает компоненты Apple для локальной проверки подлинности.
- При автообновлении «Перенос» сверяет SHA-256 пакета с `SHA256SUMS.txt` из релиза. Пакеты `.deb` и тестовые `-test.dmg` открываются для ручной установки. Автообновление можно отключить в настройках.
- IPA может содержать почту покупателя — **не публикуйте свои IPA**.

Для сборки 6 скачайте [`SHA256SUMS-build.6-all.txt`](https://github.com/kr0nsch/perenos-ios/releases/download/v1.12.0/SHA256SUMS-build.6-all.txt). Откройте терминал в папке загрузки, подставьте имя своего файла и сравните результат со строкой для него. Если суммы различаются, не запускайте файл.

| Система | Пример проверки SHA-256 |
| --- | --- |
| Windows, PowerShell | `Get-FileHash .\Perenos-1.12.0-build.6-setup-x64.exe -Algorithm SHA256` |
| Linux | `sha256sum Perenos-1.12.0-build.6-linux-x64.deb` |
| macOS | `shasum -a 256 Perenos-1.12.0-build.6-macos-arm64-test.dmg` |

[GitHub Actions](https://github.com/kr0nsch/perenos-ios/actions/runs/52261002364) выпустил аттестации Sigstore для четырёх пакетов Linux и двух тестовых DMG. Они подтверждают происхождение сборки. Файлы Windows собраны локально без Authenticode и аттестаций Sigstore. [Как проверить происхождение файла и найти суммы предыдущих пакетов](SECURITY.md).

<a id="сборка-из-исходников"></a>
<details>
<summary><b>Для разработчиков: сборка, тесты и архитектура</b></summary>

### Сборка из исходников

**Для сборки 6 версии 1.12.0 на всех платформах** используйте [коммит `5f7c3e1`](https://github.com/kr0nsch/perenos-ios/tree/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d) и [инструкции для этой сборки](https://github.com/kr0nsch/perenos-ios/blob/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d/CONTRIBUTING.md). Версия файлов Windows — `1.12.0.6`. Тег `v1.12.0` указывает на первоначальный выпуск. См. [интерфейс и сценарии проверки](docs/DESIGN.md).

Откройте корень репозитория. Для всех платформ нужны Git, **.NET 10 SDK** и **Go 1.26.12**. Скрипты проверяют точную версию Go. Для Windows нужен PowerShell 7, для установщика ещё и Inno Setup 6.

```powershell
git clone --branch release/1.12.0-build.6 https://github.com/kr0nsch/perenos-ios.git
cd perenos-ios
./build/Get-Ipatool.ps1
dotnet run --project src/Perenos -- --demo
```

Поддержка Linux появилась после тега `v1.12.0`. Для Linux x64 и ARM64 нужны Python 3, `gcc`, `curl`, `tar`, `gzip`, `sha256sum` и `dpkg-deb`. Для подключения iPhone установите `usbmuxd`. Для ARM64 замените `linux-x64` на `linux-arm64`.

```bash
bash build/get-ipatool.sh linux-x64
dotnet run --project src/Perenos -- --demo
bash build/build-linux.sh
```

На macOS 15+ дополнительно нужны Xcode Command Line Tools и PowerShell 7. Движок собирается с нативным CGO; macOS ipatool не собирается из Windows.

```bash
pwsh build/Get-Ipatool.ps1 -RuntimeIdentifier osx-arm64
dotnet run --project src/Perenos -- --demo
bash build/build-macos.sh
```

Для Intel замените `osx-arm64` на `osx-x64`. Без `MACOS_SIGN_IDENTITY` создаётся ad-hoc пакет для разработки. Для публичного распространения задайте Developer ID и `MACOS_NOTARY_PROFILE`, чтобы включить нотаризацию.

### Проверки

Начиная со сборки 1 тесты связки ключей macOS используют отдельное имя службы. При проверке старого тега `v1.12.0` запускайте тесты в отдельной учётной записи macOS, чтобы сохранить ключ действующей сессии. Для сайта нужны Node.js 24, Python 3.12+ и браузер. [Подготовка окружения](CONTRIBUTING.md).

```bash
dotnet test Perenos.sln
npm ci
npm run test:site
```

Есть тесты Core, ViewModel/Platform и headless-тесты Avalonia. `build/Demo-Check.ps1` дополнительно проверяет Windows UI через UI Automation, включая компактную раскладку. Демо использует отдельные временные данные, а не ваши настройки и аккаунт.

**Демосценарии не заменяют проверку настоящего USB и Apple Account.** Для кроссплатформенной версии нужна отдельная проверка USB на Windows и macOS, а первый запуск подписанного DMG — на чистой учётной записи Mac. См. [план развития](docs/DEVELOPMENT.md).

Проект разделён на `Perenos.Core` (USB, Apple и IPA), `Perenos.Presentation` (общие MVVM, локализация и демо) и `Perenos` (Avalonia-интерфейс).

</details>

## Статистика

[![Скачивания последнего релиза](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/latest/total?label=%D0%A1%D0%BA%D0%B0%D1%87%D0%B8%D0%B2%D0%B0%D0%BD%D0%B8%D1%8F%20%D0%BF%D0%BE%D1%81%D0%BB%D0%B5%D0%B4%D0%BD%D0%B5%D0%B3%D0%BE%20%D1%80%D0%B5%D0%BB%D0%B8%D0%B7%D0%B0)](https://github.com/kr0nsch/perenos-ios/releases/latest)
[![Всего скачиваний](https://img.shields.io/github/downloads/kr0nsch/perenos-ios/total?label=%D0%92%D1%81%D0%B5%D0%B3%D0%BE%20%D1%81%D0%BA%D0%B0%D1%87%D0%B8%D0%B2%D0%B0%D0%BD%D0%B8%D0%B9)](https://github.com/kr0nsch/perenos-ios/releases)

### Звёзды репозитория

[![Звёзды репозитория](https://img.shields.io/github/stars/kr0nsch/perenos-ios?style=social)](https://github.com/kr0nsch/perenos-ios)

[![График звёзд репозитория](https://api.star-history.com/svg?repos=kr0nsch/perenos-ios&type=Date)](https://star-history.com/#kr0nsch/perenos-ios&Date)

## Помощь и участие

Если «Перенос» вам пригодился, поделитесь [ссылкой на проект](https://github.com/kr0nsch/perenos-ios) с тем, кому он может помочь, или поставьте звезду на GitHub. Спасибо!

Программа бесплатна. [Поддержать разработку через DonationAlerts](https://www.donationalerts.com/r/kr0nsch) можно по желанию. Имена и суммы на сайте проекта не публикуются.

[Инструкция на сайте](https://kr0nsch.github.io/perenos-ios/guide/) · [Инструкция на GitHub](docs/GUIDE.md) · [Сообщить об ошибке](https://github.com/kr0nsch/perenos-ios/issues/new?template=bug_report.yml) · [Проверить совместимость](https://github.com/kr0nsch/perenos-ios/issues/new?template=compatibility_report.yml) · [Руководство участника](CONTRIBUTING.md) · [История изменений](CHANGELOG.md) · [English](README.en.md)

Разработчик — [kr0nsch](https://github.com/kr0nsch). Основа: [.NET 10](https://dotnet.microsoft.com/), [Avalonia](https://avaloniaui.net/), [Netimobiledevice](https://github.com/artehe/Netimobiledevice), [ipatool](https://github.com/majd/ipatool). Лицензии: [MIT](LICENSE) и [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

Независимый проект, не связанный с Apple Inc. iPhone и App Store — товарные знаки Apple Inc. Используйте программу только с приложениями, на которые у вас есть право.
