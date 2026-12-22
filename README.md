# Mini-CRM (Вариант 4)

Веб-приложение на ASP.NET Core MVC + PostgreSQL. Импорт клиентов и сделок из Excel с валидацией, роли по IP (телефон — клиент, ВМ — админ), аудит и защита от подмены заголовков.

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

### 5. Запустить

```bash
dotnet run
```
Порт смотри в выводе (`Now listening on: http://localhost:XXXX`).

### 6. Импортировать Excel

Открой `http://localhost:5215/Import`, загрузи `Вариант-04-Мини-CRM.xlsx`.

Ожидаемая статистика (`/Import/Statistics/{id}`):
- Клиенты: **22 / 0**
- Сделки: **30 / 3**
- Ошибки: сделка 531 (FK, клиент 999), 532 (сумма -15000), 533 (стадия «Обдумываем»)
- IP-доступ: **5 / 0** (4 из файла + `::1` для localhost)

### 7. Проверить роли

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

### Что в работе / на следующие дни

- **День 2 (остаток)**: админ-панель IP (`/Access` — список, добавление/удаление, TTL), аудит-журнал (`/Audit` с фильтром)
- **День 3**: `Dockerfile` + `docker-compose.yml` (app + db + nginx), nginx `allow/deny` + `real_ip`, тесты xUnit (≥6 юнит + 1 интеграционный), `dotnet test` в CI
- **День 4**: фишка варианта — экспорт воронки в Excel (ClosedXML) + Chart.js дашборд; эксперимент с `X-Forwarded-For`; README/runbook; репетиция демо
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
    │   └── HomeController.cs
    ├── Data/AppDbContext.cs
    ├── Middleware/
    │   ├── IpRoleMiddleware.cs
    │   └── IpAuthHandler.cs
    ├── Migrations/
    ├── Models/
    │   ├── Client.cs, Deal.cs, AccessIp.cs, Note.cs
    │   ├── ImportRun.cs, ImportError.cs
    │   └── ErrorViewModel.cs
    ├── Services/ExcelImportService.cs
    ├── Views/
    │   ├── Clients/Index.cshtml, Details.cshtml
    │   └── Import/Index.cshtml, Statistics.cshtml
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
| `403` на localhost | Проверь, что `::1` есть в `AccessIps` (`SELECT * FROM "AccessIps";`) |
| `column ... does not exist` | `dotnet ef database update` — применить миграцию |

## Полезные команды

```bash
# Очистить БД (для повторного импорта)
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "TRUNCATE \"ImportErrors\", \"ImportRuns\", \"Notes\", \"Deals\", \"Clients\", \"AccessIps\" RESTART IDENTITY CASCADE;"

# Посмотреть IP-список
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "SELECT \"Ip\", \"Role\", \"TtlUntil\" FROM \"AccessIps\";"

# Проверить, что сделок 531/532/533 нет
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "SELECT * FROM \"Deals\" WHERE \"Id\" IN (531,532,533);"
```
