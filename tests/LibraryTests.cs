using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace ThemesBuilder;

internal static class LibraryTests
{
    internal static string CopyThemes(string root)
    {
        string target = Directory.CreateDirectory(Path.Combine(root, "themes")).FullName;
        foreach (string source in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "themes"), "*.json"))
            File.Copy(source, Path.Combine(target, Path.GetFileName(source)));
        return target;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Blocked(Action operation)
    {
        try { operation(); }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
            or InvalidOperationException) { return; }
        throw new Exception("Unsafe operation was allowed.");
    }

    public static void Run()
    {
        var root = Directory.CreateTempSubdirectory("Theme library é ");
        try
        {
            RoundTrip(root.FullName, CopyThemes(root.FullName));
            EmptyLibrary(root.FullName);
            ConflictTests(CopyThemes(Path.Combine(root.FullName, "conflicts")));
            InvalidFiles(CopyThemes(Path.Combine(root.FullName, "invalid")));
        }
        finally { root.Delete(recursive: true); }
        Check(!Directory.Exists(root.FullName), "Library test directory remains.");
    }

    private static void EmptyLibrary(string root)
    {
        var session = new CollectionSession();
        string missing = Path.Combine(root, "missing");
        session.Open(missing);
        Check(!Directory.Exists(missing) && session.Themes.Count == 0, "Startup recreated missing themes.");
        var blank = session.Create(-1);
        blank["id"] = "../unsafe:id";
        session.Apply(0, blank, "2.0.0");
        session.Save();
        Check(Directory.GetFiles(missing, "*.json").Length == 1, "New file not confined to library.");
        session.Remove(0);
        session.Save();
        session.Open(missing);
        Check(!Directory.EnumerateFileSystemEntries(missing).Any(), "Empty library was repopulated.");
        var empty = Path.Combine(root, "empty.json");
        session.Export(empty, null, null);
        Check(ThemeFile.Read(empty, out _)["themes"]!.AsArray().Count == 0, "Empty export failed.");
        var work = Directory.CreateDirectory(Path.Combine(missing, ".themes-save-interrupted"));
        session.Open(missing);
        Check(!session.CanEdit && session.Issues.Count > 0, "Interrupted save ignored.");
        work.Delete();
    }

    private static void RoundTrip(string root, string folder)
    {
        var session = new CollectionSession();
        Check(session.Themes.Count == 0, "New session has embedded themes.");
        var notes = Path.Combine(folder, "notes.txt");
        File.WriteAllText(notes, "Keep me");
        var untouched = Path.Combine(folder, "graphite-blush.json");
        var bytes = File.ReadAllBytes(untouched);
        session.Open(folder);
        Check(session.Issues.Count == 0 && session.Themes.Count == 22, "Missing supplied themes.");
        var combined = Path.Combine(root, "combined.json");
        session.Export(combined, null, null);
        var export = ThemeFile.Read(combined, out _);
        Check(export["collectionVersion"]!.ToString() == "2.0.0" && JsonNode.DeepEquals(export, session.Document),
            "Incompatible combined export.");
        var supplied = Directory.GetFiles(folder, "*.json")
            .Select(path => JsonNode.Parse(File.ReadAllBytes(path))!)
            .OrderBy(t => t["sourceOrder"]!.GetValue<int>()).ToArray();
        for (int i = 0; i < 22; i++)
            Check(JsonNode.DeepEquals(supplied[i], export["themes"]![i]), $"Theme {i + 1} lost or reordered.");

        var edit = session.Themes[0]!.DeepClone().AsObject();
        edit["id"] = "GRAPHITE-BLUSH";
        Blocked(() => session.Apply(0, edit, "2.0.1"));
        Check(!session.Dirty && JsonNode.DeepEquals(session.Document, export), "Rejected edit leaked.");
        edit["id"] = "renamed";
        edit["extra"] = new JsonObject { ["example"] = "Café" };
        session.Apply(0, edit, "2.0.1");
        var single = Path.Combine(root, "one.json");
        Blocked(() => session.Export(Path.Combine(folder, "all.json"), null, null));
        Blocked(() => session.Export(untouched, 0, bytes));
        session.Export(single, 0, null);
        var standalone = Path.Combine(root, "individual.json");
        session.Export(standalone, 0, null, standalone: true);
        Check(JsonNode.DeepEquals(ThemeFile.ReadObject(standalone, out _), edit), "Standalone export lost edits.");
        var one = ThemeFile.Read(single, out _);
        Check(one["themes"]!.AsArray().Count == 1 && JsonNode.DeepEquals(one["themes"]![0], edit)
            && session.Dirty && session.Path == folder, "Single export changed the session or lost edits.");
        session.Save();
        Check(File.ReadAllBytes(untouched).SequenceEqual(bytes), "Save rewrote unrelated theme.");
        Check(Directory.GetFiles(folder, "*.json").Length == 22, "ID change duplicated the theme.");
        session.Open(folder);
        Check(!session.Dirty && session.Issues.Count == 0 && JsonNode.DeepEquals(session.Themes[0], edit)
            && session.Document["collectionVersion"]!.ToString() == "2.0.1", "Edit did not persist.");

        while (session.Themes.Count > 0) session.Remove(0);
        session.Save();
        Check(Directory.GetFiles(folder, "*.json").Length == 0 && File.ReadAllText(notes) == "Keep me",
            "Removing all themes left old JSON or deleted unrelated content.");
        session.Open(folder);
        Check(session.Themes.Count == 0 && session.Issues.Count == 0, "Deleted themes returned.");
        session.Apply(0, session.Create(-1), "2.0.0");
        session.Save();
        var newFile = Directory.GetFiles(folder, "*.json").Single();
        Check(JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllBytes(newFile)), session.Themes[0]),
            "Created file is not a standalone theme.");
        session.Open(folder);
        Check(session.Themes.Count == 1, "New theme did not load.");
        session.Remove(0);
        export["custom"] = new JsonArray("example", 123);
        session.Merge(export, false);
        session.Save();
        session.Open(folder);
        var restored = Path.Combine(root, "restored.json");
        session.Export(restored, null, null);
        Check(JsonNode.DeepEquals(ThemeFile.Read(restored, out _), export), "Collection import lost metadata.");
    }

    private static void ConflictTests(string folder)
    {
        var session = new CollectionSession();
        session.Open(folder);
        string first = Path.Combine(folder, "concrete-sage.json");
        string second = Path.Combine(folder, "graphite-blush.json");
        var firstBytes = File.ReadAllBytes(first);
        var secondBytes = File.ReadAllBytes(second);
        for (int i = 0; i < 2; i++)
        {
            var edit = session.Themes[i]!.DeepClone().AsObject();
            edit["name"] = $"Changed {i}";
            session.Apply(i, edit, "2.0.0");
        }
        void RejectSave()
        {
            Blocked(() => session.Save());
            Check(session.Dirty && File.ReadAllBytes(first).SequenceEqual(firstBytes), "Partial save or lost edits.");
        }
        using (File.OpenRead(second)) RejectSave();
        Check(File.ReadAllBytes(second).SequenceEqual(secondBytes), "Locked theme changed.");

        string added = Path.Combine(folder, "external.json");
        File.WriteAllText(added, session.Create(0).ToJsonString());
        RejectSave();
        Check(File.Exists(added), "External addition lost.");
        File.Delete(added);
        File.AppendAllText(second, " ");
        var changed = File.ReadAllBytes(second);
        RejectSave();
        Check(File.ReadAllBytes(second).SequenceEqual(changed), "External edit overwritten.");
        File.Delete(second);
        RejectSave();
        Check(!File.Exists(second), "External deletion undone.");
    }

    private static void InvalidFiles(string folder)
    {
        var broken = Path.Combine(folder, "broken.json");
        File.WriteAllText(broken, "{");
        var duplicate = Path.Combine(folder, "duplicate.json");
        var copy = JsonNode.Parse(File.ReadAllBytes(Path.Combine(folder, "concrete-sage.json")))!;
        copy["id"] = "CONCRETE-SAGE";
        File.WriteAllText(duplicate, copy.ToJsonString());
        var session = new CollectionSession();
        session.Open(folder);
        Check(session.Issues.Count >= 2 && session.Themes.Count == 21 &&
            !session.Themes.Any(t => string.Equals(t!["id"]!.ToString(), "concrete-sage", StringComparison.OrdinalIgnoreCase)),
            "Malformed or duplicate files silently accepted.");
        Blocked(() => { session.Remove(0); session.Save(); });
        Check(File.ReadAllText(broken) == "{" && File.ReadAllText(duplicate) == copy.ToJsonString()
            && Directory.GetFiles(folder, "*.json").Length == 24, "Damaged library was modified.");
        File.Delete(broken);
        File.Delete(duplicate);
        session.Open(folder);
        Check(session.Issues.Count == 0 && session.Themes.Count == 22, "Reload did not recover.");
    }
}
