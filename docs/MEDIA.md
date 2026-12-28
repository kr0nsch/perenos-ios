# Скриншоты и демонстрации «Переноса»

В версии 1.12.1 интерфейс сохранён. Для README, [инструкции](GUIDE.md) и сайта используются записи [«Переноса» 1.12.0, сборка 6](https://github.com/kr0nsch/perenos-ios/tree/5f7c3e195e9a5f36b3f4ee002e08834cedd31b6d). Окна отрисованы самим приложением Avalonia в изолированном деморежиме. Устройства и аккаунт вымышлены. Названия приложений взяты из каталога. Наличие приложения в списке не подтверждает покупку. Доступность загрузки зависит от Apple и истории покупок владельца.

## Материалы сборки 6

- [Снимки](screenshots/build-6) распределены по четырём папкам `ru-light`, `ru-dark`, `en-light`, `en-dark`. Основное окно имеет размер 1800 × 1560 пикселей, настройки — 1200 × 1280. Дополнительные шаги для русской инструкции лежат в русских папках.
- В [медиатеке](media/build-6) есть по три GIF для каждой комбинации языка и темы. `demo` показывает перенос, `restore` — поиск и восстановление, `save` — сохранение в библиотеку. В каждом из двух видео `full-*-light.mp4` собраны все три сценария.
- PNG сохранены без дорисовки элементов интерфейса. Для GIF и MP4 последовательности состояний окна собраны в FFmpeg с паузами для чтения. Длительность демонстрации не отражает скорость установки на реальном iPhone.
- Перед публикацией проверьте, что на снимках нет личных данных, затем запустите `npm run build` и `npm run test:site`. Сборщик сопоставляет кадры с путями сайта в [site/build.py](../site/build.py).

## Правила съёмки в деморежиме

- Не входите в настоящий Apple Account и не подключайте iPhone для съёмки.
- Не помещайте в кадр пароли, настоящую почту, полные UDID, личные IPA или системные
  окна с личными данными. Не выкладывайте настройки с путями домашних папок.
- Не дорисовывайте курсор, галочки, иконки и состояние приложения. Снимайте окно заново
  после изменения интерфейса. Старые WinUI-кадры и GIF для текущего сайта не используются.
- Каждая серия снимается с одинаковым размером окна. Проверяйте текст, переполнения,
  контраст, видимую галочку, версии, иконки и отсутствие случайных меню.

## Дополнительная съёмка через UI Automation

Приведённые ниже команды используют прежние папки записи. Они позволяют повторно пройти сценарии и проверить состояние интерфейса. Для замены опубликованных материалов сверяйте имена, размеры и пути с разделом «Материалы сборки 6».

Сначала соберите Release на Windows:

```powershell
dotnet build src/Perenos/Perenos.csproj -c Release -r win-x64
```

Затем используйте [`build/Demo-Check.ps1`](../build/Demo-Check.ps1). Он запускает
`Perenos.exe --demo` по конкретному PID и закрывает только этот процесс. Каждый запуск
использует отдельную папку `%TEMP%\PerenosDemo-<PID>`: настройки, журналы, библиотека,
файлы блокировки и сессия установленного приложения не затрагиваются.

```powershell
# Главный экран
./build/Demo-Check.ps1 -Mode Start -Language ru-RU -Theme Light

# Список и видимый выбор приложения
./build/Demo-Check.ps1 -Mode Selection -Language ru-RU -Theme Dark

# Настройки, смена темы и языка без перезапуска
./build/Demo-Check.ps1 -Mode Settings -Language ru-RU -Theme Light

# Полный перенос, восстановление, сохранение и установка из библиотеки
./build/Demo-Check.ps1 -Mode Full -Language en-US -Theme Dark

# Тот же сценарий при минимальном размере окна и компактной навигации
./build/Demo-Check.ps1 -Mode Full -Language en-US -Theme Light -Width 820 -Height 640
```

По умолчанию скрипт пишет кадры прямо в `artifacts/avalonia-review`.
Для четырёх серий задайте отдельный `-OutDir` для каждой комбинации языка и темы.
Запускайте их последовательно, чтобы сценарии UI Automation не мешали друг другу.
Для нового прогона используйте пустые папки.

```powershell
foreach ($language in 'ru-RU', 'en-US') {
  foreach ($theme in 'Light', 'Dark') {
    $variant = $language.Substring(0, 2) + '-' + $theme.ToLowerInvariant()
    ./build/Demo-Check.ps1 -Mode Full -Language $language -Theme $theme `
      -OutDir "artifacts/avalonia-review/$variant"
  }
}
./build/Demo-Check.ps1 -Mode Settings -Language ru-RU -Theme Light `
  -OutDir artifacts/avalonia-review/settings
```

