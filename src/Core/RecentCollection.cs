// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Text;

namespace JAMThemeBuilder;

internal sealed partial class RecentCollection(string settingsDirectory, string? legacySetting = null)
{
    public string? Warning { get; private set; }

    public static RecentCollection ForCurrentUser()
    {
        if (!OperatingSystem.IsWindows())
        {
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (!Path.IsPathFullyQualified(config ?? ""))
                config = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
            return new RecentCollection(Path.Combine(config!, "jam-theme-builder"));
        }

        var local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (!Path.IsPathFullyQualified(local ?? ""))
            local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new RecentCollection(Path.Combine(local!, "JAM Theme Builder"),
            Path.Combine(local!, "Themes Builder", "last-collection.txt"));
    }

    private string Setting => Path.IsPathFullyQualified(settingsDirectory)
        ? Path.Combine(settingsDirectory, "last-collection.txt")
        : throw new IOException("The local settings folder is unavailable.");

    private static string? Read(string file)
    {
        try
        {
            FileAccessPolicy.RejectLink(Path.GetDirectoryName(file)!);
            FileAccessPolicy.RejectLink(file);
            using var stream = File.OpenRead(file);
            if (stream.Length > 128 * 1024) throw new InvalidDataException("Invalid saved collection path.");
            using var reader = new StreamReader(stream, new UTF8Encoding(false, true));
            var path = reader.ReadToEnd();
            if (!Path.IsPathFullyQualified(path) || path.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                throw new InvalidDataException("Invalid saved collection path.");
            return path;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (DecoderFallbackException ex) { throw new InvalidDataException("Invalid saved collection path.", ex); }
    }

    // Only a successful open records the old selection under the new name.
    public string? StartupPath(string? argument) =>
        argument ?? Read(Setting) ?? (legacySetting == null ? null : Read(legacySetting));

    private void CreateSettingsDirectory()
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(settingsDirectory);
        else Directory.CreateDirectory(settingsDirectory, FileAccessPolicy.PrivateFile | UnixFileMode.UserExecute);
    }

    // A preference failure must never undo a successful Open or Save as.
    public void Remember(string path)
    {
        Warning = null;
        try
        {
            string? backup = null;
            try
            {
                if (Read(Setting) == path) return;
            }
            catch (InvalidDataException)
            {
                backup = Setting + "." + Guid.NewGuid().ToString("N") + ".bak";
            }

            string target = Setting;
            if (FileAccessPolicy.SamePath(target, path))
                throw new IOException("The settings file cannot also be the collection.");
            CreateSettingsDirectory();
            string temp = Path.Combine(settingsDirectory, Path.GetRandomFileName());
            bool created = false;
            try
            {
                using (var stream = FileAccessPolicy.CreateTemporary(temp))
                {
                    created = true;
                    stream.Write(Encoding.UTF8.GetBytes(path));
                    stream.Flush(true);
                }
                if (backup != null) File.Replace(temp, target, backup);
                else File.Move(temp, target, overwrite: true);
                created = false;
            }
            finally { if (created) File.Delete(temp); }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            Warning = "Could not remember this collection. Use Open next time.";
        }
    }
}
