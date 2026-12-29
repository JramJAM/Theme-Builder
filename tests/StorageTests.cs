// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

internal static class StorageTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}.");
    }

    internal static void CheckCurrentFile(string path, JsonNode expected)
    {
        // Inspect the actual JSON before the compatibility reader can normalize it.
        var root = JsonNode.Parse(File.ReadAllBytes(path))!.AsObject();
        Check(root["Source"]?.GetValue<string>() == "https://github.com/JramJAM/Theme-Builder",
            "Saved JSON must identify Theme Builder as its source.");
        root.Remove("Source");
        static bool NoVersions(JsonObject obj) => !obj.ContainsKey("schemaVersion") && !obj.ContainsKey("collectionVersion");
        Check(NoVersions(root) && root["themes"]!.AsArray().All(t => NoVersions(t!.AsObject())),
            "Saved legacy version fields.");
        Check(JsonNode.DeepEquals(root, expected), "Saved themes or metadata changed.");
    }

    private static void CheckLegacyFiles(string directory)
    {
        var path = Path.Combine(directory, "Legacy.json");
        var single = Path.Combine(directory, "Standalone.json");
        var output = Path.Combine(directory, "Converted.json");
        var expected = new CollectionSession();
        expected.Themes.Add(expected.Create(-1));
        expected.Document["author"] = "Example";
        expected.Document["source"] = "case-sensitive extension";
        expected.Themes[0]!["extra"] = new JsonObject { ["schemaVersion"] = 7, ["collectionVersion"] = "keep", ["Source"] = "nested" };
        var legacy = expected.Document.DeepClone().AsObject();
        legacy["Source"] = "Another editor";
        legacy["collectionVersion"] = "2.0.0";
        legacy["schemaVersion"] = 2;
        var theme = legacy["themes"]![0]!.AsObject();
        theme["schemaVersion"] = 2;
        theme["sourceOrder"] = 17;
        theme["description"] = "";
        theme["treatments"] = new JsonObject
        {
            ["hover"] = "underline", ["pressed"] = "inset-outline", ["selected"] = "checkmark",
            ["focus"] = "outline", ["disabled"] = "dashed-border", ["scrimOpacity"] = 0.48
        };
        var original = legacy.ToJsonString();
        File.WriteAllText(path, original);
        File.WriteAllText(single, theme.ToJsonString());

        var session = new CollectionSession();
        session.Open(path);
        Check(!session.Dirty && JsonNode.DeepEquals(session.Document, expected.Document), "Legacy open changed data.");
        session.Export(output, 0, null);
        CheckCurrentFile(output, expected.Document);
        Check(File.ReadAllText(path) == original && !session.Dirty, "Open or export rewrote a legacy collection.");
        session.Save(path);
        CheckCurrentFile(path, expected.Document);
        ThemeFile.Save(output, legacy, File.ReadAllBytes(output));
        CheckCurrentFile(output, expected.Document);
        Check(legacy.ToJsonString() == original, "Save mutated the source document.");

        File.WriteAllText(path, original);
        var imported = new CollectionSession();
        imported.ApplyImport(imported.PlanImport([path]), false);
        Check(JsonNode.DeepEquals(imported.Document, expected.Document), "Legacy collection import failed.");
        imported.Remove(0);
        imported.ApplyImport(imported.PlanImport([single]), false);
        Check(JsonNode.DeepEquals(imported.Document, expected.Document), "Legacy single import failed.");
        Check(File.ReadAllText(path) == original && File.ReadAllText(single) == theme.ToJsonString(),
            "Import rewrote a legacy file.");

        foreach (var invalid in new JsonNode?[] { 1, 3, "2", null })
        {
            legacy["schemaVersion"] = invalid;
            File.WriteAllText(path, legacy.ToJsonString());
            Reject<InvalidDataException>(() => session.Open(path));
            Reject<InvalidDataException>(() => ThemeFile.Serialize(legacy));
            legacy.Remove("schemaVersion");
            theme["schemaVersion"] = invalid;
            File.WriteAllText(single, theme.ToJsonString());
            Reject<InvalidDataException>(() => session.PlanImport([single]));
            Reject<InvalidDataException>(() => ThemeFile.Serialize(legacy));
            theme["schemaVersion"] = 2;
        }
    }

    private static void CheckOptionalFields(string directory)
    {
        var path = Path.Combine(directory, "Older versionless collection.json");
        var output = Path.Combine(directory, "Simplified.json");
        var expected = new CollectionSession();
        const string precise = "0.480000000000000000123456";
        for (int i = 0; i < 4; i++) expected.Themes.Add(expected.Create(-1));
        var items = expected.Themes;
        items[0]!["description"] = "  Written text\nSecond line  ";
        items[0]!["scrimOpacity"] = JsonNode.Parse(precise);
        items[0]!["treatments"] = JsonNode.Parse("""{"extension":{"hover":true,"sourceOrder":9,"scrimOpacity":"keep"}}""");
        items[1]!["scrimOpacity"] = 0;
        items[2]!["scrimOpacity"] = 1;

        var legacy = expected.Document.DeepClone().AsObject();
        var themes = legacy["themes"]!.AsArray();
        themes[0]!["sourceOrder"] = 99;
        themes[1]!["sourceOrder"] = 1;
        themes[0]!.AsObject().Remove("scrimOpacity");
        themes[0]!["treatments"]!["scrimOpacity"] = JsonNode.Parse(precise);
        themes[0]!["treatments"]!["selected"] = "checkmark";
        themes[1]!["treatments"] = new JsonObject { ["scrimOpacity"] = 0.75 };
        themes[2]!["treatments"] = new JsonObject();
        themes[3]!["scrimOpacity"] = 0.48;
        themes[3]!["description"] = "";
        var original = legacy.ToJsonString();
        File.WriteAllText(path, original);
        var session = new CollectionSession();
        session.Open(path);
        Check(JsonNode.DeepEquals(session.Document, expected.Document), "Order, dimming or metadata changed on open.");
        session.Export(output, null, null);
        CheckCurrentFile(output, expected.Document);
        Check(File.ReadAllText(output).Contains(precise), "Lost dimming precision.");
        var edit = new ThemeDraft(session.Themes[0]!.DeepClone().AsObject());
        edit["description"] = "";
        edit["scrimOpacity"] = "0.480";
        edit.Apply(session, 0);
        items[0]!.AsObject().Remove("description");
        items[0]!.AsObject().Remove("scrimOpacity");
        session.Save(output, File.ReadAllBytes(output));
        CheckCurrentFile(output, expected.Document);
        Check(File.ReadAllText(path) == original, "Save As changed the input file.");
    }

    public static void Run()
    {
        var dir = Directory.CreateTempSubdirectory("JAMThemeBuilder-");
        try
        {
            var starter = TestCollection.Create();
            var themes = starter["themes"]!.AsArray();
            Check(themes.Count == 22 && ThemeFile.Roles.Count == 40, "Unexpected test collection.");
            var first = themes[0]!.AsObject();
            starter["future"] = new JsonObject { ["edition"] = 8 };
            first["extra"] = new JsonArray(1, "Café");
            first["treatments"] = new JsonObject { ["extra"] = true };

            var path = Path.Combine(dir.FullName, "My café.json");
            var saved = ThemeFile.Save(path, starter, null);
            CheckCurrentFile(path, starter);
            var opened = ThemeFile.Read(path, out var original);
            Check(JsonNode.DeepEquals(starter, opened) && saved.SequenceEqual(original), "Lost metadata.");
            Reject<IOException>(() => ThemeFile.Save(path, starter, null));
            first["swatches"]!["s2"] = "#00ffBB";
            first["roles"]!["primaryText"] = "s2";
            first["scrimOpacity"] = 0;
            saved = ThemeFile.Save(path, starter, original);
            Check(JsonNode.DeepEquals(starter, ThemeFile.Read(path, out _)), "Edits lost.");
            Reject<IOException>(() => ThemeFile.Save(path, opened, original));
            if (OperatingSystem.IsWindows())
            {
                using (File.OpenRead(path))
                    Reject<IOException>(() => ThemeFile.Save(path, opened, saved));
            }
            else
            {
                // Unix allows replacement while readers hold the old inode.
                using var reader = File.OpenRead(path);
                var next = ThemeFile.Save(path, opened, saved);
                var bytes = new byte[saved.Length];
                reader.ReadExactly(bytes);
                Check(bytes.SequenceEqual(saved), "Replacement changed an open reader.");
                saved = ThemeFile.Save(path, starter, next);
                Check(File.GetUnixFileMode(path) == FileAccessPolicy.PrivateFile, "Collection is not private.");
                File.SetUnixFileMode(path, UnixFileMode.UserRead);
                try { Reject<UnauthorizedAccessException>(() => ThemeFile.Save(path, opened, saved)); }
                finally { File.SetUnixFileMode(path, FileAccessPolicy.PrivateFile); }
                var link = Path.Combine(dir.FullName, "Linked.json");
                File.CreateSymbolicLink(link, path);
                Reject<IOException>(() => ThemeFile.Save(link, opened, saved));
                Reject<IOException>(() => ThemeFile.Read(link, out _));
                Check(new FileInfo(link).LinkTarget == path, "A save replaced a symbolic link.");
                File.Delete(link);
            }

            void Invalid(Action<JsonObject> change)
            {
                var copy = starter.DeepClone().AsObject();
                change(copy["themes"]![0]!.AsObject());
                Reject<InvalidDataException>(() => ThemeFile.Save(path, copy, saved));
            }
            Invalid(t => t["swatches"]!["s1"] = "#ZZ0000");
            Invalid(t => t["roles"]!["surface"] = "s6");
            Invalid(t => t["roles"]!.AsObject().Remove("informationForeground"));
            Invalid(t => t["treatments"]!["scrimOpacity"] = 1.01);
            Invalid(t => t["treatments"]!["hover"] = false);
            Invalid(t => t["treatments"] = null);
            Invalid(t => t["description"] = 2);
            Invalid(t => t["description"] = null);
            Invalid(t => t["pairedThemeId"] = 42);
            Invalid(t => t["pairedThemeId"] = "");
            Invalid(t => t["pairedThemeId"] = " partner ");
            Invalid(t => t["scrimOpacity"] = null);
            Invalid(t => t["scrimOpacity"] = "0.48");
            Invalid(t => t["scrimOpacity"] = -0.01);
            Invalid(t => t["scrimOpacity"] = 1.01);
            Invalid(t => t["scrimOpacity"] = JsonNode.Parse("1.00000000000000001"));
            Invalid(t => t["scrimOpacity"] = JsonNode.Parse("-1e-400"));
            foreach (string valid in new[] { "0.99999999999999999999", "1.0", "10e-1", "1e-400", "-0" })
            {
                var copy = starter.DeepClone().AsObject();
                copy["themes"]![0]!["scrimOpacity"] = JsonNode.Parse(valid);
                ThemeFile.Validate(copy);
            }
            Invalid(t => t["appearance"] = "invalid");
            Invalid(t => t["sourceOrder"] = 0);
            Invalid(t => t["name"] = "  ");
            Invalid(t => t["schemaVersion"] = 3);
            Invalid(t => t["id"] = themes[1]!["id"]!.GetValue<string>().ToUpperInvariant());
            Check(File.ReadAllBytes(path).SequenceEqual(saved), "Failed save damaged existing data.");
            Check(dir.GetFiles().Length == 1, "Temporary files left behind.");

            var input = Path.Combine(dir.FullName, "Import.json");
            File.WriteAllText(input, "{");
            Reject<InvalidDataException>(() => ThemeFile.Read(input, out _));
            File.WriteAllText(input, starter.ToJsonString().Insert(1, "\"note\":\"\\uD800\","));
            Reject<InvalidDataException>(() => ThemeFile.Read(input, out _));
            File.WriteAllText(input, starter.ToJsonString().Insert(1, "\"themes\":[],"));
            Reject<InvalidDataException>(() => ThemeFile.Read(input, out _));
            File.WriteAllText(input, first.ToJsonString(), Encoding.UTF8);
            Reject<InvalidDataException>(() => ThemeFile.Read(input, out _));
            var single = ThemeFile.Read(input, out _, allowSingle: true);
            Check(JsonNode.DeepEquals(first, single["themes"]![0]), "Single import changed data.");
            var onePath = Path.Combine(dir.FullName, "One.json");
            ThemeFile.Save(onePath, single, null);
            Check(JsonNode.DeepEquals(ThemeFile.Read(onePath, out _), single), "Single export changed data.");
            single["Source"] = "Other editor";
            var skipped = ThemeFile.Merge(opened, single, false);
            Check(JsonNode.DeepEquals(skipped, opened), "Skipped conflict changed data.");
            var replaced = ThemeFile.Merge(opened, single, true);
            Check(JsonNode.DeepEquals(replaced, starter), "Replace failed.");
            single["themes"]![0]!["id"] = "new-id";
            single["author"] = "Example";
            var added = ThemeFile.Merge(replaced, single, false);
            Check(added["themes"]!.AsArray().Count == 23 && added["author"]!.ToString() == "Example",
                "New theme or metadata lost.");
            single["future"] = "conflict";
            Reject<InvalidDataException>(() => ThemeFile.Merge(replaced, single, true));
            Check(JsonNode.DeepEquals(replaced, starter), "Merge mutated input.");

            themes.Clear();
            ThemeFile.Save(path, starter, saved);
            Check(JsonNode.DeepEquals(starter, ThemeFile.Read(path, out _)), "Empty collection failed.");
            CheckCurrentFile(path, starter);
            CheckLegacyFiles(dir.FullName);
            CheckOptionalFields(dir.FullName);
        }
        finally
        {
            dir.Delete(recursive: true);
            Check(!Directory.Exists(dir.FullName), "Test directory remains.");
        }
    }
}
