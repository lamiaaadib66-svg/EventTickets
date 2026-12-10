using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using EventTickets.Core.Services;
using Microsoft.Win32;

namespace EventTickets.Desktop;

/// <summary>Liste générique : recherche, filtre, tri serveur, pagination, ajout/modification/suppression, import/export.</summary>
public class CrudView : UserControl
{
    private record SortItem(string Field, string Text);

    private readonly ICrudSource _src;
    private readonly TextBox _search = new() { Width = 220, Margin = new Thickness(0, 0, 8, 6), VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(4) };
    private readonly ComboBox _filter = new() { Width = 130, Margin = new Thickness(0, 0, 8, 6) };
    private readonly ComboBox _sort = new() { Width = 140, Margin = new Thickness(0, 0, 4, 6), DisplayMemberPath = "Text", SelectedValuePath = "Field" };
    private readonly ComboBox _size = new() { Width = 60, Margin = new Thickness(8, 0, 0, 0), ItemsSource = new[] { 10, 25, 50, 100 }, SelectedIndex = 1 };
    private readonly DataGrid _grid = new() { IsReadOnly = true, AutoGenerateColumns = true, SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow, AlternatingRowBackground = System.Windows.Media.Brushes.WhiteSmoke, GridLinesVisibility = DataGridGridLinesVisibility.Horizontal };
    private readonly TextBlock _pageInfo = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0) };
    private readonly Button _prev, _next, _dir;
    private bool _desc, _ready;
    private int _page = 1;
    private int PageSize => _size.SelectedItem is int n ? n : 25;

    public CrudView(ICrudSource src)
    {
        _src = src;
        Margin = new Thickness(12);

        // Barre 1 : recherche / filtre / tri
        var bar1 = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
        bar1.Children.Add(new TextBlock { Text = src.Title, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 20, 6), VerticalAlignment = VerticalAlignment.Center });
        bar1.Children.Add(_search);
        bar1.Children.Add(Ui.Btn("Rechercher", () => { _page = 1; Reload(); }));
        if (src.FilterLabel != null)
        {
            bar1.Children.Add(new TextBlock { Text = src.FilterLabel + " :", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 6) });
            _filter.ItemsSource = new[] { "Tous" }.Concat(src.FilterOptions).ToList();
            _filter.SelectedIndex = 0;
            _filter.SelectionChanged += (_, _) => { _page = 1; Reload(); };
            bar1.Children.Add(_filter);
        }
        bar1.Children.Add(new TextBlock { Text = "Trier par :", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 6) });
        _sort.ItemsSource = src.SortFields.Select(f => new SortItem(f, Ui.L(f))).ToList();
        _sort.SelectedIndex = 0;
        _sort.SelectionChanged += (_, _) => Reload();
        bar1.Children.Add(_sort);
        _dir = Ui.Btn("▲", () => { _desc = !_desc; _dir!.Content = _desc ? "▼" : "▲"; Reload(); });
        _dir.Width = 34;
        bar1.Children.Add(_dir);
        _search.KeyDown += (_, e) => { if (e.Key == Key.Enter) { _page = 1; Reload(); } };

        // Barre 2 : actions
        var bar2 = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        if (src.CanAdd) bar2.Children.Add(Ui.Btn("＋ Ajouter", () => Ui.Run(AddAsync)));
        if (src.CanEdit) bar2.Children.Add(Ui.Btn("✎ Modifier", () => Ui.Run(EditAsync)));
        if (src.CanDelete) bar2.Children.Add(Ui.Btn("🗑 Supprimer", () => Ui.Run(DeleteAsync)));
        foreach (var x in src.Extras)
            bar2.Children.Add(Ui.Btn(x.Label, () => Ui.Run(async () =>
            {
                var sel = _grid.SelectedItem;
                if (x.NeedsSelection && sel == null) { Ui.Info("Sélectionnez d'abord une ligne."); return; }
                await x.Run(sel);
                await LoadAsync();
            })));
        if (src.CanImport) bar2.Children.Add(Ui.Btn("⬆ Importer", () => Ui.Run(ImportAsync)));
        bar2.Children.Add(Ui.Btn("⬇ Excel", () => Ui.Run(() => ExportAsync(".xlsx"))));
        bar2.Children.Add(Ui.Btn("⬇ CSV", () => Ui.Run(() => ExportAsync(".csv"))));

        // Pagination
        _prev = Ui.Btn("◀ Précédent", () => { if (_page > 1) { _page--; Reload(); } });
        _next = Ui.Btn("Suivant ▶", () => { _page++; Reload(); });
        var pager = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        pager.Children.Add(_prev);
        pager.Children.Add(_pageInfo);
        pager.Children.Add(_next);
        pager.Children.Add(new TextBlock { Text = "Lignes par page :", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 0, 0, 0) });
        pager.Children.Add(_size);
        _size.SelectionChanged += (_, _) => { _page = 1; Reload(); };

        _grid.AutoGeneratingColumn += OnAutoColumn;
        _grid.MouseDoubleClick += (_, _) => { if (src.CanEdit && _grid.SelectedItem != null) Ui.Run(EditAsync); };

        var top = new StackPanel();
        top.Children.Add(bar1);
        top.Children.Add(bar2);
        var root = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(pager, Dock.Bottom);
        root.Children.Add(top);
        root.Children.Add(pager);
        root.Children.Add(_grid);
        Content = root;

        Loaded += (_, _) => { _ready = true; Reload(); };
    }

    private void OnAutoColumn(object? sender, DataGridAutoGeneratingColumnEventArgs e)
    {
        var visible = Reflect.GridProps(_src.ItemType).Select(p => p.Name).ToHashSet();
        if (!visible.Contains(e.PropertyName)) { e.Cancel = true; return; }
        e.Column.Header = Ui.L(e.PropertyName);
        if (e.PropertyType == typeof(DateTime) || e.PropertyType == typeof(DateTime?))
            if (e.Column is DataGridTextColumn tc && tc.Binding is Binding b) b.StringFormat = "dd/MM/yyyy HH:mm";
    }

    private void Reload() { if (_ready) Ui.Run(LoadAsync); }

    private async Task LoadAsync()
    {
        var sort = _sort.SelectedValue as string ?? "Id";
        var filter = _src.FilterLabel != null ? _filter.SelectedItem as string : null;
        var (items, total) = await _src.LoadAsync(_search.Text, filter, sort, _desc, _page, PageSize);
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        if (_page > pages) { _page = pages; (items, total) = await _src.LoadAsync(_search.Text, filter, sort, _desc, _page, PageSize); }
        _grid.ItemsSource = items;
        _pageInfo.Text = $"Page {_page} / {pages}   ({total} élément(s))";
        _prev.IsEnabled = _page > 1;
        _next.IsEnabled = _page < pages;
    }

    private async Task AddAsync()
    {
        var item = _src.NewItem();
        var dlg = new EntityEditWindow(item, await _src.LookupsAsync(), "Ajouter – " + _src.Title);
        if (dlg.ShowDialog() != true) return;
        await _src.SaveAsync(item);
        await LoadAsync();
    }

    private async Task EditAsync()
    {
        if (_grid.SelectedItem == null) { Ui.Info("Sélectionnez d'abord une ligne."); return; }
        var copy = Reflect.Clone(_grid.SelectedItem);   // on édite une copie : annuler ne modifie rien
        var dlg = new EntityEditWindow(copy, await _src.LookupsAsync(), "Modifier – " + _src.Title);
        if (dlg.ShowDialog() != true) return;
        await _src.SaveAsync(copy);
        await LoadAsync();
    }

    private async Task DeleteAsync()
    {
        if (_grid.SelectedItem == null) { Ui.Info("Sélectionnez d'abord une ligne."); return; }
        if (!Ui.Confirm("Supprimer définitivement la ligne sélectionnée ?")) return;
        await _src.DeleteAsync(_grid.SelectedItem);
        await LoadAsync();
    }

    private async Task ImportAsync()
    {
        var dlg = new OpenFileDialog { Filter = "Excel ou CSV|*.xlsx;*.csv" };
        if (dlg.ShowDialog() != true) return;
        var n = await _src.ImportAsync(dlg.FileName);
        Ui.Info($"{n} ligne(s) importée(s).\nLes colonnes doivent porter le nom des propriétés (ex. Title, Venue, StartDate, OrganizerId…).");
        await LoadAsync();
    }

    private async Task ExportAsync(string ext)
    {
        var dlg = new SaveFileDialog { FileName = _src.Title, DefaultExt = ext, Filter = ext == ".xlsx" ? "Excel|*.xlsx" : "CSV|*.csv" };
        if (dlg.ShowDialog() != true) return;
        var sort = _sort.SelectedValue as string ?? "Id";
        var filter = _src.FilterLabel != null ? _filter.SelectedItem as string : null;
        var (items, _) = await _src.LoadAsync(_search.Text, filter, sort, _desc, 1, 1_000_000);
        if (ext == ".xlsx") ExportService.ExportExcel(items, _src.ItemType, dlg.FileName);
        else ExportService.ExportCsv(items, _src.ItemType, dlg.FileName);
        Ui.Info($"{items.Count} ligne(s) exportée(s).");
    }
}
