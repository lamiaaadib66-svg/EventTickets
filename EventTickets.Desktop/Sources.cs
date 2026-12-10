using System.Diagnostics;
using EventTickets.Core.Data;
using EventTickets.Core.Models;
using EventTickets.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace EventTickets.Desktop;

/// <summary>Définition de chaque écran CRUD du back-office.</summary>
public static class Sources
{
    private static async Task<List<Lookup>> Organizers(AppDbContext db)
        => await db.Organizers.OrderBy(o => o.Name).Select(o => new Lookup(o.Id, o.Name)).ToListAsync();
    private static async Task<List<Lookup>> Events(AppDbContext db)
        => await db.Events.OrderByDescending(e => e.StartDate).Select(e => new Lookup(e.Id, e.Title)).ToListAsync();

    public static ICrudSource Events(IServiceProvider sp) => new CrudSource<Event>(sp.GetRequiredService<IDbContextFactory<AppDbContext>>(), "Événements")
    {
        SortFields = new[] { "Id", "Title", "StartDate", "Venue", "Type", "Status" },
        IncludeNav = q => q.Include(e => e.Organizer),
        SearchBy = s => { var p = $"%{s}%"; return e => EF.Functions.Like(e.Title, p) || EF.Functions.Like(e.Venue, p) || EF.Functions.Like(e.Type, p); },
        FilterLabel = "Statut",
        FilterOptions = Enum.GetNames<EventStatus>(),
        FilterBy = s => { var v = Enum.Parse<EventStatus>(s); return e => e.Status == v; },
        LookupsLoader = async db => new() { ["OrganizerId"] = await Organizers(db) },
        BeforeSave = e => { if (e.EndDate < e.StartDate) throw new InvalidOperationException("La date de fin doit être postérieure à la date de début."); },
        CanImport = true
    };

    public static ICrudSource Categories(IServiceProvider sp) => new CrudSource<SeatCategory>(sp.GetRequiredService<IDbContextFactory<AppDbContext>>(), "Catégories de places")
    {
        SortFields = new[] { "Id", "Label", "Price", "AvailableQuantity", "TotalQuantity" },
        IncludeNav = q => q.Include(c => c.Event),
        SearchBy = s => { var p = $"%{s}%"; return c => EF.Functions.Like(c.Label, p) || EF.Functions.Like(c.Event!.Title, p); },
        FilterLabel = "Disponibilité",
        FilterOptions = new[] { "Vente ouverte", "Vente fermée", "Complet" },
        FilterBy = s => s switch
        {
            "Vente ouverte" => c => c.SalesOpen && c.AvailableQuantity > 0,
            "Vente fermée" => c => !c.SalesOpen,
            _ => c => c.AvailableQuantity == 0
        },
        LookupsLoader = async db => new() { ["EventId"] = await Events(db) },
        BeforeSave = c =>
        {
            if (c.Price < 0 || c.TotalQuantity < 0) throw new InvalidOperationException("Prix et quantité doivent être positifs.");
            if (c.Id == 0 && c.AvailableQuantity == 0) c.AvailableQuantity = c.TotalQuantity;   // nouveau quota : tout est disponible
            if (c.AvailableQuantity > c.TotalQuantity) throw new InvalidOperationException("Le disponible ne peut pas dépasser la quantité totale.");
        },
        CanImport = true
    };

    public static ICrudSource Organizers(IServiceProvider sp) => new CrudSource<Organizer>(sp.GetRequiredService<IDbContextFactory<AppDbContext>>(), "Organisateurs")
    {
        SortFields = new[] { "Id", "Name", "Email" },
        SearchBy = s => { var p = $"%{s}%"; return o => EF.Functions.Like(o.Name, p) || EF.Functions.Like(o.Contact, p) || EF.Functions.Like(o.Email, p); },
        CanImport = true
    };

    public static ICrudSource Customers(IServiceProvider sp) => new CrudSource<Customer>(sp.GetRequiredService<IDbContextFactory<AppDbContext>>(), "Clients")
    {
        SortFields = new[] { "Id", "LastName", "FirstName", "Email", "CreatedAt" },
        SearchBy = s => { var p = $"%{s}%"; return c => EF.Functions.Like(c.FirstName, p) || EF.Functions.Like(c.LastName, p) || EF.Functions.Like(c.Email, p) || EF.Functions.Like(c.Phone, p); },
        BeforeSave = c =>
        {
            c.Email = AuthService.NormalizeEmail(c.Email);
            if (!string.IsNullOrWhiteSpace(c.NewPassword)) c.PasswordHash = AuthService.Hash(c.NewPassword);
        },
        CanImport = true
    };

    public static ICrudSource Users(IServiceProvider sp) => new CrudSource<User>(sp.GetRequiredService<IDbContextFactory<AppDbContext>>(), "Employés / utilisateurs")
    {
        SortFields = new[] { "Id", "LastName", "Email", "Role" },
        SearchBy = s => { var p = $"%{s}%"; return u => EF.Functions.Like(u.FirstName, p) || EF.Functions.Like(u.LastName, p) || EF.Functions.Like(u.Email, p); },
        FilterLabel = "Rôle",
        FilterOptions = Enum.GetNames<UserRole>(),
        FilterBy = s => { var v = Enum.Parse<UserRole>(s); return u => u.Role == v; },
        BeforeSave = u =>
        {
            u.Email = AuthService.NormalizeEmail(u.Email);
            if (!string.IsNullOrWhiteSpace(u.NewPassword)) u.PasswordHash = AuthService.Hash(u.NewPassword);
            else if (string.IsNullOrEmpty(u.PasswordHash)) throw new InvalidOperationException("Le mot de passe est obligatoire pour un nouvel utilisateur.");
        }
    };

