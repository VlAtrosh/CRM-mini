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

    public async Task<int> ImportAsync(Stream xlsx)
    {
        using var wb = new XLWorkbook(xlsx);

        var run = new ImportRun { StartedAt = DateTime.UtcNow, Status = "running" };
        _db.ImportRuns.Add(run);
        await _db.SaveChangesAsync();

        var errors = new List<ImportError>();

        // --- Клиенты ---
        var wsClients = wb.Worksheet("Клиенты");
        int clientStart = FindHeaderRow(wsClients, "ID", column: 2) + 1;

        var clients = new List<Client>();
        foreach (var row in wsClients.RowsUsed().Where(r => r.RowNumber() >= clientStart))
        {
            var idCell = row.Cell(2).GetString().Trim();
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
                errors.Add(new ImportError
                {
                    RunId = run.Id, Sheet = "Клиенты",
                    RowNum = row.RowNumber(), Message = ex.Message
                });
            }
        }
        _db.Clients.AddRange(clients);
        await _db.SaveChangesAsync();
        run.ClientsOk = clients.Count;
        run.ClientsErr = errors.Count(e => e.Sheet == "Клиенты");

        // --- Сделки ---
        var wsDeals = wb.Worksheet("Сделки");
        int dealStart = FindHeaderRow(wsDeals, "ID", column: 2) + 1;

        var clientIds = clients.Select(c => c.Id).ToHashSet();
        var deals = new List<Deal>();
        foreach (var row in wsDeals.RowsUsed().Where(r => r.RowNumber() >= dealStart))
        {
            var idCell = row.Cell(2).GetString().Trim();
            if (string.IsNullOrEmpty(idCell)) continue;
            if (!int.TryParse(idCell, out int id)) continue;

            int rowNum = row.RowNumber();
            try
            {
                int clientId   = int.Parse(row.Cell(3).GetString().Trim());
                decimal amount = decimal.Parse(row.Cell(4).GetString().Trim());
                string stage   = row.Cell(5).GetString().Trim();
                DateTime date  = DateTime.SpecifyKind(
                    DateTime.Parse(row.Cell(6).GetString().Trim()), DateTimeKind.Utc);
                string? mgr    = row.Cell(7).GetString();

                if (!clientIds.Contains(clientId))
                    throw new InvalidOperationException($"Сделка {id}: клиент {clientId} не существует (FK)");

                if (amount <= 0)
                    throw new InvalidOperationException($"Сделка {id}: сумма {amount} <= 0");

                if (!Stages.Contains(stage))
                    throw new InvalidOperationException($"Сделка {id}: стадия «{stage}» вне справочника");

                deals.Add(new Deal
                {
                    Id = id, ClientId = clientId, Amount = amount,
                    Stage = stage, CreatedAt = date, Manager = mgr
                });
            }
            catch (Exception ex)
            {
                errors.Add(new ImportError
                {
                    RunId = run.Id, Sheet = "Сделки",
                    RowNum = rowNum, Message = ex.Message
                });
            }
        }
        _db.Deals.AddRange(deals);
        await _db.SaveChangesAsync();
        run.DealsOk = deals.Count;
        run.DealsErr = errors.Count(e => e.Sheet == "Сделки");

        // --- Финализация ---
        _db.ImportErrors.AddRange(errors);
        run.FinishedAt = DateTime.UtcNow;
        run.Status = "committed";
        await _db.SaveChangesAsync();

        return run.Id;
    }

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