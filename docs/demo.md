## 0. Перезапуск с чистой БД
docker compose down -v
docker compose up -d --build

## 1. Проверка авто-сида (3 строки: ::1, 127.0.0.1, 192.168.65.1 — admin)
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "SELECT \"Ip\", \"Role\" FROM \"AccessIps\" ORDER BY \"Id\";"

## 2. Чужой IP (deny) → nginx 403
curl.exe -H "X-Forwarded-For: 192.168.4.47" http://localhost/Clients

## 3. Телефон (client) → /Clients открывается
curl.exe -H "X-Forwarded-For: 192.168.4.25" http://localhost/Clients

## 4. Телефон (client) → /Import запрещён (policy AdminOnly)
curl.exe -H "X-Forwarded-For: 192.168.4.25" http://localhost/Import

## 5. ВМ (admin) → /Import открывается
curl.exe -H "X-Forwarded-For: 192.168.65.1" http://localhost/Import

## 6. 5 попыток с чужого IP (все 403)
1..5 | ForEach-Object { curl.exe -s -o NUL -w "%{http_code}`n" -H "X-Forwarded-For: 192.168.4.47" http://localhost/Clients }

## 7. Логи nginx после 5 попыток
docker compose logs nginx --tail 20

## 8. Проверка FK в БД (сделка с несуществующим клиентом 999 — ошибка)
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "INSERT INTO \"Deals\" (\"Id\",\"ClientId\",\"Amount\",\"Stage\",\"CreatedAt\") VALUES (999, 999, 100, 'Оплата', now());"

## 9. Проверка, что сделок 531/532/533 нет
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "SELECT * FROM \"Deals\" WHERE \"Id\" IN (531,532,533);"

## 10. Счётчики клиентов и сделок
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "SELECT count(*) FROM \"Clients\";"
docker exec -it minicrm-db-1 psql -U postgres -d minicrm -c "SELECT count(*) FROM \"Deals\";"

## 11. Тесты
cd tests/MiniCrm.Tests && dotnet test
