// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace JAMThemeBuilder;

internal static class AppearanceTransition
{
    internal const int DurationMs = 200;
}

// A read-only view over a validated local copy, never an editable theme draft.
internal sealed class AppPalette(JsonObject theme)
{
    internal string Id { get; } = theme["id"]!.GetValue<string>();
    internal string? PairedThemeId { get; } = theme["pairedThemeId"]?.GetValue<string>();
    internal string Name { get; } = theme["name"]!.GetValue<string>();
    internal string Description { get; } = theme["description"]?.GetValue<string>() ?? "";
    internal bool Dark { get; } = theme["appearance"]!.GetValue<string>() == "dark";
    internal string Mode => Dark ? "Dark" : "Light";
    internal double ScrimOpacity { get; } = double.Parse(theme["scrimOpacity"]?.ToString() ??
        ThemeFields.DefaultOpacity, CultureInfo.InvariantCulture);
    internal string Swatch(string key) => theme["swatches"]![key]!.GetValue<string>();
    internal string Color(string role) => Swatch(theme["roles"]![role]!.GetValue<string>());
}

// Each open picker owns these previews. Only selecting a card changes the library.
internal sealed class PalettePreview(AppPalette current, AppPalette? alternate, int libraryIndex)
{
    private bool? appDark;
    private int LibraryIndex { get; } = libraryIndex;
    internal AppPalette Current => current;
    internal AppPalette? Alternate => alternate;
    internal bool ChangesName => alternate != null && current.Name != alternate.Name;
    internal string ToggleHelp => alternate == null ? "" :
        $"Preview {alternate.Name} ({alternate.Mode}). Select the card to apply it.";

    internal void Toggle()
    {
        if (alternate != null) (current, alternate) = (alternate, current);
    }

    // Repeated notifications in the same mode must leave a manual preview alone.
    internal bool FollowMode(bool dark)
    {
        if (appDark == dark) return false;
        appDark = dark;
        if (alternate == null || current.Dark == dark) return false;
        Toggle();
        return true;
    }

    internal bool HasOverride(bool dark) => appDark == dark && alternate != null && current.Dark != dark;

    // The System Default card has no preview. Equal names keep their library
    // order even after switching between partners with different names.
    internal static int Compare(PalettePreview? left, PalettePreview? right)
    {
        if (left == right) return 0;
        if (left == null) return -1;
        if (right == null) return 1;
        int byName = StringComparer.CurrentCultureIgnoreCase.Compare(left.Current.Name, right.Current.Name);
        return byName != 0 ? byName : left.LibraryIndex.CompareTo(right.LibraryIndex);
    }
}

internal sealed partial class RecentCollection
{
    internal string PalettePath
    {
        get
        {
            FileAccessPolicy.RejectLink(settingsDirectory);
            return Path.Combine(Path.GetDirectoryName(Setting)!, "color-themes.json");
        }
    }

    internal byte[] SavePalettes(JsonObject document, byte[]? expected)
    {
        var file = PalettePath;
        CreateSettingsDirectory();
        return ThemeFile.Save(file, document, expected);
    }

    // The prefix keeps custom IDs such as "System" distinct from built-in modes.
    internal string? PaletteId => LoadPreference<string>(AppearanceFile) is string value &&
        value.StartsWith("theme:", StringComparison.Ordinal) ? value[6..] : null;

    internal bool SavePalette(string id) => SavePreference(AppearanceFile, "theme:" + id);
}

internal sealed class PaletteLibrary
{
    internal const string DefaultName = "JAM Themes";
    internal static string DefaultPath => Path.Combine(AppContext.BaseDirectory,
        OperatingSystem.IsWindows() ? "app" : "", "assets", DefaultName + ".json");

    private readonly RecentCollection recent;
    private JsonObject document = new() { ["themes"] = new JsonArray() };
    private byte[]? original;
    private string? unavailable, preferenceWarning, defaultsWarning;
    internal IReadOnlyList<AppPalette> Themes { get; private set; } = [];
    internal AppPalette? Selected { get; private set; }
    internal AppAppearance Mode { get; private set; }
    internal string? Warning => unavailable ?? preferenceWarning ?? defaultsWarning;
    internal string CurrentName => Selected?.Name ?? Mode switch
    {
        AppAppearance.Light => "Light mode",
        AppAppearance.Dark => "Dark mode",
        _ => "System Default"
    };
    // Capture the current display before Changed restyles any windows.
    // Library-only changes (such as imports) should not start a transition.
    internal event Action? AppearanceChanging;
    internal event Action? Changed;

