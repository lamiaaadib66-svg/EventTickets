using EventTickets.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace EventTickets.Core.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Organizer> Organizers => Set<Organizer>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<SeatCategory> SeatCategories => Set<SeatCategory>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Payment> Payments => Set<Payment>();

    // SQLite ne sait pas trier/sommer des decimal : on les stocke en double.
    protected override void ConfigureConventions(ModelConfigurationBuilder b)
        => b.Properties<decimal>().HaveConversion<double>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<User>().HasIndex(u => u.Email).IsUnique();
        m.Entity<Customer>().HasIndex(c => c.Email).IsUnique();
        m.Entity<Ticket>().HasIndex(t => t.Code).IsUnique();

        m.Entity<Event>().HasOne(e => e.Organizer).WithMany(o => o.Events)
            .HasForeignKey(e => e.OrganizerId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Reservation>().HasOne(r => r.Customer).WithMany(c => c.Reservations)
            .HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);
        m.Entity<Ticket>().HasOne(t => t.SeatCategory).WithMany()
            .HasForeignKey(t => t.SeatCategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
