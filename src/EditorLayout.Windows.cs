// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace JAMThemeBuilder;

public partial class MainWindow
{
    private int tab;
    private bool pickerVisible = true;
    private static GridLength Star(double size = 1) => new(size, GridUnitType.Star);

    private void InitializeEditor()
    {
        foreach (var (label, glyph) in new[] { ("Colors", "\uE790"), ("Details", "\uE946"), ("Color roles  40", "\uE80A") })
        {
            int i = Tabs.Children.Count;
            var button = new RadioButton { Content = label, Tag = glyph, Style = (Style)FindResource("Tab") };
            button.Checked += (_, _) => SelectTab(i);
            Tabs.Children.Add(button);
        }
        Picker.Picked += value =>
        {
            sliding = true;
            try { Inputs[selectedColor].Text = value; }
            finally { sliding = false; }
        };
        BuildMatrix();
        Shell.SizeChanged += (_, _) => ArrangeEditor();
        SelectTab(0);
    }

    internal void SelectTab(int index)
    {
        tab = index;
        var item = (RadioButton)Tabs.Children[index];
        if (item.IsChecked != true) item.IsChecked = true;
        else ArrangeEditor();
    }

    private void ToggleInline(object sender, RoutedEventArgs e)
    {
        pickerVisible = !pickerVisible;
        TogglePicker.Content = pickerVisible ? "Hide picker" : "Show picker";
        ArrangeEditor();
    }

    // Reflow the same controls. No reloading or cloning of the draft while docking.
    private void ArrangeEditor()
    {
        bool full = Detached;
        bool narrow = Shell.ActualWidth < 1160;
        bool shortWindow = Shell.ActualHeight < 682;
        Rail.Width = new(narrow ? 184 : 220);
        WindowTools.Visibility = VisibleWhen(full);
        PreviewBar.Visibility = TabBar.Visibility = VisibleWhen(!full);
        TabRow.Height = new(full ? 0 : 41);
        Shell.MinWidth = full ? 980 : 0;
        EditorContent.MinWidth = tab == 2 || full ? 740 : 630;
        bool scrollEditor = !full && Shell.ActualWidth < Rail.Width.Value + 24 + EditorContent.MinWidth;
        Shell.MinHeight = !full && Shell.ActualWidth < 950 ? 660 : 546;
        ThemeName.MaxWidth = full ? 240 : Math.Clamp(Shell.ActualWidth - 450, 64, 240);
        // Keep the editor allocation from the original split. The preview gets
        // the space recovered by moving the contrast readings into its header.
        GalleryRow.Height = full ? new(0) : Star();
        const double fixedHeight = 43 + 39 + 41 + 34 + 6; // Title, preview header, tabs, old readings and inset.
        double editorHeight = (Shell.ActualHeight - fixedHeight) / (tab == 2 ? 1.76 : 2);
        EditorRow.Height = full ? Star() : new(TabRow.Height.Value + Math.Max(0, editorHeight)
            + (scrollEditor ? SystemParameters.HorizontalScrollBarHeight : 0));
        TopRow.Height = full ? new(shortWindow ? 208 : Math.Clamp(Shell.ActualHeight * .31, 227, 290)) : Star();
        MatrixRow.Height = full ? Star() : new(0);
        ColorsWidth.Width = Star(full ? 1.4 : 1);
        DetailsWidth.Width = full ? Star() : new(0);
        Grid.SetColumn(Details, full ? 1 : 0);
        Grid.SetRow(RolesPanel, full ? 1 : 0);
        Grid.SetColumnSpan(RolesPanel, full ? 2 : 1);
        ColorsPanel.Visibility = VisibleWhen(full || tab == 0);
        Details.Visibility = VisibleWhen(full || tab == 1);
        RolesPanel.Visibility = VisibleWhen(full || tab == 2);
        LeftRule.Visibility = VisibleWhen(full);
        if (Inputs.TryGetValue("description", out var description))
        {
            description.TextWrapping = full ? TextWrapping.NoWrap : TextWrapping.Wrap;
            description.VerticalScrollBarVisibility = full ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Auto;
            description.MaxHeight = full ? 32 : 86;
        }
        TogglePicker.Visibility = VisibleWhen(tab == 0);
        ColorTitle.Visibility = DetailsLabel.Visibility = VisibleWhen(full);
        Picker.Visibility = VisibleWhen(full || pickerVisible);
        PickerRow.Height = full || pickerVisible ? Star(1.1) : new(0);
        Identity.Columns = full ? 1 : 2;
        if (full && CompareHost.Child == null)
        {
            Picker.CompareSlot.Child = null;
            CompareHost.Child = Compare;
        }
        if (!full && Picker.CompareSlot.Child == null)
        {
            CompareHost.Child = null;
            Picker.CompareSlot.Child = Compare;
        }
        BeforeGroup.Orientation = AfterGroup.Orientation = full ? Orientation.Horizontal : Orientation.Vertical;
        BeforeChip.Width = AfterChip.Width = full ? 18 : 75;
        BeforeChip.Height = AfterChip.Height = full ? 15 : 33;
        BeforeValue.Visibility = AfterValue.Visibility = VisibleWhen(!full || !narrow);
        Compare.Margin = full ? new Thickness(0) : new Thickness(12, 0, 0, 0);
        ColorsPanel.Margin = new Thickness(0, 6, full ? 6 : 0, 4);
        Roles.MinHeight = full ? 16 * 17 : 16 * 25;
        foreach (UniformGrid column in Roles.Children)
            column.Margin = new Thickness(narrow ? 3 : 7, 0, narrow ? 3 : 7, 0);
    }
}
