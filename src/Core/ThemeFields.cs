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
    internal static readonly string[] Treatments = ["hover", "pressed", "selected", "focus", "disabled"];
    internal static readonly string[] TreatmentFields = [.. Treatments, "scrimOpacity"];
    private static readonly string[] Appearances = ["light", "dark"];
    private static readonly string[] SwatchChoices = [.. ThemeFile.Swatches];

    internal static string Words(string key) => key switch
    {
        "id" => "Unique ID",
        "scrimOpacity" => "Scrim opacity (0–1)",
        _ when ThemeFile.Swatches.Contains(key) => key,
        _ => char.ToUpperInvariant(key[0]) + Regex.Replace(key[1..], "[A-Z]", m => " " + m.Value.ToLowerInvariant())
    };

    internal static string[] Choices(string key) =>
        key == "appearance" ? Appearances : SwatchChoices;

    // Keep incomplete input as text until Apply validates the complete draft.
    internal static JsonValue SourceOrder(string text) =>
        int.TryParse(text, out var value) ? JsonValue.Create(value) : JsonValue.Create(text);

    internal static JsonValue Opacity(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? JsonValue.Create(value) : JsonValue.Create(text);

    internal static bool IsHex(string? hex) => hex is { Length: 7 } && hex[0] == '#' &&
        !hex.AsSpan(1).ContainsAnyExcept("0123456789abcdefABCDEF");
}

// Both editors bind to the same draft. Only Apply commits it to the collection.
internal sealed class ThemeDraft
{
    private readonly JsonObject theme;
    private readonly Dictionary<string, string> colors;
    private string version;

    internal ThemeDraft(CollectionSession session, JsonObject detachedTheme)
    {
        theme = detachedTheme;
        version = session.Document["collectionVersion"]!.ToString();
        colors = ThemeFile.Swatches.ToDictionary(key => key, key => theme["swatches"]![key]!.ToString());
    }

    private JsonObject Section(string key)
    {
        if (colors.ContainsKey(key)) return theme["swatches"]!.AsObject();
        if (ThemeFile.Roles.Contains(key)) return theme["roles"]!.AsObject();
        if (ThemeFields.TreatmentFields.Contains(key)) return theme["treatments"]!.AsObject();
        return theme;
    }

    internal string this[string key]
    {
        get => key == "collectionVersion" ? version : Section(key)[key]!.ToString();
        set
        {
            if (key == "collectionVersion") { version = value; return; }
            Section(key)[key] = key switch
            {
                "sourceOrder" => ThemeFields.SourceOrder(value),
                "scrimOpacity" => ThemeFields.Opacity(value),
                _ => JsonValue.Create(value)
            };
            if (colors.ContainsKey(key) && ThemeFields.IsHex(value)) colors[key] = value;
        }
    }

    internal void Apply(CollectionSession session, int index) => session.Apply(index, theme, version);

    internal string? ColorWarning => ThemeFile.Swatches.FirstOrDefault(key => !ThemeFields.IsHex(this[key]))
        is string bad ? $"Enter a six-digit hex color for {bad}, such as #2266CC." : null;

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
    internal bool UnderlineHover => this["hover"] == "underline";
    internal bool OutlinePressed => this["pressed"] == "inset-outline";
}
