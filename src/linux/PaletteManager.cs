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
    private readonly Button add;
    private bool busy;

    internal PaletteManager(Window owner, PaletteLibrary library)
    {
        this.library = library;
        Window = PalettePicker.Dialog(owner, "Add/remove themes");
        Window.SetDefaultSize(545, 520);
        Window.OnCloseRequest += (_, _) => busy;
        PaletteStyle.SetContent(Window, layout);
        layout.Append(Text("Your themes", "palette-title"));
        var hint = Text("Add a JSON theme or collection. Theme Builder skips existing IDs and leaves the original file unchanged.");
        hint.Wrap = true;
        hint.WrapMode = Pango.WrapMode.WordChar;
        layout.Append(hint);
        add = Command("Add themes…", async () => await Run(Choose), primary: true);
        add.Halign = Align.Start;
        layout.Append(add);
        rows.Valign = Align.Start;
        rows.MarginEnd = 8;
        var list = Scroll(rows);
        list.HscrollbarPolicy = PolicyType.Never;
        list.MinContentHeight = 70;
        AccessibleName(list, "Imported themes");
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
        foreach (var theme in library.Themes)
        {
            var row = Row();
            row.AddCssClass("palette-item");
            var title = Column(3);
            title.Append(Text(theme.Name.ReplaceLineEndings(" "), "heading", true));
            title.Append(Text($"{theme.Mode} · {theme.Id.ReplaceLineEndings(" ")}", "dim-label", true));
            title.TooltipText = $"{theme.Name}, {theme.Mode}\n{theme.Id}";
            row.Append(title);
            var remove = Command("Remove…", async () => await Run(() => Confirm(theme)));
            AccessibleName(remove, $"Remove {theme.Name}, {theme.Mode} ({theme.Id})");
            row.Append(remove);
            rows.Append(row);
        }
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
        dialog.Message = $"Remove {theme.Name} ({theme.Mode})?";
        dialog.Detail = $"{theme.Id}\nThe original file stays unchanged." +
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
        catch (Exception ex) when (ex is GLib.GException or IOException)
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
