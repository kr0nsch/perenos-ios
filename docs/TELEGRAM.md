# Telegram-канал «Перенос»

Официальный канал репозитория [kr0nsch/perenos-ios](https://github.com/kr0nsch/perenos-ios).

| Ресурс | Ссылка |
|---|---|
| Канал | [@perenos_ios](https://t.me/perenos_ios) |
| Бот обратной связи | [@perenos_ios_bot](https://t.me/perenos_ios_bot) |
| Сайт | [kr0nsch.github.io/perenos-ios](https://kr0nsch.github.io/perenos-ios/) |
| Релизы | [GitHub Releases](https://github.com/kr0nsch/perenos-ios/releases) |

Канал создан 23 ноября 2026, бот добавлен администратором. В тот же день установлены
аватар под круглую миниатюру (`assets/avatar-circle-1024.png`, генератор
`build/Make-CircleAvatar.ps1`) и описание, опубликованы 22 поста: закреплённое
приветствие с демо-GIF, changelog по каждой версии от 1.0.0 до 1.9.0, три гайда,
пост о приватности, FAQ и пост обратной связи с кнопками.

## Рубрики и хештеги

| Хештег | Рубрика | Частота |
|---|---|---|
| `#релиз` `#vX_Y_Z` | Changelog версии | в течение 24 часов после релиза |
| `#гайд` | Сценарии: перенос, восстановление, библиотека | 1 раз в 1–2 недели |
| `#каталог` | Пополнение каталога восстановимых приложений | по мере обновления каталога |
| `#приватность` | Доверие: checksum, Sigstore, открытый код | редко, по существенным поводам |
| `#faq` | Ответы на частые вопросы | по мере накопления вопросов |
| `#обратная_связь` | Как связаться с разработчиком | закреплено в постах-навигаторах |

## Регламент ведения

1. **Релиз → пост автоматически.** После публикации релиза по тегу workflow Release
   сам публикует changelog-пост в канал (шаг «Publish Telegram release post»,
   `scripts/telegram/publish_release_post.py`: RU-пункты из CHANGELOG, дата, ссылка
   на тег). Повторная публикация защищена маркером `published-releases.json`.
   Вручную добавлять `release_post()` для выпущенных версий не нужно — будет дубль.
2. **Без спама.** Не больше 1–2 постов в неделю вне релизов. Канал официальный:
   только релизы, changelog и гайды.
3. **Честные ограничения.** Не обещать восстановление любой покупки: лицензию проверяет
   Apple, каталог — кандидаты, а не гарантия. macOS-пакеты называть тестовыми, пока
   нет Developer ID и нотаризации. Формулировки брать из README и CHANGELOG.
4. **Медиа только текущей версии.** GIF, видео и скриншоты в постах — из релиза,
   о котором пост (перегенерация при подготовке релиза, как в 1.9.0).
5. **Секреты не публиковать.** Токен бота, IPA пользователей, персональные данные
   и отчёты устройств никогда не попадают в канал и в репозиторий.

## Как опубликовать новые посты

Скрипты лежат в `scripts/telegram/`, нужен Python 3.12+ (стандартная библиотека,
без зависимостей). Токен читается из локального файла «Текстовый документ.txt»
в корне репозитория (добавлен в `.gitignore`) или из переменной `TELEGRAM_BOT_TOKEN`.

```powershell
# добавить запись в POSTS (гайд, FAQ, новость — но не релизный пост, его публикует CI) и запустить:
python scripts/telegram/publish_posts.py --dry-run   # проверка длины
python scripts/telegram/publish_posts.py             # публикует только новые посты
```

Релизный пост вручную (например, для draft-релиза после публикации):
`python scripts/telegram/publish_release_post.py --version 1.10.0`
(`--dry-run` — превью). В CI токен берётся из секрета репозитория
`TELEGRAM_BOT_TOKEN`; без секрета шаг мягко пропускается, и пост можно
опубликовать вручную той же командой с локальным токеном.

Опубликованные `message_id` хранятся в `scripts/telegram/posts_state.json`,
повторный запуск не создаёт дублей. `--only key1,key2` — точечная публикация,
`--force` — перепубликовать всё (осторожно).

## Обратная связь

Два равноправных пути, оба видны в посте `#обратная_связь`:

1. **Бот @perenos_ios_bot** — для быстрых сообщений. Пользователь нажимает кнопку
   под постом, выбирает тип (🐛 баг, 💡 идея, 💬 отзыв/вопрос) и отправляет текст
   или скриншот. Все действия — кнопками, экран бота редактируется на месте,
   лишние сообщения в личке не накапливаются.
2. **GitHub Issues** — для багов и совместимости: шаблоны `bug_report.yml`,
   `feature_request.yml`, `compatibility_report.yml`. Так проблема не теряется
   и попадает в работу с историей.

### Как работает бот

Бот круглосуточно опрашивает Telegram на VPS. Служба
[`perenos-feedback.service`](../scripts/telegram/perenos-feedback.service) запускается
при загрузке сервера и перезапускает процесс при сбое. GitHub Actions проверяет
скрипты без сети и публикует посты о новых релизах через workflow **Release**.

```powershell
python scripts/telegram/feedback_bot.py --selftest
python scripts/telegram/publish_release_post.py --selftest
```

Для локальной проверки с реальным Telegram используйте отдельного тестового
бота и его токен в `TELEGRAM_BOT_TOKEN`. Один токен допускает один процесс опроса.

- При первом запуске без сохранённой регистрации бот выводит секретную ссылку
  `?start=owner_<код>` в журнал службы. После регистрации обычный `/start`
  открывает меню владельца.
- Бот пересылает владельцу обращения с кнопками «Ответить» и «Принято». Ответ
  владельца приходит пользователю в личный чат. Пока владелец не подключён,
  обращения сохраняются в очереди.

### Обслуживание VPS

- Код и `CHANGELOG.md` установлены в `/opt/perenos-feedback` с той же структурой,
  что и в репозитории. Служба работает от пользователя `perenos-feedback` и
  требует Python 3.12+.
- Токен хранится в `/etc/perenos-feedback/bot.env` в переменной
  `TELEGRAM_BOT_TOKEN`. Файл принадлежит `root`, права — `0600`.
- В `scripts/telegram/` на сервере находятся ссылки на `feedback_state.json` и
  `feedback_bot.log` в `/var/lib/perenos-feedback/`. При переносе или обновлении
  сохраняйте закрытую резервную копию файла состояния. В нём хранятся привязка
  владельца, очередь обращений и позиция опроса Telegram.

```bash
sudo systemctl status perenos-feedback.service
sudo journalctl -u perenos-feedback.service -n 50
```

Чтобы обновить бот, выполните команды из рабочего дерева нужного коммита
GitHub на сервере.

```bash
python3 -B scripts/telegram/feedback_bot.py --selftest
sudo install -m 0644 scripts/telegram/feedback_bot.py scripts/telegram/tglib.py /opt/perenos-feedback/scripts/telegram/
sudo install -m 0644 CHANGELOG.md /opt/perenos-feedback/
sudo install -m 0644 scripts/telegram/perenos-feedback.service /etc/systemd/system/perenos-feedback.service
sudo systemctl daemon-reload
sudo systemctl restart perenos-feedback.service
sudo systemctl is-active perenos-feedback.service
```

## Продвижение

• Ссылка и бейдж Telegram — в `README.md`, `README.en.md` и `README.ru.md`.
• В заметках к релизам GitHub добавлять строку «Обсуждение и новости: @perenos_ios».
• Ссылка на канал есть в футере сайта (русская и английская страницы) и в `llms.txt`.
• Отвечать на отзывы в течение 1–2 дней; публично благодарить за баги в постах
  релизов («исправлено по сообщению пользователя») — без имён и персональных данных.
