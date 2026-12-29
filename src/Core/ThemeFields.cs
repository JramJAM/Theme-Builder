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

    internal static string Words(string key) => key switch
    {
        "scrimOpacity" => "Dialog background dimming",
        _ when ThemeFile.Swatches.Contains(key) => $"Color {key[1..]}",
        _ => char.ToUpperInvariant(key[0]) + Regex.Replace(key[1..], "[A-Z]", m => " " + m.Value.ToLowerInvariant())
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
            Section(key)[key] = key switch
            {
                "scrimOpacity" => ThemeFields.Opacity(value),
                _ => JsonValue.Create(value)
            };
            if (key is "description" or "scrimOpacity") ThemeFile.NormalizeTheme(theme);
            if (colors.ContainsKey(key) && ThemeFields.IsHex(value)) colors[key] = value;
        }
    }

    internal JsonObject Snapshot() => theme.DeepClone().AsObject();

    internal void Apply(CollectionSession session, int index) => session.Apply(index, theme);

    internal bool HasChanges(CollectionSession session, int index) =>
        index < 0 || index >= session.Themes.Count || !JsonNode.DeepEquals(theme, session.Themes[index]);

    internal string? ValidationWarning => ColorWarning ??
        (string.IsNullOrWhiteSpace(this["name"]) ? "Enter a theme name." :
        ThemeFile.ValidOpacity(theme) ? null : "Enter dialog background dimming from 0 to 1.");

    internal string? ColorWarning => ThemeFile.Swatches.FirstOrDefault(key => !ThemeFields.IsHex(this[key]))
        is string bad ? $"{ThemeFields.Words(bad)} needs a six-digit hex value, such as #2266CC." : null;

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