Проверьте размер окна, выделение, подписи и отсутствие личных данных.
После успешной проверки скопируйте только известные кадры. Команды ниже
не затронут диагностические снимки `failure-*` и не подменят кадры библиотеки
из полного прогона снимками из режима `Settings`.

```powershell
$frames = 'start', 'devices', 'apps-all', 'apps', 'target', 'install-sign-in',
  'install-options', 'installing', 'install', 'restore-all', 'restore-sorted',
  'restore', 'restore-install', 'restore-done', 'library', 'save-apps', 'save-ready', 'saved'
foreach ($language in 'ru-RU', 'en-US') {
  foreach ($theme in 'Light', 'Dark') {
    $variant = $language.Substring(0, 2) + '-' + $theme.ToLowerInvariant()
    foreach ($frame in $frames) {
      $name = "$frame-$language-$theme.png"
      Copy-Item "artifacts/avalonia-review/$variant/$name" docs/screenshots/avalonia/ -ErrorAction Stop
    }
  }
}
Copy-Item artifacts/avalonia-review/settings/settings-ru-RU-Dark.png docs/screenshots/avalonia/
```

Режим `Settings` запускается только с `-Language ru-RU`, сам включает тёмную тему
и снимает `settings-ru-RU-Dark.png`. Светлый снимок настроек для инструкции
нужно сделать отдельно в деморежиме.

## Демоданные

Два вымышленных iPhone появляются через несколько секунд. Дождитесь доверия нового телефона
и загрузки иконок. Для продолжения входа используются только вымышленные адрес, пароль и код
`123456`; ничего не отправляется Apple.

Демо запоминает установки до конца запуска. Поэтому восстановление, сохранение и установка
библиотеки влияют на следующие списки. `--demo-saved` дополнительно создаёт 11 сохранённых
файлов, один из которых несовместим с демонстрационной iOS.

## Запись окна в деморежиме

Для записи без курсора используйте [`Record-DemoWindow.ps1`](../build/Record-DemoWindow.ps1).
Она работает только с явно изолированной portable-копией `Perenos.exe`, запущенной с `--demo`
или `--demo-saved`, и файлом `portable.txt` рядом с ней. Скрипт проверяет PID и не запускает,
не закрывает и не управляет приложением.

`Demo-Check.ps1 -ProcessId` может управлять уже запущенным демо: он проверяет путь к
исполняемому файлу, флаг деморежима и portable-маркер. Чужой процесс при этом не закрывается.
Запускайте запись и сценарий с одним PID. В примере чистая portable-сборка
распакована в `artifacts/demo/Perenos`, рядом с исполняемым файлом есть
`portable.txt`. Укажите свою папку, если она отличается. Для записи нужна
новая или пустая папка внутри `artifacts`.

```powershell
$env:PERENOS_LANGUAGE = 'ru-RU'
$env:PERENOS_THEME = 'Light'
$exe = (Resolve-Path ./artifacts/demo/Perenos/Perenos.exe).Path
if (-not (Test-Path (Join-Path (Split-Path $exe) 'portable.txt'))) { throw 'Нужна portable-копия.' }
$demo = Start-Process $exe -ArgumentList '--demo' -PassThru
$demoId = $demo.Id
$recorder = (Resolve-Path ./build/Record-DemoWindow.ps1).Path
$recordDir = 'artifacts/recordings-1.12.0/ru-light/demo'
$recordJob = Start-Job {
  & $using:recorder -ProcessId $using:demoId -OutDir $using:recordDir -IntervalMs 90 -MaxSeconds 240
}
$deadline = [DateTime]::UtcNow.AddSeconds(20)
while (-not (Test-Path "$recordDir/f00000.png")) {
  if ($recordJob.State -notin 'NotStarted', 'Running' -or [DateTime]::UtcNow -gt $deadline) {
    Receive-Job $recordJob
    throw 'Запись не началась.'
  }
  Start-Sleep -Milliseconds 200
}
./build/Demo-Check.ps1 -Mode Full -Language ru-RU -Theme Light `
  -ProcessId $demoId -ExePath $exe -OutDir artifacts/shots-1.12.0/ru-light
