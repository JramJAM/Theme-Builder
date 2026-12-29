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
    private bool? currentDark;
    private int deferredIndex = -1;

    internal int RowOf(int themeIndex) =>
        themeIndex >= 0 && themeIndex < positions.Length ? positions[themeIndex] : -1;

    // On open (-1), start at the first alphabetical row. For edits, follow the
    // selected document index and keep other pairs on their current variants.
    internal int Refresh(JsonArray themes, int selectedIndex, bool dark, bool followMode = false)
    {
        if (selectedIndex < 0 || currentDark != dark) Rows = [];
        currentDark = dark;
        var active = Rows.Where(row => row.Paired).Select(row => row.Theme["id"]!.ToString())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var variants = ThemeFields.VariantNames(themes);
        var rows = new List<ThemeRow>();
        positions = new int[themes.Count];
        selectedIndex = Math.Min(selectedIndex, themes.Count - 1);
        foreach (var (i, partner) in ThemeLinks.Groups(themes))
        {
            var theme = themes[i]!.AsObject();
            if (partner is int other)
            {
                var alternate = themes[other]!.AsObject();
                var row = new ThemeRow(i, theme, true, other, alternate);
                bool selected = selectedIndex == i || selectedIndex == other;
                bool useAlternate;
                if (deferredIndex == i || deferredIndex == other || (selected && followMode))
                    useAlternate = row.Dark != dark;
                else if (selected)
                    useAlternate = selectedIndex == other;
                else
                    useAlternate = active.Contains(alternate["id"]!.ToString()) ||
                        (!active.Contains(theme["id"]!.ToString()) && row.Dark != dark);
                if (useAlternate) row.Toggle();
                rows.Add(row);
            }
            else
            {
                rows.Add(new ThemeRow(i, theme, variants.Contains(theme["name"]!.ToString())));
            }
        }
        deferredIndex = -1;
        SetRows(rows);
        return selectedIndex < 0 && Rows.Count > 0 ? 0 : RowOf(selectedIndex);
    }

    // Repeated appearance notifications must not undo a manual row toggle.
    // Keep an open draft on its original record until Apply or Cancel refreshes it.
    internal bool SyncAppearance(bool dark, int protectedIndex = -1)
    {
        if (currentDark == dark) return false;
        currentDark = dark;
        deferredIndex = -1;
        bool changed = false;
        foreach (var row in Rows)
        {
            if (!row.Paired || row.Dark == dark) continue;
            if (row.Index == protectedIndex)
            {
                deferredIndex = protectedIndex;
                continue;
            }
            row.Toggle();
            changed = true;
        }
        return changed;
    }

    // A search or a variant switch can change the displayed name of a linked pair.
    internal bool Resort()
    {
        var previous = Rows;
        SetRows(previous);
        return !Rows.SequenceEqual(previous);
    }

    private void SetRows(IEnumerable<ThemeRow> rows)
    {
        Rows = rows.OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(row => row.FirstIndex).ToArray();
        foreach (var (position, row) in Rows.Index())
        {
            positions[row.Index] = position;
            if (row.Paired) positions[row.PartnerIndex] = position;
        }
    }

    internal int IndexAfterRemoval(int index)
    {
        int position = RowOf(index);
        int next = Rows[position].PartnerIndex;
        if (next < 0)
        {
            if (Rows.Count == 1) return -1;
            next = Rows[position + 1 < Rows.Count ? position + 1 : position - 1].Index;
        }
        return next > index ? next - 1 : next;
    }
}

internal sealed class ThemeRow(int index, JsonObject theme, bool showMode,
    int partnerIndex = -1, JsonObject? partner = null)
{
    internal int Index => index;
    internal int PartnerIndex => partnerIndex;
    internal int FirstIndex => Paired ? Math.Min(index, partnerIndex) : index;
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
