using Microsoft.EntityFrameworkCore;
using MiniCrm.Data;
using MiniCrm.Services;
using MiniCrm.Middleware;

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

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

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