// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

internal static class PaletteLibraryTests
{
    internal static readonly string[] DefaultNames =
    [
        "Strawberry", "Apple", "Orange", "Pineapple", "Chocolate", "Vanilla", "Grape",
        "Blueberry", "Passion Fruit", "Kiwi", "Dragonfruit", "Banana", "Sky"
    ];

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    internal static void Run()
    {
        var dir = Directory.CreateTempSubdirectory("palette-library-");
        try
        {
            ExerciseDefaults(dir.FullName);
            ExerciseSources(dir.FullName);
            ExerciseOverrides(dir.FullName);
            ExercisePairs(dir.FullName);
            ExerciseSidebar();
            ExerciseEditorLinks(dir.FullName);
            Exercise(dir.FullName);
            ExerciseThemeCopies(dir.FullName);
        }
        finally { dir.Delete(true); }
    }

    private static void ExerciseSidebar()
    {
        var session = new CollectionSession();
        session.Merge(PaletteSamples.Create(), false);
        var themes = session.Themes;
        themes[0]!["pairedThemeId"] = "SAMPLE-6";
        themes[5]!["pairedThemeId"] = "sample-1";
        themes[1]!["pairedThemeId"] = "sample-3"; // One way
        themes[2]!["pairedThemeId"] = "sample-5"; // Same mode
        themes[4]!["pairedThemeId"] = "sample-3";
        themes[3]!["pairedThemeId"] = "missing";
        var original = themes.DeepClone();
        var sidebar = new ThemeSidebar();
        Check(sidebar.Refresh(themes, -1, dark: true) == 0 &&
            sidebar.Rows.Select(row => row.Index).SequenceEqual([3, 1, 2, 4, 5]) &&
            sidebar.Rows.Take(4).All(row => !row.Paired) && sidebar.RowOf(5) == sidebar.RowOf(0),
            "Sidebar grouped invalid links or missed a non-adjacent pair.");
        var pair = sidebar.Rows[4];
        Check(pair.Dark && pair.Name == "Plum" && sidebar.IndexAfterRemoval(5) == 0 &&
            pair.Match("clear sky") && sidebar.Resort() && sidebar.RowOf(5) == 0 &&
            !pair.Dark && pair.Index == 0 && sidebar.IndexAfterRemoval(0) == 4,
            "Different partner names or reversed removal order broke navigation.");
        pair.Toggle();
        Check(sidebar.Refresh(themes, 4, dark: true) == 3 && sidebar.Rows[4].Index == 5 &&
            JsonNode.DeepEquals(themes, original), "Refresh changed the active variant or the collection.");
        Check(sidebar.SyncAppearance(false) && sidebar.Resort() &&
            sidebar.Rows.Select(row => row.Index).SequenceEqual([0, 3, 1, 2, 4]),
            "Changing mode switched unpaired records or missed a linked variant.");
        sidebar.Rows[0].Toggle();
        Check(!sidebar.SyncAppearance(false) && sidebar.Rows[0].Index == 5 &&
            sidebar.Refresh(themes, 4, dark: false) == 3 && sidebar.Rows[4].Index == 5,
            "A same-mode update reset a manual variant.");
        Check(!sidebar.SyncAppearance(true) && !sidebar.SyncAppearance(false, protectedIndex: 5) &&
            sidebar.Rows[4].Index == 5 && sidebar.Refresh(themes, 5, dark: false) == 0 &&
            sidebar.Rows[0].Index == 0 && JsonNode.DeepEquals(themes, original),
            "A mode change lost a draft, missed its deferred switch or changed the document.");
        Check(sidebar.Refresh(themes, 0, dark: true, followMode: true) == 4 &&
            sidebar.Rows[4].Index == 5, "An imported pair ignored the app mode.");
        session.Remove(0);
        Check(sidebar.Refresh(themes, 4, dark: true) == 4 && !sidebar.Rows[4].Paired && sidebar.Rows[4].Name == "Plum",
            "Removal hid the surviving theme.");
        themes[2]!["name"] = "apple";
        themes[4]!["name"] = "APPLE";
        Check(sidebar.Refresh(themes, -1, dark: false) == 0 &&
            sidebar.Rows.Select(row => row.Index).SequenceEqual([2, 4, 0, 1, 3]) &&
            sidebar.IndexAfterRemoval(2) == 3 && sidebar.IndexAfterRemoval(3) == 1,
            "Case-insensitive order, equal-name ties or neighbor selection changed.");
        Check(sidebar.Refresh(new JsonArray(), 0, dark: true) == -1 && sidebar.RowOf(0) == -1,
            "Empty sidebar retained a selection.");
    }

