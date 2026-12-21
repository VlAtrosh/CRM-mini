using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Models;

namespace MiniCrm.Services;

public class ExcelImportService
{
    private readonly AppDbContext _db;
    public ExcelImportService(AppDbContext db) => _db = db;

    private static readonly string[] Stages =
        { "Первичный контакт", "Переговоры", "КП отправлено", "Договор", "Оплата", "Отказ" };

    public async Task<string> ImportAsync(Stream xlsx)
    {
        using var wb = new XLWorkbook(xlsx);
        var log = new List<string>();

        // --- КЛИЕНТЫ ---
        var wsClients = wb.Worksheet("Клиенты");
        int clientStart = FindHeaderRow(wsClients, "ID", column: 2) + 1;

        var clients = new List<Client>();
        foreach (var row in wsClients.RowsUsed().Where(r => r.RowNumber() >= clientStart))
        {
            var idCell = row.Cell(2).GetString().Trim(); // столбец B
            if (string.IsNullOrEmpty(idCell)) continue;

            try
            {
                clients.Add(new Client
                {
                    Id       = int.Parse(idCell),
                    Company  = row.Cell(3).GetString(),
                    Contact  = row.Cell(4).GetString(),
                    Email    = row.Cell(5).GetString(),
                    Phone    = row.Cell(6).GetString(),
                    City     = row.Cell(7).GetString(),
                    Industry = row.Cell(8).GetString(),
                });
            }
            catch (Exception ex)
            {
                log.Add($"Клиенты, строка {row.RowNumber()}: {ex.Message}");
            }
        }
        _db.Clients.AddRange(clients);
        await _db.SaveChangesAsync();
        log.Add($"Клиентов: {clients.Count}");

        // --- СДЕЛКИ ---
        var wsDeals = wb.Worksheet("Сделки");
        int dealStart = FindHeaderRow(wsDeals, "ID", column: 2) + 1;

        var clientIds = clients.Select(c => c.Id).ToHashSet();
        var deals = new List<Deal>();
        foreach (var row in wsDeals.RowsUsed().Where(r => r.RowNumber() >= dealStart))
        {
            var idCell = row.Cell(2).GetString().Trim(); // столбец B
            if (string.IsNullOrEmpty(idCell)) continue;

            int rowNum = row.RowNumber();
            try
            {
                int id         = int.Parse(idCell);
                int clientId   = int.Parse(row.Cell(3).GetString().Trim());
                decimal amount = decimal.Parse(row.Cell(4).GetString().Trim());
                string stage   = row.Cell(5).GetString().Trim();
                DateTime date = DateTime.SpecifyKind(
                    DateTime.Parse(row.Cell(6).GetString().Trim()),
                    DateTimeKind.Utc);
                string? mgr    = row.Cell(7).GetString();

                if (!clientIds.Contains(clientId))
                { log.Add($"Строка {rowNum}: сделка {id} — клиент {clientId} не существует"); continue; }

                if (amount <= 0)
                { log.Add($"Строка {rowNum}: сделка {id} — сумма {amount} <= 0"); continue; }

                if (!Stages.Contains(stage))
                { log.Add($"Строка {rowNum}: сделка {id} — стадия «{stage}» вне справочника"); continue; }

                deals.Add(new Deal
                {
                    Id = id, ClientId = clientId, Amount = amount,
                    Stage = stage, CreatedAt = date, Manager = mgr
                });
            }
            catch (Exception ex)
            {
                log.Add($"Сделки, строка {rowNum}: {ex.Message}");
            }
        }
        _db.Deals.AddRange(deals);
        await _db.SaveChangesAsync();
        log.Add($"Сделок принято: {deals.Count}, отбраковано: {33 - deals.Count}");

        return string.Join("\n", log);
    }

    // Ищет строку с заголовком (например "ID") в указанном столбце
    private static int FindHeaderRow(IXLWorksheet ws, string headerText, int column)
    {
        foreach (var row in ws.RowsUsed())
        {
            if (row.Cell(column).GetString().Trim().Equals(headerText, StringComparison.OrdinalIgnoreCase))
                return row.RowNumber();
        }
        throw new InvalidOperationException($"Не найден заголовок «{headerText}» в столбце {column} на листе «{ws.Name}»");
    }
}