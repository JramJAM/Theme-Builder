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
            ExerciseLibraryUpgrade(dir.FullName);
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
            library.Themes.Take(2).All(t => t.PairedThemeId == null), "An explicit unlink was undone by startup.");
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

        // Simulate a profile saved before links were shipped, with one renamed
        // theme and a removed partner. Matching by name or position would fail.
        var old = ThemeFile.Read(PaletteLibrary.DefaultPath, out _);
        old["jamDefaultThemes"] = true;
        var items = old["themes"]!.AsArray();
        foreach (var item in items) item!.AsObject().Remove("pairedThemeId");
        items.RemoveAt(1);
        items[1]!["name"] = "Custom";
        var bytes = settings.SavePalettes(old, null);
        library = new PaletteLibrary(settings);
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
            File.ReadAllBytes(settings.PalettePath).SequenceEqual(bytes), "Lost a saved customization or removal.");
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

        // Simulate a saved library from the previous build. A deliberate
        // unlink and a renamed default must both survive the name migration.
        var legacy = new RecentCollection(Path.Combine(directory, "old-names"));
        var previous = editor.Document.DeepClone().AsObject();
        previous["jamDefaultThemes"] = true;
        previous["jamThemeLinks"] = true;
        var old = previous["themes"]!.AsArray();
        old[0]!["name"] = "Strawberry Light";
        old[1]!["name"] = "My Strawberry Dark";
        old[0]!.AsObject().Remove("pairedThemeId");
        old[1]!.AsObject().Remove("pairedThemeId");
        var original = legacy.SavePalettes(previous, null);
        var migrated = new PaletteLibrary(legacy);
        Check(migrated.Themes[0].Name == "Strawberry" && migrated.Themes[1].Name == "My Strawberry Dark" &&
            migrated.Themes.Take(2).All(t => t.PairedThemeId == null) &&
            File.ReadAllBytes(legacy.PalettePath).SequenceEqual(original), "Name upgrade changed personal settings.");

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

        // Upgrade a profile that already contains a custom copy and an unrelated theme.
        var prior = PaletteSamples.Create();
        var custom = prior["themes"]![0]!;
        custom["id"] = library.Themes[0].Id.ToUpperInvariant();
        var bytes = settings.SavePalettes(prior, null);
        settings.SavePalette(library.Themes[0].Id);
        library = new PaletteLibrary(settings);
        int mergedCount = editor.Themes.Count + prior["themes"]!.AsArray().Count - 1;
        Check(library.Selected?.Name == "Clear Sky" && library.Themes.Count == mergedCount &&
            library.Themes[1].Name == "Midnight" && File.ReadAllBytes(settings.PalettePath).SequenceEqual(bytes),
            "Upgrade changed the user library or replaced a matching theme.");
        var sky = library.Themes.Last().Id;
        library.Select(sky);
        library = new PaletteLibrary(settings);
        Check(library.Selected is { Name: "Sky", Dark: true }, "Default selection did not survive restart.");
        library.Remove(sky);
        library = new PaletteLibrary(settings);
        Check(library.Selected == null && library.Themes.Count == mergedCount - 1 && library.Themes.All(t => t.Id != sky) &&
            library.Import(export).Contains("Added 1 theme") && library.Themes.Last().Id == sky,
            "Removed default reappeared or could not be restored.");
    }

    private static JsonArray DefaultIds() => new(ThemeFile.Read(PaletteLibrary.DefaultPath, out _)["themes"]!
        .AsArray().Select(t => t!["id"]!.ToString()).Order(StringComparer.OrdinalIgnoreCase)
        .Select(id => JsonValue.Create(id)).ToArray());

    private static void ExerciseLibraryUpgrade(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "eight-pairs"));
        var previous = ThemeFile.Read(PaletteLibrary.DefaultPath, out _);
        var themes = previous["themes"]!.AsArray();
        string[] additions = ["Blueberry", "Passion Fruit", "Kiwi", "Dragonfruit", "Banana"];
        foreach (var item in themes.Where(t => additions.Contains(t!["name"]!.ToString())).ToArray())
            themes.Remove(item);
        previous["jamDefaultThemes"] = true;
        previous["jamThemeNames"] = true;
        previous["jamThemeLinks"] = true;
        var bytes = settings.SavePalettes(previous, null);
        var library = new PaletteLibrary(settings);
        Check(library.Warning == null && library.Themes.Count == 26 &&
            library.CreatePreviews(false).Select(p => p.Current.Name).SequenceEqual(DefaultNames.Order()) &&
            library.CreatePreviews(true).All(p => p.Current.Dark && p.Alternate?.Dark == false) &&
            File.ReadAllBytes(settings.PalettePath).SequenceEqual(bytes),
            "The previous eight-pair picker did not upgrade to all thirteen pairs in memory.");

        themes[0]!["name"] = "Personal Strawberry";
        themes[0]!.AsObject().Remove("pairedThemeId");
        themes.RemoveAt(1);
        themes.Add(PaletteSamples.Create()["themes"]![0]!.DeepClone());
        settings.SavePalettes(previous, bytes);
        settings.SavePalette(themes[0]!["id"]!.ToString());
        library = new PaletteLibrary(settings);
        Check(library.Selected is { Name: "Personal Strawberry", PairedThemeId: null } &&
            library.Themes.Count == 26 && library.Themes[15].Name == "Clear Sky",
            "Upgrading reset an edited palette, selection, removal or custom theme.");
        foreach (var item in library.Themes.Where(t => t.Name == "Kiwi").ToArray()) library.Remove(item.Id);
        library = new PaletteLibrary(settings);
        Check(library.Themes.Count == 24 && library.Themes.All(t => t.Name != "Kiwi"),
            "A removed new default returned on restart.");

        // Model a later release offering one previously unseen pair.
        var saved = ThemeFile.Read(settings.PalettePath, out var original);
        var installed = saved["themes"]!.AsArray();
        var seen = saved["jamDefaultThemes"]!.AsArray();
        foreach (var item in installed.Where(t => t!["name"]!.ToString() == "Banana").ToArray())
        {
            seen.Remove(seen.Single(id => id!.ToString() == item!["id"]!.ToString()));
            installed.Remove(item);
        }
        settings.SavePalettes(saved, original);
        library = new PaletteLibrary(settings);
        Check(library.Themes.Count == 24 && library.Themes.Count(t => t.Name == "Banana") == 2 &&
            library.Themes.All(t => t.Name != "Kiwi"), "An upgrade confused new defaults with previous removals.");
    }

    // Exercise the empty library after the user has removed every default.
    private static void StartEmpty(RecentCollection settings) =>
        settings.SavePalettes(new JsonObject { ["themes"] = new JsonArray(), ["jamDefaultThemes"] = true,
            ["jamThemeLinks"] = true, ["jamThemeNames"] = true }, null);

    private static void ExerciseThemeCopies(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "copy-settings"));
        StartEmpty(settings);
        var source = Path.Combine(directory, "copy-source.json");
        var output = Path.Combine(directory, "copy-export.json");
        var fixture = TestCollection.Create();
        fixture["author"] = "Collection only";
        fixture["themes"]![1]!["extension"] = new JsonObject { ["keep"] = true };
        var bytes = ThemeFile.Save(source, fixture, null);
        var session = new CollectionSession(settings);
        session.Open(source);
        var before = session.Document.DeepClone();
        var library = new PaletteLibrary(settings);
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
            { ["themes"] = new JsonArray(expected.DeepClone()), ["jamDefaultThemes"] = DefaultIds(), ["jamThemeLinks"] = true, ["jamThemeNames"] = true });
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
        library = new PaletteLibrary(settings);
        Check(notified && library.Themes.Count == 1 && library.Selected is { Id: "test-theme-2", ScrimOpacity: 0 } &&
            library.Selected.Swatch("s3") == "#ABCDEF", "Reapplying the active ID lost the update or added a duplicate.");

        var variation = session.Create(1);
        var fresh = new ThemeDraft(variation);
        library.Apply(session.ThemeCopy(session.Themes.Count, fresh));
        Check(library.Themes.Count == 2 && library.Selected?.Id == fresh["id"] &&
            new PaletteLibrary(settings).Selected?.Id == fresh["id"], "New draft did not retain its own ID.");
        fresh["s3"] = "#12";
        try { session.ThemeCopy(session.Themes.Count, fresh); throw new Exception("Invalid draft accepted."); }
        catch (InvalidDataException) { }

        var local = new CollectionSession();
        local.Open(settings.PalettePath);
        try { library.Apply(local.ThemeCopy(0)); throw new Exception("Applied over the working file."); }
        catch (IOException) { }

        var other = new PaletteLibrary(settings);
        other.Apply(session.ThemeCopy(0));
        try { library.Apply(session.ThemeCopy(1, draft)); throw new Exception("Stale palette update succeeded."); }
        catch (IOException) { }
        Check(library.Selected?.Id == fresh["id"] && new PaletteLibrary(settings).Selected?.Id == "test-theme-1",
            "Failed apply changed the active selection or overwrote external changes.");
        Check(!session.Dirty && JsonNode.DeepEquals(session.Document, before) && settings.StartupPath(null) == source &&
            File.ReadAllBytes(source).SequenceEqual(bytes), "Copy actions modified the working session or source file.");
    }

    private static void Exercise(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "settings"));
        StartEmpty(settings);
        PaletteLibrary Reload() => new(settings);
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
        fixture["jamDefaultThemes"] = DefaultIds();
        fixture["jamThemeLinks"] = true;
        fixture["jamThemeNames"] = true;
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
