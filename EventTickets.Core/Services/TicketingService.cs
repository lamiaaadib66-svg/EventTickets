using EventTickets.Core.Data;
using EventTickets.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTickets.Core.Services;

public enum ScanOutcome { Valide, Inconnu, DejaUtilise, Annule, NonPaye }
public record ScanResult(ScanOutcome Outcome, string Message);

public class TicketingService(IDbContextFactory<AppDbContext> factory, PdfService pdf, EmailQueue mail, ILogger<TicketingService> log)
{
    private static string NewCode() => "TKT-" + Guid.NewGuid().ToString("N")[..16].ToUpperInvariant();

    // ---------- Catalogue (front-office) ----------

    public async Task<PagedResult<Event>> SearchEventsAsync(string? q, string? type, DateTime? from, DateTime? to,
        decimal? maxPrice, string? sort, int page, int size)
    {
        await using var db = await factory.CreateDbContextAsync();
        var now = DateTime.Now;
        var query = db.Events.AsNoTracking().Include(e => e.Organizer).Include(e => e.Categories)
            .Where(e => e.Status == EventStatus.Publie && e.EndDate >= now);

        if (!string.IsNullOrWhiteSpace(q))
        {
            var p = $"%{q.Trim()}%";
            query = query.Where(e => EF.Functions.Like(e.Title, p) || EF.Functions.Like(e.Venue, p) || EF.Functions.Like(e.Description, p));
        }
        if (!string.IsNullOrWhiteSpace(type)) query = query.Where(e => e.Type == type);
        if (from.HasValue) query = query.Where(e => e.StartDate >= from.Value);
        if (to.HasValue) { var end = to.Value.Date.AddDays(1); query = query.Where(e => e.StartDate < end); }
        if (maxPrice.HasValue) { var mp = maxPrice.Value; query = query.Where(e => e.Categories.Any(c => c.Price <= mp)); }

        query = sort switch
        {
            "title" => query.OrderBy(e => e.Title),
            "price" => query.OrderBy(e => e.Categories.Min(c => (decimal?)c.Price)),
            _ => query.OrderBy(e => e.StartDate)
        };
        return await query.ToPagedAsync(page, size);
    }

