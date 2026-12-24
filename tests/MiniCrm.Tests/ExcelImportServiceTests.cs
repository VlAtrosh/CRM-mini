using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Models;
using MiniCrm.Services;
using Xunit;

namespace MiniCrm.Tests;

public class ExcelImportServiceTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }

    private static Stream BuildWorkbook(
        Action<IXLWorksheet> fillClients,
        Action<IXLWorksheet> fillDeals)
    {
        using var wb = new XLWorkbook();
        var wsClients = wb.Worksheets.Add("Клиенты");
        wsClients.Cell(1, 2).Value = "ID";
        wsClients.Cell(1, 3).Value = "Компания";
        wsClients.Cell(1, 4).Value = "Контактное лицо";
        wsClients.Cell(1, 5).Value = "Email";
        wsClients.Cell(1, 6).Value = "Телефон";
        wsClients.Cell(1, 7).Value = "Город";
        wsClients.Cell(1, 8).Value = "Отрасль";
        fillClients(wsClients);

        var wsDeals = wb.Worksheets.Add("Сделки");
        wsDeals.Cell(1, 2).Value = "ID";
        wsDeals.Cell(1, 3).Value = "ID клиента";
        wsDeals.Cell(1, 4).Value = "Сумма, ₽";
        wsDeals.Cell(1, 5).Value = "Стадия";
        wsDeals.Cell(1, 6).Value = "Дата";
        wsDeals.Cell(1, 7).Value = "Менеджер";
        fillDeals(wsDeals);

        var wsIps = wb.Worksheets.Add("IP-доступ");
        wsIps.Cell(1, 2).Value = "IP-адрес";
        wsIps.Cell(1, 3).Value = "Роль";
        wsIps.Cell(1, 4).Value = "Устройство";
        wsIps.Cell(1, 5).Value = "Комментарий";
        wsIps.Cell(1, 6).Value = "TTL (часов)";

        var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    [Fact]
    public async Task Import_ValidData_ImportsClientsAndDeals()
    {
        await using var db = CreateDb();
        var svc = new ExcelImportService(db);

        using var stream = BuildWorkbook(
            ws =>
            {
                ws.Cell(2, 2).Value = 101;
                ws.Cell(2, 3).Value = "ООО Тест";
                ws.Cell(2, 4).Value = "Иванов И. И.";
                ws.Cell(2, 5).Value = "a@b.ru";
                ws.Cell(2, 6).Value = "+7 495 000-00-00";
                ws.Cell(2, 7).Value = "Москва";
                ws.Cell(2, 8).Value = "ИТ";
            },
            ws =>
            {
                ws.Cell(2, 2).Value = 501;
                ws.Cell(2, 3).Value = 101;
                ws.Cell(2, 4).Value = 100000;
                ws.Cell(2, 5).Value = "Оплата";
                ws.Cell(2, 6).Value = "2026-10-01";
                ws.Cell(2, 7).Value = "Менеджер";
            });

        var runId = await svc.ImportAsync(stream);

        var run = await db.ImportRuns.FirstAsync(r => r.Id == runId);
        Assert.Equal(1, run.ClientsOk);
        Assert.Equal(1, run.DealsOk);
        Assert.Equal(0, run.ClientsErr);
        Assert.Equal(0, run.DealsErr);
    }

    [Fact]
    public async Task Import_DealWithNonexistentClient_IsRejected()
    {
        await using var db = CreateDb();
        var svc = new ExcelImportService(db);

        using var stream = BuildWorkbook(
            ws =>
            {
                ws.Cell(2, 2).Value = 101;
                ws.Cell(2, 3).Value = "ООО Тест";
                ws.Cell(2, 4).Value = "Иванов И. И.";
            },
            ws =>
            {
                ws.Cell(2, 2).Value = 531;
                ws.Cell(2, 3).Value = 999;         
                ws.Cell(2, 4).Value = 45000;
                ws.Cell(2, 5).Value = "Переговоры";
                ws.Cell(2, 6).Value = "2026-12-15";
            });

        var runId = await svc.ImportAsync(stream);

        var run = await db.ImportRuns.FirstAsync(r => r.Id == runId);
        Assert.Equal(0, run.DealsOk);
        Assert.Equal(1, run.DealsErr);
        Assert.Empty(db.Deals);
        Assert.Contains(db.ImportErrors, e => e.Message.Contains("не существует"));
    }

    [Fact]
    public async Task Import_DealWithNegativeAmount_IsRejected()
    {
        await using var db = CreateDb();
        var svc = new ExcelImportService(db);

        using var stream = BuildWorkbook(
            ws =>
            {
                ws.Cell(2, 2).Value = 101;
                ws.Cell(2, 3).Value = "ООО Тест";
                ws.Cell(2, 4).Value = "Иванов И. И.";
            },
            ws =>
            {
                ws.Cell(2, 2).Value = 532;
                ws.Cell(2, 3).Value = 101;
                ws.Cell(2, 4).Value = -15000;      
                ws.Cell(2, 5).Value = "Договор";
                ws.Cell(2, 6).Value = "2026-12-16";
            });

        var runId = await svc.ImportAsync(stream);

        var run = await db.ImportRuns.FirstAsync(r => r.Id == runId);
        Assert.Equal(0, run.DealsOk);
        Assert.Equal(1, run.DealsErr);
        Assert.Contains(db.ImportErrors, e => e.Message.Contains("сумма"));
    }

    [Fact]
    public async Task Import_DealWithUnknownStage_IsRejected()
    {
        await using var db = CreateDb();
        var svc = new ExcelImportService(db);

        using var stream = BuildWorkbook(
            ws =>
            {
                ws.Cell(2, 2).Value = 101;
                ws.Cell(2, 3).Value = "ООО Тест";
                ws.Cell(2, 4).Value = "Иванов И. И.";
            },
            ws =>
            {
                ws.Cell(2, 2).Value = 533;
                ws.Cell(2, 3).Value = 101;
                ws.Cell(2, 4).Value = 36000;
                ws.Cell(2, 5).Value = "Обдумываем";
                ws.Cell(2, 6).Value = "2026-12-17";
            });

        var runId = await svc.ImportAsync(stream);

        var run = await db.ImportRuns.FirstAsync(r => r.Id == runId);
        Assert.Equal(0, run.DealsOk);
        Assert.Equal(1, run.DealsErr);
        Assert.Contains(db.ImportErrors, e => e.Message.Contains("стадия"));
    }
}