using System.Collections;
using System.Linq.Expressions;
using EventTickets.Core.Data;
using EventTickets.Core.Models;
using EventTickets.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace EventTickets.Desktop;

public record Lookup(int Id, string Text);
public record ExtraAction(string Label, Func<object?, Task> Run, bool NeedsSelection = true);

/// <summary>Contrat non générique utilisé par la vue CRUD (grille, recherche, tri, filtre, pagination…).</summary>
public interface ICrudSource
{
    string Title { get; }
    Type ItemType { get; }
    string[] SortFields { get; }
    string? FilterLabel { get; }
    string[] FilterOptions { get; }
    bool CanAdd { get; }
    bool CanEdit { get; }
    bool CanDelete { get; }
    bool CanImport { get; }
    List<ExtraAction> Extras { get; }
    Task<(IList Items, int Total)> LoadAsync(string? search, string? filter, string? sort, bool desc, int page, int size);
    object NewItem();
    Task SaveAsync(object item);
    Task DeleteAsync(object item);
    Task<Dictionary<string, List<Lookup>>> LookupsAsync();
    Task<int> ImportAsync(string path);
}

public class CrudSource<T>(IDbContextFactory<AppDbContext> factory, string title) : ICrudSource where T : class, IEntity, new()
{
    public string Title { get; } = title;
    public Type ItemType => typeof(T);
    public string[] SortFields { get; set; } = { "Id" };
    public string? FilterLabel { get; set; }
    public string[] FilterOptions { get; set; } = Array.Empty<string>();
    public bool CanAdd { get; set; } = true;
    public bool CanEdit { get; set; } = true;
    public bool CanDelete { get; set; } = true;
    public bool CanImport { get; set; }
    public List<ExtraAction> Extras { get; } = new();

    public Func<IQueryable<T>, IQueryable<T>>? IncludeNav { get; set; }
    public Func<string, Expression<Func<T, bool>>>? SearchBy { get; set; }
    public Func<string, Expression<Func<T, bool>>>? FilterBy { get; set; }
    public Func<AppDbContext, Task<Dictionary<string, List<Lookup>>>>? LookupsLoader { get; set; }
    public Action<T>? BeforeSave { get; set; }

    public async Task<(IList Items, int Total)> LoadAsync(string? search, string? filter, string? sort, bool desc, int page, int size)
    {
        await using var db = await factory.CreateDbContextAsync();
        IQueryable<T> q = db.Set<T>().AsNoTracking();
        if (IncludeNav != null) q = IncludeNav(q);
        if (!string.IsNullOrWhiteSpace(search) && SearchBy != null) q = q.Where(SearchBy(search.Trim()));
        if (!string.IsNullOrEmpty(filter) && filter != "Tous" && FilterBy != null) q = q.Where(FilterBy(filter));
        q = q.OrderByName(sort ?? "Id", desc);
        var page1 = await q.ToPagedAsync(page, size);
        return (page1.Items, page1.Total);
    }

    public object NewItem() => new T();

    public async Task SaveAsync(object item)
    {
        var e = (T)item;
        BeforeSave?.Invoke(e);
        await using var db = await factory.CreateDbContextAsync();
        db.Entry(e).State = e.Id == 0 ? EntityState.Added : EntityState.Modified;
        await db.SaveChangesAsync();
        Serilog.Log.Information("{Type} enregistré (Id {Id})", typeof(T).Name, e.Id);
    }

    public async Task DeleteAsync(object item)
    {
        var id = ((T)item).Id;
        await using var db = await factory.CreateDbContextAsync();
        var stub = new T { Id = id };
        db.Attach(stub);
        db.Remove(stub);
        await db.SaveChangesAsync();
        Serilog.Log.Information("{Type} {Id} supprimé", typeof(T).Name, id);
    }

    public async Task<Dictionary<string, List<Lookup>>> LookupsAsync()
    {
        if (LookupsLoader == null) return new();
        await using var db = await factory.CreateDbContextAsync();
        return await LookupsLoader(db);
    }

    public async Task<int> ImportAsync(string path)
    {
        var items = ExportService.Import(typeof(T), path).Cast<T>().ToList();
        foreach (var i in items) BeforeSave?.Invoke(i);
        await using var db = await factory.CreateDbContextAsync();
        db.AddRange(items);
        await db.SaveChangesAsync();
        Serilog.Log.Information("Import {Type} : {N} ligne(s) depuis {Path}", typeof(T).Name, items.Count, path);
        return items.Count;
    }
}
