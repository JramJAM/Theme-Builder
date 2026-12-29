// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;
using System.Threading;

namespace JAMThemeBuilder;

internal sealed class ThemeImport
{
    private readonly JsonObject source;
    private readonly JsonObject candidate;
    private readonly Dictionary<int, JsonNode> replacements = new();
    private readonly List<string> conflicts = new();
    public IReadOnlyList<string> Conflicts => conflicts;
    public int Added { get; }

    public ThemeImport(JsonObject current, string[] paths, CancellationToken cancellation)
    {
        source = current;
        candidate = current.DeepClone().AsObject();
        var themes = candidate["themes"]!.AsArray();
        var initialCount = themes.Count;
        var indexes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < initialCount; i++)
            indexes.Add(themes[i]!["id"]!.GetValue<string>(), i);

        foreach (string path in paths)
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                var incoming = ThemeFile.Read(path, out _, allowSingle: true);
                ThemeFile.MergeMetadata(candidate, incoming);
                foreach (var theme in incoming["themes"]!.AsArray())
                {
                    cancellation.ThrowIfCancellationRequested();
                    var id = theme!["id"]!.GetValue<string>();
                    if (indexes.TryAdd(id, themes.Count))
                        themes.Add(theme.DeepClone());
                    else
                    {
                        // Keep the first occurrence in place and retain only the last alternative.
                        int index = indexes[id];
                        if (!replacements.ContainsKey(index)) conflicts.Add(id);
                        replacements[index] = theme.DeepClone();
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                throw new InvalidDataException($"Could not import {Path.GetFileName(path)}. {ex.Message}", ex);
            }
        }
        cancellation.ThrowIfCancellationRequested();
        Added = themes.Count - initialCount;
    }

    internal JsonObject Finish(JsonObject current, bool replace)
    {
        var themes = candidate["themes"]!.AsArray();
        if (source != current || current["themes"]!.AsArray().Count + Added != themes.Count)
            throw new InvalidDataException("The collection changed. Please import again.");
        if (replace)
            foreach (var (index, theme) in replacements)
                ThemeFile.ReplaceTheme(themes, index, theme);

        // Check the exact saved size before changing the working collection.
        ThemeFile.Serialize(candidate);
        return candidate;
    }
}
