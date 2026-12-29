// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace JAMThemeBuilder;

internal static class ThemeFields
{
    internal const string DefaultOpacity = "0.48";
    private static readonly string[] Appearances = ["light", "dark"];
    private static readonly string[] SwatchChoices = [.. ThemeFile.Swatches];

    internal static string Mode(JsonNode theme) => theme["appearance"]!.ToString() == "dark" ? "Dark" : "Light";

    // A family name can identify both modes. Only disambiguate where needed.
    internal static HashSet<string> VariantNames(JsonArray themes) =>
        themes.GroupBy(t => t!["name"]!.ToString(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Select(t => Mode(t!)).Distinct().Count() > 1)
            .Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    internal static string Words(string key) => key switch
    {
        "scrimOpacity" => "Dialog background dimming",
        _ when ThemeFile.Swatches.Contains(key) => $"Color {key[1..]}",
        _ => char.ToUpperInvariant(key[0]) + Regex.Replace(key[1..], "[A-Z]", m => " " + m.Value.ToLowerInvariant())
    };

    internal static string Purpose(string role) => role switch
    {
        "appBackground" => "The background behind the main app content.",
        "navigationBackground" => "The background of the navigation sidebar.",
        "surface" => "The background of cards and panels.",
        "alternateSurface" => "A contrasting background for grouped content.",
        "elevatedSurface" => "The background of menus and pop-ups.",
        "primaryText" => "Main text, including headings and labels.",
        "secondaryText" => "Supporting text, such as descriptions and hints.",
        "navigationText" => "Text in the navigation sidebar.",
        "disabledText" => "Text on unavailable controls.",
        "decorativeBorder" => "Dividers between sections.",
        "controlBorder" => "Outlines around buttons and other controls.",
        "selectedBorder" => "The outline around the selected item.",
        "focusIndicator" => "The outline around the control with keyboard focus.",
        "navigationFocus" => "The keyboard focus outline in the sidebar.",
        "primaryAction" => "The main button, such as Save.",
        "onPrimaryAction" => "Text and icons on the main button.",
        "primaryHover" => "The main button under the pointer.",
        "onPrimaryHover" => "Text and icons on the main button under the pointer.",
        "primaryPressed" => "The main button while it is pressed.",
        "onPrimaryPressed" => "Text and icons on the pressed main button.",
        "secondaryAction" => "Other buttons, such as Cancel.",
        "onSecondaryAction" => "Text and icons on secondary buttons.",
        "inputBackground" => "The background of editable fields.",
        "inputText" => "Text entered in a field.",
        "placeholder" => "Hint text in an empty field.",
        "inputBorder" => "Outlines around input fields.",
        "selectedBackground" => "The highlight behind a selected item.",
        "selectedForeground" => "Text and icons on a selected item.",
        "linkText" => "Clickable text links.",
        "linkHover" => "A link under the pointer.",
        "modalScrim" => "The overlay that dims the window behind a dialog.",
        "graphicAccent" => "Highlighted details in graphics and illustrations.",
        "successBackground" => "The background of success messages.",
        "successForeground" => "Text and icons in success messages.",
        "warningBackground" => "The background of warnings.",
        "warningForeground" => "Text and icons in warnings.",
        "errorBackground" => "The background of error messages.",
        "errorForeground" => "Text and icons in error messages.",
        "informationBackground" => "The background of informational messages.",
        "informationForeground" => "Text and icons in informational messages.",
        _ => Words(role)
    };

    internal static string[] Choices(string key) =>
        key == "appearance" ? Appearances : SwatchChoices;

    // Keep incomplete input as text until Apply validates the complete draft.
    internal static JsonValue Opacity(string text)
    {
        var number = text.Trim();
        if (number.StartsWith('.')) number = "0" + number;
        if (double.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value))
        {
            // Retain the exact digits entered, including fractions too precise for a double.
            try { return JsonNode.Parse(number)!.AsValue(); }
            catch (System.Text.Json.JsonException) { }
        }
        return JsonValue.Create(text);
    }

    internal static bool IsHex(string? hex) => hex is { Length: 7 } && hex[0] == '#' &&
        !hex.AsSpan(1).ContainsAnyExcept("0123456789abcdefABCDEF");
}

// Both editors bind to the same draft. Only Apply commits it to the collection.
internal sealed class ThemeDraft
{
    private readonly JsonObject theme;
    private readonly Dictionary<string, string> colors;

