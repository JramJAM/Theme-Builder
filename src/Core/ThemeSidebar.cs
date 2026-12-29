// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

// The sidebar is a view of the collection. Switching a row never reorders
// records, changes the document, or selects an application palette.
internal sealed class ThemeSidebar
{
    internal IReadOnlyList<ThemeRow> Rows { get; private set; } = [];
    private int[] positions = [];

    internal int RowOf(int themeIndex) =>
        themeIndex >= 0 && themeIndex < positions.Length ? positions[themeIndex] : -1;

    internal int Refresh(JsonArray themes, int selectedIndex)
    {
        var active = Rows.Where(row => row.Paired).Select(row => row.Theme["id"]!.ToString())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var variants = ThemeFields.VariantNames(themes);
        var rows = new List<ThemeRow>();
        positions = new int[themes.Count];
        if (themes.Count > 0) selectedIndex = Math.Clamp(selectedIndex, 0, themes.Count - 1);
        foreach (var (i, partner) in ThemeLinks.Groups(themes))
        {
            var theme = themes[i]!.AsObject();
            if (partner is int other)
            {
                positions[i] = positions[other] = rows.Count;
                var row = new ThemeRow(i, theme, true, other, themes[other]!.AsObject());
                if (selectedIndex == other || (selectedIndex != i && active.Contains(themes[other]!["id"]!.ToString())))
                    row.Toggle();
                rows.Add(row);
            }
            else
            {
                positions[i] = rows.Count;
                rows.Add(new ThemeRow(i, theme, variants.Contains(theme["name"]!.ToString())));
            }
        }
        Rows = rows;
        return RowOf(selectedIndex);
    }
}

internal sealed class ThemeRow(int index, JsonObject theme, bool showMode,
    int partnerIndex = -1, JsonObject? partner = null)
{
    internal int Index => index;
    internal int IndexAfterRemoval => !Paired ? index : partnerIndex > index ? partnerIndex - 1 : partnerIndex;
    internal JsonObject Theme => theme;
    internal bool Paired => partner != null;
    internal bool ShowMode => showMode;
    internal bool Dark => theme["appearance"]!.ToString() == "dark";
    internal string Name => theme["name"]!.ToString();
    internal string Label => $"{Name}, {ThemeFields.Mode(theme)}";
    internal string ToggleHelp => partner == null ? "" :
        $"Edit {partner["name"]} ({ThemeFields.Mode(partner)}). The app appearance stays the same.";

    internal void Toggle()
    {
        if (partner == null) return;
        (index, partnerIndex) = (partnerIndex, index);
        (theme, partner) = (partner, theme);
    }

    internal bool Match(string query)
    {
        bool Matches(JsonObject item) =>
            $"{item["name"]} {item["appearance"]} {item["id"]} {item["description"]}"
                .Contains(query, StringComparison.OrdinalIgnoreCase);

        if (query.Length == 0 || Matches(theme)) return true;
        if (partner == null || !Matches(partner)) return false;
        Toggle();
        return true;
    }
}
