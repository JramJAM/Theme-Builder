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
        PaletteLibraryTests.Run();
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
        using var status = new ToolbarStatus();
        int changes = 0;
        status.Changed += () => changes++;
        status.Update(false, null, null);
        Check(status.Current == new StatusMessage(StatusKind.Idle, "") && changes == 0, "Idle toolbar has a message");
        status.Update(true, null, null);
        status.Update(true, null, null);
        Check(status.Current.Kind == StatusKind.Unsaved && changes == 1, "Repeated edit announcement");
        status.Working("Importing…");
        status.Completed("Added 3", StatusAction.Import);
        Check(status.Current.Kind == StatusKind.Busy, "Transfer stopped showing progress too soon");
        status.EndWork();
        Check(status.Current.Text == "Added 3", "Import count lost");
        status.Update(true, "Invalid color", "Could not remember path");
        Check(status.Current.Kind == StatusKind.Warning && status.Current.Text == "Invalid color", "Validation priority");
        status.Update(true, null, "Could not remember path");
        status.Cancelled();
        Check(status.Current.Text == "Could not remember path", "Cancellation hid a warning");
        status.Error("Unable to open");
        status.Update(true, null, null);
        Check(status.Current.Kind == StatusKind.Error && status.CanDismiss, "An edit cleared an unresolved error");
        status.Dismiss();
        Check(!status.CanDismiss && status.Current.Kind == StatusKind.Unsaved, "Dismiss lost pending changes");
        status.Update(false, null, null);
        status.Saved();
        Check(status.Current == new StatusMessage(StatusKind.Success, "Saved"), "Save confirmation missing");
        status.Update(true, null, null);
        Check(status.Current.Kind == StatusKind.Unsaved, "A new edit left a stale Saved confirmation");
        status.Error("File changed on disk", StatusAction.Save);
        status.Completed("Exported 1 theme", StatusAction.Export);
        Check(status.Current.Kind == StatusKind.Error, "Export hid an unresolved save failure");
        status.Update(false, null, null);
        status.Saved();
        Check(status.Current.Text == "Saved", "Successful retry did not resolve the save failure");
        status.Reset();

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
            Check(store.LoadAppearance() == AppAppearance.System, "First launch forced an appearance");
            foreach (var choice in new[] { AppAppearance.Dark, AppAppearance.Light, AppAppearance.System })
            {
                Check(store.SaveAppearance(choice) && new RecentCollection(dir.FullName).LoadAppearance() == choice &&
                    store.LoadWindows() == saved, "Appearance did not persist independently of layout");
            }
            Check(!bad.SaveAppearance(AppAppearance.Dark) && bad.LoadAppearance() == AppAppearance.System,
                "Unavailable appearance preferences");
            var preference = Path.Combine(dir.FullName, "appearance.dat");
            if (!OperatingSystem.IsWindows())
                Check(File.GetUnixFileMode(preference) == FileAccessPolicy.PrivateFile, "Appearance preference is public");
            File.WriteAllText(preference, "invalid");
            Check(store.LoadAppearance() == AppAppearance.System && store.LoadWindows() == saved,
                "Damaged appearance preference changed the window layout");
            Check(store.StartupPath(null) == null, "Preferences altered recent path");
        }
        finally { dir.Delete(true); }
    }
}
