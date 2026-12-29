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
        try { Exercise(dir.FullName); }
        finally { dir.Delete(true); }
    }

    private static void Exercise(string directory)
    {
        var settings = new RecentCollection(Path.Combine(directory, "settings"));
        PaletteLibrary Reload() => new(settings);
        var library = Reload();
        Check(library.Themes.Count == 0 && library.Warning == null && library.Mode == AppAppearance.System,
            "New palette library should start empty.");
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
