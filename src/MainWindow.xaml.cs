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
    private readonly ThemeSidebar sidebar = new();
    private bool variantsLocked;
    private bool editing, creating, refreshing;
    private readonly VariantDrafts variants = new();
    private ThemeDraft? PartnerDraft => variants.Other;
    private bool PartnerPending => variants.OtherPending(Session);
    private bool CanCompare => draft != null && variants.CanCompare(draft);
    private bool PendingDraft => ActivePending || PartnerPending;
    private bool ActivePending => creating || editing && draft.HasChanges(Session, Index);
    private bool HasChanges => Session.Dirty || PendingDraft;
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
            Session.OpenStartup(argument, out path);
        }
        catch (Exception ex) when (IsFileError(ex))
        {
            RefreshList();
            string message = path == null ? "Could not read the last collection path."
                : $"Could not open {Path.GetFileName(path)}.";
            feedback.Error($"{message} Choose Open to try another file.\n{ex.Message}" +
                (path == null ? "" : $"\n{path}"));
            return;
        }
        feedback.Reset();
        RefreshList();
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
        bool pending = PendingDraft;
        bool dirty = Session.Dirty || pending;
        if (pending != variantsLocked)
        {
            variantsLocked = pending;
            foreach (SidebarItem item in Themes.Items) item.SetLocked(pending);
        }
        if (pending && Themes.SelectedItem is SidebarItem active) active.SetLocked(!CanCompare);
        Title = $"{(dirty ? "*" : "")}{Session.Title} — JAM Theme Builder";
        SaveButton.ToolTip = Session.Path == null ? "Save collection (Ctrl+S)" : $"Save collection (Ctrl+S)\n{Session.Path}";
        System.Windows.Automation.AutomationProperties.SetHelpText(SaveButton, (string)SaveButton.ToolTip);
        string? warning = editing ? draft.ValidationWarning : null;
        if (PartnerPending && PartnerDraft!.ValidationWarning is string problem)
            warning ??= $"{PartnerDraft.Appearance} · {problem}";
        feedback.Update(dirty, warning, recent.Warning ?? appearanceWarning);
        CreateButton.IsEnabled = !editing && Themes.SelectedItems.Count <= 1;
        FindTheme.IsEnabled = !editing;
        Transfers.IsEnabled = !editing;
        Actions.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        DraftActions.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
    }

    internal void RefreshList(int selection = -1, bool followMode = false)
    {
        refreshing = true;
        editing = creating = false;
        FindTheme.Clear();
        Themes.Items.Clear();
        int position = sidebar.Refresh(Session.Themes, selection, IsDark, followMode);
        Count.Text = $"Themes  {sidebar.Rows.Count}";
        foreach (var row in sidebar.Rows) Themes.Items.Add(new SidebarItem(this, row));
        if (position >= 0)
        {
            Themes.SelectedIndex = position;
            Themes.ScrollIntoView(Themes.SelectedItem);
        }
        refreshing = false;
        ShowSelection();
    }

    private void SyncSidebarMode()
    {
        if (transfer != null || !sidebar.SyncAppearance(IsDark, PendingDraft ? Index : -1)) return;
        refreshing = true;
        foreach (SidebarItem item in Themes.Items)
        {
            if (!item.Row.Paired) continue;
            item.RenderVariant();
            item.SetLocked(variantsLocked && (item.Row.Index != Index || !CanCompare));
        }
        ResortThemes();
        refreshing = false;
        if (Themes.SelectedItem is not SidebarItem selected || selected.Row.Index == Index) return;
        int currentTab = tab;
        ShowSelection();
        SelectTab(currentTab);
        Themes.ScrollIntoView(selected);
    }

    private void SwitchVariant(SidebarItem item)
    {
        if (transfer != null || !item.Row.Paired) return;
        if (PendingDraft)
        {
            if (item.Row.Index == Index && CanCompare) SwitchVariant();
            return;
        }
        int currentTab = tab;
        string previousName = item.Row.Name;
        item.Row.Toggle();
        item.RenderVariant();
        refreshing = true;
        Themes.UnselectAll();
        if (previousName != item.Row.Name) ResortThemes();
        item.IsSelected = true;
        Themes.ScrollIntoView(item);
        refreshing = false;
        ShowSelection();
        SelectTab(currentTab);
    }

    private void ResumeDraft(object sender, RoutedEventArgs e) => SwitchVariant();

    private void SwitchVariant()
    {
        if (transfer != null || !CanCompare || Themes.SelectedItem is not SidebarItem item) return;
        int next = variants.OtherIndex;
        var target = variants.Switch(Index, draft);
        refreshing = true;
        item.Row.Toggle();
        item.RenderVariant();
        ResortThemes();
        Themes.ScrollIntoView(item);
        refreshing = false;
        Index = next;
        Populate(target);
        Announce();
    }

    private void ResortThemes()
    {
        if (!sidebar.Resort()) return;
        var items = Themes.Items.Cast<SidebarItem>().ToDictionary(item => item.Row);
        var selected = Themes.SelectedItems.Cast<SidebarItem>().ToArray();
        Themes.Items.Clear();
        foreach (var row in sidebar.Rows) Themes.Items.Add(items[row]);
        foreach (var item in selected) item.IsSelected = true;
    }

    private void SearchThemes(object sender, TextChangedEventArgs e)
    {
        ThemeHint.Visibility = VisibleWhen(FindTheme.Text.Length == 0);
        if (refreshing) return;
        refreshing = true;
        string query = FindTheme.Text.Trim();
        int visible = 0;
        bool renamed = false;
        foreach (SidebarItem item in Themes.Items)
        {
            int before = item.Row.Index;
            string name = item.Row.Name;
            bool match = item.Row.Match(query);
            renamed |= name != item.Row.Name;
            if (before != item.Row.Index) item.RenderVariant();
            item.Visibility = VisibleWhen(match);
            if (match) visible++;
            else item.IsSelected = false;
        }
        if (renamed) ResortThemes();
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
            Themes.SelectedIndex = sidebar.RowOf(Index);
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
        Index = Themes.SelectedItem is SidebarItem item ? item.Row.Index : -1;
        Workspace.Visibility = count == 1 ? Visibility.Visible : Visibility.Collapsed;
        MultiSelection.Visibility = count > 1 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Empty.Text = Themes.Items.Count == 0 ? "Choose Create or Import to add a theme." : "Select a theme to preview or edit it.";
        if (count > 1) SelectionTitle.Text = $"{count} themes selected";
        if (count == 1) Populate(Session.Themes[Index]!.DeepClone().AsObject());
        else variants.Reset(Session, -1, null);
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

    internal void CancelEdit(object sender, RoutedEventArgs e)
    {
        if (PartnerPending) FinishVariant(Index);
        else RefreshList(Index);
    }

    private void FinishVariant(int index)
    {
        Populate(variants.Finish(Session, index));
        Announce();
    }

    private bool Apply(bool saveBoth = false)
    {
        if (!editing) return true;
        if (draft.ValidationWarning != null || saveBoth && PartnerPending && PartnerDraft!.ValidationWarning != null)
        {
            Announce();
            return false;
        }
        int next = creating ? Session.Themes.Count : Index;
        if (saveBoth && PartnerPending)
        {
            if (!Attempt(() => variants.ApplyBoth(Session, next, draft))) return false;
            RefreshList(next);
        }
        else
        {
            bool preserveOther = PartnerPending;
            if (!Attempt(() => draft.Apply(Session, next))) return false;
            if (preserveOther) FinishVariant(next);
            else RefreshList(next);
        }
        return true;
    }

    internal void ApplyEdit(object sender, RoutedEventArgs e) => Apply();

    private void Remove(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, $"Remove “{ThemeName.Text}” ({draft.Appearance}) from this collection?\nThe file will change when you save.",
            "Remove theme", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        int next = sidebar.IndexAfterRemoval(Index);
        Session.Remove(Index);
        RefreshList(next);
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
        RefreshList();
    }

    private string? ChooseOutput(bool export, int? selected = null, CollectionSession? source = null)
    {
        var dialog = new SaveFileDialog
        {
            Title = export ? "Export a copy" : "Save collection as",
            FileName = selected is int i
                ? ThemeExports.DefaultFileName(source ?? Session, i, Session.Themes)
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
        if (!Apply(saveBoth: true)) return false;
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
