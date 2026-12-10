using EventTickets.Core.Data;
using EventTickets.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventTickets.Core.Services;

public class AuthService(IDbContextFactory<AppDbContext> factory, ILogger<AuthService> log)
{
    public static string Hash(string password) => BCrypt.Net.BCrypt.HashPassword(password);
    private static bool Verify(string password, string hash)
        => !string.IsNullOrEmpty(hash) && BCrypt.Net.BCrypt.Verify(password, hash);
    public static string NormalizeEmail(string e) => e.Trim().ToLowerInvariant();

    public async Task<User?> LoginUserAsync(string email, string password)
    {
        await using var db = await factory.CreateDbContextAsync();
        var mail = NormalizeEmail(email);
        var u = await db.Users.FirstOrDefaultAsync(x => x.Email == mail && x.IsActive);
        if (u != null && Verify(password, u.PasswordHash))
        {
            log.LogInformation("Connexion back-office : {Email} ({Role})", u.Email, u.Role);
            return u;
        }
        log.LogWarning("Échec de connexion back-office : {Email}", mail);
        return null;
    }

    public async Task<Customer?> LoginCustomerAsync(string email, string password)
    {
        await using var db = await factory.CreateDbContextAsync();
        var mail = NormalizeEmail(email);
        var c = await db.Customers.FirstOrDefaultAsync(x => x.Email == mail);
        if (c != null && Verify(password, c.PasswordHash))
        {
            log.LogInformation("Connexion client : {Email}", c.Email);
            return c;
        }
        log.LogWarning("Échec de connexion client : {Email}", mail);
        return null;
    }

    public async Task<Customer> RegisterCustomerAsync(string first, string last, string email, string phone, string password)
    {
        await using var db = await factory.CreateDbContextAsync();
        var mail = NormalizeEmail(email);
        var existing = await db.Customers.FirstOrDefaultAsync(c => c.Email == mail);
        if (existing != null && !string.IsNullOrEmpty(existing.PasswordHash))
            throw new InvalidOperationException("Un compte existe déjà avec cet e-mail.");

        // Un client créé au guichet (sans mot de passe) peut activer son compte en ligne.
        var c = existing ?? new Customer { Email = mail };
        c.FirstName = first.Trim(); c.LastName = last.Trim(); c.Phone = phone?.Trim() ?? "";
        c.PasswordHash = Hash(password);
        if (existing == null) db.Customers.Add(c);
        await db.SaveChangesAsync();
        log.LogInformation("Nouveau compte client : {Email}", mail);
        return c;
    }

    public async Task<Customer?> GetCustomerAsync(int id)
    {
        await using var db = await factory.CreateDbContextAsync();
        return await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
    }

    public async Task UpdateProfileAsync(int id, string first, string last, string phone)
    {
        await using var db = await factory.CreateDbContextAsync();
        var c = await db.Customers.FindAsync(id) ?? throw new InvalidOperationException("Compte introuvable.");
        c.FirstName = first.Trim(); c.LastName = last.Trim(); c.Phone = phone?.Trim() ?? "";
        await db.SaveChangesAsync();
    }
}
