using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;

namespace EventTickets.Desktop;

public static class Ui
{
    private static readonly Dictionary<string, string> Labels = new()
    {
        ["Id"] = "N°", ["Title"] = "Titre", ["Description"] = "Description", ["Type"] = "Type", ["Venue"] = "Lieu",
        ["StartDate"] = "Début", ["EndDate"] = "Fin", ["ImagePath"] = "Image", ["Status"] = "Statut",
        ["OrganizerId"] = "Organisateur", ["OrganizerName"] = "Organisateur", ["FirstName"] = "Prénom", ["LastName"] = "Nom",
        ["Email"] = "E-mail", ["Phone"] = "Téléphone", ["Role"] = "Rôle", ["IsActive"] = "Actif", ["NewPassword"] = "Mot de passe",
        ["Name"] = "Nom", ["Contact"] = "Contact", ["Label"] = "Libellé", ["Price"] = "Prix (MAD)",
        ["TotalQuantity"] = "Quantité totale", ["AvailableQuantity"] = "Disponible", ["SalesOpen"] = "Vente ouverte",
        ["EventId"] = "Événement", ["EventTitle"] = "Événement", ["Date"] = "Date", ["TotalAmount"] = "Montant (MAD)",
        ["CustomerId"] = "Client", ["CustomerName"] = "Client", ["Amount"] = "Montant (MAD)", ["Method"] = "Mode",
        ["ReservationId"] = "Réservation", ["CreatedAt"] = "Inscrit le", ["Reference"] = "Référence", ["Code"] = "Code",
        ["IsUsed"] = "Utilisé", ["PaidAmount"] = "Payé (MAD)", ["Level"] = "Niveau", ["Message"] = "Message"
    };
    public static string L(string name) => Labels.TryGetValue(name, out var v) ? v : name;

    public static Button Btn(string text, Action onClick)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 6) };
        b.Click += (_, _) => onClick();
        return b;
    }

    /// <summary>Exécute une action asynchrone en affichant les erreurs dans une boîte de dialogue.</summary>
    public static async void Run(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { Error(ex); }
    }

    public static void Error(Exception ex)
    {
        var msg = ex is DbUpdateException du ? (du.InnerException?.Message ?? du.Message) : ex.Message;
        if (msg.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase)) msg = "Cette valeur existe déjà (e-mail ou code en doublon).";
        if (msg.Contains("FOREIGN KEY", StringComparison.OrdinalIgnoreCase)) msg = "Opération impossible : des données liées existent (réservations, événements…).";
        Serilog.Log.Warning(ex, "Erreur interface");
        MessageBox.Show(msg, "Erreur", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    public static void Info(string msg) => MessageBox.Show(msg, "Information", MessageBoxButton.OK, MessageBoxImage.Information);
    public static bool Confirm(string msg) => MessageBox.Show(msg, "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
}
