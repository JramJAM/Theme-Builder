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
    private readonly Box toolbar = Row(), body = Row(0), sidebar = Column(12).Inset(14);
    private readonly Box workspace = Column(12).Inset(20), actions = Row(), draftActions = Row();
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
        Window.SetDefaultSize(1100, 810);
        Window.OnCloseRequest += (_, _) => CloseRequested();

        var layout = Column(0);
        layout.SetSizeRequest(850, 560);
        var client = Scroll(layout);
        Window.SetChild(client);
        WatchCorner(client, layout);
        layout.Append(toolbar.Inset(12));
        toolbar.Append(Text("JAM Theme Builder", "title-3"));
        toolbar.Append(Appearance.Toggle);
        toolbar.Append(file);
        toolbar.Append(Command("Open…", Open, "Open a collection (Ctrl+O)"));
        toolbar.Append(Command("Save as…", () => Write(true), "Switch working file (Ctrl+Shift+S)"));
        toolbar.Append(Command("Save", () => Write(false), "Save collection (Ctrl+S)", true));
        layout.Append(Separator.New(Orientation.Horizontal));
        layout.Append(body);
        body.Vexpand = true;
        body.Append(sidebar);
        sidebar.WidthRequest = 228;
        sidebar.Hexpand = false;
        var tools = Row();
        tools.Append(count);
        create = Command("+  Create", Create, "Start from the selected theme or desktop colors (Ctrl+N)");
        tools.Append(create);
        sidebar.Append(tools);
        Themes.SelectionMode = SelectionMode.Multiple;
        Themes.OnSelectedRowsChanged += (_, _) => { if (!refreshing && !editing) SelectionChanged(); };
        Themes.TooltipText = "Themes. Use Ctrl or Shift to select multiple rows.";
        var list = Scroll(Themes);
        list.Hexpand = false;
        list.HscrollbarPolicy = PolicyType.Never;
        sidebar.Append(list);
        sidebar.Append(Text("Ctrl or Shift to select multiple", "dim-label"));
        var transfer = Row();
        transfer.Homogeneous = true;
        transfer.Append(Command("Import…", Import, "Add themes from one or more JSON files"));
        var menu = MenuButton.New();
        menu.Label = "Export";
        var popup = Popover.New();
        var choices = Column(4);
        exportSelected = Command("Selected theme…", () => { popup.Popdown(); Export(true); });
        choices.Append(exportSelected);
        choices.Append(Command("Whole collection…", () => { popup.Popdown(); Export(false); }));
        popup.Child = choices;
        menu.SetPopover(popup);
        transfer.Append(menu);
        sidebar.Append(transfer);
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
        var footer = Row().Inset(10);
        footer.Append(Status);
        cancel = Command("Cancel", CancelTransfer, "Cancel transfer (Escape)");
        cancel.Visible = false;
        footer.Append(cancel);
        layout.Append(footer);
        var keys = EventControllerKey.New();
        keys.PropagationPhase = PropagationPhase.Capture;
        keys.OnKeyPressed += (_, e) => Shortcut(e.Keyval, e.State);
        Window.AddController(keys);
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
        count.SetText($"Themes ({Session.Themes.Count})");
        foreach (var theme in Session.Themes)
        {
            var row = Column(5).Inset(7);
            var name = theme!["name"]!.ToString();
            row.Append(Text(name, null, true));
            var strip = Row(2);
            strip.Homogeneous = true;
            foreach (var key in ThemeFile.Swatches)
            {
                string color = theme["swatches"]![key]!.ToString();
                strip.Append(Chip(() => color, 10));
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
        Tabs.Page = 1;
        Fields["name"].GrabFocus();
        Fields["name"].SelectRegion(0, -1);
    }

    internal void CancelEdit() => Refresh(index);

    internal void Apply()
    {
        if (!editing) return;
        int next = creating ? Session.Themes.Count : index;
        Session.Apply(next, draft, Fields["collectionVersion"].GetText());
        Refresh(next);
    }

    private void Announce(string? note = null)
    {
        string name = Path.GetFileName(Session.Path) ?? "No collection open";
        Window.Title = $"{(editing || Session.Dirty ? "*" : "")}{name} — JAM Theme Builder";
        file.SetText(name);
        file.TooltipText = Session.Path ?? "Choose Save as to create a working file.";
        string message = note ?? (editing ? "Editing  ·  Apply to keep changes in the collection or Save to write them to disk."
            : Session.Dirty ? "Unsaved changes  ·  Save to update the collection file."
            : Session.Path != null ? $"Saved  ·  {name}" : "Choose Open to load a collection or Save as to create one.");
        Status.SetText(recent.Warning == null ? message : recent.Warning + "  ·  " + message);
        Status.TooltipText = Status.GetText();
        sidebar.Sensitive = !editing;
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
        else if (state != Gdk.ModifierType.ControlMask) return false;
        else if (name == "s") Write(false);
        else if (name == "o") Open();
        else if (name == "n" && !editing) Create();
        else if (name is "Return" or "KP_Enter" && editing) ApplyDraft();
        else return false;
        return true;
    }
}
