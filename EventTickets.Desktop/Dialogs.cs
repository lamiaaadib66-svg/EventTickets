using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using EventTickets.Core.Data;
using EventTickets.Core.Models;
using EventTickets.Core.Services;
using Microsoft.Win32;

namespace EventTickets.Desktop;

/// <summary>Formulaire généré automatiquement à partir des propriétés d'une entité.</summary>
public class EntityEditWindow : Window
{
    private const string DtFormat = "dd/MM/yyyy HH:mm";
    private readonly object _item;
    private readonly List<(PropertyInfo Prop, Func<object?> Get)> _fields = new();

    public EntityEditWindow(object item, Dictionary<string, List<Lookup>> lookups, string title)
    {
        _item = item;
        Title = title;
        Width = 560;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 720;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Application.Current.MainWindow;

        var grid = new Grid { Margin = new Thickness(16) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var row = 0;
        foreach (var p in Reflect.FormProps(item.GetType()))
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock { Text = Ui.L(p.Name), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 8, 6) };
            Grid.SetRow(label, row);
            var (ctl, get) = BuildControl(p, lookups, item);
            ctl.Margin = new Thickness(0, 4, 0, 4);
            Grid.SetRow(ctl, row);
            Grid.SetColumn(ctl, 1);
            grid.Children.Add(label);
            grid.Children.Add(ctl);
            _fields.Add((p, get));
            row++;
        }