    public async Task<List<string>> GetEventTypesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Events.Where(e => e.Status == EventStatus.Publie).Select(e => e.Type).Distinct().OrderBy(t => t).ToListAsync();
    }

    public async Task<Event?> GetEventAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Events.AsNoTracking().Include(e => e.Organizer)
            .Include(e => e.Categories.OrderBy(c => c.Price)).FirstOrDefaultAsync(e => e.Id == id);
    }

    public async Task<List<SeatCategory>> GetSellableCategoriesAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var now = DateTime.Now;
        return await db.SeatCategories.AsNoTracking().Include(c => c.Event)
            .Where(c => c.SalesOpen && c.AvailableQuantity > 0 && c.Event!.Status == EventStatus.Publie && c.Event.StartDate > now)
            .OrderBy(c => c.Event!.StartDate).ToListAsync();
    }

    // ---------- Achat ----------

    /// <param name="method">null = réservation « en attente » (paiement plus tard, ex. guichet).</param>
    public async Task<Reservation> PurchaseAsync(int customerId, Dictionary<int, int> items, PaymentMethod? method, bool sendEmail = true)
    {
        items = items.Where(kv => kv.Value > 0).ToDictionary(kv => kv.Key, kv => kv.Value);
        if (items.Count == 0) throw new InvalidOperationException("Sélectionnez au moins un billet.");
        if (items.Values.Any(q => q > 10)) throw new InvalidOperationException("Maximum 10 billets par catégorie et par commande.");

        int reservationId;
        await using (var db = await factory.CreateDbContextAsync())
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            var ids = items.Keys.ToList();
            var cats = await db.SeatCategories.AsNoTracking().Include(c => c.Event).Where(c => ids.Contains(c.Id)).ToListAsync();
            if (cats.Count != ids.Count) throw new InvalidOperationException("Catégorie de places introuvable.");

            var res = new Reservation
            {
                Date = DateTime.Now, CustomerId = customerId,
                Status = method.HasValue ? ReservationStatus.Confirmee : ReservationStatus.EnAttente
            };

            foreach (var c in cats)
            {
                var qty = items[c.Id];
                var label = $"« {c.Event!.Title} – {c.Label} »";
                if (c.Event.Status != EventStatus.Publie || !c.SalesOpen || c.Event.StartDate <= DateTime.Now)
                    throw new InvalidOperationException($"La vente est fermée pour {label}.");

                // Décrément atomique : échoue si le stock est insuffisant (pas de survente).
                var ok = await db.SeatCategories.Where(x => x.Id == c.Id && x.AvailableQuantity >= qty)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.AvailableQuantity, x => x.AvailableQuantity - qty));
                if (ok == 0) throw new InvalidOperationException($"Plus assez de places pour {label}.");

                for (var i = 0; i < qty; i++) res.Tickets.Add(new Ticket { Code = NewCode(), SeatCategoryId = c.Id });
                res.TotalAmount += c.Price * qty;
            }

            if (method.HasValue)
                res.Payments.Add(new Payment { Date = DateTime.Now, Amount = res.TotalAmount, Method = method.Value, Status = PaymentStatus.Paye });

            db.Reservations.Add(res);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            reservationId = res.Id;
            log.LogInformation("Réservation {Id} créée : client {Customer}, {N} billet(s), {Total} MAD",
                res.Id, customerId, res.Tickets.Count, res.TotalAmount);
        }

        if (sendEmail) await SendConfirmationAsync(reservationId);
        return (await GetReservationAsync(reservationId))!;
    }

    public async Task<Reservation?> GetReservationAsync(int id, int? customerId = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var r = await db.Reservations.AsNoTrackingWithIdentityResolution().Include(x => x.Customer).Include(x => x.Payments)
            .Include(x => x.Tickets).ThenInclude(t => t.SeatCategory).ThenInclude(c => c!.Event)
            .FirstOrDefaultAsync(x => x.Id == id);
        return r != null && customerId.HasValue && r.CustomerId != customerId ? null : r;
    }

    public async Task<PagedResult<Reservation>> GetCustomerReservationsAsync(int customerId, int page, int size)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Reservations.AsNoTracking().Include(r => r.Tickets).ThenInclude(t => t.SeatCategory).ThenInclude(c => c!.Event)
            .Where(r => r.CustomerId == customerId).OrderByDescending(r => r.Date).ToPagedAsync(page, size);
    }

    public async Task<byte[]> GetPdfAsync(int reservationId, int? customerId = null)
    {
        var r = await GetReservationAsync(reservationId, customerId) ?? throw new InvalidOperationException("Réservation introuvable.");
        if (r.Status == ReservationStatus.EnAttente) throw new InvalidOperationException("Le billet sera disponible après paiement.");
        if (r.Status == ReservationStatus.Annulee) throw new InvalidOperationException("Réservation annulée.");
        return pdf.CreateTicketsPdf(r);
    }

    // ---------- Paiement / annulation ----------

    public async Task AddPaymentAsync(int reservationId, decimal amount, PaymentMethod method)
    {
        await using var db = await factory.CreateDbContextAsync();
        var r = await db.Reservations.Include(x => x.Payments).FirstOrDefaultAsync(x => x.Id == reservationId)
                ?? throw new InvalidOperationException("Réservation introuvable.");
        if (r.Status is ReservationStatus.Annulee) throw new InvalidOperationException("Réservation annulée.");
        r.Payments.Add(new Payment { Amount = amount, Method = method, Status = PaymentStatus.Paye, Date = DateTime.Now });
        if (r.Status == ReservationStatus.EnAttente && r.Payments.Where(p => p.Status == PaymentStatus.Paye).Sum(p => p.Amount) >= r.TotalAmount)
            r.Status = ReservationStatus.Confirmee;
        await db.SaveChangesAsync();
        log.LogInformation("Paiement de {Amount} MAD enregistré sur la réservation {Id}", amount, reservationId);
        if (r.Status == ReservationStatus.Confirmee) await SendConfirmationAsync(reservationId);
    }

    public async Task RefundPaymentAsync(int paymentId)
    {
        await using var db = await factory.CreateDbContextAsync();
        var p = await db.Payments.FindAsync(paymentId) ?? throw new InvalidOperationException("Paiement introuvable.");
        p.Status = PaymentStatus.Rembourse;
        await db.SaveChangesAsync();
        log.LogInformation("Paiement {Id} remboursé", paymentId);
    }

    public async Task CancelReservationAsync(int reservationId, int? customerId = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        var r = await db.Reservations.Include(x => x.Customer).Include(x => x.Payments)
            .Include(x => x.Tickets).ThenInclude(t => t.SeatCategory).ThenInclude(c => c!.Event)
            .FirstOrDefaultAsync(x => x.Id == reservationId) ?? throw new InvalidOperationException("Réservation introuvable.");
        if (customerId.HasValue && r.CustomerId != customerId) throw new InvalidOperationException("Réservation introuvable.");
        if (r.Status == ReservationStatus.Annulee) throw new InvalidOperationException("Déjà annulée.");
        if (r.Status == ReservationStatus.Utilisee || r.Tickets.Any(t => t.IsUsed)) throw new InvalidOperationException("Des billets ont déjà été utilisés.");
        if (r.Tickets.Any(t => t.SeatCategory!.Event!.StartDate <= DateTime.Now)) throw new InvalidOperationException("L'événement a déjà commencé.");

        foreach (var g in r.Tickets.GroupBy(t => t.SeatCategory!))
            g.Key.AvailableQuantity = Math.Min(g.Key.TotalQuantity, g.Key.AvailableQuantity + g.Count());
        foreach (var p in r.Payments.Where(p => p.Status == PaymentStatus.Paye)) p.Status = PaymentStatus.Rembourse;
        r.Status = ReservationStatus.Annulee;
        await db.SaveChangesAsync();
        log.LogInformation("Réservation {Id} annulée (places restituées, paiements remboursés)", reservationId);

        if (r.Customer != null)
            await mail.EnqueueAsync(new EmailMessage(r.Customer.Email, $"Annulation de la réservation {r.Reference}",
                $"<p>Bonjour {r.Customer.FirstName},</p><p>Votre réservation <b>{r.Reference}</b> a été annulée. Les paiements associés ont été remboursés.</p>"));
    }

    public async Task SendConfirmationAsync(int reservationId)
    {
        var r = await GetReservationAsync(reservationId);
        if (r?.Customer == null || r.Status != ReservationStatus.Confirmee) return;
        var rows = string.Join("", r.Tickets.GroupBy(t => t.SeatCategory!).Select(g =>
            $"<li>{g.Count()} × {g.Key.Event!.Title} — {g.Key.Label} ({Fmt.Date(g.Key.Event.StartDate)})</li>"));
        var html = $"<p>Bonjour {r.Customer.FirstName},</p><p>Votre réservation <b>{r.Reference}</b> est confirmée.</p>" +
                   $"<ul>{rows}</ul><p>Total : <b>{Fmt.Money(r.TotalAmount)}</b></p><p>Vos billets avec QR Code sont en pièce jointe.</p>";
        var attachment = new List<(string, byte[])> { ($"billets-{r.Reference}.pdf", pdf.CreateTicketsPdf(r)) };
        await mail.EnqueueAsync(new EmailMessage(r.Customer.Email, $"Confirmation de réservation {r.Reference}", html, attachment));
    }

    // ---------- Contrôle d'accès ----------

    public async Task<ScanResult> ValidateTicketAsync(string code)
    {
        code = code.Trim().ToUpperInvariant();
        await using var db = await factory.CreateDbContextAsync();
        var t = await db.Tickets.Include(x => x.Reservation).ThenInclude(r => r!.Customer)
            .Include(x => x.SeatCategory).ThenInclude(c => c!.Event).FirstOrDefaultAsync(x => x.Code == code);
        if (t == null) { log.LogWarning("Scan : billet inconnu {Code}", code); return new(ScanOutcome.Inconnu, "Billet inconnu."); }

        var info = $"{t.SeatCategory!.Event!.Title} — {t.SeatCategory.Label} — {t.Reservation!.Customer?.FullName}";
        if (t.Reservation.Status == ReservationStatus.Annulee) return new(ScanOutcome.Annule, $"Réservation annulée.\n{info}");
        if (t.Reservation.Status == ReservationStatus.EnAttente) return new(ScanOutcome.NonPaye, $"Réservation non payée.\n{info}");
        if (t.IsUsed) return new(ScanOutcome.DejaUtilise, $"Déjà utilisé le {t.UsedAt:dd/MM/yyyy HH:mm}.\n{info}");

        t.IsUsed = true; t.UsedAt = DateTime.Now;
        var all = await db.Tickets.Where(x => x.ReservationId == t.ReservationId).ToListAsync();
        if (all.All(x => x.IsUsed)) t.Reservation.Status = ReservationStatus.Utilisee;
        await db.SaveChangesAsync();
        log.LogInformation("Scan : billet {Code} validé", code);
        return new(ScanOutcome.Valide, $"Entrée autorisée.\n{info}");
    }
}
