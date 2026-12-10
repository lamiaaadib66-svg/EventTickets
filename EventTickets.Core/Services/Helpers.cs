using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using EventTickets.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace EventTickets.Core.Services;

public class PagedResult<T>
{
    public List<T> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));
}

public static class QueryExtensions
{
    public static async Task<PagedResult<T>> ToPagedAsync<T>(this IQueryable<T> q, int page, int size)
    {
        page = Math.Max(1, page);
        var total = await q.CountAsync();
        var items = await q.Skip((page - 1) * size).Take(size).ToListAsync();
        return new PagedResult<T> { Items = items, Total = total, Page = page, PageSize = size };
    }

    /// <summary>Tri dynamique par nom de propriété (ignoré si la propriété n'existe pas).</summary>
    public static IQueryable<T> OrderByName<T>(this IQueryable<T> q, string? prop, bool desc)
    {
        if (string.IsNullOrWhiteSpace(prop) || typeof(T).GetProperty(prop) is null) return q;
        var p = Expression.Parameter(typeof(T), "x");
        var body = Expression.Property(p, prop);
        var lambda = Expression.Lambda(body, p);
        var call = Expression.Call(typeof(Queryable), desc ? "OrderByDescending" : "OrderBy",
            new[] { typeof(T), body.Type }, q.Expression, Expression.Quote(lambda));
        return q.Provider.CreateQuery<T>(call);
    }
}

public static class Fmt
{
    public static readonly CultureInfo Fr = new("fr-FR");
    public static string Money(decimal v) => v.ToString("N2", Fr) + " MAD";
    public static string Date(DateTime d) => d.ToString("dddd d MMMM yyyy 'à' HH:mm", Fr);
}

/// <summary>Réflexion utilisée par la grille, les formulaires génériques et l'import/export.</summary>
public static class Reflect
{
    public static bool IsSimple(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(DateTime);
    }

    /// <summary>Propriétés affichées dans la grille et exportées.</summary>
    public static List<PropertyInfo> GridProps(Type t) => t.GetProperties()
        .Where(p => p.CanRead && IsSimple(p.PropertyType) && !(p.GetCustomAttribute<UiHideAttribute>()?.Grid ?? false))
        .ToList();

    /// <summary>Propriétés éditables dans le formulaire et importables.</summary>
    public static List<PropertyInfo> FormProps(Type t) => t.GetProperties()
        .Where(p => p.CanRead && p.CanWrite && IsSimple(p.PropertyType) && p.Name != "Id"
                    && !(p.GetCustomAttribute<UiHideAttribute>()?.Form ?? false))
        .ToList();

    public static object Clone(object src)
    {
        var copy = Activator.CreateInstance(src.GetType())!;
        foreach (var p in src.GetType().GetProperties().Where(p => p.CanRead && p.CanWrite && IsSimple(p.PropertyType)))
            p.SetValue(copy, p.GetValue(src));
        return copy;
    }

    public static object Build(Type type, IDictionary<string, string?> row)
    {
        var o = Activator.CreateInstance(type)!;
        foreach (var p in FormProps(type))
        {
            if (!row.TryGetValue(p.Name, out var s) || string.IsNullOrWhiteSpace(s)) continue;
            s = s.Trim();
            var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
            object v;
            if (t.IsEnum) v = Enum.Parse(t, s, true);
            else if (t == typeof(DateTime))
            {
                if (!DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) &&
                    !DateTime.TryParse(s, Fmt.Fr, DateTimeStyles.None, out d))
                    throw new FormatException($"Date invalide pour « {p.Name} » : {s}");
                v = d;
            }
            else if (t == typeof(bool)) v = s.ToLowerInvariant() is "1" or "true" or "vrai" or "oui" or "x";
            else if (t == typeof(string)) v = s;
            else v = Convert.ChangeType(s.Replace(',', '.'), t, CultureInfo.InvariantCulture);
            p.SetValue(o, v);
        }
        return o;
    }
}
