using Microsoft.AspNetCore.Mvc;
using MiniCrm.Services;

namespace MiniCrm.Controllers;

public class ImportController : Controller {
    private readonly ExcelImportService _svc;
    public ImportController(ExcelImportService svc) => _svc = svc;

    [HttpGet]
    public IActionResult Index() => View();

    [HttpPost]
    public async Task<IActionResult> Index(IFormFile file)
    {
        using var s = file.OpenReadStream();
        var log  = await _svc.ImportAsync(s);
        return Content(log);
    }
}