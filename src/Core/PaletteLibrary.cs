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
    internal string SelectorDefaults { get; init; } = PaletteLibrary.DefaultPath;
    internal string PalettePath
    {
        get
        {
            FileAccessPolicy.RejectLink(settingsDirectory);
            return Path.Combine(Path.GetDirectoryName(Setting)!, "User Themes.json");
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

internal sealed partial class PaletteLibrary
{
    internal const string DefaultName = "JAM Themes";
    internal static string DefaultPath => Path.Combine(AppContext.BaseDirectory,
        OperatingSystem.IsWindows() ? "app" : "", "assets", DefaultName + ".json");

    private readonly RecentCollection recent;
    private readonly string defaultsPath;
    private Source defaults = null!, personal = null!;
    private readonly Dictionary<string, (Source Owner, JsonObject Theme)> records = new(StringComparer.OrdinalIgnoreCase);
    private JsonArray visible = [];
    private string? preferenceWarning;
    internal IReadOnlyList<AppPalette> Themes { get; private set; } = [];
    internal AppPalette? Selected { get; private set; }
    internal AppAppearance Mode { get; private set; }
    internal string? Warning => personal.Warning ?? defaults.Warning ?? preferenceWarning;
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

    internal PaletteLibrary(RecentCollection recent, string? defaultsPath = null)
    {
        this.recent = recent;
        this.defaultsPath = defaultsPath ?? recent.SelectorDefaults;
        Mode = recent.LoadAppearance();
        ReadSources(recent.PaletteId);
    }

    private static bool FileError(Exception ex) => ex is IOException or InvalidDataException or
        UnauthorizedAccessException or ArgumentException or NotSupportedException or JsonException;

    // A missing file is an empty source. A failed read must never authorize
    // replacing a damaged or inaccessible file with a new collection.
    private sealed class Source
    {
        internal JsonObject Document = new() { ["themes"] = new JsonArray() };
        internal JsonArray Items => Document["themes"]!.AsArray();
        internal byte[]? Original;
        internal readonly string? Warning;

        internal Source(Func<string> path, string name)
        {
            try { Document = ThemeFile.Read(path(), out Original); }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
            catch (Exception ex) when (FileError(ex))
            {
                Warning = $"Cannot read {name}. Repair the file and reopen Color themes.";
            }
        }
    }

    internal void Reload()
    {
        var previous = Selected == null ? null : records[Selected.Id].Theme;
        ReadSources(Selected?.Id);
        if (previous != null && (Selected == null || !JsonNode.DeepEquals(previous, records[Selected.Id].Theme)))
            AppearanceChanging?.Invoke();
        Changed?.Invoke();
    }

    private void ReadSources(string? active)
    {
        defaults = new Source(() => defaultsPath, "JAM Themes.json");
        personal = new Source(() => recent.PalettePath, "User Themes.json");
        Refresh(active);
        if (active != null && Selected == null)
            preferenceWarning = "The selected color theme is unavailable. Using System Default.";
    }

    private void Refresh(string? active)
    {
        records.Clear();
        foreach (var source in new[] { defaults, personal })
            foreach (var item in source.Items.OfType<JsonObject>())
                records[item["id"]!.ToString()] = (source, item);
        visible = new JsonArray(records.Values.Select(entry => entry.Theme.DeepClone()).ToArray());
        Themes = visible.Select(node => new AppPalette(node!.AsObject())).ToArray();
        Selected = active == null ? null : Find(active);
    }

    internal string OwnerName(string id) => records[id].Owner == personal ? "User Themes.json" : "JAM Themes.json";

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
        foreach (var (first, partner) in ThemeLinks.Groups(visible))
        {
            var card = new PalettePreview(Themes[first], partner is int i ? Themes[i] : null, first);
            card.FollowMode(dark);
            if (card.Alternate != null && overrides?.Contains(card.Alternate.Id) == true) card.Toggle();
            cards.Add(card);
        }
        cards.Sort(PalettePreview.Compare);
        return cards;
    }

    private AppPalette? Partner => PartnerOf(Selected);

    private AppPalette? PartnerOf(AppPalette? current)
    {
        if (current?.PairedThemeId is not string id || Find(id) is not { } other ||
            other.Dark == current.Dark) return null;
        return ThemeLinks.Same(other.PairedThemeId, current.Id) ? other : null;
    }

    internal bool HasPair(string id) => PartnerOf(Find(id)) != null;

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

    // Applying an edited snapshot may update a personal copy. Applying a
    // stock variant alone must not pin it across future catalog replacements.
    internal void Apply(CollectionSession copy)
    {
        if (copy.IsCurrent(recent.PalettePath))
            throw new IOException("This is the app's color theme library. Use Save as to edit a separate copy first.");
        if (copy.Themes.Count is < 1 or > 2)
            throw new InvalidDataException("Choose a theme to apply with its optional partner.");
        var changes = new JsonArray(copy.Themes.Where(item => !MatchesDefault(item!))
            .Select(item => item!.DeepClone()).ToArray());
        if (changes.Count > 0)
        {
            var next = ThemeFile.Merge(personal.Document, new JsonObject { ["themes"] = changes }, replace: true);
            foreach (var theme in copy.Themes)
                ThemeLinks.ClearReferences(next["themes"]!.AsArray(), theme!["id"]!.ToString(), theme["pairedThemeId"]?.ToString());
            Save(personal, next);
        }
        Choose(Find(copy.Themes[0]!["id"]!.ToString()), AppAppearance.System, replaced: true);
    }

    private bool MatchesDefault(JsonNode item) =>
        records.TryGetValue(item["id"]!.ToString(), out var entry) &&
        entry.Owner == defaults && JsonNode.DeepEquals(entry.Theme, item);

    private string Add(JsonArray incoming)
    {
        if (personal.Warning != null) return personal.Warning;
        if (incoming.Count == 0) return "This collection has no themes.";
        var next = personal.Document.DeepClone().AsObject();
        var items = next["themes"]!.AsArray();
        foreach (var item in incoming.OfType<JsonObject>())
        {
            if (records.TryGetValue(item["id"]!.ToString(), out var entry) &&
                (entry.Owner == personal || MatchesDefault(item))) continue;
            items.Add(item.DeepClone());
        }
        int added = items.Count - personal.Items.Count;
        int skipped = incoming.Count - added;
        if (added == 0) return $"Skipped {skipped}. All themes are already in your library.";
        var previous = Selected == null ? null : records[Selected.Id].Theme;
        Save(personal, next);
        if (previous != null && !JsonNode.DeepEquals(previous, records[Selected!.Id].Theme))
            AppearanceChanging?.Invoke();
        Changed?.Invoke();
        return (added == 1 ? "Added 1 theme." : $"Added {added} themes.") +
            (skipped == 0 ? "" : $" Skipped {skipped} existing {(skipped == 1 ? "ID" : "IDs")}.");
    }

    internal string Remove(string id)
    {
        if (!records.TryGetValue(id, out var entry)) return "Choose a theme in your library.";
        bool active = ThemeLinks.Same(Selected?.Id, id);
        var next = entry.Owner.Document.DeepClone().AsObject();
        next["themes"]!.AsArray().RemoveAt(entry.Owner.Items.IndexOf(entry.Theme));
        try { Save(entry.Owner, next); }
        catch (Exception ex) when (FileError(ex)) { return $"Could not remove theme. {ex.Message}"; }
        if (active) Choose(null, AppAppearance.System, replaced: true);
        else Changed?.Invoke();
        return active ? "Theme removed. System Default selected." : "Theme removed.";
    }

    private void Save(Source owner, JsonObject next)
    {
        if (owner.Warning != null) throw new IOException(owner.Warning);
        // Serialize ownership checks and atomic replacement across app windows.
        // ThemeFile.Save also checks the target bytes immediately before replacement.
        using var gate = new System.Threading.Mutex(false, "JAMThemeBuilder.Selector.Write");
        try
        {
            if (!gate.WaitOne(0)) throw new IOException("Another window is saving themes. Reopen Color themes.");
        }
        catch (System.Threading.AbandonedMutexException) { /* Revalidate the files below. */ }
        try
        {
            if (owner == defaults)
            {
                var current = new Source(() => recent.PalettePath, "User Themes.json");
                if (current.Warning != personal.Warning || (current.Original == null) != (personal.Original == null) ||
                    !current.Original.AsSpan().SequenceEqual(personal.Original))
                    throw new IOException("User Themes.json changed. Reopen Color themes before removing a default.");
            }
            var target = owner == defaults ? defaultsPath : recent.PalettePath;
            if (owner.Original != null && File.GetAttributes(target).HasFlag(FileAttributes.ReadOnly))
                throw new UnauthorizedAccessException($"{Path.GetFileName(target)} is read-only.");
            owner.Original = owner == defaults
                ? ThemeFile.Save(target, next, owner.Original)
                : recent.SavePalettes(next, owner.Original);
            owner.Document = next;
            Refresh(Selected?.Id);
        }
        finally { gate.ReleaseMutex(); }
    }
}
