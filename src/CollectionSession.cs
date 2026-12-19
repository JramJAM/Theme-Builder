using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;

namespace ThemesBuilder;

internal sealed class CollectionSession
{
    public JsonObject Document { get; private set; } = ThemeFile.Collection();
    public JsonArray Themes => Document["themes"]!.AsArray();
    public string? Path => library?.Folder;
    public IReadOnlyList<string> Issues => library?.Issues ?? [];
    public bool CanEdit => library != null && Issues.Count == 0;
    public bool Dirty { get; private set; }
    private ThemeLibrary? library;

    public void Open(string path)
    {
        var next = new ThemeLibrary(path);
        Document = next.Load();
        library = next;
        Dirty = false;
    }

    private ThemeLibrary Writable() => CanEdit ? library! :
        throw new InvalidDataException("Open a valid library folder before editing.");

    public void Save()
    {
        Writable().Save(Document);
        Dirty = false;
    }

    public void Export(string path, int? index, byte[]? expected, bool standalone = false)
    {
        if (Path == null || Issues.Count != 0) throw new IOException("Fix library errors and reload before exporting.");
        if (string.Equals(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)), Path, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Choose a location outside the themes folder.");
        var output = Document;
        if (index is int i)
        {
            output = new JsonObject();
            foreach (var (key, value) in Document)
                output[key] = key == "themes" ? new JsonArray(Themes[i]!.DeepClone()) : value?.DeepClone();
        }
        ThemeFile.Save(path, output, expected, standalone);
    }

    public void Merge(JsonObject incoming, bool replace)
    {
        var files = Writable().Files;
        var merged = ThemeFile.Merge(Document, incoming, replace);
        if (Themes.Count == 0 && JsonNode.DeepEquals(Document, ThemeFile.Collection()))
            merged["collectionVersion"] = incoming["collectionVersion"]!.DeepClone();
        while (files.Count < merged["themes"]!.AsArray().Count) files.Add(null);
        Dirty |= !JsonNode.DeepEquals(Document, merged);
        Document = merged;
    }

    public void Remove(int index)
    {
        Writable().Files.RemoveAt(index);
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
        var files = Writable().Files;
        var candidate = Document.DeepClone().AsObject();
        var items = candidate["themes"]!.AsArray();
        if (index == items.Count) items.Add(draft.DeepClone());
        else items[index] = draft.DeepClone();
        candidate["collectionVersion"] = version;
        ThemeFile.Validate(candidate);
        if (index == files.Count) files.Add(null);
        Dirty |= !JsonNode.DeepEquals(Document, candidate);
        Document = candidate;
    }

    // Only called on explicit Create in an empty library. No stored palette is required.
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
