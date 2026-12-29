// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Microsoft.Win32;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace JAMThemeBuilder;

public partial class MainWindow : Window
{
    private const string Filter = "Theme collections (*.json)|*.json";
    internal readonly CollectionSession Session;
    private readonly RecentCollection recent;
    private bool editing, creating, refreshing;
    private bool HasChanges => editing || Session.Dirty;
    private int Index => Themes.SelectedIndex;

    public MainWindow() : this(RecentCollection.ForCurrentUser()) { }

    internal MainWindow(RecentCollection recent)
    {
        this.recent = recent;
        Session = new CollectionSession(recent);
        InitializeComponent();
        WatchCorner();
        WatchAppearance();
        InitializeEditor();
        InitializeWindows();
    }

    internal void ShowCollection(string? argument)
    {
        // Prepare the working file, sidebar selection and preview before the first frame.
        Start(argument);
        Show();
        if (settings.Detached) PopOut(this, new RoutedEventArgs());
    }

    internal void Start(string? argument)
    {
        string? path = null;
        try
        {
            path = recent.StartupPath(argument);
            if (path != null) Session.Open(path);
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
        Transfers.IsEnabled = !editing;
        VersionText.Text = "Collection " + (editing ? draft["collectionVersion"] : Session.Document["collectionVersion"]!.ToString());
        Actions.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        DraftActions.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void RefreshList(int selection)
    {
        refreshing = true;
        editing = creating = false;
        FindTheme.Clear();
        Themes.Items.Clear();
        Count.Text = $"Themes  {Session.Themes.Count}";
        foreach (var theme in Session.Themes)
        {
            var strip = new UniformGrid { Rows = 1, Height = 12, Width = 74, Margin = new Thickness(4, 0, 0, 0) };
            foreach (var key in ThemeFile.Swatches)
                strip.Children.Add(new Border { Background = BrushFor(theme!["swatches"]![key]!.ToString()),
                    Margin = new Thickness(0, 0, 2, 0), CornerRadius = new CornerRadius(2) });
            var name = theme!["name"]!.ToString();
            var row = new DockPanel();
            DockPanel.SetDock(strip, Dock.Right);
            row.Children.Add(strip);
            row.Children.Add(new TextBlock { Text = name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
            var item = new ListBoxItem { Padding = new Thickness(7, 2, 4, 2), MinHeight = 27, Margin = new Thickness(0),
                Content = row, Tag = name + " " + theme["id"] + " " + theme["description"],
                ToolTip = name + " · " + theme["id"], HorizontalContentAlignment = HorizontalAlignment.Stretch };
            System.Windows.Automation.AutomationProperties.SetName(item, name);
            Themes.Items.Add(item);
        }
        if (Themes.Items.Count > 0)
        {
            Themes.SelectedIndex = Math.Clamp(selection, 0, Themes.Items.Count - 1);
            Themes.ScrollIntoView(Themes.SelectedItem);
        }
        refreshing = false;
        ShowSelection();
        Announce();
    }

    private void SearchThemes(object sender, TextChangedEventArgs e)
    {
        ThemeHint.Visibility = VisibleWhen(FindTheme.Text.Length == 0);
        if (refreshing) return;
        refreshing = true;
        string query = FindTheme.Text.Trim();
        int visible = 0;
        foreach (ListBoxItem item in Themes.Items)
        {
            bool match = ((string)item.Tag).Contains(query, StringComparison.OrdinalIgnoreCase);
            item.Visibility = VisibleWhen(match);
            if (match) visible++;
            else item.IsSelected = false;
        }
        Count.Text = $"Themes  {visible}";
        if (visible > 0 && Themes.SelectedIndex < 0)
            Themes.SelectedItem = Themes.Items.Cast<ListBoxItem>().First(item => item.Visibility == Visibility.Visible);
        refreshing = false;
        ShowSelection();
        if (visible == 0 && query != "") Empty.Text = "No matching themes. Clear the search to see all themes.";
    }

    private void SelectTheme(object sender, SelectionChangedEventArgs e)
    {
        if (editing || refreshing) return;
        refreshing = true;
        foreach (ListBoxItem item in e.AddedItems)
            if (item.Visibility != Visibility.Visible) item.IsSelected = false;
        refreshing = false;
        ShowSelection();
    }

    private void ShowSelection()
    {
        int count = Themes.SelectedItems.Count;
        ExportOne.IsEnabled = count > 0;
        ExportOne.Header = count > 1 ? $"Selected themes ({count})…" : "Selected theme…";
        CreateButton.IsEnabled = count <= 1;
        Workspace.Visibility = count == 1 ? Visibility.Visible : Visibility.Collapsed;
        MultiSelection.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = Themes.Items.Count == 0 ? "Choose Create or Import to add a theme." : "Select a theme to preview or edit it.";
        if (count > 1) SelectionTitle.Text = $"{count} themes selected";
        if (count == 1) Populate(Session.Themes[Index]!.DeepClone().AsObject());
        UpdatePreviewWindow();
    }

    internal void Create(object sender, RoutedEventArgs e)
    {
        if (!CreateButton.IsEnabled) return;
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
        SelectTab(1);
        nameField.Focus();
        nameField.SelectAll();
    }

    internal void CancelEdit(object sender, RoutedEventArgs e) => RefreshList(Index);

    private bool Apply()
    {
        if (!editing) return true;
        int next = creating ? Themes.Items.Count : Index;
        if (!Attempt(() => draft.Apply(Session, next))) return false;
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

    private void CheckClosing(object? sender, CancelEventArgs e)
    {
        if (transfer != null)
        {
            CancelPendingTransfer();
            e.Cancel = true;
            return;
        }
        e.Cancel = !CanLeave();
        if (!e.Cancel) SaveAndCloseWindows();
    }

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
            FileName = selected is int i
                ? ThemeExports.DefaultFileName(Session.Themes[i]!["name"]!.GetValue<string>())
                : "collection.json",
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

    private void ExportMenu(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = PlacementMode.Bottom;
        button.ContextMenu.IsOpen = true;
    }

    private void ExportCollection(object sender, RoutedEventArgs e) => Attempt(() => WriteCopy(null, true));

    private void Shortcut(object sender, KeyEventArgs e)
    {
        if (transfer != null)
        {
            if (e.Key == Key.Escape) CancelPendingTransfer();
            return;
        }
        if (e.Key == Key.F1) ShowKeys(sender, e);
        else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.S) Save(true);
        else if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.S) Save(false);
            else if (e.Key == Key.O) Open(sender, e);
            else if (e.Key == Key.N && !editing) Create(sender, e);
            else if (e.Key == Key.F && !editing) { FindTheme.Focus(); FindTheme.SelectAll(); }
            else if (e.Key == Key.Enter && editing) Apply();
            else return;
        }
        else return;
        e.Handled = true;
    }

    private void ShowKeys(object sender, RoutedEventArgs e) => MessageBox.Show(this,
        "Ctrl+O   Open collection\nCtrl+S   Save collection\nCtrl+Shift+S   Save as\nCtrl+N   Create theme\n" +
        "Ctrl+F   Find a theme\nCtrl+Enter   Apply changes\nF1   Keyboard shortcuts\n\n" +
        "Use Ctrl or Shift to select multiple themes.\nIn Color roles, use the arrow keys to move and Space to assign a color.",
        "Keyboard shortcuts", MessageBoxButton.OK, MessageBoxImage.Information);
}
