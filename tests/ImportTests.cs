// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace JAMThemeBuilder;

internal static class ImportTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    internal static void Run(string directory)
    {
        static JsonObject Theme(string id, string name)
        {
            var theme = new CollectionSession().Create(-1);
            theme["id"] = id;
            theme["name"] = name;
            theme["extra"] = name;
            return theme;
        }

        string Collection(string file, string author, params JsonObject[] themes)
        {
            string path = Path.Combine(directory, file);
            ThemeFile.Save(path, new JsonObject
            {
                ["author"] = author, ["themes"] = new JsonArray(themes)
            }, null);
            return path;
        }

        var working = Collection("working-import.json", "Example", Theme("original", "Original"));
        var raw = Path.Combine(directory, "raw-import.json");
        File.WriteAllText(raw, Theme("added", "First").ToJsonString());
        var batch = Collection("batch.json", "Example", Theme("z", "Z"), Theme("ADDED", "Middle"),
            Theme("ORIGINAL", "Updated"), Theme("a", "A"));
        var last = Collection("last.json", "Example", Theme("added", "Last"));
        var session = new CollectionSession();
        foreach (bool replace in new[] { false, true })
        {
            session.Open(working);
            var plan = session.PlanImport([raw, batch, last]);
            Check(plan.Added == 3 && plan.Conflicts.SequenceEqual(new[] { "ADDED", "ORIGINAL" }),
                "Incorrect import preview");
            Check(!session.Dirty && session.Themes.Count == 1, "Preview changed session");
            session.ApplyImport(plan, replace);
            Check(session.Dirty && session.Path == working && session.Document["author"]!.ToString() == "Example",
                "Import switched files or lost collection metadata");
            Check(session.Themes.Select(t => t!["id"]!.ToString()).SequenceEqual(new[] { "original", "added", "z", "a" }),
                "Conflict resolution changed ID spelling or array order");
            Check(session.Themes.Select(t => t!["name"]!.ToString()).SequenceEqual(new[]
                { replace ? "Updated" : "Original", replace ? "Last" : "First", "Z", "A" }),
                "Incorrect import order or conflict resolution");
            Check(session.Themes[1]!["extra"]!.ToString() == (replace ? "Last" : "First"), "Lost metadata");
        }

        var before = session.Document.DeepClone();
        var good = Collection("new.json", "Example", Theme("pending", "Pending"));
        var bad = Path.Combine(directory, "bad-import.json");
        File.WriteAllText(bad, "{");
        var conflict = Collection("conflict-import.json", "Other", Theme("other", "Other"));
        foreach (string path in new[] { bad, conflict, Path.Combine(directory, "missing-import.json") })
        {
            try { session.PlanImport([good, path]); throw new Exception("Accepted bad batch"); }
            catch (InvalidDataException ex) when (ex.Message.Contains(Path.GetFileName(path))) { }
        }
        try { session.PlanImport([good], new CancellationToken(true)); throw new Exception("Ignored cancellation"); }
        catch (OperationCanceledException) { }
        Check(session.Dirty && JsonNode.DeepEquals(session.Document, before), "Failed batch changed unsaved edits");

        var stale = session.PlanImport([good]);
        session.Remove(0);
        try { session.ApplyImport(stale, false); throw new Exception("Applied stale preview"); }
        catch (InvalidDataException) { }
        Check(session.Themes.Count == 3, "Stale preview lost an intervening edit");
    }
}
