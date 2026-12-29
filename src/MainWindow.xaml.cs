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
    private bool HasChanges => Session.Dirty || creating || editing && draft.HasChanges(Session, Index);
    private int Index { get; set; } = -1;

    public MainWindow() : this(RecentCollection.ForCurrentUser()) { }

    internal MainWindow(RecentCollection recent)
    {
        this.recent = recent;
        Session = new CollectionSession(recent);
        InitializeComponent();
        InitializeThemeMenus();
        InitializeFeedback();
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
            path = recent.StartupPath(argument) ?? PaletteLibrary.DefaultPath;
            Session.Open(path);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            RefreshList(0);
            string message = path == null ? "Could not read the last collection path."
                : $"Could not open {Path.GetFileName(path)}.";
            feedback.Error($"{message} Choose Open to try another file.\n{ex.Message}" +
                (path == null ? "" : $"\n{path}"));
            return;
        }
        feedback.Reset();
        RefreshList(0);
    }

    private static bool IsFileError(Exception ex) => ex is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Text.Json.JsonException;

    private bool Attempt(Action action, StatusAction source = StatusAction.Other)
    {
        try { action(); return true; }
        catch (Exception ex) when (IsFileError(ex))
        {
            feedback.Error(ex.Message, source);
            MessageBox.Show(this, ex.Message, "JAM Theme Builder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    private void Announce()
    {
        bool dirty = HasChanges;
        Title = $"{(dirty ? "*" : "")}{Session.Title} — JAM Theme Builder";
        SaveButton.ToolTip = Session.Path == null ? "Save collection (Ctrl+S)" : $"Save collection (Ctrl+S)\n{Session.Path}";
        System.Windows.Automation.AutomationProperties.SetHelpText(SaveButton, (string)SaveButton.ToolTip);
        feedback.Update(dirty, editing ? draft.ValidationWarning : null, recent.Warning ?? appearanceWarning);
        CreateButton.IsEnabled = !editing && Themes.SelectedItems.Count <= 1;
        FindTheme.IsEnabled = !editing;
        Transfers.IsEnabled = !editing;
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
        var variants = ThemeFields.VariantNames(Session.Themes);
        foreach (var theme in Session.Themes)
        {
            var strip = new UniformGrid { Rows = 1, Height = 12, Width = 74, Margin = new Thickness(4, 0, 0, 0) };
            foreach (var key in ThemeFile.Swatches)
                strip.Children.Add(new Border { Background = BrushFor(theme!["swatches"]![key]!.ToString()),
                    Margin = new Thickness(0, 0, 2, 0), CornerRadius = new CornerRadius(2) });
            var name = theme!["name"]!.ToString();
            string mode = ThemeFields.Mode(theme);
            string label = $"{name}, {mode}";
            var row = new DockPanel();
            DockPanel.SetDock(strip, Dock.Right);
            row.Children.Add(strip);
            if (variants.Contains(name))
                row.Children.Add(new TextBlock { Text = mode == "Dark" ? "\uE708" : "\uE706",
                    FontFamily = AppearanceButton.FontFamily, FontSize = 13, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0) });
            row.Children.Add(new TextBlock { Text = name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
            var item = new ListBoxItem { Padding = new Thickness(7, 2, 4, 2), MinHeight = 27, Margin = new Thickness(0),
                Content = row, Tag = $"{name} {mode} " + theme["id"] + " " + theme["description"],
                ToolTip = (theme["description"]?.ToString() is { Length: > 0 } description ? label + "\n" + description : label)
                    + "\n" + Themes.ToolTip,
                HorizontalContentAlignment = HorizontalAlignment.Stretch };
            System.Windows.Automation.AutomationProperties.SetName(item, label);
            item.ContextMenu = rowMenu;
            item.PreviewMouseDown += (_, e) =>
            {
                // Keep the editor and any multi-selection intact on right-click.
                if (editing || e.ChangedButton == MouseButton.Right) e.Handled = true;
            };
            Themes.Items.Add(item);
        }
        if (Themes.Items.Count > 0)
        {
            Themes.SelectedIndex = Math.Clamp(selection, 0, Themes.Items.Count - 1);
            Themes.ScrollIntoView(Themes.SelectedItem);
        }
        refreshing = false;
        ShowSelection();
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
        if (refreshing) return;
        if (editing)
        {
            // Keyboard navigation and automation must not redirect an open draft.
            refreshing = true;
            Themes.UnselectAll();
            Themes.SelectedIndex = Index;
            refreshing = false;
            return;
        }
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
        Index = Themes.SelectedIndex;
        Workspace.Visibility = count == 1 ? Visibility.Visible : Visibility.Collapsed;
        MultiSelection.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = Themes.Items.Count == 0 ? "Choose Create or Import to add a theme." : "Select a theme to preview or edit it.";
        if (count > 1) SelectionTitle.Text = $"{count} themes selected";
        if (count == 1) Populate(Session.Themes[Index]!.DeepClone().AsObject());
        UpdatePreviewWindow();
        Announce();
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
        if (draft.ValidationWarning != null)
        {
            Announce();
            return false;
        }
        int next = creating ? Themes.Items.Count : Index;
        if (!Attempt(() => draft.Apply(Session, next))) return false;
        RefreshList(next);
        return true;
    }

    internal void ApplyEdit(object sender, RoutedEventArgs e) => Apply();

    private void Remove(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, $"Remove “{ThemeName.Text}” ({draft.Appearance}) from this collection?\nThe file will change when you save.",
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
        if (!Attempt(() => Session.Open(path), StatusAction.Open)) return;
        feedback.Reset();
        RefreshList(0);
    }

    private string? ChooseOutput(bool export, int? selected = null, CollectionSession? source = null)
    {
        var dialog = new SaveFileDialog
        {
            Title = export ? "Export a copy" : "Save collection as",
            FileName = selected is int i
                ? ThemeExports.DefaultFileName((source ?? Session).Themes[i]!, Session.Themes)
                : "collection.json",
            DefaultExt = ".json", Filter = Filter, OverwritePrompt = false
        };
        return dialog.ShowDialog(this) == true ? dialog.FileName : null;
    }

    private byte[]? CheckOutput(string target)
    {
        if (!string.Equals(Path.GetExtension(target), ".json", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose a filename ending in .json.");
        byte[]? existing = null;
        if (!Session.IsCurrent(target) && File.Exists(target))
        {
            // Never overwrite unreadable or malformed data through Save As or Export.
            ThemeFile.Read(target, out existing, allowSingle: true);
        }
        return existing;
    }

    private bool ConfirmReplace(string target) => MessageBox.Show(this, $"Replace the entire file?\n{target}",
        "Replace file", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;

    private bool Save(bool choosePath)
    {
        if (!Apply()) return false;
        string? target = choosePath || Session.Path == null ? ChooseOutput(false) : Session.Path;
        if (target == null) return false;
        bool written = false;
        if (!Attempt(() =>
        {
            var existing = choosePath || Session.Path == null ? CheckOutput(target) : null;
            if (existing != null && !ConfirmReplace(target)) return;
            Session.Save(target, existing);
            written = true;
        }, StatusAction.Save) || !written) return false;
        Announce();
        feedback.Saved();
        return true;
    }

    private void SaveCurrent(object sender, RoutedEventArgs e) => Save(false);
    private void SaveAs(object sender, RoutedEventArgs e) => Save(true);

    private void OpenButtonMenu(object sender, RoutedEventArgs e)
    {
        var button = (Button)sender;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = PlacementMode.Bottom;
        button.ContextMenu.IsOpen = true;
    }

    private void Shortcut(object sender, KeyEventArgs e)
    {
        if (transfer != null)
        {
            if (e.Key == Key.Escape)
            {
                CancelPendingTransfer();
                e.Handled = true;
            }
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

    private void ShowKeys(object sender, RoutedEventArgs e) => ShowOwned(new ShortcutsWindow());
}
