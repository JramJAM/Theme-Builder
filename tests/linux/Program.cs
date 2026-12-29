// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;
using JAMThemeBuilder;

internal static class Program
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
        var client = (Gtk.ScrolledWindow)w.Window.Child!;
        var layout = ((Gtk.Viewport)client.Child!).Child!;
        foreach (double x in new[] { 0d, 7.99 })
        foreach (double y in new[] { 0d, 7.99 })
            Check(client.Pick(x, y, Gtk.PickFlags.Default) == layout, "Corner overlaps a widget.");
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

    private static async Task TestWindow(Gtk.Application app, string dir, string input, string? captures)
    {
        var recent = RecentCollection.ForCurrentUser();
        var w = new MainWindow(app, recent);
        w.Start(null);
        w.Window.Present();
        await Inspect(w.Window, captures, "empty");
        await TestLicense(w);
        Console.WriteLine($"GTK {Gtk.Functions.GetMajorVersion()}.{Gtk.Functions.GetMinorVersion()} on {w.Window.GetDisplay().GetName()}");
        using var files = Gio.ListStore.New(Gio.FileHelper.GetGType());
        files.Append((GObject.Object)Gio.FileHelper.NewForPath(input));
        Check(MainWindow.ImportPaths(files).Single() == input, "Wrong path from native multi-file selection.");
        using var chooser = MainWindow.FilePicker("Open test");
        Check(chooser.Filters?.GetNItems() == 1, "Missing native file filter.");
        Check(w.Session.Themes.Count == 0 && !w.Session.Dirty && !w.Preview.Widget.GetMapped() &&
            recent.StartupPath(null) == null, "Expected empty startup.");
        w.Shortcut(Gdk.Constants.KEY_n, Gdk.ModifierType.ControlMask);
        Check(w.Tab == 1 && w.Cells.Count == 200 && w.RoleRows.Count == 40, "Editor incomplete.");
        Check(w.Fields.Keys.ToHashSet().SetEquals(["name", "scrimOpacity", .. ThemeFile.Swatches]),
            "Unexpected editor fields.");
        Check(w.Description.Buffer!.Text == "" && w.Fields["scrimOpacity"].GetText() == "0.48",
            "Missing optional field defaults.");
        w.Fields["name"].SetText("New Fjord");
        w.Fields["s1"].SetText("#22");
        try { w.Apply(); throw new Exception("Accepted invalid hex."); }
        catch (InvalidDataException) { }
        Check(!await w.CanLeave(() => Task.FromResult(0)), "Cancelled close discarded edits.");
        w.Fields["s1"].SetText("#1F2940");
        w.Fields["s2"].SetText("#EDF4FC");
        w.Fields["s3"].SetText("#236BB5");
        w.Fields["s4"].SetText("#FFFFFF");
        w.Fields["s5"].SetText("#A6CDF3");
        Check(!w.Fields.ContainsKey("collectionVersion"), "Unexpected collection version field.");
        Check(w.Appearance.Status.GetNextSibling() is Gtk.Button { Label: "Shortcuts" },
            "Unexpected version indicators in the status bar.");
        w.Fields["scrimOpacity"].SetText("1.1");
        try { w.Apply(); throw new Exception("Accepted out-of-range dimming."); }
        catch (InvalidDataException) { }
        w.Fields["scrimOpacity"].SetText("0");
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
        await Inspect(w.Window, captures, "collection");
        w.SelectTab(2);
        await Inspect(w.Window, captures, "roles");
        w.RoleSearch.SetText("App background");
        w.RoleFilter.Selected = 5;
        Check(w.RoleRows.Values.Count(row => row.Visible) == 1, "Role filters failed.");
        w.RoleSearch.SetText("");
        w.RoleFilter.Selected = 0;
        w.ThemeSearch.SetText("xyz");
        Check(!w.Themes.GetRowAtIndex(0)!.Visible && w.Selection().Length == 0, "Theme filter failed.");
        w.ThemeSearch.SetText("");
        var settings = Gtk.Settings.GetDefault()!;
        string? originalTheme = settings.GtkThemeName;
        settings.GtkThemeName = "HighContrast";
        Check(w.Appearance.Status.GetText() == "System contrast", "System contrast ignored.");
        settings.GtkThemeName = originalTheme;
        w.SelectTab(1);
        await Inspect(w.Window, captures, "details");
        w.SelectTab(0);
        w.Picker.Hue.SetValue(112);
        var color = w.Fields["s3"].GetText();
        Check(color != "#236BB5" && ThemeFields.IsHex(color), "No inline picker update.");
        w.PopOut();
        var preview = w.PreviewWindow!;
        await Inspect(preview, captures, "detached");
        await Inspect(w.Window, captures, "editor");
        Check(w.Fields["name"].GetMapped() && w.Fields["scrimOpacity"].GetMapped() && w.Picker.Widget.GetMapped()
            && w.RoleRows["inputText"].GetMapped(), "Detached editor hid tools.");
        w.PopOut();
        Check(w.PreviewWindow == preview, "Show preview created a duplicate.");
        w.Fields["name"].SetText("Live updates");
        Check(preview.Title!.StartsWith("Live updates"), "Detached preview did not update.");
        foreach (var state in EditorLayout.States)
        {
            w.States[state].Active = true;
            Check(w.SaveContrast.GetText().Contains(":1"), "Save contrast missing.");
        }
        preview.Close();
        await WaitUntil(() => w.PreviewWindow == null && w.Preview.Widget.GetMapped(), "Close did not dock.");
        Check(w.Fields["s3"].GetText() == color && w.Fields["name"].GetText() == "Live updates",
            "Docking lost the current draft.");
        w.CancelEdit();
        Check(w.Fields["s3"].GetText() == "#236BB5" && !w.Session.Dirty, "Cancel lost the original color.");
        await w.RunAsync(() => w.ImportFiles([input], _ => throw new Exception("Unexpected conflicts.")));
        Check(w.Session.Themes.Count == 23 && w.Selection().SequenceEqual([1]), "Batch import failed.");
        var snapshot = w.Session.Document.DeepClone();
        await w.RunAsync(() => w.ImportFiles([input], _ => Task.FromResult(0)));
        Check(JsonNode.DeepEquals(w.Session.Document, snapshot), "Cancelled import changed data.");
        var pending = w.RunAsync(() => w.ImportFiles([input], _ => throw new Exception("Cancellation missed.")));
        w.CancelTransfer();
        await pending;
        Check(w.Status.GetText() == "Cancelled", "Missing cancellation status.");
        w.Themes.SelectRow(w.Themes.GetRowAtIndex(0)!);
        w.ThemeSearch.SetText("Fjord");
        Check(w.Selection().SequenceEqual([0]), "Hidden selections survived the search.");
        w.ThemeSearch.SetText("Test Theme 1");
        Check(w.Selection().SequenceEqual([1]), "First visible search match was not selected.");
        w.ThemeSearch.SetText("");
        w.Themes.SelectRow(w.Themes.GetRowAtIndex(0)!);
        var output = Directory.CreateDirectory(Path.Combine(dir, "copies")).FullName;
        await w.RunAsync(() => w.ExportFiles(output, w.Selection()));
        Check(Directory.GetFiles(output).Length == 2 && w.Session.Path == save, "Selection export failed.");
        await Inspect(w.Window, captures, "multiple");
        Check(await w.CanLeave(() => Task.FromResult(2)), "Close and save failed.");
        w.PopOut();
        await Inspect(w.PreviewWindow!, null, "");
        Check(!w.Preview.Widget.GetMapped(), "Multiple selection showed a stale preview.");
        w.Window.Close();
        var savedLayout = recent.LoadWindows();
        Check(savedLayout is { Detached: true, Main: not null, Preview: not null }, "Window settings missing.");
        var reopened = new MainWindow(app, RecentCollection.ForCurrentUser());
        reopened.Start(null);
        reopened.Window.Present();
        Check(JsonNode.DeepEquals(reopened.Session.Document, snapshot) && !reopened.Session.Dirty,
            "Restart lost unsaved changes.");
        await WaitUntil(() => reopened.PreviewWindow?.GetMapped() == true, "Preview did not reopen.");
        reopened.Dock();
        reopened.Window.SetDefaultSize(700, 490);
        await Inspect(reopened.Window, captures, "small");
        CheckCorner(reopened);
        var client = (Gtk.ScrolledWindow)reopened.Window.Child!;
        client.Hadjustment!.Value = client.Vadjustment!.Value = 20;
        await WaitUntil(() => client.Pick(6, 6, Gtk.PickFlags.Default) != ((Gtk.Viewport)client.Child!).Child,
            "Expected scrolled toolbar content under the pointer.");
        reopened.Window.Close();
        Check(!recent.LoadWindows().Detached, "Docked state was lost.");
        var missing = new MainWindow(app, RecentCollection.ForCurrentUser());
        missing.Start(Path.Combine(dir, "missing.json"));
        Check(missing.Status.GetText().Contains("Could not open") && recent.StartupPath(null) == save,
            "Bad startup path replaced last valid choice.");
        missing.Window.Destroy();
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
