using System.Windows;
using System.Windows.Controls;
using EventTickets.Core.Models;
using EventTickets.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EventTickets.Desktop;

public class MainWindow : Window
{
    private record Nav(string Title, UserRole[] Roles, Func<UIElement> Create);

    public MainWindow(User user)
    {
        Title = $"Billetterie — {user.FirstName} {user.LastName} ({user.Role})";
        Width = 1320;
        Height = 800;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var sp = App.Services;
        var admin = new[] { UserRole.Admin };
        var staff = new[] { UserRole.Admin, UserRole.Organisateur };
        var all = new[] { UserRole.Admin, UserRole.Organisateur, UserRole.Agent };

        var menu = new List<Nav>
        {
            new("Tableau de bord", staff, () => new DashboardView(sp.GetRequiredService<DashboardService>())),
            new("Événements", staff, () => new CrudView(Sources.Events(sp))),
            new("Catégories de places", staff, () => new CrudView(Sources.Categories(sp))),
            new("Réservations", all, () => new CrudView(Sources.Reservations(sp))),
            new("Paiements", staff, () => new CrudView(Sources.Payments(sp))),
            new("Contrôle d'accès", all, () => new AccessControlView(sp.GetRequiredService<TicketingService>())),
            new("Alertes", staff, () => new AlertsView(sp.GetRequiredService<DashboardService>())),
            new("Clients", all, () => new CrudView(Sources.Customers(sp))),
            new("Organisateurs", admin, () => new CrudView(Sources.Organizers(sp))),
            new("Employés / utilisateurs", admin, () => new CrudView(Sources.Users(sp)))
        }.Where(n => n.Roles.Contains(user.Role)).ToList();

        var host = new ContentControl();
        var list = new ListBox { ItemsSource = menu, DisplayMemberPath = "Title", FontSize = 14, BorderThickness = new Thickness(0), Padding = new Thickness(0, 8, 0, 8) };
        list.SelectionChanged += (_, _) => { if (list.SelectedItem is Nav n) host.Content = n.Create(); };

        var quit = new Button { Content = "Quitter", Margin = new Thickness(10), Padding = new Thickness(8, 6, 8, 6) };
        quit.Click += (_, _) => Close();

        var side = new DockPanel { Width = 220 };
        DockPanel.SetDock(quit, Dock.Bottom);
        side.Children.Add(quit);
        side.Children.Add(list);

        var root = new DockPanel();
        DockPanel.SetDock(side, Dock.Left);
        root.Children.Add(side);
        root.Children.Add(host);
        Content = root;

        list.SelectedIndex = 0;
    }
}
