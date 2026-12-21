// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace JAMThemeBuilder;

internal static class ThemeFields
{
    internal static readonly string[] Treatments = ["hover", "pressed", "selected", "focus", "disabled"];

    internal static string Words(string key) =>
        char.ToUpperInvariant(key[0]) + Regex.Replace(key[1..], "[A-Z]", m => " " + m.Value.ToLowerInvariant());

    // Keep incomplete input as text until Apply validates the complete draft.
    internal static JsonValue SourceOrder(string text) =>
        int.TryParse(text, out var value) ? JsonValue.Create(value) : JsonValue.Create(text);

    internal static JsonValue Opacity(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? JsonValue.Create(value) : JsonValue.Create(text);

    internal static bool IsHex(string? hex) => hex is { Length: 7 } && hex[0] == '#' &&
        !hex.AsSpan(1).ContainsAnyExcept("0123456789abcdefABCDEF");

    internal static string? RoleHex(JsonObject theme, string role)
    {
        var key = theme["roles"]?[role]?.ToString();
        var hex = key is null ? null : theme["swatches"]?[key]?.ToString();
        return IsHex(hex) ? hex : null;
    }
}
