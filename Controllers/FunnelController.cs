using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniCrm.Services;

namespace MiniCrm.Controllers;

[Authorize(Policy = "AdminOnly")]
public class FunnelController : Controller
{
    private readonly FunnelService _funnel;
    public FunnelController(FunnelService funnel) => _funnel = funnel;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var stats = await _funnel.GetStatsAsync();
        return View(stats);
    }

    [HttpGet]
    public async Task<IActionResult> Export()
    {
        var stats = await _funnel.GetStatsAsync();
        var bytes = _funnel.ExportExcel(stats);
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"воронка-{DateTime.UtcNow:yyyy-MM-dd-HH-mm}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> Json()
    {
        var stats = await _funnel.GetStatsAsync();
        return Json(stats);
    }
}