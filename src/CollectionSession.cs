// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows;
using System.Windows.Media;

namespace JAMThemeBuilder;

internal sealed class CollectionSession(RecentCollection? recent = null)
{
    public JsonObject Document { get; private set; } = new()
    {
        ["collectionVersion"] = "2.0.0", ["schemaVersion"] = 2, ["themes"] = new JsonArray()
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

    public bool IsCurrent(string path) => string.Equals(path, Path, StringComparison.OrdinalIgnoreCase);

    public void Save(string path, byte[]? expected = null)
    {
        path = System.IO.Path.GetFullPath(path);
        bool switching = !IsCurrent(path);
        original = ThemeFile.Save(path, Document, switching ? expected : original);
        Path = path;
        Dirty = false;
        if (switching || recent?.Warning != null) recent?.Remember(path);
    }

    public void Export(string path, int? index, byte[]? expected)
    {
        if (IsCurrent(path)) throw new IOException("Export to a different file. Use Save to update your working file.");
        var output = Document;
        if (index is int i)
        {
            output = new JsonObject();
            foreach (var (key, value) in Document)
                output[key] = key == "themes" ? new JsonArray(Themes[i]!.DeepClone()) : value?.DeepClone();
        }
        ThemeFile.Save(path, output, expected);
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
        var ids = Themes.Select(t => t!["id"]!.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int suffix = 1;
        while (ids.Contains($"new-theme-{suffix}")) suffix++;
        draft["id"] = $"new-theme-{suffix}";
        draft["name"] = $"New theme {suffix}";
        draft["description"] = "";
        var max = Themes.Select(t => t!["sourceOrder"]!.GetValue<int>()).DefaultIfEmpty().Max();
        draft["sourceOrder"] = max < int.MaxValue ? max + 1 : Themes.Count + 1;
        return draft;
    }

    public void Apply(int index, JsonObject draft, string version)
    {
        var candidate = Document.DeepClone().AsObject();
        var items = candidate["themes"]!.AsArray();
        if (index == items.Count) items.Add(draft.DeepClone());
        else items[index] = draft.DeepClone();
        candidate["collectionVersion"] = version;
        ThemeFile.Validate(candidate);
        Dirty |= !JsonNode.DeepEquals(Document, candidate);
        Document = candidate;
    }

    // Only called on explicit Create in an empty collection. No stored palette is required.
    private static JsonObject FromSystemColors()
    {
        static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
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
            ["schemaVersion"] = 2,
            ["appearance"] = SystemColors.WindowColor.R < 128 ? "dark" : "light",
            ["swatches"] = new JsonObject
            {
                ["s1"] = Hex(SystemColors.WindowTextColor), ["s2"] = Hex(SystemColors.WindowColor),
                ["s3"] = Hex(SystemColors.HighlightColor), ["s4"] = Hex(SystemColors.HighlightTextColor),
                ["s5"] = Hex(SystemColors.ControlColor)
            },
            ["roles"] = roles,
            ["treatments"] = new JsonObject
            {
                ["hover"] = "underline", ["pressed"] = "inset-outline", ["selected"] = "checkmark",
                ["focus"] = "outline", ["disabled"] = "dashed-border", ["scrimOpacity"] = 0.48
            }
        };
    }
}
