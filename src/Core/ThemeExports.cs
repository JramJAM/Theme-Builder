// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace JAMThemeBuilder;

internal static class ThemeExports
{
    private static bool CanUseName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 250 ||
            name.Any(c => c < ' ' || "<>:\"/\\|?*".Contains(c))) return false;
        if (!OperatingSystem.IsWindows() && Encoding.UTF8.GetByteCount(name) > 250) return false;

        // Windows also reserves device names followed by an extension.
        string stem = name.Split('.', 2)[0].TrimEnd(' ').ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$") return false;
        return !(stem.Length == 4 && (stem[..3] is "COM" or "LPT") && "123456789¹²³".Contains(stem[3]));
    }

    internal static string DefaultFileName(string name) => CanUseName(name) ? name + ".json" : "theme.json";

    private static string FileStem(JsonNode theme, HashSet<string> variants, bool together)
    {
        string name = theme["name"]!.GetValue<string>();
        return !together && variants.Contains(name) ? $"{name} {ThemeFields.Mode(theme)}" : name;
    }

    internal static string DefaultFileName(CollectionSession source, int index, JsonArray collection) =>
        DefaultFileName(FileStem(source.Themes[index]!, ThemeFields.VariantNames(collection), source.CanExportPair(index)));

    internal static void ExportMany(CollectionSession session, string folder, int[] indices,
        CancellationToken cancellation = default, IProgress<bool>? publishing = null) =>
        ExportFiles(session, folder, indices, true, cancellation, publishing);

    internal static void ExportSeparate(CollectionSession copy, string folder,
        CancellationToken cancellation = default, IProgress<bool>? publishing = null)
    {
        if (copy.Themes.Count != 2 || !copy.CanExportPair(0))
            throw new InvalidDataException("Choose a linked light and dark theme to export separately.");
        ExportFiles(copy, folder, [0, 1], false, cancellation, publishing);
    }

    private static void ExportFiles(CollectionSession session, string folder, int[] indices,
        bool together, CancellationToken cancellation, IProgress<bool>? publishing)
    {
        cancellation.ThrowIfCancellationRequested();
        folder = Path.GetFullPath(folder);
        if (indices.Length == 0) throw new InvalidDataException("Select at least one theme to export.");
        var partners = new Dictionary<int, int>();
        if (together)
            foreach (var (first, second) in ThemeLinks.Groups(session.Themes))
                if (second is int other)
                {
                    partners[first] = other;
                    partners[other] = first;
                }
        var variants = ThemeFields.VariantNames(session.Themes);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<(int Index, JsonNode? Partner, string Target, string Temp)>();
        var included = new HashSet<int>();
        foreach (int index in indices)
        {
            cancellation.ThrowIfCancellationRequested();
            if (index < 0 || index >= session.Themes.Count)
                throw new InvalidDataException("Select the themes again before exporting.");
            if (!included.Add(index)) continue;
            JsonNode? partner = null;
            if (partners.TryGetValue(index, out int other))
            {
                included.Add(other);
                partner = session.Themes[other];
            }
            string name = FileStem(session.Themes[index]!, variants, partner != null);
            if (!CanUseName(name))
                throw new InvalidDataException($"Theme {index + 1} needs a valid file name. Rename it or export it individually.");
            string filename = name + ".json";
            string target = Path.Combine(folder, filename);
            if (!names.Add(filename))
                throw new IOException($"Multiple themes would create {filename}. Rename one or export them individually.");
            if (session.IsCurrent(target))
                throw new IOException($"{filename} is your working collection. Choose a different folder.");
            FileAccessPolicy.RejectLink(target);
            if (Path.Exists(target))
                throw new IOException($"{filename} already exists. Choose a different folder.");
            files.Add((index, partner, target, Path.Combine(folder, Path.GetRandomFileName())));
        }

        // Stage all validated copies before making any final names visible. A concurrent
        // creation can still block a move. Never remove a published file on failure.
        int staged = 0, published = 0;
        try
        {
            foreach (var file in files)
            {
                cancellation.ThrowIfCancellationRequested();
                ThemeFile.Save(file.Temp, session.ExportDocument(file.Index, file.Partner), null, cancellation);
                staged++;
            }
            cancellation.ThrowIfCancellationRequested();
            publishing?.Report(true);
            foreach (var file in files)
            {
                File.Move(file.Temp, file.Target);
                published++;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
            or ArgumentException or NotSupportedException or JsonException or OperationCanceledException)
        {
            var remaining = new List<string>();
            for (int i = published; i < staged; i++)
            {
                try { File.Delete(files[i].Temp); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    remaining.Add(files[i].Temp);
                }
            }
            if (ex is OperationCanceledException && remaining.Count == 0) throw;
            string message = $"Exported {published} of {files.Count} files. {ex.Message}";
            if (published > 0)
                message += "\nFiles exported\n" + string.Join("\n", files.Take(published).Select(f => Path.GetFileName(f.Target)));
            if (remaining.Count > 0)
                message += "\nCould not remove temporary files\n" + string.Join("\n", remaining);
            throw new IOException(message, ex);
        }
    }
}
