using EventTickets.Core.Models;
using EventTickets.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace EventTickets.Core.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IDbContextFactory<AppDbContext> factory)
    {
        await using var db = await factory.CreateDbContextAsync();
        await db.Database.EnsureCreatedAsync();
        if (await db.Users.AnyAsync()) return;

        db.Users.AddRange(
            new User { FirstName = "Admin", LastName = "Système", Email = "admin@events.com", Role = UserRole.Admin, PasswordHash = AuthService.Hash("Admin123!") },
            new User { FirstName = "Sara", LastName = "Organisatrice", Email = "organisateur@events.com", Role = UserRole.Organisateur, PasswordHash = AuthService.Hash("Org12345!") },
            new User { FirstName = "Yassine", LastName = "Contrôle", Email = "agent@events.com", Role = UserRole.Agent, PasswordHash = AuthService.Hash("Agent123!") });

        db.Customers.Add(new Customer { FirstName = "Client", LastName = "Test", Email = "client@test.com", Phone = "0600000000", PasswordHash = AuthService.Hash("Client123!") });

        var org1 = new Organizer { Name = "Atlas Productions", Contact = "Karim Alaoui", Email = "contact@atlas-prod.example" };
        var org2 = new Organizer { Name = "Théâtre Royal", Contact = "Leila Bennani", Email = "billetterie@theatre.example" };
        db.Organizers.AddRange(org1, org2);

        var now = DateTime.Today;
        db.Events.AddRange(
            Ev("Nuit du Jazz", "Concert", "Palais des Congrès, Marrakech", now.AddDays(12).AddHours(20), 3, org1,
               "Une soirée jazz avec quatre formations internationales.", ("Standard", 250m, 300), ("VIP", 600m, 60), ("Gold", 900m, 20)),
            Ev("Le Malade imaginaire", "Théâtre", "Théâtre Royal, Marrakech", now.AddDays(5).AddHours(19), 2, org2,
               "La comédie de Molière dans une mise en scène contemporaine.", ("Parterre", 120m, 150), ("Balcon", 180m, 50)),
            Ev(".NET Conf Maroc", "Conférence", "Centre de conférences, Casablanca", now.AddDays(30).AddHours(9), 8, org1,
               "Une journée de conférences sur .NET, Azure et l'IA.", ("Étudiant", 80m, 200), ("Professionnel", 350m, 150)),
            Ev("Festival Gnawa (brouillon)", "Concert", "Essaouira", now.AddDays(90).AddHours(18), 5, org1,
               "Événement en préparation.", ("Pass journée", 200m, 500)));
        await db.SaveChangesAsync();
    }

    private static Event Ev(string title, string type, string venue, DateTime start, int hours, Organizer org, string desc,
        params (string label, decimal price, int qty)[] cats) => new()
    {
        Title = title, Type = type, Venue = venue, StartDate = start, EndDate = start.AddHours(hours), Organizer = org,
        Description = desc, Status = title.Contains("brouillon") ? EventStatus.Brouillon : EventStatus.Publie,
        Categories = cats.Select(c => new SeatCategory { Label = c.label, Price = c.price, TotalQuantity = c.qty, AvailableQuantity = c.qty }).ToList()
    };
}
