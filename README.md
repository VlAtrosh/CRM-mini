```markdown
# Mini-CRM (Вариант 4)

Веб-приложение на ASP.NET Core MVC + PostgreSQL. Импорт клиентов и сделок из Excel с валидацией, роли по IP (телефон — клиент, ВМ — админ), админ-панель IP, аудит запросов в БД и защита от подмены заголовков.

## Стек

- ASP.NET Core MVC (.NET 10)
- PostgreSQL 16 (Docker)
- EF Core 10 + Npgsql
- ClosedXML (импорт Excel)
- xUnit (тесты — в процессе)
- GitHub Actions (CI)

## Как запустить

### 1. Клонировать

```bash
git clone https://github.com/VlAtrosh/CRM-mini.git
cd CRM-mini/MiniCrm
```

### 2. Поднять PostgreSQL

Windows (cmd):
```bash
docker run -d --name minicrm-pg -p 5432:5432 ^
  -e POSTGRES_PASSWORD=postgres ^
  -e POSTGRES_DB=minicrm ^
  postgres:16
```
Linux/macOS — с `\` вместо `^`.

### 3. Проверить строку соединения

`MiniCrm/appsettings.json`:
```json
"ConnectionStrings": {
  "Default": "Host=localhost;Port=5432;Database=minicrm;Username=postgres;Password=postgres"
}
```

### 4. Применить миграции

```bash
dotnet tool install --global dotnet-ef
dotnet ef database update
```

### 5. Засеять localhost (обязательно при первой чистой БД)

`/Import` защищён политикой `AdminOnly`, а middleware пускает только IP из `AccessIps`. На чистой БД таблицы нет — без `::1` не попасть даже на импорт. Вставляем вручную:

```bash
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "INSERT INTO \"AccessIps\" (\"Id\", \"Ip\", \"Role\", \"Device\", \"Comment\", \"AddedAt\") VALUES (100, '::1', 'admin', 'ВМ', 'localhost для входа в админку', now()) ON CONFLICT DO NOTHING;"
```

### 6. Запустить

```bash
dotnet run
```
Порт смотри в выводе (`Now listening on: http://localhost:XXXX`).

### 7. Импортировать Excel

Открой `http://localhost:5215/Import`, загрузи `Вариант-04-Мини-CRM.xlsx`.

Ожидаемая статистика (`/Import/Statistics/{id}`):
- Клиенты: **22 / 0**
- Сделки: **30 / 3**
- Ошибки: сделка 531 (FK, клиент 999), 532 (сумма -15000), 533 (стадия «Обдумываем»)
- IP-доступ: **5 / 0** (4 из файла + `::1` для localhost)

### 8. Проверить роли

С localhost (`::1` → `admin`) — доступно всё. Для проверки отказа:
```powershell
curl.exe -H "X-Forwarded-For: 192.168.4.47" http://localhost:5215/Clients
# → Доступ запрещён: IP 192.168.4.47 в чёрном списке.

curl.exe -H "X-Forwarded-For: 192.168.4.25" http://localhost:5215/Import
# → Доступ запрещён: недостаточно прав для этой роли.
```

---

## Что сделано

### День 1 — Импорт Excel + БД + CI

- Модели: `Client`, `Deal`, `AccessIp`, `ImportRun`, `ImportError`
- `AppDbContext`: FK `Deals.ClientId → Clients.Id` (`ON DELETE RESTRICT`), `ValueGeneratedNever` для ID из Excel
- Миграции: `Initial`, `ImportTables`, `FixImportRunColumnName`
- **Импорт Excel**: листы «Клиенты» (22), «Сделки» (30 + 3 отбракованы), «IP-доступ» (4 + `::1`)
- **Валидация**: FK, сумма > 0, стадия из справочника, уникальность ID, формат даты (UTC)
- **Страница `/Import/Statistics/{id}`**: счётчики, построчный отчёт ошибок
- **CI GitHub Actions**: сборка на push в `main` и `dev` (зелёный)

### День 2 — CRUD + IP-роли + middleware

