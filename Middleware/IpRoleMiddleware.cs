using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using System.Security.Claims;

namespace MiniCrm.Middleware;

public class IpRoleMiddleware
{
    private readonly RequestDelegate _next;
    public IpRoleMiddleware(RequestDelegate next) => _next = next;

public async Task InvokeAsync(HttpContext ctx, AppDbContext db)
{
    var ip = Normalize(ctx.Connection.RemoteIpAddress?.ToString());

    if (ctx.Request.Headers.TryGetValue("X-Forwarded-For", out var xff))
    {
        var first = xff.ToString().Split(',')[0].Trim();
        if (!string.IsNullOrEmpty(first))
            ip = Normalize(first);
    }

    ctx.Items["ClientIp"] = ip;

    var entry = await db.AccessIps.FirstOrDefaultAsync(a => a.Ip == ip);

    if (entry is null)
    {
        ctx.Response.StatusCode = 403;
        ctx.Response.ContentType = "text/plain; charset=utf-8";   // ← только здесь
        await ctx.Response.WriteAsync($"Доступ запрещён: IP {ip} не в белом списке.");
        return;
    }

    if (entry.TtlUntil.HasValue && entry.TtlUntil.Value < DateTime.UtcNow)
    {
        ctx.Response.StatusCode = 403;
        ctx.Response.ContentType = "text/plain; charset=utf-8";   // ← только здесь
        await ctx.Response.WriteAsync($"Доступ запрещён: TTL для IP {ip} истёк.");
        return;
    }

    if (entry.Role == "deny")
    {
        ctx.Response.StatusCode = 403;
        ctx.Response.ContentType = "text/plain; charset=utf-8";   // ← только здесь
        await ctx.Response.WriteAsync($"Доступ запрещён: IP {ip} в чёрном списке.");
        return;
    }

    ctx.Items["Role"] = entry.Role;

    var claims = new List<Claim>
    {
        new Claim(ClaimTypes.Name, entry.Role),
        new Claim(ClaimTypes.Role, entry.Role),
        new Claim("ip", ip)
    };
    var identity = new ClaimsIdentity(claims, "IpAuth");
    ctx.User = new ClaimsPrincipal(identity);

    await _next(ctx);
}

    private static string Normalize(string? ip)
    {
        if (string.IsNullOrEmpty(ip)) return "unknown";
        if (ip.StartsWith("::ffff:")) return ip.Substring(7);
        return ip;
    }
}