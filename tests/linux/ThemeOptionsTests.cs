// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;
using JAMThemeBuilder;

internal static partial class Program
{
    private static void PrepareThemeMenus(MainWindow w)
    {
        // A headless Wayland compositor has no input seat for GTK's popup
        // grab. Exercise the same menus and actions with explicit dismissal.
        var seat = w.Window.GetDisplay().GetDefaultSeat();
        if (seat?.GetKeyboard() == null && seat?.GetPointer() == null)
        {
            w.ThemeMenu.Autohide = false;
            w.DraftOptions.GetPopover()!.Autohide = false;
        }
    }

    private static async Task TestPairedExports(MainWindow w, string dir)
    {
        PrepareThemeMenus(w);
        async Task CheckMenu(Gtk.Popover menu, bool paired)
        {
            await WaitUntil(() => menu.GetMapped(), "Theme options did not open.");
            var labels = VisibleChildren(menu).OfType<Gtk.Label>().Select(l => l.GetText())
                .Where(text => text.StartsWith("Export")).ToArray();
            Check(paired ? labels.SequenceEqual(["Export light and dark together…", "Export light and dark separately…"])
                : labels.SequenceEqual(["Export theme…"]), "Wrong export actions for the current link.");
            menu.Popdown();
            await WaitUntil(() => !menu.GetMapped(), "Theme options did not close.");
        }
        var original = w.Session.Document.DeepClone();
        Check(w.ShowThemeOptions(w.Themes.GetRowAtIndex(0)!), "Cannot open paired row menu.");
        await CheckMenu(w.ThemeMenu, true);
        w.LinkField.Selected = 0;
        w.DraftOptions.Popup();
        await CheckMenu(w.DraftOptions.GetPopover()!, false);
        w.LinkField.Selected = 1;
        w.Fields["s1"].SetText("#123456");
        w.DraftOptions.Popup();
        await CheckMenu(w.DraftOptions.GetPopover()!, true);

        w.Appearance.Switch(false);
        Check(w.Appearance.Dark && SidebarMatches(w, true), "The toolbar missed linked rows while editing.");
        w.Appearance.Switch(false);
        Check(!w.Appearance.Dark && SidebarMatches(w, false, 0) && w.Selection().SequenceEqual([3]) &&
            w.Fields["s1"].GetText() == "#123456" && w.Tab == 1,
            "Switching to light mode retargeted the pending dark draft.");
        var copy = w.OptionSnapshot(3);
        string folder = Directory.CreateDirectory(Path.Combine(dir, "paired-draft")).FullName;
        string path = Path.Combine(folder, ThemeExports.DefaultFileName(copy, 0, w.Session.Themes));
        await w.RunAsync(() => w.WriteTarget(copy, true, 0, path));
        var pair = ThemeFile.Read(path, out _)["themes"]!.AsArray();
        Check(Path.GetFileName(path) == "Apple.json" && pair.Count == 2 &&
            pair[0]!["appearance"]!.ToString() == "light" && pair[1]!["swatches"]!["s1"]!.ToString() == "#123456" &&
            w.Status.GetText() == "Exported light and dark together", "Combined export lost the pending dark edit.");
        await w.RunAsync(() => w.ExportSeparate(copy, folder));
        foreach (var item in pair)
        {
            string file = Path.Combine(folder, $"Apple {ThemeFields.Mode(item!)}.json");
            Check(JsonNode.DeepEquals(item, ThemeFile.Read(file, out _)["themes"]!.AsArray().Single()),
                "Separate export changed a variant.");
        }
        Check(w.Status.GetText() == "Exported light and dark separately" && w.Fields["s1"].GetText() == "#123456" &&
            w.Selection().SequenceEqual([3]) && !w.Session.Dirty && JsonNode.DeepEquals(w.Session.Document, original),
            "Separate export changed the draft or collection.");
    }

