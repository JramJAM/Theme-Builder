// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;
using JAMThemeBuilder;

internal static partial class Program
{
    private static string Foreground(Gtk.Widget widget)
    {
        widget.GetStyleContext().GetColor(out var c);
        return $"#{(int)Math.Round(c.Red * 255):X2}{(int)Math.Round(c.Green * 255):X2}{(int)Math.Round(c.Blue * 255):X2}";
    }

    private static async Task TestPalettes(MainWindow w, RecentCollection recent, string dir, string? captures)
    {
        var library = w.Appearance.Library;
        var original = w.Session.Document.DeepClone();
        var draft = w.Fields.ToDictionary(p => p.Key, p => p.Value.GetText());
        var contrast = w.SaveContrast.GetText();
        var selection = w.Selection();
        var album = Foreground(w.Preview.Widget);
        var preview = w.PreviewWindow!;
        string source = Path.Combine(dir, "sample.json"), single = Path.Combine(dir, "one.json");
        ThemeFile.Save(source, PaletteSamples.Create(), null);
        var editor = new CollectionSession();
        editor.Open(source);
        editor.Export(single, 0, null);
        var bytes = File.ReadAllBytes(single);
        Check(w.PaletteButton.GrabFocus() && w.PaletteButton.Activate(), "Palette button inaccessible.");
        await WaitUntil(() => w.ColorThemes?.Window.GetMapped() == true, "Missing palette picker.");
        var picker = w.ColorThemes!;
        var names = SortedDefaults;
        Check(library.Themes.Count == 2 * names.Length && library.Selected == null, "Missing default themes.");
        await Inspect(picker.Window, captures, "palette-defaults");
        var defaults = VisibleChildren(picker.Window).OfType<Gtk.ToggleButton>().ToArray();
        var variants = VisibleChildren(picker.Window).OfType<Gtk.Button>()
            .Where(b => b.TooltipText?.StartsWith("Preview ") == true).ToArray();
        bool AllInMode(Gtk.ToggleButton[] buttons, bool dark) => names.Index().All(pair =>
            buttons[pair.Index + 1].TooltipText?.StartsWith($"{pair.Item} ({(dark ? "Dark" : "Light")})") == true);
        Check(defaults.Length == names.Length + 1 && defaults[0].Active && variants.Length == names.Length &&
            AllInMode(defaults, w.Appearance.Dark),
            "Expected System Default and all paired theme cards in order.");
        // Keyboard activation alone would miss a toggle covering the preview.
        Gtk.Button? Hit(Gtk.Widget widget)
        {
            if (!widget.ComputeBounds(picker.Window, out var bounds)) return null;
            var hit = picker.Window.Pick(bounds.GetX() + bounds.GetWidth() / 2,
                bounds.GetY() + bounds.GetHeight() / 2, Gtk.PickFlags.Default);
            while (hit != null && hit is not Gtk.Button) hit = hit.GetParent();
            return hit as Gtk.Button;
        }
        Check(Hit(defaults[1]) == defaults[1] && Hit(variants[0]) == variants[0],
            "Preview and apply buttons must have separate click targets.");
        int skyIndex = Array.IndexOf(names, "Sky");
        var sky = defaults[skyIndex + 1];
        var variant = variants[skyIndex];
        var settings = Gtk.Settings.GetDefault()!;
        var originalTheme = settings.GtkThemeName;
        settings.GtkThemeName = "Adwaita-dark";
        Check(AllInMode(defaults, true) && defaults[0].Active, "Open picker missed the dark desktop.");
        settings.GtkThemeName = "Adwaita";
        Check(AllInMode(defaults, false) && defaults[0].Active, "Open picker missed the light desktop.");
        Check(sky.TooltipText!.StartsWith("Sky (Light)") && variant.GrabFocus() &&
            !picker.Key(Gdk.Constants.KEY_Return) && variant.Activate(), "Cannot preview Sky Dark independently.");
        await WaitUntil(() => sky.TooltipText!.StartsWith("Sky (Dark)") && variant.TooltipText!.Contains("Sky (Light)"),
            "Sky preview did not switch to dark.");
        Check(picker.Window.GetFocus() == variant && library.Selected == null && recent.PaletteId == null &&
            defaults[0].Active && defaults[0].GrabFocus(), "Preview changed selection, saved preference or focus.");
        library.Switch(AppAppearance.System);
        Check(sky.TooltipText!.StartsWith("Sky (Dark)"), "A same-mode refresh reset a manual preview.");
        Check(sky.GrabFocus() && picker.Key(Gdk.Constants.KEY_Return) &&
            library.Selected is { Name: "Sky", Dark: true } && sky.Active &&
            AllInMode(defaults, true) && picker.Status.GetText().Contains("Sky (Dark)"), "Default navigation failed.");
        Check(w.Appearance.IsFading == Gtk.Settings.GetDefault()!.GtkEnableAnimations,
            "Picker ignored the animation preference.");
        await WaitUntil(() => !w.Appearance.IsFading && Foreground(w.Window) == "#E0EBF5" &&
            Foreground(picker.Window) == "#E0EBF5" && Foreground(preview) == "#E0EBF5",
            "The editor, picker and detached preview did not finish the fade.");
        Check(Foreground(w.Preview.Widget) == album, "Appearance changed the authored preview.");
        settings.GtkThemeName = originalTheme;
        var applied = recent.PaletteId;
        library.Select(applied!);
        Check(!w.Appearance.IsFading, "Reselecting the active theme restarted the fade.");
        Check(applied != null && variant.Activate(), "Cannot preview the other version of the active theme.");
        await WaitUntil(() => !sky.Active && sky.TooltipText!.StartsWith("Sky (Light)"), "Active indicator did not clear.");
        Check(library.Selected?.Id == applied && recent.PaletteId == applied && picker.Status.GetText().Contains("Sky (Dark)"),
            "Preview replaced the applied theme.");
        picker.Window.Close();
        await WaitUntil(() => w.ColorThemes == null, "Default picker did not close.");
        w.PaletteButton.Activate();
        await WaitUntil(() => w.ColorThemes?.Window.GetMapped() == true, "Default picker did not reopen.");
        Check(AllInMode(VisibleChildren(w.ColorThemes!.Window).OfType<Gtk.ToggleButton>().ToArray(), true) &&
            w.ColorThemes.Window.GetFocus() is Gtk.ToggleButton { Active: true } active &&
            active.TooltipText!.StartsWith("Sky (Dark)"), "Picker did not reopen on the applied version.");
        w.ColorThemes.Window.Close();
        await WaitUntil(() => w.ColorThemes == null, "Reopened picker did not close.");
        var toggle = w.Appearance.Toggle;
        Check(toggle.TooltipText!.Contains("Sky (Light)") && toggle.TooltipText.Contains("Right-click"),
            "Missing toggle instructions.");
        toggle.Activate();
        await WaitUntil(() => library.Selected is { Name: "Sky", Dark: false } && !w.Appearance.Dark &&
            Foreground(w.Window) == "#203448" && Foreground(preview) == "#203448", "Click lost Sky Light.");
        toggle.Activate();
        await WaitUntil(() => library.Selected is { Name: "Sky", Dark: true } && w.Appearance.Dark &&
            Foreground(w.Window) == "#E0EBF5", "Click lost Sky Dark.");
        using (var controllers = toggle.ObserveControllers())
            Check(Enumerable.Range(0, (int)controllers.GetNItems()).Select(i => controllers.GetObject((uint)i))
                .OfType<Gtk.GestureClick>().Any(g => g.Button == 3 && g.PropagationPhase == Gtk.PropagationPhase.Capture),
                "Missing right-click gesture on the appearance button.");
        w.Appearance.Switch(system: true);
        Check(library.Selected == null && recent.PaletteId == null && recent.LoadAppearance() == AppAppearance.System,
            "System reset did not clear the saved pair.");
        // Change the installed file outside the app. Reopening must reread it.
        File.WriteAllText(recent.SelectorDefaults, """{"themes":[]}""");
        w.PaletteButton.Activate();
        await WaitUntil(() => w.ColorThemes?.Window.GetMapped() == true, "Empty picker did not reopen.");
        picker = w.ColorThemes!;
        var window = picker.Window;
        Check(window.Modal && window.TransientFor == w.Window && library.Themes.Count == 0 &&
            window.GetFocus() is Gtk.ToggleButton { Active: true }, "Empty picker or initial focus incorrect.");
        await Inspect(window, captures, "palette-empty");
        picker.Manage.Activate();
        await WaitUntil(() => picker.Manager?.Window.GetMapped() == true, "Missing palette manager.");
        var manager = picker.Manager!;
        Check(manager.Window.Modal && manager.Window.TransientFor == window, "Manager does not belong to picker.");
        await manager.Import(single);
        Check(library.Themes.Single().Name == "Clear Sky" && File.ReadAllBytes(single).SequenceEqual(bytes),
            "Editor export was changed or not imported.");
        await manager.Import(source);
        Check(library.Themes.Count == 6 && manager.Status.GetText().Contains("Skipped 1"), "Duplicate import failed.");
        await Inspect(manager.Window, captures, "palette-manager");
        manager.Window.Close();
        await WaitUntil(() => picker.Manager == null && window.GetFocus() == picker.Manage, "Manager lost focus.");
        var cards = VisibleChildren(window).OfType<Gtk.ToggleButton>().ToArray();
        string[] expected = ["System Default", "Clear Sky", "Evergreen", "Midnight", "Orchard", "Petal", "Plum"];
        Check(cards.Length == expected.Length && expected.Index().All(pair =>
            cards[pair.Index].TooltipText?.StartsWith($"{pair.Item} (") == true) &&
            cards[0].Active && cards[0].GrabFocus(), "Imported themes were not sorted below System Default.");
        async Task Resize(int width, int count)
        {
            window.SetDefaultSize(width, width > 800 ? 680 : 500);
            await WaitUntil(() => picker.Columns == count && Math.Abs(window.GetWidth() - width) <= 16 &&
                cards[1].GetWidth() > 0 && cards[0].GetWidth() / cards[1].GetWidth() == count,
                $"Palette did not fit {width} pixels.");
            Check(cards.All(b => b.ComputeBounds(window, out var r) && r.GetX() >= 0 &&
                r.GetX() + r.GetWidth() <= window.GetWidth()), "Palette outside window.");
        }
        await Resize(1040, 3);
        Check(picker.Key(Gdk.Constants.KEY_Down) && picker.Key(Gdk.Constants.KEY_Right) &&
            library.Selected?.Id == "sample-4" && cards[2].Active && picker.Key(Gdk.Constants.KEY_Right) &&
            library.Selected?.Id == "sample-2" && cards[3].Active && picker.Status.GetText().Contains("Midnight"),
            "Arrow navigation failed.");
        await WaitUntil(() => Foreground(w.Window) == "#E3EFFF" && Foreground(preview) == "#E3EFFF" &&
            Foreground(window) == "#E3EFFF", "Application and preview chrome did not change colors.");
        Check(new PaletteLibrary(recent).Selected?.Id == "sample-2" && w.Appearance.Dark, "Selection did not persist.");
        await Inspect(window, captures, "palette-picker");
        await Resize(720, 2);
        await Resize(416, 1);
        Check(window.GetFocus() == cards[3], "Reflow lost card focus.");
        var viewport = VisibleChildren(window).OfType<Gtk.Viewport>().Single();
        await WaitUntil(() => cards[3].ComputeBounds(viewport, out var r) &&
            r.GetY() >= -1 && r.GetY() + r.GetHeight() <= viewport.GetHeight() + 1,
            "Reflow left focused card outside viewport.");
        await Inspect(window, captures, "palette-compact");
        Check(picker.Key(Gdk.Constants.KEY_End) && library.Selected?.Id == "sample-6" &&
            picker.Key(Gdk.Constants.KEY_Home) && library.Selected == null && cards[0].Active,
            "Home or End failed.");
        Check(cards[1].GrabFocus() && cards[1].Activate(), "Cannot activate a palette card.");
        await WaitUntil(() => cards[1].Active && library.Selected?.Id == "sample-1", "Card click did not apply.");
        Check(picker.Key(Gdk.Constants.KEY_Return) &&
            picker.Key(Gdk.Constants.KEY_Escape), "Palette keyboard controls missing.");
        await WaitUntil(() => w.ColorThemes == null && w.Window.GetFocus() == w.PaletteButton,
            "Cannot return to toolbar.");
        await WaitUntil(() => Foreground(w.Window) == "#112B4C", "Escape did not keep the applied palette.");
        await Inspect(w.Window, captures, "palette-editor");
        await Inspect(preview, captures, "palette-preview");
        var prior = settings.GtkThemeName;
        settings.GtkThemeName = "HighContrast";
        await WaitUntil(() => w.Appearance.HighContrast && Foreground(w.Window) != "#112B4C",
            "Palette overrode high contrast.");
        settings.GtkThemeName = prior;
        await WaitUntil(() => Foreground(w.Window) == "#112B4C", "Palette lost after high contrast.");
        w.Appearance.Switch(false);
        Check(library.Selected == null && library.Mode == AppAppearance.Dark, "Manual mode did not leave custom colors.");
        library.Select("sample-1");
        w.Appearance.Switch(true);
        Check(new PaletteLibrary(recent).Selected == null && library.Mode == AppAppearance.System, "Reset failed.");
        library.Select("sample-2");
        await RemovePalette(w, library);
        Check(library.Themes.Count == 5 && new PaletteLibrary(recent).Selected == null &&
            library.Mode == AppAppearance.System && library.Selected == null, "Active removal did not restore defaults.");
        await TestPreviewOrder(w, dir);
        Check(JsonNode.DeepEquals(w.Session.Document, original) && draft.All(p => w.Fields[p.Key].GetText() == p.Value) &&
            w.Window.Title!.StartsWith('*') && w.Feedback.Current.Kind == StatusKind.Unsaved &&
            w.SaveContrast.GetText() == contrast && w.Selection().SequenceEqual(selection) &&
            w.PreviewWindow == preview && Foreground(w.Preview.Widget) == album,
            "Application colors changed the open draft or detached preview.");
        Console.WriteLine("Palette import, selection, responsive layout, keyboard, contrast and removal passed.");
    }