    internal PaletteLibrary(RecentCollection recent)
    {
        this.recent = recent;
        Mode = recent.LoadAppearance();
        try
        {
            document = ThemeFile.Read(recent.PalettePath, out original);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
        catch (Exception ex) when (FileError(ex))
        {
            unavailable = "Cannot read saved color themes. Check color-themes.json in the settings folder and restart.";
        }
        if (unavailable == null)
        {
            try { LoadDefaults(); }
            catch (Exception ex) when (FileError(ex))
            {
                defaultsWarning = $"Cannot load {DefaultName}.json. Check the app's assets folder.";
            }
        }
        Refresh();
        if (recent.PaletteId is string id)
        {
            Selected = Find(id);
            if (Selected == null) preferenceWarning = "The selected color theme is unavailable. Using System Default.";
        }
    }

    // The original boolean marker covered these eight pairs. Match either
    // variant by the light ID, even when names or library order have changed.
    private static readonly HashSet<string> OriginalPairs = new(StringComparer.OrdinalIgnoreCase)
    {
        "421d13b7-38d0-4e08-b97b-f294af775769", // Strawberry
        "a7e0b427-a8d4-4789-b13d-6c8d03b95538", // Apple
        "a78d259f-5bd6-4ca9-82b3-183eef0a9a59", // Orange
        "50b3d83d-70a6-4294-8146-8dc857085077", // Pineapple
        "1b20d85d-8dc3-43f0-b81d-f991de8fb5fa", // Chocolate
        "cccd55e3-ff66-431a-b4fc-3b2db445fba2", // Vanilla
        "7da8a904-a1a1-4498-a356-f21a5690cf60", // Grape
        "1b429d03-6650-4ae0-bd10-5139b67e1ce8"  // Sky
    };

    private void LoadDefaults()
    {
        var bundled = ThemeFile.Read(DefaultPath, out _)["themes"]!.AsArray()
            .ToDictionary(t => t!["id"]!.ToString(), StringComparer.OrdinalIgnoreCase);
        var installed = document["themes"]!.AsArray();
        var ids = installed.Select(t => t!["id"]!.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (document["jamDefaultThemes"] is JsonArray previous)
        {
            foreach (var id in previous.OfType<JsonValue>())
                if (id.TryGetValue<string>(out var value)) seen.Add(value);
        }
        else if (document.ContainsKey("jamDefaultThemes"))
        {
            // Preserve a cleared library, removed originals and partial pairs.
            bool cleared = !ids.Overlaps(bundled.Keys);
            foreach (var (id, theme) in bundled)
            {
                string partner = theme!["pairedThemeId"]?.ToString() ?? "";
                if (cleared || OriginalPairs.Contains(id) || OriginalPairs.Contains(partner) || ids.Contains(partner))
                    seen.Add(id);
            }
        }

        // Track every offered ID, even if removed later. As with other upgrades,
        // persist this only on the next library edit, never just by opening it.
        foreach (var (id, theme) in bundled)
            if (seen.Add(id) && !ids.Contains(id)) installed.Add(theme!.DeepClone());
        document["jamDefaultThemes"] = new JsonArray(seen.Order(StringComparer.OrdinalIgnoreCase)
            .Select(id => JsonValue.Create(id)).ToArray());

        if (document.ContainsKey("jamThemeNames")) return;
        bool migrateLinks = !document.ContainsKey("jamThemeLinks");
        foreach (var theme in installed)
        {
            if (bundled.GetValueOrDefault(theme!["id"]!.ToString()) is not JsonNode original) continue;
            if (migrateLinks && theme["pairedThemeId"] == null && original["pairedThemeId"]?.ToString() is string partner)
                theme["pairedThemeId"] = partner;
            var name = original["name"]!.ToString();
            if (theme["name"]!.ToString() == $"{name} {ThemeFields.Mode(original)}")
                theme["name"] = name;
        }
        document["jamThemeLinks"] = true;
        document["jamThemeNames"] = true;
    }

    private static bool FileError(Exception ex) => ex is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or NotSupportedException or JsonException;

    private void Refresh()
    {
        var active = Selected?.Id;
        Themes = document["themes"]!.AsArray().Select(node => new AppPalette(node!.AsObject())).ToArray();
        Selected = active == null ? null : Find(active);
    }

    private AppPalette? Find(string id) => Themes.FirstOrDefault(theme =>
        string.Equals(theme.Id, id, StringComparison.OrdinalIgnoreCase));

    internal string SelectionLabel => Selected is { } active && Partner != null
        ? $"{active.Name} ({active.Mode})" : CurrentName;

    internal IReadOnlyList<PalettePreview> CreatePreviews(bool dark, IEnumerable<PalettePreview?>? previous = null)
    {
        // Keep manual previews when adding or removing unrelated themes in this picker.
        var overrides = previous?.OfType<PalettePreview>().Where(p => p.HasOverride(dark))
            .Select(p => p.Current.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cards = new List<PalettePreview>();
        foreach (var (first, partner) in ThemeLinks.Groups(document["themes"]!.AsArray()))
        {
            var card = new PalettePreview(Themes[first], partner is int i ? Themes[i] : null, first);
            card.FollowMode(dark);
            if (card.Alternate != null && overrides?.Contains(card.Alternate.Id) == true) card.Toggle();
            cards.Add(card);
        }
        cards.Sort(PalettePreview.Compare);
        return cards;
    }

    private AppPalette? Partner
    {
        get
        {
            if (Selected is not { } current || current.PairedThemeId is not string id ||
                Find(id) is not { } other || other.Dark == current.Dark) return null;
            // Only a two-way link can switch back to the original on the next click.
            return ThemeLinks.Same(other.PairedThemeId, current.Id) ? other : null;
        }
    }

    internal void ToggleAppearance(bool dark, bool reset)
    {
        if (reset) Switch(AppAppearance.System);
        else if (Partner is { } other) Choose(other, AppAppearance.System);
        else Switch(dark ? AppAppearance.Light : AppAppearance.Dark);
    }

    internal string ToggleHelp(bool dark)
    {
        string target = Partner is { } partner ? $"{partner.Name} ({partner.Mode})" : dark ? "light mode" : "dark mode";
        return $"Click to switch to {target}. Right-click or Shift-click to restore System Default.";
    }

    internal void Switch(AppAppearance mode) => Choose(null, mode);

    internal void Select(string id)
    {
        if (Find(id) is AppPalette palette) Choose(palette, AppAppearance.System);
    }

    private void Choose(AppPalette? selected, AppAppearance mode, bool replaced = false)
    {
        bool changed = replaced || Selected != selected || Mode != mode;
        Selected = selected;
        Mode = mode;
        bool saved = selected == null ? recent.SaveAppearance(mode) : recent.SavePalette(selected.Id);
        preferenceWarning = saved ? null : "Could not remember the appearance. It applies only to this session.";
        if (changed) AppearanceChanging?.Invoke();
        Changed?.Invoke();
    }

    // Import just the theme records. Collection-level metadata belongs to the
    // source collection, and must not conflict across independent sources.
    private static JsonArray ReadImport(string path) => ThemeFile.Read(path, out _, allowSingle: true)["themes"]!.AsArray();

    internal string Import(string path)
    {
        try { return Add(ReadImport(path)); }
        catch (Exception ex) when (FileError(ex)) { return $"Could not add themes. {ex.Message}"; }
    }

    internal async Task<string> ImportAsync(string path)
    {
        try { return Add(await Task.Run(() => ReadImport(path))); }
        catch (Exception ex) when (FileError(ex)) { return $"Could not add themes. {ex.Message}"; }
    }

    // Applying from the editor deliberately refreshes the local copy. Import
    // still skips matching IDs. Save before selecting so a failed write is safe.
    internal void Apply(CollectionSession copy)
    {
        if (copy.IsCurrent(recent.PalettePath))
            throw new IOException("This is the app's color theme library. Use Save as to edit a separate copy first.");
        if (unavailable != null) throw new IOException(unavailable);
        if (copy.Themes.Count is < 1 or > 2)
            throw new InvalidDataException("Choose a theme to apply with its optional partner.");
        var incoming = new JsonObject { ["themes"] = copy.Themes.DeepClone() };
        var next = ThemeFile.Merge(document, incoming, replace: true);
        foreach (var theme in copy.Themes)
            ThemeLinks.ClearReferences(next["themes"]!.AsArray(), theme!["id"]!.ToString(), theme["pairedThemeId"]?.ToString());
        Save(next);
        Choose(Find(copy.Themes[0]!["id"]!.ToString()), AppAppearance.System, replaced: true);
    }

    private string Add(JsonArray incoming)
    {
        if (unavailable != null) return unavailable;
        if (incoming.Count == 0) return "This collection has no themes.";
        var next = document.DeepClone().AsObject();
        var items = next["themes"]!.AsArray();
        var known = Themes.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var item in incoming)
            if (known.Add(item!["id"]!.GetValue<string>())) items.Add(item.DeepClone());
        int added = items.Count - Themes.Count;
        int skipped = incoming.Count - added;
        if (added == 0) return $"Skipped {skipped}. All theme IDs are already in your library.";
        Save(next);
        Changed?.Invoke();
        return (added == 1 ? "Added 1 theme." : $"Added {added} themes.") +
            (skipped == 0 ? "" : $" Skipped {skipped} existing {(skipped == 1 ? "ID" : "IDs")}.");
    }

    internal string Remove(string id)
    {
        if (unavailable != null) return unavailable;
        var match = Find(id);
        if (match == null) return "Choose a theme in your library.";
        bool active = match == Selected;
        var next = document.DeepClone().AsObject();
        next["themes"]!.AsArray().RemoveAt(Themes.TakeWhile(x => x != match).Count());
        try { Save(next); }
        catch (Exception ex) when (FileError(ex)) { return $"Could not remove theme. {ex.Message}"; }
        if (active) Choose(null, AppAppearance.System, replaced: true);
        else Changed?.Invoke();
        return active ? "Theme removed. System Default selected." : "Theme removed.";
    }

    private void Save(JsonObject next)
    {
        original = recent.SavePalettes(next, original);
        document = next;
        Refresh();
    }
}
