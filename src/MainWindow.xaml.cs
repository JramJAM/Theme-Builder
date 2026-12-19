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

namespace ThemesBuilder;

public partial class MainWindow : Window
{
    private const string Filter = "Theme collections (*.json)|*.json";
    internal readonly CollectionSession Session = new();
    private bool editing, creating;
    private bool HasChanges => editing || Session.Dirty;
    private int Index => Themes.SelectedIndex;

    public MainWindow()
    {
        InitializeComponent();
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
    }

    internal void Start(string? argument)
    {
        string folder = Path.Combine(AppContext.BaseDirectory, "app", "themes");
        if (argument != null && Directory.Exists(argument)) folder = argument;
        Attempt(() => Session.Open(folder));
        RefreshList(0);
        if (argument != null && !Directory.Exists(argument) && Session.CanEdit)
            ImportFile(argument);
        else if (argument == null && Session.CanEdit && File.Exists(Path.Combine(AppContext.BaseDirectory, "app", "modern-color-schemes.json")))
            Announce("Previous collection found. Use Import to bring in changes from app/modern-color-schemes.json.");
    }

    private bool Attempt(Action action)
    {
        try { action(); return true; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException
            or ArgumentException or NotSupportedException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, ex.Message, "Themes Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private void Announce(string? note = null)
    {
        string folder = Path.GetFileName(Session.Path) ?? "No folder";
        Title = $"{(HasChanges ? "*" : "")}{folder} ({Session.Themes.Count}) — Themes Builder";
        FileName.Text = $"Theme library   ·   {folder}";
        FileName.ToolTip = Session.Path;
        bool ready = Session.CanEdit;
        Status.Text = !ready ? "Read-only   ·   Check the folder and reload before editing or exporting."
            : note ?? (editing ? "Editing   ·   Apply changes to the library, or Save to write individual files."
            : Session.Dirty ? "Unsaved changes   ·   Save to update the files in your themes folder."
            : $"One file per theme   ·   Collection version {Session.Document["collectionVersion"]}");
        Status.ToolTip = Session.Path ?? Status.Text;
        Problems.Visibility = Session.Issues.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        CreateButton.IsEnabled = ImportButton.IsEnabled = Actions.IsEnabled = ready;
        SaveButton.IsEnabled = ExportAll.IsEnabled = ready;
        ExportOne.IsEnabled = ready && Index >= 0;
        foreach (Panel panel in new Panel[] { Palette, Identity, DescriptionPanel, Metadata, Roles, Treatments })
            panel.IsEnabled = ready;
        Empty.Text = ready ? "Choose Create or Import to add a theme." : "No usable themes. Check the library folder.";
        Sidebar.IsEnabled = !editing;
        Actions.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        DraftActions.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowProblems(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(this, string.Join("\n", Session.Issues.Take(8)) +
            (Session.Issues.Count > 8 ? "\nMore problems remain." : "") +
            "\n\nMove the affected files out of the folder or correct them, then choose Reload.",
            "Library problems", MessageBoxButton.OK, MessageBoxImage.Warning);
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
        if (MessageBox.Show(this, $"Remove “{ThemeName.Text}” from this library?\nSaving will delete its individual JSON file.",
            "Remove theme", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Session.Remove(Index);
        RefreshList(Index);
    }

    internal Func<MessageBoxResult>? AskToSave { get; set; }

    internal bool CanLeave()
    {
        if (!HasChanges) return true;
        var choice = AskToSave?.Invoke() ?? MessageBox.Show(this,
            "Save changes to the files in this library?\nChoosing No discards all unsaved edits.",
            "Unsaved changes", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        return choice switch
        {
            MessageBoxResult.Yes => Save(),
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
        var dialog = new OpenFolderDialog { Title = "Choose a folder of individual JSON themes" };
        if (dialog.ShowDialog(this) == true) SwitchFolder(dialog.FolderName);
    }

    private void Reload(object sender, RoutedEventArgs e) =>
        SwitchFolder(Session.Path ?? Path.Combine(AppContext.BaseDirectory, "app", "themes"));

    private void SwitchFolder(string folder)
    {
        if (CanLeave() && Attempt(() => Session.Open(folder))) RefreshList(0);
    }

    private void WriteCopy(int? selected)
    {
        var dialog = new SaveFileDialog
        {
            Title = selected.HasValue ? "Export selected theme" : "Export all themes as one collection",
            FileName = selected.HasValue ? "theme.json" : "collection.json",
            DefaultExt = ".json", OverwritePrompt = false,
            Filter = selected.HasValue ? "Individual theme (*.json)|*.json|One-theme collection (*.json)|*.json" : Filter
        };
        if (dialog.ShowDialog(this) != true) return;
        var target = dialog.FileName;
        if (!string.Equals(Path.GetExtension(target), ".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a filename ending in .json.");
        byte[]? existing = null;
        if (File.Exists(target))
        {
            // Never overwrite unreadable or malformed data through Export.
            ThemeFile.Read(target, out existing, allowSingle: true);
            if (MessageBox.Show(this, $"Replace the entire file?\n{target}", "Replace file",
                MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        }
        Session.Export(target, selected, existing, standalone: selected.HasValue && dialog.FilterIndex == 1);
        Announce($"Exported {Path.GetFileName(target)}" + (Session.Dirty ? "   ·   Library changes still unsaved" : ""));
    }

    private bool Save()
    {
        if (!Session.CanEdit || !Apply() || !Attempt(Session.Save)) return false;
        Announce("Library saved   ·   One file per theme");
        return true;
    }

    private void SaveCurrent(object sender, RoutedEventArgs e) => Save();

    private void Import(object sender, RoutedEventArgs e)
    {
        if (ChooseInput("Import a theme or collection") is string path) ImportFile(path);
    }

    private void ImportFile(string path)
    {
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

    private void ExportTheme(object sender, RoutedEventArgs e) => Attempt(() => WriteCopy(Index));
    private void ExportCollection(object sender, RoutedEventArgs e)
    {
        if (Session.CanEdit && Apply()) Attempt(() => WriteCopy(null));
    }

    private void Shortcut(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.S) ExportCollection(sender, e);
        else if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.S) Save();
            else if (e.Key == Key.O) Open(sender, e);
            else if (e.Key == Key.N && !editing && Session.CanEdit) Create(sender, e);
            else if (e.Key == Key.Enter && editing) Apply();
            else return;
        }
        else return;
        e.Handled = true;
    }
}
