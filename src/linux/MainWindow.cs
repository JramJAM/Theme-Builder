// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    internal readonly ApplicationWindow Window;
    internal readonly CollectionSession Session;
    internal readonly Appearance Appearance;
    private readonly RecentCollection recent;
    // Keep the toolbar fixed while compact windows can scroll the workspace.
    private readonly Grid body = Grid.New();
    private readonly Box sidebar = Column(8).Inset(10);
    private readonly Box transfers = Row(4);
    internal readonly Entry ThemeSearch = Search("Find a theme");
    private readonly Label noThemes = Text("No matching themes", "dim-label");
    private readonly Box workspace = Row(0), actions = Row(), draftActions = Row();
    private readonly VariantDrafts variants = new();
    private readonly Label pairCount = Text("", "dim-label");
    private readonly Label count = Text("", "heading", true);
    internal readonly ListBox Themes = ListBox.New();
    private readonly ThemeSidebar themeSidebar = new();
    private readonly List<(Action Update, Button? Toggle)> rowControls = new();
    private readonly Label empty = Text(""), multi = Text("", "title-2");
    private readonly Box selected = Column(14);
    private readonly Button create, exportSelected;
    private bool refreshing, editing, creating, appearanceDeferred;
    private int index = -1;

    internal MainWindow(Gtk.Application app, RecentCollection recent)
    {
        this.recent = recent;
        Appearance = new Appearance(recent, Announce);
        Session = new CollectionSession(recent);
        Window = ApplicationWindow.New(app);
        Compact(Window);
        windows = recent.LoadWindows();
        mainPlacement = new WindowPlacement(Window, windows.Main, 1280, 800);
        Window.OnMap += (_, _) => { if (windows.Detached && PreviewWindow == null) PopOut(); };
        Window.OnUnrealize += (_, _) =>
        {
            PreviewWindow?.Destroy();
            Feedback.Dispose();
            Appearance.Dispose();
        };
        Window.OnCloseRequest += (_, _) => CloseRequested();

        var layout = Column(0);
        PaletteStyle.SetContent(Window, layout);
        WatchCorner(layout);
        layout.Append(BuildToolbar());
        layout.Append(Separator.New(Orientation.Horizontal));
        body.HeightRequest = 510;
        layout.Append(Scroll(body));
        body.Vexpand = true;
        body.Attach(sidebar, 0, 0, 1, 1);
        sidebar.AddCssClass("sidebar");
        sidebar.WidthRequest = 210;
        sidebar.Hexpand = false;
        var tools = Row();
        tools.Append(count);
        create = Command("+  Create", Create, "Start from the selected theme or desktop colors (Ctrl+N)");
        tools.Append(create);
        sidebar.Append(tools);
        sidebar.Append(dockEmpty = Command("Dock preview", Dock));
        sidebar.Append(ThemeSearch);
        ThemeSearch.OnChanged += (_, _) => { if (!refreshing) FilterThemes(); };
        noThemes.Visible = false;
        sidebar.Append(noThemes);
        Themes.AddCssClass("theme-list");
        Themes.SelectionMode = SelectionMode.Multiple;
        Themes.OnSelectedRowsChanged += (_, _) =>
        {
            if (refreshing) return;
            if (!editing) { SelectionChanged(); return; }
            // Keyboard and accessibility actions must respect the draft selection lock too.
            refreshing = true;
            Themes.UnselectAll();
            if (index >= 0) Themes.SelectRow(Themes.GetRowAtIndex(themeSidebar.RowOf(index)));
            refreshing = false;
        };
        Themes.TooltipText = "Themes. Use Ctrl or Shift to select multiple rows. Right-click or press Shift+F10 for theme options.";
        AccessibleName(Themes, Themes.TooltipText);
        var list = Scroll(Themes);
        list.Hexpand = false;
        list.HscrollbarPolicy = PolicyType.Never;
        sidebar.Append(list);
        sidebar.Append(pairCount);
        BuildThemeMenus();
        transfers.Append(Command("Import", Import, "Add themes from one or more JSON files"));
        var menu = MenuButton.New();
        menu.Label = "Export";
        var popup = Popover.New();
        var choices = Column(4);
        exportSelected = Command("Selected theme…", () => { popup.Popdown(); Export(true); });
        choices.Append(exportSelected);
        choices.Append(Command("Whole collection…", () => { popup.Popdown(); Export(false); }));
        popup.Child = choices;
        menu.SetPopover(popup);
        transfers.Append(menu);
        body.Attach(Separator.New(Orientation.Vertical), 1, 0, 1, 1);
        body.Attach(empty, 2, 0, 1, 1);
        empty.Hexpand = true;
        empty.Xalign = .5f;
        empty.AddCssClass("title-3");
        body.Attach(selected, 3, 0, 1, 1);
        selected.Halign = selected.Valign = Align.Center;
        selected.Hexpand = true;
        selected.Append(multi);
        multi.Xalign = .5f;
        selected.Append(Text("Export one JSON file per selected theme. Linked versions stay together."));
        selected.Append(Command("Export selected themes…", () => Export(true), primary: true));
        body.Attach(workspace, 4, 0, 1, 1);
        workspace.Hexpand = true;
        BuildEditor();
        Appearance.Changed += SyncSidebarAppearance;
        var keys = EventControllerKey.New();
        keys.PropagationPhase = PropagationPhase.Capture;
        keys.OnKeyPressed += (_, e) => Shortcut(e.Keyval, e.State);
        Window.AddController(keys);
    }

    private void Shortcuts() => Run(async () =>
    {
        if (await Ask("Keyboard shortcuts", """
            F1                  Keyboard shortcuts
            Ctrl+N          Create a theme
            Ctrl+F           Find a theme
            Ctrl+O          Open a collection
            Ctrl+S           Save collection
            Ctrl+Shift+S  Save as
            Ctrl+Enter    Apply edits
            Shift+F10     Theme options on the focused theme
            Escape         Cancel a transfer or close a dialog

            In the sidebar, click the sun or moon to edit the linked version.
            Compare Light & Dark shows both versions. Select one to edit it.
            Apply and Cancel affect only that version. Save collection keeps both.
            In the toolbar, click the sun or moon to change the app and all linked versions.
            Right-click or Shift-click the toolbar icon to restore System Default.
            Use Ctrl or Shift to select multiple themes.
            Use the arrow keys in the role grid and Space to assign a swatch.
            """, "Close", "License") == 1) ShowLicense();
    });

    private void FilterThemes()
    {
        var query = ThemeSearch.GetText().Trim();
        int matches = 0;
        var before = Selection();
        bool renamed = false;
        refreshing = true;
        foreach (var (i, item) in themeSidebar.Rows.Index())
        {
            int previous = item.Index;
            string name = item.Name;
            bool match = item.Match(query);
            renamed |= name != item.Name;
            if (previous != item.Index) rowControls[i].Update();
            var row = Themes.GetRowAtIndex(i)!;
            row.Visible = match;
            if (match) matches++;
            else if (row.IsSelected()) Themes.UnselectRow(row);
        }
        if (renamed) ResortThemes();
        if (matches > 0 && Selection().Length == 0)
            Themes.SelectRow(Enumerable.Range(0, themeSidebar.Rows.Count)
                .Select(i => Themes.GetRowAtIndex(i)!).First(row => row.Visible));
        refreshing = false;
        if (!before.SequenceEqual(Selection())) SelectionChanged();
        count.SetText(query.Length == 0 ? $"Themes  {matches}" : $"Themes  {matches}/{themeSidebar.Rows.Count}");
        noThemes.Visible = matches == 0 && themeSidebar.Rows.Count > 0;
    }

    internal void Start(string? argument)
    {
        try
        {
            Session.OpenStartup(argument, out _);
            Feedback.Reset();
            Refresh();
        }
        catch (Exception ex) when (FileError(ex))
        {
            Refresh();
            Feedback.Error("Could not open the last collection. Choose Open to try again.  ·  " + ex.Message);
        }
    }

    internal int[] Selection()
    {
        var indices = new List<int>();
        Themes.SelectedForeach((_, row) => indices.Add(themeSidebar.Rows[row.GetIndex()].Index));
        return indices.ToArray();
    }

    private void ClearRows()
    {
        while (Themes.GetFirstChild() is Widget child) Themes.Remove(child);
        rowControls.Clear();
    }

    private void ResortThemes()
    {
        var previous = themeSidebar.Rows;
        if (!themeSidebar.Resort()) return;
        var state = previous.Index().ToDictionary(entry => entry.Item, entry =>
        {
            var row = Themes.GetRowAtIndex(entry.Index)!;
            return (row.Visible, Selected: row.IsSelected());
        });
        ClearRows();
        foreach (var item in themeSidebar.Rows)
        {
            var row = AddThemeRow(item);
            row.Visible = state[item].Visible;
            if (state[item].Selected) Themes.SelectRow(row);
        }
    }

    private void SyncSidebarAppearance()
    {
        // A file action may be replacing the document or awaiting confirmation
        // for a specific variant. Finish that action before moving the selection.
        appearanceDeferred = busy;
        if (busy) return;
        bool pending = DraftPending;
        if (!themeSidebar.SyncAppearance(Appearance.Dark, pending ? index : -1)) return;
        refreshing = true;
        foreach (var controls in rowControls)
            if (controls.Toggle != null) controls.Update();
        ResortThemes();
        refreshing = false;
        if (!pending && index >= 0 && themeSidebar.Rows[themeSidebar.RowOf(index)].Index != index)
            SelectionChanged(keepTab: true);
        else if (pending) Announce();
    }

    private void Refresh(int position = -1, bool followMode = false)
    {
        refreshing = true;
        editing = creating = false;
        ClearRows();
        ThemeSearch.SetText("");
        noThemes.Visible = false;
        int selectedRow = themeSidebar.Refresh(Session.Themes, position, Appearance.Dark, followMode);
        count.SetText($"Themes  {themeSidebar.Rows.Count}");
        int pairs = themeSidebar.Rows.Count(row => row.Paired);
        pairCount.SetText(pairs == 1 ? "1 linked pair" : $"{pairs} linked pairs");
        foreach (var item in themeSidebar.Rows) AddThemeRow(item);
        if (selectedRow >= 0)
        {
            var row = Themes.GetRowAtIndex(selectedRow)!;
            Themes.SelectRow(row);
            row.GrabFocus();
        }
        refreshing = false;
        SelectionChanged();
    }

    private ListBoxRow AddThemeRow(ThemeRow item)
    {
        var content = Row(5);
        string Icon() => item.Dark ? "weather-clear-night-symbolic" : "weather-clear-symbolic";
        Button? toggle = null;
        if (item.Paired)
        {
            toggle = Button.New();
            toggle.Valign = Align.Center;
            toggle.AddCssClass("variant");
            toggle.AddCssClass("flat");
            content.Append(toggle);
        }
        else if (item.ShowMode) content.Append(Image.NewFromIconName(Icon()));
        var name = Text(item.Name, null, true);
        content.Append(name);
        var strip = Row(2);
        strip.Homogeneous = true;
        strip.Hexpand = false;
        strip.Valign = Align.Center;
        strip.WidthRequest = 55;
        var chips = ThemeFile.Swatches.Select(key => Chip(() => item.Theme["swatches"]![key]!.ToString(), 12)).ToArray();
        foreach (var chip in chips) strip.Append(chip);
        content.Append(strip);
        Themes.Append(content);
        var row = (ListBoxRow)content.GetParent()!;
        void Update()
        {
            name.SetText(item.Name);
            content.TooltipText = $"{item.Label}\n{Themes.TooltipText}";
            AccessibleName(row, item.Label);
            foreach (var chip in chips) chip.QueueDraw();
            if (toggle == null) return;
            toggle.IconName = Icon();
            if (toggle.Sensitive) toggle.TooltipText = item.ToggleHelp;
            AccessibleName(toggle, item.ToggleHelp);
        }
        rowControls.Add((Update, toggle));
        Update();
        if (toggle == null) return row;
        toggle.OnClicked += (_, _) =>
        {
            if (refreshing || busy || row.GetParent() != Themes) return;
            if (DraftPending)
            {
                if (item.Index == index) SwitchVariant();
                return;
            }
            string previousName = item.Name;
            item.Toggle();
            Update();
            refreshing = true;
            Themes.UnselectAll();
            if (previousName != item.Name) ResortThemes();
            var current = Themes.GetRowAtIndex(themeSidebar.RowOf(item.Index))!;
            Themes.SelectRow(current);
            if (current != row) current.GrabFocus();
            refreshing = false;
            SelectionChanged(keepTab: true);
        };
        return row;
    }

    private void SelectionChanged(bool keepTab = false)
    {
        int[] rows = Selection();
        index = rows.Length == 1 ? rows[0] : -1;
        exportSelected.Sensitive = rows.Length > 0;
        exportSelected.Label = rows.Length > 1 ? $"Selected themes ({rows.Length})…" : "Selected theme…";
        empty.Visible = rows.Length == 0;
        empty.SetText(Session.Themes.Count == 0 ? "Choose Create or Import to add a theme." :
            "Select a theme to preview or edit it.");
        selected.Visible = rows.Length > 1;
        multi.SetText($"{rows.Length} themes selected");
        workspace.Visible = rows.Length == 1;
        if (index >= 0) Populate(Session.Themes[index]!.DeepClone().AsObject(), keepTab);
        else variants.Reset(Session, -1, draft);
        SyncPreview();
        Announce();
    }

    internal void Create()
    {
        if (!create.Sensitive || editing || busy) return;
        creating = true;
        empty.Visible = false;
        workspace.Visible = true;
        Populate(Session.Create(index));
        Edit();
    }

    internal void Edit()
    {
        editing = true;
        Announce();
        if (PreviewWindow == null) SelectTab(1);
        Fields["name"].GrabFocus();
        Fields["name"].SelectRegion(0, -1);
    }

    internal void SwitchVariant()
    {
        if (busy || !workspace.Visible || !variants.CanCompare(draft)) return;
        int target = variants.OtherIndex;
        var next = variants.Switch(index, draft);
        int row = themeSidebar.RowOf(index);
        refreshing = true;
        themeSidebar.Rows[row].Toggle();
        rowControls[row].Update();
        ResortThemes();
        index = target;
        refreshing = false;
        LoadDraft(next, keepTab: true);
        Announce();
    }

    internal void CancelEdit()
    {
        if (variants.OtherPending(Session)) FinishVariant();
        else Refresh(index);
    }

    private void FinishVariant()
    {
        LoadDraft(variants.Finish(Session, index), keepTab: true);
        Announce();
    }

    internal void Apply()
    {
        if (!editing) return;
        int next = creating ? Session.Themes.Count : index;
        bool preserveOther = variants.OtherPending(Session);
        draft.Apply(Session, next);
        if (preserveOther) FinishVariant();
        else Refresh(next);
    }

    private bool DraftPending => creating || editing && (draft.HasChanges(Session, index) || variants.OtherPending(Session));
    private bool HasChanges => Session.Dirty || DraftPending;

    private void Announce()
    {
        bool pending = DraftPending;
        bool dirty = Session.Dirty || pending;
        foreach (var (i, controls) in rowControls.Index())
        {
            if (controls.Toggle is not { } toggle) continue;
            bool locked = pending && (themeSidebar.Rows[i].Index != index || !variants.CanCompare(draft));
            if (toggle.Sensitive == !locked) continue;
            toggle.Sensitive = !locked;
            toggle.TooltipText = locked ? "Apply or cancel your changes before switching versions." :
                themeSidebar.Rows[i].ToggleHelp;
        }
        Window.Title = $"{(dirty ? "*" : "")}{Session.Title} — JAM Theme Builder";
        saveCollection.TooltipText = "Save collection (Ctrl+S)\n" +
            (Session.Path ?? "Choose Save as to create a working file.");
        bool otherPending = variants.OtherPending(Session);
        AppearanceField.Sensitive = LinkField.Sensitive = !otherPending;
        var warning = editing ? draft.ValidationWarning : null;
        if (otherPending && variants.Other!.ValidationWarning is string problem)
            warning ??= $"{variants.Other.Appearance} · {problem}";
        Feedback.Update(dirty, warning, recent.Warning ?? Appearance.Warning);
        if (workspace.Visible) SyncComparison();
        create.Sensitive = !editing && !selected.Visible;
        ThemeSearch.Sensitive = transfers.Sensitive = !editing;
        actions.Visible = !editing;
        draftActions.Visible = editing;
    }

    internal bool Shortcut(uint key, Gdk.ModifierType state)
    {
        string? name = Gdk.Functions.KeyvalName(Gdk.Functions.KeyvalToLower(key));
        if (busy)
        {
            if (name != "Escape" || transfer == null) return false;
            CancelTransfer();
            return true;
        }
        state &= Gtk.Functions.AcceleratorGetDefaultModMask();
        if (ThemeMenu.GetMapped() || DraftOptions.GetPopover()!.GetMapped()) return false;
        if ((state == Gdk.ModifierType.ShiftMask && name == "F10" || state == 0 && name == "Menu") &&
            Window.GetFocus() is ListBoxRow row && row.GetParent() == Themes)
            return ShowThemeOptions(row);
        if (state == (Gdk.ModifierType.ControlMask | Gdk.ModifierType.ShiftMask) && name == "s") Write(true);
        else if (state == 0 && name == "F1") Shortcuts();
        else if (state != Gdk.ModifierType.ControlMask) return false;
        else if (name == "s") Write(false);
        else if (name == "o") Open();
        else if (name == "f" && !editing) ThemeSearch.GrabFocus();
        else if (name == "n" && !editing) Create();
        else if (name is "Return" or "KP_Enter" && editing) ApplyDraft();
        else return false;
        return true;
    }
}
