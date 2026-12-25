using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Services;
using MiniCrm.Middleware;
using Microsoft.AspNetCore.HttpOverrides;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddScoped<ExcelImportService>();
builder.Services.AddScoped<FunnelService>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditInterceptor>();

builder.Services.AddDbContext<AppDbContext>((sp, o) =>
{
    o.UseNpgsql(builder.Configuration.GetConnectionString("Default"));
    o.AddInterceptors(sp.GetRequiredService<AuditInterceptor>());
});

builder.Services.AddAuthentication("IpAuth")
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions,
               MiniCrm.Middleware.IpAuthHandler>("IpAuth", null);

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", p => p.RequireRole("admin"));
    options.AddPolicy("ClientOrAdmin", p => p.RequireRole("client", "admin"));
});

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12));
    o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.65.0"), 24));
    o.ForwardLimit = 1;
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    if (!db.AccessIps.Any())
    {
        db.AccessIps.AddRange(
            new MiniCrm.Models.AccessIp
            {
                Id = 100, Ip = "::1", Role = "admin",
                Device = "ВМ (IPv6 localhost)", Comment = "Авто-сид",
                AddedAt = DateTime.UtcNow
            },
            new MiniCrm.Models.AccessIp
            {
                Id = 101, Ip = "127.0.0.1", Role = "admin",
                Device = "ВМ (IPv4 localhost)", Comment = "Авто-сид",
                AddedAt = DateTime.UtcNow
            },
            new MiniCrm.Models.AccessIp
            {
                Id = 102, Ip = "192.168.65.1", Role = "admin",
                Device = "Docker Desktop Gateway", Comment = "Авто-сид для Docker",
                AddedAt = DateTime.UtcNow
            }
        );
        db.SaveChanges();
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseRouting();

app.UseMiddleware<IpRoleMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();