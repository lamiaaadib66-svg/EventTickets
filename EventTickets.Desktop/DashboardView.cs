using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using EventTickets.Core.Services;

namespace EventTickets.Desktop;

public class DashboardView : UserControl
{
    private readonly DashboardService _svc;
    private readonly StackPanel _body = new();

    public DashboardView(DashboardService svc)
    {
        _svc = svc;
        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        header.Children.Add(new TextBlock { Text = "Tableau de bord", FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center });
        header.Children.Add(Ui.Btn("Actualiser", () => Ui.Run(LoadAsync)));
        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(header);
        root.Children.Add(_body);
        Content = new ScrollViewer { Content = root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Loaded += (_, _) => Ui.Run(LoadAsync);
    }

    private async Task LoadAsync()
    {
        var d = await _svc.GetAsync();
        _body.Children.Clear();

        var cards = new WrapPanel();
        cards.Children.Add(Card("Chiffre d'affaires", Fmt.Money(d.Revenue)));
        cards.Children.Add(Card("Billets vendus", d.TicketsSold.ToString()));
        cards.Children.Add(Card("Taux de remplissage", d.FillRate.ToString("P0")));
        cards.Children.Add(Card("Réservations actives", d.Reservations.ToString()));
        cards.Children.Add(Card("Événements en vente", d.ActiveEvents.ToString()));
        cards.Children.Add(Card("Clients", d.Customers.ToString()));
        _body.Children.Add(cards);

        _body.Children.Add(Title("Événements les plus vendus"));
        if (d.TopEvents.Count == 0) _body.Children.Add(new TextBlock { Text = "Aucune donnée." });
        foreach (var e in d.TopEvents)
        {
            var row = new Grid { Margin = new Thickness(0, 3, 0, 3) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(260) });
            row.Children.Add(new TextBlock { Text = e.Title, VerticalAlignment = VerticalAlignment.Center });
            var bar = new ProgressBar { Minimum = 0, Maximum = 100, Value = e.Rate * 100, Height = 16, Margin = new Thickness(0, 0, 12, 0) };
            Grid.SetColumn(bar, 1);
            row.Children.Add(bar);
            var txt = new TextBlock { Text = $"{e.Sold}/{e.Capacity} ({e.Rate:P0}) — {Fmt.Money(e.Revenue)}", VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(txt, 2);
            row.Children.Add(txt);
            _body.Children.Add(row);
        }

        _body.Children.Add(Title("Ventes des 14 derniers jours"));
        var max = d.Sales.Count == 0 ? 0 : d.Sales.Max(s => s.Amount);
        foreach (var s in d.Sales)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
            row.Children.Add(new TextBlock { Text = s.Day.ToString("ddd dd/MM", Fmt.Fr), Width = 90 });
            row.Children.Add(new Border { Width = max == 0 ? 2 : Math.Max(2, (double)(s.Amount / max) * 420), Height = 14, Background = Brushes.SteelBlue, Margin = new Thickness(0, 0, 10, 0) });
            row.Children.Add(new TextBlock { Text = $"{Fmt.Money(s.Amount)} · {s.Tickets} billet(s)" });
            _body.Children.Add(row);
        }
    }

    private static TextBlock Title(string t) => new() { Text = t, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 22, 0, 8) };

    private static Border Card(string title, string value)
    {
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock { Text = title, Foreground = Brushes.DimGray });
        sp.Children.Add(new TextBlock { Text = value, FontSize = 24, FontWeight = FontWeights.SemiBold });
        return new Border { Child = sp, Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 0, 12, 12), MinWidth = 190, BorderBrush = Brushes.LightGray, BorderThickness = new Thickness(1), Background = Brushes.White };
    }
}