    private static void ExerciseEditorLinks(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "editor-links"));
        var session = new CollectionSession(settings);
        var bundled = File.ReadAllBytes(PaletteLibrary.DefaultPath);
        session.Open(PaletteLibrary.DefaultPath);
        Check(session.ShowingDefaults && session.Path == null && !session.Dirty && settings.StartupPath(null) == null,
            "Bundled examples became a personal file.");
        ThemeDraft Edit(int i) => new(session.Themes[i]!.DeepClone().AsObject());
        var unlinked = Edit(0);
        unlinked.LinkedId = null;
        unlinked.Apply(session, 0);
        var library = new PaletteLibrary(settings);
        library.Apply(session.ThemeCopy(0, includePartner: true));
        library = new PaletteLibrary(settings);
        library.ToggleAppearance(false, false);
        Check(library.Selected == null && library.Mode == AppAppearance.Dark &&
            library.CreatePreviews(false).Count(p => p.Alternate == null) == 2, "An explicit unlink was undone by startup.");
        try { session.Save(PaletteLibrary.DefaultPath, bundled); throw new Exception("Saved over defaults."); }
        catch (IOException) { }
        try { session.Export(PaletteLibrary.DefaultPath, 0, bundled); throw new Exception("Exported over defaults."); }
        catch (IOException) { }
        string personal = Path.Combine(directory, "JAM Themes.json");
        session.Save(personal);
        Check(!session.ShowingDefaults && session.Title == "JAM Themes.json" && settings.StartupPath(null) == personal && !session.Dirty &&
            File.ReadAllBytes(PaletteLibrary.DefaultPath).SequenceEqual(bundled), "Saving a copy changed the defaults.");
        session.Open(PaletteLibrary.DefaultPath);
        Check(settings.StartupPath(null) == personal, "Viewing bundled themes replaced the user's last collection.");

        session = new CollectionSession();
        session.Merge(PaletteSamples.Create(), false);
        session.Themes[3]!["name"] = "Midnight";
        var light = Edit(0);
        var options = light.LinkChoices(session);
        Check(options.Length == 4 && options[0].Id == null && options[1].Label != options[2].Label,
            "Duplicate names or wrong appearance choices.");
        light.LinkedId = options[1].Id;
        var snapshot = session.ThemeCopy(0, light, includePartner: true);
        Check(snapshot.Themes.Count == 2 && session.ThemeCopy(0, light).Themes.Count == 1 &&
            session.Themes[1]!["pairedThemeId"] == null, "Pair snapshot changed the working file or single export.");
        library.Apply(snapshot);
        library.ToggleAppearance(false, false);
        Check(library.Selected?.Id == "sample-2", "Applying a linked draft did not install its partner.");
        light.Apply(session, 0);
        var other = Edit(2);
        Check(!other.LinkChoices(session).Any(c => c.Id == "sample-2"), "Offered an already linked theme.");
        other.LinkedId = "sample-2";
        var before = session.Document.DeepClone();
        try { other.Apply(session, 2); throw new Exception("Allowed an occupied partner."); }
        catch (InvalidDataException) { }
        Check(JsonNode.DeepEquals(before, session.Document), "Failed link partially changed the collection.");
        light.LinkedId = "sample-4";
        light.Apply(session, 0);
        session.Save(Path.Combine(directory, "linked.json"));
        session.Open(session.Path!);
        Check(Edit(0).LinkedId == "sample-4" && Edit(1).LinkedId == null && Edit(3).LinkedId == "sample-1",
            "Changing partners left a stale link or did not survive reopening.");
        var single = session.ThemeCopy(0);
        var isolated = new ThemeDraft(single.Themes[0]!.DeepClone().AsObject()) { ["name"] = "Renamed" };
        Check(isolated.LinkChoices(single).Last() == new ThemeLinkChoice("sample-4", "Partner unavailable"),
            "A missing partner was shown as unlinked.");
        isolated.Apply(single, 0);
        Check(single.Themes[0]!["pairedThemeId"]?.ToString() == "sample-4", "Renaming dropped an external link.");
        isolated.LinkedId = null;
        isolated.Apply(single, 0);
        Check(single.Themes[0]!["pairedThemeId"] == null, "Could not unlink an external partner.");
        var dark = Edit(3);
        dark["appearance"] = "light";
        dark.Apply(session, 3);
        Check(Edit(0).LinkedId == null && Edit(3).LinkedId == null, "Changing appearance left a same-mode pair.");
        var fresh = new ThemeDraft(session.Create(1)) { LinkedId = "sample-1" };
        fresh.Apply(session, session.Themes.Count);
        Check(Edit(0).LinkedId == fresh["id"], "Linking a variation lost its new ID.");
        session.Remove(session.Themes.Count - 1);
        Check(Edit(0).LinkedId == null, "Removing a theme left a stale partner.");
    }

    private static void ExercisePairs(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "pairs"));
        var library = new PaletteLibrary(settings);
        foreach (var pair in library.Themes.Chunk(2))
        {
            var light = pair[0];
            var dark = pair[1];
            Check(!light.Dark && dark.Dark && light.Name == dark.Name &&
                light.PairedThemeId == dark.Id && dark.PairedThemeId == light.Id, $"Invalid pair for {light.Name}.");
            library.Select(light.Id);
            library.ToggleAppearance(dark: false, reset: false);
            Check(library.Selected == dark && new PaletteLibrary(settings).Selected?.Id == dark.Id,
                $"Did not switch to or remember {dark.Name}.");
            library.ToggleAppearance(dark: true, reset: false);
            Check(library.Selected == light, $"Did not return to {light.Name}.");
        }
        Check(!File.Exists(settings.PalettePath), "Toggling wrote a copy of the library.");

        var customized = ThemeFile.Read(PaletteLibrary.DefaultPath, out _);
        var items = customized["themes"]!.AsArray();
        items.RemoveAt(1);
        items[1]!["name"] = "Custom";
        var path = Path.Combine(directory, "customized.json");
        var bytes = ThemeFile.Save(path, customized, null);
        library = new PaletteLibrary(settings, path);
        var previews = library.CreatePreviews(dark: false);
        var unpaired = previews.Single(p => p.Alternate == null);
        Check(unpaired.Current.Name == "Strawberry" &&
            previews.Select(p => p.Current.Name).SequenceEqual(DefaultNames.Select(n => n == "Apple" ? "Custom" : n)
                .Order(StringComparer.CurrentCultureIgnoreCase)) &&
            previews.Single(p => p.Current.Name == "Custom").Alternate?.Name == "Apple",
            "Missing, renamed or linked defaults were grouped incorrectly.");
        var night = library.CreatePreviews(dark: true);
        Check(night.Select(p => p.Current.Name).SequenceEqual(DefaultNames.Order(StringComparer.CurrentCultureIgnoreCase)) &&
            night.Single(p => p.Alternate == null).Current == unpaired.Current && !unpaired.Current.Dark &&
            night.Where(p => p.Alternate != null).All(p => p.Current.Dark && p.Alternate?.Dark == false),
            "Dark mode must show every dark partner and leave unlinked themes alone.");
        var apple = night[0];
        apple.Toggle();
        Check(!apple.FollowMode(true) && apple.Current.Name == "Custom" &&
            library.CreatePreviews(true, night).Select(p => p.Current.Name).SequenceEqual(previews.Select(p => p.Current.Name)) &&
            library.CreatePreviews(true)[0].Current.Dark,
            "A same-mode refresh lost a manual preview or reopening retained one.");
        foreach (var card in night) card.FollowMode(false);
        Check(night.All(p => !p.Current.Dark) && apple.FollowMode(true) && apple.Current.Dark,
            "An open picker did not track mode changes after a manual preview.");
        library.Select(library.Themes[2].Id);
        library.ToggleAppearance(true, false);
        Check(library.Selected?.Name == "Custom" && library.Themes.Count == items.Count &&
            File.ReadAllBytes(path).SequenceEqual(bytes), "Lost a saved customization or removal.");
        library.Select(library.Themes[0].Id);
        library.ToggleAppearance(false, false);
        Check(library.Selected == null && library.Mode == AppAppearance.Dark, "Missing partner selected another theme.");

        // A pair can be exported and installed separately, even with unrelated names.
        var editor = new CollectionSession();
        editor.Merge(PaletteSamples.Create(), false);
        editor.Themes[0]!["pairedThemeId"] = "SAMPLE-2";
        editor.Themes[1]!["pairedThemeId"] = "sample-1";
        Check(!editor.Create(0).ContainsKey("pairedThemeId"), "New variation inherited its parent's partner.");
        ThemeExports.ExportSeparate(editor.ExportCopy(1), directory);
        foreach (string file in new[] { "Midnight.json", "Clear Sky.json" })
            Check(library.Import(Path.Combine(directory, file)).Contains("Added 1 theme"), "Single paired theme import failed.");
        library.Select("sample-1");
        var imported = library.CreatePreviews(dark: false).Single(p => p.Current.Id == "sample-1");
        Check(imported.Current.Id == "sample-1" && imported.Alternate?.Id == "sample-2",
            "A separately imported pair did not open on the selected variant.");
        imported.Toggle();
        Check(imported.Current.Id == "sample-2" && library.Selected?.Id == "sample-1" &&
            settings.PaletteId == "sample-1" && library.CreatePreviews(false).Any(p => p.Current.Id == "sample-1"),
            "Previewing a custom pair changed the saved choice or a different picker.");
        library.ToggleAppearance(false, false);
        Check(library.Selected?.Id == "sample-2", "Imported pair did not match by ID.");
        library.ToggleAppearance(true, true);
        Check(library.Selected == null && library.Mode == AppAppearance.System && settings.PaletteId == null &&
            settings.LoadAppearance() == AppAppearance.System, "Reset followed a link instead of the desktop.");
        editor.Themes[1]!["appearance"] = "light";
        library.Apply(editor.ThemeCopy(1));
        Check(library.CreatePreviews(false).Count(card => card.Current.Id is "sample-1" or "sample-2" && card.Alternate == null) == 2,
            "The preview picker grouped two light themes.");
        library.ToggleAppearance(false, false);
        Check(library.Selected == null && library.Mode == AppAppearance.Dark, "Matched two light variants.");
        editor.Themes[1]!["appearance"] = "dark";
        editor.Themes[1]!["pairedThemeId"] = "sample-3";
        library.Apply(editor.ThemeCopy(1));
        library.Select("sample-1");
        library.ToggleAppearance(false, false);
        Check(library.Selected == null && library.Mode == AppAppearance.Dark, "Followed a one-way link.");
    }

    private static void ExerciseDefaults(string directory)
    {
        Check(Path.GetFileName(PaletteLibrary.DefaultPath) == "JAM Themes.json", "Unexpected bundled collection filename.");
        var settings = new RecentCollection(Path.Combine(directory, "defaults"));
        var library = new PaletteLibrary(settings);
        Check(library.Warning == null && library.Selected == null && library.Mode == AppAppearance.System &&
            library.Themes.Select(t => t.Name).SequenceEqual(DefaultNames.SelectMany(n => new[] { n, n })),
            "Missing or reordered default themes.");
        var editor = new CollectionSession(settings);
        Check(!File.Exists(settings.PalettePath) && editor.Themes.Count == 0 && settings.StartupPath(null) == null,
            "Showing defaults wrote a library or populated the working collection.");
        editor.Open(PaletteLibrary.DefaultPath);
        StorageTests.CheckCurrentFile(PaletteLibrary.DefaultPath, editor.Document);
        string folder = Directory.CreateDirectory(Path.Combine(directory, "variants")).FullName;
        ThemeExports.ExportMany(editor, folder, Enumerable.Range(0, editor.Themes.Count).ToArray());
        Check(Directory.GetFiles(folder).Length == DefaultNames.Length, "Linked defaults produced duplicate files.");
        for (int i = 0; i < editor.Themes.Count; i += 2)
        {
            var file = DefaultNames[i / 2] + ".json";
            var expected = new JsonArray(editor.Themes[i]!.DeepClone(), editor.Themes[i + 1]!.DeepClone());
            Check(ThemeExports.DefaultFileName(editor, i + 1, editor.Themes) == file &&
                JsonNode.DeepEquals(ThemeFile.Read(Path.Combine(folder, file), out _)["themes"], expected),
                $"Export changed the contents or name of {file}.");
        }

        var export = Path.Combine(directory, "defaults-export.json");
        editor.Export(export, null, null);
        Check(JsonNode.DeepEquals(editor.Document, ThemeFile.Read(export, out _)) &&
            library.Import(export).Contains($"Skipped {editor.Themes.Count}"), "Default themes did not round trip with stable IDs.");
        foreach (var theme in library.Themes)
        {
            Check(Guid.TryParse(theme.Id, out _) &&
                ThemeFile.Swatches.Select(theme.Swatch).Distinct().Count() == 5, $"Invalid default {theme.Name}");
            void Contrast(string fg, string bg, double minimum = 4.5) =>
                Check(EditorLayout.Contrast(theme.Color(fg), theme.Color(bg)) >= minimum,
                    $"{theme.Name} needs more contrast for {fg} on {bg}.");
            Contrast("primaryText", "appBackground", 10);
            Contrast("primaryText", "alternateSurface");
            Contrast("secondaryText", "surface");
            Contrast("secondaryText", "appBackground");
            Contrast("navigationText", "navigationBackground");
            Contrast("secondaryText", "navigationBackground");
            Contrast("inputText", "inputBackground");
            Contrast("placeholder", "inputBackground");
            Contrast("onSecondaryAction", "secondaryAction");
            Contrast("selectedForeground", "selectedBackground");
            Contrast("linkText", "appBackground");
            Contrast("linkHover", "appBackground");
            Contrast("focusIndicator", "appBackground", 3);
            Contrast("navigationFocus", "navigationBackground", 3);
            foreach (var state in EditorLayout.States)
            {
                var (bg, fg) = EditorLayout.ButtonRoles(state);
                Contrast(fg, bg);
            }
            foreach (var status in new[] { "success", "warning", "error", "information" })
                Contrast(status + "Foreground", status + "Background");
        }

        library.Apply(editor.ThemeCopy(0, includePartner: true));
        Check(!File.Exists(settings.PalettePath) && library.Selected?.Id == editor.Themes[0]!["id"]!.ToString(),
            "Import or Apply copied unchanged defaults to the personal file.");
    }

    private static string EmptyDefaults(string directory)
    {
        string file = Path.Combine(directory, Path.GetRandomFileName() + ".json");
        ThemeFile.Save(file, new JsonObject { ["themes"] = new JsonArray() }, null);
        return file;
    }

    private static JsonObject Subset(int start, int count) => new()
    {
        ["themes"] = new JsonArray(TestCollection.Create()["themes"]!.AsArray()
            .Skip(start - 1).Take(count).Select(t => t!.DeepClone()).ToArray())
    };

    private static void ExerciseSources(string directory)
    {
        var root = Directory.CreateDirectory(Path.Combine(directory, "sources")).FullName;
        var settings = new RecentCollection(root);
        string personal = settings.PalettePath;
        string defaults = Path.Combine(root, "JAM Themes.json");
        string legacy = Path.Combine(root, "color-themes.json");
        string incoming = Path.Combine(root, "incoming.json");
        var obsolete = ThemeFile.Save(legacy, Subset(21, 2), null);
        var library = new PaletteLibrary(settings, defaults);
        Check(Path.GetFileName(personal) == "User Themes.json" && library.Themes.Count == 0 &&
            !File.Exists(personal) && !File.Exists(defaults), "Fresh profile used legacy data or recreated missing files.");
        library.Switch(AppAppearance.Light);
        library.Reload();
        Check(library.Mode == AppAppearance.Light, "Missing files disabled manual mode.");
        ThemeFile.Save(incoming, Subset(11, 3), null);
        Check(library.Import(incoming).Contains("Added 3"), "Missing defaults blocked personal import.");
        library.Select("test-theme-11");
        var userBytes = File.ReadAllBytes(personal);
        StorageTests.CheckCurrentFile(personal, Subset(11, 3));
        var installed = Subset(1, 10);
        installed["publisher"] = "Example";
        var original = ThemeFile.Save(defaults, installed, null);
        library.Reload();
        Check(library.Themes.Count == 13 && library.Selected?.Id == "test-theme-11", "New defaults displaced personal themes.");
        var stale = new PaletteLibrary(settings, defaults);
        library.Remove("test-theme-1");
        library.Remove("test-theme-2");
        stale.Remove("test-theme-3");
        installed["themes"]!.AsArray().RemoveAt(0);
        installed["themes"]!.AsArray().RemoveAt(0);
        StorageTests.CheckCurrentFile(defaults, installed);
        Check(library.Themes.Count == 11 && File.ReadAllBytes(personal).SequenceEqual(userBytes),
            "Deleting defaults changed the personal collection.");
        File.SetAttributes(defaults, FileAttributes.ReadOnly);
        try
        {
            library.Remove("test-theme-3");
            Check(library.Themes.Count == 11, "Read-only default was removed from memory.");
            StorageTests.CheckCurrentFile(defaults, installed);
        }
        finally { File.SetAttributes(defaults, FileAttributes.Normal); }

        File.WriteAllText(defaults, Subset(14, 4).ToJsonString());
        library.Reload();
        Check(library.Themes.Count == 7 && library.Themes.Any(t => t.Id == "test-theme-17") &&
            library.Selected?.Id == "test-theme-11", "Replacement retained deleted or obsolete defaults.");
        File.WriteAllBytes(defaults, original);
        library = new PaletteLibrary(settings, defaults);
        Check(library.Themes.Count == 13 && library.Themes.Any(t => t.Id == "test-theme-1"),
            "Restored defaults remained hidden.");
        File.WriteAllText(defaults, "damaged");
        library.Reload();
        Check(library.Warning != null && library.Selected?.Id == "test-theme-11" && library.Themes.Count == 3,
            "Corrupt defaults disabled personal themes.");
        File.WriteAllText(defaults, """{"themes":[]}""");
        library.Reload();
        Check(library.Warning == null && library.Selected?.Id == "test-theme-11" && library.Themes.Count == 3,
            "Empty defaults disabled personal themes.");
        File.Delete(defaults);
        library = new PaletteLibrary(settings, defaults);
        Check(library.Selected?.Id == "test-theme-11" && library.Themes.Count == 3 &&
            File.ReadAllBytes(personal).SequenceEqual(userBytes), "Missing defaults changed personal themes.");
        File.WriteAllBytes(defaults, original);
        File.WriteAllText(personal, "damaged");
        library.Reload();
        library.Import(incoming);
        Check(library.Warning != null && library.Selected == null && library.Mode == AppAppearance.System &&
            library.Themes.Count == 10 && File.ReadAllText(personal) == "damaged", "Corrupt personal library was overwritten or hid defaults.");
        File.Delete(personal);
        library.Reload();
        library.Select("test-theme-1");
        var updated = Subset(1, 1);
        updated["themes"]![0]!["name"] = "Updated";
        updated["themes"]![0]!["swatches"]!["s3"] = "#123456";
        File.WriteAllText(defaults, updated.ToJsonString());
        library.Reload();
        Check(library.Selected?.Name == "Updated" && library.Selected.Swatch("s3") == "#123456",
            "Active default did not reflect the replacement file.");
        library.Remove("test-theme-1");
        StorageTests.CheckCurrentFile(defaults, Subset(1, 0));
        Check(library.Selected == null && library.Mode == AppAppearance.System && !File.Exists(personal) &&
            File.ReadAllBytes(legacy).SequenceEqual(obsolete), "Clearing changed the wrong file or retained selection.");
    }

    private static void ExerciseOverrides(string directory)
    {
        string root = Directory.CreateDirectory(Path.Combine(directory, "overrides")).FullName;
        string defaults = Path.Combine(root, "JAM Themes.json");
        string incoming = Path.Combine(root, "import.json");
        var settings = new RecentCollection(root);
        var installed = Subset(1, 2);
        var light = installed["themes"]![0]!;
        var dark = installed["themes"]![1]!;
        light["appearance"] = "light";
        light["pairedThemeId"] = "test-theme-2";
        dark["appearance"] = "dark";
        dark["pairedThemeId"] = "test-theme-1";
        var original = ThemeFile.Save(defaults, installed, null);
        var library = new PaletteLibrary(settings, defaults);
        var otherWindow = new PaletteLibrary(settings, defaults);
        var personal = Subset(3, 1);
        personal["themes"]![0]!["name"] = light["name"]!.ToString();
        var replacement = dark.DeepClone();
        replacement["id"] = "TEST-THEME-2";
        replacement["name"] = "My Dark";
        replacement["extension"] = "keep";
        personal["themes"]!.AsArray().Add(replacement);
        ThemeFile.Save(incoming, personal, null);
        Check(library.Import(incoming).Contains("Added 2") && library.Import(incoming).Contains("Skipped 2") &&
            library.Themes.Count == 3 && library.OwnerName("test-theme-2") == "User Themes.json" &&
            library.OwnerName("test-theme-1") == "JAM Themes.json", "Case-insensitive override or equal-name import failed.");
        otherWindow.Remove("test-theme-2");
        Check(File.ReadAllBytes(defaults).SequenceEqual(original), "Stale window removed a newly overridden default.");
        var previews = library.CreatePreviews(false);
        Check(previews.Count == 2 && previews.All(p => p.Current.Name == "Test Theme 1") &&
            previews.Single(p => p.Alternate != null).Alternate?.Name == "My Dark", "Cross-source pair or equal-name card missing.");
        library.Select("test-theme-1");
        library.ToggleAppearance(false, false);
        Check(library.Selected?.Name == "My Dark", "Cross-source appearance switch failed.");
        string single = Path.Combine(root, "single.json");
        string pair = Path.Combine(root, "pair.json");
        string all = Path.Combine(root, "all.json");
        string split = Directory.CreateDirectory(Path.Combine(root, "split")).FullName;
        library.Export(single, PaletteExport.Single, "test-theme-2");
        library.Export(pair, PaletteExport.Pair, "test-theme-1");
        library.Export(split, PaletteExport.Split, "test-theme-1");
        library.Export(all, PaletteExport.Collection);
        void Verify(string file, int count)
        {
            var result = JsonNode.Parse(File.ReadAllBytes(file))!;
            var themes = result["themes"]!.AsArray();
            Check(result["Source"]?.ToString() == "https://github.com/JramJAM" && themes.Count == count &&
                themes.Single(t => t!["id"]!.ToString() == "TEST-THEME-2")!["extension"]?.ToString() == "keep",
                "Export lost metadata, attribution or themes.");
        }
        Verify(single, 1);
        Verify(pair, 2);
        Verify(all, 3);
        Verify(Path.Combine(split, "My Dark.json"), 1);
        foreach (string protectedPath in new[] { single, settings.PalettePath, defaults })
        {
            try { library.Export(protectedPath, PaletteExport.Collection); throw new Exception("Export replaced a file."); }
            catch (IOException) { }
        }
        Check(Directory.GetFiles(split).Length == 2 && File.Exists(Path.Combine(split, "Test Theme 1.json")),
            "Split export omitted a partner.");
        var saved = ThemeFile.Read(settings.PalettePath, out var bytes);
        saved["extra"] = "retained";
        settings.SavePalettes(saved, bytes);
        library.Reload();
        library.Remove("test-theme-2");
        Check(library.OwnerName("TEST-THEME-2") == "JAM Themes.json" && library.Themes.Count == 3,
            "Deleting a personal override hid the underlying default.");
        library.Remove("test-theme-3");
        StorageTests.CheckCurrentFile(settings.PalettePath, new JsonObject { ["themes"] = new JsonArray(), ["extra"] = "retained" });
        Check(File.ReadAllBytes(defaults).SequenceEqual(original), "Personal changes modified installed themes.");
    }

    private static void ExerciseThemeCopies(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "copy-settings"));
        var defaults = EmptyDefaults(directory);
        var source = Path.Combine(directory, "copy-source.json");
        var output = Path.Combine(directory, "copy-export.json");
        var fixture = TestCollection.Create();
        fixture["author"] = "Collection only";
        fixture["themes"]![1]!["extension"] = new JsonObject { ["keep"] = true };
        var bytes = ThemeFile.Save(source, fixture, null);
        var session = new CollectionSession(settings);
        session.Open(source);
        var before = session.Document.DeepClone();
        var library = new PaletteLibrary(settings, defaults);
        var edited = session.Themes[1]!.DeepClone().AsObject();
        var draft = new ThemeDraft(edited) { ["name"] = "Draft", ["s3"] = "#123456", ["scrimOpacity"] = "0" };
        var expected = edited.DeepClone();
        var copy = session.ThemeCopy(1, draft);
        library.Apply(copy);
        copy.Export(output, 0, null);
        StorageTests.CheckCurrentFile(output, new JsonObject
        {
            ["author"] = "Collection only", ["themes"] = new JsonArray(expected.DeepClone())
        });
        StorageTests.CheckCurrentFile(settings.PalettePath, new JsonObject
            { ["themes"] = new JsonArray(expected.DeepClone()) });
        Check(JsonNode.DeepEquals(edited, expected) && draft.HasChanges(session, 1), "Copy changed or committed the draft.");
        try { copy.Export(source, 0, bytes); throw new Exception("Copy overwrote the working file."); }
        catch (IOException) { }

        draft["s3"] = "#ABCDEF";
        copy.Themes[0]!["swatches"]!["s3"] = "#FFFFFF";
        Check(library.Selected?.Swatch("s3") == "#123456", "Applied palette still references editable colors.");
        bool notified = false, transitioning = false;
        library.AppearanceChanging += () => transitioning = true;
        library.Changed += () => notified = library.Selected?.Swatch("s3") == "#ABCDEF";
        library.Apply(session.ThemeCopy(1, draft));
        Check(transitioning, "Reapplying edited colors with the same ID did not trigger a transition.");
        library = new PaletteLibrary(settings, defaults);
        Check(notified && library.Themes.Count == 1 && library.Selected is { Id: "test-theme-2", ScrimOpacity: 0 } &&
            library.Selected.Swatch("s3") == "#ABCDEF", "Reapplying the active ID lost the update or added a duplicate.");

        var variation = session.Create(1);
        var fresh = new ThemeDraft(variation);
        library.Apply(session.ThemeCopy(session.Themes.Count, fresh));
        Check(library.Themes.Count == 2 && library.Selected?.Id == fresh["id"] &&
            new PaletteLibrary(settings, defaults).Selected?.Id == fresh["id"], "New draft did not retain its own ID.");
        fresh["s3"] = "#12";
        try { session.ThemeCopy(session.Themes.Count, fresh); throw new Exception("Invalid draft accepted."); }
        catch (InvalidDataException) { }

        var local = new CollectionSession();
        local.Open(settings.PalettePath);
        try { library.Apply(local.ThemeCopy(0)); throw new Exception("Applied over the working file."); }
        catch (IOException) { }

        var other = new PaletteLibrary(settings, defaults);
        other.Apply(session.ThemeCopy(0));
        try { library.Apply(session.ThemeCopy(1, draft)); throw new Exception("Stale palette update succeeded."); }
        catch (IOException) { }
        Check(library.Selected?.Id == fresh["id"] && new PaletteLibrary(settings, defaults).Selected?.Id == "test-theme-1",
            "Failed apply changed the active selection or overwrote external changes.");
        Check(!session.Dirty && JsonNode.DeepEquals(session.Document, before) && settings.StartupPath(null) == source &&
            File.ReadAllBytes(source).SequenceEqual(bytes), "Copy actions modified the working session or source file.");
    }

    private static void Exercise(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "settings"));
        var defaults = EmptyDefaults(directory);
        PaletteLibrary Reload() => new(settings, defaults);
        var library = Reload();
        Check(library.Themes.Count == 0 && library.Warning == null && library.Mode == AppAppearance.System,
            "Removed themes returned on startup.");
        var source = Path.Combine(directory, "working.json");
        var single = Path.Combine(directory, "single.json");
        var all = Path.Combine(directory, "all.json");
        var editor = new CollectionSession(settings);
        var fixture = TestCollection.Create();
        fixture["author"] = "Collection only";
        var first = fixture["themes"]![0]!;
        first["id"] = "System";
        first["description"] = "Example";
        first["scrimOpacity"] = 0;
        var original = ThemeFile.Save(source, fixture, null);
        editor.Open(source);
        editor.Export(single, 0, null);
        editor.Themes[0]!["id"] = "SYSTEM";
        editor.Themes[0]!["name"] = "Do not replace";
        editor.Export(all, null, null);
        var exported = File.ReadAllBytes(all);
        editor.Remove(1);
        var draft = editor.Document.DeepClone();

        int transitions = 0;
        library.AppearanceChanging += () => transitions++;
        Check(library.Import(single).Contains("Added 1 theme"), "Single editor export rejected.");
        library.Select("system");
        var result = library.Import(all);
        library.Select("System");
        Check(transitions == 1, "Imports or repeated selection triggered extra transitions.");
        Check(result.Contains("Added 21") && result.Contains("Skipped 1") &&
            library.Selected is { Id: "System", Name: "Test Theme 1", Description: "Example", ScrimOpacity: 0 } &&
            library.Themes[1].ScrimOpacity == .48, "Mixed import lost selection or replaced an existing ID.");
        Check(library.Import(all).Contains("Skipped 22"), "Repeat import added duplicates.");
        fixture.Remove("author");
        StorageTests.CheckCurrentFile(settings.PalettePath, fixture);
        string Swatch(string key) => first["swatches"]![key]!.ToString();
        var expectedIds = fixture["themes"]!.AsArray().Select(t => t!["id"]!.ToString());
        Check(library.Themes.Select(p => p.Id).SequenceEqual(expectedIds) &&
            ThemeFile.Swatches.All(s => library.Themes[0].Swatch(s) == Swatch(s)) &&
            ThemeFile.Roles.All(r => library.Themes[0].Color(r) == Swatch(first["roles"]![r]!.ToString())),
            "Imported card order, swatches or roles changed.");
        File.Delete(single);
        library = Reload();
        Check(library.Selected?.Id == "System", "Custom ID confused with built-in mode or depended on the export.");

        var standalone = first.DeepClone().AsObject();
        standalone["id"] = "theme:Café / #1";
        standalone.Remove("description");
        standalone.Remove("scrimOpacity");
        File.WriteAllText(single, standalone.ToJsonString());
        library.Import(single);
        Check(library.Themes.Last() is { Description: "", ScrimOpacity: .48 }, "Standalone defaults lost.");
        fixture["themes"]!.AsArray().Add(standalone.DeepClone());
        standalone["id"] = "Legacy";
        standalone["schemaVersion"] = 2;
        standalone["sourceOrder"] = 8;
        standalone["treatments"] = new JsonObject { ["hover"] = "legacy", ["scrimOpacity"] = .37, ["extra"] = 9 };
        var legacy = standalone.ToJsonString();
        File.WriteAllText(single, legacy);
        library.Import(single);
        Check(library.Themes.Last().ScrimOpacity == .37 && File.ReadAllText(single) == legacy, "Legacy import failed.");
        standalone.Remove("schemaVersion");
        standalone.Remove("sourceOrder");
        standalone["scrimOpacity"] = .37;
        standalone["treatments"] = new JsonObject { ["extra"] = 9 };
        fixture["themes"]!.AsArray().Add(standalone);
        StorageTests.CheckCurrentFile(settings.PalettePath, fixture);

        library.Select("theme:Café / #1");
        library.Remove("legacy");
        library = Reload();
        Check(library.Selected?.Id == "theme:Café / #1" && library.Themes.Count == 23, "Inactive removal lost selection.");
        library.Remove("theme:Café / #1");
        library = Reload();
        Check(library.Selected == null && library.Mode == AppAppearance.System && library.Warning == null &&
            library.Themes.Count == 22, "Active removal did not reset to System Default.");
        foreach (var mode in new[] { AppAppearance.Dark, AppAppearance.Light, AppAppearance.System })
        {
            library.Select("System");
            library.Switch(mode);
            library = Reload();
            Check(library.Selected == null && library.Mode == mode, "Manual mode retained a custom palette.");
        }
        Check(editor.Dirty && JsonNode.DeepEquals(editor.Document, draft) && settings.StartupPath(null) == source &&
            File.ReadAllBytes(source).SequenceEqual(original) && File.ReadAllBytes(all).SequenceEqual(exported),
            "Palette operations affected the working session or source files.");

        library.Select("System");
        var saved = File.ReadAllBytes(settings.PalettePath);
        standalone["schemaVersion"] = 3;
        File.WriteAllText(single, standalone.ToJsonString());
        Check(library.Import(single).Contains("Could not") && library.Themes.Count == 22, "Unsupported schema accepted.");
        standalone.Remove("schemaVersion");
        standalone["id"] = "SYSTEM";
        File.WriteAllText(single, fixture.ToJsonString());
        Check(library.Import(single).Contains("Could not") && File.ReadAllBytes(settings.PalettePath).SequenceEqual(saved),
            "Duplicate IDs inside an incoming file partially imported.");
        File.WriteAllText(settings.PalettePath, "damaged");
        library.Remove("System");
        Check(library.Selected?.Id == "System" && library.Themes.Count == 22, "Stale write changed in-memory selection.");
        library = Reload();
        library.Import(all);
        Check(library.Warning != null && library.Selected == null && library.Mode == AppAppearance.System &&
            File.ReadAllText(settings.PalettePath) == "damaged", "Damaged library overwritten.");
        File.Delete(settings.PalettePath);
        library = Reload();
        Check(library.Warning != null && library.Selected == null && library.Mode == AppAppearance.System,
            "Missing selected palette did not fall back.");
        library.Switch(AppAppearance.System);
        Check(Reload().Warning == null, "Reset did not clear the stale selection.");

        // Escaping Unicode can make a valid selection exceed the layout preference limit.
        string longId = new string('é', 12000);
        standalone["id"] = longId;
        File.WriteAllText(single, standalone.ToJsonString());
        library.Import(single);
        library.Select(longId);
        Check(Reload().Selected?.Id == longId, "Long encoded theme ID lost on restart.");
    }
}
