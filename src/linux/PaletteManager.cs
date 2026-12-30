// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed class PaletteManager
{
    internal readonly Window Window;
    internal readonly Label Status = Text("", null, true);
    private readonly PaletteLibrary library;
    private readonly Box rows = Column();
    private readonly Box layout = Column(12).Inset(20);
    private readonly Button add, exportAll;
    private bool busy;

    internal PaletteManager(Window owner, PaletteLibrary library)
    {
        this.library = library;
        Window = PalettePicker.Dialog(owner, "Add/remove themes");
        Window.SetDefaultSize(545, 520);
        Window.OnCloseRequest += (_, _) => busy;
        PaletteStyle.SetContent(Window, layout);
        layout.Append(Text("Your themes", "palette-title"));
        var hint = Text("Add a JSON theme or collection to User Themes.json. IDs already in that file are skipped. " +
            "A personal theme with the same ID takes priority over a JAM theme.");
        hint.Wrap = true;
        hint.WrapMode = Pango.WrapMode.WordChar;
        layout.Append(hint);
        add = Command("Add themes…", async () => await Run(Choose), primary: true);
        exportAll = Command("Export collection…", async () => await Run(() => Export(PaletteExport.Collection)),
            "Export all listed themes to one new JSON file");
        var actions = Row();
        actions.Append(add);
        actions.Append(exportAll);
        layout.Append(actions);
        rows.Valign = Align.Start;
        rows.MarginEnd = 8;
        var list = Scroll(rows);
        list.HscrollbarPolicy = PolicyType.Never;
        list.MinContentHeight = 70;
        AccessibleName(list, "Color themes");
        layout.Append(list);
        Status.AccessibleRole = AccessibleRole.Status;
        Status.Wrap = true;
        Status.WrapMode = Pango.WrapMode.WordChar;
        Status.Lines = 3;
        layout.Append(Status);
        var close = Command("Close", Window.Close);
        close.Halign = Align.End;
        close.WidthRequest = 88;
        layout.Append(close);
        var keys = EventControllerKey.New();
        keys.OnKeyPressed += (_, e) =>
        {
            if (e.Keyval != Gdk.Constants.KEY_Escape) return false;
            Window.Close();
            return true;
        };
        Window.AddController(keys);
        Populate();
        if (library.Warning != null) PalettePicker.Feedback(Status, library.Warning);
        Window.SetFocus(add);
    }

    private void Populate()
    {
        while (rows.GetFirstChild() is Widget child) rows.Remove(child);
        if (library.Themes.Count == 0) rows.Append(Text("No themes added yet.", "dim-label"));
        exportAll.Sensitive = library.Themes.Count > 0;
        foreach (var theme in library.Themes.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase))
        {
            var row = Row();
            row.AddCssClass("palette-item");
            var title = Column(3);
            title.Append(Text(theme.Name.ReplaceLineEndings(" "), "heading", true));
            title.Append(Text($"{theme.Mode} · {theme.Id.ReplaceLineEndings(" ")}", "dim-label", true));
            string owner = library.OwnerName(theme.Id);
            title.Append(Text(owner, "dim-label", true));
            title.TooltipText = $"{theme.Name}, {theme.Mode}\n{theme.Id}\n{owner}";
            row.Append(title);
            row.Append(ExportChoices(theme));
            var remove = Command("Remove…", async () => await Run(() => Confirm(theme)));
            AccessibleName(remove, $"Remove {theme.Name}, {theme.Mode} ({theme.Id}) from {owner}");
            row.Append(remove);
            rows.Append(row);
        }
    }

    private MenuButton ExportChoices(AppPalette theme)
    {
        var menu = MenuButton.New();
        menu.Label = "Export";
        menu.Valign = Align.Center;
        AccessibleName(menu, $"Export {theme.Name}, {theme.Mode} ({theme.Id})");
        var popup = Popover.New();
        var choices = Column(4);
        void Choice(string title, PaletteExport kind) => choices.Append(Command(title, async () =>
        {
            popup.Popdown();
            await Run(() => Export(kind, theme));
        }));
        Choice("This theme only…", PaletteExport.Single);
        if (library.HasPair(theme.Id))
        {
            Choice("Light and dark together…", PaletteExport.Pair);
            Choice("Light and dark separately…", PaletteExport.Split);
        }
        popup.Child = choices;
        menu.SetPopover(popup);
        return menu;
    }

    private async Task Export(PaletteExport kind, AppPalette? theme = null)
    {
        string path;
        if (kind == PaletteExport.Split)
        {
            var dialog = FileDialog.New();
            dialog.Title = "Export light and dark as two new JSON files";
            path = MainWindow.PathOf(await PaletteStyle.WithScrim(Window, () => dialog.SelectFolderAsync(Window)));
        }
        else
        {
            var dialog = MainWindow.FilePicker("Export to a new JSON file");
            dialog.InitialName = ThemeExports.DefaultFileName(theme?.Name ?? "collection");
            path = MainWindow.PathOf(await PaletteStyle.WithScrim(Window, () => dialog.SaveAsync(Window)));
            if (!Path.HasExtension(path)) path += ".json";
            if (!string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Choose a filename ending in .json.");
        }
        library.Export(path, kind, theme?.Id);
        PalettePicker.Feedback(Status, "Export complete.");
    }

    private async Task Choose()
    {
        var file = await PaletteStyle.WithScrim(Window, () => MainWindow.FilePicker("Add themes").OpenAsync(Window));
        await Import(MainWindow.PathOf(file));
    }

    internal async Task Import(string path)
    {
        PalettePicker.Feedback(Status, "Adding themes…");
        var before = library.Themes;
        PalettePicker.Feedback(Status, await library.ImportAsync(path));
        if (before != library.Themes) Populate();
    }

    private async Task Confirm(AppPalette theme)
    {
        var dialog = AlertDialog.NewWithProperties([]);
        dialog.Message = $"Delete from {library.OwnerName(theme.Id)}?";
        dialog.Detail = $"{theme.Name} ({theme.Mode}, {theme.Id})" +
            (library.Selected == theme ? " Theme Builder will use System Default." : "");
        dialog.Buttons = ["Cancel", "Remove"];
        dialog.DefaultButton = dialog.CancelButton = 0;
        if (await PaletteStyle.WithScrim(Window, () => dialog.ChooseAsync(Window)) != 1) return;
        PalettePicker.Feedback(Status, library.Remove(theme.Id));
        Populate();
    }

    private async Task Run(Func<Task> work)
    {
        if (busy) return;
        busy = true;
        layout.Sensitive = false;
        try { await work(); }
        catch (OperationCanceledException) { }
        catch (GLib.GException ex) when (ex.Message is "Dismissed by user" or "Cancelled by user" or
            "Cancelled by application" or "The portal dialog was dismissed by the user") { }
        catch (Exception ex) when (ex is GLib.GException or IOException or InvalidDataException or
            UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Text.Json.JsonException)
        {
            PalettePicker.Feedback(Status, ex.Message);
        }
        finally
        {
            busy = false;
            layout.Sensitive = true;
            add.GrabFocus();
        }
    }
}