    public static ICrudSource Reservations(IServiceProvider sp)
    {
        var factory = sp.GetRequiredService<IDbContextFactory<AppDbContext>>();
        var ticketing = sp.GetRequiredService<TicketingService>();
        var src = new CrudSource<Reservation>(factory, "Réservations")
        {
            SortFields = new[] { "Id", "Date", "TotalAmount", "Status" },
            IncludeNav = q => q.Include(r => r.Customer).Include(r => r.Payments),
            SearchBy = s => { var p = $"%{s}%"; return r => EF.Functions.Like(r.Customer!.LastName, p) || EF.Functions.Like(r.Customer!.FirstName, p) || EF.Functions.Like(r.Customer!.Email, p) || EF.Functions.Like(r.Id.ToString(), p); },
            FilterLabel = "Statut",
            FilterOptions = Enum.GetNames<ReservationStatus>(),
            FilterBy = s => { var v = Enum.Parse<ReservationStatus>(s); return r => r.Status == v; },
            CanAdd = false, CanEdit = false, CanDelete = false   // les réservations passent par les actions ci-dessous (traçabilité)
        };

        src.Extras.Add(new ExtraAction("＋ Nouvelle vente", async _ =>
        {
            var cats = await ticketing.GetSellableCategoriesAsync();
            await using var db = await factory.CreateDbContextAsync();
            var customers = await db.Customers.OrderBy(c => c.LastName).Select(c => new Lookup(c.Id, c.FirstName + " " + c.LastName + " — " + c.Email)).ToListAsync();
            if (cats.Count == 0) { Ui.Info("Aucune catégorie disponible à la vente."); return; }
            var catLookups = cats.Select(c => new Lookup(c.Id, $"{c.Event!.Title} — {c.Label} ({Fmt.Money(c.Price)}, {c.AvailableQuantity} dispo)")).ToList();
            var dlg = new SaleWindow(customers, catLookups);
            if (dlg.ShowDialog() != true) return;
            var r = await ticketing.PurchaseAsync(dlg.CustomerId, new() { [dlg.CategoryId] = dlg.Quantity }, dlg.Method);
            Ui.Info($"Réservation {r.Reference} créée ({Fmt.Money(r.TotalAmount)}).");
        }, NeedsSelection: false));

        src.Extras.Add(new ExtraAction("💳 Encaisser", async o =>
        {
            var r = (Reservation)o!;
            var rest = r.TotalAmount - r.PaidAmount;
            if (rest <= 0) { Ui.Info("Cette réservation est déjà entièrement payée."); return; }
            if (!Dialogs.Pick("Encaissement", $"Reste à payer : {Fmt.Money(rest)}. Mode de paiement :", Enum.GetValues<PaymentMethod>(), out var m)) return;
            await ticketing.AddPaymentAsync(r.Id, rest, m);
        }));

        src.Extras.Add(new ExtraAction("✖ Annuler / rembourser", async o =>
        {
            var r = (Reservation)o!;
            if (!Ui.Confirm($"Annuler {r.Reference} ? Les places seront restituées et les paiements remboursés.")) return;
            await ticketing.CancelReservationAsync(r.Id);
        }));

        src.Extras.Add(new ExtraAction("📄 Billets PDF", async o =>
        {
            var r = (Reservation)o!;
            var bytes = await ticketing.GetPdfAsync(r.Id);
            var dlg = new SaveFileDialog { FileName = $"billets-{r.Reference}.pdf", Filter = "PDF|*.pdf" };
            if (dlg.ShowDialog() != true) return;
            await System.IO.File.WriteAllBytesAsync(dlg.FileName, bytes);
            Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
        }));

        src.Extras.Add(new ExtraAction("✉ Renvoyer l'e-mail", async o =>
        {
            var r = (Reservation)o!;
            await ticketing.SendConfirmationAsync(r.Id);
            Ui.Info("E-mail mis en file d'envoi (voir le fichier de log si le SMTP est désactivé).");
        }));
        return src;
    }

    public static ICrudSource Payments(IServiceProvider sp)
    {
        var ticketing = sp.GetRequiredService<TicketingService>();
        var src = new CrudSource<Payment>(sp.GetRequiredService<IDbContextFactory<AppDbContext>>(), "Paiements")
        {
            SortFields = new[] { "Id", "Date", "Amount", "Method", "Status" },
            SearchBy = s => { var p = $"%{s}%"; return x => EF.Functions.Like(x.Id.ToString(), p) || EF.Functions.Like(x.ReservationId.ToString(), p); },
            FilterLabel = "Statut",
            FilterOptions = Enum.GetNames<PaymentStatus>(),
            FilterBy = s => { var v = Enum.Parse<PaymentStatus>(s); return x => x.Status == v; },
            CanAdd = false   // un paiement s'enregistre depuis « Réservations > Encaisser »
        };
        src.Extras.Add(new ExtraAction("↩ Rembourser", async o =>
        {
            var p = (Payment)o!;
            if (p.Status == PaymentStatus.Rembourse) { Ui.Info("Déjà remboursé."); return; }
            if (!Ui.Confirm($"Rembourser le paiement n°{p.Id} ({Fmt.Money(p.Amount)}) ?")) return;
            await ticketing.RefundPaymentAsync(p.Id);
        }));
        return src;
    }
}
