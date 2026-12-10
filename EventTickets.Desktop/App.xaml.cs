using System.Windows;
using EventTickets.Core.Data;
using EventTickets.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace EventTickets.Desktop;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(System.IO.Path.Combine(AppPaths.LogsDir, "desktop-.log"), rollingInterval: RollingInterval.Day)
            .CreateLogger();

        DispatcherUnhandledException += (_, a) =>
        {
            Log.Error(a.Exception, "Exception non gérée");
            MessageBox.Show(a.Exception.Message, "Erreur", MessageBoxButton.OK, MessageBoxImage.Error);
            a.Handled = true;
        };

        try
        {
            var cfg = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory).AddJsonFile("appsettings.json", optional: true).Build();
            var smtp = cfg.GetSection("Smtp").Get<SmtpSettings>() ?? new SmtpSettings();

            var sc = new ServiceCollection();
            sc.AddLogging(b => b.AddSerilog(dispose: false));
            sc.AddTicketingCore(smtp);
            Services = sc.BuildServiceProvider();

            await DbInitializer.InitializeAsync(Services.GetRequiredService<IDbContextFactory<AppDbContext>>());
            await Services.GetRequiredService<EmailWorker>().StartAsync(CancellationToken.None); // envoi d'e-mails en arrière-plan

            var login = new LoginWindow();
            if (login.ShowDialog() == true && login.LoggedUser != null)
            {
                var main = new MainWindow(login.LoggedUser);
                MainWindow = main;
                ShutdownMode = ShutdownMode.OnMainWindowClose;
                main.Show();
            }
            else Shutdown();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Démarrage impossible");
            MessageBox.Show(ex.Message, "Démarrage impossible", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
