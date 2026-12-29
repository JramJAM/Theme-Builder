// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;

namespace JAMThemeBuilder;

internal static class WindowSettingsTests
{
    internal static void Run()
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
        var roles = EditorLayout.Columns.SelectMany(column => column).SelectMany(group => group.Roles);
        Check(roles.Order().SequenceEqual(ThemeFile.Roles.Order()), "Missing or duplicate role in editor");
        Check(EditorLayout.Contrast("#000000", "#FFFFFF") == 21 &&
            EditorLayout.Contrast("#FFFFFF", "#FFFFFF") == 1 &&
            Math.Abs(EditorLayout.Contrast("#777777", "#FFFFFF") - 4.478) < .001, "Contrast math");
        foreach (var state in EditorLayout.States)
        {
            var (bg, fg) = EditorLayout.ButtonRoles(state);
            Check(ThemeFile.Roles.Contains(bg) && ThemeFile.Roles.Contains(fg), "Unknown state color");
        }
        var dir = Directory.CreateTempSubdirectory("window-layout-");
        try
        {
            var store = new RecentCollection(dir.FullName);
            Check(store.LoadWindows() == new WindowSettings(), "First launch layout");
            var main = new WindowBounds(25, 42, 1280, 800, "one", false);
            var preview = new WindowBounds(120, 32, 800, 460, "two", true);
            var saved = new WindowSettings(true, main, preview);
            Check(store.SaveWindows(saved) && new RecentCollection(dir.FullName).LoadWindows() == saved, "Restore both windows");
            Check(store.SaveWindows(saved with { Detached = false, Main = main with { Width = -1 } }) &&
                store.LoadWindows() == new WindowSettings(false, null, preview), "Isolate damaged bounds");
            var file = Directory.GetFiles(dir.FullName).Single();
            File.WriteAllText(file, "incomplete");
            Check(store.LoadWindows() == new WindowSettings() && store.SaveWindows(saved), "Damaged preferences");
            var bad = new RecentCollection(file);
            Check(!bad.SaveWindows(saved) && bad.LoadWindows() == new WindowSettings(), "Unavailable preferences");
            Check(store.StartupPath(null) == null, "Window layout altered recent path");
        }
        finally { dir.Delete(true); }
    }
}
