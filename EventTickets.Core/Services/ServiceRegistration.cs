using EventTickets.Core.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventTickets.Core.Services;

public static class ServiceRegistration
{
    public static IServiceCollection AddTicketingCore(this IServiceCollection s, SmtpSettings smtp)
    {
        s.AddDbContextFactory<AppDbContext>(o => o.UseSqlite($"Data Source={AppPaths.DbFile};Default Timeout=30"));
        s.AddSingleton(smtp);
        s.AddSingleton<EmailQueue>();
        s.AddSingleton<EmailWorker>();
        s.AddHostedService(sp => sp.GetRequiredService<EmailWorker>()); // démarré automatiquement par ASP.NET ; à la main dans WPF
        s.AddSingleton<PdfService>();
        s.AddSingleton<AuthService>();
        s.AddSingleton<TicketingService>();
        s.AddSingleton<DashboardService>();
        return s;
    }
}
