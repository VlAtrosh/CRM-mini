using System.Data.Common;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using MiniCrm.Data;
using MiniCrm.Models;

namespace MiniCrm.Services;

public class AuditInterceptor : DbCommandInterceptor
{
    private readonly IHttpContextAccessor _accessor;
    private readonly IServiceScopeFactory _scopeFactory;
    private static readonly AsyncLocal<Stopwatch?> _watch = new();
    private const string GuardTable = "\"AuditLogs\"";

    public AuditInterceptor(IHttpContextAccessor accessor, IServiceScopeFactory scopeFactory)
    {
        _accessor = accessor;
        _scopeFactory = scopeFactory;
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand c, CommandEventData e, InterceptionResult<DbDataReader> r) { Begin(c); return r; }
    public override InterceptionResult<int> NonQueryExecuting(DbCommand c, CommandEventData e, InterceptionResult<int> r) { Begin(c); return r; }
    public override InterceptionResult<object> ScalarExecuting(DbCommand c, CommandEventData e, InterceptionResult<object> r) { Begin(c); return r; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand c, CommandEventData e, InterceptionResult<DbDataReader> r, CancellationToken ct = default) { Begin(c); return base.ReaderExecutingAsync(c, e, r, ct); }
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand c, CommandEventData e, InterceptionResult<int> r, CancellationToken ct = default) { Begin(c); return base.NonQueryExecutingAsync(c, e, r, ct); }
    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand c, CommandEventData e, InterceptionResult<object> r, CancellationToken ct = default) { Begin(c); return base.ScalarExecutingAsync(c, e, r, ct); }

    public override DbDataReader ReaderExecuted(DbCommand c, CommandExecutedEventData e, DbDataReader r) { End(c); return r; }
    public override int NonQueryExecuted(DbCommand c, CommandExecutedEventData e, int r) { End(c, r); return r; }
    public override object? ScalarExecuted(DbCommand c, CommandExecutedEventData e, object? r) { End(c); return r; }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand c, CommandExecutedEventData e, DbDataReader r, CancellationToken ct = default) { End(c); return base.ReaderExecutedAsync(c, e, r, ct); }
    public override ValueTask<int> NonQueryExecutedAsync(DbCommand c, CommandExecutedEventData e, int r, CancellationToken ct = default) { End(c, r); return base.NonQueryExecutedAsync(c, e, r, ct); }
    public override ValueTask<object?> ScalarExecutedAsync(DbCommand c, CommandExecutedEventData e, object? r, CancellationToken ct = default) { End(c); return base.ScalarExecutedAsync(c, e, r, ct); }

    public override void CommandFailed(DbCommand c, CommandErrorEventData e) { End(c, error: e.Exception); }
    public override Task CommandFailedAsync(DbCommand c, CommandErrorEventData e, CancellationToken ct = default) { End(c, error: e.Exception); return Task.CompletedTask; }

    private void Begin(DbCommand c)
    {
        if (c.CommandText.Contains(GuardTable)) { _watch.Value = null; return; }
        if (c.CommandText.Contains("CREATE TABLE") || c.CommandText.Contains("ALTER TABLE")) { _watch.Value = null; return; }
        _watch.Value = Stopwatch.StartNew();
    }

    private void End(DbCommand c, int? rows = null, Exception? error = null)
    {
        var w = _watch.Value;
        _watch.Value = null;
        if (w is null) return;
        w.Stop();

        var ctx = _accessor.HttpContext;
        var entry = new AuditLog
        {
            At = DateTime.UtcNow,
            Ip = ctx?.Items["ClientIp"] as string ?? "unknown",
            Role = ctx?.Items["Role"] as string,
            Method = ctx?.Request.Method,
            Path = ctx?.Request.Path.Value,
            Sql = Truncate(c.CommandText, 4000),
            DurationMs = (int)w.ElapsedMilliseconds,
            Rows = rows,
            Success = error is null,
            Error = error is null ? null : Truncate(error.Message, 500)
        };

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AuditLogs.Add(entry);
            db.SaveChanges();
        }
        catch { /* аудит не должен ронять бизнес-запрос */ }
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";
}