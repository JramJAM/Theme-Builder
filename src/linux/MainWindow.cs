// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    internal readonly ApplicationWindow Window;
    internal readonly CollectionSession Session;
    internal readonly Appearance Appearance = new();
    private readonly RecentCollection recent;
    private readonly Box toolbar = Row(), body = Row(0), sidebar = Column(8).Inset(10);
    private readonly Box transfers = Row(4);
    internal readonly Entry ThemeSearch = Search("Find a theme");
    private readonly Label noThemes = Text("No matching themes", "dim-label"), version = Text("");
    private readonly Box workspace = Column(8).Inset(12), actions = Row(), draftActions = Row();
    private readonly Label count = Text("", "heading", true), file = Text("", null, true);
    internal readonly Label Status = Text("", null, true);
    internal readonly ListBox Themes = ListBox.New();
    private readonly Label empty = Text(""), multi = Text("", "title-2");
    private readonly Box selected = Column(14);
    private readonly Button create, exportSelected, cancel;
    private bool refreshing, editing, creating;
    private int index = -1;

    internal MainWindow(Gtk.Application app, RecentCollection recent)
    {
        this.recent = recent;
        Session = new CollectionSession(recent);
        Window = ApplicationWindow.New(app);
        Compact(Window);
        windows = recent.LoadWindows();
        mainPlacement = new WindowPlacement(Window, windows.Main, 1280, 800);
        Window.OnMap += (_, _) => { if (windows.Detached && PreviewWindow == null) PopOut(); };
        Window.OnUnrealize += (_, _) => PreviewWindow?.Destroy();
        Window.OnCloseRequest += (_, _) => CloseRequested();

        var layout = Column(0);
        layout.SetSizeRequest(850, 560);
        var client = Scroll(layout);
        Window.SetChild(client);
        WatchCorner(client);
        layout.Append(toolbar.Inset(8));
        toolbar.Append(Text("JAM Theme Builder", "title-3"));
        toolbar.Append(Separator.New(Orientation.Vertical));
        toolbar.Append(file);
        toolbar.Append(dockEmpty = Command("Dock preview", Dock));
        toolbar.Append(transfers);
        toolbar.Append(Separator.New(Orientation.Vertical));
        toolbar.Append(Command("Open", Open, "Open a collection (Ctrl+O)"));
        toolbar.Append(Command("Save as", () => Write(true), "Switch working file (Ctrl+Shift+S)"));
        toolbar.Append(Command("Save collection", () => Write(false), "Save collection (Ctrl+S)", true));
        layout.Append(Separator.New(Orientation.Horizontal));
        layout.Append(body);
        body.Vexpand = true;
        body.Append(sidebar);
        sidebar.WidthRequest = 210;
        sidebar.Hexpand = false;
        var tools = Row();
        tools.Append(count);
        create = Command("+  Create", Create, "Start from the selected theme or desktop colors (Ctrl+N)");
        tools.Append(create);
        sidebar.Append(tools);
        sidebar.Append(ThemeSearch);
        ThemeSearch.OnChanged += (_, _) => { if (!refreshing) FilterThemes(); };
        noThemes.Visible = false;
        sidebar.Append(noThemes);
        Themes.AddCssClass("theme-list");
        Themes.SelectionMode = SelectionMode.Multiple;
        Themes.OnSelectedRowsChanged += (_, _) => { if (!refreshing && !editing) SelectionChanged(); };
        Themes.TooltipText = "Themes. Use Ctrl or Shift to select multiple rows.";
        var list = Scroll(Themes);
        list.Hexpand = false;
        list.HscrollbarPolicy = PolicyType.Never;
        sidebar.Append(list);
        var hint = Text("Ctrl or Shift to select multiple", "dim-label");
        hint.AddCssClass("compact");
        hint.Xalign = .5f;
        sidebar.Append(hint);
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
        body.Append(Separator.New(Orientation.Vertical));
        body.Append(empty);
        empty.Hexpand = true;
        empty.Xalign = .5f;
        empty.AddCssClass("title-3");
        body.Append(selected);
        selected.Halign = selected.Valign = Align.Center;
        selected.Hexpand = true;
        selected.Append(multi);
        multi.Xalign = .5f;
        selected.Append(Text("Export one JSON file per theme, or select one theme to edit it."));
        selected.Append(Command("Export selected themes…", () => Export(true), primary: true));
        body.Append(workspace);
        workspace.Hexpand = true;
        BuildEditor();
        layout.Append(Separator.New(Orientation.Horizontal));
        var footer = Row(12).Inset(4);
        footer.AddCssClass("footer");
        footer.AddCssClass("compact");
        footer.Append(Status);
        cancel = Command("Cancel", CancelTransfer, "Cancel transfer (Escape)");
        cancel.Visible = false;
        footer.Append(cancel);
        footer.Append(Appearance.Status);
        footer.Append(version);
        footer.Append(Text("Schema 2"));
        footer.Append(Command("Shortcuts", Shortcuts));
        layout.Append(footer);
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
            Escape         Cancel a transfer or close a dialog

            Use Ctrl or Shift to select multiple themes.
            Use the arrow keys in the role grid and Space to assign a swatch.
            """, "Close", "License") == 1) ShowLicense();
    });

    private void FilterThemes()
    {
        var query = ThemeSearch.GetText().Trim();
        int matches = 0;
        var before = Selection();
        ListBoxRow? first = null;
        refreshing = true;
        foreach (var (i, theme) in Session.Themes.Index())
        {
            bool match = new[] { "name", "id", "description" }.Any(key =>
                theme![key]!.ToString().Contains(query, StringComparison.OrdinalIgnoreCase));
            var row = Themes.GetRowAtIndex(i)!;
            row.Visible = match;
            if (match) { first ??= row; matches++; }
            else if (row.IsSelected()) Themes.UnselectRow(row);
        }
        if (first != null && Selection().Length == 0) Themes.SelectRow(first);
        refreshing = false;
        if (!before.SequenceEqual(Selection())) SelectionChanged();
        count.SetText(query.Length == 0 ? $"Themes  {matches}" : $"Themes  {matches}/{Session.Themes.Count}");
        noThemes.Visible = matches == 0 && Session.Themes.Count > 0;
    }

    internal void Start(string? argument)
    {
        try
        {
            if (recent.StartupPath(argument) is string path) Session.Open(path);
            Refresh(0);
        }
        catch (Exception ex) when (FileError(ex))
        {
            Refresh(0);
            Announce("Could not open the last collection. Choose Open to try again.  ·  " + ex.Message);
        }
    }

    internal int[] Selection()
    {
        var indices = new List<int>();
        Themes.SelectedForeach((_, row) => indices.Add(row.GetIndex()));
        return indices.ToArray();
    }

    private void Refresh(int position)
    {
        refreshing = true;
        editing = creating = false;
        while (Themes.GetFirstChild() is Widget child) Themes.Remove(child);
        ThemeSearch.SetText("");
        noThemes.Visible = false;
        count.SetText($"Themes  {Session.Themes.Count}");
        foreach (var theme in Session.Themes)
        {
            var row = Row(5);
            var name = theme!["name"]!.ToString();
            row.Append(Text(name, null, true));
            var strip = Row(2);
            strip.Homogeneous = true;
            strip.Hexpand = false;
            strip.Valign = Align.Center;
            strip.WidthRequest = 75;
            foreach (var key in ThemeFile.Swatches)
            {
                string color = theme["swatches"]![key]!.ToString();
                strip.Append(Chip(() => color, 12));
            }
            row.Append(strip);
            row.TooltipText = theme["id"]!.ToString();
            Themes.Append(row);
        }
        if (Session.Themes.Count > 0)
        {
            var row = Themes.GetRowAtIndex(Math.Clamp(position, 0, Session.Themes.Count - 1))!;
            Themes.SelectRow(row);
            sidebar.Sensitive = true;
            row.GrabFocus();
        }
        refreshing = false;
        SelectionChanged();
        Announce();
    }

    private void SelectionChanged()
    {
        int[] rows = Selection();
        index = rows.Length == 1 ? rows[0] : -1;
        create.Sensitive = rows.Length <= 1;
        exportSelected.Sensitive = rows.Length > 0;
        exportSelected.Label = rows.Length > 1 ? $"Selected themes ({rows.Length})…" : "Selected theme…";
        empty.Visible = rows.Length == 0;
        empty.SetText(Session.Themes.Count == 0 ? "Choose Create or Import to add a theme." :
            "Select a theme to preview or edit it.");
        selected.Visible = rows.Length > 1;
        multi.SetText($"{rows.Length} themes selected");
        workspace.Visible = rows.Length == 1;
        if (index >= 0) Populate(Session.Themes[index]!.DeepClone().AsObject());
        SyncPreview();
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

    private void Edit()
    {
        editing = true;
        Announce();
        if (PreviewWindow == null) SelectTab(1);
        Fields["name"].GrabFocus();
        Fields["name"].SelectRegion(0, -1);
    }

    internal void CancelEdit() => Refresh(index);

    internal void Apply()
    {
        if (!editing) return;
        int next = creating ? Session.Themes.Count : index;
        draft.Apply(Session, next);
        Refresh(next);
    }

    private void Announce(string? note = null)
    {
        string name = Path.GetFileName(Session.Path) ?? "No collection open";
        Window.Title = $"{(editing || Session.Dirty ? "*" : "")}{name} — JAM Theme Builder";
        file.SetText(name);
        version.SetText($"Collection {Session.Document["collectionVersion"]}");
        file.TooltipText = Session.Path ?? "Choose Save as to create a working file.";
        string message = note ?? (editing ? "Editing  ·  Apply to keep changes in the collection or Save to write them to disk."
            : Session.Dirty ? "Unsaved changes  ·  Save to update the collection file."
            : Session.Path != null ? $"Saved  ·  {name}" : "Choose Open to load a collection or Save as to create one.");
        Status.SetText(recent.Warning == null ? message : recent.Warning + "  ·  " + message);
        Status.TooltipText = Status.GetText();
        sidebar.Sensitive = transfers.Sensitive = !editing;
        actions.Visible = !editing;
        draftActions.Visible = editing;
    }

    internal bool Shortcut(uint key, Gdk.ModifierType state)
    {
        string? name = Gdk.Functions.KeyvalName(Gdk.Functions.KeyvalToLower(key));
        if (busy)
        {
            if (name == "Escape") CancelTransfer();
            return false;
        }
        state &= Gtk.Functions.AcceleratorGetDefaultModMask();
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