- Модель `Note`, миграции `AddNotes`, `AddNoteAuthorIp`
- **`ClientsController`**: поиск (компания, контакт, email, телефон, город), карточка клиента с историей сделок и заметками, добавление заметки с IP и временем
- **`IpRoleMiddleware`**: проверка IP по `AccessIps`, TTL, роли (`admin`/`client`/`deny`), нормализация `::ffff:` и `::1`, чтение `X-Forwarded-For`
- **`IpAuthHandler`** + policy `AdminOnly` / `ClientOrAdmin`
- `ClientsController` — `ClientOrAdmin`, `ImportController` — `AdminOnly`
- Проверено: `192.168.4.47` → 403, `192.168.4.25` (client) → `/Clients` ок, `/Import` 403, `127.0.0.1` (admin) → всё ок

### День 2 (продолжение) — админ-панель IP + аудит-журнал

- **`AccessController` + `/Access`** (`AdminOnly`): список IP-сессий (адрес, роль, устройство, TTL, дата), добавление с ролью и TTL, удаление; `::1`/`127.0.0.1` защищены от удаления; новый `Id` = `max + 1` (т.к. `ValueGeneratedNever`)
- **`AuditInterceptor` (`DbCommandInterceptor`)**: логирует каждый SQL, реально отправленный в PostgreSQL, с привязкой к IP / роли / HTTP-методу / URL / длительности / статусу; **защита от рекурсии** — запросы к самой таблице `AuditLogs` не логируются; ошибки пишутся в `Success=false` + `Error`
- **`AuditController` + `/Audit`** (`AdminOnly`): журнал с фильтром (по IP, по тексту SQL/URL, по периоду `from`/`to`), пагинация по 50, кнопка очистки
- Модель `AuditLog` (+ `AuditPageVm`), миграция `AddAuditLogs`
- В `_Layout.cshtml` добавлено меню: Клиенты / Импорт / IP-доступ / Аудит (последние три — только для `admin`)
- Проверено: `/Access` — 200 с `::1`, 403 с `client`; добавление временного IP → доступ к `/Clients` появляется, удаление → снова 403; в `/Audit` видны все SQL импорта и навигации

### Что в работе / на следующие дни

- **День 3**: `Dockerfile` + `docker-compose.yml` (app + db + nginx), nginx `allow/deny` + `real_ip`, тесты xUnit (≥6 юнит + 1 интеграционный), `dotnet test` в CI
- **День 4**: фишка варианта — экспорт воронки в Excel (ClosedXML) + Chart.js дашборд; **`KnownProxies`** (сейчас middleware принимает `X-Forwarded-For` от любого источника — подмена заголовков возможна, закроем списком доверенных прокси); README/runbook; репетиция демо
- **День 5**: защита

---

## Структура

```
CRM-mini/
├── .github/workflows/ci.yml
├── README.md
└── MiniCrm/
    ├── Controllers/
    │   ├── ClientsController.cs
    │   ├── ImportController.cs
    │   ├── AccessController.cs      # шаг 7 — панель IP
    │   ├── AuditController.cs       # шаг 8 — журнал
    │   └── HomeController.cs
    ├── Data/AppDbContext.cs
    ├── Middleware/
    │   ├── IpRoleMiddleware.cs
    │   └── IpAuthHandler.cs
    ├── Migrations/
    ├── Models/
    │   ├── Client.cs, Deal.cs, AccessIp.cs, Note.cs
    │   ├── ImportRun.cs, ImportError.cs
    │   ├── AuditLog.cs              # шаг 8
    │   ├── AuditPageVm.cs           # шаг 8 (VM фильтра/пагинации)
    │   └── ErrorViewModel.cs
    ├── Services/
    │   ├── ExcelImportService.cs
    │   └── AuditInterceptor.cs      # шаг 8 — DbCommandInterceptor
    ├── Views/
    │   ├── Clients/Index.cshtml, Details.cshtml
    │   ├── Import/Index.cshtml, Statistics.cshtml
    │   ├── Access/Index.cshtml      # шаг 7
    │   ├── Audit/Index.cshtml       # шаг 8
    │   └── Shared/_Layout.cshtml
    ├── appsettings.json
    └── MiniCrm.csproj
```

