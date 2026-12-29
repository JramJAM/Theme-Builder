// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;

namespace JAMThemeBuilder;

internal sealed partial class CollectionSession(RecentCollection? recent = null)
{
    public JsonObject Document { get; private set; } = new()
    {
        ["themes"] = new JsonArray()
    };
    public JsonArray Themes => Document["themes"]!.AsArray();
    public string? Path { get; private set; }
    public bool Dirty { get; private set; }
    private byte[]? original;

    public void Open(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        var document = ThemeFile.Read(path, out var bytes);
        Document = document;
        original = bytes;
        Path = path;
        Dirty = false;
        recent?.Remember(path);
    }

    public bool IsCurrent(string path) => Path != null && FileAccessPolicy.SamePath(path, Path);

    public void Save(string path, byte[]? expected = null)
    {
        path = System.IO.Path.GetFullPath(path);
        bool switching = !IsCurrent(path);
        original = ThemeFile.Save(path, Document, switching ? expected : original);
        Path = path;
        Dirty = false;
        if (switching || recent?.Warning != null) recent?.Remember(path);
    }

    public void Export(string path, int? index, byte[]? expected, CancellationToken cancellation = default,
        IProgress<bool>? publishing = null)
    {
        cancellation.ThrowIfCancellationRequested();
        if (IsCurrent(path)) throw new IOException("Export to a different file. Use Save to update your working file.");
        var output = index is int i ? SingleTheme(Themes[i]!.DeepClone()) : Document;
        ThemeFile.Save(path, output, expected, cancellation, publishing);
    }

    private JsonObject SingleTheme(JsonNode detached)
    {
        var output = new JsonObject();
        foreach (var (key, value) in Document)
            output[key] = key == "themes" ? new JsonArray(detached) : value?.DeepClone();
        return output;
    }

    // A menu action never commits the draft. Retain the working path solely
    // for the same overwrite protection as a normal single-theme export.
    internal CollectionSession ThemeCopy(int index, ThemeDraft? draft = null)
    {
        var theme = draft?.Snapshot() ?? Themes[index]!.DeepClone().AsObject();
        if (index < Themes.Count) theme["id"] = Themes[index]!["id"]!.GetValue<string>();
        var copy = SingleTheme(theme);
        ThemeFile.Validate(copy);
        ThemeFile.NormalizeTheme(theme);
        return new CollectionSession { Document = copy, Path = Path };
    }

    public void Merge(JsonObject incoming, bool replace)
    {
        var merged = ThemeFile.Merge(Document, incoming, replace);
        Dirty |= !JsonNode.DeepEquals(Document, merged);
        Document = merged;
    }

    public ThemeImport PlanImport(string[] paths, CancellationToken cancellation = default) =>
        new(Document, paths, cancellation);

    public void ApplyImport(ThemeImport plan, bool replace)
    {
        var merged = plan.Finish(Document, replace);
        Dirty |= !JsonNode.DeepEquals(Document, merged);
        Document = merged;
    }

    public void Remove(int index)
    {
        Themes.RemoveAt(index);
        Dirty = true;
    }

    public JsonObject Create(int index)
    {
        var draft = index < 0 ? FromSystemColors() : Themes[index]!.DeepClone().AsObject();
        var names = Themes.Select(t => t!["name"]!.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int suffix = 1;
        while (names.Contains($"New theme {suffix}")) suffix++;
        draft["id"] = Guid.NewGuid().ToString("D");
        draft["name"] = $"New theme {suffix}";
        draft.Remove("pairedThemeId");
        draft.Remove("description");
        return draft;
    }

    public void Apply(int index, JsonObject draft)
    {
        var candidate = Document.DeepClone().AsObject();
        var items = candidate["themes"]!.AsArray();
        if (index == items.Count) items.Add(draft.DeepClone());
        else ThemeFile.ReplaceTheme(items, index, draft);
        ThemeFile.Validate(candidate);
        ThemeFile.NormalizeTheme(items[index]!.AsObject());
        Dirty |= !JsonNode.DeepEquals(Document, candidate);
        Document = candidate;
    }

    // Only called on explicit Create in an empty collection. No stored palette is required.
    private static JsonObject FromSystemColors()
    {
        var palette = SystemPalette();
        var roles = new JsonObject();
        foreach (var role in ThemeFile.Roles)
            roles[role] = role switch
            {
                "primaryAction" or "primaryHover" or "primaryPressed" or "selectedBackground"
                    or "graphicAccent" or "focusIndicator" or "navigationFocus" => "s3",
                "onPrimaryAction" or "onPrimaryHover" or "onPrimaryPressed" or "selectedForeground" => "s4",
                "alternateSurface" or "decorativeBorder" => "s5",
                "surface" or "elevatedSurface" or "secondaryAction" => "s2",
                _ when role.EndsWith("Background", StringComparison.Ordinal) => "s2",
                _ => "s1"
            };
        return new JsonObject
        {
            ["appearance"] = palette.Dark ? "dark" : "light",
            ["swatches"] = new JsonObject
            {
                ["s1"] = palette.Text, ["s2"] = palette.Background,
                ["s3"] = palette.Accent, ["s4"] = palette.AccentText,
                ["s5"] = palette.Control
            },
            ["roles"] = roles
        };
    }
}
