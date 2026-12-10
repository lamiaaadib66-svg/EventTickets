using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace EventTickets.Core.Models;

/// <summary>Masque une propriété dans la grille et/ou le formulaire du back-office.</summary>
[AttributeUsage(AttributeTargets.Property)]
public class UiHideAttribute(bool grid = true, bool form = true) : Attribute
{
    public bool Grid { get; } = grid;
    public bool Form { get; } = form;
}

public interface IEntity { int Id { get; set; } }

public enum UserRole { Admin, Organisateur, Agent }
public enum EventStatus { Brouillon, Publie, Termine, Annule }
public enum ReservationStatus { EnAttente, Confirmee, Annulee, Utilisee }
public enum PaymentMethod { Especes, Carte, Virement }
public enum PaymentStatus { Paye, Rembourse }

/// <summary>Employé du back-office (administrateur, organisateur, agent de contrôle).</summary>
public class User : IEntity
{
    public int Id { get; set; }
    [Required, MaxLength(80)] public string FirstName { get; set; } = "";
    [Required, MaxLength(80)] public string LastName { get; set; } = "";
    [Required, EmailAddress, MaxLength(150)] public string Email { get; set; } = "";
    [UiHide] public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Agent;
    public bool IsActive { get; set; } = true;
    [NotMapped, UiHide(grid: true, form: false)] public string? NewPassword { get; set; }
}

public class Customer : IEntity
{
    public int Id { get; set; }
    [Required, MaxLength(80)] public string FirstName { get; set; } = "";
    [Required, MaxLength(80)] public string LastName { get; set; } = "";
    [Required, EmailAddress, MaxLength(150)] public string Email { get; set; } = "";
    [MaxLength(30)] public string Phone { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    [UiHide] public string PasswordHash { get; set; } = "";
    [NotMapped, UiHide(grid: true, form: false)] public string? NewPassword { get; set; }
    public List<Reservation> Reservations { get; set; } = new();
    [NotMapped] public string FullName => $"{FirstName} {LastName}";
}

public class Organizer : IEntity
{
    public int Id { get; set; }
    [Required, MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(120)] public string Contact { get; set; } = "";
    [EmailAddress, MaxLength(150)] public string Email { get; set; } = "";
    public List<Event> Events { get; set; } = new();
}

public class Event : IEntity
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string Title { get; set; } = "";
    [MaxLength(4000)] public string Description { get; set; } = "";
    [Required, MaxLength(50)] public string Type { get; set; } = "Concert";
    [Required, MaxLength(150)] public string Venue { get; set; } = "";
    public DateTime StartDate { get; set; } = DateTime.Today.AddDays(7).AddHours(20);
    public DateTime EndDate { get; set; } = DateTime.Today.AddDays(7).AddHours(23);
    public string ImagePath { get; set; } = "";
    public EventStatus Status { get; set; } = EventStatus.Brouillon;
    public int OrganizerId { get; set; }
    public Organizer? Organizer { get; set; }
    public List<SeatCategory> Categories { get; set; } = new();
    [NotMapped] public string OrganizerName => Organizer?.Name ?? "";
}

public class SeatCategory : IEntity
{
    public int Id { get; set; }
    [Required, MaxLength(60)] public string Label { get; set; } = "Standard";
    public decimal Price { get; set; }
    public int TotalQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public bool SalesOpen { get; set; } = true;
    public string ImagePath { get; set; } = "";
    public int EventId { get; set; }
    public Event? Event { get; set; }
    [NotMapped] public string EventTitle => Event?.Title ?? "";
}

public class Reservation : IEntity
{
    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
    public ReservationStatus Status { get; set; } = ReservationStatus.EnAttente;
    public decimal TotalAmount { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public List<Ticket> Tickets { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
    [NotMapped] public string Reference => $"RES-{Id:D6}";
    [NotMapped] public string CustomerName => Customer?.FullName ?? "";
    [NotMapped] public decimal PaidAmount => Payments.Where(p => p.Status == PaymentStatus.Paye).Sum(p => p.Amount);
}

public class Ticket : IEntity
{
    public int Id { get; set; }
    [Required, MaxLength(40)] public string Code { get; set; } = "";
    public bool IsUsed { get; set; }
    public DateTime? UsedAt { get; set; }
    public int ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
    public int SeatCategoryId { get; set; }
    public SeatCategory? SeatCategory { get; set; }
}

public class Payment : IEntity
{
    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Carte;
    public PaymentStatus Status { get; set; } = PaymentStatus.Paye;
    public int ReservationId { get; set; }
    public Reservation? Reservation { get; set; }
}
