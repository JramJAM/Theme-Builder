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
    internal bool ShowingDefaults { get; private set; }
    internal string Title => ShowingDefaults ? PaletteLibrary.DefaultName : System.IO.Path.GetFileName(Path) ?? "No collection open";
    public bool Dirty { get; private set; }
    private byte[]? original;

    internal void OpenStartup(string? argument, out string? path)
    {
        path = argument ?? recent?.StartupPath(null) ?? PaletteLibrary.DefaultPath;
        try { Open(path); }
        catch (IOException ex) when (argument == null && path != PaletteLibrary.DefaultPath &&
            ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // A moved file or disconnected drive may come back. Opening the
            // bundled copy leaves the remembered path and the missing file alone.
            path = PaletteLibrary.DefaultPath;
            Open(path);
        }
    }

    public void Open(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        var document = ThemeFile.Read(path, out var bytes);
        // Always edit a detached copy of the packaged examples. Save will
        // request a personal file, and browsing never changes the last path.
        ShowingDefaults = FileAccessPolicy.SamePath(path, PaletteLibrary.DefaultPath);
        Document = document;
        original = ShowingDefaults ? null : bytes;
        Path = ShowingDefaults ? null : path;
        Dirty = false;
        if (!ShowingDefaults) recent?.Remember(path);
    }

    private static void CheckDestination(string path)
    {
        if (FileAccessPolicy.SamePath(path, PaletteLibrary.DefaultPath))
            throw new IOException("Choose another file to keep the bundled default themes intact.");
    }

    public bool IsCurrent(string path) => Path != null && FileAccessPolicy.SamePath(path, Path);

    public void Save(string path, byte[]? expected = null)
    {
        path = System.IO.Path.GetFullPath(path);
        CheckDestination(path);
        bool switching = !IsCurrent(path);
        original = ThemeFile.Save(path, Document, switching ? expected : original);
        Path = path;
        ShowingDefaults = false;
        Dirty = false;
        if (switching || recent?.Warning != null) recent?.Remember(path);
    }

    public void Export(string path, int? index, byte[]? expected, CancellationToken cancellation = default,
        IProgress<bool>? publishing = null)
    {
        cancellation.ThrowIfCancellationRequested();
        CheckDestination(path);
        if (IsCurrent(path)) throw new IOException("Export to a different file. Use Save to update your working file.");
        var output = index is int i ? ExportDocument(i, ExportPartner(i)) : Document;
        ThemeFile.Save(path, output, expected, cancellation, publishing);
    }

    private JsonObject WithThemes(params JsonNode[] detached)
    {
        var output = new JsonObject();
        foreach (var (key, value) in Document)
            output[key] = key == "themes" ? new JsonArray(detached) : value?.DeepClone();
        return output;
    }

    // A combined export opens on Light regardless of the variant being edited.
    // Keep the real collection and the active-first menu snapshot in their original order.
    internal JsonObject ExportDocument(int index, JsonNode? partner)
    {
        var theme = Themes[index]!.DeepClone();
        if (partner == null) return WithThemes(theme);
        var other = partner.DeepClone();
        return ThemeFields.Mode(theme) == "Light" ? WithThemes(theme, other) : WithThemes(other, theme);
    }

    private JsonObject? ExportPartner(int index, ThemeDraft? draft = null)
    {
        var theme = draft?.Snapshot() ?? Themes[index]!.AsObject();
        var partner = ThemeLinks.Partner(theme, Themes);
        if (partner == null) return null;
        // Only an explicit draft link can create a reciprocal link in the
        // exported copy. Never turn a one-way import into a pair by accident.
        bool linking = draft != null && (index == Themes.Count ||
            !ThemeLinks.Same(draft.LinkedId, Themes[index]!["pairedThemeId"]?.ToString()));
        return linking || ThemeLinks.Same(partner["pairedThemeId"]?.ToString(), theme["id"]!.ToString())
            ? partner : null;
    }

    internal bool CanExportPair(int index, ThemeDraft? draft = null) => ExportPartner(index, draft) != null;

    internal CollectionSession ExportCopy(int index, ThemeDraft? draft = null) =>
        ThemeCopy(index, draft, includePartner: CanExportPair(index, draft));

    // A menu action never commits the draft. Retain the working path solely
    // for the same overwrite protection as a normal single-theme export.
    internal CollectionSession ThemeCopy(int index, ThemeDraft? draft = null, bool includePartner = false)
    {
        var theme = draft?.Snapshot() ?? Themes[index]!.DeepClone().AsObject();
        if (index < Themes.Count) theme["id"] = Themes[index]!["id"]!.GetValue<string>();
        var copy = WithThemes(theme);
        if (includePartner && ThemeLinks.Partner(theme, Themes) is { } other)
        {
            var partner = other.DeepClone().AsObject();
            partner["pairedThemeId"] ??= theme["id"]!.ToString();
            copy["themes"]!.AsArray().Add(partner);
        }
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
        ThemeLinks.ClearReferences(Themes, Themes[index]!["id"]!.ToString());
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
        string? previous = index < items.Count ? items[index]!["pairedThemeId"]?.ToString() : null;
        if (index == items.Count) items.Add(draft.DeepClone());
        else ThemeFile.ReplaceTheme(items, index, draft);
        ThemeFile.Validate(candidate);
        ThemeLinks.Update(items, items[index]!.AsObject(), previous);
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
