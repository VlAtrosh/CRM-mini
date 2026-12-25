# Mini-CRM 

![CI](https://github.com/VlAtrosh/CRM-mini/actions/workflows/ci.yml/badge.svg?branch=main)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-336791)
![Tests](https://img.shields.io/badge/tests-9%20passed-brightgreen)

Веб-приложение на ASP.NET Core MVC + PostgreSQL. Импорт клиентов и сделок из Excel с валидацией, роли по IP (телефон — клиент, ВМ — админ), админ-панель IP, аудит запросов в БД, защита от подмены заголовков и многослойная фильтрация (nginx + app).

## Стек

- ASP.NET Core MVC (.NET 10)
- PostgreSQL 16 (Docker)
- EF Core 10 + Npgsql
- ClosedXML (импорт/экспорт Excel)
- xUnit (9 тестов)
- nginx (reverse proxy, второй слой фильтрации IP)
- Docker Compose (3 сервиса: app + db + nginx)
- GitHub Actions (CI: build + test)

## Как запустить (одной командой)

### 1. Клонировать

```bash
git clone https://github.com/VlAtrosh/CRM-mini.git
cd CRM-mini/MiniCrm
```

### 2. Поднять всё через Docker Compose

```bash
docker compose up -d --build
```

Поднимутся 3 сервиса: `minicrm-db-1` (PostgreSQL), `minicrm-app-1` (ASP.NET), `minicrm-nginx-1` (nginx на порту 80).

### 3. Применить миграции и авто-сид

Приложение при старте само вызывает `db.Database.Migrate()` и, если таблица `AccessIps` пуста, добавляет `::1`, `127.0.0.1`, `192.168.65.1` как `admin` (авто-сид).

Проверить:

```bash
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "SELECT \"Ip\", \"Role\" FROM \"AccessIps\" ORDER BY \"Id\";"
```

### 4. Открыть и импортировать Excel

Открой `http://localhost/Import` (через nginx), загрузи `Вариант-04-Мини-CRM.xlsx`.

Ожидаемая статистика (`/Import/Statistics/{id}`):
- Клиенты: **22 / 0**
- Сделки: **30 / 3** (531 FK, 532 сумма, 533 стадия)
- IP-доступ: **4 / 0** (плюс `::1`, `127.0.0.1`, `192.168.65.1` из авто-сида)

### 5. Проверить роли и фильтрацию

С localhost (`192.168.65.1` → `admin`) — доступно всё.

```powershell
curl.exe -H "X-Forwarded-For: 192.168.4.47" http://localhost/Clients
# → 403 Forbidden (nginx deny — второй слой)

curl.exe -H "X-Forwarded-For: 192.168.4.25" http://localhost/Clients
# → HTML списка (client)

curl.exe -H "X-Forwarded-For: 192.168.4.25" http://localhost/Import
# → Доступ запрещён: недостаточно прав для этой роли. (policy AdminOnly)

curl.exe -H "X-Forwarded-For: 192.168.65.1" http://localhost/Import
# → форма импорта (admin)
```

### 6. Запуск без Docker (локально)

```bash
docker run -d --name minicrm-pg -p 5432:5432 ^
  -e POSTGRES_PASSWORD=postgres ^
  -e POSTGRES_DB=minicrm ^
  postgres:16

dotnet ef database update
dotnet run
```

Порт смотри в выводе (`Now listening on: http://localhost:XXXX`).

---

## Что сделано

### День 1 — Импорт Excel + БД + CI

- Модели: `Client`, `Deal`, `AccessIp`, `ImportRun`, `ImportError`
- `AppDbContext`: FK `Deals.ClientId → Clients.Id` (`ON DELETE RESTRICT`), `ValueGeneratedNever` для ID из Excel
- Миграции: `Initial`, `ImportTables`, `FixImportRunColumnName`
- **Импорт Excel**: листы «Клиенты» (22), «Сделки» (30 + 3 отбракованы), «IP-доступ» (4 + `::1`)
- **Валидация**: FK, сумма > 0, стадия из справочника, уникальность ID, формат даты (UTC)
- **Страница `/Import/Statistics/{id}`**: счётчики, построчный отчёт ошибок
- **CI GitHub Actions**: сборка на push в `main` и `dev`

### День 2 — CRUD + IP-роли + middleware

- Модель `Note`, миграции `AddNotes`, `AddNoteAuthorIp`
- **`ClientsController`**: поиск (компания, контакт, email, телефон, город), карточка клиента с историей сделок и заметками, добавление заметки с IP и временем
- **`IpRoleMiddleware`**: проверка IP по `AccessIps`, TTL, роли (`admin`/`client`/`deny`), нормализация `::ffff:`, `Content-Type: text/plain; charset=utf-8` для 403
- **`IpAuthHandler`** + policy `AdminOnly` / `ClientOrAdmin`
- `ClientsController` — `ClientOrAdmin`, `ImportController` — `AdminOnly`
- Проверено: `192.168.4.47` → 403, `192.168.4.25` (client) → `/Clients` ок, `/Import` 403, `127.0.0.1` (admin) → всё ок

### День 2 (продолжение) — админ-панель IP + аудит-журнал

- **`AccessController` + `/Access`** (`AdminOnly`): список IP-сессий (адрес, роль, устройство, TTL, дата), добавление с ролью и TTL, удаление; `::1`/`127.0.0.1` защищены от удаления; новый `Id` = `max + 1`
- **`AuditInterceptor` (`DbCommandInterceptor`)**: логирует каждый SQL, реально отправленный в PostgreSQL, с привязкой к IP / роли / HTTP-методу / URL / длительности / статусу; защита от рекурсии — запросы к самой таблице `AuditLogs` не логируются; ошибки пишутся в `Success=false` + `Error`
- **`AuditController` + `/Audit`** (`AdminOnly`): журнал с фильтром (по IP, по тексту SQL/URL, по периоду `from`/`to`), пагинация по 50, кнопка очистки
- Модель `AuditLog` (+ `AuditPageVm`), миграция `AddAuditLogs`
- В `_Layout.cshtml` добавлено меню: Клиенты / Импорт / IP-доступ / Аудит (последние три — только для `admin`)
- Проверено: `/Access` — 200 с `::1`, 403 с `client`; добавление временного IP → доступ к `/Clients` появляется, удаление → снова 403; в `/Audit` видны все SQL импорта и навигации

### День 3 — Docker + nginx + тесты + CI

- **`Dockerfile`** (multi-stage: sdk → aspnet) + **`.dockerignore`** (`bin/`, `obj/`, `.git/`, `tests/`)
- **`docker-compose.yml`**: `db` (postgres:16, healthcheck), `app` (build ., `ConnectionStrings__Default=Host=db...`), `nginx` (80:80, `./nginx/nginx.conf`)
- **`nginx/nginx.conf`**: `set_real_ip_from 172.16.0.0/12` и `192.168.65.0/24`, `real_ip_header X-Forwarded-For`, `deny 192.168.4.47; allow all;`, `proxy_pass http://app:8080`
- **`Program.cs`**: `UseForwardedHeaders()` до `UseRouting`, `KnownIPNetworks` (172.16.0.0/12, 192.168.65.0/24), авто-миграция и авто-сид `AccessIps` (`::1`, `127.0.0.1`, `192.168.65.1`)
- **Тесты xUnit** (`tests/MiniCrm.Tests`):
  - `ExcelImportServiceTests` — 4 теста (валидные, FK 999, сумма -15000, стадия «Обдумываем»)
  - `IpRoleTests` — 4 (`Theory` с `InlineData`: `::ffff:`, `::1`, IPv4, null)
  - `IntegrationTests` — 1 (импорт реального файла → 22/30/3)
  - **Итого: 9 passed**
- **CI**: `.github/workflows/ci.yml` — Restore, Build, **Test** (`dotnet test tests/MiniCrm.Tests/MiniCrm.Tests.csproj`)

### Что в работе / на следующие дни

- **День 4**: фишка варианта — экспорт воронки в Excel (ClosedXML) + Chart.js дашборд; смена стадий сделок (только admin); эксперимент с `X-Forwarded-For`; README/runbook; репетиция демо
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
    │   ├── AuditLog.cs, AuditPageVm.cs
    │   └── ErrorViewModel.cs
    ├── Services/
    │   ├── ExcelImportService.cs
    │   └── AuditInterceptor.cs
    ├── Views/
    │   ├── Clients/Index.cshtml, Details.cshtml
    │   ├── Import/Index.cshtml, Statistics.cshtml
    │   ├── Access/Index.cshtml
    │   ├── Audit/Index.cshtml
    │   └── Shared/_Layout.cshtml
    ├── tests/
    │   └── MiniCrm.Tests/
    │       ├── ExcelImportServiceTests.cs
    │       ├── IpRoleTests.cs
    │       ├── IntegrationTests.cs
    │       └── test-data/Вариант-04-Мини-CRM.xlsx
    ├── Dockerfile
    ├── .dockerignore
    ├── docker-compose.yml
    ├── nginx/nginx.conf
    ├── appsettings.json
    └── MiniCrm.csproj
```

---

## Если что-то не так

| Ошибка | Решение |
|---|---|
| `Connection refused` | `docker ps` — `minicrm-db-1` должен быть `Up` |
| `duplicate key` при импорте | `TRUNCATE "ImportErrors", "ImportRuns", "Notes", "Deals", "Clients", "AccessIps" RESTART IDENTITY CASCADE;` |
| `dotnet ef: command not found` | `dotnet tool install --global dotnet-ef`, перезапустить терминал |
| `No authenticationScheme was specified` | Проверь `AddAuthentication("IpAuth")` + `AddScheme<IpAuthHandler>` и `UseAuthentication()` перед `UseAuthorization()` |
| `403` на localhost (`IP ::1 не в белом списке`) | Авто-сид должен был добавить `::1`/`127.0.0.1`/`192.168.65.1`. Если таблица пуста — перезапусти `app` или вставь вручную (см. «Полезные команды») |
| `IP 192.168.65.1 не в белом списке` | Docker Desktop NAT'ит localhost в `192.168.65.1` — авто-сид добавляет его как admin. Если нет — проверь `SELECT * FROM "AccessIps"` |
| `null value in column "Id" of relation "AccessIps"` | У `AccessIp.Id` `ValueGeneratedNever` — в INSERT передавай `Id` явно |
| HTML показывается как текст | В `IpRoleMiddleware` `Response.ContentType = "text/plain; charset=utf-8"` только внутри 403 |
| `CommandFailed` / `CommandFailedAsync` | В EF Core 10 `CommandError` переименован; async-версия возвращает `Task` |
| `column ... does not exist` | `dotnet ef database update` |
| `MSB4066: нераспознанный атрибут "Remove"` | `Compile Remove` — в отдельном `<ItemGroup>`, не внутри `PackageReference` |
| `CS0579: Повторяющийся атрибут` | Тесты внутри `MiniCrm/` — добавь `<Compile Remove="tests\**" />` в `MiniCrm.csproj` |
| `InMemory 11.0.1 несовместим с net10.0` | `dotnet add package Microsoft.EntityFrameworkCore.InMemory --version 10.0.4` |

## Полезные команды

```bash
# Поднять/пересобрать всё
docker compose up -d --build

# Логи приложения
docker compose logs app --tail 50

# Очистить БД (для повторного импорта)
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "TRUNCATE \"ImportErrors\", \"ImportRuns\", \"Notes\", \"Deals\", \"Clients\", \"AccessIps\" RESTART IDENTITY CASCADE;"

# Посмотреть IP-список
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "SELECT \"Ip\", \"Role\", \"TtlUntil\" FROM \"AccessIps\";"

# Посмотреть последние записи аудита
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "SELECT \"Id\", \"At\", \"Ip\", \"Role\", \"Method\", \"Path\", \"DurationMs\" FROM \"AuditLogs\" ORDER BY \"Id\" DESC LIMIT 20;"

# Проверить, что сделок 531/532/533 нет
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "SELECT * FROM \"Deals\" WHERE \"Id\" IN (531,532,533);"

# Запустить тесты
cd tests/MiniCrm.Tests && dotnet test
```

## Скриншоты

<img width="1771" height="922" alt="Screenshot_1" src="https://github.com/user-attachments/assets/a6ba8d9d-1776-4ed1-8451-2d78b8504f29" />

<img width="1775" height="919" alt="Screenshot_2" src="https://github.com/user-attachments/assets/c0622aec-8435-48db-be96-ed123dc93194" />

<img width="1752" height="916" alt="Screenshot_3" src="https://github.com/user-attachments/assets/e303e2bc-c77f-4517-af05-f909efe18c49" />



