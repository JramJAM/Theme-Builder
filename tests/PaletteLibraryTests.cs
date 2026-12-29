// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

internal static class PaletteLibraryTests
{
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
            ExercisePairs(dir.FullName);
            Exercise(dir.FullName);
            ExerciseThemeCopies(dir.FullName);
        }
        finally { dir.Delete(true); }
    }

    private static void ExercisePairs(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "pairs"));
        var library = new PaletteLibrary(settings);
        foreach (var pair in library.Themes.Chunk(2))
        {
            var light = pair[0];
            var dark = pair[1];
            Check(light.PairedThemeId == dark.Id && dark.PairedThemeId == light.Id, $"Missing link for {light.Name}.");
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
        library.Select(library.Themes[2].Id);
        library.ToggleAppearance(true, false);
        Check(library.Selected?.Name == "Custom" && library.Themes.Count == 15 &&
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
        foreach (int index in new[] { 1, 0 })
        {
            var path = Path.Combine(directory, $"partner-{index}.json");
            editor.Export(path, index, null);
            Check(library.Import(path).Contains("Added 1 theme"), "Single paired theme import failed.");
        }
        library.Select("sample-1");
        library.ToggleAppearance(false, false);
        Check(library.Selected?.Id == "sample-2", "Imported pair did not match by ID.");
        library.ToggleAppearance(true, true);
        Check(library.Selected == null && library.Mode == AppAppearance.System && settings.PaletteId == null &&
            settings.LoadAppearance() == AppAppearance.System, "Reset followed a link instead of the desktop.");
        editor.Themes[1]!["appearance"] = "light";
        library.Apply(editor.ThemeCopy(1));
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
        var settings = new RecentCollection(Path.Combine(directory, "defaults"));
        var library = new PaletteLibrary(settings);
        string[] names = ["Strawberry", "Apple", "Orange", "Pineapple", "Chocolate", "Vanilla", "Grape", "Sky"];
        Check(library.Warning == null && library.Selected == null && library.Mode == AppAppearance.System &&
            library.Themes.Select(t => t.Name).SequenceEqual(names.SelectMany(n => new[] { n + " Light", n + " Dark" })),
            "Missing or reordered default themes.");
        var editor = new CollectionSession(settings);
        Check(!File.Exists(settings.PalettePath) && editor.Themes.Count == 0 && settings.StartupPath(null) == null,
            "Showing defaults wrote a library or populated the working collection.");
        editor.Open(PaletteLibrary.DefaultPath);
        var export = Path.Combine(directory, "defaults-export.json");
        editor.Export(export, null, null);
        Check(JsonNode.DeepEquals(editor.Document, ThemeFile.Read(export, out _)) &&
            library.Import(export).Contains("Skipped 16"), "Default themes did not round trip with stable IDs.");
        foreach (var theme in library.Themes)
        {
            Check(Guid.TryParse(theme.Id, out _) && theme.Dark == theme.Name.EndsWith(" Dark") &&
                ThemeFile.Swatches.Select(theme.Swatch).Distinct().Count() == 5, $"Invalid default {theme.Name}");
            void Contrast(string fg, string bg, double minimum = 4.5) =>
                Check(EditorLayout.Contrast(theme.Color(fg), theme.Color(bg)) >= minimum,
                    $"{theme.Name} needs more contrast for {fg} on {bg}.");
            Contrast("primaryText", "appBackground", 10);
            Contrast("primaryText", "alternateSurface");
            Contrast("secondaryText", "surface");
            Contrast("secondaryText", "appBackground");
            Contrast("navigationText", "navigationBackground");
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
        Check(library.Selected?.Name == "Clear Sky" && library.Themes.Count == 21 &&
            library.Themes[1].Name == "Midnight" && File.ReadAllBytes(settings.PalettePath).SequenceEqual(bytes),
            "Upgrade changed the user library or replaced a matching theme.");
        var sky = library.Themes.Last().Id;
        library.Select(sky);
        library = new PaletteLibrary(settings);
        Check(library.Selected?.Name == "Sky Dark", "Default selection did not survive restart.");
        library.Remove(sky);
        library = new PaletteLibrary(settings);
        Check(library.Selected == null && library.Themes.Count == 20 && library.Themes.All(t => t.Id != sky) &&
            library.Import(export).Contains("Added 1 theme") && library.Themes.Last().Id == sky,
            "Removed default reappeared or could not be restored.");
    }

    // Exercise the empty library after the user has removed every default.
    private static void StartEmpty(RecentCollection settings) =>
        settings.SavePalettes(new JsonObject { ["themes"] = new JsonArray(), ["jamDefaultThemes"] = true }, null);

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
            { ["themes"] = new JsonArray(expected.DeepClone()), ["jamDefaultThemes"] = true });
        Check(JsonNode.DeepEquals(edited, expected) && draft.HasChanges(session, 1), "Copy changed or committed the draft.");
        try { copy.Export(source, 0, bytes); throw new Exception("Copy overwrote the working file."); }
        catch (IOException) { }

        draft["s3"] = "#ABCDEF";
        copy.Themes[0]!["swatches"]!["s3"] = "#FFFFFF";
        Check(library.Selected?.Swatch("s3") == "#123456", "Applied palette still references editable colors.");
        bool notified = false;
        library.Changed += () => notified = library.Selected?.Swatch("s3") == "#ABCDEF";
        library.Apply(session.ThemeCopy(1, draft));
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

        Check(library.Import(single).Contains("Added 1 theme"), "Single editor export rejected.");
        library.Select("system");
        var result = library.Import(all);
        Check(result.Contains("Added 21") && result.Contains("Skipped 1") &&
            library.Selected is { Id: "System", Name: "Test Theme 1", Description: "Example", ScrimOpacity: 0 } &&
            library.Themes[1].ScrimOpacity == .48, "Mixed import lost selection or replaced an existing ID.");
        Check(library.Import(all).Contains("Skipped 22"), "Repeat import added duplicates.");
        fixture.Remove("author");
        fixture["jamDefaultThemes"] = true;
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
