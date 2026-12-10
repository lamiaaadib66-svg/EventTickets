using EventTickets.Core.Data;
using EventTickets.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace EventTickets.Core.Services;

public record EventStat(string Title, int Sold, int Capacity, decimal Revenue)
{
    public double Rate => Capacity == 0 ? 0 : (double)Sold / Capacity;
}
public record DayStat(DateTime Day, decimal Amount, int Tickets);
public record DashboardData(decimal Revenue, int TicketsSold, int Reservations, int Customers, int ActiveEvents,
    double FillRate, List<EventStat> TopEvents, List<DayStat> Sales);

public enum AlertLevel { Info, Attention, Critique }
public record AlertItem(AlertLevel Level, string Title, string Message);

public class DashboardService(IDbContextFactory<AppDbContext> factory)
{
    public async Task<DashboardData> GetAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var cats = await db.SeatCategories.AsNoTrackingWithIdentityResolution().Include(c => c.Event).ToListAsync();
        // Places vendues = quota - disponible (les annulations restituent les places).
        var stats = cats.GroupBy(c => c.Event!).Select(g => new EventStat(g.Key.Title,
            g.Sum(c => c.TotalQuantity - c.AvailableQuantity), g.Sum(c => c.TotalQuantity),
            g.Sum(c => (c.TotalQuantity - c.AvailableQuantity) * c.Price))).ToList();

        var paid = (await db.Payments.Where(p => p.Status == PaymentStatus.Paye).Select(p => p.Amount).ToListAsync()).Sum();
        var since = DateTime.Today.AddDays(-13);
        var recent = await db.Reservations.AsNoTracking()
            .Where(r => r.Date >= since && r.Status != ReservationStatus.Annulee)
            .Select(r => new { r.Date, r.TotalAmount, N = r.Tickets.Count }).ToListAsync();
        var days = Enumerable.Range(0, 14).Select(i => since.AddDays(i)).Select(d =>
            new DayStat(d, recent.Where(r => r.Date.Date == d).Sum(r => r.TotalAmount), recent.Where(r => r.Date.Date == d).Sum(r => r.N))).ToList();

        var sold = stats.Sum(s => s.Sold); var cap = stats.Sum(s => s.Capacity);
        return new DashboardData(paid, sold,
            await db.Reservations.CountAsync(r => r.Status != ReservationStatus.Annulee),
            await db.Customers.CountAsync(),
            await db.Events.CountAsync(e => e.Status == EventStatus.Publie && e.EndDate >= DateTime.Now),
            cap == 0 ? 0 : (double)sold / cap,
            stats.OrderByDescending(s => s.Sold).Take(5).ToList(), days);
    }

    public async Task<List<AlertItem>> GetAlertsAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var now = DateTime.Now;
        var alerts = new List<AlertItem>();

        var cats = await db.SeatCategories.AsNoTracking().Include(c => c.Event)
            .Where(c => c.Event!.Status == EventStatus.Publie && c.Event.EndDate >= now).ToListAsync();
        foreach (var c in cats)
        {
            var name = $"{c.Event!.Title} – {c.Label}";
            if (c.TotalQuantity > 0 && c.AvailableQuantity == 0)
                alerts.Add(new(AlertLevel.Critique, "Complet", $"{name} : toutes les places sont vendues."));
            else if (c.TotalQuantity > 0 && (c.AvailableQuantity <= 5 || c.AvailableQuantity <= c.TotalQuantity * 0.10))
                alerts.Add(new(AlertLevel.Attention, "Bientôt complet", $"{name} : il reste {c.AvailableQuantity}/{c.TotalQuantity} place(s)."));
        }

        foreach (var e in await db.Events.AsNoTracking().Where(e => e.Status == EventStatus.Publie).ToListAsync())
        {
            if (e.StartDate > now && e.StartDate <= now.AddDays(3))
                alerts.Add(new(AlertLevel.Info, "Événement proche", $"{e.Title} commence le {e.StartDate:dd/MM/yyyy HH:mm}."));
            if (e.EndDate < now)
                alerts.Add(new(AlertLevel.Info, "À clôturer", $"{e.Title} est terminé : passez-le au statut « Termine »."));
        }

        var limit = now.AddHours(-24);
        var pending = await db.Reservations.AsNoTracking().Include(r => r.Customer)
            .Where(r => r.Status == ReservationStatus.EnAttente && r.Date < limit).ToListAsync();
        foreach (var r in pending)
            alerts.Add(new(AlertLevel.Attention, "Réservation non payée", $"{r.Reference} ({r.Customer?.FullName}) attend un paiement depuis le {r.Date:dd/MM/yyyy HH:mm}."));

        return alerts.OrderByDescending(a => a.Level).ToList();
    }
}
