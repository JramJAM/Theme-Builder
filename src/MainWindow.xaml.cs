using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow : Window
{
    private const string Filter = "Theme collections (*.json)|*.json";
    internal readonly CollectionSession Session;
    private readonly RecentCollection recent;
    private bool editing, creating;
    private bool HasChanges => editing || Session.Dirty;
    private int Index => Themes.SelectedIndex;

    public MainWindow() : this(RecentCollection.ForCurrentUser()) { }

    internal MainWindow(RecentCollection recent)
    {
        this.recent = recent;
        Session = new CollectionSession(recent);
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
    }

    internal void Start(string? argument)
    {
        string? path = null;
        try
        {
            path = recent.StartupPath(argument);
            Session.Open(path);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            RefreshList(0);
            string message = path == null ? "Could not read the last collection path."
                : $"Could not open {Path.GetFileName(path)}.";
            Empty.Text = $"{message}\nChoose Open to locate a valid collection.";
            Announce($"{message} Choose Open to try another file.   ·   {ex.Message}");
            Status.ToolTip = path == null ? ex.Message : $"{path}\n{ex.Message}";
            return;
        }
        RefreshList(0);
    }

    private static bool IsFileError(Exception ex) => ex is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Text.Json.JsonException;

    private bool Attempt(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (IsFileError(ex))
        {
            MessageBox.Show(this, ex.Message, "JAM Theme Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private void Announce(string? note = null)
    {
        string file = Path.GetFileName(Session.Path) ?? "No collection open";
        Title = $"{(HasChanges ? "*" : "")}{file} — JAM Theme Builder";
        FileName.Text = file;
        FileName.ToolTip = Session.Path ?? "Choose Save as to create a working file.";
        string status = note ?? (editing ? "Editing   ·   Apply to keep your changes in the collection, or Save to write them to disk."
            : Session.Dirty ? "Unsaved changes   ·   Save to update the collection file."
            : Session.Path != null ? $"Saved   ·   {file}" : "Choose Open to load a collection or Save as to create one.");
        Status.Text = recent.Warning == null ? status : $"{recent.Warning}   ·   {status}";
        Status.ToolTip = Session.Path ?? Status.Text;
        Sidebar.IsEnabled = !editing;
        Actions.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        DraftActions.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void RefreshList(int selection)
    {
        editing = creating = false;
        Themes.Items.Clear();
        Count.Text = $"Themes ({Session.Themes.Count})";
        foreach (var theme in Session.Themes)
        {
            var strip = new UniformGrid { Rows = 1, Height = 10, Margin = new Thickness(0, 5, 0, 2) };
            foreach (var key in ThemeFile.Swatches)
                strip.Children.Add(new Border { Background = BrushFor(theme!["swatches"]![key]!.ToString()),
                    Margin = new Thickness(0, 0, 2, 0), CornerRadius = new CornerRadius(2) });
            var name = theme!["name"]!.ToString();
            var row = new StackPanel { Margin = new Thickness(2, 3, 2, 3) };
            row.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(strip);
            var item = new ListBoxItem { Padding = new Thickness(10, 4, 10, 4), Content = row, ToolTip = theme["id"]!.ToString(), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            System.Windows.Automation.AutomationProperties.SetName(item, name);
            Themes.Items.Add(item);
        }
        bool empty = Themes.Items.Count == 0;
        Empty.Text = "Choose Create or Import to add a theme.";
        ExportOne.IsEnabled = !empty;
        Workspace.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        Empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        if (!empty)
        {
            Themes.SelectedIndex = Math.Clamp(selection, 0, Themes.Items.Count - 1);
            Themes.ScrollIntoView(Themes.SelectedItem);
        }
        Announce();
    }

    private void SelectTheme(object sender, SelectionChangedEventArgs e)
    {
        if (Index >= 0 && !editing) Populate(Session.Themes[Index]!.DeepClone().AsObject());
    }

    internal void Create(object sender, RoutedEventArgs e)
    {
        creating = true;
        Empty.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        Populate(Session.Create(Index));
        Edit(sender, e);
    }

    private void Edit(object sender, RoutedEventArgs e)
    {
        editing = true;
        Announce();
        Tabs.SelectedIndex = 1;
        nameField.Focus();
        nameField.SelectAll();
    }

    internal void CancelEdit(object sender, RoutedEventArgs e) => RefreshList(Index);

    private bool Apply()
    {
        if (!editing) return true;
        int next = creating ? Themes.Items.Count : Index;
        if (!Attempt(() => Session.Apply(next, draft, version))) return false;
        RefreshList(next);
        return true;
    }

    internal void ApplyEdit(object sender, RoutedEventArgs e) => Apply();

    private void Remove(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, $"Remove “{ThemeName.Text}” from this collection?\nThe file will change when you save.",
            "Remove theme", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Session.Remove(Index);
        RefreshList(Index);
    }

    internal Func<MessageBoxResult>? AskToSave { get; set; }

    internal bool CanLeave()
    {
        if (!HasChanges) return true;
        var choice = AskToSave?.Invoke() ?? MessageBox.Show(this,
            "Save changes to your working collection?\nChoosing No discards all unsaved edits.",
            "Unsaved changes", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        return choice switch
        {
            MessageBoxResult.Yes => Save(false),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private void CheckClosing(object? sender, CancelEventArgs e) => e.Cancel = !CanLeave();

    private string? ChooseInput(string title)
    {
        var dialog = new OpenFileDialog { Title = title, Filter = Filter };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private void Open(object sender, RoutedEventArgs e)
    {
        if (ChooseInput("Open a collection") is not string path || !CanLeave()) return;
        if (Attempt(() => Session.Open(path))) RefreshList(0);
    }

    private bool WriteCopy(int? selected, bool export)
    {
        var dialog = new SaveFileDialog
        {
            Title = export ? "Export a copy" : "Save collection as",
            FileName = selected.HasValue ? "theme.json" : "collection.json",
            DefaultExt = ".json", Filter = Filter, OverwritePrompt = false
        };
        if (dialog.ShowDialog(this) != true) return false;
        var target = dialog.FileName;
        if (!string.Equals(Path.GetExtension(target), ".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a filename ending in .json.");
        byte[]? existing = null;
        if (!Session.IsCurrent(target) && File.Exists(target))
        {
            // Never overwrite unreadable or malformed data through Save As or Export.
            ThemeFile.Read(target, out existing, allowSingle: true);
            if (MessageBox.Show(this, $"Replace the entire file?\n{target}", "Replace file",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return false;
        }
        if (export) Session.Export(target, selected, existing);
        else Session.Save(target, existing);
        return true;
    }

    private bool Save(bool choosePath)
    {
        if (!Apply()) return false;
        bool written = false;
        if (!Attempt(() =>
        {
            if (choosePath || Session.Path == null) written = WriteCopy(null, false);
            else { Session.Save(Session.Path); written = true; }
        }) || !written) return false;
        Announce($"Saved   ·   {Session.Path}");
        return true;
    }

    private void SaveCurrent(object sender, RoutedEventArgs e) => Save(false);
    private void SaveAs(object sender, RoutedEventArgs e) => Save(true);

    private void Import(object sender, RoutedEventArgs e)
    {
        if (ChooseInput("Import a theme or collection") is not string path) return;
        Attempt(() =>
        {
            var incoming = ThemeFile.Read(path, out _, allowSingle: true);
            var ids = Session.Themes.Select(t => t!["id"]!.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var themes = incoming["themes"]!.AsArray();
            var conflicts = themes.Where(t => ids.Contains(t!["id"]!.ToString())).ToList();
            int added = themes.Count - conflicts.Count;
            bool replace = false;
            if (conflicts.Count > 0)
            {
                var names = string.Join(", ", conflicts.Take(4).Select(t => t!["id"]!.ToString()));
                var choice = MessageBox.Show(this,
                    $"Add {added} new themes. Replace {conflicts.Count} matching IDs, including any unsaved changes to them?\n\n" +
                    $"{names}{(conflicts.Count > 4 ? "…" : "")}\n\nYes replaces matches. No skips matches. Cancel stops the import.",
                    "Matching themes", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
                if (choice == MessageBoxResult.Cancel) return;
                replace = choice == MessageBoxResult.Yes;
            }
            int next = added > 0 ? Session.Themes.Count : Index;
            Session.Merge(incoming, replace);
            RefreshList(next);
            Announce($"Added {added}   ·   {(replace ? "Replaced" : "Skipped")} {conflicts.Count}" +
                (Session.Dirty ? "   ·   Unsaved changes" : ""));
        });
    }

    private void ExportMenu(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = PlacementMode.Bottom;
        button.ContextMenu.IsOpen = true;
    }

    private void ExportTheme(object sender, RoutedEventArgs e) => Attempt(() => WriteCopy(Index, true));
    private void ExportCollection(object sender, RoutedEventArgs e) => Attempt(() => WriteCopy(null, true));

    private void Shortcut(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.S) Save(true);
        else if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.S) Save(false);
            else if (e.Key == Key.O) Open(sender, e);
            else if (e.Key == Key.N && !editing) Create(sender, e);
            else if (e.Key == Key.Enter && editing) Apply();
            else return;
        }
        else return;
        e.Handled = true;
    }
}
