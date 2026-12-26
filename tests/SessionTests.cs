// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

internal static class SessionTests
{
    private static void Check(bool value, string message)
    {
        if (!value) throw new Exception(message);
    }

    internal static void Run(string dir, string input)
    {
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
        var draft = session.Create(0);
        Check(ThemeFields.Words("onPrimaryAction") == "On primary action" &&
            ThemeFields.SourceOrder("5").GetValue<int>() == 5 &&
            ThemeFields.SourceOrder("").GetValue<string>() == "" &&
            ThemeFields.Opacity("0.25").GetValue<double>() == 0.25 &&
            ThemeFields.Opacity("1e").GetValue<string>() == "1e", "Editor conversion failed");
        var editor = new ThemeDraft(session, draft);
        foreach (string role in ThemeFile.Roles)
            Check(editor.RoleHex(role) == draft["swatches"]![editor[role]]!.ToString(), "Preview color mismatch");
        editor["s5"] = "#AA1122";
        editor["s5"] = "#1234";
        editor["surface"] = "s5";
        Check(editor.RoleHex("surface") == "#AA1122" && editor.ColorWarning?.Contains("s5") == true,
            "Reassigned role lost the swatch's last valid color");
        editor.PreviewColor("s5", "#335577");
        Check(editor.RoleHex("surface") == "#335577" && editor["s5"] == "#1234", "Picker changed draft");
        editor.PreviewColor("s5", "#AA1122");
        try { editor.Apply(session, 22); throw new Exception("Incomplete color accepted"); }
        catch (InvalidDataException) { }
        editor["s5"] = "#123456";
        editor["hover"] = "none";
        editor["pressed"] = "none";
        Check(editor.ColorWarning == null && !editor.UnderlineHover && !editor.OutlinePressed,
            "Preview ignored corrected color or treatments");
        Check(!session.Dirty && session.Themes.Count == 22, "Draft leaked");
        draft["id"] = session.Themes[0]!["id"]!.GetValue<string>();
        try { session.Apply(22, draft, "3"); throw new Exception("Duplicate ID allowed"); }
        catch (InvalidDataException) { }
        Check(!session.Dirty && session.Themes.Count == 22, "Failed edit leaked");
        draft["id"] = "sample";
        editor["collectionVersion"] = "2.0.1";
        editor.Apply(session, 22);
        var one = Path.Combine(dir, "Selected.json");
        var all = Path.Combine(dir, "All.json");
        session.Export(one, 22, null);
        session.Export(all, null, null);
        try { session.Export(input, 22, null); throw new Exception("Overwrote active collection"); }
        catch (IOException) { }
        Check(session.Dirty && session.Path == input, "Export switched files");
        session.Remove(22);
        session.Merge(ThemeFile.Read(one, out _), false);
        Check(JsonNode.DeepEquals(session.Document, ThemeFile.Read(all, out _)), "Export/import mismatch");
        session.Save(input);
        session.Open(input);
        Check(session.Themes.Count == 23 && !session.Dirty, "Save/reopen failed");
        while (session.Themes.Count > 0) session.Remove(0);
        session.Apply(0, session.Create(-1), "2.0.0");
        Check(session.Themes.Count == 1, "Create in empty collection failed");
        File.WriteAllText(input, TestCollection.Create().ToJsonString());
        try { session.Save(input); throw new Exception("External change lost"); }
        catch (IOException) { }
        Check(session.Dirty, "Failed save lost edits");
    }
}