    private static async Task TestPreviewOrder(MainWindow w, string dir)
    {
        var pair = PaletteSamples.Create()["themes"]!.AsArray();
        var light = pair[0]!.DeepClone();
        var dark = pair[1]!.DeepClone();
        light["name"] = "alpha";
        dark["name"] = "Zulu";
        light["id"] = "paired-light";
        dark["pairedThemeId"] = "paired-light";
        dark["id"] = "paired-dark";
        light["pairedThemeId"] = "paired-dark";
        string path = Path.Combine(dir, "different-names.json");
        ThemeFile.Save(path, new JsonObject { ["themes"] = new JsonArray(light, dark) }, null);
        w.Appearance.Library.Import(path);
        w.PaletteButton.Activate();
        await WaitUntil(() => w.ColorThemes?.Window.GetMapped() == true, "Picker did not reopen.");
        var picker = w.ColorThemes!;
        var toggle = VisibleChildren(picker.Window).OfType<Gtk.Button>()
            .Single(b => b.TooltipText?.StartsWith("Preview ") == true);
        var card = VisibleChildren(picker.Window).OfType<Gtk.ToggleButton>()
            .Single(b => b.GetParent() is Gtk.Overlay);
        var cell = card.GetParent()!;
        var layout = (Gtk.GridLayoutChild)cell.GetParent()!.GetLayoutManager()!.GetLayoutChild(cell);
        int position = w.Appearance.Dark ? 0 : 5;
        Check(toggle.GrabFocus() && toggle.Activate(), "Cannot switch the renamed pair.");
        await WaitUntil(() => layout.Row == 1 + position / picker.Columns && layout.Column == position % picker.Columns,
            "The preview did not move to its new alphabetical position.");
        Check(picker.Window.GetFocus() == toggle && w.Appearance.Library.Selected == null && card.GrabFocus() &&
            picker.Key((uint)(position == 0 ? Gdk.Constants.KEY_Right : Gdk.Constants.KEY_Left)) &&
            w.Appearance.Library.Selected?.Name == (position == 0 ? "Clear Sky" : "Plum"),
            "The reordered card lost focus or keyboard navigation followed the old position.");
        picker.Key(Gdk.Constants.KEY_Home);
        picker.Window.Close();
    }

