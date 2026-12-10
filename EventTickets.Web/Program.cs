using EventTickets.Core.Data;
using EventTickets.Core.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Serilog;
using Serilog.Events;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .WriteTo.Console()
    .WriteTo.File(Path.Combine(AppPaths.LogsDir, "web-.log"), rollingInterval: RollingInterval.Day)
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

builder.Services.AddTicketingCore(builder.Configuration.GetSection("Smtp").Get<SmtpSettings>() ?? new SmtpSettings());
builder.Services.AddControllersWithViews();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/Login";
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
        o.SlidingExpiration = true;
    });

var app = builder.Build();
await DbInitializer.InitializeAsync(app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>());

if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Events/Error");
app.UseStaticFiles();
// Les images envoyées depuis le back-office sont servies sur /uploads
app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(AppPaths.UploadsDir), RequestPath = "/uploads" });
app.UseSerilogRequestLogging();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Events}/{action=Index}/{id?}");
app.Run();
