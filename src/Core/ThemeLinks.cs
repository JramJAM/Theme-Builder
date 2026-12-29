// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

internal sealed record ThemeLinkChoice(string? Id, string Label);

internal static class ThemeLinks
{
    internal static bool Same(string? a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    // Share the collection order and pairing rules between the sidebar and picker.
    // A one-way, absent or same-mode partner never hides an entry.
    internal static IEnumerable<(int First, int? Partner)> Groups(JsonArray themes)
    {
        var indices = themes.Index().ToDictionary(entry => entry.Item!["id"]!.ToString(),
            entry => entry.Index, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < themes.Count; i++)
        {
            var theme = themes[i]!;
            if (theme["pairedThemeId"]?.ToString() is string target &&
                indices.TryGetValue(target, out int other) &&
                Same(themes[other]!["pairedThemeId"]?.ToString(), theme["id"]!.ToString()) &&
                ThemeFields.Mode(themes[other]!) != ThemeFields.Mode(theme))
            {
                if (i < other) yield return (i, other);
            }
            else yield return (i, null);
        }
    }

    private static bool Eligible(JsonObject theme, JsonObject other) =>
        !Same(theme["id"]!.ToString(), other["id"]!.ToString()) &&
        theme["appearance"]!.ToString() != other["appearance"]!.ToString() &&
        (other["pairedThemeId"] == null || Same(other["pairedThemeId"]!.ToString(), theme["id"]!.ToString()));

    internal static ThemeLinkChoice[] Choices(JsonObject theme, JsonArray themes)
    {
        var choices = new List<ThemeLinkChoice> { new(null, "Unlinked") };
        var names = themes.Where(t => Eligible(theme, t!.AsObject()))
            .GroupBy(t => t!["name"]!.ToString(), StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < themes.Count; i++)
        {
            var other = themes[i]!.AsObject();
            if (!Eligible(theme, other)) continue;
            string name = other["name"]!.ToString();
            if (names.Contains(name) || Same(name, "Unlinked")) name += $" (theme {i + 1})";
            choices.Add(new(other["id"]!.ToString(), name));
        }
        // A single-theme export may have a partner outside this file. Keep
        // that reference until the user explicitly changes it.
        if (theme["pairedThemeId"]?.ToString() is string id && !choices.Any(c => Same(c.Id, id)))
            choices.Add(new(id, "Partner unavailable"));
        return choices.ToArray();
    }

    internal static JsonObject? Partner(JsonObject theme, JsonArray themes)
    {
        if (theme["pairedThemeId"]?.ToString() is not string id) return null;
        var other = themes.FirstOrDefault(t => Same(t!["id"]!.ToString(), id))?.AsObject();
        return other != null && Eligible(theme, other) ? other : null;
    }

    internal static void ClearReferences(JsonArray themes, string id, string? except = null)
    {
        foreach (var item in themes)
            if (Same(item!["pairedThemeId"]?.ToString(), id) && !Same(item["id"]!.ToString(), except))
                item.AsObject().Remove("pairedThemeId");
    }

    // Only reconcile explicit link edits. Other changes must preserve links
    // to partners that are installed separately or absent from this file.
    internal static void Update(JsonArray themes, JsonObject edited, string? previous)
    {
        string? next = edited["pairedThemeId"]?.ToString();
        if (Same(previous, next)) return;
        string id = edited["id"]!.ToString();
        ClearReferences(themes, id, next);
        if (next == null) return;
        var other = Partner(edited, themes) ??
            throw new InvalidDataException("Choose an unlinked theme with the opposite appearance.");
        other["pairedThemeId"] = id;
    }
}
