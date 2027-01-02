// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

internal static class SessionTests
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    private static void CompareDrafts(string dir)
    {
        var path = Path.Combine(dir, "paired.json");
        var data = PaletteSamples.Create();
        var themes = data["themes"]!.AsArray();
        themes[0]!["pairedThemeId"] = "sample-2";
        themes[1]!["pairedThemeId"] = "sample-1";
        ThemeFile.Save(path, data, null);
        var session = new CollectionSession();
        session.Open(path);
        var pair = new VariantDrafts();
        var light = pair.Finish(session, 0);
        pair.Reset(session, 0, light);
        Check(pair.CanCompare(light) && pair.OtherIndex == 1 && !pair.OtherPending(session), "No linked reference");
        light["s3"] = "#00";
        var dark = pair.Switch(0, light);
        dark["s3"] = "#6ED9C2";
        Check(pair.OtherPending(session) && pair.Other!["s3"] == "#00", "Incomplete hex was lost");
        var before = session.Document.DeepClone();
        try { pair.ApplyBoth(session, 1, dark); throw new Exception("Invalid draft committed"); }
        catch (InvalidDataException) { }
        Check(!session.Dirty && JsonNode.DeepEquals(before, session.Document), "Half of a pair was applied");
        light = pair.Switch(1, dark);
        light["s3"] = "#2266CC";
        var copy = pair.ThemeCopy(session, 0, light);
        Check(copy.Themes.Count == 2 && copy.Themes[1]!["swatches"]!["s3"]!.ToString() == "#6ED9C2" &&
            !session.Dirty, "Paired export lost unsaved edits or changed the collection");
        pair.ApplyBoth(session, 0, light);
        session.Save(path);
        session.Open(path);
        Check(!light.HasChanges(session, 0) && !dark.HasChanges(session, 1), "Pair did not survive save and reopen");
        light.LinkedId = null;
        Check(!pair.CanCompare(light), "Unlinked draft still comparable");
        session.Themes[1]!.AsObject().Remove("pairedThemeId");
        light = pair.Finish(session, 0);
        pair.Reset(session, 0, light);
        Check(!pair.CanCompare(light) && pair.Other == null, "One-way link offered comparison");
    }

    internal static void Run(string dir, string input)
    {
        CompareDrafts(dir);
        var settings = Path.Combine(dir, "session-profile");
        var recent = new RecentCollection(settings);
        Check(recent.StartupPath(null) == null, "Unexpected remembered collection");
        var session = new CollectionSession(recent);
        Check(session.Themes.Count == 0, "Unexpected built-in themes");
        session.Open(input);
        Check(new RecentCollection(settings).StartupPath(null) == input, "Remembered path lost");
        if (!OperatingSystem.IsWindows())
        {
            var preference = Path.Combine(settings, "last-collection.txt");
            Check(File.GetUnixFileMode(preference) == FileAccessPolicy.PrivateFile, "Preference is not private");
            Check(File.GetUnixFileMode(settings) == (FileAccessPolicy.PrivateFile | UnixFileMode.UserExecute),
                "Settings directory is not private");
            var alias = Path.Combine(dir, "alias");
            Directory.CreateSymbolicLink(alias, dir);
            try { Check(session.IsCurrent(Path.Combine(alias, Path.GetFileName(input))), "Directory alias bypassed protection"); }
            finally { Directory.Delete(alias); }
            File.Delete(preference);
            File.CreateSymbolicLink(preference, input);
            recent.Remember(input);
            Check(recent.Warning != null && new FileInfo(preference).LinkTarget == input, "Preference link replaced");
            File.Delete(preference);
            recent.Remember(input);
        }
        Check(session.IsCurrent(input.ToUpperInvariant()) == OperatingSystem.IsWindows(), "Path case handling");
        var original = new ThemeDraft(session.Themes[0]!.DeepClone().AsObject());
        Check(!original.HasChanges(session, 0) && original.ValidationWarning == null, "Simply editing marked a draft dirty");
        string oldName = original["name"];
        original["name"] = "  ";
        Check(original.HasChanges(session, 0) && original.ValidationWarning != null, "Blank name warning missing");
        original["name"] = oldName;
        original["scrimOpacity"] = "1.1";
        Check(original.ValidationWarning != null, "Invalid dialog dimming warning missing");
        original["scrimOpacity"] = "0.480";
        original["description"] = "";
        Check(!original.HasChanges(session, 0) && original.ValidationWarning == null,
            "Restoring optional defaults counted as a change");
        original["s1"] = "#ZZ";
        Check(original.HasChanges(session, 0) && original.ValidationWarning == original.ColorWarning &&
            original.ValidationWarning != null, "Invalid draft did not trigger a persistent color warning");
        var draft = session.Create(0);
        Check(ThemeFields.Words("onPrimaryAction") == "On primary action" &&
            ThemeFields.Words("scrimOpacity") == "Dialog background dimming" &&
            ThemeFields.Opacity("0.25").GetValue<double>() == 0.25 &&
            ThemeFields.Opacity("1e").GetValue<string>() == "1e", "Editor conversion failed");
        foreach (var (index, key) in ThemeFile.Swatches.Index())
            Check(key == $"s{index + 1}",
                "Color labels must leave the serialized swatch keys intact");
        var sample = new ThemeDraft(draft.DeepClone().AsObject());
        string[] roles = ["primaryText", "appBackground", "primaryAction", "controlBorder", "surface"];
        foreach (var (i, role) in roles.Index()) sample[role] = ThemeFile.Swatches[i];
        foreach (var (i, role) in roles.Index())
        {
            string key = ThemeFile.Swatches[i];
            Check(sample.SwatchName(key) == ThemeFields.Words(role) &&
                sample.SwatchHint(key).Contains($"({role})") && sample.SwatchHint(key).Contains(ThemeFields.Purpose(role)),
                "Swatch heading must describe its role");
        }
        foreach (var role in ThemeFile.Roles)
        {
            Check(ThemeFields.Purpose(role) != ThemeFields.Words(role), $"Missing explanation for {role}");
            sample[role] = "s2";
        }
        Check(sample.SwatchName("s2") == "Primary text" && sample.SwatchHint("s2").Contains("(controlBorder)") &&
            sample.SwatchName("s1") == "Unused 1" && sample.SwatchHint("s1").Contains("No roles"),
            "Shared and unused colors need accurate labels");
        sample["inputText"] = "s1";
        Check(sample.SwatchName("s1") == "Input text", "Fallback must follow the actual role");
        var editor = new ThemeDraft(draft);
        foreach (string role in ThemeFile.Roles)
            Check(editor.RoleHex(role) == draft["swatches"]![editor[role]]!.ToString(), "Preview color mismatch");
        editor["s5"] = "#AA1122";
        editor["s5"] = "#1234";
        editor["surface"] = "s5";
        Check(editor.RoleHex("surface") == "#AA1122" && editor.ColorWarning?.StartsWith("Surface") == true,
            "Reassigned role lost the swatch's last valid color");
        editor.PreviewColor("s5", "#335577");
        Check(editor.RoleHex("surface") == "#335577" && editor["s5"] == "#1234", "Picker changed draft");
        editor.PreviewColor("s5", "#AA1122");
        try { editor.Apply(session, 22); throw new Exception("Incomplete color accepted"); }
        catch (InvalidDataException) { }
        editor["s5"] = "#123456";
        Check(editor.ColorWarning == null && editor["description"] == "" && editor["scrimOpacity"] == "0.48",
            "Incorrect optional field defaults");
        editor["scrimOpacity"] = "1e";
        try { editor.Apply(session, 22); throw new Exception("Incomplete dimming value accepted"); }
        catch (InvalidDataException) { }
        editor["scrimOpacity"] = "0";
        editor["description"] = "  My variation  ";
        Check(!session.Dirty && session.Themes.Count == 22, "Draft leaked");
        string variationId = draft["id"]!.GetValue<string>();
        Check(Guid.TryParse(variationId, out _) && variationId != session.Themes[0]!["id"]!.ToString() &&
            variationId != new CollectionSession().Create(-1)["id"]!.ToString(), "Variation did not get an independent ID");
        draft["id"] = session.Themes[0]!["id"]!.GetValue<string>();
        try { session.Apply(22, draft); throw new Exception("Duplicate ID allowed"); }
        catch (InvalidDataException) { }
        Check(!session.Dirty && session.Themes.Count == 22, "Failed edit leaked");
        draft["id"] = variationId;
        editor.Apply(session, 22);
        var renamed = new ThemeDraft(session.Themes[22]!.DeepClone().AsObject());
        renamed["name"] = "Renamed";
        renamed.Apply(session, 22);
        Check(session.Themes[22]!["id"]!.ToString() == variationId && renamed["description"] == "  My variation  ",
            "Rename lost ID or description");
        var one = Path.Combine(dir, "Selected.json");
        var all = Path.Combine(dir, "All.json");
        session.Export(one, 22, null);
        session.Export(all, null, null);
        StorageTests.CheckCurrentFile(all, session.Document);
        try { session.Export(input, 22, null); throw new Exception("Overwrote active collection"); }
        catch (IOException) { }
        Check(session.Dirty && session.Path == input, "Export switched files");
        session.Remove(22);
        session.Merge(ThemeFile.Read(one, out _), false);
        Check(JsonNode.DeepEquals(session.Document, ThemeFile.Read(all, out _)), "Export/import mismatch");
        session.Save(input);
        session.Open(input);
        Check(session.Themes.Count == 23 && !session.Dirty && session.Themes[22]!["id"]!.ToString() == variationId &&
            session.Themes[22]!["scrimOpacity"]!.GetValue<int>() == 0, "Save/reopen lost ID or zero dimming");
        while (session.Themes.Count > 0) session.Remove(0);
        session.Apply(0, session.Create(-1));
        var other = new CollectionSession();
        other.Apply(0, other.Create(-1));
        session.Merge(other.Document, false);
        Check(session.Themes.Count == 2, "Independently created themes collided");
        File.WriteAllText(input, TestCollection.Create().ToJsonString());
        try { session.Save(input); throw new Exception("External change lost"); }
        catch (IOException) { }
        Check(session.Dirty, "Failed save lost edits");
    }
}
