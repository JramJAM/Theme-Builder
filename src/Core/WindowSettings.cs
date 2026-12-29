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

internal sealed partial class RecentCollection
{
    // Keep private window preferences separate from the editable collection and its schema.
    private string WindowFile => Path.Combine(Path.GetDirectoryName(Setting)!, "windows.dat");

    private static bool PreferenceFailure(Exception ex) => ex is IOException or UnauthorizedAccessException
        or ArgumentException or NotSupportedException or JsonException;

    internal WindowSettings LoadWindows()
    {
        try
        {
            FileAccessPolicy.RejectLink(settingsDirectory);
            FileAccessPolicy.RejectLink(WindowFile);
            using var stream = File.OpenRead(WindowFile);
            if (stream.Length > 64 * 1024) return new();
            var settings = JsonSerializer.Deserialize<WindowSettings>(stream);
            if (settings == null) return new();
            return new(settings.Detached, settings.Main is { Valid: true } ? settings.Main : null,
                settings.Preview is { Valid: true } ? settings.Preview : null);
        }
        catch (Exception ex) when (PreferenceFailure(ex)) { return new(); }
    }

    internal bool SaveWindows(WindowSettings settings)
    {
        try
        {
            var target = WindowFile;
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
