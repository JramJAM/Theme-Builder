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
            first["treatments"]!["extra"] = true;

            var path = Path.Combine(dir.FullName, "My café.json");
            var saved = ThemeFile.Save(path, starter, null);
            var opened = ThemeFile.Read(path, out var original);
            Check(JsonNode.DeepEquals(starter, opened) && saved.SequenceEqual(original), "Lost metadata.");
            Reject<IOException>(() => ThemeFile.Save(path, starter, null));
            first["swatches"]!["s2"] = "#00ffBB";
            first["roles"]!["primaryText"] = "s2";
            first["treatments"]!["scrimOpacity"] = 0;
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
            File.WriteAllText(input, starter.ToJsonString().Insert(1, "\"schemaVersion\":2,"));
            Reject<InvalidDataException>(() => ThemeFile.Read(input, out _));
            File.WriteAllText(input, first.ToJsonString(), Encoding.UTF8);
            Reject<InvalidDataException>(() => ThemeFile.Read(input, out _));
            var single = ThemeFile.Read(input, out _, allowSingle: true);
            Check(JsonNode.DeepEquals(first, single["themes"]![0]), "Single import changed data.");
            var onePath = Path.Combine(dir.FullName, "One.json");
            ThemeFile.Save(onePath, single, null);
            Check(JsonNode.DeepEquals(ThemeFile.Read(onePath, out _), single), "Single export changed data.");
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
        }
        finally
        {
            dir.Delete(recursive: true);
            Check(!Directory.Exists(dir.FullName), "Test directory remains.");
        }
    }
}
