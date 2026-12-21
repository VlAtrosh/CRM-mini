# Mini-CRM

Веб-приложение на ASP.NET MVC + PostgreSQL. Импорт клиентов и сделок из Excel с валидацией.

## Что уже работает

- Импорт Excel (`Вариант-04-Мини-CRM.xlsx`): листы «Клиенты», «Сделки», «IP-доступ».
- Валидация: FK (сделка 531 → клиент 999), сумма ≤ 0 (532), стадия вне справочника (533) — отбраковываются.
- В БД: 22 клиента, 30 сделок (3 битые отброшены).
- FK в PostgreSQL: `Deals.ClientId → Clients.Id`, `ON DELETE RESTRICT` — БД не даст создать «висящую» сделку.
- CI: GitHub Actions (сборка на push в `main` и `dev`).

## Стек

- ASP.NET Core MVC (.NET 10)
- PostgreSQL 16 (Docker)
- EF Core 10 + Npgsql
- ClosedXML (импорт Excel)
- xUnit (тесты — в процессе)

## Запуск с нуля (для одногруппника)

### 1. Клонировать

```bash
git clone https://github.com/<логин>/Mini-CRM.git
cd Mini-CRM
```

### 2. Поднять PostgreSQL

```bash
docker run -d --name minicrm-pg -p 5432:5432 ^
  -e POSTGRES_PASSWORD=postgres ^
  -e POSTGRES_DB=minicrm ^
  postgres:16
```

(На Linux/macOS — без `^`, с `\` в конце строк.)

### 3. Проверить строку соединения

`MiniCrm/appsettings.json`:

```json
"ConnectionStrings": {
  "Default": "Host=localhost;Port=5432;Database=minicrm;Username=postgres;Password=postgres"
}
```

### 4. Применить миграции

```bash
cd MiniCrm
dotnet tool install --global dotnet-ef      # если ещё не установлен
dotnet ef database update
```

### 5. Запустить

```bash
dotnet run
```

Открой `http://localhost:5215/Import` (порт смотри в выводе `dotnet run`), загрузи `Вариант-04-Мини-CRM.xlsx`.

Ожидаемый результат:

```
Клиентов: 22
Строка 35: сделка 531 — клиент 999 не существует
Строка 36: сделка 532 — сумма -15000 <= 0
Строка 37: сделка 533 — стадия «Обдумываем» вне справочника
Сделок принято: 30, отбраковано: 3
```

### 6. Проверить БД

```bash
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "SELECT count(*) FROM \"Clients\";"
docker exec -it minicrm-pg psql -U postgres -d minicrm -c "SELECT count(*) FROM \"Deals\";"
```

Ожидаемо: `22` и `30`.

## Структура

```
Mini-CRM/
├── MiniCrm/
│   ├── Controllers/ImportController.cs
│   ├── Data/AppDbContext.cs
│   ├── Models/Client.cs, Deal.cs, AccessIp.cs, ImportRun.cs, ImportError.cs
│   ├── Services/ExcelImportService.cs
│   ├── Views/Import/Index.cshtml
│   └── appsettings.json
├── .github/workflows/ci.yml
└── README.md
```

## Если что-то не так

| Ошибка | Решение |
|---|---|
| `Connection refused` | `docker ps` — контейнер `minicrm-pg` должен быть `Up` |
| `duplicate key` при импорте | Очисти: `docker exec -it minicrm-pg psql -U postgres -d minicrm -c "TRUNCATE \"Deals\", \"Clients\" CASCADE;"` |
| `dotnet ef: command not found` | `dotnet tool install --global dotnet-ef`, перезапусти терминал |
| `Build failed` | `dotnet build` — покажет реальные ошибки |

## Что дальше (в разработке)

- Страница `/Import/Statistics` с отчётом об ошибках.
- IP-роли: телефон — клиент, ВМ — админ, чужой IP — 403.
- CRUD клиентов/сделок/заметок.
- Аудит-журнал.
- docker-compose (app + db + nginx).
- Экспорт воронки в Excel + Chart.js.