New-Item -ItemType File -Path "$recordDir/stop" -Force
Wait-Job $recordJob -Timeout 30
Receive-Job $recordJob
Remove-Job $recordJob
```

Дождитесь `"status": "complete"` в `capture.json`, затем закройте только это демо и удалите
его временную папку. Не завершайте процессы по имени: у пользователя может работать другая копия.
Диалоги Avalonia могут быть отдельными нативными окнами, поэтому для них нужен снимок экранной
области, а не только `PrintWindow` владельца. Не показывайте личные данные и другие окна.

## Сборка GIF и видео

Для сборки нужны Python 3 с Pillow и FFmpeg. Сначала создайте временные шкалы по меткам снимков `Demo-Check`, затем соберите GIF только
из записанных кадров. Выбор целевого iPhone, готовность, установка и завершение привязаны к
фактическим состояниям интерфейса, а не к предполагаемой длительности операций. Версия берётся
из `Directory.Build.props`.

```bash
python build/New-DemoTimeline.py --recordings-dir artifacts/recordings-1.12.0 --shots-dir artifacts/shots-1.12.0
python build/generate-demo-media.py --recordings-dir artifacts/recordings-1.12.0 --languages ru en --themes light dark --flows demo restore save --width 960 --fps 8
```

Для одной серии добавьте `--variants ru-light` в команду `New-DemoTimeline.py`. В команде `generate-demo-media.py` вместо обеих пар языков и тем укажите `--languages ru --themes light`.
Существующие временные шкалы и папки `restore`/`save` не перезаписываются: для новой сборки
используйте новый каталог записи. Для сайта нужны все 12 GIF из команды выше.

`New-DemoTimeline.py` не редактирует исходные PNG. Для `restore` и `save` он создаёт
отдельные папки с жёсткими ссылками или копиями кадров и собственной `timeline.json`.
`generate-demo-media.py` проверяет завершённую запись, размеры, версии и хеши всех кадров.
Полученные `docs/media/*.json` содержат версию, длительность, размеры и хеши источника.
Не дорисовывайте интерфейс, не добавляйте курсор или вымышленные состояния.

Для полного MP4 можно использовать исходную последовательность PNG без повторного рендера UI:

```bash
ffmpeg -framerate 12 -i artifacts/recordings-1.12.0/ru-light/demo/f%05d.png -vf scale=960:-2 -c:v libx264 -crf 24 -pix_fmt yuv420p -movflags +faststart docs/media/full-ru-light.mp4
```

Для английской версии повторите запись с `en-light`. Храните исходные записи отдельно от материалов для публикации. В текущей сборке сайта анимация запускается по кнопке. Без JavaScript остаются статичные снимки и описания.

## Реальные скриншоты

В [архиве](screenshots/real) сохранены примеры предыдущего интерфейса с подключённым iPhone. Сайт, README и инструкция используют демоснимки. При дополнительной проверке на своём устройстве оставляйте кадры с личными данными только на компьютере.

## Публикация

Перед сборкой `python site/build.py` проверьте PNG в обеих темах и убедитесь, что язык кадра
соответствует имени файла. Для английской версии сборщик добавляет к имени изображения
суффикс `-en` перед названием темы.

Браузерные проверки `npm run test:site` обязательны: они проверяют мобильную вёрстку,
контрастные темы, локальные изображения, переключение языков, клавиатурную навигацию,
паузу анимации и reduced motion, а также работу без JavaScript. Headless-тесты Avalonia на
macOS проверяют логику и компоновку, но не заменяют запуск DMG и проверку USB на настоящем
Mac и iPhone.
