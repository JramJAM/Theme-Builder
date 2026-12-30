// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

internal enum PaletteExport { Single, Pair, Split, Collection }

internal sealed partial class PaletteLibrary
{
    private JsonObject ExportDocument(params AppPalette[] themes)
    {
        var output = new JsonObject();
        // The narrow exports carry only their owner's metadata. For a combined
        // export, personal metadata takes precedence just like personal IDs.
        foreach (var source in new[] { defaults, personal })
        {
            if (themes.Length > 0 && !themes.Any(t => records[t.Id].Owner == source)) continue;
            foreach (var (key, value) in source.Document)
                if (key != "themes") output[key] = value?.DeepClone();
        }
        output["themes"] = themes.Length == 0 ? visible.DeepClone() :
            new JsonArray(themes.Select(t => records[t.Id].Theme.DeepClone()).ToArray());
        return output;
    }

    private void CheckExport(string path)
    {
        if (FileAccessPolicy.SamePath(path, defaultsPath) || FileAccessPolicy.SamePath(path, recent.PalettePath))
            throw new IOException("Choose a file outside the two color theme libraries.");
        FileAccessPolicy.RejectLink(path);
        if (Path.Exists(path)) throw new IOException($"{Path.GetFileName(path)} already exists. Choose a new name.");
    }

    internal void Export(string path, PaletteExport kind, string? id = null)
    {
        if (kind == PaletteExport.Collection)
        {
            CheckExport(path);
            ThemeFile.Save(path, ExportDocument(), null);
            return;
        }
        if (id == null || Find(id) is not { } theme)
            throw new InvalidDataException("Choose a theme to export.");
        if (kind == PaletteExport.Single)
        {
            CheckExport(path);
            ThemeFile.Save(path, ExportDocument(theme), null);
            return;
        }
        if (PartnerOf(theme) is not { } other)
            throw new InvalidDataException("Choose a linked light and dark theme.");
        var (light, dark) = theme.Dark ? (other, theme) : (theme, other);
        if (kind == PaletteExport.Pair)
        {
            CheckExport(path);
            ThemeFile.Save(path, ExportDocument(light, dark), null);
            return;
        }
        if (kind != PaletteExport.Split) throw new InvalidDataException("Choose an export format.");
        bool shared = ThemeLinks.Same(light.Name, dark.Name);
        string Target(AppPalette variant)
        {
            string stem = shared ? $"{variant.Name} {variant.Mode}" : variant.Name;
            string name = ThemeExports.DefaultFileName(stem);
            if (name != stem + ".json") throw new IOException("Export this theme individually with a valid filename.");
            string target = Path.Combine(path, name);
            CheckExport(target);
            return target;
        }

        string first = Target(light), second = Target(dark);
        string temp = Path.Combine(path, Path.GetRandomFileName());
        // Prepare both before publishing either. Never delete a published file
        // on a late conflict, since another process may already have edited it.
        ThemeFile.Save(temp, ExportDocument(dark), null);
        try
        {
            ThemeFile.Save(first, ExportDocument(light), null);
            try { File.Move(temp, second); }
            catch (Exception ex) when (FileError(ex))
            {
                throw new IOException($"Only {Path.GetFileName(first)} was exported. {ex.Message}", ex);
            }
        }
        finally { File.Delete(temp); }
    }
}
