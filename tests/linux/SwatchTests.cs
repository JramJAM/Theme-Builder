// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using JAMThemeBuilder;

internal static partial class Program
{
    private static void CheckRoleHeaders(MainWindow w, string third)
    {
        foreach (var (i, key) in ThemeFile.Swatches.Index())
        {
            var expected = $"Color {i + 1} · {(i == 2 ? third : w.Fields[key].GetText())}";
            foreach (var (_, roles) in EditorLayout.Columns.SelectMany(column => column))
            {
                var heading = w.RoleRows[roles[0]].GetPrevSibling()!;
                var square = VisibleChildren(heading).OfType<Gtk.DrawingArea>().ElementAt(i);
                var number = (Gtk.Label)square.GetNextSibling()!;
                var cell = w.Cells[(roles[0], key)];
                Check(number.GetText() == (i + 1).ToString() && square.GetParent()!.TooltipText == expected &&
                    cell.TooltipText == $"{ThemeFields.Words(roles[0])} · {expected}",
                    $"Header or role cell for {roles[0]} should show {expected}.");
            }
        }
    }

    private static async Task TestSwatches(MainWindow w, string? captures)
    {
        foreach (var (i, key) in ThemeFile.Swatches.Index())
        {
            var field = w.Fields[key];
            var sample = (Gtk.ToggleButton)field.GetPrevSibling()!;
            var heading = sample.GetPrevSibling()!;
            var name = $"Color {i + 1}";
            Check(((Gtk.Label)heading.GetFirstChild()!).GetText() == name &&
                field.TooltipText!.StartsWith(name) && sample.TooltipText == $"Choose {name}" &&
                heading.GetLastChild()!.TooltipText!.EndsWith(name), $"Missing {name} controls.");
        }
        var picker = (Gtk.Label)w.Picker.Summary.GetFirstChild()!;
        var entry = w.Fields["s3"];
        Check(entry.GrabFocus() && picker.GetText() == "Color 3", "Wrong picker heading.");
        entry.SetText("#AB12CD");
        entry.SetText("#A");
        Check(w.Status.GetText().Contains("Color 3"), "Missing color name in validation.");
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
        await WaitUntil(() => entry.GetText() == "#236BB5", "Reset did not restore Color 3.");
        var usage = w.Fields["s5"].GetPrevSibling()!.GetPrevSibling()!.GetLastChild()!;
        Check(usage.GrabFocus() && usage.Activate(), "Role link is not accessible.");
        await WaitUntil(() => w.Tab == 2 && w.RoleFilter.Selected == 5, "Role link did not filter.");
        Check(((Gtk.StringList)w.RoleFilter.Model!).GetString(5) == "Color 5" &&
            w.RoleRows.All(pair => pair.Value.Visible == w.Cells[(pair.Key, "s5")].Active),
            "Color 5 filter lost the underlying swatch.");
        w.RoleFilter.Selected = 0;
        scroll.Vadjustment!.Value = 0;
        CheckRoleHeaders(w, "#236BB5");
        w.CancelEdit();
    }
}
