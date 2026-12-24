using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Services;
using Xunit;

namespace MiniCrm.Tests;

public class IntegrationTests
{
    [Fact]
    public async Task Import_RealExcel_ProducesExpectedCounts()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new AppDbContext(options);
        var svc = new ExcelImportService(db);

        var path = Path.Combine(AppContext.BaseDirectory, "test-data", "Вариант-04-Мини-CRM.xlsx");
        Assert.True(File.Exists(path), $"Файл не найден: {path}");

        using var stream = File.OpenRead(path);
        var runId = await svc.ImportAsync(stream);

        var run = await db.ImportRuns.FirstAsync(r => r.Id == runId);
        Assert.Equal(22, run.ClientsOk);
        Assert.Equal(30, run.DealsOk);
        Assert.Equal(3, run.DealsErr);
        Assert.DoesNotContain(db.Deals, d => d.Id == 531 || d.Id == 532 || d.Id == 533);
    }
}