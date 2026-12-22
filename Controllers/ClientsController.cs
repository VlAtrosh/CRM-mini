using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Models;
using Microsoft.AspNetCore.Authorization;

namespace MiniCrm.Controllers;

[Authorize(Policy = "ClientOrAdmin")]
public class ClientsController : Controller
{
    private readonly AppDbContext _db;
    public ClientsController(AppDbContext db) => _db = db;

    // Поиск / список клиентов
    [HttpGet]
    public async Task<IActionResult> Index(string? q)
    {
        var query = _db.Clients.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var s = q.Trim().ToLower();
            query = query.Where(c =>
                c.Company.ToLower().Contains(s) ||
                c.Contact.ToLower().Contains(s) ||
                (c.Email != null && c.Email.ToLower().Contains(s)) ||
                (c.Phone != null && c.Phone.Contains(s)) ||
                (c.City != null && c.City.ToLower().Contains(s)));
        }
        ViewData["Query"] = q;
        var list = await query.OrderBy(c => c.Id).ToListAsync();
        return View(list);
    }

    // Карточка клиента + история сделок + заметки
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var client = await _db.Clients
            .Include(c => c.Deals)
            .Include(c => c.Notes)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (client is null) return NotFound();
        return View(client);
    }

    // Добавить заметку (с телефона)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddNote(int clientId, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return RedirectToAction(nameof(Details), new { id = clientId });

        var note = new Note
        {
            ClientId = clientId,
            Text = text.Trim(),
            AuthorIp = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            CreatedAt = DateTime.UtcNow
        };
        _db.Notes.Add(note);
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Details), new { id = clientId });
    }
}