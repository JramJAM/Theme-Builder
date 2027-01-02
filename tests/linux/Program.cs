// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;
using JAMThemeBuilder;

internal static partial class Program
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    private static int Main(string[] args)
    {
        var root = Directory.CreateTempSubdirectory("JAM Theme Builder é ");
        try
        {
            var dir = root.FullName;
            Environment.SetEnvironmentVariable("XDG_CONFIG_HOME", Path.Combine(dir, "config"));
            Environment.SetEnvironmentVariable("GSETTINGS_BACKEND", "memory");
            Gtk.Module.Initialize();
            GLib.Functions.Setenv("GSETTINGS_BACKEND", "memory", true);
            using var app = Gtk.Application.New("io.github.JramJAM.ThemeBuilder.Tests", Gio.ApplicationFlags.NonUnique);
            Exception? error = null;
            app.OnActivate += async (_, _) =>
            {
                app.Hold();
                try
                {
                    CornerClickTests.Run();
                    WindowSettingsTests.Run();
                    StorageTests.Run();
                    var input = Path.Combine(dir, "Collection é.json");
                    ThemeFile.Save(input, TestCollection.Create(), null);
                    ImportTests.Run(Directory.CreateDirectory(Path.Combine(dir, "import")).FullName);
                    ExportTests.Run(Directory.CreateDirectory(Path.Combine(dir, "export")).FullName);
                    SessionTests.Run(dir, input);
                    Console.WriteLine("Shared storage, batch import/export and session checks passed.");
                    await TestWindow(app, dir, input, args.FirstOrDefault());
                }
                catch (Exception ex) { error = ex; }
                finally { app.Release(); app.Quit(); }
            };
            int result = app.RunWithSynchronizationContext([]);
            if (error != null) throw new Exception("Linux test failed.", error);
            return result;
        }
        finally { root.Delete(true); }
    }

    private static async Task WaitUntil(Func<bool> ready, string message)
    {
        for (int attempt = 0; attempt < 100; attempt++)
        {
            await Task.Delay(50);
            if (ready()) return;
        }
        throw new Exception(message);
    }

    private static async Task Inspect(Gtk.Window window, string? folder, string name)
    {
        // A Wayland surface must receive its initial configure before GTK can draw it.
        await WaitUntil(() => window.GetMapped() && window.GetWidth() > 0 && window.GetHeight() > 0,
            $"Window did not map: {window.Title}");
        if (folder == null) return;
        using var paint = Gtk.WidgetPaintable.New(window);
        // A mapped window may still be waiting for its next frame after layout changes.
        for (int attempt = 0; attempt < 30; attempt++)
        {
            using var snapshot = Gtk.Snapshot.New();
            paint.Snapshot(snapshot, window.GetWidth(), window.GetHeight());
            if (snapshot.ToNode() is { } node)
            {
                using var texture = window.GetRenderer()!.RenderTexture(node, null);
                Check(texture.SaveToPng(Path.Combine(folder, name + ".png")), "Capture failed.");
                return;
            }
            window.QueueDraw();
            await Task.Delay(100);
        }
        throw new Exception($"No rendered content for {name}.");
    }

    private static void CheckCorner(MainWindow w)
    {
        var client = ((Gtk.Overlay)w.Window.Child!).Child!;
        foreach (double x in new[] { 0d, 7.99 })
        foreach (double y in new[] { 0d, 7.99 })
            Check(client.Pick(x, y, Gtk.PickFlags.Default) == client, "Corner overlaps a widget.");
    }

    private static (float X, float Y, float Width) Actions(MainWindow w)
    {
        Check(w.ToolbarActions.ComputeBounds(w.Window, out var rect), "Toolbar has no position.");
        Check(rect.GetX() + rect.GetWidth() <= w.Window.GetWidth(), "Actions left the window.");
        return (rect.GetX(), rect.GetY(), rect.GetWidth());
    }

    private static async Task TestToolbar(MainWindow w, string? captures, string size)
    {
        var layout = ((Gtk.Overlay)w.Window.Child!).Child!;
        var toolbar = layout.GetFirstChild()!;
        Check(toolbar.GetNextSibling() is Gtk.Separator divider &&
            divider.GetNextSibling() is Gtk.ScrolledWindow { } body && body == layout.GetLastChild(),
            "Unexpected footer or reserved space.");
        Check(toolbar.GetFirstChild() == w.Appearance.Toggle &&
            w.Appearance.Toggle.GetNextSibling() == w.PaletteButton && w.PaletteButton.Focusable &&
            w.PaletteButton.GetNextSibling() is Gtk.Overlay slot && slot.GetNextSibling() == w.ToolbarActions,
            "Toolbar order changed.");
        var shortcuts = w.ToolbarActions.GetFirstChild()!;
        var transfers = shortcuts.GetNextSibling()!;
        Check(shortcuts is Gtk.Button { TooltipText: "Keyboard shortcuts (F1)" } &&
            transfers.GetFirstChild() is Gtk.Button { Label: "Import" } &&
            transfers.GetLastChild() is Gtk.MenuButton { Label: "Export" } &&
            transfers.GetNextSibling() is Gtk.Button { TooltipText: "Open a collection (Ctrl+O)" } open &&
            open.GetNextSibling() is Gtk.Button { TooltipText: "Save as (Ctrl+Shift+S)" } copy &&
            copy.GetNextSibling() is Gtk.Button { Label: "Save collection" }, "Wrong toolbar actions.");
        Check(w.Status.GetText() == "" && w.Feedback.Current.Kind == StatusKind.Idle,
            "Expected an idle toolbar.");
        var location = Actions(w);
        string problem = "Could not open the collection.\n" + new string('x', 350);
        w.Feedback.Error(problem);
        await WaitUntil(() => w.DismissButton.GetMapped() && w.DismissButton.GetWidth() > 0,
            "Error cannot be dismissed.");
        await Inspect(w.Window, captures, size + "-error");
        Check(w.Status.GetParent()!.TooltipText == problem && w.Status.Ellipsize == Pango.EllipsizeMode.End &&
            !w.Status.GetText().Contains('\n'), "Long error lost its tooltip or ellipsis.");
        var after = Actions(w);
        Check(after == location, $"Long error moved {size} toolbar actions from {location} to {after}.");
        w.DismissButton.Activate();
        await WaitUntil(() => w.Feedback.Current.Kind == StatusKind.Idle, "Dismissal failed.");
        Check(Actions(w) == location, "Dismissal shifted the toolbar.");
    }

    private static async Task TestShortcuts(MainWindow w)
    {
        Gtk.Window? Dialog()
        {
            var windows = Gtk.Window.GetToplevels();
            for (uint i = 0; i < windows.GetNItems(); i++)
                if (windows.GetObject(i) is Gtk.Window { Modal: true } window &&
                    window.TransientFor == w.Window && window.GetMapped()) return window;
            return null;
        }
        Check(w.Shortcut(Gdk.Constants.KEY_F1, 0), "F1 was not handled.");
        await WaitUntil(() => Dialog() != null, "Shortcuts did not open.");
        Dialog()!.Close();
        await WaitUntil(() => Dialog() == null, "Keyboard shortcuts did not return to the editor.");
        w.Appearance.Toggle.GrabFocus();
    }

    private static IEnumerable<Gtk.Widget> VisibleChildren(Gtk.Widget parent)
    {
        for (var widget = parent.GetFirstChild(); widget != null; widget = widget.GetNextSibling())
        {
            if (!widget.GetMapped()) continue;
            yield return widget;
            foreach (var child in VisibleChildren(widget)) yield return child;
        }
    }

    private static async Task<Gtk.Button> CheckPreview(MainWindow w, string? captures, string name,
        int width, bool singleRow)
    {
        bool detached = w.PreviewWindow != null;
        var window = w.PreviewWindow ?? w.Window;
        int height = detached ? 520 : 800;
        window.SetDefaultSize(width, height);
        await WaitUntil(() => Math.Abs(window.GetWidth() - width) <= 16 && w.Preview.Widget.GetMapped(),
            $"Preview didn't resize for {name}.");
        await Inspect(window, captures, name);
        var widgets = VisibleChildren(window.Child!).ToArray();
        var labels = widgets.OfType<Gtk.Label>().ToArray();
        var readings = labels.Where(l => l.GetText().Contains(":1")).ToArray();
        var placement = widgets.OfType<Gtk.Button>().Single(b => b.Label == (detached ? "Dock preview" : "Pop out"));
        Check(w.Compare.GetMapped() && !w.Compare.Active && !w.Compare.Sensitive &&
            labels.Any(l => l.GetText() == "Compare Light & Dark") &&
            readings.Length == 3 && new[] { "Body text", "Save label", "Selection" }
                .Index().All(pair => readings[pair.Index].GetText().StartsWith(pair.Item)) &&
            readings.All(l => l.TooltipText != null && !l.GetLayout().IsEllipsized()), "Missing preview information.");
        (float X, float Y, float Right, float Bottom) Bounds(Gtk.Widget widget)
        {
            Check(widget.ComputeBounds(window, out var r), "Preview control has no bounds.");
            return (r.GetX(), r.GetY(), r.GetX() + r.GetWidth(), r.GetY() + r.GetHeight());
        }
        var sample = Bounds(w.Preview.Widget);
        var client = Bounds(window.Child!);
        List<Gtk.Widget> header = [w.Compare, .. w.States.Values];
        if (detached) header.Add(placement);
        var previous = Bounds(header.First());
        foreach (var widget in header)
        {
            var bounds = Bounds(widget);
            Check(bounds.X >= client.X && bounds.Right <= client.Right && bounds.Bottom <= sample.Y &&
                (widget == header[0] || bounds.X >= previous.Right - 1 || !singleRow && bounds.Y >= previous.Bottom),
                $"Preview header clipped or out of order in {name} at {bounds} after {previous}.");
            previous = bounds;
        }
        Check(Bounds(widgets.OfType<Gtk.Button>().Single(b => b.Label == "Save")).Right <= client.Right &&
            readings.All(r => Bounds(r).Y >= sample.Bottom && Bounds(r).Right <= client.Right) &&
            (detached || (width < 990 ? sample.Bottom <= Bounds(w.Fields["s1"]).Y :
            sample.Right <= Bounds(w.Fields["s1"]).X)), $"Preview didn't use its space in {name}.");
        return placement;
    }

    private static async Task TestAppearance(MainWindow w, RecentCollection recent)
    {
        var appearance = w.Appearance;
        var settings = Gtk.Settings.GetDefault()!;
        string? originalTheme = settings.GtkThemeName;
        var original = w.Session.Document.DeepClone();
        uint preview = w.AppearanceField.Selected;
        string contrast = w.SaveContrast.GetText();
        Check(appearance.Choice == AppAppearance.System && appearance.Toggle.Focusable &&
            appearance.Toggle.TooltipText!.Contains("Shift-click"), "Appearance control is incomplete.");
        bool before = CollectionSession.DesktopIsDark;
        appearance.Toggle.Activate();
        await WaitUntil(() => CollectionSession.DesktopIsDark != before, "Toggle did not change app colors.");
        Check(appearance.Dark != before && recent.LoadAppearance() == appearance.Choice,
            "Appearance was not remembered.");
        bool animations = settings.GtkEnableAnimations;
        settings.GtkEnableAnimations = true;
        appearance.Switch(false);
        Check(appearance.IsFading, "Switching the toolbar appearance did not start a fade.");
        Check(appearance.Dark == before && appearance.Toggle.IconName ==
            (before ? "weather-clear-night-symbolic" : "weather-clear-symbolic"), "Incorrect appearance icon.");
        settings.GtkEnableAnimations = false;
        Check(!appearance.IsFading, "Disabling animations left an active fade.");
        appearance.Switch(false);
        Check(!appearance.IsFading, "Reduced motion started a fade.");
        settings.GtkEnableAnimations = true;
        appearance.Switch(false);
        if (!appearance.Dark) appearance.Switch(false);
        settings.GtkThemeName = "HighContrast";
        Check(appearance.HighContrast && !appearance.IsFading && appearance.Toggle.TooltipText!.Contains("high contrast") &&
            appearance.Choice == AppAppearance.Dark, "Contrast did not override the app preference.");
        settings.GtkEnableAnimations = animations;
        settings.GtkThemeName = originalTheme;
        Check(appearance.Dark && !appearance.HighContrast, "Preference was lost after high contrast.");
        appearance.Switch(true);
        Check(recent.LoadAppearance() == AppAppearance.System, "System Default was not persisted.");
        settings.GtkThemeName = "Adwaita-dark";
        Check(appearance.Dark, "System dark theme ignored.");
        appearance.Switch(false);
        Check(!appearance.Dark && !CollectionSession.DesktopIsDark, "Dark-only theme prevented light mode.");
        appearance.Switch(true);
        Check(appearance.Dark, "Returning to the system theme failed.");
        settings.GtkThemeName = "Adwaita";
        Check(!appearance.Dark, "System light theme ignored.");
        settings.GtkThemeName = originalTheme;
        Check(!w.Session.Dirty && JsonNode.DeepEquals(original, w.Session.Document) &&
            preview == w.AppearanceField.Selected && contrast == w.SaveContrast.GetText(),
            "App appearance changed the edited theme or its preview.");
    }

    private static async Task TestLicense(MainWindow w)
    {
        CheckCorner(w);
        var before = w.Window.GetFocus();
        w.ShowLicense();
        var dialog = w.LicenseWindow!;
        w.ShowLicense();
        await Inspect(dialog, null, "");
        Check(w.LicenseWindow == dialog && dialog.Modal && dialog.Resizable && dialog.DestroyWithParent &&
            dialog.TransientFor == w.Window && dialog.Title == "JAM Theme Builder — License" &&
            dialog.WidthRequest == 380 && dialog.HeightRequest == 300, "Incorrect license window.");
        var heading = (Gtk.Label)dialog.Child!.GetFirstChild()!;
        var scroll = (Gtk.ScrolledWindow)heading.GetNextSibling()!;
        var document = (Gtk.TextView)scroll.Child!;
        Check(heading.GetText() == "License" && !document.Editable && document.Focusable &&
            document.WrapMode == Gtk.WrapMode.WordChar && document.Buffer!.Text == LicenseDocument.Text &&
            scroll.Vadjustment!.Value == 0 && scroll.Vadjustment.Upper > scroll.Vadjustment.PageSize,
            "License must match the repository and open at the top.");
        Check(((Gtk.Label)scroll.GetNextSibling()!).GetText().Contains("app/licenses/gircore/LICENSE.txt"),
            "Missing GirCore notice location.");
        ((Gtk.Button)dialog.Child.GetLastChild()!).Activate();
        await WaitUntil(() => w.LicenseWindow == null && w.Window.GetFocus() == before,
            "Close did not return to the owner.");
        w.ShowLicense();
        w.LicenseWindow!.Close();
        Check(w.LicenseWindow == null && !w.Session.Dirty, "Normal dismissal failed.");
    }

    private static readonly string[] SortedDefaults =
        PaletteLibraryTests.DefaultNames.Order(StringComparer.CurrentCultureIgnoreCase).ToArray();

    private static bool SidebarMatches(MainWindow w, bool dark, int except = -1) =>
        SortedDefaults.Index().All(pair => pair.Index == except ||
            w.Themes.GetRowAtIndex(pair.Index)?.GetFirstChild()?.GetFirstChild() is Gtk.Button toggle &&
            toggle.IconName == (dark ? "weather-clear-night-symbolic" : "weather-clear-symbolic"));

    private static async Task TestLinks(MainWindow w, string dir, string? captures)
    {
        var original = w.Session.Document.DeepClone();
        var appearance = w.Appearance.Choice;
        Gtk.Widget Mode(int row) => w.Themes.GetRowAtIndex(row)!.GetFirstChild()!.GetFirstChild()!;
        var toggle = (Gtk.Button)Mode(0);
        w.Edit();
        Check(toggle.IconName == "weather-clear-symbolic" && toggle.GrabFocus() && toggle.Activate(),
            "Linked theme does not have a keyboard-accessible sun button.");
        await WaitUntil(() => w.Selection().SequenceEqual([3]), "The moon version was not selected.");
        Check(w.Tab == 1 && toggle.IconName == "weather-clear-night-symbolic" &&
            w.Fields["s1"].GetText() == w.Session.Themes[3]!["swatches"]!["s1"]!.ToString() &&
            w.Appearance.Choice == appearance && !w.Session.Dirty, "Switching variants changed the app or lost Details.");
        w.Appearance.Library.Select(w.Session.Themes[0]!["id"]!.ToString());
        Check(w.Selection().SequenceEqual([3]) && SidebarMatches(w, false, 0),
            "An app theme in the same mode reset the individual toggle.");
        await TestPairedExports(w, dir);
        w.Fields["name"].SetText("Pending dark edit");
        w.Themes.SelectRow(w.Themes.GetRowAtIndex(1)!);
        Check(toggle.Sensitive && !Mode(1).Sensitive && w.Selection().SequenceEqual([3]) &&
            w.Fields["name"].GetText() == "Pending dark edit", "A pending edit lost its selection lock.");
        w.CancelEdit();
        Check(w.Selection().SequenceEqual([2]) && SidebarMatches(w, false),
            "Cancelling a protected dark edit did not restore light mode.");
        var strawberry = Array.IndexOf(SortedDefaults, "Strawberry");
        w.ThemeSearch.SetText("dark plum");
        Check(w.Selection().SequenceEqual([1]) && w.Fields["name"].GetText() == "Strawberry" &&
            Mode(strawberry) is Gtk.Button { IconName: "weather-clear-night-symbolic" }, "Search missed the dark partner.");
        w.ThemeSearch.SetText("");
        w.Themes.SelectRow(w.Themes.GetRowAtIndex(0)!);
        Check(w.Selection().SequenceEqual([2, 1]), "Multi-selection did not target the visible variants.");
        w.Appearance.Library.Select(w.Session.Themes[3]!["id"]!.ToString());
        Check(w.Selection().SequenceEqual([3, 1]) && SidebarMatches(w, true),
            "Applying a dark app theme lost the multi-selection or left light rows.");
        string batch = Directory.CreateDirectory(Path.Combine(dir, "paired-batch")).FullName;
        await w.RunAsync(() => w.ExportFiles(batch, w.Selection()));
        Check(Directory.GetFiles(batch).Length == 2 && new[] { "Strawberry", "Apple" }.All(name =>
            ThemeFile.Read(Path.Combine(batch, name + ".json"), out _)["themes"]!.AsArray().Count == 2),
            "Batch export split the selected pairs.");
        ((Gtk.Button)Mode(0)).Activate();
        await WaitUntil(() => w.Selection().SequenceEqual([2]), "Toggle did not select just the light variant.");
        w.Appearance.Switch(true);
        w.SelectTab(1);
        await WaitUntil(() => w.LinkField.GetMapped(), "Missing link selector in Details.");
        await Inspect(w.Window, captures, "linked");
        Check(w.LinkField.Selected == 1 && w.LinkField.Model!.GetNItems() == 2 &&
            w.LinkField.TooltipText!.Contains("dark theme") && w.LinkField.GrabFocus(),
            "Expected just Unlinked and the current dark partner.");
        w.LinkField.Selected = 0;
        Check(w.Window.Title!.StartsWith('*') && JsonNode.DeepEquals(w.Session.Document, original),
            "Unlinking must change only the draft until Apply.");
        w.LinkField.Selected = 1;
        Check(!w.Window.Title!.StartsWith('*'), "Restoring the original link left a dirty draft.");
        w.AppearanceField.Selected = (uint)Array.IndexOf(ThemeFields.Choices("appearance"), "dark");
        Check(w.LinkField.Selected == 0 && w.LinkField.TooltipText!.Contains("light theme"),
            "Changing appearance did not clear and reverse the link selector.");
        w.CancelEdit();
        Check(w.LinkField.Selected == 1 && !w.Session.Dirty && JsonNode.DeepEquals(w.Session.Document, original),
            "Cancel lost the original link.");

        w.Edit();
        w.LinkField.Selected = 0;
        w.Apply();
        Check(w.Session.Dirty && w.Session.Themes.Skip(2).Take(2).All(t => !t!.AsObject().ContainsKey("pairedThemeId")) &&
            w.Themes.GetRowAtIndex(PaletteLibraryTests.DefaultNames.Length) != null && Mode(0) is Gtk.Image && Mode(1) is Gtk.Image,
            "Apply did not remove both ends of the link.");
        w.Themes.UnselectAll();
        w.Themes.SelectRow(w.Themes.GetRowAtIndex(1)!);
        w.Edit();
        Check(w.LinkField.Selected == 0 && w.LinkField.Model!.GetNItems() == 2,
            "The unlinked light theme was not available to its former partner.");
        w.LinkField.Selected = 1;
        w.CancelEdit();
        Check(w.LinkField.Selected == 0 && w.Session.Themes[2]!["pairedThemeId"] == null,
            "Cancelling a new link changed its partner.");
        w.Edit();
        w.LinkField.Selected = 1;
        w.Apply();
        Check(JsonNode.DeepEquals(w.Session.Document, original) && w.Themes.GetRowAtIndex(PaletteLibraryTests.DefaultNames.Length) == null &&
            w.Selection().SequenceEqual([3]) && Mode(0) is Gtk.Button { IconName: "weather-clear-night-symbolic" },
            "Re-linking did not restore both partners and retain the dark selection.");
        w.Edit();
        w.Fields["name"].SetText("zesty apple");
        w.Apply();
        int last = SortedDefaults.Length - 1;
        Check(w.Themes.GetRowAtIndex(last)!.IsSelected() && w.Selection().SequenceEqual([3]),
            "Renaming a linked variant lost its selection or position.");
        ((Gtk.Button)Mode(last)).Activate();
        await WaitUntil(() => w.Selection().SequenceEqual([2]) && w.Themes.GetRowAtIndex(0)!.IsSelected(),
            "Switching to Apple did not move the linked row back to the top.");
        w.ThemeSearch.SetText("zesty apple");
        Check(w.Themes.GetRowAtIndex(last)!.IsSelected() && w.Selection().SequenceEqual([3]) &&
            !w.Themes.GetRowAtIndex(0)!.Visible, "Search lost the matched variant or its alphabetical position.");
        w.ThemeSearch.SetText("");
        Check(w.Themes.GetRowAtIndex(last)!.IsSelected() && w.Fields["name"].GetText() == "zesty apple",
            "Clearing the filter changed the selected variant.");
        var settings = Gtk.Settings.GetDefault()!;
        string? prior = settings.GtkThemeName;
        settings.GtkThemeName = "Adwaita-dark";
        w.ThemeSearch.SetText("zesty apple");
        w.SelectTab(2);
        settings.GtkThemeName = "Adwaita";
        Check(w.Selection().SequenceEqual([2]) && w.Tab == 2 && w.ThemeSearch.GetText() == "zesty apple" &&
            w.Themes.GetRowAtIndex(0)!.IsSelected() && !w.Themes.GetRowAtIndex(last)!.Visible &&
            w.Fields["name"].GetText() == "Apple" && SidebarMatches(w, false),
            "System appearance lost the filter, selection, tab, or alphabetical order.");
        w.ThemeSearch.SetText("");
        w.Edit();
        w.Fields["name"].SetText("Edited Apple");
        w.Appearance.Switch(false);
        w.Apply();
        Check(w.Selection().SequenceEqual([3]) && w.Session.Themes[2]!["name"]!.ToString() == "Edited Apple" &&
            w.Fields["name"].GetText() == "zesty apple" && SidebarMatches(w, true),
            "Apply wrote to the wrong partner or failed to follow dark mode afterwards.");
        w.Appearance.Switch(true);
        settings.GtkThemeName = prior;
    }

    private static async Task TestComparison(MainWindow w, string dir, string? captures)
    {
        string path = Path.Combine(dir, "Pair test.json");
        File.Copy(PaletteLibrary.DefaultPath, path);
        w.Start(path);
        w.ThemeSearch.SetText("Sky");
        w.ThemeSearch.SetText("");
        var original = w.Session.Document.DeepClone();
        int light = w.Selection().Single();
        Check(w.Compare.Sensitive && !w.Compare.Active && w.Fields["name"].GetText() == "Sky" &&
            w.Session.Themes[light]!["appearance"]!.ToString() == "light", "Expected a single Sky light preview.");
        w.Fields["s3"].SetText("#225599");
        w.Compare.Active = true;
        await WaitUntil(() => w.EditReference.GetMapped() && w.EditReference.GetWidth() > 0,
            "Comparison did not show an editable partner.");
        Check(w.EditReference.GrabFocus() && w.EditReference.Activate(), "Linked comparison has no keyboard action.");
        await WaitUntil(() => w.Selection().Single() != light && w.EditReference.ComputeBounds(w.Window, out var edit) &&
            w.Preview.Widget.ComputeBounds(w.Window, out var active) && edit.GetX() < active.GetX(),
            "Editing dark did not switch the inspector.");
        int dark = w.Selection().Single();
        Check(!w.LinkField.Sensitive && !w.AppearanceField.Sensitive && w.Tab == 0 &&
            w.Fields["s3"].GetText() == w.Session.Themes[dark]!["swatches"]!["s3"]!.ToString(),
            "Switching copied over the reference or left the link editable.");
        w.Fields["s3"].SetText("#6ED9C2");
        var copy = w.OptionSnapshot(dark);
        Check(copy.Themes[0]!["swatches"]!["s3"]!.ToString() == "#6ED9C2" &&
            copy.Themes[1]!["swatches"]!["s3"]!.ToString() == "#225599" && !w.Session.Dirty,
            "Export omitted a draft or changed the working document.");
        foreach (bool night in new[] { false, true })
        {
            if (w.Appearance.Dark != night) w.Appearance.Switch(false);
            await WaitUntil(() => !w.Appearance.IsFading, "Desktop appearance did not settle.");
            string mode = night ? "dark" : "light";
            await Inspect(w.Window, captures, mode + "-compare");
            Check(w.EditReference.ComputeBounds(w.Window, out var reference) &&
                w.Preview.Widget.ComputeBounds(w.Window, out var active) &&
                reference.GetX() + reference.GetWidth() < active.GetX() &&
                w.Fields["s3"].ComputeBounds(w.Window, out var inspector) &&
                active.GetX() + active.GetWidth() < inspector.GetX() &&
                inspector.GetX() + inspector.GetWidth() <= w.Window.GetWidth(),
                "Linked previews or inspector overlap.");
            int pairedWidth = w.Preview.Widget.GetWidth();
            w.Compare.Active = false;
            await WaitUntil(() => !w.EditReference.GetMapped() && w.Preview.Widget.GetWidth() > pairedWidth,
                "The active variant did not expand.");
            await Inspect(w.Window, captures, mode + "-single");
            Check(w.Selection().Single() == dark && w.Fields["s3"].GetText() == "#6ED9C2",
                "Collapsing comparison changed the active draft.");
            w.Compare.Active = true;
        }
        w.PopOut();
        await WaitUntil(() => w.EditReference.GetMapped(), "Detaching dropped comparison.");
        w.SwitchVariant();
        Check(w.Fields["s3"].GetText() == "#225599", "Detach lost light edits.");
        w.Dock();
        w.Fields["s3"].SetText("#1");
        w.SwitchVariant();
        Check(w.Shortcut(Gdk.Constants.KEY_s, Gdk.ModifierType.ControlMask) &&
            w.Feedback.Current.Kind == StatusKind.Warning && JsonNode.DeepEquals(original, w.Session.Document),
            "Saving with an invalid reference partially committed a pair.");
        w.SwitchVariant();
        Check(w.Fields["s3"].GetText() == "#1" && w.Fields["s3"].HasCssClass("error"),
            "An unfinished hex value or its validation was lost.");
        w.CancelEdit();
        Check(w.Fields["s3"].GetText() == w.Session.Themes[light]!["swatches"]!["s3"]!.ToString() &&
            w.Window.Title!.StartsWith('*'), "Cancel must only discard the active edit.");
        w.Compare.Active = false;
        var toggle = (Gtk.Button)w.Themes.GetRowAtIndex(Array.IndexOf(SortedDefaults, "Sky"))!
            .GetFirstChild()!.GetFirstChild()!;
        Check(toggle.Activate(), "Single view cannot return to a pending edit.");
        await WaitUntil(() => w.Selection().Single() == dark, "Sidebar could not resume the hidden dark draft.");
        Check(w.Fields["s3"].GetText() == "#6ED9C2", "Cancel discarded the pending dark edit.");
        w.SwitchVariant();
        w.Fields["s3"].SetText("#112233");
        w.Apply();
        Check(w.Session.Themes[light]!["swatches"]!["s3"]!.ToString() == "#112233" &&
            w.Session.Themes[dark]!["swatches"]!["s3"]!.ToString() != "#6ED9C2", "Apply affected both variants.");
        w.Fields["s3"].SetText("#332211");
        Check(w.Shortcut(Gdk.Constants.KEY_s, Gdk.ModifierType.ControlMask), "Cannot save both drafts.");
        await WaitUntil(() => w.Status.GetText() == "Saved", "Save did not finish.");
        var pair = ThemeFile.Read(path, out _)["themes"]!.AsArray();
        Check(pair[light]!["swatches"]!["s3"]!.ToString() == "#332211" &&
            pair[dark]!["swatches"]!["s3"]!.ToString() == "#6ED9C2" && !w.Session.Dirty,
            "Save failed to retain both drafts.");
        w.Appearance.Switch(true);
        Console.WriteLine("GTK linked gallery, two independent drafts, apply, cancel and save passed.");
    }

    private static async Task TestWindow(Gtk.Application app, string dir, string input, string? captures)
    {
        var defaults = Path.Combine(dir, "JAM Themes.json");
        File.Copy(PaletteLibrary.DefaultPath, defaults);
        var recent = new RecentCollection(Path.Combine(dir, "config", "jam-theme-builder")) { SelectorDefaults = defaults };
        Check(recent.SaveAppearance(AppAppearance.Dark), "Could not set up dark startup.");
        var w = new MainWindow(app, recent);
        w.Start(null);
        w.Window.Present();
        await Inspect(w.Window, captures, "defaults");
        var names = SortedDefaults;
        Check(w.Window.Title == "JAM Themes — JAM Theme Builder" &&
            w.Session.Path == null && recent.StartupPath(null) == null && !w.Session.Dirty &&
            w.Session.Themes.Count == 2 * names.Length && w.Themes.GetRowAtIndex(names.Length) == null &&
            names.Index().All(pair => w.Themes.GetRowAtIndex(pair.Index)?.GetFirstChild()
                ?.TooltipText?.StartsWith($"{pair.Item}, Dark") == true) && SidebarMatches(w, true) &&
            w.Selection().SequenceEqual([3]) && w.Fields["name"].GetText() == "Apple" &&
            w.Preview.Widget.GetMapped(), "Expected alphabetical default themes with Apple selected at startup.");
        w.Appearance.Switch(true);
        Check(w.Selection().SequenceEqual([2]) && SidebarMatches(w, false),
            "Returning to the light desktop did not update every linked row.");
        await TestToolbar(w, captures, "wide");
        await TestShortcuts(w);
        await TestLicense(w);
        Console.WriteLine($"GTK {Gtk.Functions.GetMajorVersion()}.{Gtk.Functions.GetMinorVersion()} on {w.Window.GetDisplay().GetName()}");
        using var files = Gio.ListStore.New(Gio.FileHelper.GetGType());
        files.Append((GObject.Object)Gio.FileHelper.NewForPath(input));
        Check(MainWindow.ImportPaths(files).Single() == input, "Wrong path from native multi-file selection.");
        using var chooser = MainWindow.FilePicker("Open test");
        Check(chooser.Filters?.GetNItems() == 1, "Missing native file filter.");
        await TestLinks(w, dir, captures);
        await TestComparison(w, dir, captures);
        var empty = Path.Combine(dir, "Empty collection.json");
        new CollectionSession().Save(empty);
        w.Start(empty);
        w.Appearance.Library.Switch(AppAppearance.Dark);
        await w.RunAsync(() => w.ImportFiles([PaletteLibrary.DefaultPath], _ => throw new Exception("Unexpected duplicate.")));
        Check(w.Selection().SequenceEqual([1]) && SidebarMatches(w, true), "Import did not follow dark mode.");
        w.ThemeSearch.SetText("light");
        w.Start(PaletteLibrary.DefaultPath);
        Check(w.Selection().SequenceEqual([3]) && SidebarMatches(w, true),
            "Opening a collection in dark mode retained old overrides.");
        w.Appearance.Switch(true);
        w.Start(empty);
        await Inspect(w.Window, captures, "empty");
        Check(w.Session.Themes.Count == 0 && !w.Session.Dirty && !w.Preview.Widget.GetMapped() &&
            recent.StartupPath(null) == empty, "Defaults replaced an explicit empty collection.");
        w.Shortcut(Gdk.Constants.KEY_n, Gdk.ModifierType.ControlMask);
        Check(w.Tab == 1 && w.Cells.Count == 200 && w.RoleRows.Count == 40, "Editor incomplete.");
        Check(w.Fields.Keys.ToHashSet().SetEquals(["name", "scrimOpacity", .. ThemeFile.Swatches]),
            "Unexpected editor fields.");
        Check(w.Description.Buffer!.Text == "" && w.Fields["scrimOpacity"].GetText() == "0.48",
            "Missing optional field defaults.");
        w.Fields["name"].SetText("New Fjord");
        w.AppearanceField.Selected = (uint)Array.IndexOf(ThemeFields.Choices("appearance"), "light");
        w.Fields["s1"].SetText("#22");
        Check(w.Feedback.Current.Kind == StatusKind.Warning && w.Window.Title!.StartsWith('*'),
            "Invalid draft has no warning or dirty title.");
        try { w.Apply(); throw new Exception("Accepted invalid hex."); }
        catch (InvalidDataException) { }
        Check(!await w.CanLeave(() => Task.FromResult(0)), "Cancelled close discarded edits.");
        w.Fields["s1"].SetText("#1F2940");
        w.Fields["s2"].SetText("#EDF4FC");
        w.Fields["s3"].SetText("#236BB5");
        w.Fields["s4"].SetText("#FFFFFF");
        w.Fields["s5"].SetText("#A6CDF3");
        Check(!w.Fields.ContainsKey("collectionVersion"), "Unexpected collection version field.");
        Check(w.Feedback.Current.Kind == StatusKind.Unsaved, "Corrected draft still has a warning.");
        w.Fields["scrimOpacity"].SetText("1.1");
        Check(w.Feedback.Current.Kind == StatusKind.Warning, "Missing dimming warning.");
        try { w.Apply(); throw new Exception("Accepted out-of-range dimming."); }
        catch (InvalidDataException) { }
        w.Fields["scrimOpacity"].SetText("0");
        Check(w.DraftOptions.GetMapped() && w.OptionSnapshot(0).Themes[0]!["name"]!.ToString() == "New Fjord" &&
            w.Session.Themes.Count == 0, "First theme cannot be used as a draft.");
        w.Apply();
        var first = w.Session.Themes[0]!.AsObject();
        var id = first["id"]!.ToString();
        Check(id.Length > 0 && !first.ContainsKey("description") && first["scrimOpacity"]!.GetValue<double>() == 0 &&
            w.Fields["scrimOpacity"].GetText() == "0", "Lost explicit zero or wrote an empty description.");
        w.ThemeSearch.SetText("no description");
        Check(w.Selection().Length == 0, "Theme without a description matched an unrelated query.");
        w.ThemeSearch.SetText("");
        w.SelectTab(1);
        w.Fields["name"].SetText("Fjord");
        w.Description.Buffer!.Text = "  Morning light\nAt dawn  ";
        w.Fields["scrimOpacity"].SetText("0.64");
        w.SelectTab(2);
        w.Cells[("appBackground", "s5")].Activate();
        await WaitUntil(() => w.Cells[("appBackground", "s5")].Active, "Role assignment failed.");
        w.Shortcut(Gdk.Constants.KEY_Return, Gdk.ModifierType.ControlMask);
        var theme = w.Session.Themes[0]!.AsObject();
        Check(w.Session.Dirty && theme["id"]!.ToString() == id &&
            !theme.ContainsKey("sourceOrder") && !theme.ContainsKey("treatments") &&
            theme["name"]!.ToString() == "Fjord" && theme["swatches"]!["s1"]!.ToString() == "#1F2940" &&
            theme["roles"]!["appBackground"]!.ToString() == "s5" &&
            theme["scrimOpacity"]!.GetValue<double>() == .64, "Lost field edits.");
        var save = Path.Combine(dir, "Saved.json");
        w.Session.Save(save);
        StorageTests.CheckCurrentFile(save, w.Session.Document);
        Check(File.ReadAllText(Path.Combine(dir, "config", "jam-theme-builder", "last-collection.txt")) == save,
            "XDG preference missing.");
        w.Start(null);
        Check(w.ToolbarActions.GetLastChild()!.TooltipText == $"Save collection (Ctrl+S)\n{save}" &&
            w.Window.Title!.StartsWith("Saved.json"), "Working path missing.");
        w.Edit();
        Check(!w.Window.Title!.StartsWith('*') && w.Feedback.Current.Kind == StatusKind.Idle &&
            await w.CanLeave(() => throw new Exception("Unchanged edit prompted.")), "False unsaved state.");
        w.Fields["name"].SetText("Temporary");
        Check(w.Status.GetText() == "Unsaved changes" && w.Window.Title!.StartsWith('*'), "Missing dirty state.");
        await Inspect(w.Window, captures, "unsaved");
        w.Fields["name"].SetText("Fjord");
        Check(w.Feedback.Current.Kind == StatusKind.Idle, "Undoing edits left a dirty state.");
        w.CancelEdit();
        Check(w.Session.Path == save && w.Selection().SequenceEqual([0]), "Remembered selection missing.");
        Check(w.Session.Themes[0]!["id"]!.ToString() == id && w.Description.Buffer!.Text == "  Morning light\nAt dawn  " &&
            w.Fields["scrimOpacity"].GetText() == "0.64", "Reopen lost identity, description or dimming.");
        w.ThemeSearch.SetText("unrelated query");
        w.ThemeSearch.SetText("MORNING LIGHT");
        Check(w.Selection().SequenceEqual([0]), "Description search did not find the renamed theme.");
        w.ThemeSearch.SetText("");
        w.Create();
        Check(w.Fields["s1"].GetText() == "#1F2940", "Create did not copy selected palette.");
        w.CancelEdit();
        Check(!w.Session.Dirty && w.Session.Themes.Count == 1, "Cancelled edit changed session.");
        Check(w.Themes.SelectionMode == Gtk.SelectionMode.Multiple &&
            w.Themes.TooltipText!.Contains("Ctrl or Shift") &&
            VisibleChildren(w.Window).OfType<Gtk.Label>().All(l => !l.GetText().Contains("Ctrl or Shift")),
            "Sidebar selection guidance should be available on demand.");
        await CheckPreview(w, captures, "docked-compact", 700, false);
        Check(w.Picker.Hue.GetWidth() >= 100 && w.Picker.Summary.GetMapped(), "Compact picker is squeezed.");
        await TestSwatches(w, captures);
        await CheckPreview(w, captures, "collection", 1130, true);
        await CheckPreview(w, captures, "docked-wide", 1260, true);
        w.SelectTab(2);
        await Inspect(w.Window, captures, "roles");
        CheckRoleHeaders(w, "#236BB5");
        w.RoleSearch.SetText("App background");
        w.RoleFilter.Selected = 5;
        Check(w.RoleRows.Values.Count(row => row.Visible) == 1, "Role filters failed.");
        w.RoleSearch.SetText("");
        w.RoleFilter.Selected = 0;
        w.ThemeSearch.SetText("xyz");
        Check(!w.Themes.GetRowAtIndex(0)!.Visible && w.Selection().Length == 0, "Theme filter failed.");
        w.ThemeSearch.SetText("");
        await TestAppearance(w, recent);
        w.SelectTab(1);
        await Inspect(w.Window, captures, "details");
        w.SelectTab(0);
        Check(w.Fields["s3"].GrabFocus(), "Cannot select Primary action.");
        w.Picker.Hue.SetValue(112);
        var color = w.Fields["s3"].GetText();
        Check(color != "#236BB5" && ThemeFields.IsHex(color), "No inline picker update.");
        var popOut = await CheckPreview(w, captures, "docked", 1170, true);
        Check(popOut.GrabFocus() && popOut.Activate(), "Cannot activate Pop out from the keyboard.");
        await WaitUntil(() => w.PreviewWindow != null, "Pop out didn't open a window.");
        var preview = w.PreviewWindow!;
        await CheckPreview(w, captures, "detached-compact", 480, false);
        var settings = Gtk.Settings.GetDefault()!;
        string? font = settings.GtkFontName;
        settings.GtkFontName = "Sans 14";
        await CheckPreview(w, captures, "detached-large-text", 760, false);
        settings.GtkFontName = font;
        await CheckPreview(w, captures, "detached-wide", 1130, true);
        var dock = await CheckPreview(w, captures, "detached", 880, true);
        Check(preview.Title == "Fjord (Light theme) — Live preview — JAM Theme Builder", "Missing preview title.");
        await Inspect(w.Window, captures, "editor");
        CheckRoleHeaders(w, color);
        Check(w.Fields["name"].GetMapped() && w.LinkField.GetMapped() && w.Fields["scrimOpacity"].GetMapped() && w.Picker.Widget.GetMapped()
            && w.RoleRows["inputText"].GetMapped(), "Detached editor hid tools.");
        w.PopOut();
        Check(w.PreviewWindow == preview, "Show preview created a duplicate.");
        w.Fields["name"].SetText("Live updates");
        w.AppearanceField.Selected = (uint)Array.IndexOf(ThemeFields.Choices("appearance"), "dark");
        Check(preview.Title == "Live updates (Dark theme) — Live preview — JAM Theme Builder",
            "Detached preview did not update.");
        await TestPalettes(w, recent, dir, captures);
        foreach (var state in EditorLayout.States)
        {
            var button = w.States[state];
            Check(button.GrabFocus() && button.Activate(), $"Cannot activate {state} from the keyboard.");
            await WaitUntil(() => button.Active, "State activation failed.");
            Check(w.SaveContrast.GetText().Contains(":1") && w.SaveContrast.TooltipText!.StartsWith(
                ThemeFields.Words(EditorLayout.ButtonRoles(state).Foreground)), "Save contrast didn't update.");
        }
        Check(dock.GrabFocus() && dock.Activate(), "Cannot activate Dock preview from the keyboard.");
        await WaitUntil(() => w.PreviewWindow == null && w.Window.GetFocus() == popOut, "Dock did not restore focus.");
        Check(w.States["Disabled"].Active, "Docking lost the selected state.");
        w.PopOut();
        preview = w.PreviewWindow!;
        await Inspect(preview, null, "");
        preview.Close();
        await WaitUntil(() => w.PreviewWindow == null && w.Preview.Widget.GetMapped(), "Close did not dock.");
        Check(w.Fields["s3"].GetText() == color && w.Fields["name"].GetText() == "Live updates",
            "Docking lost the current draft.");
        w.CancelEdit();
        Check(w.Fields["s3"].GetText() == "#236BB5" && !w.Session.Dirty, "Cancel lost the original color.");
        await w.RunAsync(() => w.ImportFiles([input], _ => throw new Exception("Unexpected conflicts.")));
        Check(w.Session.Themes.Count == 23 && w.Selection().SequenceEqual([1]), "Batch import failed.");
        Check(w.Status.GetText().Contains("Added 22"), "Missing import summary.");
        var snapshot = w.Session.Document.DeepClone();
        await w.RunAsync(() => w.ImportFiles([input], _ => Task.FromResult(0)));
        Check(JsonNode.DeepEquals(w.Session.Document, snapshot), "Cancelled import changed data.");
        var confirmation = new TaskCompletionSource<int>();
        var pending = w.RunAsync(() => w.ImportFiles([input], _ => confirmation.Task));
        Check(!w.ToolbarActions.IsSensitive() && w.CancelButton.IsSensitive() &&
            w.CancelButton.Visible && w.Activity.Spinning, "Progress or Cancel is unavailable.");
        await Inspect(w.Window, captures, "cancellable");
        w.CancelButton.Activate();
        await WaitUntil(() => !w.CancelButton.Sensitive, "Cancel click was ignored.");
        confirmation.SetResult(1);
        await pending;
        Check(w.Status.GetText() == "Cancelled", "Missing cancellation status.");
        w.Themes.SelectRow(w.Themes.GetRowAtIndex(0)!);
        w.ThemeSearch.SetText("Fjord");
        Check(w.Selection().SequenceEqual([0]), "Hidden selections survived the search.");
        w.ThemeSearch.SetText("Test Theme 1");
        Check(w.Selection().SequenceEqual([1]), "First visible search match was not selected.");
        w.SelectTab(2);
        CheckRoleHeaders(w, w.Session.Themes[1]!["swatches"]!["s3"]!.ToString());
        w.SelectTab(0);
        w.ThemeSearch.SetText("");
        w.Themes.SelectRow(w.Themes.GetRowAtIndex(0)!);
        var output = Directory.CreateDirectory(Path.Combine(dir, "copies")).FullName;
        // Send Escape as soon as the cancel control appears, before the worker
        // can finish publishing the small synthetic files.
        void CancelExport()
        {
            if (!w.CancelButton.IsSensitive()) return;
            Check(w.Shortcut(Gdk.Constants.KEY_Escape, 0), "Escape was not handled.");
        }
        w.Feedback.Changed += CancelExport;
        await w.RunAsync(() => w.ExportFiles(output, w.Selection()));
        w.Feedback.Changed -= CancelExport;
        Check(w.Status.GetText() == "Cancelled" && !Directory.EnumerateFiles(output).Any(),
            "Escape did not cancel export.");
        await w.RunAsync(() => w.ExportFiles(output, w.Selection()));
        Check(Directory.GetFiles(output).Length == 2 && w.Session.Path == save, "Selection export failed.");
        await Inspect(w.Window, captures, "multiple");
        await Task.Delay(3300);
        Check(w.Status.GetText() == "Exported 2 themes", "An earlier timer cleared the export result.");
        await WaitUntil(() => w.Feedback.Current.Kind == StatusKind.Unsaved, "Dirty state was not restored.");
        Check(w.Shortcut(Gdk.Constants.KEY_s, Gdk.ModifierType.ControlMask), "Save shortcut unavailable.");
        await WaitUntil(() => w.Status.GetText() == "Saved" && !w.Session.Dirty, "No save feedback.");
        await WaitUntil(() => w.Feedback.Current.Kind == StatusKind.Idle, "Save message did not expire.");
        w.Appearance.Switch(false);
        var preferenceBeforeClose = w.Appearance.Choice;
        w.PopOut();
        await Inspect(w.PreviewWindow!, null, "");
        Check(!w.Preview.Widget.GetMapped() && !w.SaveContrast.GetMapped() &&
            !w.States["Normal"].GetMapped() && w.PreviewWindow!.Title == "Live preview — JAM Theme Builder",
            "Multiple selection showed a stale preview.");
        w.Window.Close();
        var savedLayout = recent.LoadWindows();
        Check(savedLayout is { Detached: true, Main: not null, Preview: not null }, "Window settings missing.");
        var reopened = new MainWindow(app, RecentCollection.ForCurrentUser());
        reopened.Start(null);
        reopened.Window.Present();
        Check(reopened.Appearance.Choice == preferenceBeforeClose, "App appearance lost on restart.");
        Check(JsonNode.DeepEquals(reopened.Session.Document, snapshot) && !reopened.Session.Dirty,
            "Restart lost unsaved changes.");
        await WaitUntil(() => reopened.PreviewWindow?.GetMapped() == true, "Preview did not reopen.");
        reopened.Dock();
        reopened.Window.SetDefaultSize(700, 490);
        // Wayland can configure the surface before the compact toolbar's icons are allocated.
        await WaitUntil(() => reopened.Window.GetWidth() is > 0 and <= 700 && reopened.Window.HasCssClass("narrow") &&
            reopened.ToolbarActions.GetFirstChild() is Gtk.Button { Child: Gtk.Image icon } && icon.GetWidth() >= 16,
            "Compact toolbar did not fit.");
        await Inspect(reopened.Window, captures, "small");
        await TestToolbar(reopened, captures, "small");
        CheckCorner(reopened);
        var client = (Gtk.ScrolledWindow)((Gtk.Overlay)reopened.Window.Child!).Child!.GetLastChild()!;
        var location = Actions(reopened);
        client.Hadjustment!.Value = client.Vadjustment!.Value = 20;
        await Task.Delay(100);
        CheckCorner(reopened);
        Check(Actions(reopened) == location, "Toolbar scrolled with the editor.");
        await TestThemeOptions(reopened, dir);
        reopened.Window.Close();
        Check(!recent.LoadWindows().Detached, "Docked state was lost.");
        var missing = new MainWindow(app, RecentCollection.ForCurrentUser());
        missing.Start(Path.Combine(dir, "missing.json"));
        Check(missing.Status.GetText().Contains("Could not open") && recent.StartupPath(null) == save,
            "Bad startup path replaced last valid choice.");
        missing.Window.Destroy();
        var backup = save + ".offline";
        File.Move(save, backup);
        var fallback = new MainWindow(app, RecentCollection.ForCurrentUser());
        fallback.Start(null);
        Check(fallback.Session.ShowingDefaults && fallback.Session.Path == null && !fallback.Session.Dirty &&
            fallback.Session.Themes.Count == 2 * names.Length && fallback.Fields["name"].GetText() == "Apple" &&
            fallback.Feedback.Current.Kind == StatusKind.Idle && recent.StartupPath(null) == save && !File.Exists(save),
            "Missing remembered collection should show JAM Themes quietly and keep the remembered path.");
        fallback.Window.Destroy();
        File.Move(backup, save);
        var restored = new MainWindow(app, RecentCollection.ForCurrentUser());
        restored.Start(null);
        Check(restored.Session.Path == save && JsonNode.DeepEquals(restored.Session.Document, snapshot),
            "Restored collection did not reopen automatically.");
        restored.Window.Destroy();
        var preference = Path.Combine(dir, "config", "jam-theme-builder", "last-collection.txt");
        File.WriteAllText(preference, "relative.json");
        var damaged = new MainWindow(app, RecentCollection.ForCurrentUser());
        damaged.Start(null);
        Check(damaged.Session.Path == null && damaged.Status.GetText().Contains("Could not open"),
            "Damaged preference was used.");
        damaged.Start(save);
        Check(recent.StartupPath(null) == save &&
            Directory.EnumerateFiles(Path.GetDirectoryName(preference)!, "*.bak").Any(
                file => File.ReadAllText(file) == "relative.json"), "Damaged preference was not preserved.");
        damaged.Window.Destroy();
        Console.WriteLine("GTK editor, preview, picker, transfers, save prompts and reopen checks passed.");
    }
}
