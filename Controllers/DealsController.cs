using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Services;

namespace MiniCrm.Controllers;

[Authorize(Policy = "AdminOnly")]
public class DealsController : Controller
{
    private readonly AppDbContext _db;
    private readonly FunnelService _funnel;

    public DealsController(AppDbContext db, FunnelService funnel)
    {
        _db = db;
        _funnel = funnel;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? stage)
    {
        var q = _db.Deals.Include(d => d.Client).AsQueryable();
        if (!string.IsNullOrWhiteSpace(stage))
            q = q.Where(d => d.Stage == stage);

        var list = await q.OrderBy(d => d.Id).ToListAsync();
        ViewData["Stages"] = FunnelService.ValidStages;
        ViewData["CurrentStage"] = stage;
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStage(int id, string stage)
    {
        if (!_funnel.IsValidStage(stage))
        { TempData["Error"] = $"Неизвестная стадия: {stage}"; return RedirectToAction(nameof(Index)); }

        var deal = await _db.Deals.FindAsync(id);
        if (deal is null) return NotFound();

        deal.Stage = stage.Trim();
        await _db.SaveChangesAsync();
        TempData["Ok"] = $"Сделка {id}: стадия → {stage}";
        return RedirectToAction(nameof(Index));
    }
}