using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace ThemesBuilder;

internal sealed class CollectionSession
{
    public JsonObject Document { get; private set; }
    public JsonArray Themes => Document["themes"]!.AsArray();
    public string? Path { get; private set; }
    public bool Dirty { get; private set; }
    private byte[]? original;

    public CollectionSession()
    {
        using var stream = typeof(CollectionSession).Assembly.GetManifestResourceStream("Starter")!;
        Document = JsonNode.Parse(stream)!.AsObject();
        ThemeFile.Validate(Document);
    }

    public void Open(string path)
    {
        var document = ThemeFile.Read(path, out var bytes);
        Document = document;
        original = bytes;
        Path = path;
        Dirty = false;
    }

    public bool IsCurrent(string path) => string.Equals(path, Path, StringComparison.OrdinalIgnoreCase);

    public void Save(string path, byte[]? expected = null)
    {
        original = ThemeFile.Save(path, Document, IsCurrent(path) ? original : expected);
        Path = path;
        Dirty = false;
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

    public void Remove(int index)
    {
        Themes.RemoveAt(index);
        Dirty = true;
    }

    public JsonObject Create(int index)
    {
        var source = index < 0 ? new CollectionSession().Themes[0] : Themes[index];
        var draft = source!.DeepClone().AsObject();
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
}