        var ok = new Button { Content = "Enregistrer", IsDefault = true, Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(0, 0, 8, 0) };
        ok.Click += (_, _) => OnOk();
        var cancel = new Button { Content = "Annuler", IsCancel = true, Padding = new Thickness(16, 6, 16, 6) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(16, 0, 16, 16) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var root = new DockPanel();
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new ScrollViewer { Content = grid, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;
    }

    private (FrameworkElement, Func<object?>) BuildControl(PropertyInfo p, Dictionary<string, List<Lookup>> lookups, object item)
    {
        var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
        var nullable = Nullable.GetUnderlyingType(p.PropertyType) != null;
        var val = p.GetValue(item);
        var name = Ui.L(p.Name);

        if (lookups.TryGetValue(p.Name, out var list))
        {
            var cb = new ComboBox { ItemsSource = list, DisplayMemberPath = "Text", SelectedValuePath = "Id" };
            if (val is int id && id != 0) cb.SelectedValue = id;
            return (cb, () => cb.SelectedValue == null ? throw new InvalidOperationException($"« {name} » est obligatoire.") : Convert.ToInt32(cb.SelectedValue));
        }
        if (t.IsEnum)
        {
            var cb = new ComboBox { ItemsSource = Enum.GetValues(t), SelectedItem = val };
            return (cb, () => cb.SelectedItem);
        }
        if (t == typeof(bool))
        {
            var chk = new CheckBox { IsChecked = val as bool? ?? false, VerticalAlignment = VerticalAlignment.Center };
            return (chk, () => chk.IsChecked == true);
        }
        if (p.Name.Contains("Password"))
        {
            var pb = new PasswordBox();
            return (pb, () => pb.Password);
        }
        if (t == typeof(DateTime))
        {
            var tb = new TextBox { Text = val is DateTime d && d != default ? d.ToString(DtFormat) : "", ToolTip = "jj/mm/aaaa hh:mm" };
            return (tb, () =>
            {
                if (string.IsNullOrWhiteSpace(tb.Text))
                    return nullable ? null : throw new InvalidOperationException($"« {name} » est obligatoire.");
                if (DateTime.TryParseExact(tb.Text.Trim(), new[] { DtFormat, "dd/MM/yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt)) return dt;
                throw new InvalidOperationException($"« {name} » : format attendu jj/mm/aaaa hh:mm.");
            });
        }
        if (p.Name == "ImagePath")
        {
            var tb = new TextBox { Text = val as string ?? "", IsReadOnly = true };
            var browse = new Button { Content = "Parcourir…", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
            browse.Click += (_, _) =>
            {
                var dlg = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.webp" };
                if (dlg.ShowDialog() != true) return;
                // L'image est copiée dans le dossier partagé servi par le site web (/uploads).
                var file = Guid.NewGuid().ToString("N") + System.IO.Path.GetExtension(dlg.FileName).ToLowerInvariant();
                System.IO.File.Copy(dlg.FileName, System.IO.Path.Combine(AppPaths.UploadsDir, file));
                tb.Text = file;
            };
            var clear = new Button { Content = "×", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(4, 0, 0, 0) };
            clear.Click += (_, _) => tb.Text = "";
            var panel = new DockPanel();
            DockPanel.SetDock(clear, Dock.Right);
            DockPanel.SetDock(browse, Dock.Right);
            panel.Children.Add(clear);
            panel.Children.Add(browse);
            panel.Children.Add(tb);
            return (panel, () => tb.Text);
        }

        var box = new TextBox { Text = Convert.ToString(val, CultureInfo.InvariantCulture) ?? "" };
        if (p.Name == "Description") { box.AcceptsReturn = true; box.TextWrapping = TextWrapping.Wrap; box.MinHeight = 90; box.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; }
        if (t == typeof(string)) return (box, () => box.Text);
        return (box, () =>
        {
            if (string.IsNullOrWhiteSpace(box.Text))
                return nullable ? null : throw new InvalidOperationException($"« {name} » est obligatoire.");
            try { return Convert.ChangeType(box.Text.Trim().Replace(',', '.'), t, CultureInfo.InvariantCulture); }
            catch { throw new InvalidOperationException($"« {name} » : valeur numérique invalide."); }
        });
    }

    private void OnOk()
    {
        try
        {
            foreach (var (prop, get) in _fields) prop.SetValue(_item, get());
            var errors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
            if (!Validator.TryValidateObject(_item, new ValidationContext(_item), errors, true))
            {
                var field = errors[0].MemberNames.FirstOrDefault();
                throw new InvalidOperationException($"Champ « {(field == null ? "?" : Ui.L(field))} » invalide : obligatoire, trop long ou format incorrect.");
            }
            DialogResult = true;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Saisie invalide", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}

public static class Dialogs
{
    /// <summary>Petite boîte « choisir une valeur dans une liste ».</summary>
    public static bool Pick<T>(string title, string prompt, IEnumerable<T> options, out T value) where T : notnull
    {
        var cb = new ComboBox { ItemsSource = options.ToList(), Margin = new Thickness(0, 8, 0, 12) };
        cb.SelectedIndex = 0;
        var ok = new Button { Content = "OK", IsDefault = true, Padding = new Thickness(18, 5, 18, 5), Margin = new Thickness(0, 0, 8, 0) };
        var cancel = new Button { Content = "Annuler", IsCancel = true, Padding = new Thickness(14, 5, 14, 5) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var panel = new StackPanel { Margin = new Thickness(16) };
        panel.Children.Add(new TextBlock { Text = prompt });
        panel.Children.Add(cb);
        panel.Children.Add(buttons);
        var w = new Window { Title = title, Content = panel, Width = 380, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Application.Current.MainWindow, ResizeMode = ResizeMode.NoResize };
        ok.Click += (_, _) => w.DialogResult = true;
        var result = w.ShowDialog() == true && cb.SelectedItem != null;
        value = result ? (T)cb.SelectedItem! : default!;
        return result;
    }
}

public record PayOption(string Text, PaymentMethod? Method)
{
    public override string ToString() => Text;
}

/// <summary>Vente au guichet : client + catégorie + quantité + mode de paiement.</summary>
public class SaleWindow : Window
{
    private readonly ComboBox _customer = new() { DisplayMemberPath = "Text", SelectedValuePath = "Id" };
    private readonly ComboBox _category = new() { DisplayMemberPath = "Text", SelectedValuePath = "Id" };
    private readonly TextBox _qty = new() { Text = "1" };
    private readonly ComboBox _pay = new();

    public int CustomerId { get; private set; }
    public int CategoryId { get; private set; }
    public int Quantity { get; private set; }
    public PaymentMethod? Method { get; private set; }

    public SaleWindow(List<Lookup> customers, List<Lookup> categories)
    {
        Title = "Nouvelle vente (guichet)";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Owner = Application.Current.MainWindow;
        ResizeMode = ResizeMode.NoResize;

        _customer.ItemsSource = customers;
        _category.ItemsSource = categories;
        _pay.ItemsSource = new[]
        {
            new PayOption("Payer maintenant — Espèces", PaymentMethod.Especes),
            new PayOption("Payer maintenant — Carte", PaymentMethod.Carte),
            new PayOption("Payer maintenant — Virement", PaymentMethod.Virement),
            new PayOption("Payer plus tard (réservation en attente)", null)
        };
        _pay.SelectedIndex = 0;

        var panel = new StackPanel { Margin = new Thickness(16) };
        void Add(string label, Control c)
        {
            panel.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 8, 0, 2) });
            panel.Children.Add(c);
        }
        Add("Client", _customer);
        Add("Événement — catégorie de places", _category);
        Add("Quantité (max. 10)", _qty);
        Add("Paiement", _pay);

        var ok = new Button { Content = "Valider la vente", IsDefault = true, Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(0, 16, 8, 0) };
        ok.Click += (_, _) => OnOk();
        var cancel = new Button { Content = "Annuler", IsCancel = true, Padding = new Thickness(16, 6, 16, 6), Margin = new Thickness(0, 16, 0, 0) };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        bar.Children.Add(ok);
        bar.Children.Add(cancel);
        panel.Children.Add(bar);
        Content = panel;
    }

    private void OnOk()
    {
        if (_customer.SelectedValue == null || _category.SelectedValue == null)
        {
            MessageBox.Show("Choisissez un client et une catégorie de places.", "Saisie incomplète", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (!int.TryParse(_qty.Text, out var q) || q < 1 || q > 10)
        {
            MessageBox.Show("La quantité doit être comprise entre 1 et 10.", "Saisie invalide", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        CustomerId = Convert.ToInt32(_customer.SelectedValue);
        CategoryId = Convert.ToInt32(_category.SelectedValue);
        Quantity = q;
        Method = ((PayOption)_pay.SelectedItem).Method;
        DialogResult = true;
    }
}
