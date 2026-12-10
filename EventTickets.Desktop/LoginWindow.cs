using System.Windows;
using System.Windows.Controls;
using EventTickets.Core.Models;
using EventTickets.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EventTickets.Desktop;

public class LoginWindow : Window
{
    private readonly TextBox _email = new() { Text = "admin@events.com", Padding = new Thickness(6) };
    private readonly PasswordBox _password = new() { Padding = new Thickness(6) };
    public User? LoggedUser { get; private set; }

    public LoginWindow()
    {
        Title = "Billetterie — Back-office";
        Width = 380;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var panel = new StackPanel { Margin = new Thickness(24) };
        panel.Children.Add(new TextBlock { Text = "Connexion", FontSize = 24, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 16) });
        panel.Children.Add(new TextBlock { Text = "E-mail" });
        panel.Children.Add(_email);
        panel.Children.Add(new TextBlock { Text = "Mot de passe", Margin = new Thickness(0, 10, 0, 0) });
        panel.Children.Add(_password);
        var login = new Button { Content = "Se connecter", IsDefault = true, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 18, 0, 0) };
        login.Click += (_, _) => Ui.Run(LoginAsync);
        panel.Children.Add(login);
        panel.Children.Add(new TextBlock { Text = "Compte de démonstration : admin@events.com / Admin123!", Foreground = System.Windows.Media.Brushes.Gray, FontSize = 11, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap });
        Content = panel;
        Loaded += (_, _) => _password.Focus();
    }

    private async Task LoginAsync()
    {
        var u = await App.Services.GetRequiredService<AuthService>().LoginUserAsync(_email.Text, _password.Password);
        if (u == null)
        {
            MessageBox.Show("E-mail ou mot de passe incorrect, ou compte désactivé.", "Connexion refusée", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        LoggedUser = u;
        DialogResult = true;
    }
}
