using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Models;

namespace MiniCrm.Controllers;

[Authorize(Policy = "AdminOnly")]
public class AuditController : Controller
{
    private readonly AppDbContext _db;
    public AuditController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(string? ip, string? q, DateTime? from, DateTime? to, int page = 1)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(ip))
            query = query.Where(a => a.Ip.Contains(ip.Trim()));
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim().ToLower();
            query = query.Where(a => a.Sql.ToLower().Contains(s) ||
                                     (a.Path != null && a.Path.ToLower().Contains(s)));
        }
        if (from.HasValue) query = query.Where(a => a.At >= from.Value);
        if (to.HasValue) query = query.Where(a => a.At <= to.Value);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(a => a.Id)
            .Skip((page - 1) * AuditPageVm.PageSize)
            .Take(AuditPageVm.PageSize)
            .ToListAsync();

        return View(new AuditPageVm
        {
            Items = items, Total = total, Page = Math.Max(1, page),
            Ip = ip, Q = q, From = from, To = to
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear()
    {
        await _db.AuditLogs.ExecuteDeleteAsync();
        TempData["Ok"] = "Журнал очищен.";
        return RedirectToAction(nameof(Index));
    }
}