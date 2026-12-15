# Донаты и стена доноров

Проект принимает добровольные пожертвования через DonationAlerts. Имена и суммы
публикуются в `DONORS.md` и в секции `#support` на сайте. Данные обновляет workflow
`.github/workflows/donors.yml` (раз в час и вручную через `workflow_dispatch`).

## Первичная настройка (один раз)

1. Зарегистрируйтесь на [DonationAlerts](https://www.donationalerts.com/) и заполните профиль.
   Публичная страница доната имеет вид `https://www.donationalerts.com/r/<код>`.
2. Зарегистрируйте OAuth-приложение на
   <https://www.donationalerts.com/application/clients>:
   - Redirect URI: `http://localhost:8765/callback`;
   - scopes: `oauth-donation-index` и `oauth-user-show`.
   Скопируйте `client_id` и `client_secret`.
3. Получите токен локально (ничего не сохраняется на диск):

   ```powershell
   python scripts/donationalerts_oauth.py --client-id <ID> --client-secret <SECRET>
   ```

   Скрипт откроет браузер, дождётся подтверждения и напечатает публичную ссылку
   `/r/<код>` и access-token (срок жизни около 20 лет, обновление не требуется).
4. Сохраните токен как секрет репозитория:

   ```powershell
   gh secret set DONATIONALERTS_TOKEN --repo kr0nsch/perenos-ios
   ```

5. Замените плейсхолдер `CODE` в ссылке `https://www.donationalerts.com/r/CODE` на реальный
   код страницы в файлах: `site/index.html`, `site/en.html`, `site/guide.html`,
   `.github/FUNDING.yml`, `README.md`, `README.en.md`, `DONORS.md` и константа `DONATE_URL`
   в `scripts/update_donors.py`.
6. Запустите первое обновление: `gh workflow run donors.yml --repo kr0nsch/perenos-ios`.
   Workflow соберёт историю донатов, закоммитит `DONORS.md` и `site/donors.json`
   и пересоберёт сайт.

## Как это работает

- `scripts/update_donors.py` читает `GET /api/v1/alerts/donations` (Bearer-токен из
  `DONATIONALERTS_TOKEN`), агрегирует пожертвования по донорам: суммы по валютам без
  конвертации, количество, последнее сообщение (до 140 символов). Анонимные донаты
  объединяются в одну строку без сообщений.
- Выборка инкрементальная по `lastDonationId`; порядок страниц определяется автоматически.
  Полный пересбор: `python scripts/update_donors.py --full`.
- Ошибка API не ломает публикацию: файлы остаются прежними, workflow продолжает работу
  с предупреждением и повторяет попытку в следующий час.
- Нет изменений — нет коммита: вывод детерминирован и не содержит времени сборки.
- Push ботом не запускает другие workflow, поэтому `donors.yml` сам диспатчит `pages.yml`;
  получасовой cron `pages.yml` — запасной путь.
- Если секрет не задан (форки, PR), workflow пропускается без ошибки.

## Модерация и приватность

- Сообщения и имена попадают в публичный `site/donors.json` (и в git-историю). В `DONORS.md`
  сообщений нет. Донор может попросить убрать его из списка через
  [issues](https://github.com/kr0nsch/perenos-ios/issues).
- Чтобы скрыть донат: удалите или скройте его в панели DonationAlerts, затем запустите
  `python scripts/update_donors.py --full` локально (с токеном в окружении) и закоммитьте
  результат, либо дождитесь ручного запуска workflow с `--full` (измените шаг временно).
- Токен даёт только чтение списка донатов и профиля. Он хранится в секретах GitHub,
  маскируется в логах и не печатается скриптами. Ротация: удалите приложение в панели
  DonationAlerts, создайте новое и повторите шаги 2–4.

## Если GitHub runners не достигают DonationAlerts

Российский сервис может ограничивать доступ с зарубежных IP. Признак — предупреждение
«Donors refresh failed» в журнале `donors.yml`. Запасной путь: запускайте скрипт локально
и коммитьте результат вручную:

```powershell
$env:DONATIONALERTS_TOKEN = "<токен>"
python scripts/update_donors.py
git add DONORS.md site/donors.json
git commit -m "donors: refresh thank-you list"
```

## Примечания

- GitHub отключает расписания workflow после 60 дней без активности в репозитории;
  при необходимости включите `donors.yml` заново на вкладке Actions.
- Лимит API DonationAlerts — 60 запросов в минуту; скрипт делает не чаще одного в секунду.
