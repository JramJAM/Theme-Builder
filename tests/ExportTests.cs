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
    internal static void Run(string directory)
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        directory = Directory.CreateDirectory(Path.Combine(directory, "Batch")).FullName;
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
