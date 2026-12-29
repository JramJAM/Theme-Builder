// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Text.Json;

namespace JAMThemeBuilder;

// Normal (unmaximized) bounds in logical units relative to the monitor's work area.
internal sealed record WindowBounds(double X, double Y, double Width, double Height, string Monitor, bool Maximized)
{
    internal bool Valid => X is >= -100000 and <= 100000 && Y is >= -100000 and <= 100000 &&
        Width is >= 1 and <= 100000 && Height is >= 1 and <= 100000 && Monitor is { Length: <= 4096 };
}

internal sealed record WindowSettings(bool Detached = false, WindowBounds? Main = null, WindowBounds? Preview = null);

internal enum AppAppearance { System, Light, Dark }

internal sealed partial class RecentCollection
{
    // Keep private window preferences separate from the editable collection and its schema.
    private const string WindowFile = "windows.dat";
    private const string AppearanceFile = "appearance.dat";

    internal AppAppearance LoadAppearance() => LoadPreference<string>(AppearanceFile) switch
    {
        "Dark" => AppAppearance.Dark,
        "Light" => AppAppearance.Light,
        _ => AppAppearance.System
    };

    internal bool SaveAppearance(AppAppearance choice) => SavePreference(AppearanceFile, choice.ToString());

    private static bool PreferenceFailure(Exception ex) => ex is IOException or UnauthorizedAccessException
        or ArgumentException or NotSupportedException or JsonException;

    internal WindowSettings LoadWindows()
    {
        var settings = LoadPreference<WindowSettings>(WindowFile);
        if (settings == null) return new();
        return new(settings.Detached, settings.Main is { Valid: true } ? settings.Main : null,
            settings.Preview is { Valid: true } ? settings.Preview : null);
    }

    internal bool SaveWindows(WindowSettings settings) => SavePreference(WindowFile, settings);

    private T? LoadPreference<T>(string file) where T : class
    {
        try
        {
            var target = Path.Combine(Path.GetDirectoryName(Setting)!, file);
            FileAccessPolicy.RejectLink(settingsDirectory);
            FileAccessPolicy.RejectLink(target);
            using var stream = File.OpenRead(target);
            // The selected ID can be as long as a valid theme ID in the local library.
            int limit = file == AppearanceFile ? ThemeFile.MaxBytes : 64 * 1024;
            return stream.Length <= limit ? JsonSerializer.Deserialize<T>(stream) : null;
        }
        catch (Exception ex) when (PreferenceFailure(ex)) { return null; }
    }

    private bool SavePreference<T>(string file, T settings)
    {
        try
        {
            var target = Path.Combine(Path.GetDirectoryName(Setting)!, file);
            FileAccessPolicy.RejectLink(settingsDirectory);
            FileAccessPolicy.RejectLink(target);
            CreateSettingsDirectory();
            var temp = Path.Combine(settingsDirectory, Path.GetRandomFileName());
            bool created = false;
            try
            {
                using (var stream = FileAccessPolicy.CreateTemporary(temp))
                {
                    created = true;
                    JsonSerializer.Serialize(stream, settings);
                    stream.Flush(true);
                }
                File.Move(temp, target, overwrite: true);
                created = false;
                return true;
            }
            finally { if (created) File.Delete(temp); }
        }
        catch (Exception ex) when (PreferenceFailure(ex)) { return false; }
    }
}