    private static async Task TestThemeOptions(MainWindow w, string dir)
    {
        PrepareThemeMenus(w);
        var library = w.Appearance.Library;
        var original = w.Session.Document.DeepClone();
        var bytes = File.ReadAllBytes(w.Session.Path!);
        async Task Apply(Gtk.Popover menu, bool checkFade = false)
        {
            await WaitUntil(() => menu.GetMapped(), "Theme options did not open.");
            var labels = VisibleChildren(menu).OfType<Gtk.Label>().Select(l => l.GetText()).ToArray();
            Check(labels.Contains("Apply to Theme Builder") && labels.Contains("Export theme…"),
                "Missing theme commands.");
            Check(menu.ActivateAction("theme.apply", null), "Apply command unavailable.");
            if (checkFade)
                Check(w.Appearance.IsFading == Gtk.Settings.GetDefault()!.GtkEnableAnimations,
                    "Reapplying the edited draft ignored the animation preference.");
            menu.Popdown();
            await WaitUntil(() => !menu.GetMapped(), "Theme options did not close.");
        }

        w.ThemeSearch.SetText("Test Theme 1");
        var first = w.Themes.GetRowAtIndex(1)!;
        var second = w.Themes.GetRowAtIndex(2)!;
        var third = w.Themes.GetRowAtIndex(3)!;
        Check(second.GetFirstChild()?.TooltipText?.StartsWith("Test Theme 10,") == true &&
            third.GetFirstChild()?.TooltipText?.StartsWith("Test Theme 11,") == true,
            "Filtering lost alphabetical order after import.");
        w.Themes.SelectRow(second);
        await WaitUntil(() => third.GetMapped() && third.GetHeight() > 0, "Filtered theme has no position.");
        Check(w.ShowThemeOptions(third), "Cannot target a row outside a multi-selection.");
        await Apply(w.ThemeMenu);
        Check(library.Selected?.Name == "Test Theme 11" && w.Selection().SequenceEqual([1, 10]) &&
            w.ThemeSearch.GetText() == "Test Theme 1", "Context action used or changed the selection.");
        w.Themes.UnselectRow(second);
        w.Edit();
        w.Fields["name"].SetText("Pending");
        w.Fields["s1"].SetText("#123456");
        var contrast = w.SaveContrast.GetText();
        w.Themes.SelectRow(second);
        Check(w.Selection().SequenceEqual([1]), "Sidebar lost the draft selection lock.");
        Check(first.GrabFocus() && w.Shortcut(Gdk.Constants.KEY_F10, Gdk.ModifierType.ShiftMask),
            "Shift+F10 did not open theme options.");
        await Apply(w.ThemeMenu);
        var id = w.Session.Themes[1]!["id"]!.ToString();
        int count = library.Themes.Count;
        Check(library.Selected?.Id == id && library.Selected.Name == "Pending" &&
            library.Selected.Swatch("s1") == "#123456" && w.SaveContrast.GetText() == contrast &&
            w.Window.Title!.StartsWith('*'), "Apply changed or ignored the current draft.");
        w.Fields["s1"].SetText("#223344");
        await WaitUntil(() => !w.Appearance.IsFading, "Previous draft fade did not finish.");
        w.DraftOptions.Popup();
        await Apply(w.DraftOptions.GetPopover()!, checkFade: true);
        Check(library.Selected?.Swatch("s1") == "#223344" && library.Themes.Count == count,
            "Reapplying a draft duplicated its ID or left old colors.");
        var path = Path.Combine(dir, "draft-copy.json");
        await w.RunAsync(() => w.WriteTarget(w.OptionSnapshot(1), true, 0, path));
        var exported = ThemeFile.Read(path, out _)["themes"]!.AsArray().Single()!;
        Check(exported["id"]!.ToString() == id && exported["swatches"]!["s1"]!.ToString() == "#223344" &&
            w.Fields["name"].GetText() == "Pending" && w.Selection().SequenceEqual([1]) &&
            w.Status.GetText() == "Exported 1 theme", "Export did not isolate the pending draft.");
        w.Fields["s1"].SetText("#22");
        Check(first.GrabFocus() && w.Shortcut(Gdk.Constants.KEY_Menu, 0), "Menu key not handled.");
        await Apply(w.ThemeMenu);
        Check(w.Feedback.Current.Kind == StatusKind.Warning && library.Selected?.Swatch("s1") == "#223344",
            "Invalid draft changed the app theme.");
        w.CancelEdit();
        w.Create();
        w.Fields["name"].SetText("Variation");
        // Creating a variation focuses the inspector. In stacked layouts, scroll each
        // popup anchor back into view before invoking it, as keyboard users do.
        async Task FocusAnchor(Gtk.Widget widget)
        {
            Check(widget.GrabFocus(), "Cannot focus the variation's menu anchor.");
            await WaitUntil(() => widget.ComputeBounds(w.Window, out var r) &&
                w.ToolbarActions.ComputeBounds(w.Window, out var toolbar) &&
                r.GetY() >= toolbar.GetY() + toolbar.GetHeight() &&
                r.GetY() + r.GetHeight() <= w.Window.GetHeight(), "The menu anchor remained offscreen.");
        }
        var source = w.Themes.GetRowAtIndex(1)!;
        await FocusAnchor(source);
        Check(w.ShowThemeOptions(source), "Variation blocked source row actions.");
        await Apply(w.ThemeMenu);
        Check(library.Selected?.Id == id && library.Selected.Name != "Variation", "Variation replaced its parent.");
        await FocusAnchor(w.DraftOptions);
        w.DraftOptions.Popup();
        await Apply(w.DraftOptions.GetPopover()!);
        Check(library.Selected?.Name == "Variation" && library.Selected.Id != id &&
            JsonNode.DeepEquals(w.Session.Document, original) && !w.Session.Dirty &&
            File.ReadAllBytes(w.Session.Path!).SequenceEqual(bytes), "Theme options changed the working file.");
        w.CancelEdit();
        w.Appearance.Switch(true);
        Console.WriteLine("GTK theme options, shortcuts, draft apply, reapply and export passed.");
    }
}
