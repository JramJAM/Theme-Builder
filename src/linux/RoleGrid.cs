// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    private readonly Box assignments = Column(5);
    internal readonly Entry RoleSearch = Search("Find a role");
    internal readonly DropDown RoleFilter = DropDown.NewFromStrings(["All colors", .. ThemeFile.Swatches]);
    internal readonly Dictionary<string, Box> RoleRows = [];
    internal readonly Dictionary<(string Role, string Swatch), ToggleButton> Cells = [];
    private readonly List<Label> roleLabels = [];
    private readonly List<Box> roleColumns = [];
    private readonly List<(Box Row, string[] Roles)> legends = [];
    private readonly Label matches = Text("", "dim-label"), none = Text("No matching roles. Clear the filters to see all 40.");
    private readonly Button clearRoles = Button.NewWithLabel("Clear");

    private void BuildRoles()
    {
        workspace.Append(assignments);
        var tools = Row();
        assignments.Append(tools);
        tools.Append(Text("Color roles", "heading"));
        tools.Append(matches);
        tools.Append(Text("", null, true));
        tools.Append(RoleSearch);
        tools.Append(RoleFilter);
        tools.Append(clearRoles);
        clearRoles.OnClicked += (_, _) =>
        {
            RoleSearch.SetText("");
            RoleFilter.Selected = 0;
        };
        RoleSearch.OnChanged += (_, _) => FilterRoles();
        RoleFilter.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "selected") FilterRoles();
        };

        var columns = Row(16);
        columns.Homogeneous = true;
        columns.AddCssClass("compact");
        foreach (var groups in EditorLayout.Columns)
        {
            var column = Column(1);
            column.Homogeneous = true;
            column.Valign = Align.Fill;
            columns.Append(column);
            roleColumns.Add(column);
            foreach (var (caption, roles) in groups)
            {
                var heading = Row(3);
                heading.Append(Text(caption, "role-heading", true));
                foreach (var key in ThemeFile.Swatches)
                {
                    var label = Text(key, "dim-label");
                    label.Xalign = .5f;
                    label.WidthRequest = 27;
                    heading.Append(label);
                    roleLabels.Add(label);
                }
                legends.Add((heading, roles));
                column.Append(heading);
                foreach (var role in roles)
                {
                    var row = RoleRows[role] = Row(3);
                    var name = ThemeFields.Words(role);
                    var label = Text(name, null, true);
                    label.TooltipText = name;
                    row.Append(label);
                    foreach (var key in ThemeFile.Swatches) row.Append(Cell(role, key));
                    column.Append(row);
                }
            }
        }
        assignments.Append(none);
        var scroll = Scroll(columns);
        scroll.MinContentHeight = 160;
        columns.Vexpand = true;
        assignments.Append(scroll);
    }

    private ToggleButton Cell(string role, string key)
    {
        var cell = Cells[(role, key)] = ToggleButton.New();
        cell.AddCssClass("role-cell");
        cell.AddCssClass("flat");
        cell.WidthRequest = 27;
        var chip = DrawingArea.New();
        chip.SetDrawFunc((_, cr, width, height) =>
        {
            if (!RgbColor.TryParse(draft.Color(key), out var c)) return;
            double x = width / 2d, y = height / 2d;
            double w = Math.Min(x - 1, cell.Active ? 11 : 9), h = cell.Active ? 8 : 7;
            cr.Rectangle(x - w, y - h, w * 2, h * 2);
            cr.SetSourceRgba(c.R / 255d, c.G / 255d, c.B / 255d, cell.Active ? 1 : .36);
            cr.FillPreserve();
            cr.SetSourceRgba(.5, .5, .5, .6);
            cr.LineWidth = 1;
            cr.Stroke();
            if (!cell.Active) return;
            var ink = EditorLayout.Contrast(c.Hex, "#FFFFFF") >= 4.5 ? 1 : 0;
            cr.SetSourceRgb(ink, ink, ink);
            cr.MoveTo(x - 4, y);
            cr.LineTo(x - 1, y + 3);
            cr.LineTo(x + 4, y - 3);
            cr.LineWidth = 2;
            cr.Stroke();
        });
        cell.Child = chip;
        cell.OnClicked += (_, _) =>
        {
            if (draft[role] != key) Change(role, key);
            else cell.Active = true;
        };
        var keys = EventControllerKey.New();
        keys.OnKeyPressed += (_, e) =>
        {
            int dx = e.Keyval switch { Gdk.Constants.KEY_Left => -1, Gdk.Constants.KEY_Right => 1, _ => 0 };
            int dy = e.Keyval switch { Gdk.Constants.KEY_Up => -1, Gdk.Constants.KEY_Down => 1, _ => 0 };
            if (dx == 0 && dy == 0) return false;
            var rows = RoleRows.Keys.Where(r => RoleRows[r].Visible).ToArray();
            var row = Math.Clamp(Array.IndexOf(rows, role) + dy, 0, rows.Length - 1);
            var col = Math.Clamp(Array.IndexOf(ThemeFields.Choices("role"), key) + dx, 0, ThemeFile.Swatches.Count - 1);
            Cells[(rows[row], ThemeFile.Swatches[col])].GrabFocus();
            return true;
        };
        cell.AddController(keys);
        return cell;
    }

    private void RefreshCells(string? swatch)
    {
        foreach (var ((role, key), cell) in Cells)
        {
            if (swatch != null && swatch != key) continue;
            cell.TooltipText = $"{ThemeFields.Words(role)} · {key} · {draft.Color(key)}";
            cell.Child!.QueueDraw();
        }
    }

    private void RefreshRoles()
    {
        foreach (var (key, button) in usages)
        {
            var n = ThemeFile.Roles.Count(role => draft[role] == key);
            button.Label = n == 1 ? "1 role ›" : $"{n} roles ›";
        }
        foreach (var ((role, key), cell) in Cells)
        {
            cell.Active = draft[role] == key;
            cell.Child!.QueueDraw();
        }
        FilterRoles();
    }

    private void FilterRoles()
    {
        if (draft == null) return;
        var query = RoleSearch.GetText().Trim();
        var index = RoleFilter.Selected;
        var n = 0;
        foreach (var (role, row) in RoleRows)
        {
            row.Visible = ThemeFields.Words(role).Contains(query, StringComparison.OrdinalIgnoreCase)
                && (index == 0 || draft[role] == ThemeFile.Swatches[(int)index - 1]);
            if (row.Visible) n++;
        }
        foreach (var (heading, keys) in legends) heading.Visible = keys.Any(role => RoleRows[role].Visible);
        clearRoles.Visible = query.Length != 0 || index > 0;
        matches.SetText(clearRoles.Visible ? $"{n} of 40" : "40");
        foreach (var column in roleColumns) column.Valign = clearRoles.Visible ? Align.Start : Align.Fill;
        none.Visible = n == 0;
    }
}
