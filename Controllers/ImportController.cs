using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Services;
using Microsoft.AspNetCore.Authorization;

namespace MiniCrm.Controllers;

[Authorize(Policy = "AdminOnly")]
public class ImportController : Controller
{
    private readonly ExcelImportService _svc;
    private readonly AppDbContext _db;

    public ImportController(ExcelImportService svc, AppDbContext db)
    {
        _svc = svc;
        _db = db;
    }

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    public async Task<IActionResult> Index(IFormFile file)
    {
        using var s = file.OpenReadStream();
        int runId = await _svc.ImportAsync(s);
        return RedirectToAction(nameof(Statistics), new { id = runId });
    }

    [HttpGet]
    public async Task<IActionResult> Statistics(int id)
    {
        var run = await _db.ImportRuns
            .Include(r => r.Errors)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (run is null) return NotFound();
        return View(run);
    }
}