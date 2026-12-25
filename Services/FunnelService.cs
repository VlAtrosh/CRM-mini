using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Models;

namespace MiniCrm.Services;

public class FunnelService
{
    private readonly AppDbContext _db;

    public static readonly string[] ValidStages =
    {
    "Первичный контакт",
    "КП отправлено",
    "Переговоры",
    "Договор",
    "Оплата",
    "В работе",
    "Закрыта успешно",
    "Закрыта неуспешно"
    };

    public FunnelService(AppDbContext db) => _db = db;

    public async Task<FunnelVm> GetStatsAsync()
    {
        var rows = await _db.Deals
            .GroupBy(d => d.Stage)
            .Select(g => new FunnelStageStat
            {
                Stage = g.Key ?? "—",
                Count = g.Count(),
                TotalValue = g.Sum(d => d.Amount)
            })
            .ToListAsync();

        var map = rows.ToDictionary(r => r.Stage, r => r);
        var result = new List<FunnelStageStat>();
        foreach (var s in ValidStages)
        {
            result.Add(map.TryGetValue(s, out var v) ? v : new FunnelStageStat { Stage = s });
        }
        foreach (var r in rows.Where(r => !ValidStages.Contains(r.Stage)))
            result.Add(r);

        return new FunnelVm
        {
            Stages = result,
            TotalDeals = result.Sum(r => r.Count),
            TotalValue = result.Sum(r => r.TotalValue)
        };
    }

    public byte[] ExportExcel(FunnelVm stats)
    {
        using var wb = new XLWorkbook();

        var ws1 = wb.Worksheets.Add("Воронка");
        ws1.Cell(1, 1).Value = "Стадия";
        ws1.Cell(1, 2).Value = "Количество";
        ws1.Cell(1, 3).Value = "Сумма, ₽";
        ws1.Cell(1, 4).Value = "Доля, %";
        ws1.Range(1, 1, 1, 4).Style.Font.Bold = true;

        int row = 2;
        foreach (var s in stats.Stages)
        {
            ws1.Cell(row, 1).Value = s.Stage;
            ws1.Cell(row, 2).Value = s.Count;
            ws1.Cell(row, 3).Value = s.TotalValue;
            ws1.Cell(row, 3).Style.NumberFormat.Format = "# ##0";
            ws1.Cell(row, 4).Value = stats.TotalDeals > 0
                ? Math.Round(100m * s.Count / stats.TotalDeals, 1)
                : 0;
            ws1.Cell(row, 4).Style.NumberFormat.Format = "0.0";
            row++;
        }

        ws1.Cell(row, 1).Value = "ИТОГО";
        ws1.Cell(row, 1).Style.Font.Bold = true;
        ws1.Cell(row, 2).Value = stats.TotalDeals;
        ws1.Cell(row, 2).Style.Font.Bold = true;
        ws1.Cell(row, 3).Value = stats.TotalValue;
        ws1.Cell(row, 3).Style.NumberFormat.Format = "# ##0";
        ws1.Cell(row, 3).Style.Font.Bold = true;

        ws1.Columns().AdjustToContents();

        var ws2 = wb.Worksheets.Add("Сделки");
        ws2.Cell(1, 1).Value = "ID";
        ws2.Cell(1, 2).Value = "Клиент ID";
        ws2.Cell(1, 3).Value = "Стадия";
        ws2.Cell(1, 4).Value = "Сумма";
        ws2.Range(1, 1, 1, 4).Style.Font.Bold = true;

        var deals = _db.Deals.OrderBy(d => d.Id).ToList();
        int r2 = 2;
        foreach (var d in deals)
        {
            ws2.Cell(r2, 1).Value = d.Id;
            ws2.Cell(r2, 2).Value = d.ClientId;
            ws2.Cell(r2, 3).Value = d.Stage;
            ws2.Cell(r2, 4).Value = d.Amount;
            ws2.Cell(r2, 4).Style.NumberFormat.Format = "# ##0";
            r2++;
        }
        ws2.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public bool IsValidStage(string stage) =>
        !string.IsNullOrWhiteSpace(stage) && ValidStages.Contains(stage.Trim());
}