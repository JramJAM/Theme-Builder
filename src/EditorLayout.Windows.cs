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
        Shell.MinWidth = full ? 980 : 924;
        Shell.MinHeight = full ? 546 : 584;
        GalleryWidth.Width = full ? new(0) : Star();
        InspectorWidth.Width = full ? Star() : new(350);
        Grid.SetColumnSpan(ThemeHeader, full ? 2 : 1);
        Grid.SetRow(Inspector, full ? 1 : 0);
        Grid.SetRowSpan(Inspector, full ? 2 : 3);
        Inspector.BorderThickness = full ? new Thickness(0) : new Thickness(1, 0, 0, 0);
        Inspector.Margin = full ? new Thickness(0) : new Thickness(14, 0, 0, 0);
        Inspector.Padding = full ? new Thickness(0) : new Thickness(11, 0, 0, 0);
        PopButton.Visibility = GalleryHost.Visibility = VisibleWhen(!full);
        // Reserve room for the appearance and the hidden-draft action even at
        // the smallest viewport. Keep full accessible names for the icon buttons.
        bool compact = !full && Shell.ActualWidth < 1060;
        foreach (Button action in Actions.Children)
            action.ContentTemplate = (DataTemplate)FindResource(compact ? "IconOnly" : "IconLabel");
        ThemeName.MaxWidth = full ? 240 : Math.Clamp(Shell.ActualWidth - 918, 64, 240);
        Appearance.Margin = compact ? new Thickness(5, 0, 5, 0) : new Thickness(12, 0, 12, 0);
        EditorContent.MinHeight = !full && tab == 0 && pickerVisible ? 610 : 0;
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
        PickerHeading.Visibility = VisibleWhen(!full);
        SwatchesRow.Height = full ? Star() : new(Math.Clamp(Shell.ActualHeight * .32, 220, 275));
        Picker.SliderHeight.Height = full ? new(0) : new(98);
        Picker.SliderWidth.Width = full ? Star() : new(0);
        Grid.SetColumn(Picker.Sliders, full ? 1 : 0);
        Grid.SetRow(Picker.Sliders, full ? 0 : 1);
        Grid.SetColumn(Picker.CompareSlot, full ? 2 : 0);
        Grid.SetRow(Picker.CompareSlot, full ? 0 : 2);
        Picker.Field.Margin = new Thickness(0, 4, full ? 10 : 0, 4);
        ArrangeSwatches(full);
        ColorTitle.Visibility = DetailsLabel.Visibility = VisibleWhen(full);
        Picker.Visibility = VisibleWhen(full || pickerVisible);
        PickerRow.Height = full || pickerVisible ? Star(1.1) : new(0);
        Identity.Columns = 1;
        Identity.VerticalAlignment = full ? VerticalAlignment.Stretch : VerticalAlignment.Top;
        Identity.Height = full ? double.NaN : 300;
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
        BeforeChip.Width = AfterChip.Width = full ? 18 : 110;
        BeforeChip.Height = AfterChip.Height = full ? 15 : 33;
        BeforeValue.Visibility = AfterValue.Visibility = VisibleWhen(!full || !narrow);
        SwatchTitle.Visibility = VisibleWhen(full);
        Compare.HorizontalAlignment = HorizontalAlignment.Center;
        ColorsPanel.Margin = new Thickness(0, 6, full ? 6 : 0, 4);
        Roles.Rows = full ? 1 : 3;
        Roles.Columns = full ? 3 : 1;
        Roles.MinHeight = full ? 16 * 17 : 48 * 26;
        foreach (UniformGrid column in Roles.Children)
            column.Margin = new Thickness(narrow ? 3 : 7, 0, narrow ? 3 : 7, 0);
    }

    private void ArrangeSwatches(bool full)
    {
        Palette.Rows = full ? 1 : 5;
        Palette.Columns = full ? 5 : 1;
        foreach (var (key, label) in swatchLabels)
        {
            var title = (DockPanel)label.Parent;
            var group = (DockPanel)title.Parent;
            var button = swatchButtons[key];
            var box = Inputs[key];
            if (group.Children[0] == (full ? (UIElement)title : button)) continue;
            group.Children.Clear();
            DockPanel.SetDock(usage[key], full ? Dock.Right : Dock.Bottom);
            usage[key].HorizontalAlignment = full ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            DockPanel.SetDock(box, full ? Dock.Bottom : Dock.Right);
            box.Width = full ? double.NaN : 88;
            box.VerticalAlignment = full ? VerticalAlignment.Stretch : VerticalAlignment.Center;
            button.Width = full ? double.NaN : 44;
            button.Height = full ? double.NaN : 40;
            button.VerticalAlignment = full ? VerticalAlignment.Stretch : VerticalAlignment.Center;
            group.Children.Add(full ? title : button);
            group.Children.Add(box);
            group.Children.Add(full ? button : title);
        }
        if (draft != null) UpdateUsage();
    }
}
