using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using EventTickets.Core.Services;

namespace EventTickets.Desktop;

public class AlertsView : UserControl
{
    private readonly DashboardService _svc;
    private readonly DataGrid _grid = new() { IsReadOnly = true, AutoGenerateColumns = false, HeadersVisibility = DataGridHeadersVisibility.Column, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal };
    private readonly TextBlock _count = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };

    public AlertsView(DashboardService svc)
    {
        _svc = svc;
        _grid.Columns.Add(new DataGridTextColumn { Header = "Niveau", Binding = new System.Windows.Data.Binding("Level"), Width = 100 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Alerte", Binding = new System.Windows.Data.Binding("Title"), Width = 180 });
        _grid.Columns.Add(new DataGridTextColumn { Header = "Détail", Binding = new System.Windows.Data.Binding("Message"), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        _grid.LoadingRow += (_, e) =>
        {
            if (e.Row.Item is AlertItem a)
                e.Row.Background = a.Level switch
                {
                    AlertLevel.Critique => new SolidColorBrush(Color.FromRgb(250, 215, 212)),
                    AlertLevel.Attention => new SolidColorBrush(Color.FromRgb(253, 236, 200)),
                    _ => Brushes.White
                };
        };

        var header = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        header.Children.Add(new TextBlock { Text = "Alertes", FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 20, 0), VerticalAlignment = VerticalAlignment.Center });
        header.Children.Add(Ui.Btn("Actualiser", () => Ui.Run(LoadAsync)));
        header.Children.Add(_count);

        var root = new DockPanel { Margin = new Thickness(12) };
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);
        root.Children.Add(_grid);
        Content = root;

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };   // rafraîchissement automatique
        timer.Tick += (_, _) => Ui.Run(LoadAsync);
        Loaded += (_, _) => { Ui.Run(LoadAsync); timer.Start(); };
        Unloaded += (_, _) => timer.Stop();
    }

    private async Task LoadAsync()
    {
        var alerts = await _svc.GetAlertsAsync();
        _grid.ItemsSource = alerts;
        _count.Text = alerts.Count == 0 ? "Aucune alerte : tout est en ordre." : $"{alerts.Count} alerte(s)";
    }
}
