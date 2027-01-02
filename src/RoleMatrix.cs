// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private readonly Dictionary<string, Grid> roleRows = new();
    private readonly List<(Grid Header, string[] Keys)> groups = new();
    internal readonly Dictionary<(string Role, string Slot), Button> Cells = new();
    private readonly Dictionary<string, SolidColorBrush> ticks = new();
    private readonly List<(string Slot, TextBlock Number)> headingNumbers = new();
    private Button? currentCell;

    private static Grid MatrixLine(string name, bool header)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = Star(4.85), MinWidth = 143 });
        foreach (var slot in ThemeFile.Swatches)
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = Star() });
        var label = new TextBlock { Text = header ? name : ThemeFields.Words(name), FontSize = 12, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = header ? name : $"{ThemeFields.Words(name)} ({name})\n{ThemeFields.Purpose(name)}" };
        if (header)
        {
            label.FontWeight = FontWeights.SemiBold;
            label.SetResourceReference(ForegroundProperty, "AccentTextFillColorPrimaryBrush");
        }
        else
        {
            var line = new Border { BorderThickness = new Thickness(0, 0, 0, 1) };
            line.SetResourceReference(Border.BorderBrushProperty, "DividerStrokeColorDefaultBrush");
            Grid.SetColumnSpan(line, 6);
            row.Children.Add(line);
        }
        row.Children.Add(label);
        return row;
    }

    private void BuildMatrix()
    {
        Palette.SizeChanged += (_, e) =>
        {
            if (PaletteLayout(e.PreviousSize.Width) != PaletteLayout(e.NewSize.Width)) UpdateUsage();
        };
        // Reuse each live brush for the palette, role cells and column headings.
        RoleFilter.Items.Add(new ComboBoxItem { Content = "All colors" });
        foreach (var key in ThemeFile.Swatches)
        {
            colors[key] = new SolidColorBrush();
            ticks[key] = new SolidColorBrush();
            RoleFilter.Items.Add(new ComboBoxItem { Content = ThemeFields.Words(key), Tag = key });
        }
        foreach (var column in EditorLayout.Columns)
        {
            var stack = new UniformGrid { Columns = 1, Rows = 16 };
            Roles.Children.Add(stack);
            foreach (var (title, keys) in column)
            {
                var header = MatrixLine(title, true);
                groups.Add((header, keys));
                stack.Children.Add(header);
                int index = 1;
                foreach (var slot in ThemeFile.Swatches)
                {
                    var heading = new StackPanel { Orientation = Orientation.Horizontal,
                        VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
                        ToolTip = ThemeFields.Words(slot) };
                    heading.ToolTipOpening += (_, _) => heading.ToolTip = $"{draft.Color(slot)}\n{draft.SwatchHint(slot)}";
                    var square = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(1),
                        Background = colors[slot], BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 2, 0) };
                    square.SetResourceReference(Border.BorderBrushProperty, "TextFillColorSecondaryBrush");
                    var number = new TextBlock { Text = slot[1..], FontSize = 11, FontWeight = FontWeights.SemiBold };
                    headingNumbers.Add((slot, number));
                    heading.Children.Add(square);
                    heading.Children.Add(number);
                    Grid.SetColumn(heading, index++);
                    header.Children.Add(heading);
                }
                foreach (var key in keys)
                {
                    var row = roleRows[key] = MatrixLine(key, false);
                    stack.Children.Add(row);
                    int i = 1;
                    foreach (var slot in ThemeFile.Swatches)
                    {
                        var check = new TextBlock { FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 10,
                            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                            Foreground = ticks[slot], Text = "\uE73E" };
                        var chip = new Border { Background = colors[slot], CornerRadius = new CornerRadius(2), MaxWidth = 25, MaxHeight = 18,
                            BorderThickness = new Thickness(1), Child = check };
                        chip.SetResourceReference(Border.BorderBrushProperty, "ControlStrokeColorDefaultBrush");
                        var cell = Cells[(key, slot)] = new Button { Content = chip, Style = (Style)FindResource("Chip"),
                            IsTabStop = false, Tag = (key, slot) };
                        Grid.SetColumn(cell, i++);
                        row.Children.Add(cell);
                        cell.Click += (_, _) => Assign(key, slot);
                        cell.GotKeyboardFocus += (_, _) => SetCurrent(cell);
                        cell.PreviewKeyDown += MoveCell;
                    }
                }
            }
        }
        RoleFilter.SelectedIndex = 0;
    }

    private void SetCurrent(Button cell)
    {
        if (currentCell != null) currentCell.IsTabStop = false;
        currentCell = cell;
        cell.IsTabStop = true;
    }

    private void MoveCell(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down)) return;
        e.Handled = true;
        var (key, slot) = ((string, string))((Button)sender).Tag;
        var keys = roleRows.Where(pair => pair.Value.Visibility == Visibility.Visible).Select(pair => pair.Key).ToList();
        int row = keys.IndexOf(key) + (e.Key == Key.Up ? -1 : e.Key == Key.Down ? 1 : 0);
        int col = ThemeFile.Swatches.ToList().IndexOf(slot) + (e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : 0);
        if (row >= 0 && row < keys.Count && col >= 0 && col < ThemeFile.Swatches.Count)
            Cells[(keys[row], ThemeFile.Swatches[col])].Focus();
    }

    private void Assign(string key, string slot)
    {
        if (draft[key] == slot) return;
        bool focused = roleRows[key].IsKeyboardFocusWithin;
        draft[key] = slot;
        UpdateAssignments();
        Changed();
        if (focused && roleRows[key].Visibility != Visibility.Visible)
        {
            if (currentCell is { IsVisible: true }) currentCell.Focus();
            else FindRole.Focus();
        }
    }

    private void UpdateCellContrast(string slot)
    {
        var color = draft.Color(slot);
        ticks[slot].Color = EditorLayout.Contrast(color, "#000000") > EditorLayout.Contrast(color, "#FFFFFF")
            ? System.Windows.Media.Colors.Black : System.Windows.Media.Colors.White;
    }

    private static (double FontSize, bool ShortCount, bool TwoLines) PaletteLayout(double width) =>
        (width < 540 ? 11 : 12, width < 780, width < 1020);

    private void UpdateUsage()
    {
        var (fontSize, shortCount, twoLines) = PaletteLayout(Palette.ActualWidth);
        foreach (var (slot, button) in usage)
        {
            int count = ThemeFile.Roles.Count(key => draft[key] == slot);
            string summary = count == 1 ? "1 role" : $"{count} roles";
            var label = swatchLabels[slot];
            label.FontSize = Detached ? fontSize : 13;
            ((DockPanel)label.Parent).Height = !Detached ? 40 : twoLines ? 32 : double.NaN;
            button.Content = Detached && shortCount ? $"{count} ›" : $"{summary} ›";
            button.ToolTip = $"Show {summary} using {label.Text}";
            AutomationProperties.SetName(button, (string)button.ToolTip);
        }
    }

    private void UpdateAssignments()
    {
        foreach (ComboBoxItem item in RoleFilter.Items)
        {
            if (item.Tag is not string slot) continue;
            string label = draft.SwatchName(slot);
            string hint = draft.SwatchHint(slot);
            item.Content = swatchLabels[slot].Text = label;
            item.ToolTip = swatchLabels[slot].ToolTip = swatchButtons[slot].ToolTip = hint;
            Inputs[slot].ToolTip = $"Enter #RRGGBB\n{hint}";
            AutomationProperties.SetName(Inputs[slot], $"{label} hex color");
            AutomationProperties.SetName(swatchButtons[slot], $"Edit {label}");
            AutomationProperties.SetHelpText(swatchButtons[slot], hint);
            UpdateCellContrast(slot);
            foreach (var key in ThemeFile.Roles)
            {
                bool assigned = draft[key] == slot;
                var button = Cells[(key, slot)];
                var chip = (Border)button.Content;
                chip.Opacity = assigned ? 1 : .33;
                chip.Child.Visibility = assigned ? Visibility.Visible : Visibility.Hidden;
                string name = $"{ThemeFields.Words(key)} · {slot[1..]} ({label})" + (assigned ? " (assigned)" : "");
                button.ToolTip = name;
                AutomationProperties.SetName(button, name);
            }
        }
        foreach (var (slot, number) in headingNumbers)
            AutomationProperties.SetName(number, swatchLabels[slot].Text);
        UpdateUsage();
        UpdateCompare();
        FilterChanged(this, new RoutedEventArgs());
    }

    private void ClearRoles(object sender, RoutedEventArgs e)
    {
        RoleFilter.SelectedIndex = 0;
        FindRole.Clear();
    }

    private void FilterChanged(object sender, RoutedEventArgs e)
    {
        if (draft == null) return;
        string query = FindRole.Text.Trim();
        string? slot = RoleFilter.SelectedValue as string;
        RoleHint.Visibility = VisibleWhen(FindRole.Text.Length == 0);
        ClearFilter.Visibility = VisibleWhen(query != "" || slot != null);
        var shown = new List<string>();
        foreach (var (key, row) in roleRows)
        {
            bool visible = (slot == null || draft[key] == slot) &&
                ThemeFields.Words(key).Contains(query, StringComparison.OrdinalIgnoreCase);
            row.Visibility = VisibleWhen(visible);
            if (visible) shown.Add(key);
        }
        foreach (var (header, keys) in groups) header.Visibility = VisibleWhen(keys.Any(shown.Contains));
        RoleCount.Text = "Color roles   " + (shown.Count == 40 ? "40" : $"{shown.Count} of 40");
        NoRoles.Visibility = VisibleWhen(shown.Count == 0);
        if (shown.Count != 0 && (currentCell == null || !shown.Contains((((string, string))currentCell.Tag).Item1)))
            SetCurrent(Cells[(shown[0], draft[shown[0]])]);
    }
}