    private static async Task RemovePalette(MainWindow w, PaletteLibrary library)
    {
        w.PaletteButton.Activate();
        await WaitUntil(() => w.ColorThemes?.Window.GetMapped() == true, "Picker did not reopen.");
        var picker = w.ColorThemes!;
        picker.Manage.Activate();
        await WaitUntil(() => picker.Manager?.Window.GetMapped() == true, "Manager did not reopen.");
        var manager = picker.Manager!.Window;
        Gtk.Window? Prompt()
        {
            var windows = Gtk.Window.GetToplevels();
            for (uint i = 0; i < windows.GetNItems(); i++)
                if (windows.GetObject(i) is Gtk.Window { Modal: true } dialog && dialog.TransientFor == manager &&
                    dialog.GetMapped()) return dialog;
            return null;
        }
        var remove = VisibleChildren(manager).OfType<Gtk.Button>().Where(b => b.Label == "Remove…").ElementAt(2);
        remove.Activate();
        await WaitUntil(() => Prompt() != null, "Removal skipped confirmation.");
        Prompt()!.Close();
        await WaitUntil(() => Prompt() == null && remove.IsSensitive(), "Cancel left manager disabled.");
        Check(library.Selected?.Id == "sample-2" && library.Themes.Count == 6, "Cancel removed a palette.");
        remove.Activate();
        await WaitUntil(() => Prompt() != null, "Removal confirmation did not reopen.");
        VisibleChildren(Prompt()!).OfType<Gtk.Button>().Single(b => b.Label == "Remove").Activate();
        await WaitUntil(() => library.Selected == null, "Confirmed removal did not reset selection.");
        manager.Close();
        picker.Window.Close();
    }
}