---

## Если что-то не так

| Ошибка | Решение |
|---|---|
| `Connection refused` | `docker ps` — `minicrm-pg` должен быть `Up` |
| `duplicate key` при импорте | `TRUNCATE "ImportErrors", "ImportRuns", "Notes", "Deals", "Clients", "AccessIps" RESTART IDENTITY CASCADE;` |
| `dotnet ef: command not found` | `dotnet tool install --global dotnet-ef`, перезапустить терминал |
| `No authenticationScheme was specified` | Проверь, что в `Program.cs` есть `AddAuthentication("IpAuth")` + `AddScheme<IpAuthHandler>` и `UseAuthentication()` перед `UseAuthorization()` |
| `403` на localhost (`IP ::1 не в белом списке`) | Таблица `AccessIps` пуста — выполни **шаг 5** (INSERT `::1`). После TRUNCATE/чистой БД — обязательно заново |
| `null value in column "Id" of relation "AccessIps"` | У `AccessIp.Id` стоит `ValueGeneratedNever` — в INSERT передавай `Id` явно (как в шаге 5) |
| HTML показывается как текст (кракозябры / `<!DOCTYPE html>` на экране) | В `IpRoleMiddleware` `Response.ContentType = "text/plain; charset=utf-8"` должен ставиться **только внутри блоков 403**, а не в начале метода — иначе MVC не отдаёт стили |
| `CommandError`/`CommandErrorAsync` — не найден метод для переопределения | В EF Core 10 переименованы в `CommandFailed` / `CommandFailedAsync`, причём async-версия возвращает `Task`, а не `ValueTask` |
| `column ... does not exist` | `dotnet ef database update` — применить миграцию |

## Полезные команды

```bash
# Очистить БД (для повторного импорта)
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "TRUNCATE \"ImportErrors\", \"ImportRuns\", \"Notes\", \"Deals\", \"Clients\", \"AccessIps\" RESTART IDENTITY CASCADE;"

# Засеять localhost (при чистой БД, до импорта)
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "INSERT INTO \"AccessIps\" (\"Id\", \"Ip\", \"Role\", \"Device\", \"Comment\", \"AddedAt\") VALUES (100, '::1', 'admin', 'ВМ', 'localhost', now()) ON CONFLICT DO NOTHING;"

# Посмотреть IP-список
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "SELECT \"Ip\", \"Role\", \"TtlUntil\" FROM \"AccessIps\";"

# Посмотреть последние записи аудита
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "SELECT \"Id\", \"At\", \"Ip\", \"Role\", \"Method\", \"Path\", \"DurationMs\" FROM \"AuditLogs\" ORDER BY \"Id\" DESC LIMIT 20;"

# Проверить, что сделок 531/532/533 нет
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "SELECT * FROM \"Deals\" WHERE \"Id\" IN (531,532,533);"
```
```

## Что изменилось по сравнению со старой версией

| Раздел | Изменение |
|---|---|
| Описание сверху | Добавлено «админ-панель IP, аудит запросов в БД» |
| Как запустить | Новый **шаг 5** (seed `::1`) — решает chicken‑egg с пустой `AccessIps`; шаги сдвинуты (run=6, import=7, роли=8) |
| Что сделано | Новая секция **«День 2 (продолжение)»** с `AccessController`, `AuditInterceptor`, `AuditController`, `AddAuditLogs`, меню в `_Layout` |
| Что в работе | Убран «День 2 (остаток)»; в День 4 явно добавлен `KnownProxies` (текущий gap по подмене XFF) |
| Структура | + `AccessController`, `AuditController`, `AuditLog`, `AuditPageVm`, `AuditInterceptor`, `Views/Access`, `Views/Audit` |
| Если что-то не так | + 4 новые строки: пустые `AccessIps`, `Id NOT NULL`, кракозябры/HTML‑как‑текст, `CommandFailed` в EF 10 |
| Полезные команды | + seed `::1` и просмотр `AuditLogs` |