    internal ThemeDraft(JsonObject detachedTheme)
    {
        theme = detachedTheme;
        colors = ThemeFile.Swatches.ToDictionary(key => key, key => theme["swatches"]![key]!.ToString());
    }

    internal string? LinkedId
    {
        get => theme["pairedThemeId"]?.ToString();
        set
        {
            if (value == null) theme.Remove("pairedThemeId");
            else theme["pairedThemeId"] = value;
        }
    }

    internal ThemeLinkChoice[] LinkChoices(CollectionSession session) => ThemeLinks.Choices(theme, session.Themes);
    private string Opposite => this["appearance"] == "light" ? "dark" : "light";
    internal string LinkLabel => $"Linked {Opposite} theme";
    internal string LinkHelp(int count) => count == 1
        ? $"Create or import a {Opposite} theme, or unlink an existing one to make it available here."
        : $"Choose a {Opposite} theme in this collection or select Unlinked to remove the link. Apply updates both themes.";

    private JsonObject Section(string key)
    {
        if (colors.ContainsKey(key)) return theme["swatches"]!.AsObject();
        if (ThemeFile.Roles.Contains(key)) return theme["roles"]!.AsObject();
        return theme;
    }

    internal string this[string key]
    {
        get => Section(key)[key]?.ToString() ?? (key == "scrimOpacity" ? ThemeFields.DefaultOpacity : "");
        set
        {
            if (key == "appearance" && value != this[key]) LinkedId = null;
            Section(key)[key] = key switch
            {
                "scrimOpacity" => ThemeFields.Opacity(value),
                _ => JsonValue.Create(value)
            };
            if (key is "description" or "scrimOpacity") ThemeFile.NormalizeTheme(theme);
            if (colors.ContainsKey(key) && ThemeFields.IsHex(value)) colors[key] = value;
        }
    }

    // A color can serve several roles. Prefer familiar uses for the short
    // heading, but always derive the name from the current assignments.
    private static readonly string[] DisplayOrder = new[]
    {
        "primaryText", "appBackground", "primaryAction", "controlBorder", "surface"
    }.Union(ThemeFile.Roles).ToArray();

    private IEnumerable<string> AssignedRoles(string key) =>
        DisplayOrder.Where(role => theme["roles"]![role]!.GetValue<string>() == key);

    internal string SwatchName(string key) => AssignedRoles(key).FirstOrDefault() is string role
        ? ThemeFields.Words(role) : $"Unused {key[1..]}";

    internal string SwatchHint(string key)
    {
        var roles = AssignedRoles(key).ToArray();
        if (roles.Length == 0) return "No roles use this color. Assign one in Color roles.";
        static string Name(string role) => $"{ThemeFields.Words(role)} ({role})";
        string hint = $"{Name(roles[0])}\n{ThemeFields.Purpose(roles[0])}";
        if (roles.Length > 1)
            hint += "\n\nAlso used for\n" + string.Join("\n", roles.Skip(1).Select(Name));
        return hint;
    }

    internal JsonObject Snapshot() => theme.DeepClone().AsObject();

    internal void Apply(CollectionSession session, int index) => session.Apply(index, theme);

    internal bool HasChanges(CollectionSession session, int index) =>
        index < 0 || index >= session.Themes.Count || !JsonNode.DeepEquals(theme, session.Themes[index]);

    internal string? ValidationWarning => ColorWarning ??
        (string.IsNullOrWhiteSpace(this["name"]) ? "Enter a theme name." :
        ThemeFile.ValidOpacity(theme) ? null : "Enter dialog background dimming from 0 to 1.");

    internal string? ColorWarning => ThemeFile.Swatches.FirstOrDefault(key => !ThemeFields.IsHex(this[key]))
        is string bad ? $"{SwatchName(bad)} needs a six-digit hex value, such as #2266CC." : null;

    // Keep the last valid color per swatch, even when a role changes during typing.
    // The modal picker can temporarily replace that color without changing the draft.
    internal void PreviewColor(string key, string hex)
    {
        if (!ThemeFields.IsHex(hex)) throw new ArgumentException("Expected #RRGGBB.", nameof(hex));
        colors[key] = hex;
    }

    internal string Color(string key) => colors[key];
    internal string RoleHex(string role) => colors[this[role]];
    internal string Appearance => this["appearance"] == "light" ? "Light theme" : "Dark theme";
}
