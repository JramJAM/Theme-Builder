// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using JAMThemeBuilder;

internal static partial class Program
{
    private static Gtk.Label Heading(MainWindow w, string key) =>
        (Gtk.Label)w.Fields[key].GetPrevSibling()!.GetPrevSibling()!.GetFirstChild()!;

    private static void CheckRoleHeaders(MainWindow w, string third)
    {
        foreach (var (i, key) in ThemeFile.Swatches.Index())
        {
            var expected = $"{Heading(w, key).GetText()} · {(i == 2 ? third : w.Fields[key].GetText())}";
            foreach (var (_, roles) in EditorLayout.Columns.SelectMany(column => column))
            {
                var heading = w.RoleRows[roles[0]].GetPrevSibling()!;
                var square = VisibleChildren(heading).OfType<Gtk.DrawingArea>().ElementAt(i);
                var number = (Gtk.Label)square.GetNextSibling()!;
                var cell = w.Cells[(roles[0], key)];
                Check(number.GetText() == (i + 1).ToString() &&
                    square.GetParent()!.TooltipText == $"{expected}\n{Heading(w, key).TooltipText}" &&
                    cell.TooltipText == $"{ThemeFields.Words(roles[0])} · {expected}",
                    $"Header or role cell for {roles[0]} should show {expected}.");
            }
        }
    }

    private static async Task TestSwatches(MainWindow w, string? captures)
    {
        var draft = new ThemeDraft(w.Session.Themes[0]!.AsObject());
        foreach (var (role, row) in w.RoleRows)
            Check(row.GetFirstChild()!.TooltipText == $"{ThemeFields.Words(role)} ({role})\n{ThemeFields.Purpose(role)}",
                $"Missing purpose for {role}.");
        foreach (var (i, key) in ThemeFile.Swatches.Index())
        {
            var field = w.Fields[key];
            var sample = (Gtk.ToggleButton)field.GetPrevSibling()!;
            var heading = sample.GetPrevSibling()!;
            var name = draft.SwatchName(key);
            var hint = draft.SwatchHint(key);
            Check(!Heading(w, key).GetLayout().IsEllipsized() &&
                sample.GetHeight() == w.Fields["s1"].GetPrevSibling()!.GetHeight(), $"Uneven or clipped {name} swatch.");
            Check(Heading(w, key).GetText() == name && Heading(w, key).TooltipText == hint &&
                field.TooltipText == $"{name} hex value (#RRGGBB)\n{hint}" && sample.TooltipText == $"Choose {name}\n{hint}" &&
                heading.GetLastChild()!.TooltipText!.EndsWith($"{name}\n{hint}") &&
                ((Gtk.StringList)w.RoleFilter.Model!).GetString((uint)i + 1) == name, $"Missing {name} controls.");
        }
        var picker = (Gtk.Label)w.Picker.Summary.GetFirstChild()!;
        var entry = w.Fields["s3"];
        Check(entry.GrabFocus() && picker.GetText() == "Primary action", "Wrong picker heading.");
        entry.SetText("#AB12CD");
        entry.SetText("#A");
        Check(w.Status.GetText().Contains("Primary action"), "Missing role name in validation.");
        w.SelectTab(2);
        await WaitUntil(() => w.Cells[("appBackground", "s1")].GetWidth() > 0, "Grid did not appear.");
        CheckRoleHeaders(w, "#AB12CD");
        var first = w.RoleRows["appBackground"];
        var last = w.Cells[("graphicAccent", "s5")];
        var scroll = (Gtk.ScrolledWindow)first.GetAncestor(Gtk.ScrolledWindow.GetGType())!;
        Check(!((Gtk.Label)first.GetFirstChild()!).GetLayout().IsEllipsized() &&
            scroll.Vadjustment!.Upper > scroll.Vadjustment.PageSize, "Compact roles are squeezed.");
        await Inspect(w.Window, captures, "roles-compact");
        Check(last.GrabFocus(), "Last role cannot take focus.");
        await WaitUntil(() => scroll.Vadjustment!.Value > 0, "Keyboard navigation did not scroll the roles.");
        w.Cells[("appBackground", "s1")].GrabFocus();
        w.SelectTab(0);
        var reset = w.Picker.Summary.GetLastChild()!;
        Check(reset.GrabFocus() && reset.Activate(), "Reset is not accessible.");
        await WaitUntil(() => entry.GetText() == "#236BB5", "Reset did not restore Primary action.");
        Check(w.Fields["s5"].GrabFocus() && picker.GetText() == "App background", "Wrong background label.");
        var usage = w.Fields["s5"].GetPrevSibling()!.GetPrevSibling()!.GetLastChild()!;
        Check(usage.GrabFocus() && usage.Activate(), "Role link is not accessible.");
        await WaitUntil(() => w.Tab == 2 && w.RoleFilter.Selected == 5, "Role link did not filter.");
        await Inspect(w.Window, captures, "filtered-compact");
        Check(((Gtk.StringList)w.RoleFilter.Model!).GetString(5) == "App background" &&
            w.RoleRows.All(pair => pair.Value.Visible == w.Cells[(pair.Key, "s5")].Active),
            "App background filter lost the underlying swatch.");
        foreach (var role in new[] { "appBackground", "alternateSurface", "decorativeBorder" })
        {
            Check(w.Cells[(role, "s2")].Activate(), $"Cannot move {role} while filtering.");
            await WaitUntil(() => w.Cells[(role, "s2")].Active, $"Failed to move {role}.");
            Check(w.RoleFilter.Selected == 5 && !w.RoleRows[role].Visible &&
                !Heading(w, "s5").TooltipText!.Contains($"({role})") && Heading(w, "s2").TooltipText!.Contains($"({role})"),
                "A role change lost the active filter or left stale hints.");
        }
        Check(picker.GetText() == "Unused 5" && Heading(w, "s5").GetText() == "Unused 5" &&
            ((Gtk.StringList)w.RoleFilter.Model!).GetString(5) == "Unused 5" &&
            w.RoleRows.Values.All(row => !row.Visible), "Unused swatch did not update.");
        w.RoleFilter.Selected = 0;
        scroll.Vadjustment!.Value = 0;
        CheckRoleHeaders(w, "#236BB5");
        w.CancelEdit();
        Check(picker.GetText() == "App background" && Heading(w, "s2").GetText() == "Surface",
            "Cancel did not restore the selected theme's labels.");
    }
}
