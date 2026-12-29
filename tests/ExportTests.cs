// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace JAMThemeBuilder;

internal static class ExportTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void ExercisePairs(string directory)
    {
        var source = new CollectionSession();
        source.Merge(PaletteSamples.Create(), false);
        var before = source.Document.DeepClone();
        var draft = new ThemeDraft(source.Themes[5]!.DeepClone().AsObject())
            { LinkedId = "sample-1", ["name"] = "Dusk", ["s3"] = "#123456" };
        var copy = source.ExportCopy(5, draft);
        Check(source.CanExportPair(5, draft) && copy.Themes.Count == 2 &&
            copy.Themes[0]!["name"]!.ToString() == "Dusk" && copy.Themes[1]!["pairedThemeId"]!.ToString() == "sample-6",
            "A pending link did not produce an active-first, reciprocal copy.");
        var file = Path.Combine(directory, "Dusk.json");
        copy.Export(file, 0, null);
        var restored = new CollectionSession();
        restored.Open(file);
        Check(restored.CanExportPair(0) && restored.CanExportPair(1) &&
            JsonNode.DeepEquals(restored.Themes[0], copy.Themes[1]) &&
            JsonNode.DeepEquals(restored.Themes[1], draft.Snapshot()) && JsonNode.DeepEquals(before, source.Document),
            "Dark draft export lost edits, changed the source, or failed to reopen light first.");

        draft.Apply(source, 5);
        draft.LinkedId = null;
        Check(!source.CanExportPair(5, draft) && source.ExportCopy(5, draft).Themes.Count == 1,
            "A pending unlink still exported the partner.");
        var folder = Directory.CreateDirectory(Path.Combine(directory, "Pairs")).FullName;
        ThemeExports.ExportMany(source, folder, [5, 2, 0]);
        Check(Directory.GetFiles(folder).Length == 2 && File.Exists(Path.Combine(folder, "Orchard.json")) &&
            JsonNode.DeepEquals(ThemeFile.Read(Path.Combine(folder, "Dusk.json"), out _), restored.Document),
            "Mixed export lost the active name, repeated a pair, or omitted a single theme.");

        source.Themes[5]!["name"] = "Clear Sky";
        var pair = source.ExportCopy(5);
        string existing = Path.Combine(folder, "Clear Sky Light.json");
        File.WriteAllText(existing, "Keep");
        try { ThemeExports.ExportSeparate(pair, folder); throw new Exception("Separate export ignored a collision."); }
        catch (IOException) { }
        Check(Directory.GetFiles(folder).Length == 3 && File.ReadAllText(existing) == "Keep",
            "Separate export overwrote a file or published a partial pair.");
        File.Delete(existing);
        ThemeExports.ExportSeparate(pair, folder);
        foreach (var item in pair.Themes)
        {
            string path = Path.Combine(folder, $"Clear Sky {ThemeFields.Mode(item!)}.json");
            Check(JsonNode.DeepEquals(ThemeFile.Read(path, out _)["themes"], new JsonArray(item!.DeepClone())),
                "Separate export lost a link or included the partner.");
        }

        source.Themes[0]!.AsObject().Remove("pairedThemeId");
        var renamed = new ThemeDraft(source.Themes[5]!.DeepClone().AsObject()) { ["name"] = "Evening" };
        Check(!source.CanExportPair(5) && !source.CanExportPair(5, renamed) && source.ExportCopy(5).Themes.Count == 1 &&
            ThemeExports.DefaultFileName(source, 5, source.Themes) == "Clear Sky Dark.json",
            "A one-way link grouped unrelated variants.");
    }

    internal static void Run(string directory)
    {
        directory = Directory.CreateDirectory(Path.Combine(directory, "Batch")).FullName;
        ExercisePairs(directory);
        var session = new CollectionSession();
        var input = Path.Combine(directory, "Example.json");
        ThemeFile.Save(input, TestCollection.Create(), null);
        session.Open(input);
        var copies = Directory.CreateDirectory(Path.Combine(directory, "All")).FullName;
        var indices = Enumerable.Range(0, session.Themes.Count).ToArray();
        ThemeExports.ExportMany(session, copies, indices);
        var paths = session.Themes.Select(t => Path.Combine(copies, t!["name"] + ".json")).ToArray();
        var restored = new CollectionSession();
        restored.ApplyImport(restored.PlanImport(paths), false);
        Check(paths.Length == 22 && Directory.GetFiles(copies).Length == 22 &&
            JsonNode.DeepEquals(restored.Document, session.Document), "Full set of individual exports did not round trip.");

        directory = Directory.CreateDirectory(Path.Combine(directory, "Conflicts")).FullName;
        session.Document["custom"] = new JsonArray(3, "Café");
        session.Themes[0]!["extra"] = true;
        session.Themes[0]!["name"] = "Sample Theme";
        string working = Path.Combine(directory, "Working.json");
        session.Save(working);
        byte[] original = File.ReadAllBytes(working);
        session.Remove(session.Themes.Count - 1);
        var second = session.Themes[1]!;
        string existing = Path.Combine(directory, "Taken.json");
        File.WriteAllText(existing, "Keep this file");

        void Reject(string name, int entries = 2)
        {
            second["name"] = name;
            try { ThemeExports.ExportMany(session, directory, [0, 1]); }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                Check(Directory.GetFileSystemEntries(directory).Length == entries, "Partial or temporary files left behind.");
                Check(File.ReadAllText(existing) == "Keep this file", "Existing file overwritten.");
                return;
            }
            throw new Exception("Unsafe export accepted.");
        }

        foreach (string name in new[] { "Sample Theme", "Été 2.0", "COM10", "Sky.json", new string('a', 250) })
            Check(ThemeExports.DefaultFileName(name) == name + ".json", "Valid name changed.");
        foreach (string name in new[] { " ", @"..\Escape", "x/y", "A:B", "x?", "nul", "CON.txt",
            "cOm1", "LPT²", "PRN .txt", new string('a', 251) })
        {
            Check(ThemeExports.DefaultFileName(name) == "theme.json", "Unsafe default name.");
            Reject(name);
        }
        if (!OperatingSystem.IsWindows()) Reject(new string('é', 126));
        Reject("SAMPLE THEME");
        Reject("Working");
        Reject("Taken");
        string blocked = Directory.CreateDirectory(Path.Combine(directory, "Blocked.json")).FullName;
        Reject("Blocked", 3);
        Directory.Delete(blocked);
        var swatches = second["swatches"]!;
        string color = swatches["s1"]!.GetValue<string>();
        swatches["s1"] = "invalid";
        Reject("Été 2.0");
        swatches["s1"] = color;

        try
        {
            ThemeExports.ExportMany(session, directory, [0, 1], new CancellationToken(canceled: true));
            throw new Exception("Cancelled export did not stop.");
        }
        catch (OperationCanceledException)
        {
            Check(Directory.GetFileSystemEntries(directory).Length == 2, "Cancelled export left files.");
        }

        foreach (int? selection in new int?[] { null, 0 })
        {
            try
            {
                session.Export(existing, selection, File.ReadAllBytes(existing), new CancellationToken(canceled: true));
                throw new Exception("Cancelled copy did not stop.");
            }
            catch (OperationCanceledException)
            {
                Check(File.ReadAllText(existing) == "Keep this file", "Cancelled copy overwrote its destination.");
            }
        }

        var snapshot = session.Document.DeepClone();
        ThemeExports.ExportMany(session, directory, [1, 0]);
        foreach (int index in new[] { 0, 1 })
        {
            string filename = index == 0 ? "Sample Theme.json" : "Été 2.0.json";
            var expected = snapshot.DeepClone();
            expected["themes"] = new JsonArray(session.Themes[index]!.DeepClone());
            StorageTests.CheckCurrentFile(Path.Combine(directory, filename), expected);
        }
        Check(Directory.GetFileSystemEntries(directory).Length == 4, "Unexpected export files.");
        Check(session.Path == working && session.Dirty && JsonNode.DeepEquals(snapshot, session.Document),
            "Export changed the working session.");
        Check(File.ReadAllBytes(working).SequenceEqual(original), "Working collection overwritten.");
    }
}
