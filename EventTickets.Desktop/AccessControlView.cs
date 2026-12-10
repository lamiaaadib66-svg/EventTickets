using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using EventTickets.Core.Services;

namespace EventTickets.Desktop;

/// <summary>Contrôle d'accès : un lecteur de QR Code USB « tape » le code puis Entrée ; la saisie manuelle fonctionne aussi.</summary>
public class AccessControlView : UserControl
{
    private readonly TicketingService _svc;
    private readonly TextBox _code = new() { FontSize = 22, Padding = new Thickness(8), Width = 420, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly Border _result = new() { Padding = new Thickness(20), Margin = new Thickness(0, 16, 0, 16), MinHeight = 110, Background = Brushes.WhiteSmoke };
    private readonly TextBlock _resultText = new() { FontSize = 20, TextWrapping = TextWrapping.Wrap };
    private readonly ListBox _history = new() { Height = 220 };

    public AccessControlView(TicketingService svc)
    {
        _svc = svc;
        _result.Child = _resultText;
        _resultText.Text = "En attente d'un billet…";
        _code.KeyDown += (_, e) => { if (e.Key == Key.Enter) Ui.Run(ScanAsync); };

        var root = new StackPanel { Margin = new Thickness(16) };
        root.Children.Add(new TextBlock { Text = "Contrôle d'accès", FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) });
        root.Children.Add(new TextBlock { Text = "Scannez le QR Code (ou saisissez le code) puis appuyez sur Entrée :" });
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        row.Children.Add(_code);
        row.Children.Add(new Button { Content = "Valider", Padding = new Thickness(18, 8, 18, 8), Margin = new Thickness(10, 0, 0, 0), Command = null });
        ((Button)row.Children[1]).Click += (_, _) => Ui.Run(ScanAsync);
        root.Children.Add(row);
        root.Children.Add(_result);
        root.Children.Add(new TextBlock { Text = "Derniers contrôles", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
        root.Children.Add(_history);
        Content = root;
        Loaded += (_, _) => _code.Focus();
    }

    private async Task ScanAsync()
    {
        var code = _code.Text.Trim();
        if (code.Length == 0) return;
        var r = await _svc.ValidateTicketAsync(code);
        _result.Background = r.Outcome == ScanOutcome.Valide
            ? new SolidColorBrush(Color.FromRgb(200, 235, 215))
            : new SolidColorBrush(Color.FromRgb(250, 205, 200));
        _resultText.Text = (r.Outcome == ScanOutcome.Valide ? "✔ " : "✖ ") + r.Message;
        _history.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {code}  →  {r.Outcome}");
        _code.Clear();
        _code.Focus();
    }
}
