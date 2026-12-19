using System;
using System.IO;
using System.Text;

namespace JAMThemeBuilder;

internal sealed class RecentCollection(string settingsDirectory, string defaultPath, string? legacySetting = null)
{
    public string? Warning { get; private set; }

    public static RecentCollection ForCurrentUser()
    {
        var local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        if (!Path.IsPathFullyQualified(local ?? ""))
            local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new RecentCollection(Path.Combine(local!, "JAM Theme Builder"),
            Path.Combine(AppContext.BaseDirectory, "app", "modern-color-schemes.json"),
            Path.Combine(local!, "Themes Builder", "last-collection.txt"));
    }

    private string Setting => Path.IsPathFullyQualified(settingsDirectory)
        ? Path.Combine(settingsDirectory, "last-collection.txt")
        : throw new IOException("The local settings folder is unavailable.");

    private static string? Read(string file)
    {
        try
        {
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
    public string StartupPath(string? argument) =>
        argument ?? Read(Setting) ?? (legacySetting == null ? null : Read(legacySetting)) ?? defaultPath;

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
            if (string.Equals(target, path, StringComparison.OrdinalIgnoreCase))
                throw new IOException("The settings file cannot also be the collection.");
            Directory.CreateDirectory(settingsDirectory);
            string temp = Path.Combine(settingsDirectory, Path.GetRandomFileName());
            bool created = false;
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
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
