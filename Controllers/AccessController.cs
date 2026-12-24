using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Models;

namespace MiniCrm.Controllers;

[Authorize(Policy = "AdminOnly")]
public class AccessController : Controller
{
    private readonly AppDbContext _db;
    public AccessController(AppDbContext db) => _db = db;

    private static readonly string[] Roles = { "admin", "client", "deny" };

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var list = await _db.AccessIps.OrderBy(a => a.Ip).ToListAsync();
        ViewData["Roles"] = Roles;
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string ip, string role, int? ttlHours, string? device, string? comment)
    {
        ip = (ip ?? "").Trim();
        if (string.IsNullOrEmpty(ip) || !IPAddress.TryParse(ip, out _))
        { TempData["Error"] = "Некорректный IP-адрес."; return RedirectToAction(nameof(Index)); }

        if (!Roles.Contains(role))
        { TempData["Error"] = "Роль: admin / client / deny."; return RedirectToAction(nameof(Index)); }

        if (await _db.AccessIps.AnyAsync(a => a.Ip == ip))
        { TempData["Error"] = $"IP {ip} уже в списке."; return RedirectToAction(nameof(Index)); }

        var maxId = await _db.AccessIps.AnyAsync() ? await _db.AccessIps.MaxAsync(a => a.Id) : 0;
        var entry = new AccessIp
        {
            Id = maxId + 1,
            Ip = ip,
            Role = role,
            Device = device?.Trim(),
            Comment = comment?.Trim(),
            AddedAt = DateTime.UtcNow
        };
        if (ttlHours is > 0)
        {
            entry.TtlHours = ttlHours;
            entry.TtlUntil = DateTime.UtcNow.AddHours(ttlHours.Value);
        }

        _db.AccessIps.Add(entry);
        await _db.SaveChangesAsync();
        TempData["Ok"] = $"IP {ip} добавлен (роль {role}{(ttlHours > 0 ? $", TTL {ttlHours} ч" : "")}).";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var e = await _db.AccessIps.FindAsync(id);
        if (e is null) return NotFound();

        if (e.Ip is "::1" or "127.0.0.1")
        { TempData["Error"] = "Нельзя удалить localhost — потеряете доступ к панели."; return RedirectToAction(nameof(Index)); }

        _db.AccessIps.Remove(e);
        await _db.SaveChangesAsync();
        TempData["Ok"] = $"IP {e.Ip} удалён.";
        return RedirectToAction(nameof(Index));
    }
}